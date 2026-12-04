# 05. API SPECIFICATION — Hợp đồng RESTful API (`FBus_J7`)

## 1. Quy ước chung

- **Base URL:** `/api/v1`
- **Content-Type:** `application/json; charset=utf-8`
- **Xác thực & Phân quyền (RBAC):**
  - Ngoại trừ các endpoint công khai (`POST /auth/google`, `POST /auth/dev-login` ở môi trường `Development`, và `/health`), mọi endpoint khác đều bắt buộc mang header `Authorization: Bearer <accessToken>` (`BR-25`).
  - JWT do backend phát hành chứa `sub` = `currentUser.id` và `role` = `currentUser.role` (`STUDENT` | `COORDINATOR` | `ADMIN`).
  - Mọi endpoint nghiệp vụ kiểm soát chặt theo vai trò được phép (`BR-27`); sai vai trò trả `403 FORBIDDEN_ROLE`, thiếu/sai/hết hạn token trả `401 UNAUTHORIZED`.
- **Định dạng thời gian:** ISO-8601 UTC hoặc có offset múi giờ (vd: `2026-12-01T07:00:00+07:00`).

### 1.1. Cấu trúc Response chuẩn

**Thành công:**
```json
{
  "success": true,
  "data": { ... },
  "message": "OK"
}
```

**Lỗi:**
```json
{
  "success": false,
  "error": {
    "code": "TRIP_FULL",
    "message": "Chuyến xe đã hết chỗ trống.",
    "details": {}
  }
}
```

### 1.2. Bảng mã lỗi nghiệp vụ chuẩn
| HTTP | `error.code` | Ý nghĩa & BR liên quan |
| :---: | :--- | :--- |
| `400` | `VALIDATION_ERROR` | Dữ liệu đầu vào sai định dạng hoặc thiếu trường bắt buộc (`BR-04`). |
| `401` | `UNAUTHORIZED` | Chưa đăng nhập, token không hợp lệ/hết hạn hoặc Google ID Token không hợp lệ (`BR-25`). |
| `403` | `FORBIDDEN_ROLE` | Sai vai trò hoặc không có quyền thao tác tài nguyên (vd `STUDENT`/`COORDINATOR` gọi API dành riêng cho `ADMIN` — `BR-18`, `BR-22`, `BR-27`). |
| `403` | `BOOKING_BANNED` | Sinh viên đang bị khóa đặt chỗ do vi phạm `NO_SHOW` (`BR-05`, `BR-22`). |
| `404` | `RESOURCE_NOT_FOUND` | Không tìm thấy chuyến, vé, trạm, xe hoặc thông báo. Chuyến `DRAFT` được coi như **không tồn tại** với `STUDENT`/`COORDINATOR` (đặt vé, chuyển chuyến, roster, chi tiết — `BR-04`). |
| `409` | `TRIP_FULL` | Hết ghế trống khi `joinWaitlistIfFull = false` (`BR-07`). |
| `409` | `TARGET_TRIP_FULL` | Chuyến đích đã hết chỗ khi thực hiện Đổi chuyến (`BR-10`). |
| `409` | `SLOT_CONFLICT` | Đã có 1 vé active ở cùng `(serviceDate, slotKey, direction)` (`BR-09`). |
| `409` | `VEHICLE_CONFLICT` | Xe đã được phân cho một chuyến chưa hủy khác trong cùng `(serviceDate, slotKey, direction)` (`BR-04`, `BR-18`). |
| `409` | `INVALID_STATE_TRANSITION` | Trạng thái chuyến hoặc vé không hợp lệ cho thao tác (`BR-18`, `BR-19`). |
| `422` | `BOOKING_WINDOW_CLOSED` | Chuyến không ở trạng thái `OPEN` (trừ `DRAFT` → `404`), đã quá mốc chốt danh sách `T - 12 giờ`, hoặc ngày chạy vượt quá giới hạn đặt trước `30 ngày` (1 tháng) (`BR-06`). |
| `422` | `CANCELLATION_WINDOW_CLOSED` | Đã vào trong khoảng `12 giờ` trước giờ chạy (chuyến đã chốt danh sách, nút hủy bị vô hiệu hóa — `BR-12`). |
| `500` | `INTERNAL_ERROR` | Lỗi hệ thống ngoài dự kiến; không trả chi tiết kỹ thuật cho client. |
| `503` | `SERVICE_UNAVAILABLE` | Dịch vụ ngoài (tính đường OpenRouteService) lỗi, quá 10 giây hoặc thiếu khóa cấu hình khi `ADMIN` tính lại tuyến (`BR-28`). Không phát sinh ở các request của sinh viên/điều phối. |

### 1.3. Ma trận phân quyền theo Endpoint (RBAC)
| Nhóm API / Endpoint | Public | `STUDENT` | `COORDINATOR` | `ADMIN` | Ràng buộc bổ sung |
| :--- | :---: | :---: | :---: | :---: | :--- |
| `POST /auth/google` | ✅ | ✅ | ✅ | ✅ | Email mới tự tạo `STUDENT`; không tự nâng quyền (`BR-26`). |
| `POST /auth/dev-login` | ✅ *(Dev)* | — | — | — | Chỉ bật ở `Development`, tắt hoàn toàn ngoài `Development` (`BR-25`). |
| `GET /stops`, `GET /trips` | ❌ | ✅ | ✅ | ✅ | Yêu cầu Bearer JWT hợp lệ. |
| `POST /trips/{tripId}/bookings`, `GET /bookings/my` | ❌ | ✅ | ❌ | ❌ | Đặt chỗ kiểm tra không bị ban `NO_SHOW` (`BR-05`, `BR-22`). |
| `POST /bookings/{bookingId}/cancel`, `/switch-trip` | ❌ | ✅ | ❌ | ❌ | Chỉ chủ sở hữu vé (`booking.student_id == currentUser.id`) và trước mốc chốt `T - 12 giờ` (`BR-12`, `BR-27`). |
| `GET /coordinator/trips/{tripId}/roster`, `POST .../start-boarding`, `PATCH .../attendance`, `POST .../complete` | ❌ | ❌ | ✅ | ❌ | Chỉ `COORDINATOR` thao tác điểm danh tại bến (`BR-18` – `BR-20`). |
| `GET /stops/routes` | ❌ | ✅ | ✅ | ✅ | Chỉ đọc tuyến đã lưu sẵn (`BR-28`). |
| `POST /admin/stops/{stopId}/route/refresh` | ❌ | ❌ | ❌ | ✅ | Chỉ `ADMIN` tính lại tuyến (`BR-28`). |
| `POST/PATCH /admin/stops`, `GET/POST/PATCH /admin/vehicles` | ❌ | ❌ | ❌ | ✅ | Chỉ `ADMIN` quản lý trạm và danh mục xe (kể cả xe dự phòng) (`BR-04`). |
| `GET /admin/vehicle-suggestions` | ❌ | ❌ | ❌ | ✅ | Chỉ `ADMIN` xem gợi ý đổi xe; áp dụng gợi ý dùng `PATCH /admin/trips/{tripId}/vehicle` (`BR-29`). |
| `POST/PUT/PATCH/DELETE /admin/trips...`, `PATCH .../vehicle`, `POST .../publish`, `POST /admin/trips/publish-day`, `POST .../cancel` | ❌ | ❌ | ❌ | ✅ | Chỉ `ADMIN` tạo/sửa/xóa bản nháp, công bố, đổi giờ/đổi xe/hủy chuyến (`BR-04`, `BR-18`). |
| `GET /admin/students?search=`, `GET /admin/students/{studentId}/violations`, `POST /admin/students/{studentId}/unban` | ❌ | ❌ | ❌ | ✅ | Chỉ `ADMIN` tìm sinh viên, xem vi phạm và gỡ khóa (`BR-22`). |
| `GET /notifications/my`, `PATCH /notifications/{id}/read`, `POST /notifications/read-all` | ❌ | ✅ | ✅ | ✅ | Chỉ áp dụng trên thông báo của chính người dùng (`BR-24`, `BR-27`). |

---

## 2. Nhóm API Xác thực (`Auth`)

### 2.1. Đăng nhập bằng tài khoản Google
- **Endpoint:** `POST /auth/google`
- **Role:** Public *(không yêu cầu Bearer token)*
- **Request Body:**
```json
{
  "idToken": "eyJhbGciOiJSUzI1NiIsImtpZCI6..."
}
```
- **Logic (`BR-25`, `BR-26`):**
  - Backend xác thực Google ID Token (chữ ký, hạn sử dụng, `aud` khớp Google OAuth Client ID trong cấu hình server).
  - Nếu `idToken` không hợp lệ/hết hạn/sai `aud` → trả `401 UNAUTHORIZED`.
  - Tìm người dùng theo `google_subject` hoặc `email`:
    - Nếu chưa tồn tại: tự tạo tài khoản mới với `role = STUDENT` (tên, email, `google_subject` từ Google).
    - Nếu đã tồn tại (bao gồm tài khoản `COORDINATOR`/`ADMIN` đã seed sẵn): giữ nguyên `role`, đồng thời cập nhật `google_subject` nếu đang `NULL`.
  - Phát hành JWT chứa `sub` (`user.id`) và `role` (`user.role`).
- **Response `200 OK`:**
```json
{
  "success": true,
  "data": {
    "accessToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
    "expiresAt": "2026-12-01T15:00:00+07:00",
    "user": {
      "id": "uuid-user-1",
      "fullName": "Nguyễn Văn A",
      "email": "student@gmail.com",
      "role": "STUDENT"
    }
  }
}
```

### 2.2. Đăng nhập nhanh cho kiểm thử (`Development` only)
- **Endpoint:** `POST /auth/dev-login`
- **Role:** Public — **chỉ bật trong môi trường `Development`**, tắt hoàn toàn ở mọi môi trường khác (`BR-25`).
- **Request Body:**
```json
{
  "email": "admin@fbus.local"
}
```
- **Logic:** Tìm tài khoản đã có trong `users` theo `email` để phát JWT phục vụ kiểm thử nhanh cả 3 vai trò (`STUDENT`, `COORDINATOR`, `ADMIN`) mà không cần gọi Google. Nếu không tìm thấy email → trả `404 RESOURCE_NOT_FOUND`.
- **Response `200 OK`:** Cùng cấu trúc `data` như `POST /auth/google` (`accessToken`, `expiresAt`, `user`).

---

## 3. Nhóm API Danh mục & Tra cứu Chuyến (Chung / Sinh viên)

### 3.1. Lấy danh sách điểm tập kết (`Stops`)
- **Endpoint:** `GET /stops`
- **Role:** `STUDENT`, `COORDINATOR`, `ADMIN`
- **Query Params:**
  - `includeInactive` (optional, default `false` — chỉ áp dụng khi người gọi có vai trò `ADMIN` để phục vụ màn hình quản trị trạm; `STUDENT`/`COORDINATOR` luôn chỉ nhận các trạm đang `isActive = true`).
- **Response `200 OK`:**
```json
{
  "success": true,
  "data": [
    {
      "id": "uuid-fptu",
      "code": "FPTU_HCM",
      "name": "Đại học FPT TP.HCM",
      "address": "Lô E2a-7, Đường D1, Khu Công nghệ cao, TP. Thủ Đức, TP.HCM",
      "isCampus": true,
      "isActive": true,
      "latitude": null,
      "longitude": null
    },
    {
      "id": "uuid-vh",
      "code": "VINHOMES",
      "name": "Vinhomes Grand Park",
      "address": "Cổng Vinhomes Grand Park, Nguyễn Xiển, TP. Thủ Đức, TP.HCM",
      "isCampus": false,
      "isActive": true,
      "latitude": null,
      "longitude": null
    }
  ]
}
```
- `latitude`/`longitude` là `null` khi `ADMIN` chưa nhập tọa độ (`BR-28`).

### 3.1b. Lấy tuyến đường lưu sẵn của các trạm (`Stop routes` — `BR-28`)
- **Endpoint:** `GET /stops/routes`
- **Role:** `STUDENT`, `COORDINATOR`, `ADMIN`
- **Response `200 OK`:** danh sách tuyến đã lưu (trạm chưa tính tuyến thì không có phần tử), **không gọi dịch vụ ngoài**:
```json
{
  "success": true,
  "data": [
    {
      "stopId": "uuid-vh",
      "distanceMeters": 8300,
      "durationSeconds": 834,
      "geometry": [[106.80, 10.84], [106.79, 10.86], [106.78, 10.88]],
      "computedAt": "2026-12-04T09:00:00+07:00"
    }
  ]
}
```
- `geometry` là danh sách `[kinh độ, vĩ độ]` theo chiều **trạm ngoài trường → trường**; chiều ngược lại giao diện tự đảo.

### 3.2. Tra cứu chuyến theo ngày, chiều & điểm đón
- **Endpoint:** `GET /trips`
- **Role:** `STUDENT`, `COORDINATOR`, `ADMIN`
- **Query Params:**
  - `date` (required, `YYYY-MM-DD`)
  - `direction` (optional: `TO_CAMPUS` | `FROM_CAMPUS`)
  - `originStopId` (optional: `UUID`)
  - `destinationStopId` (optional: `UUID`)
  - `slotKey` (optional: `STRING`)
  - `includeDraft` (optional, mặc định `false`): chỉ có tác dụng với `ADMIN`; chuyến `DRAFT` **không bao giờ** xuất hiện với `STUDENT`/`COORDINATOR` (tham số bị bỏ qua nếu không phải `ADMIN`).
- **Response `200 OK`:**
```json
{
  "success": true,
  "data": [
    {
      "id": "uuid-trip-1",
      "tripCode": "FB-20261201-M1-01",
      "serviceDate": "2026-12-01",
      "slotKey": "SLOT_1_MORNING",
      "direction": "TO_CAMPUS",
      "originStop": { "id": "uuid-ktx", "code": "KTX_DHQG", "name": "Trạm xe bus KTX ĐHQG TP.HCM" },
      "destinationStop": { "id": "uuid-fptu", "code": "FPTU_HCM", "name": "Đại học FPT TP.HCM" },
      "departureTime": "2026-12-01T06:15:00+07:00",
      "estimatedArrivalTime": "2026-12-01T06:29:00+07:00",
      "vehicle": {
        "id": "uuid-vehicle-1",
        "name": "F-Bus Vinhomes 01",
        "licensePlate": "51B-123.45",
        "color": "Cam",
        "capacity": 45,
        "isActive": true
      },
      "vehicleLabel": "F-Bus Vinhomes 01 (51B-123.45)",
      "capacity": 45,
      "availableSeats": 3,
      "waitlistCount": 0,
      "status": "OPEN",
      "myBooking": null
    }
  ]
}
```
- `estimatedArrivalTime` = `departureTime` + thời gian tuyến đã lưu của trạm ngoài trường (`BR-28`); là `null` khi trạm chưa có tuyến. Khi xe của chuyến có `averageSpeedKmh` thì thời gian = quãng đường tuyến ÷ vận tốc xe (`BR-29`); thông số xe không lộ cho sinh viên. Chỉ `GET /trips` điền trường này; các phản hồi `ADMIN` khác (tạo, công bố, đổi giờ…) để `null`.

---

## 4. Nhóm API Đặt chỗ, Hàng chờ & Đổi chuyến (`STUDENT`)

### 4.1. Đăng ký chỗ trên chuyến (Hỗ trợ concurrency ghế cuối)
- **Endpoint:** `POST /trips/{tripId}/bookings`
- **Role:** `STUDENT`
- **Request Body:**
```json
{
  "joinWaitlistIfFull": true
}
```
- **Xử lý đồng thời & điều kiện thời gian (`BR-06`, `BR-07`):**
  - Chuyến `DRAFT` coi như không tồn tại → `404 RESOURCE_NOT_FOUND` (không lộ sự tồn tại của bản nháp).
  - Kiểm tra chuyến đang `OPEN`, `now < T - 12 giờ` và `serviceDate <= today + 30 ngày` (vượt ngoài cửa sổ trả `422 BOOKING_WINDOW_CLOSED`).
  - Thực hiện trong DB transaction (row-level lock hoặc atomic `UPDATE trips SET available_seats = available_seats - 1 WHERE id = :tripId AND available_seats > 0 AND status = 'OPEN'`).
  - Nếu có 2 request đồng thời cho ghế cuối (`availableSeats = 1`): chỉ 1 request cập nhật được `availableSeats` về `0` và nhận `CONFIRMED`. Request còn lại thấy `availableSeats == 0`: nếu `joinWaitlistIfFull = true` thì tạo `WAITLISTED` với `queueSeq`; nếu `false` thì trả `409 TRIP_FULL`.
- **Response `201 Created` (Trường hợp còn ghế):**
```json
{
  "success": true,
  "data": {
    "bookingId": "uuid-booking-1",
    "tripId": "uuid-trip-1",
    "status": "CONFIRMED",
    "waitlistPosition": null,
    "createdAt": "2026-11-30T20:00:00+07:00"
  }
}
```
- **Response `201 Created` (Trường hợp hết ghế & vào hàng chờ):**
```json
{
  "success": true,
  "data": {
    "bookingId": "uuid-booking-2",
    "tripId": "uuid-trip-1",
    "status": "WAITLISTED",
    "waitlistPosition": 1,
    "createdAt": "2026-11-30T20:00:00+07:00"
  }
}
```

### 4.2. Xem danh sách vé của tôi (Màn hình vé)
- **Endpoint:** `GET /bookings/my`
- **Role:** `STUDENT`
- **Query Params:** `statusGroup` (optional: `ACTIVE` | `HISTORY`)
- **Response `200 OK`:** Trả về danh sách vé kèm thông tin chuyến, `status` (`CONFIRMED`, `WAITLISTED`, `BOARDED`, `NO_SHOW`, `CANCELLED`, `EXPIRED`), `waitlistPosition` (tính động cho `WAITLISTED`), và cờ `canCancel` (`now < T - 12 giờ` — FE dựa vào cờ này để bật/tắt `disabled` nút Hủy).

### 4.3. Hủy vé đã đăng ký (Trước mốc chốt danh sách 12 giờ)
- **Endpoint:** `POST /bookings/{bookingId}/cancel`
- **Role:** `STUDENT` (chủ sở hữu vé)
- **Logic:** Kiểm tra `now < T - 12 giờ` (`BR-12`); nếu `now >= T - 12 giờ` trả `422 CANCELLATION_WINDOW_CLOSED`. Nếu vé đang `CONFIRMED`, tìm người `WAITLISTED` có `queueSeq` nhỏ nhất và không đang bị khóa đặt chỗ → tự động đẩy thẳng lên `CONFIRMED` trong cùng transaction kèm gửi Notification `WAITLIST_PROMOTED` (nhắc chủ động hủy trước `T - 12 giờ` nếu không còn nhu cầu đi để đẩy người sau lên — `BR-14`, `BR-16`); nếu không còn ai chờ hợp lệ thì tăng `availableSeats`.
- **Response `200 OK`:**
```json
{
  "success": true,
  "data": {
    "bookingId": "uuid-booking-1",
    "status": "CANCELLED",
    "cancelledAt": "2026-11-30T18:00:00+07:00"
  }
}
```

### 4.4. Đổi chuyến cùng khung slot
- **Endpoint:** `POST /bookings/{bookingId}/switch-trip`
- **Role:** `STUDENT` (chủ sở hữu vé)
- **Request Body:**
```json
{
  "targetTripId": "uuid-trip-2"
}
```
- **Logic (`BR-06`, `BR-10`, `BR-11`):**
  - Kiểm tra cùng `(serviceDate, slotKey, direction)`, cả chuyến cũ và chuyến mới đang `OPEN`, `now < T - 12 giờ` và nằm trong phạm vi đặt trước tối đa `30 ngày` (1 tháng).
  - Kiểm tra chuyến đích phải có `availableSeats > 0` (nếu hết chỗ → trả `409 TARGET_TRIP_FULL`, không cho đổi sang waitlist).
  - Thực hiện trong 1 transaction: trừ ghế chuyến mới + tạo vé mới `CONFIRMED`, chuyển vé cũ sang `CANCELLED` và tự động đẩy người đứng đầu hàng chờ chuyến cũ lên `CONFIRMED` kèm gửi `WAITLIST_PROMOTED` (hoặc cộng lại `availableSeats` nếu không còn ai chờ).
- **Response `200 OK`:**
```json
{
  "success": true,
  "data": {
    "cancelledBookingId": "uuid-booking-1",
    "newBooking": {
      "bookingId": "uuid-booking-9",
      "tripId": "uuid-trip-2",
      "status": "CONFIRMED"
    }
  }
}
```

---

## 5. Nhóm API Điều phối viên trực bến (`COORDINATOR`)

> Điều phối viên chỉ thực hiện tác nghiệp tại điểm đón: xem danh sách, bắt đầu đón khách, điểm danh, đối chiếu sức chứa và hoàn tất chuyến.

### 5.1. Xem riêng Danh sách có chỗ & Danh sách chờ
- **Endpoint:** `GET /coordinator/trips/{tripId}/roster`
- **Role:** `COORDINATOR`
- **Response `200 OK`:**
```json
{
  "success": true,
  "data": {
    "trip": {
      "id": "uuid-trip-1",
      "tripCode": "FB-20261201-M1-01",
      "status": "BOARDING",
      "capacity": 45,
      "confirmedCount": 42,
      "boardedCount": 30,
      "noShowCount": 2,
      "waitlistCount": 5
    },
    "confirmedList": [
      {
        "bookingId": "uuid-booking-1",
        "studentId": "uuid-sv-1",
        "studentCode": "SE181234",
        "fullName": "Nguyễn Văn A",
        "status": "BOARDED",
        "boardedAt": "2026-12-01T06:35:00+07:00"
      }
    ],
    "waitlist": [
      {
        "bookingId": "uuid-booking-2",
        "studentId": "uuid-sv-2",
        "studentCode": "SE189999",
        "fullName": "Trần Thị B",
        "queueSeq": 1,
        "waitlistPosition": 1,
        "status": "WAITLISTED"
      }
    ]
  }
}
```

### 5.2. Bắt đầu đón khách & Điểm danh từng sinh viên
- **Bắt đầu đón khách:** `POST /coordinator/trips/{tripId}/start-boarding` → chuyển chuyến sang `BOARDING`.
- **Đánh dấu sinh viên lên xe / vắng:** `PATCH /coordinator/trips/{tripId}/bookings/{bookingId}/attendance`
- **Role:** `COORDINATOR`
- **Request Body:**
```json
{
  "status": "BOARDED"
}
```
  *(Giá trị hợp lệ: `"BOARDED"` | `"NO_SHOW"` | `"CONFIRMED"` để hoàn tác nếu tick nhầm trước khi Complete)*
- **Response `200 OK`:** Trả về thông tin vé đã cập nhật cùng bộ đếm đối chiếu mới nhất (`boardedCount`, `confirmedCount`, `capacity`).
- **Quy tắc (`BR-19`):** `start-boarding` chỉ chuyển được từ `LOCKED` sang `BOARDING` và bị chặn `409 INVALID_STATE_TRANSITION` nếu xe gắn chuyến đang `isActive = false` (Admin phải đổi xe hoặc hủy chuyến; bỏ qua nếu chuyến `vehicleId = null`); `attendance` chỉ dùng khi chuyến đang `BOARDING` và vé đang `CONFIRMED`/`BOARDED`/`NO_SHOW` (đổi qua lại tự do trước khi hoàn tất; đặt lại cùng trạng thái vẫn `200`). `BOARDED` ghi `boardedAt` + `checkedBy`, `NO_SHOW` ghi `checkedBy` (xóa `boardedAt`), hoàn tác về `CONFIRMED` xóa cả hai. `confirmedCount` là số vé đang chiếm ghế (`CONFIRMED` + `BOARDED` + `NO_SHOW`), nên luôn `boardedCount <= confirmedCount <= capacity`.
- **Mã lỗi (§5.1 – §5.2):** `401 UNAUTHORIZED`, `403 FORBIDDEN_ROLE` (chỉ `COORDINATOR`), `404 RESOURCE_NOT_FOUND` (chuyến không tồn tại, hoặc vé không thuộc chuyến), `409 INVALID_STATE_TRANSITION` (chuyến/vé sai trạng thái), `400 VALIDATION_ERROR` (`status` thiếu hoặc không thuộc `BOARDED`/`NO_SHOW`/`CONFIRMED`).

### 5.3. Hoàn tất chuyến & Chốt No-Show
- **Endpoint:** `POST /coordinator/trips/{tripId}/complete`
- **Role:** `COORDINATOR`
- **Logic (`BR-20`, `BR-21`):**
  1. Chuyển mọi vé `CONFIRMED` còn lại trên chuyến sang `NO_SHOW`.
  2. Chuyển chuyến sang `COMPLETED`.
  3. Tạo `NoShowViolation` cho từng vé `NO_SHOW`; kiểm tra ngưỡng `>= 3` lần trong `30 ngày` → cập nhật `booking_banned_until` và gửi thông báo `NO_SHOW_WARNING` / `BOOKING_RESTRICTED`.
- **Response `200 OK`:** Trả về tổng kết chuyến (`boardedCount`, `noShowCount`, `capacity`).

---

## 6. Nhóm API Quản trị viên / Điều hành (`ADMIN`)

### 6.1. Tạo & Cập nhật điểm tập kết (`Stops`)
- **Tạo trạm mới:** `POST /admin/stops` (`code`, `name`, `address`, `isCampus`, `latitude?`, `longitude?`) → `201 Created` (trả về chi tiết trạm cùng cấu trúc `StopResponse`; `code` được chuẩn hóa in hoa, trùng `code` hoặc thiếu/sai trường trả `400 VALIDATION_ERROR`).
- **Cập nhật / Tắt trạm:** `PATCH /admin/stops/{stopId}` (`name`, `address`, `isActive`, `latitude?`, `longitude?`) → `200 OK` (cập nhật từng phần; không tìm thấy `stopId` trả `404 RESOURCE_NOT_FOUND`).
  - **Tọa độ** (`BR-28`): chỉ gửi một trong hai → `400 VALIDATION_ERROR`; ngoài khoảng hợp lệ → `400`. Tọa độ **thực sự đổi** thì xóa tuyến đã lưu trong cùng lần lưu (trạm ngoài trường: chỉ tuyến của nó; **trạm trường**: mọi tuyến); gửi lại đúng tọa độ cũ giữ nguyên tuyến; gửi `null` cả hai nghĩa là không đổi.
  - **Tắt trạm** (`isActive = false`): `409 INVALID_STATE_TRANSITION` nếu `isCampus = true` hoặc còn chuyến `DRAFT`/`OPEN`/`LOCKED`/`BOARDING` mà trạm là điểm đầu hoặc điểm cuối.
  - **Sửa `name`/`address`** (giá trị thực sự đổi): `409 INVALID_STATE_TRANSITION` nếu còn chuyến `LOCKED`/`BOARDING`. Khi chỉ có chuyến `DRAFT`/`OPEN` thì cho sửa; chuyến `OPEN` có vé active → gửi `STOP_INFO_UPDATED` (1 thông báo/vé, `BR-23`).
  - `StopResponse` (kể cả `GET /stops`) có thêm `activeTripCount` (chuyến `DRAFT`/`OPEN`/`LOCKED`/`BOARDING` liên quan trạm) để giao diện khóa nút tắt và hiển thị cảnh báo. Chỉ `ADMIN` nhận số này; vai trò khác nhận `null` (không lộ sự tồn tại của chuyến `DRAFT`).

- **Tính lại tuyến:** `POST /admin/stops/{stopId}/route/refresh` (`ADMIN`, không có body) → `200 OK` trả `StopRouteResponse` (như phần tử của §3.1b). Gọi dịch vụ tính đường **một lần**, lưu thay bản cũ. Trạm là trạm trường hoặc thiếu tọa độ, hoặc chưa có trạm trường đang hoạt động có tọa độ → `400 VALIDATION_ERROR`; không thấy `stopId` → `404 RESOURCE_NOT_FOUND`; dịch vụ tính đường lỗi/quá 10 giây/thiếu khóa → `503 SERVICE_UNAVAILABLE`. **Mã lỗi:** `400`, `401`, `403 FORBIDDEN_ROLE`, `404`, `503` (`BR-28`).

### 6.1b. Quản lý danh mục Xe bus (`Vehicles` — `BR-04`)
- **Danh sách / Lọc xe khả dụng:** `GET /admin/vehicles?stopId=&includeBackup=false&onlyActive=false&serviceDate=&slotKey=&direction=` (`ADMIN`) → `200 OK`
  - Trả về danh sách xe (`id`, `name`, `licensePlate`, `color`, `capacity`, `assignedStop: { id, code, name } | null`, `isBackup` (= `assignedStop == null`), `isActive`, `fuelConsumptionLitersPer100Km` (số thực hoặc `null`), `averageSpeedKmh` (số thực hoặc `null`), `activeTripCount` (chuyến `DRAFT`/`OPEN`/`LOCKED`/`BOARDING`), `createdAt`, `updatedAt`).
  - Khi truyền `stopId`: `includeBackup = true` trả xe của trạm **và** xe dự phòng; `false` (mặc định) chỉ trả xe của trạm.
  - Khi truyền đủ `(serviceDate, slotKey, direction)`: chỉ trả về những xe **chưa gắn** với chuyến nào có `status != CANCELLED` trong tổ hợp đó (phục vụ dropdown ở `OpenTripForm` và dialog Đổi xe).
- **Thêm xe mới:** `POST /admin/vehicles` (`ADMIN`)
```json
{
  "name": "F-Bus Vinhomes 01",
  "licensePlate": "51B-123.45",
  "color": "Cam",
  "capacity": 45,
  "assignedStopId": "uuid-vinhomes",
  "fuelConsumptionLitersPer100Km": 22.5,
  "averageSpeedKmh": 30
}
```
  - **Ràng buộc:** `name` (≤ 50), `licensePlate` (≤ 20, chuẩn hóa in hoa, không trùng), `color` (≤ 30), `capacity >= 1`; `assignedStopId` **tùy chọn**: để `null`/bỏ trống = **xe dự phòng** dùng chung mọi trạm; nếu có thì phải tồn tại và có `isCampus = false` (`400 VALIDATION_ERROR` nếu vi phạm, `404 RESOURCE_NOT_FOUND` nếu không thấy trạm).
  - **Thông số vận hành (tùy chọn, `BR-29`):** `fuelConsumptionLitersPer100Km` trong `(0, 100]` và `averageSpeedKmh` trong `(0, 150]`; bỏ trống hoặc `null` = chưa khai báo (xe không tham gia gợi ý đổi xe, giờ đến dự kiến dùng thời gian tuyến). Giá trị ≤ 0, vượt khoảng hoặc không phải số hữu hạn → `400 VALIDATION_ERROR`.
  - **Response `201 Created`:** Trả về chi tiết xe (`VehicleResponse`).
- **Cập nhật / Bật-Tắt xe:** `PATCH /admin/vehicles/{vehicleId}` (`name`, `licensePlate`, `color`, `capacity`, `assignedStopId`, `isActive`, `fuelConsumptionLitersPer100Km`, `averageSpeedKmh`) → `200 OK`
  - **Thông số vận hành:** không gửi trường = giữ nguyên; gửi `null` tường minh = xóa về chưa khai báo (cùng cách với `assignedStopId`); kiểm tra khoảng như khi thêm xe. Đổi hai trường này luôn được phép, kể cả khi xe đang gắn chuyến.
  - **Tắt xe** (`isActive = false`) luôn được phép; response có `activeTripCount` để giao diện cảnh báo; xe tắt bị chặn công bố và `start-boarding` (`BR-04`).
  - **Đổi `assignedStopId`** (kể cả trạm ↔ dự phòng) khi xe còn chuyến `DRAFT`/`OPEN`/`LOCKED`/`BOARDING` → `400 VALIDATION_ERROR`.
  - **Giảm `capacity`** nhỏ hơn `bookedSeats` trên chuyến `OPEN`/`LOCKED`/`BOARDING` hoặc nhỏ hơn `trip.capacity` trên chuyến `DRAFT` → `400 VALIDATION_ERROR`.
  - **Sửa `licensePlate`/`color`** khi xe đang gắn chuyến `LOCKED`/`BOARDING` → `409 INVALID_STATE_TRANSITION`. Kiểm tra trùng `licensePlate` và `assignedStop.isCampus = false`.

### 6.2. Tạo chuyến mới (bản nháp hoặc công bố ngay)
- **Endpoint:** `POST /admin/trips`
- **Role:** `ADMIN`
- **Request Body:**
```json
{
  "serviceDate": "2026-12-01",
  "slotKey": "SLOT_1_MORNING",
  "direction": "TO_CAMPUS",
  "originStopId": "uuid-ktx",
  "destinationStopId": "uuid-fptu",
  "departureTime": "2026-12-01T06:15:00+07:00",
  "vehicleId": "uuid-vehicle-1",
  "capacity": 45,
  "publishNow": false
}
```
- **`publishNow`** (mặc định `false`): `false` → tạo **`DRAFT`** (chỉ cần `departureTime > now`); `true` → tạo thẳng `OPEN`, yêu cầu thêm `now < departureTime - 12 giờ` (quá mốc → `422 BOOKING_WINDOW_CLOSED`).
- **Response `201 Created`:** Trả về chi tiết chuyến mới (`status = DRAFT` hoặc `OPEN`, `availableSeats = capacity`, kèm object `vehicle`).
- **Ràng buộc xe & sức chứa (`BR-04`):** `vehicleId` bắt buộc; xe phải tồn tại (`404`), đang hoạt động (`isActive = true`), `vehicle.assignedStopId` phải là `null` (xe dự phòng) hoặc trùng trạm ngoài trường của tuyến (`400 VALIDATION_ERROR` nếu sai), và chưa chạy chuyến nào chưa hủy (kể cả `DRAFT`) trong cùng `(serviceDate, slotKey, direction)` (`409 VEHICLE_CONFLICT`, bắt cả khi 2 request song song nhờ unique index). Nếu không truyền `capacity` thì tự lấy `vehicle.capacity`; nếu truyền thì bắt buộc `1 <= capacity <= vehicle.capacity` (`400 VALIDATION_ERROR` nếu vượt sức chứa xe).
- **Ràng buộc giờ theo Slot (`BR-03`):** `slotKey` phải thuộc 4 khung ca cấu hình trong hệ thống (`SLOT_1_MORNING` `07:00–09:15`, `SLOT_2_MORNING` `09:30–11:45`, `SLOT_3_AFTERNOON` `12:30–14:45`, `SLOT_4_EVENING` `15:00–17:15`). `departureTime` (tính theo `+07:00`) phải nằm trong `[slotStart - 90p, slotStart - 30p]` với `TO_CAMPUS`, hoặc `[slotEnd + 15p, slotEnd + 60p]` với `FROM_CAMPUS` — sai trả `400 VALIDATION_ERROR`.

| `slotKey` | Giờ ca | `TO_CAMPUS` | `FROM_CAMPUS` |
| :--- | :--- | :--- | :--- |
| `SLOT_1_MORNING` | 07:00–09:15 | 05:30–06:30 | 09:30–10:15 |
| `SLOT_2_MORNING` | 09:30–11:45 | 08:00–09:00 | 12:00–12:45 |
| `SLOT_3_AFTERNOON` | 12:30–14:45 | 11:00–12:00 | 15:00–15:45 |
| `SLOT_4_EVENING` | 15:00–17:15 | 13:30–14:30 | 17:30–18:15 |

### 6.2b. Vòng đời bản nháp (`DRAFT`) — Sửa, Xóa, Công bố
- **Sửa bản nháp:** `PUT /admin/trips/{tripId}` (`ADMIN`) — thay toàn bộ thông tin (`serviceDate`, `slotKey`, `direction`, `originStopId`, `destinationStopId`, `departureTime`, `vehicleId`, `capacity`) với cùng ràng buộc như `POST` (kiểm tra lại trùng xe, trừ chính chuyến này). Chỉ chuyến `DRAFT`; khác `DRAFT` → `409 INVALID_STATE_TRANSITION`. Trả `200 OK` (`TripSummaryResponse`).
- **Xóa bản nháp:** `DELETE /admin/trips/{tripId}` (`ADMIN`) → `204 No Content`; xóa hẳn khỏi DB và giải phóng xe ngay. Chỉ chuyến `DRAFT` (khác → `409 INVALID_STATE_TRANSITION`).
- **Công bố một chuyến:** `POST /admin/trips/{tripId}/publish` (`ADMIN`) → `200 OK`, chuyển `DRAFT → OPEN`. Yêu cầu `now < departureTime - 12 giờ` (quá mốc → `422 BOOKING_WINDOW_CLOSED`) và trạm + xe `isActive = true` (không → `400 VALIDATION_ERROR`); chuyến không phải `DRAFT` → `409 INVALID_STATE_TRANSITION`.
- **Công bố tất cả bản nháp trong ngày:** `POST /admin/trips/publish-day` (`ADMIN`, body `{ "serviceDate": "YYYY-MM-DD" }`) → `200 OK`. Chạy trong **một transaction, tất cả hoặc không**: validate mọi chuyến `DRAFT` của ngày đó trước khi ghi. Có chuyến quá mốc `T - 12 giờ` → `422 BOOKING_WINDOW_CLOSED`; nếu không và có trạm/xe `isActive = false` → `400 VALIDATION_ERROR`. Lỗi luôn kèm `error.details.failures = [{ "tripCode": "...", "reason": "WINDOW_CLOSED" | "STOP_INACTIVE" | "VEHICLE_INACTIVE" }]` liệt kê **đủ** chuyến lỗi; khi lỗi, không chuyến nào đổi trạng thái.
- **Mã lỗi chung:** `400`, `401`, `403 FORBIDDEN_ROLE`, `404 RESOURCE_NOT_FOUND`, `409 INVALID_STATE_TRANSITION`, `409 VEHICLE_CONFLICT`, `422 BOOKING_WINDOW_CLOSED`.

### 6.3. Cập nhật giờ chạy / sức chứa, Đổi xe hoặc Hủy chuyến
> Việc được phép ở từng trạng thái theo **ma trận sửa chuyến** ở `BR-18` (`DRAFT` dùng `PUT`/`DELETE` ở §6.2b).

- **Đổi giờ chạy / sức chứa:** `PATCH /admin/trips/{tripId}` (`ADMIN`)
```json
{
  "departureTime": "2026-12-01T06:30:00+07:00",
  "capacity": 40,
  "reason": "Xe bảo trì nhẹ, lùi giờ xuất phát 15 phút"
}
```
  - **Trường:** `departureTime?`, `capacity?`, `reason?` — cần ít nhất 1 trường (`400 VALIDATION_ERROR` nếu rỗng). `reason` (≤ 500 ký tự) bắt buộc **khi và chỉ khi** `departureTime` khác giờ cũ; gửi đúng giờ cũ = không đổi (không thông báo, không reset nhắc).
  - **Đổi giờ — mọi trạng thái:** cùng `serviceDate` theo giờ Việt Nam (`+07:00`), nằm trong khung giờ hợp lệ của `(slotKey, direction)` (`BR-03`); reset `reminderSentAt = null`; gửi `TRIP_RESCHEDULED`.
  - **`OPEN`:** thêm điều kiện `now < departureTime_mới - 12 giờ` (không → `400 VALIDATION_ERROR`, vì sinh viên đang giữ vé sẽ mất quyền hủy ngoài ý muốn). Sửa `capacity` được khi `bookedSeats <= capacity <= vehicle.capacity` (`400` nếu sai); tăng ghế khi `now < T - 12 giờ` và có `WAITLISTED` → đẩy hàng chờ theo `BR-14`.
  - **`LOCKED`:** chỉ cho dời **trễ hơn** (`departureTime_mới > departureTime_cũ`, sớm hơn → `400 VALIDATION_ERROR`); chuyến **giữ `LOCKED`** (không mở lại, nút Hủy vé vẫn khóa); thông báo nêu rõ danh sách đã chốt, không hủy vé được. Sửa `capacity` → `409 INVALID_STATE_TRANSITION`.
  - **`BOARDING`**, **`DRAFT`**, **`COMPLETED`**, **`CANCELLED`:** `409 INVALID_STATE_TRANSITION`.
  - **Response `200 OK`:** Trả về chi tiết chuyến sau khi cập nhật (`TripSummaryResponse`).
  - **Mã lỗi:** `400 VALIDATION_ERROR`, `401 UNAUTHORIZED`, `403 FORBIDDEN_ROLE`, `404 RESOURCE_NOT_FOUND`, `409 INVALID_STATE_TRANSITION`.
- **Đổi xe chạy chuyến:** `PATCH /admin/trips/{tripId}/vehicle` (`ADMIN`)
```json
{
  "vehicleId": "uuid-vehicle-2",
  "reason": "Xe 51B-123.45 báo bảo trì đột xuất, đổi sang xe 51B-678.90"
}
```
  - **Ràng buộc:** `reason` bắt buộc (tối đa 500 ký tự). Chỉ đổi được chuyến `OPEN`, `LOCKED` hoặc `BOARDING` (`DRAFT`/`COMPLETED`/`CANCELLED` → `409 INVALID_STATE_TRANSITION`; `DRAFT` dùng `PUT`). Xe mới phải tồn tại (`404`), đang hoạt động (`isActive = true`), là xe dự phòng hoặc thuộc trạm ngoài trường của tuyến, và `newVehicle.capacity >= bookedSeats` (`trip.capacity - trip.availableSeats`, áp dụng thống nhất mọi trạng thái; sai → `400 VALIDATION_ERROR`); nếu xe mới đã gắn chuyến chưa hủy khác trong cùng `(serviceDate, slotKey, direction)` → `409 VEHICLE_CONFLICT`. Chuyến cũ `vehicleId = null` vẫn đổi được.
  - **Hiệu ứng:** Khóa dòng trip (`FOR UPDATE`), cập nhật `vehicleId`, `vehicleLabel`, `capacity = newVehicle.capacity`, `availableSeats = newVehicle.capacity - bookedSeats`; **chỉ khi** chuyến đang `OPEN` và `now < T - 12 giờ`, dư ghế mới và có `WAITLISTED` thì đẩy hàng chờ theo `BR-14`. Ở `LOCKED`/`BOARDING`, `availableSeats` tăng nhưng **không** đẩy ai và **không** mở đặt chỗ (đặt vé mới vẫn `422`). Gửi `TRIP_VEHICLE_CHANGED` cho toàn bộ vé active (`CONFIRMED`/`WAITLISTED`) trong cùng transaction.
  - **Response `200 OK`:** Trả về chi tiết chuyến sau khi đổi xe (`TripSummaryResponse`).
  - **Mã lỗi:** `400 VALIDATION_ERROR`, `401 UNAUTHORIZED`, `403 FORBIDDEN_ROLE`, `404 RESOURCE_NOT_FOUND`, `409 INVALID_STATE_TRANSITION`, `409 VEHICLE_CONFLICT`.
- **Hủy chuyến:** `POST /admin/trips/{tripId}/cancel` (`ADMIN`)
```json
{
  "reason": "Điều chỉnh lịch xe do mưa bão"
}
```
  - **Ràng buộc:** `reason` bắt buộc (tối đa 500 ký tự). Chỉ hủy được chuyến `OPEN`, `LOCKED` hoặc `BOARDING` (`DRAFT` dùng Xóa; `COMPLETED` / `CANCELLED` → `409 INVALID_STATE_TRANSITION`). Toàn bộ vé `CONFIRMED` và `WAITLISTED` chuyển `CANCELLED` (`cancelledAt`), không tính `NoShowViolation`; vé `BOARDED`/`NO_SHOW` giữ nguyên.
  - **Response `200 OK`:** Trả về chi tiết chuyến sau khi hủy (`TripSummaryResponse`, `status = CANCELLED`, `waitlistCount = 0`).
  - **Mã lỗi:** `400 VALIDATION_ERROR`, `401 UNAUTHORIZED`, `403 FORBIDDEN_ROLE`, `404 RESOURCE_NOT_FOUND`, `409 INVALID_STATE_TRANSITION`.
- **Hiệu ứng:** Tạo `Notification` (`TRIP_RESCHEDULED`, `TRIP_VEHICLE_CHANGED` hoặc `TRIP_CANCELLED`) cho toàn bộ sinh viên có vé active trên chuyến (`BR-18`, `BR-23`).

### 6.4. Xem vi phạm No-Show & Gỡ khóa ngoại lệ
- **Tìm sinh viên:** `GET /admin/students?search=<text>` (`ADMIN`) → `200 OK`, mảng tối đa 20 sinh viên sắp xếp theo `fullName`, mỗi phần tử gồm `id`, `fullName`, `email`, `studentCode`, `bookingBannedUntil`. Tìm không phân biệt hoa/thường theo chuỗi con của `email`, `fullName` hoặc `studentCode`, chỉ trả user có vai trò `STUDENT`. `search` bắt buộc, tối thiểu 2 ký tự (sau khi cắt khoảng trắng); thiếu hoặc ngắn hơn ⇒ `400 VALIDATION_ERROR`. Mã lỗi: `400`, `401`, `403 FORBIDDEN_ROLE`.
- **Xem vi phạm của sinh viên:** `GET /admin/students/{studentId}/violations` (`ADMIN`) → `200 OK`
  - Trả về `studentId`, `fullName`, `studentCode`, `bookingBannedUntil` và `violations` (`id`, `bookingId`, `tripId`, `tripCode`, `occurredAt`) sắp xếp mới nhất trước.
  - Tài khoản không tồn tại hoặc không phải `STUDENT` → `404 RESOURCE_NOT_FOUND`.
- **Gỡ khóa đặt chỗ:** `POST /admin/students/{studentId}/unban` (`ADMIN`)
```json
{
  "reason": "Sinh viên cung cấp xác nhận xe gặp sự cố / khiếu nại hợp lệ"
}
```
  - **Ràng buộc:** `reason` bắt buộc (tối đa 500 ký tự), chỉ ghi vào log hệ thống kèm `adminId` và `studentId` (chưa lưu DB); gỡ khóa cho sinh viên không đang bị khóa vẫn trả `200 OK` (idempotent) và giữ nguyên các bản ghi `NoShowViolation`.
  - **Response `200 OK`:** `{ "studentId": "...", "bookingBannedUntil": null }` (`BR-22`).
  - **Mã lỗi:** `400 VALIDATION_ERROR`, `401 UNAUTHORIZED`, `403 FORBIDDEN_ROLE`, `404 RESOURCE_NOT_FOUND`.

### 6.5. Gợi ý đổi xe (`BR-29`, `BR-30`)
- **Endpoint:** `GET /admin/vehicle-suggestions?serviceDate=YYYY-MM-DD` (`ADMIN`) → `200 OK`
  - **Tham số:** `serviceDate` bắt buộc, đúng định dạng ngày; thiếu hoặc sai → `400 VALIDATION_ERROR`.
  - **Tính theo yêu cầu, không lưu:** không đổi dữ liệu nào; gọi lại có thể ra kết quả khác khi hàng chờ hoặc đội xe thay đổi.
```json
{
  "success": true,
  "data": [
    {
      "tripId": "uuid-trip",
      "tripCode": "TRIP-20261210-0600-VH",
      "kind": "FUEL_SAVING",
      "currentVehicle": { "id": "uuid-v1", "name": "F-Bus 45 chỗ", "licensePlate": "51B-123.45", "capacity": 45 },
      "suggestedVehicle": { "id": "uuid-v2", "name": "F-Bus 16 chỗ", "licensePlate": "51B-678.90", "capacity": 16 },
      "reason": "Chuyến có 7 vé; xe 16 chỗ vẫn chừa 9 ghế cho người đặt thêm.",
      "estimatedSavingVnd": 88000,
      "comparison": {
        "before": {
          "vehicle": { "id": "uuid-v1", "name": "F-Bus 45 chỗ", "licensePlate": "51B-123.45", "capacity": 45 },
          "confirmedCount": 7, "waitlistedCount": 0, "servedCount": 7, "unservedCount": 0,
          "fuelCostVnd": 154000, "estimatedArrivalTime": "2026-12-10T06:35:00+07:00"
        },
        "after": {
          "vehicle": { "id": "uuid-v2", "name": "F-Bus 16 chỗ", "licensePlate": "51B-678.90", "capacity": 16 },
          "confirmedCount": 7, "waitlistedCount": 0, "servedCount": 7, "unservedCount": 0,
          "fuelCostVnd": 66000, "estimatedArrivalTime": "2026-12-10T06:35:00+07:00"
        },
        "delta": { "servedCount": 0, "fuelCostVnd": -88000, "etaMinutes": 0 },
        "etaWarning": null
      }
    },
    {
      "tripId": "uuid-trip-2",
      "tripCode": "TRIP-20261210-0600-KTX",
      "kind": "NO_SOLUTION",
      "currentVehicle": { "id": "uuid-v3", "name": "F-Bus 16 chỗ", "licensePlate": "51B-111.22", "capacity": 16 },
      "suggestedVehicle": null,
      "reason": "Có 4 người chờ nhưng không còn xe trống đủ chỗ: thiếu 4 ghế.",
      "estimatedSavingVnd": null,
      "comparison": {
        "before": {
          "vehicle": { "id": "uuid-v3", "name": "F-Bus 16 chỗ", "licensePlate": "51B-111.22", "capacity": 16 },
          "confirmedCount": 16, "waitlistedCount": 4, "servedCount": 16, "unservedCount": 4,
          "fuelCostVnd": 52800, "estimatedArrivalTime": "2026-12-10T06:40:00+07:00"
        },
        "after": null,
        "delta": null,
        "etaWarning": null
      }
    }
  ]
}
```
  - **`kind`:** `WAITLIST_RESCUE` (có người chờ, xe lớn hơn cứu được; `estimatedSavingVnd = null`, `delta.fuelCostVnd` thường dương = chi phí tăng), `FUEL_SAVING` (xe nhỏ hơn rẻ xăng hơn; `estimatedSavingVnd` là **ước tính** tiền xăng tiết kiệm `= −delta.fuelCostVnd`) hoặc `NO_SOLUTION` (có người chờ nhưng không có xe cứu được, `BR-30`; `suggestedVehicle`, `estimatedSavingVnd`, `comparison.after`, `comparison.delta` đều `null`; không áp dụng được). Mỗi chuyến tối đa một mục; không có mục nào thì trả mảng rỗng.
  - **`comparison` (`BR-30`):** `before` = xe hiện tại, `after` = mô phỏng sau khi đổi sang xe gợi ý (cùng hiệu ứng `PATCH .../vehicle`: sức chứa mới, chỉ đẩy hàng chờ khi `OPEN` và trước `T − 12 giờ`). `delta` = `after − before` cho `servedCount`, `fuelCostVnd` (dương = tăng chi phí) và `etaMinutes` (số nguyên phút). `etaWarning` là chuỗi tiếng Việt khi giờ đến theo vận tốc xe lệch quá `Fleet:EtaWarnMinutes` (mặc định 10) so với `duration_seconds` của tuyến, ngược lại `null`. Tiền là **ước tính** (đồng, số nguyên).
  - **Quy tắc tính** (xe ứng viên, ngưỡng `Fleet:SeatHeadroomRatio` / `Fleet:MinSavingRatio` / `Fleet:FuelPricePerLiter` / `Fleet:EtaWarnMinutes`, gán xe cho nhóm `(serviceDate, slotKey, direction)`): xem `BR-29`, `BR-30`. Chuyến thiếu tuyến đã lưu, xe thiếu thông số vận hành bị bỏ qua.
  - **Áp dụng gợi ý:** gọi `PATCH /admin/trips/{tripId}/vehicle` (§6.3) với `vehicleId = suggestedVehicle.id` và `reason` bắt đầu "Gợi ý hệ thống: "; mọi ràng buộc, `409 VEHICLE_CONFLICT` và thông báo `TRIP_VEHICLE_CHANGED` do endpoint đó quyết định. Không có mã lỗi mới.
  - **Mã lỗi:** `400 VALIDATION_ERROR`, `401 UNAUTHORIZED`, `403 FORBIDDEN_ROLE`.

---

## 7. Nhóm API Thông báo In-app (`STUDENT`, `COORDINATOR`, `ADMIN`)

### 7.1. Lấy danh sách thông báo của tôi
- **Endpoint:** `GET /notifications/my?unreadOnly=false`
- **Role:** `STUDENT`, `COORDINATOR`, `ADMIN`
- **Response `200 OK`:**
```json
{
  "success": true,
  "data": {
    "unreadCount": 1,
    "items": [
      {
        "id": "uuid-noti-1",
        "type": "WAITLIST_PROMOTED",
        "title": "Bạn đã được đẩy lên có chỗ chính thức",
        "message": "Chuyến FB-20261201-M1-01 vừa có ghế trống và bạn đã được tự động chuyển sang ĐÃ CÓ CHỖ. Nếu không còn nhu cầu đi, vui lòng bấm Hủy trước mốc chốt danh sách (12 giờ trước giờ chạy) để nhường chỗ cho người đứng sau.",
        "relatedTripId": "uuid-trip-1",
        "relatedBookingId": "uuid-booking-2",
        "isRead": false,
        "createdAt": "2026-11-30T18:00:00+07:00"
      }
    ]
  }
}
```

### 7.2. Đánh dấu đã đọc
- **Đánh dấu 1 thông báo:** `PATCH /notifications/{notificationId}/read` → `200 OK` (`isRead: true`)
- **Đánh dấu tất cả đã đọc:** `POST /notifications/read-all` → `200 OK` (`unreadCount: 0`)
- **Ràng buộc (`BR-24`):** chỉ thao tác trên thông báo của chính mình. Thông báo của người khác ⇒ `403 FORBIDDEN_ROLE`; không tồn tại ⇒ `404 RESOURCE_NOT_FOUND`. Đánh dấu một thông báo đã đọc là idempotent (gọi lại vẫn `200`); `read-all` chỉ ảnh hưởng thông báo của người gọi. `unreadCount` trong `GET /notifications/my` luôn là tổng số chưa đọc, không phụ thuộc `unreadOnly`.

# 05. API SPECIFICATION — Hợp đồng RESTful API (`FBus_J7`)

## 1. Quy ước chung

- **Base URL:** `/api/v1`
- **Content-Type:** `application/json; charset=utf-8`
- **Xác thực & Phân quyền:** Mọi endpoint đều yêu cầu thông tin người dùng đã xác thực (ví dụ `Authorization: Bearer <token>`), từ đó backend xác định `currentUser.id` và `currentUser.role` (`STUDENT` | `COORDINATOR` | `ADMIN`).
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
| `401` | `UNAUTHORIZED` | Chưa đăng nhập hoặc token không hợp lệ. |
| `403` | `FORBIDDEN_ROLE` | Sai vai trò (ví dụ `STUDENT` hoặc `COORDINATOR` gọi API dành riêng cho `ADMIN`). |
| `403` | `BOOKING_BANNED` | Sinh viên đang bị khóa đặt chỗ do vi phạm `NO_SHOW` (`BR-05`, `BR-22`). |
| `404` | `RESOURCE_NOT_FOUND` | Không tìm thấy chuyến, vé, trạm hoặc thông báo. |
| `409` | `TRIP_FULL` | Hết ghế trống khi `joinWaitlistIfFull = false` (`BR-07`). |
| `409` | `TARGET_TRIP_FULL` | Chuyến đích đã hết chỗ khi thực hiện Đổi chuyến (`BR-10`). |
| `409` | `SLOT_CONFLICT` | Đã có 1 vé active ở cùng `(serviceDate, slotKey, direction)` (`BR-09`). |
| `409` | `INVALID_STATE_TRANSITION` | Trạng thái chuyến hoặc vé không hợp lệ cho thao tác (`BR-15`, `BR-18`, `BR-19`). |
| `422` | `BOOKING_WINDOW_CLOSED` | Chuyến không ở trạng thái `OPEN` hoặc đã quá mốc `T - 30 phút` (`BR-06`). |
| `422` | `CANCELLATION_WINDOW_CLOSED` | Đã vào trong khoảng 30 phút trước giờ chạy, khóa hủy vé (`BR-12`). |
| `422` | `OFFER_EXPIRED` | Quá hạn 5 phút xác nhận Offer (`BR-15`, `BR-16`). |
| `500` | `INTERNAL_ERROR` | Lỗi hệ thống ngoài dự kiến; không trả chi tiết kỹ thuật cho client. |

---

## 2. Nhóm API Danh mục & Tra cứu Chuyến (Chung / Sinh viên)

### 2.1. Lấy danh sách điểm tập kết (`Stops`)
- **Endpoint:** `GET /stops`
- **Role:** `STUDENT`, `COORDINATOR`, `ADMIN`
- **Response `200 OK`:**
```json
{
  "success": true,
  "data": [
    { "id": "uuid-fptu", "code": "FPTU_HCM", "name": "Đại học FPT TP.HCM", "isCampus": true },
    { "id": "uuid-vh", "code": "VINHOMES", "name": "Trạm xe bus Vinhomes Grand Park", "isCampus": false },
    { "id": "uuid-ktx", "code": "KTX_DHQG", "name": "Trạm xe bus KTX ĐHQG TP.HCM", "isCampus": false },
    { "id": "uuid-gtvt", "code": "DH_GTVT", "name": "Trạm xe bus ĐH Giao thông Vận tải", "isCampus": false }
  ]
}
```

### 2.2. Tra cứu chuyến theo ngày, chiều & điểm đón
- **Endpoint:** `GET /trips`
- **Role:** `STUDENT`, `COORDINATOR`, `ADMIN`
- **Query Params:**
  - `date` (required, `YYYY-MM-DD`)
  - `direction` (optional: `TO_CAMPUS` | `FROM_CAMPUS`)
  - `originStopId` (optional: `UUID`)
  - `destinationStopId` (optional: `UUID`)
  - `slotKey` (optional: `STRING`)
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
      "departureTime": "2026-12-01T06:45:00+07:00",
      "vehicleLabel": "F-Bus 01 (51B-123.45)",
      "capacity": 45,
      "availableSeats": 3,
      "waitlistCount": 0,
      "status": "OPEN",
      "myBooking": null
    }
  ]
}
```

---

## 3. Nhóm API Đặt chỗ, Hàng chờ & Đổi chuyến (`STUDENT`)

### 3.1. Đăng ký chỗ trên chuyến (Hỗ trợ concurrency ghế cuối)
- **Endpoint:** `POST /trips/{tripId}/bookings`
- **Role:** `STUDENT`
- **Request Body:**
```json
{
  "joinWaitlistIfFull": true
}
```
- **Xử lý đồng thời (`BR-07`):**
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
    "offerExpiresAt": null,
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
    "offerExpiresAt": null,
    "createdAt": "2026-11-30T20:00:00+07:00"
  }
}
```

### 3.2. Xem danh sách vé của tôi (Màn hình vé)
- **Endpoint:** `GET /bookings/my`
- **Role:** `STUDENT`
- **Query Params:** `statusGroup` (optional: `ACTIVE` | `HISTORY`)
- **Response `200 OK`:** Trả về danh sách vé kèm thông tin chuyến, `status` (`CONFIRMED`, `WAITLISTED`, `OFFERED`, ...), `waitlistPosition` (tính động cho `WAITLISTED`), `offerExpiresAt` (nếu `OFFERED`), và cờ `canCancel` (`now < T - 30m`).

### 3.3. Hủy vé đã đăng ký (Trước hạn 30 phút)
- **Endpoint:** `POST /bookings/{bookingId}/cancel`
- **Role:** `STUDENT` (chủ sở hữu vé)
- **Logic:** Kiểm tra `now < T - 30 phút` (`BR-12`). Nếu vé đang `CONFIRMED`, tìm người `WAITLISTED` có `queueSeq` nhỏ nhất và đẩy sang `OFFERED` (5 phút) kèm tạo Notification (`BR-14`); nếu không có ai chờ thì tăng `availableSeats`.
- **Response `200 OK`:**
```json
{
  "success": true,
  "data": {
    "bookingId": "uuid-booking-1",
    "status": "CANCELLED",
    "cancelledAt": "2026-12-01T06:00:00+07:00"
  }
}
```

### 3.4. Chấp nhận / Từ chối Offer hàng chờ (Trong 5 phút)
- **Endpoint:** `POST /bookings/{bookingId}/offer-response`
- **Role:** `STUDENT` (chủ sở hữu vé)
- **Request Body:**
```json
{
  "action": "ACCEPT"
}
```
  *(Giá trị `action`: `"ACCEPT"` | `"DECLINE"`)*
- **Logic:**
  - Nếu `ACCEPT`: kiểm tra `status == OFFERED`, `now <= offerExpiresAt`, và không bị ban → chuyển `CONFIRMED`.
  - Nếu `DECLINE`: chuyển `DECLINED`; nếu `now < T - 15 phút` và còn người chờ kế tiếp → đẩy Offer 5 phút cho người tiếp theo (`BR-16`).
- **Response `200 OK`:** Trả về trạng thái vé mới (`CONFIRMED` hoặc `DECLINED`).

### 3.5. Đổi chuyến cùng khung slot
- **Endpoint:** `POST /bookings/{bookingId}/switch-trip`
- **Role:** `STUDENT` (chủ sở hữu vé)
- **Request Body:**
```json
{
  "targetTripId": "uuid-trip-2"
}
```
- **Logic (`BR-10`, `BR-11`):**
  - Kiểm tra cùng `(serviceDate, slotKey, direction)`, cả chuyến cũ và chuyến mới đang `OPEN` và `now < T - 30 phút`.
  - Kiểm tra chuyến đích phải có `availableSeats > 0` (nếu hết chỗ → trả `409 TARGET_TRIP_FULL`, không cho đổi sang waitlist).
  - Thực hiện trong 1 transaction: trừ ghế chuyến mới + tạo vé mới `CONFIRMED`, chuyển vé cũ sang `CANCELLED` và giải phóng/đẩy waitlist cho chuyến cũ.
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

## 4. Nhóm API Điều phối viên trực bến (`COORDINATOR`)

> Điều phối viên chỉ thực hiện tác nghiệp tại điểm đón: xem danh sách, bắt đầu đón khách, điểm danh, đối chiếu sức chứa và hoàn tất chuyến.

### 4.1. Xem riêng Danh sách có chỗ & Danh sách chờ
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
      "offeredCount": 0,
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

### 4.2. Bắt đầu đón khách & Điểm danh từng sinh viên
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

### 4.3. Hoàn tất chuyến & Chốt No-Show
- **Endpoint:** `POST /coordinator/trips/{tripId}/complete`
- **Role:** `COORDINATOR`
- **Logic (`BR-20`, `BR-21`):**
  1. Chuyển mọi vé `CONFIRMED` còn lại trên chuyến sang `NO_SHOW`.
  2. Chuyển chuyến sang `COMPLETED`.
  3. Tạo `NoShowViolation` cho từng vé `NO_SHOW`; kiểm tra ngưỡng `>= 3` lần trong `30 ngày` → cập nhật `booking_banned_until` và gửi thông báo `NO_SHOW_WARNING` / `BOOKING_RESTRICTED`.
- **Response `200 OK`:** Trả về tổng kết chuyến (`boardedCount`, `noShowCount`, `capacity`).

---

## 5. Nhóm API Quản trị viên / Điều hành (`ADMIN`)

### 5.1. Tạo & Cập nhật điểm tập kết (`Stops`)
- **Tạo trạm mới:** `POST /admin/stops` (`code`, `name`, `address`, `isCampus`) → `201 Created`
- **Cập nhật / Tắt trạm:** `PATCH /admin/stops/{stopId}` (`name`, `address`, `isActive`) → `200 OK`

### 5.2. Mở đăng ký chuyến mới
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
  "departureTime": "2026-12-01T06:45:00+07:00",
  "capacity": 45,
  "vehicleLabel": "F-Bus 01 (51B-123.45)"
}
```
- **Response `201 Created`:** Trả về chi tiết chuyến mới (`status = OPEN`, `availableSeats = capacity`).

### 5.3. Cập nhật giờ chạy hoặc Hủy chuyến
- **Đổi giờ chạy:** `PATCH /admin/trips/{tripId}`
```json
{
  "departureTime": "2026-12-01T07:00:00+07:00",
  "reason": "Xe bảo trì nhẹ, lùi giờ xuất phát 15 phút"
}
```
- **Hủy chuyến:** `POST /admin/trips/{tripId}/cancel`
```json
{
  "reason": "Điều chỉnh lịch xe do mưa bão"
}
```
- **Hiệu ứng:** Tạo `Notification` (`TRIP_RESCHEDULED` hoặc `TRIP_CANCELLED`) cho toàn bộ sinh viên có vé active trên chuyến (`BR-18`, `BR-23`).

### 5.4. Xem vi phạm No-Show & Gỡ khóa ngoại lệ
- **Xem vi phạm của sinh viên:** `GET /admin/students/{studentId}/violations` → `200 OK` (trả về danh sách `NoShowViolation` và `bookingBannedUntil`).
- **Gỡ khóa đặt chỗ:** `POST /admin/students/{studentId}/unban`
```json
{
  "reason": "Sinh viên cung cấp xác nhận xe gặp sự cố / khiếu nại hợp lệ"
}
```
- **Response `200 OK`:** Đặt `bookingBannedUntil = null` (`BR-22`).

---

## 6. Nhóm API Thông báo In-app (`STUDENT`, `COORDINATOR`, `ADMIN`)

### 6.1. Lấy danh sách thông báo của tôi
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
        "type": "WAITLIST_OFFER_RECEIVED",
        "title": "Bạn có chỗ trống từ hàng chờ",
        "message": "Chuyến FB-20261201-M1-01 vừa có ghế trống. Vui lòng xác nhận trong vòng 5 phút.",
        "relatedTripId": "uuid-trip-1",
        "relatedBookingId": "uuid-booking-2",
        "isRead": false,
        "createdAt": "2026-12-01T06:00:00+07:00"
      }
    ]
  }
}
```

### 6.2. Đánh dấu đã đọc
- **Đánh dấu 1 thông báo:** `PATCH /notifications/{notificationId}/read` → `200 OK` (`isRead: true`)
- **Đánh dấu tất cả đã đọc:** `POST /notifications/read-all` → `200 OK` (`unreadCount: 0`)

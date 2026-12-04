# 06. IMPLEMENTATION PLAN — Kế hoạch triển khai & Ma trận truy vết (`FBus_J7`)

> Tài liệu này dùng để nhóm kỹ thuật (Backend / Frontend / QA) phân chia giai đoạn code và kiểm thử theo đúng thứ tự phụ thuộc nghiệp vụ mà không phụ thuộc vào tech stack cụ thể.

---

## 1. Lộ trình triển khai theo giai đoạn (Phased Delivery)

### Phase 1: Nền tảng & Luồng đặt chỗ cốt lõi (MVP Core)
**Mục tiêu:** Đảm bảo người dùng đăng nhập và được phân quyền đúng vai trò, sinh viên tra được chuyến, đặt được vé an toàn khi đồng thời đặt ghế cuối, và Admin tạo/mở được chuyến.
1. **Xác thực & Phân quyền RBAC (`ALL ACTORS`):**
   - Đăng nhập Google (`POST /auth/google`), tự tạo tài khoản `STUDENT` cho email mới, giữ nguyên vai trò `COORDINATOR`/`ADMIN` đã seed và liên kết `google_subject` (`BR-25`, `BR-26`).
   - Phát hành JWT chứa `sub` + `role`, bảo vệ toàn bộ endpoint theo đúng ma trận phân quyền RBAC (`BR-27`); bật `POST /auth/dev-login` chỉ trong `Development`.
2. **Master Data & Trip Management (`ADMIN`):**
   - Seed dữ liệu các điểm tập kết cố định (`FPTU_HCM`, `VINHOMES`, `KTX_DHQG`, `DH_GTVT`) và tài khoản mẫu `STUDENT` / `COORDINATOR` / `ADMIN`.
   - API quản lý trạm (`POST/PATCH /admin/stops`), mở chuyến (`POST /admin/trips`) & tra cứu chuyến (`GET /stops`, `GET /trips`).
3. **Core Booking & Concurrency:**
   - Ràng buộc 1 vé active trên cùng `(serviceDate, slotKey, direction)` (`BR-09`) và giới hạn đặt trước tối đa **1 tháng (30 ngày)**, trước mốc chốt danh sách **12 giờ** (`BR-06`).
   - API đặt chỗ (`POST /trips/{tripId}/bookings`) với transaction / locking xử lý đồng thời ghế cuối (`BR-07`).
   - API xem vé cá nhân (`GET /bookings/my`) kèm cờ `canCancel` (`now < T - 12 giờ`).
4. **Kiểm thử bắt buộc Phase 1:**
   - Test xác thực & RBAC: thiếu/sai/hết hạn token hoặc Google ID Token sai → `401 UNAUTHORIZED`; gọi API sai vai trò → `403 FORBIDDEN_ROLE`; email mới không tự nâng quyền lên `ADMIN`/`COORDINATOR`.
   - Test cửa sổ đặt chỗ: đặt chuyến quá `30 ngày` (1 tháng) hoặc đã qua mốc `T - 12 giờ` → `422 BOOKING_WINDOW_CLOSED`.
   - Test đồng thời 2–10 request đặt ghế cuối cùng → đúng **1** `CONFIRMED`, các request còn lại vào `WAITLISTED` hoặc `409 TRIP_FULL`.
   - Test đặt 2 chuyến khác nhau nhưng cùng khung slot + chiều → chặn với `409 SLOT_CONFLICT`.

---

### Phase 2: Chốt danh sách 12 giờ, Tự động đẩy Hàng chờ & Đổi chuyến
**Mục tiêu:** Hoàn thiện vòng đời vé tự phục vụ cho sinh viên và tự động luân chuyển ghế trống theo hàng chờ FIFO.
1. **Hủy vé & Chốt danh sách trước 12 giờ:**
   - API hủy vé (`POST /bookings/{bookingId}/cancel`) kiểm tra chặt mốc `T - 12 giờ` (`BR-12`); từ `T - 12 giờ` trở đi nút Hủy bị vô hiệu hóa (`disabled`) và trả `422 CANCELLATION_WINDOW_CLOSED`.
2. **Tự động đẩy hàng chờ (`WAITLISTED → CONFIRMED`) & Thông báo nhắc hủy:**
   - Khi hủy vé `CONFIRMED` trước `T - 12 giờ`, tự động chọn người đầu `WAITLISTED` hợp lệ (bỏ qua nếu đang bị ban theo `BR-16`) đẩy thẳng lên `CONFIRMED` và sinh thông báo `WAITLIST_PROMOTED` (nhắc chủ động hủy trước `T - 12 giờ` nếu không còn nhu cầu đi để đẩy người sau lên — `BR-14`, `BR-15`).
   - **Background Job 1 (`TripLockWorker`):** Tại mốc `T - 12 giờ`, chuyển các chuyến `OPEN` sang `LOCKED` để chốt danh sách, đồng thời đóng các vé `WAITLISTED` còn lại sang `EXPIRED` và gửi thông báo `WAITLIST_EXPIRED` (`BR-17`).
3. **Đổi chuyến nguyên tử:**
   - API đổi chuyến (`POST /bookings/{bookingId}/switch-trip`) kiểm tra chuyến mới còn ghế trống, cả 2 chuyến đều trước `T - 12 giờ` và trong phạm vi `30 ngày` (`BR-06`, `BR-10`, `BR-11`).
4. **Kiểm thử bắt buộc Phase 2:**
   - Test hủy từ `T - 12 giờ` trở đi bị chặn `422 CANCELLATION_WINDOW_CLOSED`.
   - Test hủy vé `CONFIRMED` trước `T - 12 giờ` tự động đẩy đúng người có `queueSeq` nhỏ nhất lên `CONFIRMED` (bỏ qua người đang bị ban) và sinh thông báo `WAITLIST_PROMOTED`; nếu người đó tiếp tục hủy trước `T - 12 giờ` thì đẩy tiếp người kế tiếp.
   - Test `TripLockWorker` tại `T - 12 giờ` khóa chuyến sang `LOCKED` và chuyển toàn bộ `WAITLISTED` còn lại sang `EXPIRED`.
   - Test Đổi chuyến sang chuyến đầy bị chặn `409 TARGET_TRIP_FULL` và vé cũ không bị mất.

---

### Phase 3: Điểm danh Điều phối viên, Quản trị No-Show & Thông báo In-app
**Mục tiêu:** Khép kín vận hành tại trạm đón, tách bạch quyền Admin xử lý ngoại lệ và chống giữ chỗ ảo.
1. **Roster & Điểm danh (`COORDINATOR`):**
   - API xem danh sách tách biệt có chỗ / hàng chờ (`GET /coordinator/trips/{tripId}/roster`).
   - API bắt đầu đón (`start-boarding`), đánh dấu `BOARDED` / `NO_SHOW` (`attendance`), và đối chiếu sức chứa (`BR-19`).
2. **Chốt chuyến, Phạt No-Show & Gỡ khóa (`COORDINATOR` + `ADMIN`):**
   - API hoàn tất chuyến (`POST /coordinator/trips/{tripId}/complete`): chốt `NO_SHOW` hàng loạt, ghi `NoShowViolation`, kiểm tra ngưỡng `3 lần / 30 ngày` → tạm khóa `7 ngày` (`BR-20`, `BR-21`, `BR-22`).
   - API cho `ADMIN` xem vi phạm & gỡ khóa (`GET /admin/students/{id}/violations`, `POST .../unban`).
3. **Hệ thống In-app Notification:**
   - API thông báo (`GET /notifications/my`, `PATCH .../read`, `POST .../read-all`).
   - **Background Job 2 (`PickupReminderWorker`):** Quét các chuyến sắp chạy tại mốc `T - 45 phút` để tạo thông báo `PICKUP_REMINDER` cho các vé `CONFIRMED`.
   - Tích hợp sinh thông báo vào luồng đổi giờ/hủy chuyến của `ADMIN` (`BR-18`, `BR-23`).

---

### Phase 6: Trình diễn & Kiểm chứng gợi ý đổi xe
**Mục tiêu:** Đáp nhận xét của hội đồng (2026-12-04): giải thích được hệ quả của gợi ý đổi xe và kiểm chứng ở tình huống khó.
1. **So sánh trước/sau (`BR-30`):** `GET /admin/vehicle-suggestions` trả `comparison` (người được phục vụ, chi phí xăng, giờ đến trước/sau và chênh lệch); màn hình So sánh Trước/Sau trên trang Admin.
2. **Tình huống khó:** thiếu xe (`NO_SOLUTION`), nhiều chuyến cùng nhóm tranh một xe, giờ đến dự kiến lệch (`Fleet:EtaWarnMinutes`).
3. **Demo chạy lại được:** dữ liệu demo seed sẵn (kể cả tuyến), runbook và lệnh chạy lại test thuật toán + e2e; bằng chứng cấu hình/chạy MCP và quy trình AI.
4. **Test bắt buộc:** không gợi ý nào làm giảm `servedCount`; một xe không được gợi ý cho hai chuyến cùng nhóm; chuyến có hàng chờ mà không cứu được trả `NO_SOLUTION`; cảnh báo ETA đúng hai phía ngưỡng.

---

## 2. Ma trận truy vết (Traceability Matrix)

| Tính năng | User Story | Business Rules | API Endpoints chính |
| :--- | :--- | :--- | :--- |
| Đăng nhập Google & Phân quyền RBAC | `US-14`, `US-15` | `BR-25` – `BR-27` | `POST /auth/google`, `POST /auth/dev-login` *(Dev)* |
| Tra cứu điểm đón & chuyến | `US-01` | `BR-01` – `BR-03` | `GET /stops`, `GET /trips` |
| Đặt chỗ & Concurrency ghế cuối | `US-02`, `US-03` | `BR-05` – `BR-09` | `POST /trips/{tripId}/bookings`, `GET /bookings/my` |
| Hủy vé trước 12 giờ & Tự động đẩy hàng chờ | `US-03`, `US-04`, `US-05` | `BR-12` – `BR-17` | `POST /bookings/{bookingId}/cancel` |
| Đổi chuyến cùng khung slot | `US-06` | `BR-06`, `BR-09` – `BR-11` | `POST /bookings/{bookingId}/switch-trip` |
| Xem danh sách & Điểm danh (`COORDINATOR`) | `US-08`, `US-09` | `BR-18`, `BR-19` | `GET /coordinator/trips/{id}/roster`, `POST .../start-boarding`, `PATCH .../attendance` |
| Hoàn tất & Chốt No-Show (`COORDINATOR`) | `US-10` | `BR-20` – `BR-22` | `POST /coordinator/trips/{id}/complete` |
| Quản lý trạm, đội xe (kể cả xe dự phòng) & Tạo/Công bố bản nháp/Đổi giờ/Đổi xe/Hủy chuyến (`ADMIN`) | `US-11`, `US-12` | `BR-04`, `BR-14`, `BR-18`, `BR-23` | `POST/PATCH /admin/stops`, `GET/POST/PATCH /admin/vehicles`, `POST/PUT/PATCH/DELETE /admin/trips`, `POST .../publish`, `POST /admin/trips/publish-day`, `PATCH .../vehicle`, `POST .../cancel` |
| Bản đồ tuyến & Giờ đến dự kiến (tọa độ trạm, tuyến lưu sẵn) | `US-01`, `US-11` | `BR-28` | `GET /stops`, `GET /stops/routes`, `GET /trips` (`estimatedArrivalTime`), `POST/PATCH /admin/stops`, `POST /admin/stops/{stopId}/route/refresh` |
| Gợi ý đổi xe tối ưu chi phí (`ADMIN`) | `US-11` | `BR-29`, `BR-04`, `BR-12`, `BR-28` | `GET /admin/vehicle-suggestions`, `PATCH /admin/trips/{tripId}/vehicle`, `POST/PATCH /admin/vehicles` (thông số vận hành) |
| So sánh trước/sau & kiểm chứng gợi ý đổi xe (`ADMIN`) | `US-11` | `BR-30`, `BR-29`, `BR-14` | `GET /admin/vehicle-suggestions` (`comparison`, `NO_SOLUTION`), `PATCH /admin/trips/{tripId}/vehicle` |
| Xem vi phạm & Gỡ khóa (`ADMIN`) | `US-13` | `BR-22` | `GET /admin/students/{id}/violations`, `POST .../unban` |
| Thông báo trong ứng dụng | `US-07` | `BR-23`, `BR-24` | `GET /notifications/my`, `PATCH .../read`, `POST .../read-all` |

---

## 3. Các Background Jobs / Scheduled Tasks cần có
| Tên Job | Tần suất gợi ý | Nhiệm vụ chính |
| :--- | :--- | :--- |
| `TripLockWorker` | Mỗi 1 phút | Tìm `trips` có `status = OPEN` và `departure_time - 12h <= now` → chuyển `LOCKED` (chốt danh sách & khóa nút hủy); đóng toàn bộ vé `WAITLISTED` còn lại sang `EXPIRED` và gửi thông báo `WAITLIST_EXPIRED`. |
| `PickupReminderWorker` | Mỗi 5 phút | Tìm `trips` có `departure_time` nằm trong khoảng `45 phút` tới và `reminder_sent_at IS NULL` → sinh `PICKUP_REMINDER` cho các vé `CONFIRMED`, đồng thời cập nhật `reminder_sent_at = now`. |

---

## 4. Tiêu chí nghiệm thu toàn bộ hệ thống (Definition of Done cho Spec)
- Mọi endpoint nghiệp vụ được bảo vệ đúng vai trò RBAC (`401 UNAUTHORIZED` / `403 FORBIDDEN_ROLE`) và quyền sở hữu tài nguyên cá nhân; luồng đăng nhập Google không cho phép tự nâng quyền (`BR-25` – `BR-27`).
- Không tồn tại trạng thái bất biến bị phá vỡ: `available_seats >= 0`, `boarded_count <= confirmed_count <= capacity`.
- Hai request đồng thời vào ghế cuối luôn cho kết quả xác định (1 thắng, các request sau vào hàng chờ hoặc `409 TRIP_FULL`).
- Một sinh viên không bao giờ giữ quá 1 vé active trên cùng `(service_date, slot_key, direction)`.
- Mọi thao tác đặt chỗ, hủy vé, đổi chuyến đều tuân thủ chặt các mốc thời gian (đặt trước tối đa `30 ngày`, chốt danh sách & vô hiệu hóa nút hủy tại `T - 12 giờ`, tự động đẩy hàng chờ kèm thông báo nhắc hủy).

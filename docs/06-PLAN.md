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
   - Ràng buộc 1 vé active trên cùng `(serviceDate, slotKey, direction)` (`BR-09`).
   - API đặt chỗ (`POST /trips/{tripId}/bookings`) với transaction / locking xử lý đồng thời ghế cuối (`BR-07`).
   - API xem vé cá nhân (`GET /bookings/my`).
4. **Kiểm thử bắt buộc Phase 1:**
   - Test xác thực & RBAC: thiếu/sai/hết hạn token hoặc Google ID Token sai → `401 UNAUTHORIZED`; gọi API sai vai trò → `403 FORBIDDEN_ROLE`; email mới không tự nâng quyền lên `ADMIN`/`COORDINATOR`.
   - Test đồng thời 2–10 request đặt ghế cuối cùng → đúng **1** `CONFIRMED`, các request còn lại vào `WAITLISTED` hoặc `409 TRIP_FULL`.
   - Test đặt 2 chuyến khác nhau nhưng cùng khung slot + chiều → chặn với `409 SLOT_CONFLICT`.

---

### Phase 2: Hàng chờ 5 phút, Hủy trước 30 phút & Đổi chuyến
**Mục tiêu:** Hoàn thiện vòng đời vé tự phục vụ cho sinh viên và tự động luân chuyển ghế trống.
1. **Hủy vé & Khóa sát giờ:**
   - API hủy vé (`POST /bookings/{bookingId}/cancel`) kiểm tra chặt mốc `T - 30 phút` (`BR-12`).
2. **Waitlist Offer có TTL 5 phút:**
   - Khi hủy vé `CONFIRMED` trước `T - 30p`, phát `OFFERED` (`+5 phút`) cho người đứng đầu `WAITLISTED`.
   - API phản hồi Offer (`POST /bookings/{bookingId}/offer-response`) với `ACCEPT` / `DECLINE`.
   - **Background Job 1 (`OfferExpiryWorker`):** Quét các vé `OFFERED` quá `offer_expires_at` mỗi 15–30 giây → chuyển `EXPIRED` và đẩy tiếp cho người kế tiếp nếu `now < T - 15 phút` (`BR-16`).
   - **Background Job 2 (`TripLockWorker`):** Chuyển các chuyến `OPEN` sang `LOCKED` tại mốc `T - 30 phút` và đóng các vé `WAITLISTED` còn lại khi qua cửa sổ chờ (`BR-17`).
3. **Đổi chuyến nguyên tử:**
   - API đổi chuyến (`POST /bookings/{bookingId}/switch-trip`) kiểm tra chuyến mới còn ghế trống (`BR-10`, `BR-11`).
4. **Kiểm thử bắt buộc Phase 2:**
   - Test hủy sau `T - 30p` bị chặn `422`.
   - Test Offer hết 5p tự hết hạn và chuyển đúng sang `queueSeq` tiếp theo.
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
   - **Background Job 3 (`PickupReminderWorker`):** Quét các chuyến sắp chạy tại mốc `T - 45 phút` để tạo thông báo `PICKUP_REMINDER` cho các vé `CONFIRMED`.
   - Tích hợp sinh thông báo vào luồng đổi giờ/hủy chuyến của `ADMIN` (`BR-18`, `BR-23`).

---

## 2. Ma trận truy vết (Traceability Matrix)

| Tính năng | User Story | Business Rules | API Endpoints chính |
| :--- | :--- | :--- | :--- |
| Đăng nhập Google & Phân quyền RBAC | `US-14`, `US-15` | `BR-25` – `BR-27` | `POST /auth/google`, `POST /auth/dev-login` *(Dev)* |
| Tra cứu điểm đón & chuyến | `US-01` | `BR-01` – `BR-03` | `GET /stops`, `GET /trips` |
| Đặt chỗ & Concurrency ghế cuối | `US-02`, `US-03` | `BR-05` – `BR-09` | `POST /trips/{tripId}/bookings`, `GET /bookings/my` |
| Hủy vé trước 30 phút | `US-05` | `BR-12` | `POST /bookings/{bookingId}/cancel` |
| Hàng chờ & Offer 5 phút | `US-03`, `US-04` | `BR-13` – `BR-17` | `POST /bookings/{bookingId}/offer-response` |
| Đổi chuyến cùng khung slot | `US-06` | `BR-09` – `BR-11` | `POST /bookings/{bookingId}/switch-trip` |
| Xem danh sách & Điểm danh (`COORDINATOR`) | `US-08`, `US-09` | `BR-18`, `BR-19` | `GET /coordinator/trips/{id}/roster`, `POST .../start-boarding`, `PATCH .../attendance` |
| Hoàn tất & Chốt No-Show (`COORDINATOR`) | `US-10` | `BR-20` – `BR-22` | `POST /coordinator/trips/{id}/complete` |
| Quản lý trạm & Mở/Sửa/Hủy chuyến (`ADMIN`) | `US-11`, `US-12` | `BR-04`, `BR-18` | `POST/PATCH /admin/stops`, `POST/PATCH /admin/trips`, `POST .../cancel` |
| Xem vi phạm & Gỡ khóa (`ADMIN`) | `US-13` | `BR-22` | `GET /admin/students/{id}/violations`, `POST .../unban` |
| Thông báo trong ứng dụng | `US-07` | `BR-23`, `BR-24` | `GET /notifications/my`, `PATCH .../read`, `POST .../read-all` |

---

## 3. Các Background Jobs / Scheduled Tasks cần có
| Tên Job | Tần suất gợi ý | Nhiệm vụ chính |
| :--- | :--- | :--- |
| `OfferExpiryWorker` | Mỗi 15–30 giây | Tìm `bookings` có `status = OFFERED` và `offer_expires_at < now` → chuyển `EXPIRED`, gửi thông báo, đẩy Offer sang người tiếp theo nếu `now < T - 15p`. |
| `TripLockWorker` | Mỗi 1 phút | Tìm `trips` có `status = OPEN` và `departure_time - 30m <= now` → chuyển `LOCKED`; đóng `WAITLISTED` còn lại khi qua `T - 15p` (hoặc khi chuyển `BOARDING`). |
| `PickupReminderWorker` | Mỗi 5 phút | Tìm `trips` có `departure_time` nằm trong khoảng `45 phút` tới và `reminder_sent_at IS NULL` → sinh `PICKUP_REMINDER` cho các vé `CONFIRMED`, đồng thời cập nhật `reminder_sent_at = now`. |

---

## 4. Tiêu chí nghiệm thu toàn bộ hệ thống (Definition of Done cho Spec)
- Mọi endpoint nghiệp vụ được bảo vệ đúng vai trò RBAC (`401 UNAUTHORIZED` / `403 FORBIDDEN_ROLE`) và quyền sở hữu tài nguyên cá nhân; luồng đăng nhập Google không cho phép tự nâng quyền (`BR-25` – `BR-27`).
- Không tồn tại trạng thái bất biến bị phá vỡ: `available_seats >= 0`, `boarded_count <= confirmed_count <= capacity`.
- Hai request đồng thời vào ghế cuối luôn cho kết quả xác định (1 thắng, các request sau vào hàng chờ hoặc `409 TRIP_FULL`).
- Một sinh viên không bao giờ giữ quá 1 vé active trên cùng `(service_date, slot_key, direction)`.
- Mọi thao tác hủy, đổi chuyến, phản hồi Offer đều tuân thủ chặt các mốc thời gian (`T - 30p`, `5p` TTL, `T - 15p`).

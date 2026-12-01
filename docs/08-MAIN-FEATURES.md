# 08. MAIN FEATURES — Danh mục tính năng chính theo từng Actor (`FBus_J7`)

> Tài liệu tổng hợp toàn bộ **tính năng chính (Main Features)** của hệ thống F-BUS được phân nhóm theo từng đối tượng sử dụng (`Actor`), ánh xạ trực tiếp sang User Stories (`03-USER-STORIES-AND-USE-CASES.md`), Business Rules (`02-BUSINESS-RULES.md`), API (`05-API-SPEC.md`) và lộ trình triển khai (`06-PLAN.md`).

---

## 1. Tổng quan các Actor trong hệ thống

| Actor | Role Code | Cách cấp quyền (`BR-26`) | Vai trò tổng quát |
| :--- | :--- | :--- | :--- |
| **Sinh viên** | `STUDENT` | Tự động tạo khi đăng nhập Google lần đầu (hoặc seed mẫu) | Tra cứu chuyến, đặt chỗ / vào hàng chờ, quản lý vé cá nhân, nhận thông báo. |
| **Điều phối viên trực bến** | `COORDINATOR` | Chỉ cấp qua seed / cấu hình hệ thống | Xem danh sách đón khách, điểm danh lên xe / vắng mặt, đối chiếu sức chứa, hoàn tất chuyến. |
| **Quản trị viên / Điều hành** | `ADMIN` | Chỉ cấp qua seed / cấu hình hệ thống | Quản lý điểm tập kết, mở / điều chỉnh / hủy chuyến, xem lịch sử vi phạm và gỡ khóa `NO_SHOW`. |
| **Hệ thống nền** | `SYSTEM` | Background Workers chạy định kỳ trên backend | Tự động hết hạn Offer 5 phút, khóa chuyến trước 30 phút, gửi nhắc giờ đón trước 45 phút. |

---

## 2. Nhóm tính năng dùng chung (`ALL ACTORS`)

Áp dụng cho cả 3 vai trò `STUDENT`, `COORDINATOR`, `ADMIN` sau khi xác thực.

| Mã | Tính năng chính | Mô tả hành vi & Giá trị mang lại | US / BR | API chính | Phase |
| :--- | :--- | :--- | :--- | :--- | :---: |
| **F-01** | **Đăng nhập Google (JWT) & Điều hướng theo vai trò** | Đăng nhập bằng tài khoản Google (Gmail bất kỳ), nhận JWT chứa `sub` + `role`; email mới tự tạo tài khoản `STUDENT`, tài khoản `COORDINATOR`/`ADMIN` đã seed giữ nguyên quyền và liên kết `google_subject`. Giao diện tự điều hướng đúng màn hình theo vai trò và hỗ trợ đăng xuất. Môi trường `Development` có thêm `dev-login` để test nhanh các role. | `US-14`, `US-15`<br>`BR-25` – `BR-27` | `POST /auth/google`<br>`POST /auth/dev-login` *(Dev)* | Phase 1 |
| **F-02** | **Tra cứu điểm tập kết & Lịch chuyến xe** | Xem danh mục điểm đón/trả đang hoạt động và tra cứu chuyến theo ngày, chiều di chuyển (`TO_CAMPUS` / `FROM_CAMPUS`), trạm đón/trả, khung slot kèm sức chứa, số chỗ còn lại, số người chờ và trạng thái chuyến. | `US-01`<br>`BR-01` – `BR-03` | `GET /stops`<br>`GET /trips` | Phase 1 |
| **F-03** | **Trung tâm thông báo trong ứng dụng (In-app Notification)** | Xem danh sách thông báo của cá nhân theo thời gian mới nhất, hiển thị số lượng chưa đọc và đánh dấu đã đọc từng mục hoặc tất cả. Chỉ thao tác trên thông báo của chính mình. | `US-07`<br>`BR-23`, `BR-24`, `BR-27` | `GET /notifications/my`<br>`PATCH /notifications/{id}/read`<br>`POST /notifications/read-all` | Phase 3 |

---

## 3. Tính năng chính của Sinh viên (`STUDENT`)

> **Ranh giới quyền (`BR-27`):** Sinh viên chỉ được thao tác trên vé và thông báo của chính mình; không truy cập các chức năng điểm danh (`COORDINATOR`) hoặc quản trị trạm/chuyến/vi phạm (`ADMIN`).

| Mã | Tính năng chính | Mô tả chi tiết | US / BR | API chính | Phase |
| :--- | :--- | :--- | :--- | :--- | :---: |
| **F-04** | **Tìm kiếm & Xem tình trạng chuyến theo thời gian thực** | Lọc chuyến theo `serviceDate`, `direction`, `originStopId` / `destinationStopId`, `slotKey`; xem rõ giờ khởi hành, sức chứa, `availableSeats`, `waitlistCount` và trạng thái vé hiện tại của chính sinh viên trên chuyến đó (`myBooking`). | `US-01`<br>`BR-01` – `BR-03` | `GET /stops`<br>`GET /trips` | Phase 1 |
| **F-05** | **Đặt chỗ & Xếp hàng chờ (an toàn đồng thời ghế cuối)** | Đặt ghế trên chuyến đang `OPEN` trước mốc `T - 30 phút`. Xử lý nguyên tử khi nhiều người đặt cùng ghế cuối: tối đa 1 người `CONFIRMED`, người đến sau vào `WAITLISTED` theo thứ tự FIFO (`queueSeq`) hoặc nhận `409 TRIP_FULL`. Tự động chặn nếu trùng khung slot/chiều (`BR-09`) hoặc đang bị khóa do `NO_SHOW` (`BR-22`). | `US-02`<br>`BR-05` – `BR-09`, `BR-22` | `POST /trips/{tripId}/bookings` | Phase 1 |
| **F-06** | **Xem màn hình "Vé của tôi"** | Theo dõi toàn bộ vé đang hoạt động (`ACTIVE`) và lịch sử (`HISTORY`), phân biệt rõ trạng thái `CONFIRMED`, `WAITLISTED` (kèm thứ tự chờ động `waitlistPosition`), `OFFERED` (kèm đồng hồ đếm ngược `offerExpiresAt`), `BOARDED`, `NO_SHOW`, `CANCELLED`, `EXPIRED` và cờ `canCancel`. | `US-03`<br>`BR-13`, `BR-14` | `GET /bookings/my` | Phase 1 |
| **F-07** | **Hủy vé trước hạn 30 phút** | Tự hủy vé (`CONFIRMED`, `WAITLISTED`, `OFFERED`) khi còn trước `T - 30 phút`; khóa hủy trong vòng 30 phút sát giờ chạy (`422 CANCELLATION_WINDOW_CLOSED`). Nếu hủy vé `CONFIRMED` và còn hàng chờ → tự động phát Offer 5 phút cho người đứng đầu hàng chờ. | `US-05`<br>`BR-12`, `BR-14` | `POST /bookings/{bookingId}/cancel` | Phase 2 |
| **F-08** | **Chấp nhận / Từ chối Offer hàng chờ (TTL 5 phút)** | Khi nhận được suất giữ chỗ tạm `OFFERED`, sinh viên có 5 phút để bấm **Chấp nhận** (`CONFIRMED`) hoặc **Từ chối** (`DECLINED` — hệ thống chuyển ngay Offer cho người kế tiếp nếu còn trước `T - 15 phút`). Quá 5 phút Offer tự hết hạn (`422 OFFER_EXPIRED`). | `US-04`<br>`BR-14` – `BR-16` | `POST /bookings/{bookingId}/offer-response` | Phase 2 |
| **F-09** | **Đổi chuyến nguyên tử cùng khung slot** | Chuyển từ chuyến hiện tại sang chuyến khác **còn ghế trống** trong cùng `(serviceDate, slotKey, direction)` khi cả 2 chuyến đều trước `T - 30 phút`. Thực hiện nguyên tử: chỉ hủy vé cũ (và nhả chỗ/đẩy Offer cho chuyến cũ) khi đặt thành công ghế `CONFIRMED` trên chuyến mới; nếu chuyến mới đầy (`409 TARGET_TRIP_FULL`), vé cũ giữ nguyên. | `US-06`<br>`BR-09` – `BR-11` | `POST /bookings/{bookingId}/switch-trip` | Phase 2 |
| **F-10** | **Nhận cảnh báo & thông báo cá nhân** | Nhận thông báo in-app cho các sự kiện: nhắc giờ đón (`T - 45 phút`), chuyến đổi giờ/bị hủy, nhận Offer hàng chờ, Offer hết hạn, cảnh báo vắng mặt (`NO_SHOW_WARNING`) và thông báo tạm khóa đặt chỗ (`BOOKING_RESTRICTED`). | `US-07`<br>`BR-23`, `BR-24` | `GET /notifications/my`<br>`PATCH /notifications/{id}/read`<br>`POST /notifications/read-all` | Phase 3 |

---

## 4. Tính năng chính của Điều phối viên trực bến (`COORDINATOR`)

> **Ranh giới quyền (`BR-18`, `BR-27`):** Điều phối viên chuyên trách tác nghiệp đón khách và điểm danh tại điểm tập kết; không có quyền mở/sửa/hủy chuyến, không quản lý trạm, không gỡ khóa vi phạm và không đặt vé như sinh viên.

| Mã | Tính năng chính | Mô tả chi tiết | US / BR | API chính | Phase |
| :--- | :--- | :--- | :--- | :--- | :---: |
| **F-11** | **Xem tách biệt Danh sách có chỗ & Danh sách chờ** | Mở chi tiết từng chuyến trong ngày và xem riêng 2 danh sách: **Danh sách có chỗ** (`CONFIRMED`, `OFFERED`, `BOARDED`, `NO_SHOW`) và **Danh sách chờ** (`WAITLISTED` đúng thứ tự `queueSeq`), kèm tổng quan số liệu chuyến để chuẩn bị đón khách. | `US-08`<br>`BR-13`, `BR-18` | `GET /coordinator/trips/{tripId}/roster` | Phase 3 |
| **F-12** | **Đón khách, Điểm danh lên xe & Đối chiếu sức chứa** | Chuyển chuyến sang trạng thái `BOARDING` (từ mốc `T - 30 phút`), tick từng sinh viên đã lên xe (`BOARDED`) hoặc vắng mặt (`NO_SHOW`, cho phép hoàn tác về `CONFIRMED` nếu bấm nhầm trước khi hoàn tất). Hiển thị real-time bộ đếm đối chiếu `boardedCount / confirmedCount / capacity` và đảm bảo bất biến `boardedCount <= confirmedCount <= capacity`. | `US-09`<br>`BR-19` | `POST /coordinator/trips/{tripId}/start-boarding`<br>`PATCH /coordinator/trips/{tripId}/bookings/{bookingId}/attendance` | Phase 3 |
| **F-13** | **Hoàn tất chuyến & Kích hoạt chốt No-Show** | Khi xe rời bến, bấm **Hoàn tất chuyến (`COMPLETE`)**: chuyển chuyến sang `COMPLETED` (khóa chỉnh sửa điểm danh), tự động chuyển toàn bộ vé `CONFIRMED` chưa lên xe thành `NO_SHOW`, sinh bản ghi `NoShowViolation` và áp dụng cảnh báo hoặc tạm khóa đặt chỗ 7 ngày nếu sinh viên đạt `>= 3` lần vi phạm trong 30 ngày. | `US-10`<br>`BR-20` – `BR-22` | `POST /coordinator/trips/{tripId}/complete` | Phase 3 |

---

## 5. Tính năng chính của Quản trị viên / Điều hành (`ADMIN`)

> **Ranh giới quyền (`BR-18`, `BR-22`, `BR-27`):** Quản trị viên phụ trách cấu hình tuyến/trạm, lập và điều chỉnh lịch chuyến, xử lý khiếu nại vi phạm; không điểm danh thay `COORDINATOR` và không đặt vé như `STUDENT`.

| Mã | Tính năng chính | Mô tả chi tiết | US / BR | API chính | Phase |
| :--- | :--- | :--- | :--- | :--- | :---: |
| **F-14** | **Quản lý danh mục điểm tập kết (`Stop`)** | Xem danh sách trạm, tạo điểm tập kết mới (`code`, `name`, `address`, `isCampus`), cập nhật thông tin trạm và bật/tắt trạng thái khai thác (`isActive`). | `US-11`<br>`BR-01`, `BR-04` | `GET /stops`<br>`POST /admin/stops`<br>`PATCH /admin/stops/{stopId}` | Phase 1 |
| **F-15** | **Mở đăng ký chuyến xe mới** | Khởi tạo chuyến xe theo ngày, khung slot (`slotKey`), chiều đi/về (`TO_CAMPUS` / `FROM_CAMPUS`), cặp điểm đầu–cuối hợp lệ gắn với cơ sở ĐH FPT, giờ khởi hành ở tương lai, sức chứa (`capacity >= 1`) và nhãn/biển số xe. Chuyến mới mở ở trạng thái `OPEN` với `availableSeats = capacity`. | `US-11`<br>`BR-01` – `BR-04` | `POST /admin/trips` | Phase 1 |
| **F-16** | **Điều chỉnh giờ chạy & Hủy chuyến khi có sự cố** | Cập nhật giờ khởi hành (`departureTime`) hoặc hủy chuyến kèm lý do khi chuyến chưa `COMPLETED`/`CANCELLED`. Tự động gửi thông báo `TRIP_RESCHEDULED` / `TRIP_CANCELLED` tới toàn bộ sinh viên có vé active; nếu hủy chuyến, toàn bộ vé active chuyển `CANCELLED` và không tính lỗi cho sinh viên. | `US-12`<br>`BR-18`, `BR-23` | `PATCH /admin/trips/{tripId}`<br>`POST /admin/trips/{tripId}/cancel` | Phase 3 |
| **F-17** | **Theo dõi vi phạm `NO_SHOW` & Gỡ khóa ngoại lệ** | Tra cứu nhật ký vi phạm `NO_SHOW` và hạn khóa `bookingBannedUntil` của từng sinh viên; thực hiện gỡ khóa thủ công (`unban`, đặt `bookingBannedUntil = null`) kèm ghi chú lý do khi sinh viên có khiếu nại hợp lệ. | `US-13`<br>`BR-22` | `GET /admin/students/{studentId}/violations`<br>`POST /admin/students/{studentId}/unban` | Phase 3 |

---

## 6. Tính năng tự động của Hệ thống (`SYSTEM / BACKGROUND WORKERS`)

| Mã | Background Worker | Nhiệm vụ chính | Tần suất | BR liên quan | Phase |
| :--- | :--- | :--- | :---: | :--- | :---: |
| **F-18** | **`OfferExpiryWorker`** | Quét các vé `OFFERED` quá `offer_expires_at` (5 phút) → chuyển sang `EXPIRED`, gửi thông báo `WAITLIST_OFFER_EXPIRED`, và đẩy Offer tiếp cho người `WAITLISTED` kế tiếp nếu `now < T - 15 phút` (hoặc trả lại `available_seats` nếu hết người chờ / quá mốc). | 15–30 giây | `BR-14` – `BR-16` | Phase 2 |
| **F-19** | **`TripLockWorker`** | Tại mốc `T - 30 phút`, tự động chuyển chuyến `OPEN` → `LOCKED` để đóng đăng ký mới và khóa hủy vé; đóng các vé `WAITLISTED` còn lại thành `EXPIRED` khi qua cửa sổ chờ (`T - 15 phút`). | 1 phút | `BR-06`, `BR-12`, `BR-17` | Phase 2 |
| **F-20** | **`PickupReminderWorker`** | Quét các chuyến sắp khởi hành tại mốc `T - 45 phút` (`reminder_sent_at IS NULL`) → gửi thông báo `PICKUP_REMINDER` cho toàn bộ sinh viên giữ vé `CONFIRMED` và cập nhật `reminder_sent_at` để đảm bảo không gửi trùng. | 5 phút | `BR-23` | Phase 3 |

---

## 7. Tổng hợp phân bổ tính năng theo Phase

| Phase | Mục tiêu | Các tính năng chính |
| :--- | :--- | :--- |
| **Phase 1 — MVP Core** | Đăng nhập phân quyền, mở chuyến, tra chuyến, đặt chỗ an toàn ghế cuối | `F-01`, `F-02`, `F-04`, `F-05`, `F-06`, `F-14`, `F-15` |
| **Phase 2 — Waitlist & Self-Service** | Hủy vé trước 30p, Offer hàng chờ 5p, đổi chuyến nguyên tử, tự động khóa chuyến | `F-07`, `F-08`, `F-09`, `F-18`, `F-19` |
| **Phase 3 — Operations & Notifications** | Điểm danh tại bến, xử lý No-Show & gỡ khóa, đổi/hủy chuyến, thông báo In-app | `F-03`, `F-10`, `F-11`, `F-12`, `F-13`, `F-16`, `F-17`, `F-20` |

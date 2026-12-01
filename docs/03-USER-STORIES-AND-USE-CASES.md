# 03. USER STORIES & USE CASES — Hệ thống F-BUS (`FBus_J7`)

## Phần A: User Stories

### 1. Nhóm Sinh viên (`STUDENT`)

| ID | User Story | Acceptance Criteria (Tiêu chí nghiệm thu) | BR liên quan |
| :--- | :--- | :--- | :--- |
| **US-01** | **Là Sinh viên**, tôi muốn tra cứu chuyến xe theo ngày, chiều di chuyển và điểm đón/trả để xem giờ khởi hành, sức chứa và số chỗ còn lại. | - Lọc được theo `serviceDate`, `direction`, `originStopId` (hoặc `stopId`).<br>- Mỗi chuyến hiển thị rõ: tuyến (đầu → cuối), `slotKey`, `departureTime`, `capacity`, `availableSeats`, `waitlistCount`, `status`.<br>- Hiển thị kèm trạng thái vé hiện tại của chính sinh viên trên chuyến đó (nếu có). | `BR-01`, `BR-02`, `BR-03` |
| **US-02** | **Là Sinh viên**, tôi muốn đăng ký chỗ cho một chuyến để có vé lên xe hoặc được xếp vào hàng chờ nếu xe đã hết ghế. | - Nếu còn chỗ (`availableSeats > 0`): tạo vé `CONFIRMED`, giảm `availableSeats` đi 1.<br>- Nếu hết chỗ và cho phép chờ: tạo vé `WAITLISTED` kèm `waitlistPosition`.<br>- Nếu 2 người cùng đặt ghế cuối: chỉ 1 người `CONFIRMED`, người còn lại `WAITLISTED` (hoặc `TRIP_FULL` nếu không vào chờ).<br>- Chặn nếu đã có vé active cùng `(serviceDate, slotKey, direction)` hoặc đang bị ban do `NO_SHOW`. | `BR-05`, `BR-06`, `BR-07`, `BR-08`, `BR-09`, `BR-22` |
| **US-03** | **Là Sinh viên**, tôi muốn xem màn hình vé của tôi để biết mình đang "Đã có chỗ", "Đang chờ (kèm thứ tự chờ)" hay "Đang được giữ chỗ tạm (cần xác nhận)". | - Hiển thị danh sách vé của cá nhân, phân biệt rõ `CONFIRMED`, `WAITLISTED` (kèm `waitlistPosition`), `OFFERED` (kèm đồng hồ đếm ngược `offerExpiresAt`), `BOARDED`, `NO_SHOW`, `CANCELLED`, `EXPIRED`. | `BR-13`, `BR-14` |
| **US-04** | **Là Sinh viên**, tôi muốn xác nhận hoặc từ chối khi nhận được Offer từ hàng chờ trong vòng 5 phút. | - Nút **Chấp nhận** chỉ hoạt động khi `status == OFFERED` và `now <= offerExpiresAt` (và chưa bị ban).<br>- Chấp nhận thành công → `CONFIRMED`.<br>- Từ chối → `DECLINED` và chuyển Offer cho người kế tiếp nếu còn trong cửa sổ cho phép. | `BR-14`, `BR-15`, `BR-16` |
| **US-05** | **Là Sinh viên**, tôi muốn hủy lượt đã đăng ký trước giờ chạy ít nhất 30 phút khi tôi thay đổi kế hoạch. | - Chỉ hủy được khi `now < T - 30 phút`.<br>- Nếu `now >= T - 30 phút`: khóa nút hủy và trả lỗi `CANCELLATION_WINDOW_CLOSED`.<br>- Nếu hủy vé `CONFIRMED`: ghế trống phát Offer 5 phút cho người đầu hàng chờ (nếu có). | `BR-12`, `BR-14` |
| **US-06** | **Là Sinh viên**, tôi muốn đổi sang chuyến khác còn trống trong cùng khung slot/chiều mà không phải tự hủy rồi mới đặt lại. | - Chỉ cho đổi sang chuyến có `availableSeats > 0` cùng `(serviceDate, slotKey, direction)` và cả 2 chuyến đều trước `T - 30 phút`.<br>- Không cho đổi sang chuyến đã hết chỗ.<br>- Thực hiện nguyên tử: chuyến mới `CONFIRMED` thành công thì vé cũ mới thành `CANCELLED` (và nhả chỗ cho waitlist chuyến cũ). | `BR-09`, `BR-10`, `BR-11` |
| **US-07** | **Là Sinh viên**, tôi muốn xem thông báo nhắc giờ đón, thông báo đổi lịch chuyến, Offer hàng chờ và cảnh báo vắng mặt. | - Xem danh sách thông báo của cá nhân theo thời gian mới nhất, có đếm số chưa đọc và đánh dấu đã đọc. | `BR-23`, `BR-24` |

---

### 2. Nhóm Điều phối viên trực bến (`COORDINATOR`)

| ID | User Story | Acceptance Criteria (Tiêu chí nghiệm thu) | BR liên quan |
| :--- | :--- | :--- | :--- |
| **US-08** | **Là Điều phối viên**, tôi muốn xem tách biệt "Danh sách có chỗ" và "Danh sách chờ" của mỗi chuyến trong ngày để chuẩn bị đón khách. | - Xem riêng 2 danh sách: danh sách có chỗ (`CONFIRMED`, `OFFERED`, `BOARDED`, `NO_SHOW`) và danh sách chờ (`WAITLISTED` sắp xếp đúng thứ tự `queueSeq`).<br>- Không có quyền sửa lịch, mở hay hủy chuyến. | `BR-13`, `BR-18` |
| **US-09** | **Là Điều phối viên**, tôi muốn đánh dấu từng sinh viên đã lên xe hoặc vắng mặt khi đón khách và đối chiếu tổng số với sức chứa. | - Mở trạng thái `BOARDING` cho chuyến.<br>- Tick từng vé `CONFIRMED` thành `BOARDED` hoặc `NO_SHOW` (cho phép sửa qua lại trước khi bấm Hoàn tất).<br>- Luôn hiển thị bộ số đối chiếu: `boardedCount / confirmedCount / capacity` và đảm bảo không vượt `capacity`. | `BR-19` |
| **US-10** | **Là Điều phối viên**, tôi muốn hoàn tất chuyến sau khi xe chạy để hệ thống chốt danh sách vắng mặt và áp dụng cảnh báo/khóa tài khoản vi phạm. | - Chuyển mọi vé `CONFIRMED` chưa lên xe thành `NO_SHOW`, khóa chuyến sang `COMPLETED`.<br>- Tạo bản ghi vi phạm cho các `NO_SHOW`, tự động cảnh báo hoặc khóa 7 ngày nếu đạt 3 lần trong 30 ngày. | `BR-20`, `BR-21`, `BR-22` |

---

### 3. Nhóm Quản trị viên / Điều hành (`ADMIN`)

| ID | User Story | Acceptance Criteria (Tiêu chí nghiệm thu) | BR liên quan |
| :--- | :--- | :--- | :--- |
| **US-11** | **Là Quản trị viên**, tôi muốn quản lý điểm tập kết và mở đăng ký cho từng chuyến với ngày, khung slot, điểm đầu – cuối, giờ chạy và số ghế. | - Tạo/cập nhật trạng thái trạm (`Stop`).<br>- Khi mở chuyến: kiểm tra `capacity >= 1`, `originStopId != destinationStopId`, `departureTime > now`, đúng chiều đi/về với ĐH FPT.<br>- Chuyến tạo mới có trạng thái `OPEN`, `availableSeats = capacity`. | `BR-01`, `BR-02`, `BR-03`, `BR-04` |
| **US-12** | **Là Quản trị viên**, tôi muốn cập nhật giờ khởi hành hoặc hủy chuyến khi có sự cố vận hành để sinh viên nắm thông tin kịp thời. | - Không sửa/hủy được chuyến đã `COMPLETED` hoặc `CANCELLED`.<br>- Đổi giờ chạy hoặc hủy chuyến tự động sinh `Notification` cho toàn bộ sinh viên có vé active trên chuyến. | `BR-18`, `BR-23` |
| **US-13** | **Là Quản trị viên**, tôi muốn xem lịch sử vi phạm `NO_SHOW` và gỡ khóa đặt chỗ cho sinh viên nếu có lý do khiếu nại hợp lệ. | - Xem danh sách vi phạm theo sinh viên.<br>- Gỡ `bookingBannedUntil` kèm ghi chú lý do khiếu nại hợp lệ. | `BR-22` |

---

### 4. Nhóm Xác thực & Phân quyền theo vai trò (Chung mọi Actor)

| ID | User Story | Acceptance Criteria (Tiêu chí nghiệm thu) | BR liên quan |
| :--- | :--- | :--- | :--- |
| **US-14** | **Là Người dùng (`STUDENT` / `COORDINATOR` / `ADMIN`)**, tôi muốn đăng nhập bằng tài khoản Google và nhận phiên làm việc theo đúng vai trò của mình để truy cập đúng nhóm chức năng được cấp phép. | - Đăng nhập qua `POST /api/v1/auth/google` với Google ID Token; nhận JWT (`accessToken`, `expiresAt`) và thông tin người dùng (`id`, `fullName`, `email`, `role`).<br>- Email chưa tồn tại trong hệ thống tự động tạo tài khoản `STUDENT`.<br>- Tài khoản `COORDINATOR`/`ADMIN` đã seed sẵn giữ nguyên vai trò và liên kết `google_subject` khi đăng nhập Google (không cho tự nâng quyền).<br>- Frontend tự gắn `Authorization: Bearer`, điều hướng đúng màn hình theo `role` và hỗ trợ đăng xuất.<br>- Môi trường Development hỗ trợ `dev-login` (tắt hoàn toàn ở Production). | `BR-25`, `BR-26` |
| **US-15** | **Là Hệ thống / Quản trị viên**, tôi muốn kiểm soát chặt chẽ quyền truy cập theo từng vai trò (RBAC) và quyền sở hữu tài nguyên để mỗi actor chỉ thao tác đúng chức năng được phép. | - Thiếu token, token sai hoặc hết hạn trả `401 UNAUTHORIZED` (FE xóa token và chuyển về trang đăng nhập).<br>- Gọi API không thuộc vai trò được cấp phép trả `403 FORBIDDEN_ROLE`.<br>- Thao tác trên vé hoặc thông báo không thuộc về chính mình bị từ chối.<br>- Quyền hạn của 3 vai trò tuân thủ đúng **Ma trận phân quyền RBAC** bên dưới. | `BR-05`, `BR-18`, `BR-22`, `BR-25`, `BR-27` |

### 5. Ma trận phân quyền theo Actor (RBAC Matrix)

| Nhóm chức năng / Thao tác | `STUDENT` | `COORDINATOR` | `ADMIN` | Ghi chú |
| :--- | :---: | :---: | :---: | :--- |
| Đăng nhập Google (`POST /auth/google`) & Đăng xuất | ✅ | ✅ | ✅ | Public endpoint; email mới mặc định `STUDENT` (`BR-26`). |
| Xem danh sách trạm (`GET /stops`) & Tra cứu chuyến (`GET /trips`) | ✅ | ✅ | ✅ | `myBooking` chỉ có ý nghĩa với `STUDENT`. |
| Đặt chỗ / Vào hàng chờ (`POST /trips/{id}/bookings`) | ✅ | ❌ | ❌ | Chặn nếu đang bị khóa `NO_SHOW` (`BR-05`, `BR-22`). |
| Xem vé của tôi (`GET /bookings/my`) | ✅ | ❌ | ❌ | Chỉ trả vé của chính sinh viên đang đăng nhập. |
| Hủy vé / Phản hồi Offer / Đổi chuyến (`POST /bookings/{id}/...`) | ✅ | ❌ | ❌ | Chỉ chủ sở hữu vé (`booking.student_id == currentUser.id`). |
| Xem danh sách có chỗ & danh sách chờ (`GET /coordinator/trips/{id}/roster`) | ❌ | ✅ | ❌ | Tách biệt 2 danh sách phục vụ đón khách (`BR-18`). |
| Bắt đầu đón khách, điểm danh, hoàn tất chuyến (`/coordinator/trips/{id}/...`) | ❌ | ✅ | ❌ | `start-boarding`, `attendance`, `complete` (`BR-19`, `BR-20`). |
| Quản lý điểm tập kết (`POST/PATCH /admin/stops`) | ❌ | ❌ | ✅ | Tạo, sửa tên/địa chỉ, bật/tắt `isActive` (`BR-04`). |
| Mở chuyến, đổi giờ chạy, hủy chuyến (`/admin/trips...`) | ❌ | ❌ | ✅ | Tự động gửi thông báo khi đổi giờ hoặc hủy (`BR-18`). |
| Xem lịch sử vi phạm `NO_SHOW` & Gỡ khóa (`/admin/students/{id}/...`) | ❌ | ❌ | ✅ | Chỉ `ADMIN` được gỡ `bookingBannedUntil` (`BR-22`). |
| Xem & đánh dấu đã đọc thông báo cá nhân (`/notifications/...`) | ✅ | ✅ | ✅ | Chỉ áp dụng cho thông báo của chính người dùng đó (`BR-24`, `BR-27`). |

---

## Phần B: Use Cases trọng tâm

### UC-01: Đăng ký chỗ & Xử lý đồng thời ghế cuối (`US-02`)
- **Actor:** Sinh viên (`STUDENT`)
- **Tiền điều kiện:**
  - Sinh viên đã đăng nhập và không bị ban (`bookingBannedUntil` không hiệu lực).
  - Chuyến đang `OPEN` và `now < T - 30 phút`.
  - Sinh viên chưa có vé active nào ở cùng `(serviceDate, slotKey, direction)`.
- **Luồng chính (Còn ghế):**
  1. Sinh viên chọn chuyến và gửi yêu cầu đặt chỗ (`joinWaitlistIfFull = true`).
  2. Hệ thống mở transaction và khóa bản ghi chuyến (hoặc cập nhật điều kiện nguyên tử).
  3. Kiểm tra `availableSeats > 0` và không có `WAITLISTED`/`OFFERED`.
  4. Tạo vé trạng thái `CONFIRMED`, giảm `availableSeats` đi `1`.
  5. Trả về thông tin vé `CONFIRMED`.
- **Luồng rẽ nhánh — Hai sinh viên cùng đặt ghế cuối (`availableSeats == 1`):**
  - Sinh viên A và Sinh viên B cùng gửi request gần như đồng thời.
  - Transaction của A lock được dòng chuyến trước → đặt thành công `CONFIRMED` (`availableSeats` về `0`), commit.
  - Transaction của B tiếp tục sau đó thấy `availableSeats == 0`:
    - Nếu `joinWaitlistIfFull = true`: cấp `queueSeq` tiếp theo, tạo vé `WAITLISTED` với `waitlistPosition = 1`, trả về thông báo đang ở hàng chờ #1.
    - Nếu `joinWaitlistIfFull = false`: trả lỗi `409 Conflict` (`TRIP_FULL`).
- **Ngoại lệ:**
  - `403 BOOKING_BANNED`: Sinh viên đang bị khóa do vi phạm `NO_SHOW`.
  - `409 SLOT_CONFLICT`: Đã giữ 1 vé active khác ở cùng khung slot và chiều.
  - `422 BOOKING_WINDOW_CLOSED`: Đã quá mốc `T - 30 phút` hoặc chuyến không còn `OPEN`.

---

### UC-02: Hủy vé & Luân chuyển hàng chờ có TTL 5 phút (`US-04`, `US-05`)
- **Actor:** Sinh viên (`STUDENT`), Hệ thống (Scheduler/Timer)
- **Tiền điều kiện:** Vé ở trạng thái `CONFIRMED`, `WAITLISTED` hoặc `OFFERED`; `now < T - 30 phút`.
- **Luồng chính (Hủy vé `CONFIRMED` khi có hàng chờ):**
  1. Sinh viên bấm Hủy vé.
  2. Hệ thống kiểm tra `now < T - 30 phút`. Nếu vi phạm → trả lỗi `422 CANCELLATION_WINDOW_CLOSED`.
  3. Chuyển vé của sinh viên sang `CANCELLED`.
  4. Kiểm tra hàng chờ của chuyến: tìm vé `WAITLISTED` có `queueSeq` nhỏ nhất (gọi là Sinh viên X).
  5. Nếu tìm thấy X:
     - Chuyển vé của X từ `WAITLISTED` → `OFFERED`, đặt `offerExpiresAt = now + 5 phút`.
     - Ghế này giữ trạng thái đang được hold (không tăng `availableSeats`).
     - Tạo thông báo `WAITLIST_OFFER_RECEIVED` gửi cho X.
  6. Nếu không có ai đang `WAITLISTED`: tăng `availableSeats` lên `1`.
- **Luồng phản hồi Offer của Sinh viên X:**
  - **Nhánh 1 (Accept trong 5 phút):** X bấm Chấp nhận trước `offerExpiresAt` (và X không bị ban) → Vé X chuyển sang `CONFIRMED`.
  - **Nhánh 2 (Decline hoặc Hết hạn 5 phút):**
    1. Vé X chuyển sang `DECLINED` (nếu chủ động từ chối) hoặc `EXPIRED` (nếu job quét quá hạn `offerExpiresAt`). Nếu hết hạn, gửi thông báo `WAITLIST_OFFER_EXPIRED` cho X.
    2. Kiểm tra mốc đóng hàng chờ (`now < T - 15 phút`):
       - Nếu còn `now < T - 15 phút` và còn người `WAITLISTED` kế tiếp (Y) → Chuyển vé Y sang `OFFERED` (`+5 phút`) và gửi thông báo cho Y.
       - Nếu `now >= T - 15 phút` hoặc hết người chờ → Dừng phát Offer, đóng hàng chờ, cập nhật lại `availableSeats`.

---

### UC-03: Đổi chuyến cùng khung slot (`US-06`)
- **Actor:** Sinh viên (`STUDENT`)
- **Tiền điều kiện:**
  - Sinh viên đang có 1 vé `CONFIRMED` (hoặc `WAITLISTED`/`OFFERED`) trên chuyến A.
  - Chuyến B cùng `(serviceDate, slotKey, direction)` với chuyến A, khác `tripId`.
  - Cả A và B đều thỏa `now < T - 30 phút` và đang `OPEN`.
- **Luồng chính:**
  1. Sinh viên chọn Đổi từ vé hiện tại sang chuyến B.
  2. Hệ thống kiểm tra chuyến B phải còn chỗ trống thực sự (`availableSeats > 0` và không có hàng chờ). Nếu hết chỗ → trả lỗi `409 TARGET_TRIP_FULL` (không cho đổi sang hàng chờ).
  3. Trong cùng transaction:
     - Đặt 1 ghế `CONFIRMED` trên chuyến B (`availableSeats` của B giảm `1`).
     - Chuyển vé cũ trên chuyến A sang `CANCELLED`.
     - Nếu vé cũ trên A đang giữ ghế (`CONFIRMED` hoặc `OFFERED`), kích hoạt quy trình phát Offer 5 phút cho hàng chờ của A (theo UC-02) hoặc cộng `availableSeats` của A lên `1`.
  4. Trả về thông tin vé mới trên chuyến B.

---

### UC-04: Điểm danh lên xe, Đối chiếu sức chứa & Chốt No-Show (`US-09`, `US-10`)
- **Actor:** Điều phối viên (`COORDINATOR`)
- **Tiền điều kiện:** Chuyến đang ở trạng thái `LOCKED` (hoặc `OPEN` đã đến giờ đón từ `T - 30 phút`).
- **Luồng chính:**
  1. Điều phối viên mở chi tiết chuyến → xem riêng danh sách có chỗ và danh sách chờ.
  2. Điều phối viên bắt đầu đón khách (`BOARDING`).
  3. Sinh viên lên xe → Điều phối viên đánh dấu vé tương ứng là `BOARDED` (nếu bấm nhầm có thể hoàn tác về `CONFIRMED` hoặc `NO_SHOW` trước khi hoàn tất).
  4. Hệ thống cập nhật real-time bộ đếm đối chiếu: `boardedCount`, `confirmedCount`, `capacity`.
  5. Khi xe rời bến, Điều phối viên bấm **Hoàn tất chuyến (`COMPLETE`)**:
     - Các vé `CONFIRMED` chưa lên xe được chuyển thành `NO_SHOW`.
     - Chuyến chuyển sang `COMPLETED`.
     - Với mỗi vé `NO_SHOW`: tạo bản ghi `NoShowViolation`, đếm số lỗi trong `30 ngày` gần nhất:
       - `< 3` lần: gửi `NO_SHOW_WARNING`.
       - `>= 3` lần: đặt `bookingBannedUntil = now + 7 ngày` và gửi `BOOKING_RESTRICTED`.

---

### UC-05: Đăng nhập Google & Kiểm soát truy cập theo vai trò (RBAC) (`US-14`, `US-15`)
- **Actor:** Người dùng (`STUDENT`, `COORDINATOR`, `ADMIN`), Google Identity Services
- **Tiền điều kiện:**
  - Google OAuth Client ID đã được cấu hình đồng bộ giữa Frontend và Backend.
  - Tài khoản `COORDINATOR` và `ADMIN` (nếu có) đã được khởi tạo trước qua seed/config.
- **Luồng chính (Đăng nhập Google & cấp JWT):**
  1. Người dùng bấm **Đăng nhập bằng Google** trên giao diện và xác thực với Google Identity Services.
  2. Frontend nhận `idToken` từ Google và gửi tới `POST /api/v1/auth/google`.
  3. Backend xác thực chữ ký, hạn dùng và `aud` (khớp Google Client ID trong cấu hình) của `idToken`, trích xuất `sub` (`google_subject`), `email`, `name`.
  4. Backend tìm tài khoản theo `google_subject` hoặc `email` trong bảng `users`:
     - Nếu chưa tồn tại: tự tạo mới tài khoản với vai trò **`STUDENT`**, lưu `google_subject`, `email`, `full_name`.
     - Nếu đã tồn tại (kể cả tài khoản `COORDINATOR` / `ADMIN` đã seed): giữ nguyên `role` hiện có; nếu `google_subject` đang `NULL` thì cập nhật để liên kết tài khoản.
  5. Backend ký và trả về JWT (`accessToken`, `expiresAt`) chứa `sub = user.id` và `role = user.role`, kèm thông tin `user`.
  6. Frontend lưu `accessToken`, gắn vào mọi request tiếp theo và điều hướng theo vai trò:
     - `STUDENT` → Tra cứu chuyến / Vé của tôi.
     - `COORDINATOR` → Màn hình chuyến đón & Điểm danh.
     - `ADMIN` → Quản lý trạm / Mở & điều hành chuyến.
- **Luồng rẽ nhánh — Kiểm soát truy cập (RBAC) trên mỗi API request:**
  1. Client gửi request kèm header `Authorization: Bearer <accessToken>`.
  2. Backend xác thực chữ ký và thời hạn JWT, trích xuất `currentUser.id` và `currentUser.role`.
  3. Backend kiểm tra `currentUser.role` có thuộc danh sách vai trò cho phép của endpoint hay không.
  4. Với endpoint tác động lên tài nguyên cá nhân (vé, thông báo), Backend đối chiếu tiếp quyền sở hữu (`student_id` / `user_id == currentUser.id`).
- **Luồng rẽ nhánh — Đăng nhập nhanh khi kiểm thử (`Development`):**
  - Chỉ trong môi trường `Development`, người phát triển có thể gọi `POST /api/v1/auth/dev-login` với `{ "email": "..." }` của tài khoản mẫu để nhận JWT theo đúng vai trò tương ứng. Endpoint này bị vô hiệu hóa hoàn toàn ngoài `Development`.
- **Ngoại lệ:**
  - `401 UNAUTHORIZED`: Google ID Token không hợp lệ/hết hạn/sai `aud`; hoặc request thiếu/sai/hết hạn JWT.
  - `403 FORBIDDEN_ROLE`: Đã đăng nhập nhưng vai trò không được phép gọi endpoint (vd `STUDENT` gọi `/admin/trips` hoặc `COORDINATOR` gọi đặt chỗ).

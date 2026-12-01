# 02. BUSINESS RULES — Quy tắc nghiệp vụ hệ thống F-BUS

> **Quy ước ký hiệu:**
> - `T`: Giờ khởi hành dự kiến của chuyến (`departureTime`).
> - Các hằng số có hậu tố *(cấu hình)* là giá trị mặc định được khuyến nghị và có thể chỉnh qua cấu hình hệ thống mà không đổi code nghiệp vụ.

---

## Nhóm 1: Tuyến đường, Điểm tập kết & Khung giờ (`BR-01` – `BR-04`)

- **BR-01 (Điểm đầu – cuối cố định, không đón giữa chặng):**
  Mỗi chuyến xe (`Trip`) chỉ có duy nhất **1 điểm xuất phát (`originStop`)** và **1 điểm kết thúc (`destinationStop`)**, không phát sinh điểm dừng đón/trả trung gian.
- **BR-02 (Hai chiều di chuyển gắn với cơ sở ĐH FPT):**
  Mọi chuyến đều đi theo một trong hai chiều:
  - `TO_CAMPUS`: Từ một trạm tập kết (Vinhomes, KTX ĐHQG TP.HCM, ĐH GTVT, ...) → Đại học FPT.
  - `FROM_CAMPUS`: Từ Đại học FPT → một trạm tập kết.
- **BR-03 (Chạy theo khung slot cố định):**
  Mỗi chuyến phải gắn với một **ngày chạy (`serviceDate`)**, một **khung slot (`slotKey`)** và một **giờ khởi hành (`departureTime`)** cố định nhằm đưa/đón sinh viên trước hoặc sau giờ vào slot học.
- **BR-04 (Sức chứa & thời gian mở chuyến hợp lệ):**
  Khi Quản trị viên (`ADMIN`) mở chuyến, sức chứa (`capacity`) phải là số nguyên dương (`capacity >= 1`) và `departureTime` phải nằm ở tương lai so với thời điểm tạo chuyến. `ADMIN` chịu trách nhiệm quản lý danh mục điểm tập kết (`Stop`).

---

## Nhóm 2: Đặt chỗ & Xử lý đồng thời (`BR-05` – `BR-08`)

- **BR-05 (Quyền đặt chỗ của sinh viên):**
  Chỉ tài khoản có vai trò `STUDENT` và **không đang bị khóa quyền đặt chỗ** (`bookingBannedUntil == null` hoặc `bookingBannedUntil <= now`) mới được đăng ký chuyến mới, vào hàng chờ, đổi chuyến hoặc chấp nhận Offer.
- **BR-06 (Điều kiện chuyến nhận đăng ký):**
  Sinh viên chỉ có thể đăng ký vào chuyến đang ở trạng thái `OPEN` và thời điểm hiện tại phải **trước giờ khởi hành ít nhất 30 phút** (`now < T - 30 phút`).
- **BR-07 (Nguyên tắc giữ ghế & Xử lý đồng thời ghế cuối):**
  - Tổng số ghế đang bị chiếm trên chuyến được tính bằng:
    `occupiedSeats = count(CONFIRMED) + count(OFFERED) + count(BOARDED) + count(NO_SHOW)`.
  - Số ghế còn trống thực tế: `availableSeats = capacity - occupiedSeats` (luôn thỏa mãn `availableSeats >= 0`).
  - Khi hai hoặc nhiều yêu cầu cùng đặt **ghế cuối cùng** (`availableSeats == 1`) tại cùng thời điểm, hệ thống phải xử lý nguyên tử (atomic lock / transaction) để **chỉ duy nhất 1 lượt được xác nhận `CONFIRMED`**.
  - Các lượt đến sau khi `availableSeats == 0`:
    - Nếu yêu cầu cho phép vào hàng chờ (`joinWaitlistIfFull = true`), hệ thống tạo vé trạng thái `WAITLISTED` và cấp số thứ tự chờ (`waitlistPosition`).
    - Nếu không cho phép vào hàng chờ (`joinWaitlistIfFull = false`), hệ thống từ chối yêu cầu với lỗi chuyến đã đầy (`TRIP_FULL`).
- **BR-08 (Không chen ngang hàng chờ):**
  Nếu chuyến đang có ít nhất 1 sinh viên ở trạng thái `WAITLISTED` hoặc `OFFERED`, không có ghế trống nào được mở cho người mới đặt trực tiếp `CONFIRMED`; mọi chỗ trống nhả ra phải đi qua cơ chế hàng chờ theo đúng thứ tự.

---

## Nhóm 3: Giới hạn 1 vé/slot & Chức năng Đổi chuyến (`BR-09` – `BR-11`)

- **BR-09 (Tối đa 1 vé active trên cùng khung slot & chiều):**
  Với cùng một tổ hợp `(studentId, serviceDate, slotKey, direction)`, mỗi sinh viên chỉ được sở hữu **tối đa 1 vé đang hoạt động** (thuộc một trong các trạng thái: `CONFIRMED`, `WAITLISTED`, `OFFERED`).
  - *Lưu ý:* Sinh viên vẫn có thể đặt thêm vé ở **chiều ngược lại** trong cùng ngày hoặc ở **khung slot khác**.
- **BR-10 (Chức năng Đổi chuyến cùng khung slot):**
  Khi sinh viên muốn chuyển từ chuyến hiện tại sang chuyến khác trong cùng `(serviceDate, slotKey, direction)`:
  - **Chỉ cho phép đổi sang chuyến đang còn ghế trống (`availableSeats > 0`)**. Hệ thống **không cho phép** dùng chức năng Đổi chuyến để chuyển vào hàng chờ của chuyến đã đầy.
  - Nếu chuyến mới đã đầy, sinh viên muốn xếp hàng chờ thì phải chủ động **Hủy vé hiện tại** (nếu còn trong hạn) rồi mới **Đăng ký** vào chuyến mới.
- **BR-11 (Tính toàn vẹn khi Đổi chuyến):**
  - Thao tác Đổi chuyến phải thực hiện **nguyên tử (atomic)**: chỉ khi đặt thành công ghế `CONFIRMED` trên chuyến mới thì vé cũ mới chuyển sang `CANCELLED`. Nếu chuyến mới vừa hết ghế đúng lúc bấm đổi, vé cũ vẫn giữ nguyên trạng thái ban đầu.
  - Nếu vé cũ trước khi đổi đang giữ ghế (`CONFIRMED` hoặc `OFFERED`) và thời điểm đổi vẫn trước `T_cũ - 30 phút`, ghế nhả ra ở chuyến cũ sẽ kích hoạt quy trình Offer cho hàng chờ của chuyến cũ theo `BR-14` (hoặc cộng lại `availableSeats` nếu không còn ai chờ).
  - Cả chuyến cũ và chuyến mới đều phải thỏa mãn điều kiện thời gian `now < T - 30 phút`.

---

## Nhóm 4: Hủy vé & Cơ chế Hàng chờ có giới hạn thời gian (`BR-12` – `BR-17`)

- **BR-12 (Thời hạn hủy vé — Mốc 30 phút):**
  - Sinh viên chỉ được phép hủy vé (`CONFIRMED`, `WAITLISTED`, hoặc `OFFERED`) khi **trước giờ khởi hành của chuyến ít nhất 30 phút** (`now < T - 30 phút`).
  - Trong vòng **30 phút sát giờ khởi hành** (`now >= T - 30 phút`), hệ thống **đóng hoàn toàn chức năng hủy vé** (`CANCELLATION_WINDOW_CLOSED`). Sinh viên không lên xe sẽ được Điều phối viên đánh dấu `NO_SHOW` khi điểm danh.
- **BR-13 (Thứ tự hàng chờ FIFO):**
  Hàng chờ của mỗi chuyến được sắp xếp theo thứ tự vào hàng (`queueSeq` tăng dần). Thứ tự chờ hiển thị cho sinh viên (`waitlistPosition`) là vị trí thực tế của vé `WAITLISTED` đó so với các vé `WAITLISTED` khác đứng trước trên cùng chuyến.
- **BR-14 (Phát Offer giữ chỗ tạm 5 phút):**
  Khi một ghế `CONFIRMED` bị hủy (hoặc được nhả ra do Đổi chuyến) khi `now < T - 30 phút` và chuyến vẫn còn người ở trạng thái `WAITLISTED`:
  - Hệ thống chọn người đứng đầu hàng chờ (`WAITLISTED` có `queueSeq` nhỏ nhất) và chuyển vé của người đó sang trạng thái `OFFERED`.
  - Thời hạn giữ chỗ tạm: **5 phút** *(cấu hình: `OFFER_TTL_MINUTES = 5`)* kể từ thời điểm phát Offer (`offerExpiresAt = now + 5 phút`).
  - Trong thời gian `OFFERED`, ghế này **được giữ tạm** (không ai khác đặt được) và hệ thống gửi ngay thông báo `WAITLIST_OFFER_RECEIVED` cho sinh viên.
- **BR-15 (Phản hồi Offer từ sinh viên):**
  Trước khi `now > offerExpiresAt`:
  - Nếu sinh viên bấm **Chấp nhận (`Accept`)**: Vé chuyển từ `OFFERED` → `CONFIRMED`.
  - Nếu sinh viên bấm **Từ chối (`Decline`)**: Vé chuyển từ `OFFERED` → `DECLINED`, ghế trống được chuyển ngay cho quy trình đẩy Offer kế tiếp theo `BR-16`.
- **BR-16 (Hết hạn Offer & Ngưỡng đóng hàng chờ sát giờ):**
  - Nếu quá `offerExpiresAt` (5 phút) mà sinh viên chưa xác nhận, hệ thống tự động chuyển vé đó sang `EXPIRED` và gửi thông báo `WAITLIST_OFFER_EXPIRED`.
  - Khi một Offer bị `DECLINED` hoặc `EXPIRED`:
    - Nếu thời điểm hiện tại vẫn còn đủ thời gian trước giờ chạy để chuyển tiếp (**trước `T - 15 phút`**, *(cấu hình: `WAITLIST_STOP_MINUTES = 15`)*) và còn người trong hàng chờ → Hệ thống phát Offer mới (`5 phút`) cho người `WAITLISTED` kế tiếp.
    - Nếu đã vào vùng sát giờ (`now >= T - 15 phút`) hoặc hết người trong hàng chờ → Dừng phát Offer, ghế trống còn lại giữ ở trạng thái trống để Điều phối viên xử lý khi chốt chuyến.
- **BR-17 (Đóng chuyến tại mốc sát giờ):**
  Tại mốc `T - 30 phút`, chuyến tự động chuyển trạng thái từ `OPEN` sang `LOCKED` để ngừng nhận đăng ký mới và ngừng cho hủy vé. Các vé vẫn còn ở trạng thái `WAITLISTED` sau khi kết thúc cửa sổ Offer sẽ chuyển sang `EXPIRED` và thông báo cho sinh viên.

---

## Nhóm 5: Điều hành (Admin), Điểm danh (Điều phối viên) & Xử lý No-Show (`BR-18` – `BR-22`)

- **BR-18 (Phân quyền điều hành chuyến & Xem danh sách tách biệt):**
  - Chỉ `ADMIN` có quyền mở chuyến, cập nhật giờ khởi hành hoặc hủy chuyến (khi chuyến chưa `COMPLETED`/`CANCELLED`). Khi `ADMIN` đổi giờ hoặc hủy chuyến, hệ thống gửi thông báo ngay tới toàn bộ sinh viên có vé active trên chuyến; nếu hủy chuyến, toàn bộ vé active chuyển sang `CANCELLED` (không tính lỗi cho sinh viên).
  - `COORDINATOR` có quyền xem tách biệt 2 danh sách của mỗi chuyến để phục vụ đón khách (nhưng không được sửa lịch/hủy/mở chuyến):
    1. **Danh sách có chỗ:** gồm các vé `CONFIRMED`, `OFFERED`, `BOARDED`, `NO_SHOW`.
    2. **Danh sách chờ:** gồm các vé `WAITLISTED` theo đúng thứ tự `queueSeq`.
- **BR-19 (Điểm danh lên xe & Đối chiếu sức chứa):**
  - Khi xe chuẩn bị đón khách (từ `T - 30 phút` trở đi), Điều phối viên chuyển chuyến sang `BOARDING` và đánh dấu từng sinh viên trong danh sách `CONFIRMED` thành `BOARDED` (đã lên xe) hoặc `NO_SHOW` (vắng mặt).
  - Giao diện/API phải hiển thị số liệu đối chiếu theo thời gian thực:
    - `confirmedCount` (tổng vé đã xác nhận)
    - `boardedCount` (số người đã lên xe)
    - `noShowCount` (số người đánh dấu vắng)
    - `capacity` (sức chứa tối đa của xe)
  - Hệ thống đảm bảo bất biến: `boardedCount <= confirmedCount <= capacity`.
- **BR-20 (Hoàn tất chuyến & Chốt danh sách No-Show):**
  Khi Điều phối viên bấm **Hoàn tất chuyến (`COMPLETE`)**:
  - Mọi vé `CONFIRMED` chưa được đánh dấu `BOARDED` đều tự động chuyển sang `NO_SHOW`.
  - Chuyến chuyển trạng thái sang `COMPLETED`, khóa chỉnh sửa điểm danh.
- **BR-21 (Cơ chế cảnh báo & Tạm khóa do No-Show):**
  - Mỗi vé bị chốt `NO_SHOW` tạo ra **1 bản ghi vi phạm (`NoShowViolation`)** gắn với sinh viên.
  - Hệ thống đếm số lần `NO_SHOW` của sinh viên trong cửa sổ **`30 ngày` gần nhất** *(cấu hình: `VIOLATION_WINDOW_DAYS = 30`)*.
  - Nếu tổng số vi phạm trong cửa sổ `< 3` (ví dụ lần 1, lần 2): gửi thông báo cảnh báo `NO_SHOW_WARNING` kèm số lần đã vi phạm.
  - Nếu tổng số vi phạm đạt ngưỡng **`>= 3` lần** *(cấu hình: `MAX_NO_SHOW_THRESHOLD = 3`)*: hệ thống tự động đặt `bookingBannedUntil = now + 7 ngày` *(cấu hình: `BAN_DURATION_DAYS = 7`)* và gửi thông báo `BOOKING_RESTRICTED`.
- **BR-22 (Ảnh hưởng khi bị khóa & Gỡ khóa ngoại lệ bởi Admin):**
  - Trong thời gian `now < bookingBannedUntil`, sinh viên không thể tạo booking mới, vào waitlist, đổi chuyến hay Accept Offer; tuy nhiên các vé `CONFIRMED` đã đặt hợp lệ trước thời điểm bị khóa vẫn có hiệu lực sử dụng và vẫn có thể hủy nếu còn trước `T - 30 phút`.
  - Chỉ `ADMIN` có quyền xem nhật ký vi phạm `NO_SHOW` của sinh viên và thực hiện gỡ khóa thủ công (`unban`, đặt `bookingBannedUntil = null`) khi sinh viên có lý do khiếu nại hợp lệ.

---

## Nhóm 6: Thông báo trong ứng dụng (`BR-23` – `BR-24`)

- **BR-23 (Các sự kiện sinh In-app Notification):**
  Hệ thống tạo bản ghi `Notification` cho sinh viên trong các trường hợp:
  1. `PICKUP_REMINDER`: Nhắc giờ đón trước khi xe chạy (mặc định tại `T - 45 phút` *(cấu hình)* cho sinh viên giữ vé `CONFIRMED`).
  2. `TRIP_RESCHEDULED` / `TRIP_CANCELLED`: Điều phối viên đổi giờ chạy hoặc hủy chuyến.
  3. `WAITLIST_OFFER_RECEIVED`: Được đẩy chỗ tạm thời (`OFFERED`, kèm hạn `offerExpiresAt`).
  4. `WAITLIST_OFFER_EXPIRED`: Hết 5 phút chưa xác nhận Offer hoặc hết cửa sổ hàng chờ.
  5. `NO_SHOW_WARNING` / `BOOKING_RESTRICTED`: Cảnh báo vắng mặt hoặc thông báo tạm khóa đặt chỗ.
- **BR-24 (Quản lý trạng thái đã đọc):**
  Mỗi thông báo thuộc về duy nhất 1 người nhận (`userId`), có trạng thái `isRead` (`false` mặc định) và cho phép đánh dấu đã đọc từng thông báo hoặc tất cả thông báo.

---

## Nhóm 7: Xác thực & Phân quyền theo vai trò (`BR-25` – `BR-27`)

- **BR-25 (Xác thực bằng tài khoản Google & phát hành JWT):**
  - Người dùng đăng nhập bằng tài khoản Google (Gmail bất kỳ) thông qua Google ID Token (`POST /api/v1/auth/google`). Backend xác thực chữ ký và `aud` (khớp Google OAuth Client ID trong cấu hình server) rồi phát hành JWT của hệ thống chứa định danh người dùng (`sub = userId`) và vai trò (`role`).
  - Ngoại trừ các endpoint đăng nhập (`POST /api/v1/auth/google`, `POST /api/v1/auth/dev-login`) và kiểm tra trạng thái hệ thống (`/health`), mọi endpoint khác đều bắt buộc gửi kèm `Authorization: Bearer <accessToken>`. Thiếu token, token sai chữ ký, hết hạn hoặc Google ID Token không hợp lệ đều bị từ chối với `401 UNAUTHORIZED`.
  - Môi trường `Development` được phép bật endpoint `POST /api/v1/auth/dev-login` (nhận `email`) để kiểm thử thủ công các vai trò mà không cần gọi Google; endpoint này **bắt buộc tắt hoàn toàn** ngoài môi trường `Development`.
- **BR-26 (Cấp vai trò mặc định & chống tự nâng quyền):**
  - Khi người dùng đăng nhập Google bằng một `email` chưa tồn tại trong bảng `users`, hệ thống tự động tạo tài khoản mới với vai trò mặc định **`STUDENT`** (tên hiển thị, email và `google_subject` lấy từ Google ID Token).
  - Các vai trò đặc quyền (**`COORDINATOR`**, **`ADMIN`**) chỉ được cấp thông qua dữ liệu khởi tạo (seed) hoặc cấu hình của quản trị hệ thống — luồng đăng nhập Google không bao giờ tự nâng quyền.
  - Nếu `email` đã được seed sẵn với vai trò `COORDINATOR` hoặc `ADMIN` (và `google_subject` đang `NULL`), lần đăng nhập Google đầu tiên sẽ liên kết `google_subject` vào bản ghi đó và giữ nguyên vai trò đã cấp.
- **BR-27 (Kiểm soát truy cập theo vai trò — RBAC & quyền sở hữu tài nguyên):**
  - Mọi endpoint nghiệp vụ phải khai báo rõ tập vai trò được phép truy cập (`STUDENT`, `COORDINATOR`, `ADMIN`). Tài khoản đã xác thực nhưng không thuộc vai trò cho phép bị từ chối với `403 FORBIDDEN_ROLE`.
  - Quyền hạn giữa 3 vai trò được tách bạch rõ:
    - **`STUDENT`**: tra cứu trạm/chuyến; đặt chỗ/vào hàng chờ; xem vé cá nhân; hủy vé, phản hồi Offer, đổi chuyến trên vé của chính mình; xem và đánh dấu đã đọc thông báo của chính mình.
    - **`COORDINATOR`**: tra cứu trạm/chuyến; xem danh sách có chỗ/hàng chờ (`roster`), bắt đầu đón khách (`BOARDING`), điểm danh (`BOARDED`/`NO_SHOW`), hoàn tất chuyến (`COMPLETED`); xem và đánh dấu đã đọc thông báo của chính mình. Không có quyền đặt vé, không được mở/sửa/hủy chuyến hay gỡ khóa vi phạm.
    - **`ADMIN`**: tra cứu trạm/chuyến; quản lý điểm tập kết (`Stop`); mở/đổi giờ/hủy chuyến; xem nhật ký vi phạm `NO_SHOW` và gỡ khóa đặt chỗ cho sinh viên; xem và đánh dấu đã đọc thông báo của chính mình. Không thực hiện điểm danh thay `COORDINATOR` và không đặt vé như `STUDENT`.
  - **Quyền sở hữu tài nguyên cá nhân (Ownership):** Các thao tác trên vé (`cancel`, `offer-response`, `switch-trip`) chỉ chủ sở hữu vé (`booking.student_id == currentUser.id`) mới được phép thực hiện; các thao tác trên thông báo (`read`) chỉ chủ sở hữu thông báo (`notification.user_id == currentUser.id`) mới được phép thực hiện.

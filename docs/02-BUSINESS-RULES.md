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
- **BR-03 (Khung ca `slotKey` theo giờ học ĐH FPT & kiểm soát khoảng giờ khởi hành):**
  Mỗi chuyến phải gắn với một **ngày chạy (`serviceDate`)**, một **khung ca (`slotKey`)** và một **giờ khởi hành (`departureTime`)** cụ thể do Quản trị viên (`ADMIN`) thiết lập khi mở chuyến.
  - Bốn khung giờ học chuẩn của ĐH FPT TP.HCM được lưu trong cấu hình hệ thống *(không cần bảng DB riêng)*:
    - `SLOT_1_MORNING`: `07:00 – 09:15`
    - `SLOT_2_MORNING`: `09:30 – 11:45`
    - `SLOT_3_AFTERNOON`: `12:30 – 14:45`
    - `SLOT_4_EVENING`: `15:00 – 17:15`
  - Các trạm khác nhau và hai chiều đi/về (`TO_CAMPUS`, `FROM_CAMPUS`) được phép có **giờ khởi hành khác nhau**, **nhưng bắt buộc phải nằm trong khoảng giờ hợp lệ của `slotKey` theo chiều (theo múi giờ Việt Nam `+07:00`)** để không quá sớm hoặc quá trễ so với ca học:
    - Chiều **`TO_CAMPUS`** (từ trạm đến ĐH FPT — trễ nhất **30 phút trước giờ vào slot** tùy khoảng cách để kịp giờ học): nằm trong `[slotStart - 90 phút, slotStart - 30 phút]` *(cấu hình: `TO_CAMPUS_EARLY_MINUTES = 90`, `TO_CAMPUS_LATEST_BEFORE_START_MINUTES = 30`)*.
    - Chiều **`FROM_CAMPUS`** (từ ĐH FPT về trạm — xuất phát **sớm nhất 15 phút** và **trễ nhất 60 phút** sau khi kết thúc slot): nằm trong `[slotEnd + 15 phút, slotEnd + 60 phút]` *(cấu hình: `FROM_CAMPUS_MIN_AFTER_END_MINUTES = 15`, `FROM_CAMPUS_MAX_AFTER_END_MINUTES = 60`)*.
    - Nếu `departureTime` nằm ngoài khoảng hợp lệ của `(slotKey, direction)` → từ chối với `400 VALIDATION_ERROR`.
  - `slotKey` dùng ở tầng nghiệp vụ để **gom theo ca học** phục vụ giới hạn tối đa 1 vé active/ca (`BR-09`) và đổi chuyến cùng ca (`BR-10`); giao diện sinh viên phải hiển thị **giờ khởi hành thực tế (`departureTime`)** của từng chuyến theo trạm và chiều, không dùng nhãn ca cố định gây hiểu nhầm mọi trạm chạy cùng giờ.
- **BR-04 (Quản lý đội xe, Sức chứa & Thời gian mở chuyến hợp lệ):**
  - Hệ thống quản lý danh mục **Xe bus (`Vehicle`)** gồm: tên/mã xe (`name`), biển số chuẩn hóa duy nhất (`licensePlate`), màu xe (`color`), số ghế thật (`capacity >= 1`), **trạm ngoài trường phụ trách (`assignedStopId`, với `isCampus = false`) hoặc để trống (`null`) cho _xe dự phòng_ dùng chung mọi trạm** và trạng thái hoạt động (`isActive`). Không xóa cứng xe đã từng gắn chuyến để giữ lịch sử.
  - **Vòng đời chuyến khi mở:** Quản trị viên (`ADMIN`) mở chuyến (`POST /admin/trips`) ở trạng thái **`DRAFT` (bản nháp, mặc định)** hoặc công bố ngay (`publishNow = true` → `OPEN`). `DRAFT` **vô hình** với `STUDENT` và `COORDINATOR` (không xuất hiện ở tra cứu, không đặt vé/chuyển chuyến được — trả `404 RESOURCE_NOT_FOUND`) và `TripLockWorker`/`PickupReminderWorker` bỏ qua `DRAFT`. `DRAFT` được sửa mọi trường (`PUT`), xóa hẳn (`DELETE`, giải phóng xe ngay) hoặc **công bố** (`DRAFT → OPEN`, từng chuyến hoặc cả ngày) khi `now < T - 12 giờ` và trạm + xe đều `isActive = true` (quá mốc → `422 BOOKING_WINDOW_CLOSED`, trạm/xe đã tắt → `400 VALIDATION_ERROR`). Công bố cả ngày là **tất cả hoặc không**: có lỗi thì không chuyến nào đổi trạng thái; có chuyến quá mốc → `422`, còn lại nếu có trạm/xe đã tắt → `400`; `details.failures` liệt kê đủ `tripCode` lỗi.
  - **Chọn xe & sức chứa:** khi mở chuyến **bắt buộc chọn 1 xe (`vehicleId`)** đang hoạt động, thuộc đúng trạm ngoài trường của tuyến **hoặc là xe dự phòng**. Sức chứa mặc định lấy từ `vehicle.capacity` (cho phép `1 <= capacity <= vehicle.capacity`); `departureTime` phải ở tương lai (với `publishNow = true` phải thêm `now < T - 12 giờ`). Danh sách chọn xe mặc định chỉ hiện xe của trạm; xe dự phòng chỉ hiện khi bật tùy chọn *Gồm xe dự phòng*. Chuyến tạo trước khi có danh mục xe có thể có `vehicleId = null`: chỉ bắt buộc xe khi **tạo mới**, mọi thao tác khác phải chịu được `vehicleId = null`.
  - **Chống trùng xe theo Slot & Chiều (`409 VEHICLE_CONFLICT`):** Trong cùng tổ hợp `(serviceDate, slotKey, direction)`, mỗi xe chỉ được phân cho **tối đa 1 chuyến chưa hủy (`status != CANCELLED`, kể cả `DRAFT`)**. Một xe vẫn có thể chạy 1 chuyến `TO_CAMPUS` và 1 chuyến `FROM_CAMPUS` trong cùng ngày & cùng slot (hai khung giờ cách nhau theo `BR-03`); chuyến `CANCELLED` hoặc `DRAFT` bị xóa sẽ giải phóng xe. Xe dự phòng chỉ bị chặn trùng theo cùng tổ hợp này, không ràng buộc theo trạm.
  - **Bảo vệ khi sửa/tắt Xe (`Vehicle`):**
    - Tắt (`isActive = false`) luôn được phép để ngừng mở chuyến mới; API trả `activeTripCount` (chuyến `DRAFT`/`OPEN`/`LOCKED`/`BOARDING`), giao diện gắn cảnh báo **"Xe tạm ngưng — Cần đổi xe"** trên các chuyến đó, và hệ thống chặn công bố (`DRAFT → OPEN`) cùng `start-boarding` (`LOCKED → BOARDING`, `409 INVALID_STATE_TRANSITION`) khi xe đang tắt (bỏ qua nếu chuyến `vehicleId = null`). Nếu không có xe thay thế, Admin hủy chuyến (không tính lỗi sinh viên).
    - Đổi `assignedStopId` (kể cả trạm ↔ dự phòng) bị chặn `400 VALIDATION_ERROR` nếu xe còn chuyến `DRAFT`/`OPEN`/`LOCKED`/`BOARDING`.
    - Giảm `capacity` bị chặn `400 VALIDATION_ERROR` nếu nhỏ hơn số ghế đã giữ (`bookedSeats`) trên chuyến `OPEN`/`LOCKED`/`BOARDING` hoặc nhỏ hơn `trip.capacity` trên chuyến `DRAFT`.
    - Sửa `licensePlate`/`color` bị chặn `409 INVALID_STATE_TRANSITION` nếu xe đang gắn chuyến `LOCKED`/`BOARDING` (tránh sinh viên nhìn nhầm xe ở bến).
  - **Bảo vệ khi sửa/tắt Trạm (`Stop`):**
    - Tắt trạm (`isActive = false`) bị chặn `409 INVALID_STATE_TRANSITION` nếu `isCampus = true` hoặc còn chuyến `DRAFT`/`OPEN`/`LOCKED`/`BOARDING` mà trạm là điểm đầu **hoặc** điểm cuối.
    - Sửa `name`/`address` (giá trị thực sự đổi) bị chặn `409 INVALID_STATE_TRANSITION` nếu còn chuyến `LOCKED`/`BOARDING` (đổi điểm đón sát giờ sẽ gây `NO_SHOW` oan). Khi chỉ có chuyến `DRAFT` hoặc `OPEN` thì được sửa; chuyến `OPEN` có vé active thì gửi `STOP_INFO_UPDATED` (1 thông báo/vé).
  - `ADMIN` chịu trách nhiệm quản lý danh mục điểm tập kết (`Stop`) và danh mục xe (`Vehicle`).

---

## Nhóm 2: Đặt chỗ & Xử lý đồng thời (`BR-05` – `BR-08`)

- **BR-05 (Quyền đặt chỗ của sinh viên):**
  Chỉ tài khoản có vai trò `STUDENT` và **không đang bị khóa quyền đặt chỗ** (`bookingBannedUntil == null` hoặc `bookingBannedUntil <= now`) mới được đăng ký chuyến mới, vào hàng chờ hoặc đổi chuyến.
- **BR-06 (Điều kiện chuyến nhận đăng ký & Giới hạn đặt trước tối đa 1 tháng):**
  Sinh viên chỉ có thể đăng ký vào chuyến thỏa mãn đồng thời:
  1. Chuyến đang ở trạng thái `OPEN`.
  2. Thời điểm hiện tại phải **trước mốc chốt danh sách ít nhất 12 giờ** (`now < T - 12 giờ`, *(cấu hình: `TRIP_LOCK_HOURS = 12`)*).
  3. Ngày chạy của chuyến chỉ được phép nằm trong phạm vi **tối đa 1 tháng (30 ngày) tính từ ngày hiện tại** (`serviceDate <= today + 30 ngày`, *(cấu hình: `MAX_ADVANCE_BOOKING_DAYS = 30`)*).
  - Nếu vi phạm bất kỳ điều kiện nào trên đây, hệ thống từ chối với lỗi `422 BOOKING_WINDOW_CLOSED`.
- **BR-07 (Nguyên tắc giữ ghế & Xử lý đồng thời ghế cuối):**
  - Tổng số ghế đang bị chiếm trên chuyến được tính bằng:
    `occupiedSeats = count(CONFIRMED) + count(BOARDED) + count(NO_SHOW)`.
  - Số ghế còn trống thực tế: `availableSeats = capacity - occupiedSeats` (luôn thỏa mãn `availableSeats >= 0`).
  - Khi hai hoặc nhiều yêu cầu cùng đặt **ghế cuối cùng** (`availableSeats == 1`) tại cùng thời điểm, hệ thống phải xử lý nguyên tử (atomic lock / transaction) để **chỉ duy nhất 1 lượt được xác nhận `CONFIRMED`**.
  - Các lượt đến sau khi `availableSeats == 0`:
    - Nếu yêu cầu cho phép vào hàng chờ (`joinWaitlistIfFull = true`), hệ thống tạo vé trạng thái `WAITLISTED` và cấp số thứ tự chờ (`waitlistPosition`).
    - Nếu không cho phép vào hàng chờ (`joinWaitlistIfFull = false`), hệ thống từ chối yêu cầu với lỗi chuyến đã đầy (`TRIP_FULL`).
- **BR-08 (Không chen ngang hàng chờ):**
  Nếu chuyến đang có ít nhất 1 sinh viên ở trạng thái `WAITLISTED`, không có ghế trống nào được mở cho người mới đặt trực tiếp `CONFIRMED`; mọi chỗ trống nhả ra trước mốc chốt danh sách phải tự động đẩy lên theo đúng thứ tự hàng chờ (`BR-14`).

---

## Nhóm 3: Giới hạn 1 vé/slot & Chức năng Đổi chuyến (`BR-09` – `BR-11`)

- **BR-09 (Tối đa 1 vé active trên cùng khung slot & chiều):**
  Với cùng một tổ hợp `(studentId, serviceDate, slotKey, direction)`, mỗi sinh viên chỉ được sở hữu **tối đa 1 vé đang hoạt động** (thuộc một trong các trạng thái: `CONFIRMED`, `WAITLISTED`).
  - *Lưu ý:* Sinh viên vẫn có thể đặt thêm vé ở **chiều ngược lại** trong cùng ngày hoặc ở **khung slot khác**.
- **BR-10 (Chức năng Đổi chuyến cùng khung slot):**
  Khi sinh viên muốn chuyển từ chuyến hiện tại sang chuyến khác trong cùng `(serviceDate, slotKey, direction)`:
  - **Chỉ cho phép đổi sang chuyến đang còn ghế trống (`availableSeats > 0`)**. Hệ thống **không cho phép** dùng chức năng Đổi chuyến để chuyển vào hàng chờ của chuyến đã đầy.
  - Nếu chuyến mới đã đầy, sinh viên muốn xếp hàng chờ thì phải chủ động **Hủy vé hiện tại** (nếu còn trước mốc chốt danh sách 12 giờ) rồi mới **Đăng ký** vào chuyến mới.
- **BR-11 (Tính toàn vẹn khi Đổi chuyến):**
  - Thao tác Đổi chuyến phải thực hiện **nguyên tử (atomic)**: chỉ khi đặt thành công ghế `CONFIRMED` trên chuyến mới thì vé cũ mới chuyển sang `CANCELLED`. Nếu chuyến mới vừa hết ghế đúng lúc bấm đổi, vé cũ vẫn giữ nguyên trạng thái ban đầu.
  - Nếu vé cũ trước khi đổi đang giữ ghế (`CONFIRMED`) và thời điểm đổi vẫn trước `T_cũ - 12 giờ`, ghế nhả ra ở chuyến cũ sẽ tự động đẩy người đứng đầu hàng chờ của chuyến cũ lên `CONFIRMED` theo `BR-14` (hoặc cộng lại `availableSeats` nếu không còn ai chờ).
  - Cả chuyến cũ và chuyến mới đều phải đang `OPEN`, thỏa điều kiện thời gian `now < T - 12 giờ` và nằm trong phạm vi đặt trước tối đa `30 ngày` (`BR-06`).

---

## Nhóm 4: Hủy vé, Chốt danh sách 12 giờ & Tự động đẩy Hàng chờ (`BR-12` – `BR-17`)

- **BR-12 (Thời hạn hủy vé — Mốc chốt danh sách 12 giờ trước khởi hành):**
  - Sinh viên chỉ được phép hủy vé (`CONFIRMED` hoặc `WAITLISTED`) khi **trước giờ khởi hành của chuyến ít nhất 12 giờ** (`now < T - 12 giờ`, *(cấu hình: `TRIP_LOCK_HOURS = 12`)*).
  - Từ mốc **12 giờ trước giờ khởi hành** trở đi (`now >= T - 12 giờ`), chuyến đã **chốt danh sách**: nút Hủy trên giao diện bị **vô hiệu hóa (disabled)** và hệ thống từ chối mọi yêu cầu hủy với lỗi `422 CANCELLATION_WINDOW_CLOSED`. Sinh viên có vé `CONFIRMED` nhưng không xuất hiện sẽ bị Điều phối viên đánh dấu `NO_SHOW` khi điểm danh và nhận cảnh báo vi phạm (`BR-20`, `BR-21`).
- **BR-13 (Thứ tự hàng chờ FIFO):**
  Hàng chờ của mỗi chuyến được sắp xếp theo thứ tự vào hàng (`queueSeq` tăng dần). Thứ tự chờ hiển thị cho sinh viên (`waitlistPosition`) là vị trí thực tế của vé `WAITLISTED` đó so với các vé `WAITLISTED` khác đứng trước trên cùng chuyến.
- **BR-14 (Tự động đẩy người đứng đầu hàng chờ lên `CONFIRMED` & Thông báo nhắc hủy):**
  Khi một ghế `CONFIRMED` bị hủy (hoặc được nhả ra do Đổi chuyến) trước mốc chốt danh sách (`now < T - 12 giờ`) và chuyến vẫn còn người ở trạng thái `WAITLISTED`:
  - Hệ thống tự động chọn người đứng đầu hàng chờ hợp lệ (`WAITLISTED` có `queueSeq` nhỏ nhất và không đang bị khóa đặt chỗ) và **chuyển thẳng vé đó sang trạng thái `CONFIRMED`** trong cùng transaction (ghế vẫn ở trạng thái bị chiếm, không tăng `availableSeats`).
  - Hệ thống gửi ngay thông báo **`WAITLIST_PROMOTED`** cho sinh viên vừa được đẩy lên có chỗ chính thức, kèm nội dung **nhắc rõ: nếu không còn nhu cầu đi chuyến này, hãy chủ động bấm Hủy trước mốc chốt danh sách (`T - 12 giờ`) để hệ thống đẩy người tiếp theo trong hàng chờ lên**.
- **BR-15 (Hủy vé sau khi được đẩy từ hàng chờ — Đẩy dây chuyền):**
  - Vé vừa được tự động đẩy từ `WAITLISTED` → `CONFIRMED` có đầy đủ quyền như vé `CONFIRMED` bình thường: sinh viên có thể bấm **Hủy vé** trước mốc `T - 12 giờ` (`BR-12`) để hệ thống tự động đẩy người `WAITLISTED` kế tiếp lên `CONFIRMED` theo `BR-14` (hoặc trả lại `availableSeats` nếu không còn ai chờ).
  - Nếu sinh viên không hủy trước mốc `T - 12 giờ`, nút Hủy sẽ bị vô hiệu hóa; trường hợp không lên xe sẽ bị tính `NO_SHOW` và gửi cảnh báo theo `BR-20`, `BR-21`.
- **BR-16 (Xử lý sinh viên bị khóa đặt chỗ trong hàng chờ):**
  Khi xét đẩy hàng chờ theo `BR-14`, nếu người đứng đầu (`queueSeq` nhỏ nhất) hiện đang bị khóa quyền đặt chỗ (`bookingBannedUntil > now`):
  - Hệ thống bỏ qua tài khoản đó (chuyển vé `WAITLISTED` sang `EXPIRED` và gửi thông báo `WAITLIST_EXPIRED`), rồi tiếp tục xét người `WAITLISTED` kế tiếp theo đúng thứ tự `queueSeq`.
  - Nếu sau khi duyệt hết không còn sinh viên hợp lệ nào trong hàng chờ → cộng lại `availableSeats` thêm `1`.
- **BR-17 (Chốt danh sách & Đóng chuyến tại mốc `T - 12 giờ`):**
  Tại mốc `T - 12 giờ`, chuyến tự động chuyển trạng thái từ `OPEN` sang `LOCKED` để chốt danh sách đón khách chính thức: ngừng nhận đăng ký mới, ngừng cho đổi chuyến và khóa hoàn toàn chức năng hủy vé. Toàn bộ các vé vẫn còn ở trạng thái `WAITLISTED` tại thời điểm chốt danh sách tự động chuyển sang `EXPIRED` và gửi thông báo `WAITLIST_EXPIRED` cho sinh viên.

---

## Nhóm 5: Điều hành (Admin), Điểm danh (Điều phối viên) & Xử lý No-Show (`BR-18` – `BR-22`)

- **BR-18 (Phân quyền điều hành chuyến & Xem danh sách tách biệt):**
  - Chỉ `ADMIN` có quyền quản lý danh mục trạm (`Stop`) và xe (`Vehicle`), mở/sửa/xóa bản nháp, công bố, cập nhật giờ khởi hành, đổi xe hoặc hủy chuyến. Khi `ADMIN` đổi giờ, đổi xe hoặc hủy chuyến, hệ thống gửi thông báo ngay tới toàn bộ sinh viên có vé active (`CONFIRMED` / `WAITLISTED`) trên chuyến; nếu hủy chuyến, toàn bộ vé active chuyển sang `CANCELLED` (không tính lỗi cho sinh viên và giải phóng xe đã gán).
  - **Ma trận sửa chuyến theo trạng thái** (bảo vệ sinh viên khỏi mất quyền hủy hoặc lỡ xe):

    | Trạng thái | Sửa mọi trường (`PUT`) | Xóa | Công bố | Đổi giờ (`PATCH`) | Sửa `capacity` | Đổi xe | Hủy chuyến |
    | :--- | :---: | :---: | :---: | :--- | :--- | :--- | :---: |
    | `DRAFT` | ✅ | ✅ | ✅ (`now < T-12h`, trạm + xe active) | `409` | `409` | `409` (dùng `PUT`) | `409` (dùng Xóa) |
    | `OPEN` | `409` | `409` | — | ✅ cần `now < newT-12h`, cùng `serviceDate`, đúng cửa sổ slot, kèm `reason` | ✅ `bookedSeats <= capacity <= vehicle.capacity`; tăng thì đẩy hàng chờ (`BR-14`) | ✅ + đẩy hàng chờ | ✅ |
    | `LOCKED` | `409` | `409` | — | ✅ **chỉ dời trễ hơn** (`newT > oldT`), chuyến **vẫn `LOCKED`** | `409` | ✅, không đẩy hàng chờ | ✅ |
    | `BOARDING` | `409` | `409` | — | `409` | `409` | ✅ khẩn cấp, không đẩy hàng chờ | ✅ |
    | `COMPLETED` / `CANCELLED` | `409` | `409` | — | `409` | `409` | `409` | `409` |

  - **Đổi giờ (`PATCH /admin/trips/{tripId}`):** các trường `departureTime?`, `capacity?`, `reason?` (cần ít nhất 1 trường); `reason` (≤ 500 ký tự) bắt buộc **khi và chỉ khi** `departureTime` thay đổi; gửi lại đúng giờ cũ nghĩa là không đổi (không thông báo). Đổi giờ hợp lệ reset `reminder_sent_at` và gửi `TRIP_RESCHEDULED`. Ở `OPEN`, giờ mới phải còn trước `T_mới - 12 giờ` (nếu không → `400 VALIDATION_ERROR`, vì sinh viên đang giữ vé sẽ bất ngờ mất quyền hủy). Ở `LOCKED`, chỉ cho dời **trễ hơn**; chuyến **không** tự mở lại `OPEN`, nút Hủy vé vẫn khóa và không nhận đặt vé mới. **Rủi ro đã chấp nhận:** giờ mới có thể xa hơn mốc `T - 12 giờ` hiện tại nhưng sinh viên vẫn không tự hủy được; giảm thiểu bằng việc giờ mới luôn nằm trong cửa sổ `TripSlotSchedule` của slot đó, thông báo `TRIP_RESCHEDULED` nêu rõ "danh sách đã chốt, không hủy vé được", và Admin luôn có thể hủy chuyến (không tính lỗi sinh viên).
  - **Đổi xe (`PATCH /admin/trips/{tripId}/vehicle`, bắt buộc `reason`):** chỉ cho chuyến `OPEN`/`LOCKED`/`BOARDING`. Xe mới phải `isActive = true`, thuộc đúng trạm ngoài trường của tuyến **hoặc là xe dự phòng**, chưa bận ở `(serviceDate, slotKey, direction)` (`409 VEHICLE_CONFLICT`), và `newVehicle.capacity >= bookedSeats` với `bookedSeats = trip.capacity - trip.availableSeats` (áp dụng thống nhất cho mọi trạng thái; sai → `400 VALIDATION_ERROR`). Hệ thống cập nhật `vehicleId`, `vehicleLabel`, `capacity` và `availableSeats = newCapacity - bookedSeats`, rồi gửi `TRIP_VEHICLE_CHANGED`.
  - **Đẩy hàng chờ khi tăng ghế (`BR-14`) chỉ xảy ra ở `OPEN` và `now < T - 12 giờ`.** Ở `LOCKED`/`BOARDING`, đổi sang xe lớn hơn (vd xe 30 chỗ hỏng, đổi xe dự phòng 45 chỗ) làm `availableSeats` tăng nhưng chuyến **giữ nguyên trạng thái**, **không** đẩy ai (`WAITLISTED` đã hết hạn ở `T - 12 giờ`) và **không** mở đặt chỗ (đặt vé mới vẫn `422 BOOKING_WINDOW_CLOSED`).
  - `COORDINATOR` có quyền xem tách biệt 2 danh sách của mỗi chuyến để phục vụ đón khách (nhưng không được sửa lịch/hủy/mở chuyến):
    1. **Danh sách có chỗ:** gồm các vé `CONFIRMED`, `BOARDED`, `NO_SHOW`.
    2. **Danh sách chờ:** gồm các vé `WAITLISTED` theo đúng thứ tự `queueSeq` (trước khi chốt danh sách).
- **BR-19 (Điểm danh lên xe & Đối chiếu sức chứa):**
  - Khi xe chuẩn bị đón khách tại bến (chuyến đã `LOCKED`, trước giờ khởi hành), Điều phối viên chuyển chuyến sang `BOARDING` và đánh dấu từng sinh viên trong danh sách `CONFIRMED` thành `BOARDED` (đã lên xe) hoặc `NO_SHOW` (vắng mặt).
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
  - Nếu tổng số vi phạm trong cửa sổ `< 3` (ví dụ lần 1, lần 2): gửi và hiển thị thông báo cảnh báo `NO_SHOW_WARNING` kèm số lần đã vi phạm.
  - Nếu tổng số vi phạm đạt ngưỡng **`>= 3` lần** *(cấu hình: `MAX_NO_SHOW_THRESHOLD = 3`)*: hệ thống tự động đặt `bookingBannedUntil = now + 7 ngày` *(cấu hình: `BAN_DURATION_DAYS = 7`)* và gửi thông báo `BOOKING_RESTRICTED`.
- **BR-22 (Ảnh hưởng khi bị khóa & Gỡ khóa ngoại lệ bởi Admin):**
  - Trong thời gian `now < bookingBannedUntil`, sinh viên không thể tạo booking mới, vào waitlist hay đổi chuyến (và sẽ bị bỏ qua khi xét đẩy hàng chờ theo `BR-16`); tuy nhiên các vé `CONFIRMED` đã đặt hợp lệ trước thời điểm bị khóa vẫn có hiệu lực sử dụng và vẫn có thể hủy nếu còn trước mốc chốt danh sách `T - 12 giờ`.
  - Chỉ `ADMIN` có quyền xem nhật ký vi phạm `NO_SHOW` của sinh viên và thực hiện gỡ khóa thủ công (`unban`, đặt `bookingBannedUntil = null`) khi sinh viên có lý do khiếu nại hợp lệ.

---

## Nhóm 6: Thông báo trong ứng dụng (`BR-23` – `BR-24`)

- **BR-23 (Các sự kiện sinh In-app Notification):**
  Hệ thống tạo bản ghi `Notification` cho sinh viên trong các trường hợp:
  1. `PICKUP_REMINDER`: Nhắc giờ đón trước khi xe chạy (mặc định tại `T - 45 phút` *(cấu hình)* cho sinh viên giữ vé `CONFIRMED`).
  2. `TRIP_RESCHEDULED` / `TRIP_VEHICLE_CHANGED` / `TRIP_CANCELLED`: Quản trị viên đổi giờ chạy, đổi xe (kèm biển số và màu xe mới) hoặc hủy chuyến.
  3. `WAITLIST_PROMOTED`: Tự động được đẩy từ hàng chờ lên có chỗ chính thức (`CONFIRMED`) — kèm lời nhắc chủ động hủy trước mốc chốt danh sách (`T - 12 giờ`) nếu không còn nhu cầu đi để đẩy người đứng sau lên.
  4. `WAITLIST_EXPIRED`: Chuyến đã chốt danh sách tại mốc `T - 12 giờ` mà vé chờ chưa được đẩy lên (hoặc bị bỏ qua do đang bị khóa đặt chỗ).
  5. `NO_SHOW_WARNING` / `BOOKING_RESTRICTED`: Cảnh báo vắng mặt hoặc thông báo tạm khóa đặt chỗ.
  6. `STOP_INFO_UPDATED`: Quản trị viên sửa tên/địa chỉ trạm khi trạm có chuyến `OPEN` kèm vé active (mỗi vé active nhận 1 thông báo cập nhật điểm đón).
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
    - **`STUDENT`**: tra cứu trạm/chuyến; đặt chỗ/vào hàng chờ; xem vé cá nhân; hủy vé và đổi chuyến trên vé của chính mình; xem và đánh dấu đã đọc thông báo của chính mình.
    - **`COORDINATOR`**: tra cứu trạm/chuyến; xem danh sách có chỗ/hàng chờ (`roster`), bắt đầu đón khách (`BOARDING`), điểm danh (`BOARDED`/`NO_SHOW`), hoàn tất chuyến (`COMPLETED`); xem và đánh dấu đã đọc thông báo của chính mình. Không có quyền đặt vé, không được mở/sửa/hủy chuyến hay gỡ khóa vi phạm.
    - **`ADMIN`**: tra cứu trạm/chuyến; quản lý điểm tập kết (`Stop`) và danh mục xe (`Vehicle`); mở/đổi giờ/đổi xe/hủy chuyến; xem nhật ký vi phạm `NO_SHOW` và gỡ khóa đặt chỗ cho sinh viên; xem và đánh dấu đã đọc thông báo của chính mình. Không thực hiện điểm danh thay `COORDINATOR` và không đặt vé như `STUDENT`.
  - **Quyền sở hữu tài nguyên cá nhân (Ownership):** Các thao tác trên vé (`cancel`, `switch-trip`) chỉ chủ sở hữu vé (`booking.student_id == currentUser.id`) mới được phép thực hiện; các thao tác trên thông báo (`read`) chỉ chủ sở hữu thông báo (`notification.user_id == currentUser.id`) mới được phép thực hiện.

---

## Nhóm 8: Bản đồ tuyến & Giờ đến dự kiến (`BR-28`)

- **BR-28 (Tọa độ trạm, tuyến lưu sẵn & giờ đến dự kiến):**
  - **Tọa độ trạm:** mỗi trạm (`Stop`) có thể có `latitude`/`longitude` do `ADMIN` nhập. Hai giá trị **cùng có hoặc cùng trống**; `latitude` thuộc `[-90, 90]`, `longitude` thuộc `[-180, 180]` (sai → `400 VALIDATION_ERROR`). TP.HCM xấp xỉ vĩ độ 10, kinh độ 106 — giao diện nhắc để tránh đảo hai ô.
  - **Tuyến lưu sẵn (`stop_routes`):** với mỗi trạm ngoài trường (`isCampus = false`) có tọa độ, `ADMIN` bấm "Tính lại tuyến" để hệ thống gọi dịch vụ tính đường **một lần** (OpenRouteService, hồ sơ `driving-car`) từ trạm tới trạm trường đang hoạt động có tọa độ, rồi lưu khoảng cách (mét), thời gian (giây) và hình học (GeoJSON `LineString`, thứ tự `[kinh độ, vĩ độ]`). Chiều ngược lại dùng chung tuyến (đảo hình học). Mọi request của sinh viên/điều phối **chỉ đọc dữ liệu đã lưu**, không gọi dịch vụ ngoài.
  - **Giờ đến dự kiến:** `estimatedArrivalTime = departureTime + duration_seconds` của tuyến thuộc trạm ngoài trường của chuyến (điểm đầu nếu `TO_CAMPUS`, điểm cuối nếu `FROM_CAMPUS`). Đây là thời gian lúc đường thoáng nên giao diện luôn gọi là **"dự kiến"**, không phải cam kết. Trạm chưa có tuyến thì **không có giờ đến** (`null`) và giao diện ẩn dòng giờ đến cùng nút "Xem tuyến".
  - **Đổi tọa độ trạm** (giá trị thực sự đổi) → xóa tuyến đã lưu trong cùng lần lưu, để không dùng dữ liệu lỗi thời; giờ đến biến mất cho tới khi tính lại. Trạm ngoài trường đổi tọa độ chỉ xóa tuyến của chính nó; **trạm trường** (`isCampus`) đổi tọa độ thì xóa **mọi** tuyến, vì trường là điểm cuối của tất cả tuyến. Gửi lại đúng tọa độ cũ thì giữ tuyến.
  - **Dịch vụ tính đường lỗi, quá 10 giây hoặc thiếu khóa cấu hình** → `503 SERVICE_UNAVAILABLE` kèm thông báo tiếng Việt; không ảnh hưởng đặt vé, tra cứu hay các thao tác khác.

## Nhóm 9: Gợi ý đổi xe tối ưu chi phí (`BR-29`)

- **BR-29 (Gợi ý đổi xe cho `ADMIN`):**
  - **Chỉ gợi ý, không tự đổi:** hệ thống tính theo yêu cầu khi `ADMIN` xem (`GET /admin/vehicle-suggestions?serviceDate=`), không lưu kết quả, không có worker. Gợi ý chỉ có hiệu lực khi `ADMIN` bấm "Áp dụng", lúc đó dùng đúng chức năng đổi xe sẵn có (`PATCH /admin/trips/{tripId}/vehicle`, `BR-04`) với `reason` tự điền "Gợi ý hệ thống: …"; mọi ràng buộc và thông báo `TRIP_VEHICLE_CHANGED` của chức năng đó giữ nguyên.
  - **Dữ liệu đầu vào:** xe có `fuelConsumptionLitersPer100Km` và `averageSpeedKmh` (cùng nullable; xe thiếu một trong hai không tham gia gợi ý). Chuyến phải có tuyến đã lưu của trạm ngoài trường (`BR-28`); thiếu tuyến thì **không gợi ý** (không đoán).
  - **Chi phí xăng của một chuyến** = `quãng đường tuyến (km) × fuelConsumptionLitersPer100Km ÷ 100 × Fleet:FuelPricePerLiter`. Giá xăng mặc định chỉ là giả định, `ADMIN` chỉnh trong cấu hình. Mọi con số tiền hiển thị là **ước tính**.
  - **Hai loại gợi ý:**
    - `WAITLIST_RESCUE`: chỉ cho chuyến `OPEN` và **trước `T − 12 giờ`** đang có vé `WAITLISTED` (sau mốc này hàng chờ đã hết hạn, `BR-12`, `BR-17`). Xe mới phải chứa được số vé đã giữ cộng số người chờ.
    - `FUEL_SAVING`: xe hiện tại dư nhiều chỗ và có xe nhỏ hơn rẻ xăng hơn. Chuyến `OPEN` phải chừa chỗ cho người đặt thêm: số ghế xe mới ≥ vé đã giữ × (1 + `Fleet:SeatHeadroomRatio`, mặc định 0,2), tối thiểu +2; chuyến `LOCKED` không cần chừa. Chỉ gợi ý khi tiết kiệm ≥ `Fleet:MinSavingRatio` (mặc định 10%).
  - **Xe ứng viên hợp lệ:** đang hoạt động; là xe dự phòng hoặc thuộc đúng trạm ngoài trường của chuyến (`BR-04`); chưa gắn chuyến chưa hủy khác trong cùng `(serviceDate, slotKey, direction)`; sức chứa ≥ số ghế đã giữ (`capacity − availableSeats`).
  - **Tối ưu theo nhóm `(serviceDate, slotKey, direction)`:** các chuyến cùng nhóm được gán xe cùng lúc theo bài toán gán chi phí nhỏ nhất, nên một xe không được gợi ý cho hai chuyến. "Giữ xe hiện tại" luôn là lựa chọn hợp lệ nên kết quả không bao giờ tệ hơn hiện trạng; không gợi ý đổi qua đổi lại.
  - **Không gây mất chỗ:** gợi ý không bao giờ chọn xe có sức chứa nhỏ hơn số vé đã giữ.
  - **Giờ đến dự kiến:** khi xe của chuyến có `averageSpeedKmh`, `estimatedArrivalTime = departureTime + quãng đường ÷ vận tốc`; ngược lại dùng `duration_seconds` của tuyến như `BR-28`.

- **BR-30 (So sánh trước/sau & chuyến không cứu được):** mỗi gợi ý của `BR-29` kèm số liệu **trước** (xe hiện tại) và **sau** (xe gợi ý) để `ADMIN` thấy ai được phục vụ thêm và chi phí tăng/giảm trước khi bấm "Áp dụng". Vẫn tính theo yêu cầu, không lưu.
  - **Mỗi bên** gồm: xe, `confirmedCount` (vé `CONFIRMED`), `waitlistedCount` (vé `WAITLISTED`), `servedCount` (số sinh viên có chỗ), `unservedCount = confirmedCount + waitlistedCount − servedCount`, `fuelCostVnd` (công thức chi phí của `BR-29`), `estimatedArrivalTime` (quy tắc giờ đến của `BR-29`).
  - **Trước:** số liệu hiện tại, `servedCount = confirmedCount`.
  - **Sau:** mô phỏng đúng hiệu ứng của chức năng đổi xe (`BR-04`): sức chứa = sức chứa xe gợi ý; chỉ khi chuyến `OPEN` và trước `T − 12 giờ` thì số ghế dư mới được dùng để đẩy người chờ đủ điều kiện theo `BR-14` (bỏ qua người đang bị khóa), lần lượt theo `queueSeq`. Không gợi ý nào được có `after.servedCount < before.servedCount`.
  - **Chênh lệch** = sau − trước cho `servedCount`, `fuelCostVnd` (**dương = tăng chi phí**) và giờ đến (phút). Với `WAITLIST_RESCUE`, lý do nêu rõ "tốn thêm ~X đ để phục vụ thêm N sinh viên"; với `FUEL_SAVING`, `servedCount` không đổi và tiền tiết kiệm = −chênh lệch chi phí. Mọi con số tiền là **ước tính**.
  - **Cảnh báo ETA lệch:** với xe bên "sau" (hoặc xe hiện tại khi không có xe gợi ý), nếu xe có vận tốc và |giờ đến theo vận tốc − giờ đến theo `duration_seconds` của tuyến| > `Fleet:EtaWarnMinutes` (mặc định **10 phút**) thì gợi ý kèm cảnh báo, để `ADMIN` kiểm tra lại vận tốc khai báo.
  - **Chuyến không cứu được (`NO_SOLUTION`):** chuyến `OPEN`, trước `T − 12 giờ`, có vé `WAITLISTED`, đủ dữ liệu đầu vào của `BR-29`, nhưng sau bước tối ưu theo nhóm không nhận được gợi ý `WAITLIST_RESCUE` (không còn xe ứng viên lớn hơn, hoặc xe đó đã được gán cho chuyến khác cùng nhóm) → vẫn trả một mục loại `NO_SOLUTION`, không có xe gợi ý, lý do nêu thiếu bao nhiêu ghế. Mục này **không** có nút "Áp dụng".

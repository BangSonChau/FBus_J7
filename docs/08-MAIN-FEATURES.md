# 08. MAIN FEATURES — Danh mục tính năng chính theo từng Actor (`FBus_J7`)

> Tài liệu tổng hợp toàn bộ **tính năng chính (Main Features)** của hệ thống F-BUS được phân nhóm theo từng đối tượng sử dụng (`Actor`), ánh xạ trực tiếp sang User Stories (`03-USER-STORIES-AND-USE-CASES.md`), Business Rules (`02-BUSINESS-RULES.md`), API (`05-API-SPEC.md`) và lộ trình triển khai (`06-PLAN.md`).

---

## 1. Tổng quan các Actor trong hệ thống

| Actor | Role Code | Cách cấp quyền (`BR-26`) | Vai trò tổng quát |
| :--- | :--- | :--- | :--- |
| **Sinh viên** | `STUDENT` | Tự động tạo khi đăng nhập Google lần đầu (hoặc seed mẫu) | Tra cứu chuyến, đặt chỗ / vào hàng chờ, quản lý vé cá nhân, nhận thông báo. |
| **Điều phối viên trực bến** | `COORDINATOR` | Chỉ cấp qua seed / cấu hình hệ thống | Xem danh sách đón khách, điểm danh lên xe / vắng mặt, đối chiếu sức chứa, hoàn tất chuyến. |
| **Quản trị viên / Điều hành** | `ADMIN` | Chỉ cấp qua seed / cấu hình hệ thống | Quản lý điểm tập kết, mở / điều chỉnh / hủy chuyến, xem lịch sử vi phạm và gỡ khóa `NO_SHOW`. |
| **Hệ thống nền** | `SYSTEM` | Background Workers chạy định kỳ trên backend | Tự động chốt danh sách & khóa nút hủy trước 12 giờ (`TripLockWorker`), gửi nhắc giờ đón trước 45 phút (`PickupReminderWorker`). |

---

## 2. Nhóm tính năng dùng chung (`ALL ACTORS`)

Áp dụng cho cả 3 vai trò `STUDENT`, `COORDINATOR`, `ADMIN` sau khi xác thực.

| Mã | Tính năng chính | Mô tả hành vi & Giá trị mang lại | US / BR | API chính | Phase |
| :--- | :--- | :--- | :--- | :--- | :---: |
| **F-01** | **Đăng nhập Google (JWT) & Điều hướng theo vai trò** | Đăng nhập bằng tài khoản Google (Gmail bất kỳ), nhận JWT chứa `sub` + `role`; email mới tự tạo tài khoản `STUDENT`, tài khoản `COORDINATOR`/`ADMIN` đã seed giữ nguyên quyền và liên kết `google_subject`. Giao diện tự điều hướng đúng màn hình theo vai trò và hỗ trợ đăng xuất. Môi trường `Development` có thêm `dev-login` để test nhanh các role. | `US-14`, `US-15`<br>`BR-25` – `BR-27` | `POST /auth/google`<br>`POST /auth/dev-login` *(Dev)* | Phase 1 |
| **F-02** | **Tra cứu điểm tập kết & Lịch chuyến xe** | Xem danh mục điểm đón/trả đang hoạt động và tra cứu chuyến theo ngày, chiều di chuyển (`TO_CAMPUS` / `FROM_CAMPUS`), trạm đón/trả, khung slot kèm sức chứa, số chỗ còn lại, số người chờ và trạng thái chuyến. | `US-01`<br>`BR-01` – `BR-03` | `GET /stops`<br>`GET /trips` | Phase 1 |
| **F-03** | **Trung tâm thông báo trong ứng dụng (In-app Notification)** | Xem danh sách thông báo của cá nhân theo thời gian mới nhất, hiển thị số lượng chưa đọc và đánh dấu đã đọc từng mục hoặc tất cả. Chỉ thao tác trên thông báo của chính mình. | `US-07`<br>`BR-23`, `BR-24`, `BR-27` | `GET /notifications/my`<br>`PATCH /notifications/{id}/read`<br>`POST /notifications/read-all` | Phase 3 |
| **F-21** | **Bản đồ tuyến & Giờ đến dự kiến** | `ADMIN` nhập tọa độ trạm và bấm "Tính lại tuyến" (gọi dịch vụ tính đường **một lần**, lưu vào hệ thống). Sinh viên và điều phối xem tuyến trên bản đồ (OpenStreetMap, chú thích nguồn) cùng **giờ đến dự kiến** (lúc đường thoáng) trên thẻ chuyến; trạm chưa có tuyến thì ẩn giờ đến và nút "Xem tuyến". Lỗi dịch vụ tính đường chỉ ảnh hưởng thao tác của `ADMIN` (`503`). | `US-01`, `US-11`<br>`BR-28` | `GET /stops`<br>`GET /stops/routes`<br>`GET /trips`<br>`POST /admin/stops/{stopId}/route/refresh` | Phase 4 |

---

## 3. Tính năng chính của Sinh viên (`STUDENT`)

> **Ranh giới quyền (`BR-27`):** Sinh viên chỉ được thao tác trên vé và thông báo của chính mình; không truy cập các chức năng điểm danh (`COORDINATOR`) hoặc quản trị trạm/chuyến/vi phạm (`ADMIN`).

| Mã | Tính năng chính | Mô tả chi tiết | US / BR | API chính | Phase |
| :--- | :--- | :--- | :--- | :--- | :---: |
| **F-04** | **Tìm kiếm & Xem tình trạng chuyến theo thời gian thực** | Lọc chuyến theo `serviceDate`, `direction`, `originStopId` / `destinationStopId` và chọn nhanh theo **giờ khởi hành thực tế** của tuyến/chiều đang xem (thay vì nhãn 4 slot cố định); hiển thị nổi bật giờ khởi hành (`departureTime`), **biển số xe dạng chip/huy hiệu kèm màu xe & tên xe**, sức chứa, `availableSeats`, `waitlistCount`, cảnh báo chốt `< 12 giờ`, nút chuyển nhanh ngày có chuyến và trạng thái vé hiện tại (`myBooking`). | `US-01`<br>`BR-01` – `BR-04` | `GET /stops`<br>`GET /trips` | Phase 1 |
| **F-05** | **Đặt chỗ & Xếp hàng chờ (tối đa trước 1 tháng, an toàn ghế cuối)** | Đặt ghế trên chuyến đang `OPEN`, trước mốc chốt danh sách `T - 12 giờ` và chỉ cho phép đặt trước tối đa **1 tháng (30 ngày)**. Xử lý nguyên tử khi nhiều người đặt cùng ghế cuối: tối đa 1 người `CONFIRMED`, người đến sau vào `WAITLISTED` theo thứ tự FIFO (`queueSeq`) hoặc nhận `409 TRIP_FULL`. Tự động chặn nếu trùng khung slot/chiều (`BR-09`) hoặc đang bị khóa do `NO_SHOW` (`BR-22`). | `US-02`<br>`BR-05` – `BR-09`, `BR-22` | `POST /trips/{tripId}/bookings` | Phase 1 |
| **F-06** | **Xem & dọn hiển thị màn hình "Vé của tôi"** | Theo dõi toàn bộ vé đang hoạt động (`ACTIVE`) và lịch sử (`HISTORY`), phân biệt rõ trạng thái `CONFIRMED`, `WAITLISTED` (kèm thứ tự chờ động `waitlistPosition`), `BOARDED`, `NO_SHOW`, `CANCELLED`, `EXPIRED`, hiển thị nổi bật **biển số + màu xe + tên xe** của chuyến và trạng thái nút Hủy (`canCancel`: bật khi trước `T - 12 giờ`, **disabled** từ mốc `T - 12 giờ` trở đi). Ở tab `HISTORY`, cho phép xóa/ẩn vé đã qua **khỏi giao diện** (`localStorage` trên trình duyệt, không xóa dưới DB). | `US-03`<br>`BR-04`, `BR-12` – `BR-14` | `GET /bookings/my` | Phase 1 |
| **F-07** | **Hủy vé trước mốc chốt danh sách 12 giờ** | Tự hủy vé (`CONFIRMED`, `WAITLISTED`) khi còn trước `T - 12 giờ`; từ mốc `T - 12 giờ` trở đi nút Hủy bị **vô hiệu hóa (disabled)** và API từ chối (`422 CANCELLATION_WINDOW_CLOSED`). Nếu hủy vé `CONFIRMED` trước hạn → tự động đẩy người đứng đầu hàng chờ lên `CONFIRMED` (nếu có). | `US-05`<br>`BR-12`, `BR-14`, `BR-15` | `POST /bookings/{bookingId}/cancel` | Phase 2 |
| **F-08** | **Tự động đẩy hàng chờ lên `CONFIRMED` kèm thông báo nhắc hủy** | Khi có ghế trống trước mốc `T - 12 giờ`, hệ thống tự động đẩy người đứng đầu hàng chờ hợp lệ từ `WAITLISTED` → `CONFIRMED` và gửi ngay thông báo `WAITLIST_PROMOTED`, nhắc rõ nếu không còn nhu cầu đi thì hãy chủ động hủy trước `T - 12 giờ` để hệ thống đẩy người phía sau lên (bỏ qua tài khoản đang bị ban). | `US-04`<br>`BR-14` – `BR-16` | *(Tự động trong `POST /bookings/{id}/cancel` & `switch-trip`)* | Phase 2 |
| **F-09** | **Đổi chuyến nguyên tử cùng khung slot** | Chuyển từ chuyến hiện tại sang chuyến khác **còn ghế trống** trong cùng `(serviceDate, slotKey, direction)` khi cả 2 chuyến đều trước `T - 12 giờ` và nằm trong phạm vi đặt trước `30 ngày` (1 tháng). Thực hiện nguyên tử: chỉ hủy vé cũ (và tự động đẩy hàng chờ chuyến cũ nếu có) khi đặt thành công ghế `CONFIRMED` trên chuyến mới; nếu chuyến mới đầy (`409 TARGET_TRIP_FULL`), vé cũ giữ nguyên. | `US-06`<br>`BR-06`, `BR-09` – `BR-11` | `POST /bookings/{bookingId}/switch-trip` | Phase 2 |
| **F-10** | **Nhận cảnh báo & thông báo cá nhân** | Nhận thông báo in-app cho các sự kiện: nhắc giờ đón (`T - 45 phút`), chuyến đổi giờ/bị hủy, tự động được đẩy lên từ hàng chờ (`WAITLIST_PROMOTED` kèm nhắc hủy trước 12 giờ), hết hàng chờ khi chốt danh sách (`WAITLIST_EXPIRED`), cảnh báo vắng mặt (`NO_SHOW_WARNING`) và thông báo tạm khóa đặt chỗ (`BOOKING_RESTRICTED`). | `US-07`<br>`BR-23`, `BR-24` | `GET /notifications/my`<br>`PATCH /notifications/{id}/read`<br>`POST /notifications/read-all` | Phase 3 |
| **F-22** | **Gợi ý hành trình từ/đến nhà** | Sinh viên bấm điểm nhà trên bản đồ, chọn chiều (từ trường về nhà / từ nhà đến trường), ngày và giờ muốn đi; hệ thống chọn **2 trạm ngoài trường gần nhà nhất** (đường chim bay, bỏ trạm thiếu tọa độ) và hiện chuyến `OPEN` còn ghế, chưa qua `T - 12 giờ`, khởi hành sớm nhất ở mỗi trạm kèm giờ đến trạm dự kiến; đặt chỗ bằng luồng hiện có. Phần xe buýt/metro xem bằng khung Google Maps nhúng (chỉ tải khi bấm) hoặc nút mở Google Maps; **không có tổng thời gian cả hành trình**. Chỉ frontend, không lưu điểm nhà, không dùng khóa API hay billing. | `US-01`<br>`BR-06`, `BR-12` | `GET /stops`<br>`GET /trips`<br>`POST /trips/{tripId}/bookings` | Phase 4 |

---

## 4. Tính năng chính của Điều phối viên trực bến (`COORDINATOR`)

> **Ranh giới quyền (`BR-18`, `BR-27`):** Điều phối viên chuyên trách tác nghiệp đón khách và điểm danh tại điểm tập kết; không có quyền mở/sửa/hủy chuyến, không quản lý trạm, không gỡ khóa vi phạm và không đặt vé như sinh viên.

| Mã | Tính năng chính | Mô tả chi tiết | US / BR | API chính | Phase |
| :--- | :--- | :--- | :--- | :--- | :---: |
| **F-11** | **Xem tách biệt Danh sách có chỗ & Danh sách chờ** | Mở chi tiết từng chuyến trong ngày và xem riêng 2 danh sách: **Danh sách có chỗ** (`CONFIRMED`, `BOARDED`, `NO_SHOW`) và **Danh sách chờ** (`WAITLISTED` đúng thứ tự `queueSeq`), kèm **biển số + màu xe** và tổng quan số liệu chuyến để chuẩn bị đón khách. | `US-08`<br>`BR-04`, `BR-13`, `BR-18` | `GET /coordinator/trips/{tripId}/roster` | Phase 3 |
| **F-12** | **Đón khách, Điểm danh lên xe & Đối chiếu sức chứa** | Khi xe chuẩn bị đón khách tại bến (chuyến đã `LOCKED`), chuyển chuyến sang trạng thái `BOARDING`, tick từng sinh viên đã lên xe (`BOARDED`) hoặc vắng mặt (`NO_SHOW`, cho phép hoàn tác về `CONFIRMED` nếu bấm nhầm trước khi hoàn tất). Hiển thị real-time bộ đếm đối chiếu `boardedCount / confirmedCount / capacity` và đảm bảo bất biến `boardedCount <= confirmedCount <= capacity`. | `US-09`<br>`BR-19` | `POST /coordinator/trips/{tripId}/start-boarding`<br>`PATCH /coordinator/trips/{tripId}/bookings/{bookingId}/attendance` | Phase 3 |
| **F-13** | **Hoàn tất chuyến & Kích hoạt chốt No-Show** | Khi xe rời bến, bấm **Hoàn tất chuyến (`COMPLETE`)**: chuyển chuyến sang `COMPLETED` (khóa chỉnh sửa điểm danh), tự động chuyển toàn bộ vé `CONFIRMED` chưa lên xe thành `NO_SHOW`, sinh bản ghi `NoShowViolation` và áp dụng cảnh báo hoặc tạm khóa đặt chỗ 7 ngày nếu sinh viên đạt `>= 3` lần vi phạm trong 30 ngày. | `US-10`<br>`BR-20` – `BR-22` | `POST /coordinator/trips/{tripId}/complete` | Phase 3 |

---

## 5. Tính năng chính của Quản trị viên / Điều hành (`ADMIN`)

> **Ranh giới quyền (`BR-18`, `BR-22`, `BR-27`):** Quản trị viên phụ trách cấu hình tuyến/trạm, lập và điều chỉnh lịch chuyến, xử lý khiếu nại vi phạm; không điểm danh thay `COORDINATOR` và không đặt vé như `STUDENT`.
>
> **Thuật ngữ giao diện (tiếng Việt):** chuyến `DRAFT` = **"Bản nháp"**; nút tạo chuyến: **"Lưu nháp"** (mặc định) và **"Công bố ngay"** (`publishNow = true`); chuyển `DRAFT → OPEN` = **"Công bố"**; hàng loạt theo ngày = **"Công bố tất cả bản nháp"**. Không dùng "bán" (hệ thống không có thanh toán) hay "publish" trong chuỗi hiển thị; identifier giữ tiếng Anh (`publishNow`, `/publish`, `/publish-day`).

| Mã | Tính năng chính | Mô tả chi tiết | US / BR | API chính | Phase |
| :--- | :--- | :--- | :--- | :--- | :---: |
| **F-14** | **Quản lý danh mục điểm tập kết (`Stop`)** | Xem danh sách trạm, tạo điểm tập kết mới (`code`, `name`, `address`, `isCampus`), cập nhật thông tin trạm và bật/tắt trạng thái khai thác (`isActive`). Không tắt được trạm campus hoặc trạm còn chuyến `DRAFT`/`OPEN`/`LOCKED`/`BOARDING`; không sửa tên/địa chỉ khi còn chuyến `LOCKED`/`BOARDING`; sửa khi có chuyến `OPEN` kèm vé active thì gửi `STOP_INFO_UPDATED` (`BR-04`, `BR-23`). | `US-11`<br>`BR-01`, `BR-04` | `GET /stops`<br>`POST /admin/stops`<br>`PATCH /admin/stops/{stopId}` | Phase 1 |
| **F-15** | **Tạo chuyến xe mới (bản nháp / công bố)** | Khởi tạo chuyến xe theo ngày, chiều đi/về (`TO_CAMPUS` / `FROM_CAMPUS`), cặp điểm đầu–cuối hợp lệ gắn với cơ sở ĐH FPT, **giờ khởi hành riêng cho từng trạm/chiều** ở tương lai, khung ca (`slotKey` hỗ trợ `BR-09` gom theo 4 ca học), **bắt buộc chọn 1 xe khả dụng** (đúng trạm phụ trách hoặc xe dự phòng) và chưa trùng trong cùng `(serviceDate, slotKey, direction)`, tự điền sức chứa (`1 <= capacity <= vehicle.capacity`). **Lưu nháp** tạo chuyến `DRAFT` (chỉ Admin thấy; sửa mọi trường, xóa, công bố từng chuyến hoặc cả ngày — tất cả hoặc không); **Công bố ngay** tạo thẳng `OPEN` với `availableSeats = capacity`. | `US-11`<br>`BR-01` – `BR-04`, `BR-18` | `POST /admin/trips`<br>`PUT /admin/trips/{tripId}`<br>`DELETE /admin/trips/{tripId}`<br>`POST /admin/trips/{tripId}/publish`<br>`POST /admin/trips/publish-day` | Phase 1 *(nền)* + Phase 3 *(bản nháp/công bố)* |
| **F-16** | **Điều chỉnh giờ chạy, Đổi xe & Hủy chuyến khi có sự cố** | Sửa chuyến theo **ma trận trạng thái** (`BR-18`): đổi giờ (`OPEN`: phải còn trước `T_mới - 12 giờ`; `LOCKED`: chỉ dời trễ hơn và vẫn `LOCKED`; `BOARDING`: không đổi), sửa sức chứa (chỉ `OPEN`), đổi xe khác rảnh trong cùng slot/chiều (`PATCH .../vehicle`, tự cập nhật ghế; chỉ đẩy hàng chờ khi còn `OPEN` trước `T - 12 giờ`, ở `LOCKED`/`BOARDING` ghế tăng nhưng không đẩy ai), cảnh báo "Xe tạm ngưng — Cần đổi xe" khi xe `isActive = false`, hoặc hủy chuyến (`POST .../cancel`) kèm lý do khi chuyến chưa `COMPLETED`/`CANCELLED`. Tự động gửi thông báo `TRIP_RESCHEDULED` / `TRIP_VEHICLE_CHANGED` / `TRIP_CANCELLED` tới toàn bộ sinh viên có vé active; nếu hủy chuyến, toàn bộ vé active chuyển `CANCELLED` (không tính lỗi) và giải phóng xe đã gán. | `US-12`<br>`BR-04`, `BR-14`, `BR-18`, `BR-23` | `PATCH /admin/trips/{tripId}`<br>`PATCH /admin/trips/{tripId}/vehicle`<br>`POST /admin/trips/{tripId}/cancel` | Phase 3 |
| **F-17** | **Theo dõi vi phạm `NO_SHOW` & Gỡ khóa ngoại lệ** | Tra cứu nhật ký vi phạm `NO_SHOW` và hạn khóa `bookingBannedUntil` của từng sinh viên; thực hiện gỡ khóa thủ công (`unban`, đặt `bookingBannedUntil = null`) kèm ghi chú lý do khi sinh viên có khiếu nại hợp lệ. | `US-13`<br>`BR-22` | `GET /admin/students/{studentId}/violations`<br>`POST /admin/students/{studentId}/unban` | Phase 3 |
| **F-20** | **Quản lý danh mục Xe bus & xe dự phòng (`/admin/vehicles`)** | Khai báo và cập nhật đội xe (`name`, `licensePlate` duy nhất, `color`, `capacity`, `assignedStopId` trạm ngoài trường hoặc để trống cho **xe dự phòng** dùng chung, `isActive`). Lọc sẵn xe rảnh theo trạm (kèm tùy chọn gồm xe dự phòng) và `(serviceDate, slotKey, direction)` cho form tạo chuyến & đổi xe. Tắt xe luôn được phép nhưng trả `activeTripCount` để cảnh báo; có guard khi đổi trạm, giảm sức chứa, sửa biển số/màu (`BR-04`). | `US-11`<br>`BR-04` | `GET /admin/vehicles`<br>`POST /admin/vehicles`<br>`PATCH /admin/vehicles/{vehicleId}` | Phase 3 |
| **F-23** | **Gợi ý đổi xe tối ưu chi phí** | `ADMIN` xem gợi ý theo ngày: `WAITLIST_RESCUE` (đổi xe lớn hơn để cứu hàng chờ) và `FUEL_SAVING` (đổi xe nhỏ hơn tiết kiệm xăng, vẫn chừa chỗ cho người đặt thêm), kèm lý do và tiền xăng ước tính. Tính theo yêu cầu, không tự đổi: bấm "Áp dụng" mới đổi xe bằng chức năng đổi xe có sẵn. Xe khai báo thêm mức tiêu hao xăng và vận tốc trung bình. | `US-11`<br>`BR-29` | `GET /admin/vehicle-suggestions`<br>`PATCH /admin/trips/{tripId}/vehicle` | Phase 5 |
| **F-24** | **So sánh trước/sau & kiểm chứng gợi ý đổi xe** | Mỗi gợi ý đổi xe có màn hình **So sánh Trước/Sau**: xe, số sinh viên được phục vụ, người còn chờ, tiền xăng ước tính, giờ đến dự kiến và chênh lệch (vd "tốn thêm ~30.000 đ để phục vụ thêm 1 sinh viên"). Chuyến có hàng chờ mà không còn xe cứu được (thiếu xe, hoặc xe đã gán cho chuyến khác cùng khung giờ) hiện thẻ **"Chưa giải quyết được"** kèm số ghế thiếu; giờ đến theo vận tốc lệch quá ngưỡng thì có cảnh báo. | `US-11`<br>`BR-30` | `GET /admin/vehicle-suggestions` (`comparison`, `NO_SOLUTION`) | Phase 6 |

---

## 6. Tính năng tự động của Hệ thống (`SYSTEM / BACKGROUND WORKERS`)

| Mã | Background Worker | Nhiệm vụ chính | Tần suất | BR liên quan | Phase |
| :--- | :--- | :--- | :---: | :--- | :---: |
| **F-18** | **`TripLockWorker`** | Tại mốc `T - 12 giờ`, tự động chuyển chuyến `OPEN` → `LOCKED` để chốt danh sách hành khách (đóng đăng ký mới, đóng đổi chuyến, vô hiệu hóa nút hủy vé); chuyển toàn bộ vé `WAITLISTED` còn lại sang `EXPIRED` và gửi thông báo `WAITLIST_EXPIRED`. | 1 phút | `BR-06`, `BR-12`, `BR-17` | Phase 2 |
| **F-19** | **`PickupReminderWorker`** | Quét các chuyến sắp khởi hành tại mốc `T - 45 phút` (`reminder_sent_at IS NULL`) → gửi thông báo `PICKUP_REMINDER` cho toàn bộ sinh viên giữ vé `CONFIRMED` và cập nhật `reminder_sent_at` để đảm bảo không gửi trùng. | 5 phút | `BR-23` | Phase 3 |

---

## 7. Tổng hợp phân bổ tính năng theo Phase

| Phase | Mục tiêu | Các tính năng chính |
| :--- | :--- | :--- |
| **Phase 1 — MVP Core** | Đăng nhập phân quyền, mở chuyến, tra chuyến, đặt chỗ an toàn ghế cuối (tối đa trước 1 tháng) | `F-01`, `F-02`, `F-04`, `F-05`, `F-06`, `F-14`, `F-15` |
| **Phase 2 — Waitlist & Self-Service** | Chốt danh sách trước 12 giờ (khóa nút hủy), tự động đẩy hàng chờ kèm thông báo nhắc hủy, đổi chuyến nguyên tử | `F-07`, `F-08`, `F-09`, `F-18` |
| **Phase 3 — Operations & Notifications** | Điểm danh tại bến, xử lý No-Show & cảnh báo/gỡ khóa, đổi/hủy chuyến, thông báo In-app | `F-03`, `F-10`, `F-11`, `F-12`, `F-13`, `F-16`, `F-17`, `F-19`, `F-20` |
| **Phase 4 — Bản đồ & Tự điều phối** | Tọa độ trạm, tuyến đường lưu sẵn, bản đồ và giờ đến dự kiến; gợi ý hành trình từ/đến nhà | `F-21`, `F-22` |
| **Phase 5 — Gợi ý đổi xe** | Xe có mức tiêu hao xăng và vận tốc; `ADMIN` xem gợi ý đổi xe tối ưu chi phí và áp dụng | `F-23` |
| **Phase 6 — Trình diễn & Kiểm chứng** | So sánh trước/sau của gợi ý đổi xe; kiểm chứng thiếu xe, tranh xe, ETA lệch; demo chạy lại được | `F-24` |

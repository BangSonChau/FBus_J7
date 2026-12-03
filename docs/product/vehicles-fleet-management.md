# PRD: Quản lý Đội xe theo Trạm (`Vehicles`) & Hiển thị Biển số nổi bật

**Date:** 2026-12-03
**Status:** draft (accepted scope from design interview; cập nhật 2026-12-03: xe dự phòng, bản nháp `DRAFT`, guard sửa/tắt)
**Owner:** Thanh Thảo (`thanhthaobn`)

## Problem
Hiện tại thông tin xe chỉ là một chuỗi chữ tùy chọn (`vehicleLabel`) nhập tay mỗi lần Admin mở chuyến:
1. Sinh viên nhìn biển số xe trên thẻ chuyến (`/trips`) bị nhỏ (`text-xs text-muted-foreground`), còn màn hình **Vé của tôi** (`/my-tickets`) chưa hiển thị biển số/màu xe — gây khó nhận diện đúng xe tại điểm đón.
2. Hệ thống không bắt buộc chọn/nhập xe khi mở chuyến, Admin phải gõ tay lặp lại tên xe, biển số và số ghế.
3. Không có ràng buộc chống trùng xe: cùng một chiếc xe có thể bị gán vào 2 chuyến chạy cùng ngày, cùng khung ca và cùng chiều di chuyển.

## Target user
- **Quản trị viên (`ADMIN`):** Khai báo đội xe cố định theo từng trạm, chọn nhanh xe còn rảnh khi mở chuyến, và đổi sang xe thay thế khi xe cũ gặp sự cố.
- **Sinh viên (`STUDENT`) & Điều phối viên (`COORDINATOR`):** Nhìn rõ biển số xe, màu xe và tên xe ngay trên danh sách chuyến, thẻ vé cá nhân và bảng điểm danh.

## Success metrics
| Metric | Baseline | Target |
| :--- | :--- | :--- |
| Tỷ lệ mở chuyến trùng xe trong cùng `(serviceDate, slotKey, direction)` | Không giới hạn (xảy ra được ở cả UI lẫn API) | `0%` (chặn cả trên UI dropdown lẫn Partial Unique Index DB) |
| Chuyến mở mới thiếu thông tin biển số / màu xe / sức chứa | Cho phép `vehicleLabel = null` | `0%` (`vehicleId` bắt buộc khi mở chuyến mới) |
| Hiển thị biển số & màu xe trên thẻ chuyến, thẻ vé, Admin/Coordinator | Nhỏ (`text-xs`) hoặc thiếu trên `/my-tickets` | `100%` màn hình hiển thị badge biển số `font-mono` + màu xe |

## MVP scope — the core journey
Hành trình cốt lõi: Admin khai báo danh mục xe theo trạm ở `/admin/vehicles` → khi mở chuyến ở `/admin/trips`, chọn tuyến là dropdown chỉ hiện các xe đang hoạt động thuộc đúng trạm đó và chưa bị trùng trong `(serviceDate, slotKey, direction)`, tự điền số ghế → sinh viên thấy rõ biển số & màu xe khi tìm chuyến và trên vé của mình; khi có sự cố xe, Admin đổi được sang xe thay thế rảnh.

### P0 Stories
1. **Story:** Là `ADMIN`, tôi muốn tạo, sửa và bật/tắt trạng thái các xe bus theo từng trạm ngoài trường (hoặc xe dự phòng dùng chung) tại `/admin/vehicles` để tái sử dụng thông tin xe (tên, biển số, màu, số ghế, trạm phụ trách) thay vì gõ tay mỗi lần mở chuyến.
   - **Acceptance criteria:**
     - [ ] `POST /api/v1/admin/vehicles` tạo xe với `name`, `licensePlate` (chuẩn hóa in hoa, duy nhất), `color`, `capacity >= 1`, `assignedStopId` (tùy chọn: để trống = xe dự phòng; nếu có thì thuộc trạm có `isCampus = false`).
     - [ ] `PATCH /api/v1/admin/vehicles/{vehicleId}` cập nhật thông tin và bật/tắt `isActive`; chặn giảm `capacity` nhỏ hơn số ghế đã đặt trên chuyến chưa `COMPLETED`/`CANCELLED`.
     - [ ] Trang `/admin/vehicles` hiển thị danh sách xe, bộ lọc theo trạm/trạng thái, form thêm/sửa và nút bật/tắt hoạt động trên cả desktop và mobile.
2. **Story:** Là `ADMIN`, tôi muốn khi mở chuyến thì chọn trạm nào chỉ hiện đúng các xe rảnh của trạm đó và tự điền sức chứa để không gán nhầm xe hoặc trùng lịch.
   - **Acceptance criteria:**
     - [ ] `GET /api/v1/admin/vehicles?stopId=...&onlyActive=true&serviceDate=...&slotKey=...&direction=...` lọc đúng xe đang hoạt động thuộc trạm đó và chưa gắn vào chuyến chưa hủy nào trong cùng `(serviceDate, slotKey, direction)`.
     - [ ] `POST /api/v1/admin/trips` bắt buộc có `vehicleId`; kiểm tra xe `isActive`, đúng trạm ngoài trường của tuyến hoặc là xe dự phòng, `1 <= capacity <= vehicle.capacity`, và trả `409 VEHICLE_CONFLICT` nếu xe đã chạy chuyến khác chưa `CANCELLED` trong cùng `(serviceDate, slotKey, direction)` (giải phóng xe nếu chuyến cũ bị `CANCELLED`).
     - [ ] `OpenTripForm` thay ô gõ tay `vehicleLabel` bằng dropdown chọn xe (hiển thị tên, biển số, màu, số ghế), tự động điền `capacity`, thông báo rõ + link sang `/admin/vehicles` nếu hết xe khả dụng.
3. **Story:** Là `ADMIN`, tôi muốn đổi sang xe khác cho một chuyến chưa hoàn tất/chưa hủy khi xe cũ gặp sự cố để vận hành liên tục mà không phải hủy chuyến.
   - **Acceptance criteria:**
     - [ ] `PATCH /api/v1/admin/trips/{tripId}/vehicle` nhận `{ vehicleId, reason }` (`reason` bắt buộc ≤ 500 ký tự).
     - [ ] Từ chối chuyến `COMPLETED`/`CANCELLED` (`409 INVALID_STATE_TRANSITION`); kiểm tra xe mới đang hoạt động, đúng trạm, rảnh trong `(serviceDate, slotKey, direction)` (`409 VEHICLE_CONFLICT`) và `newVehicle.capacity >= bookedSeats` (`400 VALIDATION_ERROR`).
     - [ ] Cập nhật `capacity`, `availableSeats = newCapacity - bookedSeats`; nếu chuyến đang `OPEN` trước `T - 12 giờ` có thêm ghế trống và có `WAITLISTED` thì tự đẩy hàng chờ theo `BR-14`; gửi `TRIP_VEHICLE_CHANGED` cho toàn bộ vé active trong cùng transaction.
     - [ ] `AdminTripsPage` có nút & modal **Đổi xe** ngay trên từng chuyến chưa kết thúc.
4. **Story:** Là `STUDENT` / `COORDINATOR` / `ADMIN`, tôi muốn thấy biển số xe, màu xe và tên xe nổi bật trên thẻ chuyến, thẻ vé và danh sách quản lý/điểm danh để nhận đúng xe tại trạm.
   - **Acceptance criteria:**
     - [ ] API trả kèm `vehicle: { id, name, licensePlate, color, capacity }` trong `TripSummaryResponse`, `MyBookingResponse` và `CoordinatorRoster`.
     - [ ] `TripCard` (`/trips`), `BookingCard` (`/my-tickets`), `AdminTripsPage` và roster Coordinator hiển thị badge biển số xe rõ ràng (`font-mono font-semibold`) kèm màu xe & tên xe.

## Later phases
- **P1:** Thống kê tần suất khai thác từng xe và lịch bảo trì theo ngày.
- **P2:** Theo dõi GPS / vị trí xe trực tiếp trên bản đồ.

## Out of scope
- Xóa cứng xe đã gắn chuyến (giữ toàn vẹn lịch sử vé, vi phạm và thông báo).
- Cho phép một xe chạy 2 chuyến cùng lúc ở cùng `(serviceDate, slotKey, direction)` (kể cả khi lệch 30–60 phút) để đảm bảo an toàn quay vòng xe.
- Điều động chéo xe giữa các trạm ngay trong form tạo chuyến: form mặc định chỉ hiện xe của trạm; muốn dùng xe trạm khác phải dùng **xe dự phòng** (`assignedStopId = null`, bật *Gồm xe dự phòng*) hoặc sửa `assignedStopId` ở `/admin/vehicles` khi xe không còn chuyến chưa xong.
- Tự động hủy hàng loạt chuyến khi tắt xe hỏng (Admin phải có cơ hội đổi xe dự phòng/thuê ngoài trước khi hủy vé sinh viên).
- Cho dời giờ **sớm hơn** ở chuyến `LOCKED` (sinh viên đã bị khóa hủy vé nên sẽ lỡ xe và dính `NO_SHOW` oan).

## Decided
- **Q1 (Mô hình dữ liệu):** Tạo bảng `vehicles` riêng + trang `/admin/vehicles` + chọn xe từ dropdown ở `OpenTripForm` *(chấp nhận phương án khuyến nghị)*.
- **Q2 (Xe ↔ Trạm):** Mỗi xe gắn với 1 trạm ngoài trường (`assignedStopId`, `isCampus = false`) **hoặc là xe dự phòng** (`assignedStopId = null`, dùng chung mọi trạm khi xe trạm hư mà trạm hết xe rảnh); form tạo chuyến mặc định chỉ hiện xe của trạm *(cập nhật 2026-12-03, thay cho bản "bắt buộc gắn cứng")*.
- **Q3 (Phạm vi chống trùng xe):** Chống trùng theo `(serviceDate, slotKey, direction)` cho chuyến `status != CANCELLED` (1 xe vẫn chạy được 1 chuyến `TO_CAMPUS` và 1 chuyến `FROM_CAMPUS` trong cùng Slot; hủy chuyến sẽ giải phóng xe) *(chấp nhận phương án khuyến nghị)*.
- **Q4 (Ràng buộc xe & sức chứa):** Bắt buộc chọn 1 xe khi mở chuyến; tự động điền `capacity = vehicle.capacity` và cho phép giữ nguyên hoặc chỉnh `1 <= capacity <= vehicle.capacity` *(chấp nhận phương án khuyến nghị)*.
- **Q5 (Hiển thị biển số & màu xe):** Nâng biển số thành badge `font-mono` nổi bật kèm màu xe & tên xe ở `/trips`, `/my-tickets` và Admin/Coordinator *(chấp nhận phương án khuyến nghị)*.
- **Q6 (Vòng đời & Đổi xe):** Ở `/admin/vehicles` có Thêm / Sửa / Bật-Tắt (không xóa cứng); đồng thời hỗ trợ **Đổi xe** ngay trên chuyến ở `AdminTripsPage` *(chọn phương án mở rộng thêm đổi xe)*.
- **Q7 (Xử lý ghế & Thông báo khi đổi xe):** Bắt buộc `reason`; kiểm tra `newVehicle.capacity >= bookedCount`, tự cập nhật `capacity`/`availableSeats`, tự đẩy `WAITLISTED` theo `BR-14` nếu chuyến còn `OPEN` trước `T - 12h` và dư ghế, gửi `Notification` cho toàn bộ vé active *(chấp nhận phương án khuyến nghị)*.

### P0 Stories bổ sung (2026-12-03)
5. **Bản nháp & Công bố:** Là `ADMIN`, tôi muốn **Lưu nháp** chuyến để kiểm tra lịch/biển số/giờ chạy rồi mới **Công bố** (từng chuyến hoặc **Công bố tất cả bản nháp** trong ngày), thay vì chuyến vào `OPEN` ngay. Chuyến `DRAFT` vô hình với sinh viên/điều phối, sửa mọi trường, xóa được (giải phóng xe); công bố cần `now < T - 12 giờ` và trạm + xe còn hoạt động; công bố cả ngày là tất cả hoặc không. *(`BR-04`, `BR-18`)*
6. **Xe dự phòng & thay xe:** Là `ADMIN`, tôi muốn tạo xe dự phòng và đổi sang xe dự phòng khi xe hỏng. Modal Đổi xe hiện xe trạm rảnh + xe dự phòng rảnh + "+ Thêm nhanh xe mới". Tắt xe hỏng không tự hủy chuyến: chuyến hiện cảnh báo "Xe tạm ngưng — Cần đổi xe" và bị chặn công bố/bắt đầu đón cho tới khi đổi xe hoặc hủy chuyến. *(`BR-04`)*
7. **Guard Trạm/Xe/Chuyến:** Hệ thống chặn thao tác sửa/tắt gây lỡ xe hoặc `NO_SHOW` oan theo ma trận ở `BR-04`/`BR-18` (không tắt trạm campus hay trạm còn chuyến; không sửa điểm đón khi chuyến `LOCKED`/`BOARDING`; chuyến `LOCKED` chỉ dời trễ hơn và vẫn `LOCKED`; đổi xe lớn hơn ở `LOCKED`/`BOARDING` không đẩy hàng chờ). *(`BR-04`, `BR-18`)*

### Quyết định bổ sung (2026-12-03)
- **Q8 (Từ ngữ):** "Bản nháp", "Lưu nháp", "Công bố ngay", "Công bố", "Công bố tất cả bản nháp"; không dùng "bán"/"publish" trên giao diện.
- **Q9 (Đổi giờ ở `LOCKED`):** chỉ dời trễ hơn, chuyến vẫn `LOCKED`; rủi ro "giờ mới xa hơn nhưng vé vẫn không hủy được" được chấp nhận và giảm thiểu bằng cửa sổ slot + thông báo rõ + Admin có thể hủy chuyến không tính lỗi sinh viên.
- **Q10 (Ghế khi đổi xe):** điều kiện `newVehicle.capacity >= bookedSeats` thống nhất mọi trạng thái; chỉ `OPEN` trước `T - 12 giờ` mới đẩy hàng chờ.

## Open questions & assumptions
- **Giả định dữ liệu seed/migration:** Ba chuyến mẫu trong `DatabaseSeeder` và dữ liệu chuyến cũ (nếu có trước migration) có thể có `vehicle_id = NULL` hoặc được gán xe mẫu tự động trong `DatabaseSeeder` (mỗi trạm ngoài trường `VINHOMES`, `KTX_DHQG`, `DH_GTVT` được seed ít nhất 1–2 xe mẫu để dev/demo chạy ngay).
- **Chính sách mở rộng tên xe trên `TripSummaryResponse`:** Giữ field `vehicleLabel` làm chuỗi tổng hợp tương thích ngược cho các test cũ chưa đọc object `vehicle`.

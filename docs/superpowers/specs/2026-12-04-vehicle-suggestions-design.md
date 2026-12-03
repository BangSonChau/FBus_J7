# Thiết kế: Gợi ý đổi xe tối ưu chi phí (dự án con 2 của "tự điều phối")

**Ngày:** 2026-12-04 · **Trạng thái:** đã được trưởng nhóm duyệt (2026-12-04). Phạm vi "gọn, Admin duyệt" đã được chọn bằng lời.

## Bối cảnh & mục đích

Ý của Xuân Nhi: hệ thống nhìn nhu cầu thật của từng chuyến rồi **gợi ý** đổi sang xe vừa cỡ và đỡ tốn xăng hơn (không để xe 45 chỗ chở 5 người; không để xe nhỏ làm nhiều người phải chờ). Không có xe tốt hơn thì giữ xe hiện tại. Đây là phần "bài toán tối ưu chi phí" cho đồ án; dự án con 1 đã cho sẵn khoảng cách thật của từng tuyến.

## Goals / Non-goals / Anti-goals

- **Goals:** xe có mức tiêu hao nhiên liệu và vận tốc trung bình; Admin xem gợi ý đổi xe theo ngày kèm lý do và số tiền xăng tiết kiệm; bấm "Áp dụng" thì đổi xe bằng chức năng đổi xe đã có.
- **Non-goals:** tự động đổi xe, worker chạy nền, xếp lịch toàn đội xe qua nhiều ca, tài xế và bảo trì, dự báo nhu cầu, nhiều loại nhiên liệu, phát thải.
- **Anti-goals:** gợi ý làm sinh viên mất chỗ (xe nhỏ hơn số ghế đã giữ); gợi ý dựa trên dữ liệu thiếu mà trình bày như chắc chắn; hai chuyến cùng được gợi ý một xe; gợi ý đổi qua đổi lại.

## Các cách đã cân nhắc

| Cách | Kết luận |
|---|---|
| Tự động đổi xe theo lịch chạy nền, tối ưu cả đội xe | Loại: sinh viên nhận thông báo đổi xe liên tục, máy sai thì không ai kiểm tra, phải viết rất nhiều ràng buộc |
| **Tính theo yêu cầu khi Admin xem, chỉ gợi ý, Admin bấm Áp dụng** | **Chọn.** An toàn cho sinh viên, dễ giải thích, vẫn là bài toán tối ưu thật |
| Chỉ hiện "xe quá to / quá nhỏ" mà không tính chi phí | Loại: không đáp ứng mục tiêu tối ưu chi phí |

## Quyết định (là lựa chọn của người thiết kế, không phải thỏa thuận)

- **Thuộc tính xe:** `fuelConsumptionLitersPer100Km` và `averageSpeedKmh` (cùng nullable; xe cũ chưa có thì không tham gia gợi ý). Sức chứa đã có.
- **Chi phí xăng của một chuyến** = quãng đường tuyến đã lưu (`stop_routes`, dự án con 1) × mức tiêu hao ÷ 100 × giá xăng. Giá xăng là cấu hình hệ thống `Fleet:FuelPricePerLiter` (đồng/lít; mặc định là **giả định** cần Admin xác nhận). Chuyến thiếu tuyến thì **không gợi ý** (không đoán).
- **Giờ đến dự kiến** dùng vận tốc xe khi có: thời gian = quãng đường ÷ vận tốc; không có thì dùng thời gian tuyến như hiện nay.
- **Tính theo yêu cầu, không lưu:** `GET /api/v1/admin/vehicle-suggestions?serviceDate=` (`ADMIN`). Không worker, không bảng mới cho gợi ý.
- **Hai loại gợi ý:**
  - `WAITLIST_RESCUE`: chỉ chuyến `OPEN` và **trước `T − 12 giờ`** có người chờ; xe mới phải chứa được số vé đã giữ cộng người chờ (hoặc nhiều người chờ hơn xe hiện tại). Sau `T − 12 giờ` hàng chờ đã hết hạn nên không có loại này.
  - `FUEL_SAVING`: xe hiện tại dư nhiều chỗ; xe nhỏ hơn rẻ xăng hơn. Chuyến `OPEN` phải chừa chỗ cho người đặt thêm: số ghế xe mới ≥ vé đã giữ × (1 + `Fleet:SeatHeadroomRatio`, mặc định 0,2), tối thiểu +2; chuyến `LOCKED` không cần chừa. Chỉ gợi ý khi tiết kiệm ≥ ngưỡng `Fleet:MinSavingRatio` (mặc định 10%) để tránh đổi vì chênh lệch nhỏ.
- **Ứng viên xe hợp lệ:** đang hoạt động; xe dự phòng hoặc thuộc đúng trạm ngoài trường của chuyến; chưa gắn chuyến chưa hủy khác cùng `(ngày, ca, chiều)`; sức chứa ≥ số ghế đã giữ.
- **Tối ưu theo nhóm `(ngày, ca, chiều)`:** các chuyến cùng nhóm được gán xe cùng lúc bằng thuật toán **gán chi phí nhỏ nhất** (Hungarian) để một xe không được gợi ý cho hai chuyến; "giữ xe hiện tại" luôn là một lựa chọn hợp lệ nên không bao giờ làm kết quả tệ hơn.
- **Áp dụng gợi ý** gọi `PATCH /admin/trips/{id}/vehicle` đã có, kèm lý do tự điền ("Gợi ý hệ thống: …") và thông báo `TRIP_VEHICLE_CHANGED` như hiện nay. Không thêm mã lỗi mới.
- **Giao diện:** trang Admin có phần "Gợi ý đổi xe" theo ngày đang xem (thẻ: chuyến, xe hiện tại → xe gợi ý, lý do, tiền xăng ước tính tiết kiệm, nút Áp dụng/Bỏ qua); form xe có hai ô thuộc tính. Con số ghi rõ "ước tính".

## Để người xây quyết

Giá xăng mặc định và các ngưỡng (`SeatHeadroomRatio`, `MinSavingRatio`) chỉ là giả định ban đầu, đặt trong cấu hình để Admin chỉnh. Cách cài Hungarian (tự viết hay thư viện) do người xây chọn; quy mô nhóm chỉ vài chuyến và vài xe nên tự viết là đủ.

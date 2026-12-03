# Thiết kế: Bản đồ tuyến & giờ đến dự kiến (dự án con 1 của "tự điều phối")

**Ngày:** 2026-12-03 · **Trạng thái:** đã chốt bằng lời với trưởng nhóm (2026-12-03), chờ đọc lại cùng plan.

## Bối cảnh & mục đích

Thầy muốn hệ thống **hiển thị chuyến trên bản đồ** và, xa hơn, **gợi ý hành trình nhiều chặng** (F-Bus rồi đổi phương tiện khác tới nơi cần đến). Nhóm muốn tiến dần tới hệ thống tự điều phối (gợi ý xe phù hợp, tính giờ đến). Ràng buộc: **miễn phí, không phụ thuộc billing** ở lõi hệ thống.

## Chia dự án con (làm lần lượt)

1. **Tài liệu này:** tọa độ trạm, bản đồ, khoảng cách, giờ đến dự kiến.
2. Thuộc tính xe (xăng, vận tốc) và **gợi ý đổi xe** trước mốc `T − 12 giờ` (ý của Xuân Nhi; bài toán gán xe cho chuyến).
3. **Gợi ý hành trình:** chặng F-Bus do hệ thống tính; chặng xe buýt/đi bộ qua Google (nút mở Google Maps luôn có; tùy chọn Google Routes API bằng billing dùng thử, có giới hạn lượt/ngày và tự rơi về nút khi hết hạn).

## Goals / Non-goals / Anti-goals

- **Goals:** admin nhập tọa độ trạm; tuyến thật giữa mỗi trạm ngoài trường và trường được tính **một lần** rồi lưu; sinh viên xem tuyến trên bản đồ và thấy giờ đến dự kiến.
- **Non-goals:** metro; vẽ xe buýt trong app; chuyến nối trạm với trạm; đặt vé nhiều chặng; địa chỉ nhà tự do; thuộc tính xe; mọi thứ cần billing Google.
- **Anti-goals:** đường đi sai nhưng trông đúng (giờ đến phải ghi rõ là "dự kiến"); request của sinh viên phụ thuộc dịch vụ ngoài; làm hỏng luật hiện có (`BR-01`, `BR-02`, `BR-09`).

## Các cách đã cân nhắc

| Cách | Kết luận |
|---|---|
| Google Maps/Routes cho toàn bộ (bản đồ + tính đường) | Cần billing và có phí vượt mức → loại cho dự án con 1 |
| **OpenStreetMap + Leaflet hiển thị; OpenRouteService tính đường một lần, lưu DB** | **Chọn.** Miễn phí, không billing, không gọi ngoài ở đường chạy của sinh viên |
| Tự tính khoảng cách đường chim bay (haversine) | Quá lệch đường thật, không có đường để vẽ → loại |

## Quyết định (là lựa chọn của người thiết kế, không phải thỏa thuận)

- Tọa độ lưu trên `Stop` (`latitude`, `longitude`, cùng có hoặc cùng không); admin nhập tay.
- Tuyến lưu ở bảng riêng `stop_routes` (một dòng cho mỗi trạm ngoài trường → trường: khoảng cách, thời gian, hình học GeoJSON). Chiều ngược lại dùng chung (đảo hình học).
- Giờ đến dự kiến = `departureTime + duration` của trạm ngoài trường; không có tuyến thì **không trả** (UI ẩn). Thời gian là lúc đường thoáng, nên luôn gọi là "dự kiến".
- Gọi OpenRouteService chỉ ở thao tác admin "Tính lại tuyến"; mọi lỗi/timeout (≤ 10 giây) trả `503` mới `SERVICE_UNAVAILABLE`.
- Đổi tọa độ trạm thì xóa tuyến cũ để không dùng dữ liệu lỗi thời.
- Chừa giao diện `IRouteProvider` để sau này thay nhà cung cấp (Google) mà không sửa chỗ gọi.

## Để người xây quyết

Địa chỉ gọi OpenRouteService là `https://api.heigit.org/openrouteservice` (địa chỉ cũ `api.openrouteservice.org` đã bị thông báo ngừng dùng; thấy trên trang quản lý khóa ngày 2026-12-03). Chính sách ô bản đồ OpenStreetMap cần đọc lại từ tài liệu chính thức lúc làm (nguồn tôi dùng có bản sao bên thứ ba).

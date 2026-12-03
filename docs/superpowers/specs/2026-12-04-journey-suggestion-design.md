# Thiết kế: Gợi ý hành trình F-Bus + phương tiện công cộng (dự án con 3 của "tự điều phối")

**Ngày:** 2026-12-04 · **Trạng thái:** trưởng nhóm đã đồng ý hướng "mức 1 có khung nhúng" bằng lời (2026-12-04); chờ đọc lại cùng plan.

## Bối cảnh & mục đích

Thầy muốn hiển thị chuyến trên bản đồ và **gợi ý hành trình nhiều chặng**. Ví dụ: sinh viên chọn "từ ĐH FPT về nhà" (nhà là một điểm bấm trên bản đồ); hệ thống gợi ý chuyến F-Bus tới một trạm phù hợp, rồi phần đi tiếp bằng xe buýt/đi bộ do Google Maps hiển thị. F-Bus luôn là chặng chạm trường (từ trường ra trạm, hoặc từ trạm vào trường); không thêm chuyến nối trạm với trạm.

## Vì sao không dùng Google Routes API (đã thử, ngày 2026-12-04)

Trưởng nhóm đã lập tài khoản thanh toán Google Cloud (Vietnam, VND, có thẻ thật). Khi bật Routes API, Google trả: *"Maps Platform unavailable in this region — Google Maps Platform services cannot be billed to accounts located in prohibited territories per the Terms of Service."* Vì vậy mọi dịch vụ Maps Platform trả phí đều **không dùng được** với tài khoản này; tài khoản thứ hai cũng đặt ở Việt Nam nên gặp lỗi như nhau, và lách bằng thẻ/địa chỉ nước khác là vi phạm điều khoản. Mức 2 (kết quả công cộng do **hệ thống** gọi và xếp hạng) bị loại.

## Goals / Non-goals / Anti-goals

- **Goals:** sinh viên bấm điểm nhà trên bản đồ, chọn chiều (từ trường về nhà / từ nhà đến trường), ngày và giờ muốn đi; thấy chuyến F-Bus còn ghế ở **2 trạm gần nhà nhất** kèm giờ đến trạm dự kiến, đặt chỗ ngay bằng luồng hiện có; xem phần xe buýt/metro từ trạm tới nhà **ngay trong trang** (khung Google Maps nhúng) hoặc mở Google Maps.
- **Non-goals:** tổng thời gian cả hành trình, xếp hạng theo tổng thời gian, đặt vé nhiều chặng, metro riêng, ô gõ địa chỉ, backend mới, lưu lịch sử, mọi thứ cần khóa API hay billing.
- **Anti-goals:** làm trang hỏng khi khung Google lỗi; tải Google khi sinh viên chưa yêu cầu; gửi hoặc lưu vị trí nhà của sinh viên ở bất kỳ đâu ngoài trình duyệt và Google; gợi ý chuyến đã hết ghế, đã khóa hoặc đã qua giờ; trình bày thời gian của Google như cam kết.

## Các cách đã cân nhắc

| Cách | Kết luận |
|---|---|
| Google Routes API gọi từ backend (kết quả công cộng và tổng thời gian trong hệ thống) | **Loại**: billing không dùng được ở Việt Nam (xem trên) |
| Chỉ nút mở Google Maps | Giữ làm **đường lui** cho khung nhúng, không phải đích |
| **Khung Google Maps nhúng không cần khóa + nút mở Google Maps dự phòng; phần F-Bus tính ở frontend từ API hiện có** | **Chọn** |
| Nhà cung cấp tìm tuyến công cộng khác (OpenTripPlanner, HERE…) | Chưa kiểm chứng nguồn dữ liệu xe buýt TP.HCM; để dành nếu nhóm cần tổng thời gian |

## Quyết định (là lựa chọn của người thiết kế, không phải thỏa thuận)

- **Chỉ frontend, không endpoint mới.** Dùng `GET /stops` (đã có tọa độ), `GET /trips` (đã có `estimatedArrivalTime`, `availableSeats`, `status`) và luồng đặt chỗ hiện có. Không đổi `05-API-SPEC.md`, không mã lỗi mới.
- **Trang mới `/journey`** cho `STUDENT` (mục menu "Gợi ý hành trình"). Đầu vào: chiều, điểm nhà (bấm hoặc kéo marker trên bản đồ), ngày, giờ "đi từ lúc" (mặc định giờ hiện tại, múi giờ Việt Nam). Không lưu điểm nhà (không `localStorage`, không gửi lên backend).
- **Chọn trạm:** các trạm ngoài trường đang hoạt động **có tọa độ**; lấy **2 trạm gần nhà nhất theo đường chim bay** (haversine). Nếu trạm gần nhất xa hơn **25 km** thì vẫn hiện nhưng kèm lời nhắn "điểm này khá xa các trạm". Trạm thiếu tọa độ bị bỏ qua; ít hơn 2 trạm thì hiện số có.
- **Chuyến F-Bus cho mỗi trạm:** gọi tìm chuyến theo (ngày, chiều, trạm) rồi lọc ở client: `status = OPEN`, `availableSeats > 0`, `departureTime − 12 giờ > bây giờ`, `departureTime ≥ giờ đi từ`; lấy chuyến **khởi hành sớm nhất**. Không có chuyến thì hiện "Chưa có chuyến F-Bus phù hợp" cho trạm đó, nút Google Maps vẫn có. Máy chủ vẫn là nơi quyết định cuối khi đặt chỗ.
- **Chiều từ trường về nhà (`FROM_CAMPUS`):** khung công cộng đi từ **trạm** tới **nhà**. **Chiều từ nhà đến trường (`TO_CAMPUS`):** từ **nhà** tới **trạm**.
- **Khung nhúng:** chỉ tải sau khi sinh viên bấm "Xem đường đi công cộng" cho trạm đó. Địa chỉ nhúng đã thử thật (ảnh chụp ngày 2026-12-04 hiển thị phương án xe buýt + metro ở TP.HCM): `https://www.google.com/maps/embed?origin=mfe&pb=!1m10!4m9!3e3!4m3!3m2!1d{latXuatPhat}!2d{lngXuatPhat}!4m3!3m2!1d{latDen}!2d{lngDen}` (`3e3` = công cộng). Khung hiện ngay dưới nút cùng một **đường dẫn mở Google Maps** (`https://www.google.com/maps/dir/?api=1&origin=…&destination=…&travelmode=transit`) luôn nhìn thấy, để khi khung lỗi hoặc Google đổi định dạng thì sinh viên vẫn đi tiếp được.
- **"Không dùng F-Bus":** một đường dẫn mở Google Maps công cộng giữa trường và nhà, hiện khi trạm trường có tọa độ.
- **Đặt chỗ:** nút "Đặt chỗ" trên thẻ chuyến dùng đúng luồng và thông báo lỗi hiện có (`TRIP_FULL`, `SLOT_CONFLICT`, `BOOKING_BANNED`, `BOOKING_WINDOW_CLOSED`…).

## Rủi ro đã biết (nói rõ với người dùng giao diện)

- **Không chính thức:** cách chính thức của Google (Maps Embed API) cần khóa API, mà khóa cần billing. Địa chỉ `maps/embed?pb=` là định dạng của chức năng "Chia sẻ → Nhúng bản đồ"; việc tự ghép tham số **có thể trái điều khoản hoặc bị Google đổi bất kỳ lúc nào**. Chưa xác nhận điều khoản. Đường lui là đường dẫn mở Google Maps.
- Hệ thống **không biết tổng thời gian**; số liệu trong khung chỉ để xem. Giờ trong khung là giờ hiện tại (chưa tìm được cách đặt giờ khởi hành), không khớp với giờ F-Bus đến trạm.
- Điểm đầu/cuối bị Google gán vào địa chỉ gần nhất, nên chỉ gần đúng.
- "Trạm gần nhất" theo đường chim bay có thể không phải trạm tiện nhất bằng đường thật.

## Để người xây quyết

Cách đặt tên và chia nhỏ component; giao diện bố cục thẻ trạm trên điện thoại; văn bản nhắc "xa các trạm". Nếu sau này nhóm cần tổng thời gian cả hành trình, mở dự án riêng với nhà cung cấp dữ liệu công cộng khác (không phải Google).

# Hướng dẫn Admin: nhập tọa độ trạm và tính lại tuyến

Dành cho `ADMIN`. Làm một lần cho mỗi trạm (và làm lại khi đổi vị trí trạm). Sau khi xong, sinh viên thấy **giờ đến dự kiến** và nút **"Xem tuyến"** trên thẻ chuyến (`BR-28`, `F-21`).

## Chuẩn bị

- Đăng nhập tài khoản `ADMIN`, vào **Quản lý điểm tập kết** (`/admin/stops`).
- Backend có khóa OpenRouteService trong `backend/FBus.Api/.env` (`OpenRouteService:ApiKey=...`; lấy miễn phí tại openrouteservice.org → Dashboard → Tokens). Thiếu khóa hoặc dịch vụ lỗi thì "Tính lại tuyến" báo **"Dịch vụ tính đường tạm thời không khả dụng"**.
- Nếu máy bị treo khi gọi dịch vụ ngoài (lỗi IPv6), chạy API với biến môi trường `DOTNET_SYSTEM_NET_DISABLEIPV6=1`.

## Thứ tự nên làm

1. **Trạm cơ sở ĐH FPT trước** (đích của mọi tuyến).
2. Từng **trạm ngoài trường** (Vinhomes, KTX ĐHQG, ĐH GTVT, ...).
3. Bấm **"Tính lại tuyến"** ở từng trạm ngoài trường. Mỗi trạm hiện "Tuyến: X km · khoảng Y phút".
4. Kiểm tra bằng tài khoản sinh viên ở `/trips`: thẻ chuyến có "Dự kiến đến" và nút "Xem tuyến".

> Nếu **đổi tọa độ trạm cơ sở ĐH FPT** thì phải **tính lại tuyến của tất cả trạm ngoài trường**, vì mọi tuyến đã lưu đều đi tới trạm trường.

## Cách nhập tọa độ

### Cách 1 — Chọn trên bản đồ (khuyên dùng)

1. Bấm **Sửa** (hoặc **Thêm trạm**), ở phần tọa độ bấm **"Chọn trên bản đồ"**.
2. **Bấm vào đúng vị trí xe đón khách** (cổng, bãi đón). Hai ô vĩ độ/kinh độ tự điền.
3. Muốn chỉnh: kéo chấm cam, hoặc bấm vào chỗ khác. Phóng to bằng nút `+` hoặc lăn chuột để đặt chính xác hơn.
4. Chấm xanh là các trạm đã có tọa độ, dùng để đối chiếu vị trí. Bấm **Lưu**.

### Cách 2 — Nhập tay từ Google Maps

1. Trong Google Maps, **bấm chuột phải** vào điểm đón, bấm dòng số đầu tiên để sao chép (dạng `10.84142, 106.81007`).
2. Số **đứng trước** là **vĩ độ**, số **đứng sau** là **kinh độ**. Dán vào hai ô tương ứng. Chấp nhận dấu phẩy thập phân (`10,84`).

## Đặt điểm ở đâu cho đúng

- Chọn **điểm xe thực sự đón khách** (cổng đón), không phải tâm của cả khu. Ví dụ Vinhomes Grand Park rất rộng: chọn cổng/bãi đón, không chọn giữa khu đô thị.
- Chuyến sắp xuất phát từ đúng điểm này; sai vài trăm mét làm giờ đến dự kiến sai theo.

## Lỗi thường gặp

| Hiện tượng | Nguyên nhân và cách xử lý |
|---|---|
| "Vĩ độ phải từ -90 đến 90 ... nhầm vĩ độ với kinh độ" | Đảo hai số. TP.HCM: **vĩ độ ≈ 10.8, kinh độ ≈ 106.7**. |
| "Vui lòng nhập cả vĩ độ và kinh độ" | Chỉ nhập một ô. Nhập cả hai hoặc để trống cả hai. |
| "Chưa hỗ trợ xóa tọa độ" | Chưa xóa trắng được tọa độ đã lưu; hãy nhập tọa độ mới. |
| Nút "Tính lại tuyến" bị khóa, hiện "Chưa có tọa độ" | Trạm chưa có tọa độ (hoặc đang tính). |
| "Chưa có tuyến" | Chưa bấm "Tính lại tuyến", hoặc vừa đổi tọa độ (tuyến cũ bị xóa). |
| "Dịch vụ tính đường tạm thời không khả dụng" | Thiếu/sai khóa OpenRouteService, hết hạn mức (2.000 lượt/ngày) hoặc mạng treo. Thử lại sau; xem phần Chuẩn bị. |

## Lưu ý

- **Giờ đến chỉ là dự kiến**: tính theo đường lúc thoáng, chưa tính kẹt xe.
- Sinh viên **không phải nhập gì**; họ chỉ xem kết quả.
- **Tọa độ đã dùng cho 4 trạm mặc định** (ghi nhận 2026-12-04, để đối chiếu khi nhập lại):

  | Trạm | Vĩ độ | Kinh độ | Nguồn |
  | :--- | :--- | :--- | :--- |
  | `FPTU_HCM` — ĐH FPT TP.HCM | 10.84142 | 106.81007 | OpenStreetMap, khớp địa chỉ Lô E2a-7, Đường D1 |
  | `VINHOMES` — Vinhomes Grand Park | 10.8374382 | 106.8314363 | Điểm ghim Google Maps "S107, Vinhomes Grand Park" |
  | `KTX_DHQG` — KTX ĐHQG | 10.8822113 | 106.7825013 | Điểm ghim Google Maps "Trung tâm Quản lý Ký túc xá và Khu đô thị ĐHQG-HCM" |
  | `DH_GTVT` — ĐH GTVT | 10.845696 | 106.794172 | Điểm ghim Google Maps "Phân hiệu Trường Đại học GTVT tại TP.HCM" |

  Tuyến tính được từ các điểm trên: Vinhomes ≈ 5,6 km (~9 phút), KTX ĐHQG ≈ 10,2 km (~15 phút), ĐH GTVT ≈ 3,5 km (~6 phút). Các điểm ghim là vị trí nhóm đã chọn trên Google Maps; nếu điểm đón thực tế là cổng khác thì chọn lại bằng bản đồ.

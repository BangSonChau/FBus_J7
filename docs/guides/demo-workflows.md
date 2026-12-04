# Kịch bản demo các workflow (`FBus_J7`)

Tài liệu cho buổi thuyết trình: 9 flow, mỗi flow có chuẩn bị, các bước, kết quả kỳ vọng và ý chính để nói. Mã tính năng (`F-xx`), luật (`BR-xx`) tra ở [`08-MAIN-FEATURES.md`](../08-MAIN-FEATURES.md) và [`02-BUSINESS-RULES.md`](../02-BUSINESS-RULES.md).

> **Demo nhanh Phase 6 (gợi ý đổi xe, So sánh Trước/Sau, bản đồ) với dữ liệu seed sẵn:** xem [`demo-runbook.md`](demo-runbook.md).

## 0. Chuẩn bị chung

**Chạy hệ thống** (xem `AGENTS.md`):

```bash
dotnet tool restore
dotnet run --project backend/FBus.Api        # http://localhost:5080 (Development tự áp migration và seed)
cd frontend && npm install && npm run dev    # http://localhost:5173
```

PostgreSQL 18 phải chạy ở `localhost:5432` (user, mật khẩu, database đều là `fbus`), bằng Docker (`docker compose up -d`) hoặc cài trực tiếp. Hai file `.env` (backend và frontend) đã cấu hình theo `AGENTS.md`; backend cần thêm `OpenRouteService:ApiKey` cho flow 2 (tính tuyến).

**Tài khoản.** Đăng nhập Google hoặc dùng `dev-login` (chỉ ở Development, email phải tồn tại trong DB):

| Vai trò | Lấy từ | Dùng ở flow |
|---|---|---|
| `ADMIN` | `Seed:AdminEmails` trong `.env` | 1, 2, 7, 8, 9 |
| `COORDINATOR` | `Seed:CoordinatorEmails` | 1, 9 |
| `STUDENT` ×3 (SV1, SV2, SV3) | 3 email sinh viên có sẵn trong DB, hoặc email Gmail mới đăng nhập bằng Google | 3 đến 9 |

Mỗi sinh viên đăng nhập trong một cửa sổ ẩn danh riêng (token lưu trong trình duyệt nên đăng nhập chồng sẽ ghi đè nhau).

**Thứ tự nên giữ.** Các flow dùng chung dữ liệu: flow 2 tạo chuyến, flow 3 đến 5 dùng lại chúng, flow 7 và 8 dùng chuyến riêng, flow 9 cần chờ mốc `T−12h`. Quy ước tên: trong tài liệu này gọi các chuyến là **X, Y** (flow 3 đến 5), **Z** (flow 7), **F, R** (flow 8), **K** (flow 9).

**Mốc thời gian cần nhớ** (`T` là giờ khởi hành): đặt chỗ tối đa 30 ngày trước (`BR-06`); từ `T−12h` chuyến chuyển `OPEN` sang `LOCKED`, đóng đặt chỗ, đổi chuyến, hủy vé (`422`) và hàng chờ còn lại hết hạn; `T−45m` nhắc giờ đón.

---

## Flow 1. Đăng nhập và phân quyền theo vai trò (`F-01`, `BR-25`..`BR-27`)

1. Mở trang đăng nhập: có nút Google và ô dev-login (chỉ ở Development).
2. Đăng nhập `ADMIN`: vào khu Admin, menu **Quản lý trạm, Đội xe, Mở chuyến, Vi phạm, Thông báo**.
3. Đăng xuất, đăng nhập `COORDINATOR`: menu **Điều phối chuyến, Thông báo**.
4. Đăng nhập Google bằng email mới: tự tạo tài khoản `STUDENT`, menu **Tra cứu chuyến, Gợi ý hành trình, Vé của tôi, Thông báo**.
5. Khi là sinh viên, gõ tay đường dẫn trang admin: bị chuyển sang trang `/forbidden`.

**Ý chính:** Email Gmail bất kỳ đăng nhập được và mặc định là sinh viên; quyền cao chỉ có khi được seed. Backend kiểm quyền, không chỉ ẩn menu.

## Flow 2. Admin chuẩn bị trạm, tuyến, xe, chuyến (`F-14`, `F-21`, `F-20`, `F-15`)

Vai trò: `ADMIN`.

1. **Quản lý trạm:** **Thêm trạm** `SUOI_TIEN`, nhập mã trùng thì báo "Mã trạm đã tồn tại". Nhập tọa độ rồi **Tính lại tuyến** (OpenRouteService, tính một lần và lưu, `BR-28`). Tắt trạm cơ sở thì bị chặn (`BR-04`).
2. **Đội xe:** **Thêm xe** (biển số duy nhất, sức chứa, trạm phụ trách) và một xe không gán trạm là **xe dự phòng** dùng chung.
3. **Mở chuyến:** tạo chuyến với chiều, ngày, giờ, khung giờ, điểm xuất phát/kết thúc, xe (chỉ liệt kê xe rảnh) và sức chứa (không vượt sức chứa xe). **Lưu nháp** cho chuyến `DRAFT` (sinh viên chưa thấy); **Công bố tất cả bản nháp** hoặc **Công bố ngay** cho chuyến `OPEN`.
4. Tạo chuyến thứ hai cùng xe, cùng ngày, khung giờ, chiều: không chọn được hoặc bị từ chối.

**Ý chính:** Chuyến nháp cho phép soạn trước, công bố hàng loạt. Xe ràng buộc theo trạm hoặc là xe dự phòng, không thể gán hai chuyến cùng khung giờ.

## Flow 3. Sinh viên tra cứu, đặt chỗ, hàng chờ (`F-04`..`F-06`, `BR-05`..`BR-09`)

Chuẩn bị: Admin công bố **chuyến X** sức chứa **2**.

1. SV1: **Tra cứu chuyến**, lọc theo ngày, chiều, trạm. Thẻ chuyến hiện giờ, biển số/màu xe, `ghế trống/sức chứa`, `Hàng chờ`. Bấm **Đặt chỗ**: vé `CONFIRMED`.
2. SV2 đặt cùng chuyến: `CONFIRMED`, chuyến đầy (0/2).
3. SV3: nút đổi thành **Vào hàng chờ**; bấm: vé `WAITLISTED` kèm thứ tự chờ.
4. SV1 đặt thêm chuyến khác cùng ngày, khung giờ, chiều: bị chặn `SLOT_CONFLICT` (`BR-09`).

**Ý chính:** Ghế cuối chỉ cho đúng một người `CONFIRMED`, người sau vào hàng chờ theo thứ tự đến (`BR-07`); mỗi sinh viên một vé hoạt động mỗi khung giờ. Việc nhiều người tranh ghế cuối cùng lúc đã có test backend, trình bày bằng lời.

## Flow 4. Hủy vé, hàng chờ tự lên, thông báo (`F-07`, `F-08`, `F-03`)

Tiếp ngay flow 3 (SV1, SV2 `CONFIRMED`, SV3 `WAITLISTED`).

1. SV3 mở **Vé của tôi**, giữ nguyên màn hình (vị trí chờ 1).
2. SV1 bấm **Hủy vé**, **Xác nhận hủy vé**: vé `CANCELLED`.
3. SV3 tải lại: vé chuyển `CONFIRMED`; **Thông báo** có "Đã có chỗ chính thức từ hàng chờ" kèm nhắc hủy trước `T−12h` nếu không đi. Bấm **Đánh dấu đã đọc**.
4. Admin xem chuyến: ghế trống 0/2, hàng chờ 0.

**Ý chính:** Hủy và đẩy người chờ nằm trong cùng một giao dịch, không có khoảng hở để ghế bị chen vào. Từ `T−12h` nút Hủy bị khóa (`422 CANCELLATION_WINDOW_CLOSED`).

## Flow 5. Đổi chuyến nguyên tử (`F-09`, `BR-10`, `BR-11`)

Chuẩn bị: Admin tạo **chuyến Y** cùng ngày, khung giờ, chiều với X, **xe khác**, sức chứa 3.

1. SV1 (có vé `CONFIRMED` ở X hoặc Y): **Vé của tôi**, **Đổi chuyến**. Hộp thoại chỉ liệt kê chuyến cùng khung giờ và chiều còn ghế. Chọn chuyến kia, **Xác nhận đổi chuyến**: vé sang chuyến mới, biển số xe mới.
2. Admin xem hai chuyến: chuyến cũ +1 ghế, chuyến mới −1 ghế; nếu chuyến cũ có hàng chờ thì người đầu hàng tự lên `CONFIRMED`.
3. (Tùy chọn, qua Swagger) gọi `POST /api/v1/bookings/{id}/switch-trip` khi chuyến đích đã đầy: `409 TARGET_TRIP_FULL`, vé cũ giữ nguyên.

**Ý chính:** Đổi chuyến không phải hủy rồi đặt lại; vé cũ chỉ bị hủy khi đã giữ được ghế mới.

## Flow 6. Gợi ý hành trình từ nhà (`F-22`)

Chuẩn bị: có chuyến `OPEN` còn ghế, còn hơn 12 giờ tới giờ chạy, ở ngày sẽ chọn. **Chiều của chuyến phải khớp chiều chọn trên trang**: chuyến "Về trường" ứng với **Từ nhà đến trường**; chuyến "Từ trường" ứng với **Từ trường về nhà**.

1. SV vào **Gợi ý hành trình**, chọn chiều, ngày và **Đi từ lúc**.
2. Bấm điểm nhà trên bản đồ: hiện hai thẻ trạm gần nhất ("Cách nhà bạn khoảng X km") kèm chuyến `OPEN` còn ghế, sớm nhất. Chiều từ trường có thêm "Dự kiến tới trạm HH:mm".
3. **Đặt chỗ** ngay trên thẻ: banner "Đã có chỗ" hoặc "Đang chờ #n".
4. Kéo ghim: kết quả tính lại. Điểm quá xa: cảnh báo. Chuyến đã đầy hoặc không có: "Chưa có chuyến F-Bus phù hợp".
5. Phần xe buýt/metro: khung Google Maps nhúng (chỉ tải khi bấm) hoặc liên kết mở Google Maps.

**Ý chính:** Chỉ frontend; điểm nhà không lưu, không gửi lên máy chủ, không cần khóa API hay billing; không tính tổng thời gian cả hành trình.

## Flow 7. Admin xử lý sự cố: đổi giờ, đổi xe, hủy chuyến (`F-16`, `BR-18`)

Chuẩn bị: **chuyến Z** `OPEN`, sức chứa 3, SV1 và SV2 có vé `CONFIRMED`; có sẵn một xe rảnh cùng khung giờ.

1. **Đổi giờ/sửa ghế:** đổi giờ cần lý do; giờ mới còn chưa tới 12 giờ bị chặn; sức chứa nhỏ hơn số ghế đã đặt bị chặn. SV1, SV2 nhận thông báo đổi giờ.
2. **Đổi xe:** chọn xe rảnh khác, nhập lý do; xe nhỏ hơn số ghế đã đặt bị chặn. SV1, SV2 nhận thông báo đổi xe; biển số trên vé cập nhật.
3. (Tùy chọn) tắt xe đang gán ở **Đội xe**: chuyến hiện huy hiệu **"Xe tạm ngưng — Cần đổi xe"**. Bật xe lại sau demo.
4. **Hủy chuyến:** nhập lý do. Chuyến thành "Đã hủy", vé `CANCELLED` (không tính vắng mặt), xe được giải phóng, sinh viên nhận thông báo hủy.

**Ý chính:** Mọi thay đổi đều bắt buộc lý do và tự thông báo cho sinh viên có vé; luật đổi giờ theo trạng thái chuyến để không làm hỏng vé.

## Flow 8. Gợi ý đổi xe tối ưu chi phí (`F-23`, `BR-29`)

Vai trò: `ADMIN`. Tiền xăng ước tính = km của tuyến × (lít/100km ÷ 100) × giá xăng (`Fleet:FuelPricePerLiter`, mặc định 22.000 đ/lít, **giả định chưa xác nhận**).

Chuẩn bị:

1. Tạo 3 xe dự phòng, khai cả tiêu hao xăng và vận tốc: **Xe lớn** 45 ghế, 28 L/100km, 40 km/h; **Xe nhỏ** 16 ghế, 12 L/100km, 40 km/h; **Xe mini** 2 ghế, 8 L/100km, 40 km/h.
2. Chọn ngày D chưa có chuyến. Công bố ngay 2 chuyến chiều Về trường, xuất phát `SUOI_TIEN` (đã có tuyến), **hai khung giờ khác nhau**: **F** xe Xe lớn sức chứa 10; **R** xe Xe mini sức chứa 2.
3. F: SV1, SV2 đặt. R: SV1, SV2 `CONFIRMED`, SV3 vào hàng chờ.

Kịch bản:

1. **Mở chuyến**, chọn ngày D. Thẻ **Gợi ý đổi xe** hiện hai gợi ý: R **Cứu hàng chờ** (Xe mini → Xe nhỏ; chọn Xe nhỏ thay vì Xe lớn vì cứu cùng số người nhưng tốn xăng ít hơn) và F **Tiết kiệm xăng** (Xe lớn → Xe nhỏ, kèm "~… đồng").
2. **Bỏ qua** một thẻ: thẻ ẩn trong phiên (tải lại thì hiện lại).
3. **Áp dụng** thẻ R: chuyến R đổi xe, SV3 từ `WAITLISTED` lên `CONFIRMED`, sinh viên nhận thông báo đổi xe và thông báo lên từ hàng chờ; thẻ biến mất, không có gợi ý đảo ngược.
4. **Áp dụng** thẻ F: chuyến F đổi xe, thông báo gửi cho SV1, SV2.

**Ý chính:** Tính theo yêu cầu, không tự đổi; "Áp dụng" dùng lại chức năng đổi xe có sẵn nên mọi luật cũ giữ nguyên. Chọn xe bằng thuật toán gán tối ưu theo chi phí cho từng nhóm (ngày, khung giờ, chiều).

**So sánh Trước/Sau và tình huống khó (`F-24`, `BR-30`, Phase 6):**

1. Trên thẻ R bấm **So sánh**: cột Trước (Xe mini, 2 được phục vụ, 1 còn chờ) và Sau (Xe nhỏ, 3 được phục vụ, 0 còn chờ); dòng chênh lệch "Tốn thêm ~… đ để phục vụ thêm 1 sinh viên". Trên thẻ F: số được phục vụ không đổi, tiền xăng giảm.
2. **Thiếu xe:** chuyến có người chờ mà không còn xe lớn hơn nào trống trong cùng khung giờ và chiều (đã tắt hoặc đã gán chuyến khác): thẻ **"Chưa giải quyết được"**, nêu thiếu bao nhiêu ghế, không có nút Áp dụng.
3. **Tranh xe:** hai chuyến cùng khung giờ và chiều đều có người chờ, chỉ còn **một** xe lớn hơn trống: một chuyến nhận gợi ý Cứu hàng chờ dùng xe đó, chuyến kia "Chưa giải quyết được". Một xe không bao giờ xuất hiện ở hai thẻ.
4. **ETA lệch:** khai vận tốc xe gợi ý thấp bất thường (vd 10 km/h): thẻ và màn hình So sánh hiện cảnh báo giờ đến lệch quá `Fleet:EtaWarnMinutes` (10 phút) so với thời gian tuyến.

Dữ liệu cho 3 tình huống trên sẽ được seed sẵn khi bật `Seed:DemoScenario` (chỉ Development).

**Không thấy gợi ý?** Kiểm tra: xe thiếu tiêu hao hoặc vận tốc (kể cả xe hiện tại); xe không hoạt động; trạm xuất phát chưa có tuyến; hai chuyến cùng khung giờ và chiều dùng chung xe; chuyến không còn `OPEN` hoặc đã quá `T−12h` (cứu hàng chờ); chưa chọn đúng ngày hoặc chưa tải lại sau khi đặt vé.

## Flow 9. Ngày chạy: điều phối viên, vắng mặt, khóa và gỡ khóa (`F-11`..`F-13`, `F-17`, `F-18`, `BR-19`..`BR-22`)

Vai trò: `COORDINATOR`, `ADMIN`, sinh viên. Flow này phụ thuộc thời gian nên cần chuẩn bị trước.

**Chuẩn bị (khoảng 12 giờ trước giờ chạy, hoặc chờ vài phút):** Admin công bố **chuyến K** có giờ khởi hành khoảng **`bây giờ + 12 giờ + 8 phút`**, sức chứa 3. SV1, SV2 đặt chỗ, SV3 vào hàng chờ (chỉ khi K đầy; có thể bỏ qua). Chờ qua mốc `T−12h`: trong khoảng một phút `TripLockWorker` chuyển K sang `LOCKED` và hàng chờ còn lại sang `EXPIRED` (thông báo `WAITLIST_EXPIRED`). Admin không công bố ngay được chuyến đã trong vòng 12 giờ, nên không rút ngắn được bằng cách tạo chuyến sát giờ.

**Kịch bản:**

1. SV1, SV2: vé K không còn nút Hủy ("Đã chốt danh sách, không thể hủy").
2. `COORDINATOR`: **Điều phối chuyến**, chọn ngày, **Xem danh sách**. Hai danh sách tách biệt: **Danh sách có chỗ** và **Danh sách chờ**, kèm biển số/màu xe và **Đối chiếu sức chứa**.
3. **Bắt đầu đón khách**: chuyến `BOARDING`. SV1 bấm **Lên xe** (`BOARDED`); SV2 bấm **Vắng** (`NO_SHOW`), có **Hoàn tác** nếu bấm nhầm. Bộ đếm `lên xe ≤ có chỗ ≤ sức chứa`.
4. **Hoàn tất chuyến**, **Xác nhận hoàn tất**: chuyến `COMPLETED`, vé `CONFIRMED` chưa lên xe tự thành `NO_SHOW`, sinh ra bản ghi vi phạm; không điểm danh thêm được.
5. SV2: **Thông báo** có cảnh báo vắng mặt (`NO_SHOW_WARNING`).
6. Khóa đặt chỗ: sinh viên đủ 3 lần `NO_SHOW` trong 30 ngày bị khóa đặt chỗ 7 ngày (`403 BOOKING_BANNED`, thông báo `BOOKING_RESTRICTED`). Ở ngày demo, dùng sinh viên đã có sẵn 2 lần vi phạm hoặc nói bằng lời nếu chưa có.
7. `ADMIN`: **Vi phạm**, tìm sinh viên (email, tên hoặc mã), xem **Lịch sử vắng mặt** và **Gỡ khóa** kèm lý do (**Xác nhận gỡ khóa**). Sinh viên đặt chỗ lại được.

**Ý chính:** Điều phối viên chỉ điểm danh, không mở/sửa/hủy chuyến; chỉ Admin gỡ khóa (`BR-22`). Hai worker nền: `TripLockWorker` (1 phút/lần) và `PickupReminderWorker` (5 phút/lần, nhắc `T−45m`, không gửi trùng).

**Đường tắt chỉ dùng khi dev (không nên nói là tính năng):** có thể sửa trực tiếp `departure_time` của chuyến K trong DB về `now() + 11h` để worker khóa chuyến ngay. Cách này đi vòng API, chỉ dùng khi hết thời gian chuẩn bị.

---

## Dọn dữ liệu sau demo

Demo ghi vào DB `fbus` đang dùng. Dữ liệu tạo thêm: trạm `SUOI_TIEN`, các xe, chuyến X/Y/Z/F/R/K và vé. Đặt tên dễ nhận ra để dọn; trạm còn chuyến chưa kết thúc thì không tắt được, hủy chuyến trước. Nhớ bật lại các xe đã tắt ở flow 7.

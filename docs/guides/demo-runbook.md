# Runbook demo — gợi ý đổi xe & bản đồ (Phase 6, `F-21`, `F-23`, `F-24`)

Dành cho người trình bày. Làm theo đúng thứ tự; mỗi bước có **kết quả mong đợi**. Kịch bản chi tiết các workflow khác: [`demo-workflows.md`](demo-workflows.md).

## 1. Chuẩn bị máy (một lần, trước buổi demo)

1. Bật **Docker Desktop**, rồi ở gốc repo: `docker compose up -d` (PostgreSQL 18).
2. `backend/FBus.Api/.env` (sao từ `.env.example`) thêm dòng:
   ```
   Seed:DemoScenario=true
   ```
   Không cần khóa OpenRouteService: tuyến của 3 trạm được seed sẵn.
3. Chạy API: `dotnet run --project backend/FBus.Api` → log không có cảnh báo "Không áp được migration".
4. Chạy web: `cd frontend && npm install && npm run dev` → mở http://localhost:5173.
5. Chạy thử một lần `cd frontend && npm run demo:check` (xem mục 3) → mọi dòng **ĐẠT**. Lần đầu cần `npx playwright install chromium`.

Dữ liệu demo nằm ở ngày **hôm nay + 2** (tính lúc API khởi động). Mỗi chuyến có mã `DEMO-<yyyyMMdd>-<tên>`.

| Tài khoản (nút đăng nhập nhanh / ô email dev-login) | Vai trò |
| :--- | :--- |
| `admin@fbus.local` | `ADMIN` |
| `coordinator@fbus.local` | `COORDINATOR` |
| `demo.sv01@fpt.edu.vn` … `demo.sv32@fpt.edu.vn` | `STUDENT` |

## 2. Thứ tự trình diễn (~10 phút)

| # | Làm gì | Kết quả mong đợi |
| :--- | :--- | :--- |
| 1 | Đăng nhập `demo.sv01@fpt.edu.vn` → **Tra cứu chuyến**, chọn ngày demo, chiều **Đến ĐH FPT** | Thẻ chuyến có **giờ đến dự kiến**; bấm **Xem tuyến** thấy đường trên bản đồ (`BR-28`) |
| 2 | Đăng xuất, đăng nhập `admin@fbus.local` → **Mở chuyến**, chọn ngày demo | Mục **Gợi ý đổi xe** có 6 thẻ: 4 thẻ đổi xe (`R`, `F`, `ETA`, `X`) và 2 thẻ **Thiếu xe** (`Y`, `W`) |
| 3 | Thẻ `R` (Cứu hàng chờ) → **So sánh** | Trước: Xe mini A, 2 được phục vụ, 1 còn chờ. Sau: Xe nhỏ 16 chỗ, 3 được phục vụ, 0 còn chờ. Dòng cam: "Tốn thêm ~… đ (ước tính) để phục vụ thêm 1 sinh viên đang chờ" |
| 4 | Thẻ `F` (Tiết kiệm xăng) → **So sánh** | Số được phục vụ không đổi; dòng xanh "Tiết kiệm ~… đ (ước tính), vẫn chừa … ghế; không ai mất chỗ" |
| 5 | **Tranh xe:** chỉ ra `X` có thẻ **Cứu hàng chờ**, còn `Y` (cùng khung giờ, cùng chiều) hiện thẻ **Thiếu xe** | Một xe (Xe nhỏ) không được gợi ý cho hai chuyến; thuật toán ưu tiên chuyến cứu được nhiều người hơn (`X`: 2 người, `Y`: 1 người), `Y` không có nút Áp dụng |
| 6 | **Thiếu xe:** chỉ ra thẻ `W` | Có hàng chờ nhưng không xe nào còn trống đủ lớn ⇒ thẻ **Thiếu xe** (`Không có xe phù hợp`), nêu rõ số ghế thiếu và không có nút Áp dụng hay So sánh |
| 7 | **ETA lệch:** thẻ `ETA` → **So sánh** | Xe gợi ý là xe điện chậm 12 km/h; giờ đến sau muộn hơn và dialog hiện khung cảnh báo lệch quá 10 phút |
| 8 | Trong dialog `R` bấm **Áp dụng** | Dialog đóng, thông báo "Đã đổi xe…", thẻ `R` biến mất, sinh viên chờ lên `CONFIRMED` |
| 9 | Mở terminal: `cd frontend && npm run demo:check` | Chạy lại test thuật toán + e2e ngay trước hội đồng, bảng cuối toàn **ĐẠT** |

**Ý chính khi nói:** gợi ý được tính theo yêu cầu bằng bài toán **gán chi phí nhỏ nhất** cho từng nhóm (ngày, khung giờ, chiều); "giữ xe hiện tại" luôn là một lựa chọn nên không bao giờ tệ hơn hiện trạng; không ai mất chỗ; chỉ đổi xe khi Admin bấm Áp dụng (`BR-29`, `BR-30`).

## 3. `npm run demo:check`

Chạy ở `frontend/` (hoặc `node scripts/demo-check.mjs` ở gốc repo). Cần Docker. Chạy được cả khi API đang mở (build ra thư mục tạm).

1. `dotnet test` các test `Vehicles`, `Routing`, `DemoScenarioSeeder` (thuật toán gợi ý, so sánh trước/sau, tuyến đường, dữ liệu demo).
2. Playwright các spec gợi ý đổi xe, bản đồ/tra cứu chuyến, gợi ý hành trình, trạm.

In bảng `ĐẠT` / `KHÔNG ĐẠT` kèm thời gian; thoát mã khác 0 nếu có bước lỗi. Mất khoảng 2–3 phút.

## 4. Xử lý sự cố

| Triệu chứng | Cách xử lý |
| :--- | :--- |
| Không thấy thẻ gợi ý / chuyến `DEMO-…` | Kiểm tra `Seed:DemoScenario=true`, chọn đúng **ngày demo (hôm nay + 2)**, khởi động lại API (seed chạy lúc khởi động) |
| Bấm Xem tuyến báo lỗi dịch vụ tính đường (`503`) | Không bấm **Tính lại tuyến** khi không có khóa ORS; tuyến seed sẵn vẫn hiển thị |
| Đã bấm Áp dụng, muốn demo lại | Dựng lại DB local: `docker compose down -v && docker compose up -d` rồi khởi động lại API (**xóa toàn bộ dữ liệu local**, seed lại từ đầu). Hoặc để sang hôm sau: API seed bộ chuyến mới cho ngày mới |
| `demo:check` lỗi `ERR_CONNECTION_REFUSED` | Dev server tự bật của Playwright bị tắt giữa chừng; chạy lại lệnh |
| `demo:check` lỗi Docker / Testcontainers | Bật Docker Desktop rồi chạy lại |

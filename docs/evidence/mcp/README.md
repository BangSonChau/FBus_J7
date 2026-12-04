# Bằng chứng: một phiên chạy thật Playwright MCP (#178)

| Mục | Giá trị |
| :--- | :--- |
| Ngày chạy | 2026-12-04, khoảng 14:10–14:14 (giờ VN) |
| Agent | Claude Code 2.1.332, trong VS Code |
| MCP server | `executeautomation-playwright-server` = `@executeautomation/playwright-mcp-server@1.0.12` (cấu hình [`.mcp.json`](../../../.mcp.json)) |
| Code | `main` tại `c54b150` (đã có #171, #172, #173, #176, #177) |
| Ứng dụng | API Development ở `:5081`, DB riêng `fbus_mcp`, `Seed:DemoScenario=true` (#176); web Vite ở `:5199` proxy `/api` → `:5081` |
| Ngày demo | 2026-12-06 (hôm nay + 2) |

Cách dựng và cách dùng MCP: [`docs/guides/mcp.md`](../../guides/mcp.md).

## Yêu cầu giao cho agent

> Dùng Playwright MCP: đăng nhập Admin bằng dev-login, mở trang Mở chuyến ở ngày demo, chụp các gợi ý đổi xe, mở So sánh của chuyến cứu hàng chờ và chuyến ETA lệch, rồi Áp dụng gợi ý cứu hàng chờ và kiểm tra kết quả.

## Transcript các lần gọi tool MCP

Lệnh và kết quả trả về của server. Phần text dài được cắt `…`.

| # | Tool | Tham số | Kết quả trả về |
| :--- | :--- | :--- | :--- |
| 1 | `playwright_navigate` | `url=http://localhost:5174/login`, headless | **Lỗi:** `Executable doesn't exist at …\ms-playwright\chromium_headless_shell-1200\…` ⇒ máy thiếu Chromium bản 1200 mà server dùng (xem "Sự cố") |
| 2 | `playwright_navigate` | `url=http://localhost:5174/login` | `Navigated to http://localhost:5174/login`. Nhưng `get_visible_text` cho thấy trang "RoomBook": cổng 5174 là ứng dụng khác trên máy ⇒ đổi web sang `:5199` |
| 3 | `playwright_navigate` | `url=http://localhost:5199/login` | `Navigated to http://localhost:5199/login` |
| 4 | `playwright_get_visible_text` | | `F-BUS · Sinh viên đăng nhập ở đây · Đăng nhập nhanh` |
| 5 | `playwright_click` | `text=Đăng nhập nhanh` | `Clicked element` |
| 6 | `playwright_fill` | `#dev-login-email` = `admin@fbus.local` | `Filled #dev-login-email with: admin@fbus.local` |
| 7 | `playwright_press_key` | `Enter` trên `#dev-login-email` | `Pressed key: Enter` → "Đang đăng nhập..." |
| 8 | `playwright_navigate` | `url=http://localhost:5199/admin/trips` | `Navigated` → trang "Mở & theo dõi chuyến xe", tên "Admin Demo · Quản trị viên" |
| 9 | `playwright_fill` | `[aria-label="Lọc danh sách chuyến theo ngày"]` | **Lỗi:** `Timeout 30000ms` (nhãn là `<label class="sr-only">`, không phải `aria-label`) ⇒ tra mã nguồn, đổi sang `#filter-trips-date` |
| 10 | `playwright_fill` | `#filter-trips-date` = `2026-12-06` | `Filled` |
| 11 | `playwright_get_visible_text` | | "Chuyến xe trong ngày **8**": `DEMO-20261206-R, F, V, W, ETA, X, Y, Z` … "Gợi ý đổi xe **6**": R *Cứu hàng chờ* 51B-900.21 (2 ghế) → 51B-900.16 (16 ghế); F *Tiết kiệm xăng* ~15.840 đồng; W *Thiếu xe* "Có 2 người chờ nhưng không còn xe trống đủ chỗ: thiếu 2 ghế."; ETA *Cứu hàng chờ* → 51B-900.12 (20 ghế); X *Cứu hàng chờ* → 51B-900.16; Y *Thiếu xe* "thiếu 1 ghế." |
| 12 | `playwright_screenshot` | `01-…` | [`01-danh-sach-chuyen-demo.png`](01-danh-sach-chuyen-demo.png) |
| 13 | `playwright_click` | thẻ `DEMO-20261206-R` → `So sánh` | `Clicked element` |
| 14 | `playwright_screenshot` | `02-…` | [`02-so-sanh-cuu-hang-cho.png`](02-so-sanh-cuu-hang-cho.png): Trước Xe mini A, 2 được phục vụ, 1 còn chờ, ~7.920 đ → Sau Xe nhỏ 16 chỗ, 3 / 0, ~11.880 đ; "Tốn thêm ~3.960 đ (ước tính) để phục vụ thêm 1 sinh viên đang chờ." |
| 15 | `playwright_press_key` | `Escape` | dialog đóng |
| 16 | `playwright_click` | thẻ `DEMO-20261206-ETA` → `So sánh` | `Clicked element` |
| 17 | `playwright_screenshot` | `03-…` | [`03-so-sanh-eta-lech.png`](03-so-sanh-eta-lech.png): +2 sinh viên, −3.960 đ, giờ đến 11:43 → 12:15 (muộn 32 phút); cảnh báo "Giờ đến theo vận tốc xe (12 km/h) lệch ~23 phút so với tuyến đường (22 phút); kiểm tra lại vận tốc khai báo." |
| 18 | `playwright_press_key` | `Escape` | dialog đóng |
| 19 | `playwright_click` | thẻ `DEMO-20261206-R` → `So sánh` | `Clicked element` |
| 20 | `playwright_click` | trong dialog → `Áp dụng` | `Clicked element` → nút "Đang áp dụng..." |
| 21 | `playwright_screenshot` | `04-…` | [`04-sau-khi-ap-dung-con-5-goi-y.png`](04-sau-khi-ap-dung-con-5-goi-y.png): "Gợi ý đổi xe **5**", thẻ R đã biến mất |
| 22 | `playwright_close` | | `Browser closed successfully` |

**Kiểm tra sau Áp dụng (gọi API, ngoài MCP):** đăng nhập dev-login `demo.sv03@fpt.edu.vn` (người đang chờ của chuyến R) → `GET /api/v1/notifications/my` có `WAITLIST_PROMOTED` "Đã có chỗ chính thức từ hàng chờ" và `TRIP_VEHICLE_CHANGED` "Chuyến DEMO-20261206-R đổi xe". Tức là Áp dụng đã đổi xe bằng chức năng đổi xe có sẵn và đẩy hàng chờ đúng `BR-04`/`BR-14`.

## Sự cố trong phiên (ghi lại trung thực)

- **Thiếu trình duyệt:** server MCP dùng Playwright 1.57 (Chromium build 1200). Máy chỉ có build 1194/1255 của e2e, còn tải build 1200 từ CDN bị đứng ở 0%. Cách xử lý tạm, chỉ trên máy này: tạo junction `ms-playwright\chromium-1200` → `chromium-1255` (và `chromium_headless_shell-1200` → `…-1255`). Máy có mạng bình thường thì dùng lệnh cài trong `mcp.md`.
- **Selector sai một lần** (bước 9): agent tra mã nguồn `AdminTripsPage.tsx` để lấy `id` đúng rồi thử lại.
- **Cổng trùng** (bước 2): cổng 5174 là ứng dụng khác, đổi sang 5199.

## Nhận xét thấy được nhờ phiên này

Lý do của gợi ý (`reason` do backend tạo) đang in tiền kiểu `~3,960 đ` (dấu phẩy), còn dialog So sánh in `~3.960 đ`. Nên sửa backend định dạng theo `vi-VN`.

# MCP trong FBus_J7

**MCP (Model Context Protocol)** cho trợ lý AI (Claude Code, Cursor, …) gọi công cụ bên ngoài qua một giao thức chung. Dự án dùng **một** MCP server: **Playwright MCP**, để AI tự mở trình duyệt, đăng nhập, bấm nút và chụp màn hình trên ứng dụng đang chạy. Dùng nó để kiểm tra nhanh một luồng giao diện sau khi sửa code, hoặc ghi lại bằng chứng demo.

MCP chỉ là công cụ phát triển, **không** phải một phần của sản phẩm FBus. Test chính thức vẫn là Playwright e2e trong `frontend/e2e/` và chạy trên CI.

## Cấu hình

File [`.mcp.json`](../../.mcp.json) ở gốc repo (Claude Code tự đọc khi mở thư mục; lần đầu sẽ hỏi có tin cậy server này không):

```json
{
  "mcpServers": {
    "executeautomation-playwright-server": {
      "command": "npx",
      "args": ["-y", "@executeautomation/playwright-mcp-server@1.0.12"]
    }
  }
}
```

- Ghim phiên bản `1.0.12` để mọi máy chạy cùng một bản.
- File không chứa khóa hay bí mật nào.
- Cần Node 24. Lần đầu server báo thiếu trình duyệt thì cài đúng bản Chromium mà server dùng (khác bản của e2e):
  ```bash
  npx -y -p @executeautomation/playwright-mcp-server@1.0.12 playwright install chromium
  ```
  Nếu không tải được (mạng chặn CDN của Playwright), xem cách xử lý tạm trong [`docs/evidence/mcp/README.md`](../evidence/mcp/README.md#sự-cố-trong-phiên-ghi-lại-trung-thực).
- Kiểm tra: trong Claude Code gõ `/mcp` → thấy `executeautomation-playwright-server` ở trạng thái connected.

## Cách dùng

1. Chạy ứng dụng với dữ liệu demo theo [`demo-runbook.md`](demo-runbook.md) (`Seed:DemoScenario=true`).
2. Nhờ AI bằng lời, ví dụ:
   > Dùng Playwright MCP: mở http://localhost:5173/login, đăng nhập dev-login `admin@fbus.local`, vào Mở chuyến, chọn ngày demo, mở So sánh của thẻ `DEMO-…-R`, chụp màn hình rồi bấm Áp dụng.
3. AI gọi các tool như `playwright_navigate`, `playwright_click`, `playwright_fill`, `playwright_get_visible_text`, `playwright_screenshot` và báo lại kết quả.

## Giới hạn

- AI chỉ thao tác những gì nó được yêu cầu. Kết quả MCP **không thay** cho test e2e có assert chạy trên CI.
- Server mở trình duyệt thật trên máy, thao tác ghi dữ liệu (Áp dụng, đặt vé…) là ghi thật vào DB đang trỏ tới. Nên dùng DB riêng khi thử.
- Đăng nhập Google không tự động được. Dùng dev-login (chỉ có ở môi trường Development).

## Bằng chứng một phiên chạy thật

Xem [`docs/evidence/mcp/README.md`](../evidence/mcp/README.md): transcript các lệnh tool và ảnh chụp màn hình của phiên AI điều khiển trình duyệt qua MCP chạy luồng gợi ý đổi xe → So sánh → Áp dụng.

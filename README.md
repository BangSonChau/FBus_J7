# FBus_J7 — Hệ thống đặt chỗ xe bus ĐH FPT TP.HCM

Ứng dụng web quản lý và đặt chỗ xe bus tuyến cố định dành cho sinh viên **Đại học FPT TP.HCM (`FPTU_HCM`)**, phục vụ các tuyến điểm–điểm giữa trường và các trạm đón cố định (Vinhomes Grand Park, KTX ĐHQG, ĐH GTVT…), không phát sinh thanh toán và không dừng đón dọc đường.

## Tính năng chính

### Sinh viên (`STUDENT`)
- Đăng nhập nhanh bằng tài khoản Google.
- Tra cứu chuyến theo ngày, chiều di chuyển (`Đến ĐH FPT` / `Rời ĐH FPT`), khung ca và trạm; xem rõ biển số, màu xe, tên xe và số ghế còn trống.
- Đặt chỗ trực tiếp hoặc tự động vào **hàng chờ (`WAITLISTED`)** khi chuyến đầy; tự động đôn lên `CONFIRMED` khi có người hủy trước mốc chốt danh sách (`T - 12h`).
- Đổi sang chuyến khác cùng ngày/ca/chiều, hủy vé trước `T - 12h`, theo dõi vé đang hoạt động / lịch sử và nhận thông báo trong ứng dụng.

### Điều phối viên (`COORDINATOR`)
- Theo dõi danh sách chuyến trong ngày và danh sách hành khách đã chốt (`Có chỗ` / `Hàng chờ`).
- Thực hiện luồng đón khách tại trạm: bắt đầu đón (`BOARDING`), điểm danh lên xe / hoàn tác / đánh dấu vắng mặt (`NO_SHOW`), và hoàn tất chuyến (`COMPLETED`).

### Quản trị viên (`ADMIN`)
- **Quản lý trạm đón:** tạo, cập nhật, bật/tắt trạng thái hoạt động (có bảo vệ khi còn chuyến active).
- **Quản lý đội xe:** quản lý xe gắn trạm và xe dự phòng, biển số, màu sắc, sức chứa, trạng thái hoạt động.
- **Quản lý chuyến:** tạo bản nháp (`DRAFT`), công bố từng chuyến hoặc cả ngày (`OPEN`), dời giờ / chỉnh sức chứa / đổi xe theo ma trận trạng thái, hủy chuyến.
- **Quản lý vi phạm:** tra cứu sinh viên có vi phạm vắng mặt (`3` lần trong `30` ngày sẽ bị khóa đặt chỗ `7` ngày) và gỡ khóa khi cần.

### Tác vụ nền tự động
- **Chốt danh sách (`T - 12h`):** tự động chuyển chuyến `OPEN` → `LOCKED` và hết hạn các vé `WAITLISTED` còn lại (`TripLockWorker`).
- **Nhắc giờ khởi hành (`T - 45m`):** gửi thông báo nhắc sinh viên trước giờ chạy (`PickupReminderWorker`).

## Công nghệ sử dụng

- **Backend:** ASP.NET Core (.NET 10 LTS), Entity Framework Core, PostgreSQL 18, JWT + Google OAuth, xUnit + Testcontainers.
- **Frontend:** React, TypeScript, Vite, Tailwind CSS v4, shadcn/ui, TanStack Query, Playwright E2E.
- **CI/CD:** GitHub Actions (kiểm tra build, format, lint, typecheck, unit/integration test và E2E).

## Cài đặt & Chạy trên máy

Yêu cầu: **.NET 10 SDK**, **Node 24**, **Docker Desktop**.

### 1. Cấu hình biến môi trường

Sao chép các file `.env.example` thành `.env` (các file `.env` được gitignore, không commit):

| File mẫu | File sử dụng | Mục đích |
| :--- | :--- | :--- |
| [`.env.example`](.env.example) | `.env` | Cấu hình PostgreSQL Docker (DB, user, password, cổng) |
| [`backend/FBus.Api/.env.example`](backend/FBus.Api/.env.example) | `backend/FBus.Api/.env` | Chuỗi kết nối DB, `Google:ClientId`, `Seed:AdminEmails`, `Seed:CoordinatorEmails` |
| [`frontend/.env.example`](frontend/.env.example) | `frontend/.env` | `VITE_API_BASE_URL`, `VITE_GOOGLE_CLIENT_ID` và các email mẫu cho nút đăng nhập nhanh |

- **PostgreSQL bằng Docker:** `docker compose up -d` chạy Postgres 18 ở cổng `5432` (hoặc đặt `DB_PORT=5433` trong `.env` và `Port=5433` trong `backend/FBus.Api/.env` nếu cổng `5432` đã được dùng).
- **Google OAuth & Dev Login:** Môi trường `Development` bật sẵn `POST /api/v1/auth/dev-login` (tắt ngoài Development) và dùng khóa `Jwt:SigningKey` mẫu trong `appsettings.Development.json`. Production bắt buộc cấu hình `Jwt:SigningKey` tối thiểu 32 ký tự.

### 2. Khởi động dự án

```bash
dotnet tool restore                        # Lần đầu sau khi clone: cài dotnet-ef
docker compose up -d                       # Bật PostgreSQL
dotnet run --project backend/FBus.Api      # API: http://localhost:5080 (Swagger: /swagger, tự áp migration)
cd frontend && npm install && npm run dev  # Web: http://localhost:5173
```

### 3. Kiểm tra & Test

```bash
# Backend
dotnet test backend
dotnet format backend --verify-no-changes

# Frontend
cd frontend
npm run lint && npm run typecheck && npm run format:check && npm run build
npm run test:e2e
```

**Demo:** làm theo [`docs/guides/demo-runbook.md`](docs/guides/demo-runbook.md) (bật `Seed:DemoScenario=true`); chạy lại thuật toán + test ngay khi trình bày bằng `cd frontend && npm run demo:check`.

## Tài liệu dự án & Quy trình phát triển

- **Bảng công việc:** https://github.com/users/BangSonChau/projects/6
- **Bằng chứng làm bằng AI:** [quy trình issue → PR → CI, log skill](docs/evidence/ai-workflow.md) · [phiên Playwright MCP chạy thật](docs/evidence/mcp/README.md)
- **Tài liệu đặc tả (`docs/`):**
  - [`01-TOPIC.md`](docs/01-TOPIC.md) · [`02-BUSINESS-RULES.md`](docs/02-BUSINESS-RULES.md) · [`03-USER-STORIES-AND-USE-CASES.md`](docs/03-USER-STORIES-AND-USE-CASES.md)
  - [`04-DATA-DICTIONARY.md`](docs/04-DATA-DICTIONARY.md) · [`05-API-SPEC.md`](docs/05-API-SPEC.md) · [`06-PLAN.md`](docs/06-PLAN.md) · [`08-MAIN-FEATURES.md`](docs/08-MAIN-FEATURES.md)
- **Kiến trúc & Quy ước nhóm:** [`07-TECH-STACK.md`](docs/07-TECH-STACK.md) · [`CONVENTIONS.md`](docs/CONVENTIONS.md) · [`WORKFLOW.md`](docs/WORKFLOW.md) · [`TEAM.md`](docs/TEAM.md) · [`AGENTS.md`](AGENTS.md)

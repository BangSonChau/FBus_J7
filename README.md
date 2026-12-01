# FBus_J7 — Hệ thống đăng ký chỗ F-BUS

Đặt chỗ xe bus tuyến cố định cho sinh viên Đại học FPT TP.HCM: tra chuyến, đặt chỗ / hàng chờ, đổi chuyến, hủy vé, điểm danh tại trạm.

**Bảng công việc:** https://github.com/users/BangSonChau/projects/6 (tab **My items** = việc của bạn)

## Thành viên mới: đọc theo thứ tự (~30 phút)

| # | Đọc | Để biết |
| :-: | :--- | :--- |
| 1 | [`docs/WORKFLOW.md`](docs/WORKFLOW.md) | Quy trình: issue → nhánh → PR **Draft** → **Ready** → CI xanh là tự merge (không cần ai duyệt) |
| 2 | [`docs/06-PLAN.md`](docs/06-PLAN.md) | Lộ trình 3 phase |
| 3 | [`docs/CONVENTIONS.md`](docs/CONVENTIONS.md) | **§1 hình cấu trúc thư mục backend + frontend** (đặt file ở đâu); quy ước code; §5.1 khi nào phải pull code mới |
| 4 | [`docs/07-TECH-STACK.md`](docs/07-TECH-STACK.md) | Công nghệ + cách làm **bắt buộc** cho phần khó (ghế cuối, đổi chuyến, thời gian) |
| 5 | Issue của bạn trên [bảng](https://github.com/users/BangSonChau/projects/6) | **Tiêu chí nghiệm thu** và **Phụ thuộc** (issue phụ thuộc chưa xong ⇒ chưa làm phần đó) |

Nghiệp vụ chi tiết khi cần: [`01-TOPIC`](docs/01-TOPIC.md) · [`02-BUSINESS-RULES`](docs/02-BUSINESS-RULES.md) · [`03-USER-STORIES`](docs/03-USER-STORIES-AND-USE-CASES.md) · [`04-DATA-DICTIONARY`](docs/04-DATA-DICTIONARY.md) · [`05-API-SPEC`](docs/05-API-SPEC.md) · [`08-MAIN-FEATURES`](docs/08-MAIN-FEATURES.md) · [`TEAM`](docs/TEAM.md)

## Chạy trên máy

Cần: **.NET 10 SDK**, **Node 24**, **Docker Desktop** (test luôn cần Docker). Lệnh đầy đủ (chạy, test, lint, sinh API client) ở đầu [`AGENTS.md`](AGENTS.md).

### 1. Database — chọn 1 cách

Cấu hình riêng từng máy nằm trong các file `.env` (không commit). Mỗi `.env.example` là mẫu kèm hướng dẫn — **copy thành `.env` rồi sửa**:

| File mẫu | Copy thành | Dùng cho |
| :--- | :--- | :--- |
| [`.env.example`](.env.example) | `.env` | Postgres chạy bằng Docker (tên DB, user, mật khẩu, cổng) |
| [`backend/FBus.Api/.env.example`](backend/FBus.Api/.env.example) | `backend/FBus.Api/.env` | Chuỗi kết nối DB, `Google:ClientId`, `Seed:AdminEmails` / `Seed:CoordinatorEmails` |
| [`frontend/.env.example`](frontend/.env.example) | `frontend/.env` | URL API, `VITE_GOOGLE_CLIENT_ID` |

- **Cấu hình Google Login local (issue #5, #17):**
  - Trưởng nhóm tạo **OAuth 2.0 Client ID** (loại *Web application*, Authorized JavaScript origin `http://localhost:5173`, không dùng Client Secret) trên Google Cloud Console và gửi Client ID trong chat nhóm.
  - Dán cùng Client ID đó vào `Google:ClientId=...` trong `backend/FBus.Api/.env` và `VITE_GOOGLE_CLIENT_ID=...` trong `frontend/.env`.
  - Môi trường `Development` có sẵn khóa `Jwt:SigningKey` mẫu trong `appsettings.Development.json` và hỗ trợ `POST /api/v1/auth/dev-login` (tắt hoàn toàn ngoài Development). Production bắt buộc đặt `Jwt:SigningKey` tối thiểu 32 ký tự.

- **Cách A — Docker (khuyên dùng, không cần `.env`):** `docker compose up -d` ⇒ Postgres 18 ở cổng 5432, user/mật khẩu `fbus`.
  Máy đã cài sẵn PostgreSQL (cổng 5432 bị chiếm) ⇒ trong `.env` đặt `DB_PORT=5433`, trong `backend/FBus.Api/.env` đặt `Port=5433`.
- **Cách B — PostgreSQL cài trên máy:** tạo user + database 1 lần (lệnh SQL có trong `backend/FBus.Api/.env.example`), rồi sửa `ConnectionStrings:Default` trong `backend/FBus.Api/.env`.

### 2. Chạy

```bash
dotnet tool restore                     # lần đầu: cài dotnet-ef
docker compose up -d                    # (cách A) PostgreSQL
dotnet run --project backend/FBus.Api   # API: http://localhost:5080/swagger (tự áp migration mới)
cd frontend && npm install && npm run dev   # Web: http://localhost:5173
```

## Sau khi đọc xong

- Bấm **Watch → Participating and @mentions** trên repo để nhận email khi được tag.

## Dùng AI để code (Claude Code, Codex, Cursor, Copilot, Gemini…)

**Không cần đưa file nào cho AI** — mở repo là AI tự nạp [`AGENTS.md`](AGENTS.md) (mục lục: stack, lệnh, quy tắc, luồng làm việc). Bạn chỉ cần gõ: **`làm issue #8`**.

```text
Mở repo ──► AI TỰ nạp AGENTS.md (~1.100 từ)
               │
Bạn gõ: "làm issue #8"
               ▼  AI làm theo 6 bước trong AGENTS.md:
   1. gh issue view 8      → tiêu chí, BR-xx, endpoint, mã lỗi, phụ thuộc
   2. chỉ đọc ĐÚNG ĐOẠN spec issue nhắc tới (không đọc cả file 2.000 từ)
   3. CONVENTIONS §2 / §3 (quy tắc lớp); 07-TECH-STACK §2 nếu đụng phần khó
   4. docs/TREE.md         → tìm đúng file, làm theo mẫu tính năng có sẵn
   5. tạo nhánh, code, viết test, chạy lệnh CI
   6. cập nhật TREE, mở PR Draft, báo bạn
```

| AI | Tự đọc |
| :--- | :--- |
| Claude Code | `CLAUDE.md` (import `AGENTS.md`) |
| Codex, Cursor, Copilot, Gemini | `AGENTS.md` |

- **Cài 1 lần:** [GitHub CLI](https://cli.github.com) rồi chạy `gh auth login` — AI dùng nó để đọc issue và mở PR. Không có `gh` thì copy nội dung issue dán vào chat.
- **Bạn vẫn là người chịu trách nhiệm:** đọc lại code + test AI viết, rồi tự chuyển PR sang **Ready** (Ready = tự merge khi CI xanh).

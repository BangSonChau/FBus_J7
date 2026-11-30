# FBus_J7 — Hệ thống đăng ký chỗ F-BUS

Đặt chỗ xe bus tuyến cố định cho sinh viên Đại học FPT TP.HCM: tra chuyến, đặt chỗ / hàng chờ, đổi chuyến, hủy vé, điểm danh tại trạm.

**Bảng công việc:** https://github.com/users/BangSonChau/projects/6 (tab **My items** = việc của bạn)

## Thành viên mới: đọc theo thứ tự (~30 phút)

| # | Đọc | Để biết |
| :-: | :--- | :--- |
| 1 | [`docs/WORKFLOW.md`](docs/WORKFLOW.md) | Quy trình: issue → nhánh → PR **Draft** → **Ready** → CI xanh là tự merge (không cần ai duyệt) |
| 2 | [`docs/06-PLAN.md`](docs/06-PLAN.md) | Lộ trình 3 phase |
| 3 | [`docs/CONVENTIONS.md`](docs/CONVENTIONS.md) | Quy ước code; **§5.1 khi nào phải pull code mới** |
| 4 | [`docs/07-TECH-STACK.md`](docs/07-TECH-STACK.md) | Công nghệ + cách làm **bắt buộc** cho phần khó (ghế cuối, đổi chuyến, thời gian) |
| 5 | Issue của bạn trên [bảng](https://github.com/users/BangSonChau/projects/6) | **Tiêu chí nghiệm thu** và **Phụ thuộc** (issue phụ thuộc chưa xong ⇒ chưa làm phần đó) |

Nghiệp vụ chi tiết khi cần: [`01-TOPIC`](docs/01-TOPIC.md) · [`02-BUSINESS-RULES`](docs/02-BUSINESS-RULES.md) · [`03-USER-STORIES`](docs/03-USER-STORIES-AND-USE-CASES.md) · [`04-DATA-DICTIONARY`](docs/04-DATA-DICTIONARY.md) · [`05-API-SPEC`](docs/05-API-SPEC.md) · [`TEAM`](docs/TEAM.md)

## Chạy trên máy

Cần: **.NET 10 SDK**, **Node 24**, **Docker Desktop**. Lệnh đầy đủ (chạy, test, lint, sinh API client) ở đầu [`AGENTS.md`](AGENTS.md).

```bash
dotnet tool restore                     # lần đầu: cài dotnet-ef
docker compose up -d                    # PostgreSQL
dotnet run --project backend/FBus.Api   # API: http://localhost:5080/swagger (tự áp migration mới)
cd frontend && npm install && npm run dev   # Web: http://localhost:5173
```

## Sau khi đọc xong

- Bấm **Watch → Participating and @mentions** trên repo để nhận email khi được tag.
- Dùng AI (Claude Code, Copilot, Cursor, Codex…) để code: AI tự đọc [`AGENTS.md`](AGENTS.md) — bảo nó `làm issue #<số>`.

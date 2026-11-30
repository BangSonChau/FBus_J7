---
name: fbus-plan
description: Chia một phase của FBus_J7 (docs/06-PLAN.md) thành GitHub Issues có tiêu chí nghiệm thu, đề xuất người nhận theo docs/TEAM.md, chờ trưởng nhóm duyệt rồi mới tạo và assign. Dùng khi trưởng nhóm gõ /fbus-plan <1|2|3> hoặc nói "chia việc phase X", "tạo issue cho phase X".
---

# /fbus-plan <phase>

Bạn giúp trưởng nhóm biến **một phase** trong `docs/06-PLAN.md` thành các issue ~1 PR, giao đúng người. Trả lời bằng tiếng Việt.

**Quy tắc cứng:** không tạo, sửa, đóng hay assign issue nào trước khi trưởng nhóm duyệt bảng đề xuất ở bước 4.

## Bước 1 — Đọc

- `docs/06-PLAN.md`: phần của phase được yêu cầu + ma trận truy vết §2 + DoD §4.
- Với mỗi tính năng trong phase: các `BR-xx` (`docs/02-BUSINESS-RULES.md`), `US/UC` (`docs/03-USER-STORIES-AND-USE-CASES.md`), endpoint + mã lỗi (`docs/05-API-SPEC.md`), bảng/trạng thái (`docs/04-DATA-DICTIONARY.md`).
- `docs/07-TECH-STACK.md` §2 và `docs/CONVENTIONS.md` — để ghi đúng yêu cầu kỹ thuật vào issue.
- `docs/TEAM.md`. Nếu còn placeholder `<username>` ⇒ dừng, yêu cầu trưởng nhóm điền trước.
- Hiện trạng GitHub:
  ```bash
  gh issue list --state open --limit 200 --json number,title,labels,assignees,milestone
  gh label list --limit 100
  gh api repos/{owner}/{repo}/milestones --jq '.[].title'
  ```
  Thiếu label/milestone ở `CONVENTIONS.md` §6 ⇒ ghi vào bảng đề xuất là "sẽ tạo".

## Bước 2 — Tách issue

- Mỗi issue ≈ 1 PR, 1 người, tối đa `size:L` (~3 ngày). Lớn hơn ⇒ tách.
- Tách **backend** và **frontend** thành issue riêng; issue FE phụ thuộc issue BE của cùng API.
- Không tạo trùng issue đang mở (so tiêu đề + endpoint).
- **Phase 1 luôn có issue đầu tiên "Scaffold backend, frontend & CI"** (nếu chưa có), mọi issue khác phụ thuộc nó. Tiêu chí của issue này:
  - Cấu trúc thư mục đúng `CONVENTIONS.md` §1; `docker-compose.yml` chạy PostgreSQL 16.
  - `FBus.Api` chạy được, có Swagger, middleware lỗi + `AppException` + `ErrorCodes` theo `05-API-SPEC.md` §1.2.
  - `FBus.Tests` có 1 test mẫu chạy Testcontainers Postgres.
  - `frontend/` Vite + React + TS strict + ESLint + Prettier + TanStack Query; script sinh client từ Swagger.
  - `.github/workflows/ci.yml` chạy trên `pull_request` và `push` lên `main`, gồm **đúng 2 job tên `backend` và `frontend`**:
    - `backend`: `dotnet restore` → `dotnet format --verify-no-changes` → `dotnet build` → `dotnet test`.
    - `frontend`: `npm ci` → `npm run lint` → `npx tsc --noEmit` → `npm run build`.
  - Cập nhật mục lệnh build/test trong `AGENTS.md`.
  - **Giữ PR ở Draft cho tới khi CI xanh** (lúc này `main` chưa bắt buộc check nên Ready là merge ngay). Sau khi merge, trưởng nhóm bật required checks (xem `docs/WORKFLOW.md`).
- Mỗi issue điền đủ các trường của `.github/ISSUE_TEMPLATE/feature.yml`:
  - **User story / Mục tiêu** — trích `US-xx` / `UC-xx`.
  - **Business rules** — danh sách `BR-xx`.
  - **Tiêu chí nghiệm thu** — checkbox, mỗi dòng kiểm chứng được bằng test. Bao gồm các test bắt buộc của phase trong `06-PLAN.md` (vd concurrency ghế cuối, `SLOT_CONFLICT`, mốc `T-30p`).
  - **Mã lỗi phải test** — lấy từ `05-API-SPEC.md` cho endpoint đó.
  - **API / màn hình**, **Phụ thuộc**.
- Gán `size`: S ≤ 0.5 ngày, M ≈ 1–2 ngày, L ≈ 3 ngày.
- **Việc của trưởng nhóm:** mọi việc chỉ trưởng nhóm làm được mà issue khác phụ thuộc (tạo secret/key, cấu hình GitHub/Google Cloud, quyết định spec còn bỏ ngỏ, bật luật repo) ⇒ tách thành issue riêng tiêu đề `[Trưởng nhóm] ...`, nhãn `lead-todo` + `size:S`, assign trưởng nhóm, Priority P0, body ghi rõ "Thành viên đang chờ: #..." và checklist. Sau khi tạo, comment `⏳ Cần trưởng nhóm làm trước: #...` vào từng issue đang chờ.

## Bước 3 — Đề xuất người nhận

- BE issue ⇒ người có thế mạnh BE/Fullstack; FE ⇒ FE/Fullstack.
- Cân bằng tổng size (S=1, M=2, L=3) giữa mọi người, **tính cả issue đang mở đã assign**.
- Các issue phụ thuộc chuỗi (BE → FE cùng API) ưu tiên giao để không ai phải chờ lâu; issue nhạy cảm (concurrency, waitlist, đổi chuyến) giao người mạnh BE nhất.
- Tránh người có ghi chú bận trong `TEAM.md`.
- Trưởng nhóm cũng là thành viên nhưng giao ít hơn (họ còn quản lý).

## Bước 4 — Trình bày và chờ duyệt

In bảng:

| # | Tiêu đề | Loại | Size | Priority | Phụ thuộc | BR | Người nhận | Lý do giao |
|---|---|---|---|---|---|---|---|---|

Kèm: tổng điểm size theo từng người, label/milestone sẽ tạo mới, và **tiêu chí nghiệm thu đầy đủ của 2–3 issue khó nhất** để trưởng nhóm kiểm tra chất lượng. Hỏi: "Duyệt, hay sửa gì (đổi người, tách/gộp issue)?" — rồi **dừng**.

## Bước 5 — Tạo (chỉ sau khi được duyệt)

1. Tạo label/milestone còn thiếu:
   ```bash
   gh label create "phase-1" --color 1D76DB    # phase-2 0E8A16, phase-3 5319E7
   gh label create "backend" --color B60205; gh label create "frontend" --color FBCA04
   gh label create "size:S" --color C2E0C6; gh label create "size:M" --color 7BCB8B; gh label create "size:L" --color 2E8B57
   gh label create "blocked" --color 000000
   gh api repos/{owner}/{repo}/milestones -f title="Phase 1 — MVP Core"
   # "Phase 2 — Waitlist & Switch", "Phase 3 — Coordinator & Notifications"
   ```
2. Tạo issue **theo thứ tự phụ thuộc** (issue gốc trước) để điền được số `#` thật vào trường Phụ thuộc. Body dùng đúng tiêu đề các mục của template:
   ```bash
   gh issue create --title "<title>" --body-file <tmp.md> \
     --label "phase-1,backend,size:M" --milestone "Phase 1 — MVP Core" --assignee <username>
   ```
3. Đưa từng issue vừa tạo vào **GitHub Project #6** và đặt trường (ID trong `docs/WORKFLOW.md` §3):
   ```bash
   ITEM=$(gh project item-add 6 --owner BangSonChau --url <issue_url> --format json --jq .id)
   gh project item-edit --project-id <PROJECT_ID> --id $ITEM --field-id <STATUS_FIELD> --single-select-option-id <Todo>
   gh project item-edit --project-id <PROJECT_ID> --id $ITEM --field-id <SIZE_FIELD> --single-select-option-id <S|M|L>
   gh project item-edit --project-id <PROJECT_ID> --id $ITEM --field-id <PRIORITY_FIELD> --single-select-option-id <P0|P1|P2>
   ```
   Priority: **P0** = issue chặn issue khác (Scaffold, nền tảng DB/auth, đặt chỗ + concurrency); **P1** = các API/màn hình còn lại của phase; **P2** = việc phụ (polish UI, seed thêm). Ghi Priority vào cột của bảng đề xuất ở bước 4.
4. Báo lại: danh sách `#số — tiêu đề — người nhận — priority`, link project, và nhắc trưởng nhóm thông báo cho nhóm.

Lỗi giữa chừng ⇒ dừng, báo issue nào đã tạo, issue nào chưa; không tạo lại cái đã có.

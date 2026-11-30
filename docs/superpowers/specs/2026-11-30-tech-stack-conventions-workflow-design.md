# Thiết kế: Tech stack, Conventions & Quy trình chia việc — FBus_J7

- **Ngày:** 2026-11-30
- **Người quyết định:** Quản lý source code / phân việc (trưởng nhóm)
- **Trạng thái:** Đã duyệt hướng

## 1. Mục đích

Trưởng nhóm cần, trước khi giao việc code cho 5 thành viên:
1. Chốt tech stack.
2. Chốt quy ước (conventions) chung.
3. Thiết lập skill Claude Code + quy trình để **chia việc và theo dõi tiến độ**.

Bối cảnh: nhóm 5 người, tất cả quen React và .NET, không có ràng buộc công nghệ. Chỉ 2 người dùng Claude Code → skill tập trung cho việc chia việc của trưởng nhóm; người code bằng Claude được dẫn dắt qua `CLAUDE.md` + `CONVENTIONS.md`, không cần skill riêng. Repo: `github.com/BangSonChau/FBus_J7` (public).

### Mục tiêu
- Cả nhóm code theo một bộ quy ước, ít conflict khi làm song song.
- Trưởng nhóm biến `docs/06-PLAN.md` thành GitHub Issues có tiêu chí nghiệm thu, giao đúng người, với ít thao tác tay.
- Trưởng nhóm xem nhanh được tiến độ / chỗ kẹt.

### Không làm (non-goals)
- Dựng khung code (.NET solution, React app, CI workflow) — là **issue đầu tiên của Phase 1**, giao cho thành viên.
- Skill review PR (`/fbus-review`) — đã bỏ.
- Quy trình open-sdlc đầy đủ (PRD, merge bot, release verify, Containarium).
- Deploy production.

- Review code bắt buộc trước khi merge (đã chọn: CI xanh là merge).

### Anti-goals
- Skill tự tạo/assign issue mà trưởng nhóm chưa duyệt.
- Quy trình nặng đến mức 5 người tốn thời gian làm thủ tục hơn làm code.

## 2. Approaches đã cân nhắc

| | Hướng | Kết quả |
|---|---|---|
| Kiến trúc backend | **A. Vertical slice (theo tính năng)** / B. Clean Architecture 4 tầng / C. Microservices | **Chọn A** — chia việc theo tính năng khớp ma trận `06-PLAN.md`, ít conflict. B thêm 1 API phải sửa 4 project; C quá nặng. |
| Database | **PostgreSQL** / SQL Server | **Chọn PostgreSQL** — image nhẹ, chạy mọi máy kể cả Mac ARM, miễn phí. Cả hai đều xử lý được concurrency. |
| Quy trình | **Gọn (Issues + PR + skill riêng)** / open-sdlc đầy đủ | **Chọn Gọn** — open-sdlc quá nặng cho 5 người và phần deploy cần Containarium. |
| Merge | CI xanh + 1 approve / **Chỉ CI xanh** | **Chọn chỉ CI xanh** — nhanh nhất. Đánh đổi: chất lượng dựa hoàn toàn vào test, nên test concurrency/time-window là check bắt buộc. |

## 3. Tech stack (đã chốt)

| Lớp | Lựa chọn |
|---|---|
| Backend | ASP.NET Core Web API, .NET 8 LTS, EF Core (Npgsql) |
| Database | PostgreSQL (chạy local bằng `docker-compose.yml`) |
| Background jobs | `BackgroundService` có sẵn của .NET (3 worker theo `06-PLAN.md` §3) |
| Test backend | xUnit + Testcontainers (Postgres thật — bắt buộc cho test concurrency) |
| Frontend | React + TypeScript + Vite, web responsive (dùng được trên điện thoại) |
| Frontend data | TanStack Query; API client sinh từ OpenAPI/Swagger của backend |
| Lint/format | `dotnet format` + `.editorconfig`; ESLint + Prettier |
| Hosting code | GitHub (Issues, PR, Actions) |

**Kỹ thuật cốt lõi đã chốt cho concurrency** (ghi vào tech-stack doc để người code không tự chế):
- Trừ ghế bằng 1 câu `UPDATE trips SET available_seats = available_seats - 1 WHERE id = @id AND available_seats > 0`; 0 dòng bị ảnh hưởng ⇒ hết ghế ⇒ waitlist hoặc `409 TRIP_FULL`.
- `BR-09` bằng unique partial index trên `bookings (student_id, service_date, slot_key, direction) WHERE status IN (<các trạng thái active>)`.

## 4. Sản phẩm cần tạo

### 4.1. Tài liệu
- `docs/07-TECH-STACK.md` — nội dung §3 + lý do.
- `docs/CONVENTIONS.md`:
  - **Cấu trúc repo:** `backend/` (`FBus.Api`, `FBus.Tests`), `frontend/`, `docs/`, `docker-compose.yml`.
  - **Backend:** `Features/<TênTínhNăng>/` chứa endpoint, DTO request/response, handler, validator; `Infrastructure/` (DbContext, migrations); `BackgroundJobs/`. Lỗi nghiệp vụ ném `AppException(code)`, 1 middleware map sang envelope của `05-API-SPEC.md`; mã lỗi chỉ dùng mã trong bảng §1.2 (thêm mã mới phải sửa spec). Thời gian lưu UTC `timestamptz`. Conflict migration ⇒ rebase rồi tạo lại migration.
  - **Frontend:** TS strict; `src/features/<tính-năng>/`; không viết tay kiểu dữ liệu API.
  - **Git:** `main` bảo vệ (chỉ qua PR, CI xanh là tự merge, squash; xem §4.4); PR chưa xong mở ở dạng **Draft** để không bị merge sớm; branch `feat/<issue#>-mo-ta`, `fix/<issue#>-mo-ta`; Conventional Commits; PR ghi `Closes #<issue>` và các `BR-xx` liên quan.
  - **Ngôn ngữ:** code/commit/PR tiếng Anh; text UI tiếng Việt.
- `docs/TEAM.md` — bảng 5 thành viên: tên, GitHub username, thế mạnh (FE/BE/Fullstack), dùng Claude Code hay không. Trưởng nhóm tự điền; tạo sẵn khung với placeholder.
- Cập nhật `CLAUDE.md`: bỏ đoạn "chưa có stack", trỏ tới 3 file trên, ghi lệnh build/test sẽ bổ sung khi có khung code.

### 4.2. GitHub
- `.github/ISSUE_TEMPLATE/feature.yml` — User story, BR liên quan, tiêu chí nghiệm thu (checklist), mã lỗi phải test, phụ thuộc.
- `.github/pull_request_template.md` — Closes #, BR liên quan, checklist (test, mã lỗi đúng spec, migration).
- Labels: `phase-1`, `phase-2`, `phase-3`, `backend`, `frontend`, `size:S`, `size:M`, `size:L`, `blocked`.
- Milestones: `Phase 1 — MVP Core`, `Phase 2 — Waitlist & Switch`, `Phase 3 — Coordinator & Notifications`.
- Labels + milestones tạo bằng `gh` — **hỏi trưởng nhóm trước khi chạy** (thao tác ra bên ngoài).

### 4.3. Skill (`.claude/skills/`, commit vào repo)

**`/fbus-plan <phase>`** — biến một phase thành issue đã giao.
1. Đọc `06-PLAN.md` (phase + ma trận), `02-BUSINESS-RULES.md`, `03-...`, `05-API-SPEC.md`, `TEAM.md`, và issue đang mở trên GitHub (tránh trùng, tính tải hiện tại mỗi người).
2. Tách phase thành issue nhỏ (mỗi issue ~1 PR, tách BE/FE khi hợp lý). Mỗi issue: tiêu chí nghiệm thu từ BR/UC, mã lỗi phải test, `size`, phụ thuộc (issue nào làm trước). Phase 1 luôn có issue "Scaffold backend/frontend/CI" đứng đầu.
3. Đề xuất người nhận dựa trên thế mạnh trong `TEAM.md` và tải hiện tại; cân bằng tổng size.
4. **In bảng đề xuất, chờ trưởng nhóm duyệt/sửa** — rồi mới tạo issue, gán label/milestone/assignee bằng `gh`.

**`/fbus-status`** — báo cáo tiến độ, chỉ đọc.
- Theo người: issue đang làm, PR đang mở.
- Chỗ kẹt: PR chờ review > 2 ngày, issue assign > 3 ngày chưa có branch/PR, issue `blocked`, CI đỏ trên PR.
- Theo phase: % issue đóng trên milestone.
- Kết thúc bằng 1–3 việc trưởng nhóm nên làm ngay.

### 4.4. CI & Tự động merge

**CI — `.github/workflows/ci.yml`** (tạo trong issue Scaffold của Phase 1, vì cần có project để build). Chạy trên mọi PR và push lên `main`, 2 job song song:
- `backend`: `dotnet restore` → `dotnet format --verify-no-changes` → `dotnet build` → `dotnet test` (gồm test Testcontainers; runner `ubuntu-latest` có sẵn Docker).
- `frontend`: `npm ci` → `npm run lint` → `tsc --noEmit` → `npm run build`.

**Tự động merge:**
- Repo settings: bật *Allow auto-merge*, *Allow squash merging* (tắt merge commit / rebase), *Automatically delete head branches*.
- Branch protection `main`: bắt buộc PR, **0 approve**, bắt buộc check `backend` và `frontend` xanh, chặn force-push/xóa. Không bật "branch phải up-to-date" (tránh phải rebase liên tục); CI chạy lại trên `main` sau mỗi merge để bắt lỗi do 2 PR ghép nhau.
- `.github/workflows/auto-merge.yml`: khi PR được mở / chuyển từ Draft sang Ready, chạy `gh pr merge --auto --squash` → không ai phải bấm tay. PR Draft bị bỏ qua.
- Thứ tự áp dụng: settings + auto-merge workflow làm ngay; "required checks" bật **sau khi** issue Scaffold merge (trước đó chưa có check nào để yêu cầu). Thao tác settings bằng `gh api` — **hỏi trưởng nhóm trước khi chạy**.
- *Phát hiện khi triển khai:* merge do `GITHUB_TOKEN` thực hiện không kích hoạt CI trên `main`. Workflow ưu tiên secret `AUTOMERGE_TOKEN` (PAT) nếu có; hướng dẫn tạo trong `docs/WORKFLOW.md` §2.
- `/fbus-status` báo thêm: `main` đang CI đỏ (ưu tiên số 1 — mọi người dừng merge cho tới khi sửa).

## 5. Để lại cho người triển khai
- Nội dung chi tiết từng câu trong tài liệu, cách chia nhỏ issue cụ thể (skill tự làm theo phase).
- Ngưỡng "kẹt" (2/3 ngày) là mặc định, có thể chỉnh trong skill.
- Ánh xạ trạng thái active cho unique index lấy từ `04-DATA-DICTIONARY.md` §3.2.

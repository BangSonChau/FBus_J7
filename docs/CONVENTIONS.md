# CONVENTIONS — Quy ước làm việc (`FBus_J7`)

> Áp dụng cho cả 5 thành viên và cho Claude Code. Muốn đổi quy ước: mở PR sửa file này.

## 1. Cấu trúc repo

```text
backend/
  FBus.Api/
    Features/<TinhNang>/     # Auth, Stops, Trips, Bookings, Coordinator, Notifications, Violations
      Controllers/           #   XxxController.cs   — lớp 1
      Services/              #   XxxService.cs      — lớp 2
      Repositories/          #   XxxRepository.cs   — lớp 3
      Dtos/                  #   XxxRequest.cs / XxxResponse.cs
    BackgroundJobs/          # OfferExpiryWorker, TripLockWorker, PickupReminderWorker
    Infrastructure/          # AppDbContext, Entities/, Configurations/ (cấu hình EF), Migrations/
    Common/                  # AppException, ErrorCodes, envelope response, middleware lỗi
  FBus.Tests/
    Features/<TinhNang>/     # test đặt cùng tên tính năng
frontend/
  src/
    app/                     # App.tsx, providers.tsx (React Query, router, auth), router.tsx
    api/                     # client.ts + schema.d.ts sinh từ OpenAPI — không sửa tay schema
    features/<tinh-nang>/    # auth, trips, bookings, stops, coordinator, notifications, violations
      pages/                 #   XxxPage.tsx        — lớp 1: trang gắn route
      components/            #   Xxx.tsx            — component chỉ tính năng này dùng
      hooks/                 #   useXxx.ts          — lớp 2: TanStack Query (useQuery/useMutation)
      services/              #   xxx.service.ts     — lớp 3: gọi API qua src/api/client
      types.ts               #   kiểu chỉ dùng ở UI (kiểu dữ liệu API lấy từ schema.d.ts)
      schemas.ts             #   zod schema cho form (khi có form)
      store.ts               #   state toàn cục của tính năng (khi thật sự cần, vd auth)
    shared/
      components/            # Button, Modal… dùng ≥ 2 tính năng
      layouts/               # StudentLayout, AdminLayout, CoordinatorLayout
      guards/                # ProtectedRoute (kiểm tra role), GuestRoute
      pages/                 # NotFoundPage
      errorMessages.ts       # map error.code → câu tiếng Việt
docs/
docker-compose.yml           # PostgreSQL cho local
```

## 2. Backend (.NET)

- **Chia theo tính năng, mỗi tính năng 3 lớp:** mọi thứ của một tính năng nằm trong `Features/<TinhNang>/`, chia **Controller → Service → Repository** (thư mục ở §1). Gọi một chiều, không nhảy lớp:
  - **Controller**: nhận request, khai báo route + role, gọi Service, trả `ApiResponse.Ok(...)`. Không chứa logic, không dùng `AppDbContext`.
  - **Service**: toàn bộ logic nghiệp vụ (BR-xx, mốc thời gian qua `TimeProvider`), ném `AppException`, mở transaction khi một thao tác ghi nhiều bảng. Không dùng `AppDbContext` trực tiếp — gọi Repository.
  - **Repository**: chỉ truy cập DB qua `AppDbContext` (query, insert, câu UPDATE có điều kiện ở `07-TECH-STACK.md` §2). Không chứa logic nghiệp vụ, không ném lỗi HTTP.
  - Class cụ thể, **không viết interface** (`IXxxService`) trừ khi test thật sự cần thay thế (test chạy với Postgres thật).
  - Đăng ký DI trong `Program.cs`, mỗi tính năng 1 dòng/class ở khu `// Features`: `builder.Services.AddScoped<BookingService>();`. Conflict ở khu này ⇒ giữ cả hai dòng.
  - Entity (`Trip`, `Booking`, …) dùng chung nhiều tính năng ⇒ đặt ở `Infrastructure/Entities/`. Repository của tính năng nào chỉ phục vụ tính năng đó; code chỉ chuyển sang `Common/` khi **≥ 2 tính năng** thật sự dùng.
- **Đặt tên:** chuẩn C# (`PascalCase` cho type/method/property, `_camelCase` cho field private, `camelCase` cho biến). JSON trả ra `camelCase`. Bảng/cột DB `snake_case` (theo `04-DATA-DICTIONARY.md`).
- **Route:** đúng như `05-API-SPEC.md`, prefix `/api/v1`. Không tự thêm endpoint ngoài spec — cần thêm thì sửa spec trong cùng PR.
- **Lỗi:**
  - Lỗi nghiệp vụ: `throw new AppException(ErrorCodes.TripFull)`; một middleware duy nhất map sang envelope `{ success: false, error: { code, message, details } }`.
  - Chỉ dùng mã lỗi trong bảng `05-API-SPEC.md` §1.2. Mã mới ⇒ sửa spec trong cùng PR.
  - Không trả exception/stack trace ra client.
- **Phần khó** (ghế cuối, BR-09, đổi chuyến, thời gian, jobs): làm đúng theo [`07-TECH-STACK.md`](07-TECH-STACK.md) §2.
- **Migration EF — cách đồng bộ DB cho cả nhóm:** mỗi người một DB riêng trên máy (`docker compose up -d`); thứ được chia sẻ là **file migration trong Git** (`backend/FBus.Api/Infrastructure/Migrations/`).
  - Lần đầu sau khi clone: `dotnet tool restore` (cài đúng bản `dotnet ef` theo `dotnet-tools.json`).
  - Đổi schema (thêm/sửa entity, cấu hình) ⇒ tạo migration, commit cùng code:
    `dotnet ef migrations add 20261201_MoTaNgan --project backend/FBus.Api --output-dir Infrastructure/Migrations`
  - Người khác: `git pull` rồi chạy API ⇒ ở Development migration **tự áp** vào DB của mình (hoặc `dotnet ef database update --project backend/FBus.Api`).
  - DB local hỏng / muốn làm lại từ đầu: `docker compose down -v && docker compose up -d`.
  - Conflict migration (thường ở `AppDbContextModelSnapshot.cs`) ⇒ xóa migration của mình (`dotnet ef migrations remove --project backend/FBus.Api`), merge `main`, tạo lại. Không sửa tay file migration đã merge.
  - Phase 1: mọi bảng tạo trong issue schema (#4); issue khác không đổi schema — cần đổi thì báo trưởng nhóm để tránh 2 migration cùng lúc.
- **Phân quyền:** mỗi endpoint khai báo role rõ ràng (`STUDENT` / `COORDINATOR` / `ADMIN`); sai role ⇒ `403 FORBIDDEN_ROLE`.

## 3. Frontend (React)

- **Chia theo tính năng, mỗi tính năng 3 lớp** (thư mục ở §1), gọi một chiều **Page/Component → Hook → Service → `src/api/client`**:
  - **Page / Component**: chỉ hiển thị + bắt sự kiện; lấy dữ liệu qua hook. Không gọi service hay `api` trực tiếp.
  - **Hook** (`hooks/useXxx.ts`): bọc service bằng `useQuery` / `useMutation`, đặt `queryKey`, invalidate sau khi ghi. Không gọi `api` trực tiếp.
  - **Service** (`services/xxx.service.ts`): object hàm thuần gọi `api.GET/POST…` từ `src/api/client.ts`, trả `data` từ envelope, lỗi thì `throw` để hook nhận. Không dùng React.
  - Tính năng này **không import** từ bên trong tính năng khác; cần dùng chung ⇒ chuyển vào `src/shared/` (khi **≥ 2 tính năng** dùng).
  - Route khai báo tập trung ở `src/app/router.tsx`, trang admin đặt trong tính năng tương ứng với tiền tố `Admin` (vd `features/stops/pages/AdminStopsPage.tsx`).
- TypeScript `strict`. Không dùng `any` (trừ khi có comment giải thích).
- Đặt tên: component/page `PascalCase.tsx`; hook `useXxx.ts`; service `xxx.service.ts`; thư mục tính năng `kebab-case`.
- Không viết tay kiểu dữ liệu API (lấy từ `src/api/schema.d.ts`, chạy `npm run gen:api` khi backend đổi), không dùng `fetch`/axios riêng.
- Thêm thư viện (router, zustand, zod, react-hook-form, UI kit…) **trong issue cần tới nó**, không cài trước.
- Hiển thị lỗi theo `error.code` (map sang câu tiếng Việt), không hiển thị `error.message` thô.
- Text giao diện: **tiếng Việt**.

## 4. Test

- **Backend:** xUnit. Test chạm DB dùng **Testcontainers Postgres** (không dùng EF InMemory/SQLite — chúng không mô phỏng được khóa dòng/partial index).
- Mỗi issue nghiệp vụ phải có test cho **mọi tiêu chí nghiệm thu và mọi mã lỗi** ghi trong issue.
- Bắt buộc có (theo `06-PLAN.md`):
  - Concurrency ghế cuối: 2–10 request song song ⇒ đúng 1 `CONFIRMED`.
  - Mốc thời gian (`T-30p`, `T-15p`, TTL 5p): test bằng `FakeTimeProvider`, không `Thread.Sleep`.
- Tên test: `Method_Scenario_ExpectedResult` (vd `Book_LastSeatConcurrent_OnlyOneConfirmed`).
- **Frontend:** lint + typecheck + build phải qua; test UI không bắt buộc ở giai đoạn này.

## 5. Git, PR & Merge

- **Không push thẳng lên `main`.** Mọi thay đổi qua PR.
- **Branch:** `feat/<issue#>-mo-ta-ngan`, `fix/<issue#>-...`, `docs/...`, `chore/...` (vd `feat/12-book-trip`).
- **Commit:** [Conventional Commits](https://www.conventionalcommits.org/) tiếng Anh: `feat: add booking endpoint`, `fix: ...`, `test: ...`, `docs: ...`, `chore: ...`.
- **PR:**
  - Một PR = một issue. Mô tả ghi `Closes #<issue>` và các `BR-xx` liên quan (template có sẵn).
  - **Chưa xong ⇒ mở dạng Draft.** PR Draft không bị merge.
  - Chuyển sang **Ready for review** = tuyên bố đã xong: workflow sẽ bật auto-merge, **CI xanh là tự squash merge, không cần ai duyệt**.
  - Vì không có người duyệt, người mở PR tự chịu trách nhiệm test đủ tiêu chí nghiệm thu.
- **`main` CI đỏ** ⇒ ưu tiên số 1: người có PR vừa merge sửa ngay; mọi người khác ngừng chuyển PR sang Ready cho tới khi xanh.
- Branch tự xóa sau khi merge.
- **Thêm / xóa / đổi tên file** ⇒ trước khi push chạy ở gốc repo: `git add -A && node scripts/tree.mjs` rồi commit `docs/TREE.md` (cây thư mục tự sinh — CI báo lỗi nếu cũ). Không sửa tay file này; conflict ở file này ⇒ chạy lại script.

### 5.1. Khi nào phải lấy code mới từ `main`

Chỉ 3 thời điểm dưới đây — ngoài ra **không cần pull liên tục** (repo không bắt nhánh phải luôn mới nhất).

1. **Trước khi bắt đầu issue mới** — luôn tạo nhánh từ `main` mới nhất:
   ```bash
   git checkout main
   git pull
   git checkout -b feat/<số-issue>-mo-ta
   ```
2. **Khi issue mình đang chờ (mục "Phụ thuộc") đã xong** — thẻ của nó sang cột **Done** trên [Project #6](https://github.com/users/BangSonChau/projects/6). Đang ở nhánh của mình, chạy:
   ```bash
   git fetch
   git merge origin/main
   ```
3. **Khi trang PR báo "This branch has conflicts"** — chạy 2 lệnh ở bước 2, sửa chỗ xung đột, chạy lại test, commit và push. PR bị conflict không tự merge được.

- Dùng `merge`, **không** `rebase` + force-push (nhánh đã push có thể đang được người khác xem; `main` cấm force-push).
- Conflict ở file migration EF ⇒ xóa migration của mình, merge, tạo lại migration (xem §2).
- **Xong một issue mà người khác đang chờ** ⇒ comment vào issue của họ và tag họ, vd `@thanhthaobn #4 đã merge, pull main nhé`.
- Mỗi người bấm **Watch → Participating and @mentions** trên repo để nhận email khi được tag.

## 6. Issue & phân việc

- Issue do trưởng nhóm tạo qua skill `/fbus-plan` (template `.github/ISSUE_TEMPLATE/feature.yml`).
- Nhãn: `phase-1|2|3`, `backend` / `frontend`, `size:S|M|L`, `blocked`, `lead-todo` (việc trưởng nhóm phải làm mà thành viên đang chờ — tiêu đề bắt đầu bằng `[Trưởng nhóm]`). Milestone = phase.
- Nhận việc: chỉ làm issue đã được assign cho mình. Bị kẹt ⇒ gắn `blocked` + comment lý do.
- Danh sách thành viên & thế mạnh: [`TEAM.md`](TEAM.md).

## 7. Ngôn ngữ

| Nội dung | Ngôn ngữ |
| :--- | :--- |
| Code, tên biến, commit, tiêu đề PR | Tiếng Anh |
| Text giao diện, thông báo cho người dùng | Tiếng Việt |
| Tài liệu `docs/`, mô tả issue | Tiếng Việt (giữ nguyên mã `BR-xx`, enum, mã lỗi) |

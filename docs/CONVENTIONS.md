# CONVENTIONS — Quy ước làm việc (`FBus_J7`)

> Áp dụng cho cả 5 thành viên và cho Claude Code. Muốn đổi quy ước: mở PR sửa file này.

## 1. Cấu trúc code

> Cây **mẫu** — lấy tính năng **Bookings** (đặt chỗ) làm ví dụ; tính năng khác (Auth, Stops, Trips, Coordinator, Notifications, Violations) làm y hệt. Cây file **thật** hiện tại: [`TREE.md`](TREE.md).

### 1.1. Một request đi qua những lớp nào

```mermaid
flowchart LR
    subgraph FE["frontend/src/features/bookings"]
        P["pages/<br/>BookingPage.tsx"] --> H["hooks/<br/>useCreateBooking.ts"] --> S["services/<br/>booking.service.ts"]
    end
    S --> C["src/api/client.ts"]
    C -- "HTTP /api/v1/..." --> CT
    subgraph BE["backend/FBus.Api/Features/Bookings"]
        CT["Controllers/<br/>BookingsController"] --> SV["Services/<br/>BookingService"] --> RP["Repositories/<br/>BookingRepository"]
    end
    RP --> DB[("PostgreSQL<br/>qua AppDbContext")]
```

Mũi tên chỉ đi **một chiều**, không nhảy lớp (Page không gọi Service; Controller không đụng DB).

### 1.2. Backend

```text
backend/
├── FBus.Api/
│   ├── Features/                      ← MỖI TÍNH NĂNG MỘT THƯ MỤC
│   │   └── Bookings/                  ← ví dụ: issue #9, #10
│   │       ├── Controllers/
│   │       │   └── BookingsController.cs      lớp 1: route + role, gọi Service, trả ApiResponse.Ok(...)
│   │       ├── Services/
│   │       │   └── BookingService.cs          lớp 2: logic nghiệp vụ (BR-xx, mốc giờ), ném AppException
│   │       ├── Repositories/
│   │       │   └── BookingRepository.cs       lớp 3: chỉ truy cập DB qua AppDbContext
│   │       └── Dtos/
│   │           ├── CreateBookingRequest.cs    dữ liệu vào
│   │           └── BookingResponse.cs         dữ liệu ra
│   ├── Infrastructure/                ← DÙNG CHUNG: database
│   │   ├── AppDbContext.cs
│   │   ├── Entities/                  Trip.cs, Booking.cs, User.cs, Stop.cs … (bảng)
│   │   ├── Configurations/            TripConfiguration.cs … (cột, index, ràng buộc)
│   │   └── Migrations/                sinh bằng dotnet ef — không sửa tay
│   ├── Common/                        ← DÙNG CHUNG: ErrorCodes, AppException, envelope, middleware lỗi
│   ├── BackgroundJobs/                TripLockWorker, PickupReminderWorker (Phase 2–3)
│   ├── Program.cs                     đăng ký DI ở khu "// Features"
│   └── .env                           cấu hình riêng máy bạn (mẫu: .env.example, không commit)
└── FBus.Tests/
    ├── Features/
    │   └── Bookings/
    │       └── BookingServiceTests.cs test cùng tên tính năng, chạy Postgres thật
    └── Infrastructure/
        └── PostgresFixture.cs         container Postgres dùng chung cho test
```

### 1.3. Frontend

```text
frontend/src/
├── features/                          ← MỖI TÍNH NĂNG MỘT THƯ MỤC
│   └── bookings/                      ← ví dụ: issue #12, #13
│       ├── pages/
│       │   └── MyTicketsPage.tsx          lớp 1: trang gắn route — chỉ hiển thị, lấy dữ liệu qua hook
│       ├── components/
│       │   └── TicketCard.tsx             component chỉ tính năng này dùng
│       ├── hooks/
│       │   ├── useMyBookings.ts           lớp 2: useQuery (đọc)
│       │   └── useCreateBooking.ts        lớp 2: useMutation (ghi) + invalidate
│       ├── services/
│       │   └── booking.service.ts         lớp 3: gọi api.GET/POST…, trả data, lỗi thì throw
│       ├── types.ts                       kiểu chỉ dùng ở UI (kiểu API lấy từ schema.d.ts)
│       ├── schemas.ts                     zod schema cho form (khi có form)
│       └── store.ts                       state toàn cục (khi thật sự cần, vd auth)
├── shared/                            ← DÙNG CHUNG (≥ 2 tính năng)
│   ├── components/
│   │   └── ui/                        shadcn/ui: Button, Input, Card, Table, Dialog … (sinh bằng CLI)
│   ├── lib/utils.ts                   cn() — gộp class Tailwind
│   ├── layouts/                       StudentLayout, AdminLayout, CoordinatorLayout
│   ├── guards/                        ProtectedRoute (kiểm tra role), GuestRoute
│   ├── pages/                         NotFoundPage
│   └── errorMessages.ts               error.code → câu tiếng Việt
├── api/
│   ├── client.ts                      client gọi API duy nhất
│   └── schema.d.ts                    sinh bằng npm run gen:api — không sửa tay
├── app/
│   ├── App.tsx
│   ├── providers.tsx                  React Query, router, auth
│   └── router.tsx                     khai báo mọi route
└── main.tsx
```

### 1.4. Thêm một tính năng mới = tạo đúng các file này

| Bước | Backend (`Features/Stops/`) | Frontend (`features/stops/`) |
| :-: | :--- | :--- |
| 1 | `Dtos/CreateStopRequest.cs`, `StopResponse.cs` | `services/stop.service.ts` |
| 2 | `Repositories/StopRepository.cs` | `hooks/useStops.ts`, `useCreateStop.ts` |
| 3 | `Services/StopService.cs` | `components/…`, `pages/AdminStopsPage.tsx` |
| 4 | `Controllers/StopsController.cs` + 2 dòng DI trong `Program.cs` | thêm route vào `app/router.tsx` |
| 5 | Test: `FBus.Tests/Features/Stops/…` | `npm run gen:api` nếu backend đổi API |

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
    `dotnet ef migrations add TenMoTaNgan --project backend/FBus.Api --output-dir Infrastructure/Migrations` (EF tự thêm thời gian vào tên file, đừng ghi ngày)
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
- **Giao diện: Tailwind CSS v4 + shadcn/ui** (preset Nova, icon `lucide-react`). Import bằng alias `@/` (= `src/`):
  - Dùng component có sẵn trong `src/shared/components/ui/` (`import { Button } from '@/shared/components/ui/button'`). Thiếu component ⇒ `npx shadcn@latest add <tên>` (tự vào đúng thư mục theo `components.json`), commit cùng PR.
  - Style bằng class Tailwind; gộp class có điều kiện bằng `cn()` từ `@/shared/lib/utils`. Không viết file `.css` riêng, không `style={{…}}` (trừ giá trị tính động).
  - Màu, bo góc, font lấy từ biến theme trong `src/index.css` (`bg-primary`, `text-muted-foreground`…), không ghi mã màu cứng.
  - File trong `ui/` là code sinh ra: chỉ sửa khi cần đổi giao diện chung cho cả app; biến thể riêng của một tính năng ⇒ bọc lại trong `features/<x>/components/`.
- Thêm thư viện khác (router, zustand, zod, react-hook-form…) **trong issue cần tới nó**, không cài trước.
- Hiển thị lỗi theo `error.code` (map sang câu tiếng Việt), không hiển thị `error.message` thô.
- Text giao diện: **tiếng Việt**.

## 4. Test

- **Backend:** xUnit. Test chạm DB dùng **Testcontainers Postgres** (không dùng EF InMemory/SQLite — chúng không mô phỏng được khóa dòng/partial index).
- Mỗi issue nghiệp vụ phải có test cho **mọi tiêu chí nghiệm thu và mọi mã lỗi** ghi trong issue.
- Bắt buộc có (theo `06-PLAN.md`):
  - Concurrency ghế cuối: 2–10 request song song ⇒ đúng 1 `CONFIRMED`.
  - Mốc thời gian (đặt trước tối đa 30 ngày, chốt danh sách & khóa hủy `T - 12 giờ`, nhắc đón `T - 45 phút`): test bằng `FakeTimeProvider`, không `Thread.Sleep`.
- Tên test: `Method_Scenario_ExpectedResult` (vd `Book_LastSeatConcurrent_OnlyOneConfirmed`).
- **Frontend:** lint + typecheck + build + **E2E Playwright** (`npm run test:e2e`, lần đầu `npx playwright install chromium`) phải qua. Mỗi màn hình mới có ít nhất 1 test trong `frontend/e2e/<tính-năng>.spec.ts` cho từng tiêu chí nghiệm thu nhìn thấy được; API backend giả lập bằng `mockApi`/`loginAs` trong `e2e/fixtures.ts` (không gọi backend thật). Test chạy ở cả cỡ desktop và điện thoại.

## 5. Git, PR & Merge

- **Không push thẳng lên `main`.** Mọi thay đổi qua PR.
- **Branch:** `feat/<issue#>-mo-ta-ngan`, `fix/<issue#>-...`, `docs/...`, `chore/...` (vd `feat/12-book-trip`).
- **Commit:** [Conventional Commits](https://www.conventionalcommits.org/) tiếng Anh: `feat: add booking endpoint`, `fix: ...`, `test: ...`, `docs: ...`, `chore: ...`.
- **PR:**
  - Một PR = một issue. Mô tả ghi `Closes #<issue>` và các `BR-xx` liên quan (template có sẵn).
  - Chỉ commit/push thì issue **không đổi gì**. Issue gắn với PR và **tự đóng khi PR merge** nhờ `Closes #N` (hoặc `Fixes`/`Resolves`) **trong mô tả PR** — quên dòng này ⇒ merge xong issue vẫn mở.
  - PR chỉ làm **một phần** issue, hoặc chỉ sửa tài liệu liên quan ⇒ ghi `Related #N` (không đóng issue); chỉ ghi `Closes` khi PR làm xong trọn tiêu chí nghiệm thu.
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

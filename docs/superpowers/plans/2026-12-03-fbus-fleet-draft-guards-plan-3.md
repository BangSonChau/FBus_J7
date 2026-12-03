# FBus_J7 — Plan 3: Đội xe, Bản nháp (DRAFT) & Bảo vệ Tác động Người dùng

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.
>
> **Plan này thay thế plan 2** (`2026-12-03-fbus-fleet-draft-guards-consolidated-plan.md`). Giữ nguyên thiết kế của plan 2, nhưng đã chốt các quyết định mở (mục "Quyết định đã chốt") và vá các lỗ hổng tìm thấy khi đối chiếu với code + docs đã merge ở PR #108.

**Goal:** Hoàn thiện vòng đời an toàn cho Trạm (`Stop`), Đội xe (`Vehicle`, gồm xe dự phòng dùng chung) và Chuyến (`DRAFT → OPEN → LOCKED → BOARDING`): Admin kiểm tra bản nháp trước khi công bố, không trùng xe theo `(serviceDate, slotKey, direction)`, biển số/màu xe nổi bật, và mọi thao tác sửa/tắt không làm Sinh viên lỡ xe hay dính `NO_SHOW` oan.

**Architecture:** Vertical-slice 3 lớp (`Controller → Service → Repository`) trên .NET 10 + EF Core 10 + PostgreSQL 18 (partial unique index `ux_trips_active_slot_vehicle`, `FOR UPDATE`, `TimeProvider`); frontend `Page/Component → Hook → Service → src/api/client` (strict TS, type từ `schema.d.ts`). Mỗi Task bên dưới = 1 GitHub issue = 1 nhánh `feat/<issue#>-...` = 1 Draft PR (Task 1 là docs-only → PR body dùng `Related #N`).

**Tech Stack:** .NET 10, EF Core 10 + Npgsql, xUnit + Testcontainers + `FakeTimeProvider`, React 19 + TypeScript + Vite + Tailwind v4 + shadcn/ui + TanStack Query + Playwright.

**Spec:** `docs/product/vehicles-fleet-management.md`, `docs/architecture/vehicles-fleet-design.md`, `docs/02-BUSINESS-RULES.md` (`BR-04`, `BR-14`, `BR-18`, `BR-23`), `docs/04-DATA-DICTIONARY.md`, `docs/05-API-SPEC.md` (§1.2, §6.1–6.3), `docs/08-MAIN-FEATURES.md`. Task 1 cập nhật các file này theo plan 3 — **đọc bản sau Task 1, không đọc bản #108**.

---

## Quyết định đã chốt (nguồn: plan 2 + ghi chú của Xuân Nhi + rà soát code)

| # | Quyết định | Lý do |
|---|---|---|
| D1 | **Từ ngữ UI:** `DRAFT` = "Bản nháp"; nút tạo: **"Lưu nháp"** (mặc định) và **"Công bố ngay"** (`publishNow = true`); `DRAFT → OPEN` = **"Công bố"**; hàng loạt = **"Công bố tất cả bản nháp"**. Không dùng "bán", "publish" trong chuỗi hiển thị/docs. Identifier giữ tiếng Anh: `publishNow`, `/publish`, `/publish-day`. | Hệ thống không có thanh toán nên "bán" sai nghĩa. "Mở đăng ký" đã là tên cả F-15 (tạo chuyến) nên dùng cho nút sẽ gây nhập nhằng. |
| D2 | **Đổi giờ ở `LOCKED`:** chỉ dời **trễ hơn**, chuyến **vẫn `LOCKED`** (không mở lại `OPEN`, không bật lại nút Hủy vé, không nhận đặt vé mới). Rủi ro "giờ mới xa hơn nhưng vé vẫn không hủy được" được chấp nhận và ghi vào docs; giảm thiểu bằng: giờ mới bị giới hạn trong cửa sổ `TripSlotSchedule` của slot đó, thông báo `TRIP_RESCHEDULED` nêu rõ "danh sách đã chốt, không hủy vé được", và Admin luôn có thể **hủy chuyến** (không tính lỗi SV). | Nhất quán với ý Nhi (chuyến `LOCKED` không mở lại) và comment sẵn có trong `TripService` ("Không tự mở lại chuyến đã LOCKED"). |
| D3 | **Đổi xe khi `LOCKED`/`BOARDING`:** cập nhật `capacity`, `availableSeats = newCapacity - bookedSeats`; **không** đẩy `WAITLISTED`, **không** mở đặt chỗ. Chỉ `OPEN` và `now < T - 12h` mới đẩy hàng chờ (`BR-14`). Điều kiện ghế thống nhất cho mọi trạng thái: `newVehicle.capacity >= bookedSeats`, với `bookedSeats = trip.capacity - trip.availableSeats` (bỏ biến thể `confirmedCount` của plan 2). | Ý 2 của Nhi. `TripLockWorker` đã `EXPIRED` hết `WAITLISTED` ở `T - 12h`, và `BookingService` chỉ nhận vé khi trip `OPEN`. |
| D4 | **`DRAFT` vô hình với người ngoài Admin:** search/chi tiết chuyến loại `DRAFT` (non-admin truyền `includeDraft=true` bị bỏ qua); đặt vé / chuyển chuyến trên `DRAFT` → **`404 RESOURCE_NOT_FOUND`** (không phải `422 BOOKING_WINDOW_CLOSED` như code hiện tại cho mọi trip khác `OPEN`); danh sách chuyến + roster Coordinator loại `DRAFT`; `TripLockWorker`/`PickupReminderWorker` bỏ qua `DRAFT`; `POST .../cancel` trên `DRAFT` → `409` (đã đúng sẵn, thêm test). | Hiện `TripRepository` search **không lọc status** → thêm DRAFT mà không chặn sẽ lộ bản nháp cho sinh viên. |
| D5 | Thêm `NotificationType.STOP_INFO_UPDATED` (sửa `name`/`address` trạm khi có chuyến `OPEN` kèm vé active) và `TRIP_VEHICLE_CHANGED`. | Plan 2 nói "tạo Notification" nhưng chưa có type tương ứng. |
| D6 | **`publish-day` lỗi → rollback toàn bộ, mã lỗi xác định:** nếu có ≥1 chuyến quá mốc `T - 12h` → `422 BOOKING_WINDOW_CLOSED`; ngược lại nếu có trạm/xe `isActive = false` → `400 VALIDATION_ERROR`. `details.failures = [{ tripCode, reason }]` luôn liệt kê **tất cả** chuyến lỗi (`reason` ∈ `WINDOW_CLOSED`, `STOP_INACTIVE`, `VEHICLE_INACTIVE`). | Plan 2 ghi "422/400" mơ hồ. |
| D7 | `start-boarding` (`LOCKED → BOARDING`) khi xe `isActive = false` → `409 INVALID_STATE_TRANSITION`; bỏ qua kiểm tra khi `VehicleId == null`. | Plan 2 chỉ nêu trong tiêu đề Task 6. |
| D8 | **Chuyến cũ `vehicle_id = NULL`:** chỉ bắt buộc xe khi **tạo mới**. Mọi thao tác khác (đổi giờ, hủy, start-boarding, hiển thị) phải chịu được `VehicleId == null`. | Dữ liệu trước migration. |
| D9 | **Contract `PATCH /admin/trips/{id}`:** `departureTime?`, `capacity?`, `reason?`; cần ≥1 trường; `reason` bắt buộc **khi và chỉ khi** `departureTime` đổi; gửi giờ bằng giờ cũ = không đổi. `DRAFT` và `BOARDING` → `409` (`DRAFT` dùng `PUT`). Hành vi hiện tại (#85) cho đổi giờ ở mọi trạng thái trừ `COMPLETED`/`CANCELLED` bị siết lại → phải sửa test cũ và E2E đổi giờ (#104). | Đây là thay đổi hành vi, không chỉ thêm mới. |
| D10 | `lấy xe` cho `OpenTripForm`/`ChangeVehicleDialog` dùng cùng `GET /admin/vehicles` với `includeBackup`; xe dự phòng chỉ chặn trùng theo `(serviceDate, slotKey, direction)`, không ràng buộc trạm. | Giữ 1 endpoint. |

### Ma trận sửa chuyến (nguồn duy nhất — Task 1 chép vào docs, Task 6/7 test từng ô)

| Trạng thái | Sửa mọi trường (`PUT`) | Xóa | Công bố | Đổi giờ (`PATCH`) | Sửa `capacity` | Đổi xe | Hủy chuyến |
|---|---|---|---|---|---|---|---|
| `DRAFT` | ✅ | ✅ | ✅ (`now < T-12h`, trạm+xe active) | ❌ 409 | ❌ 409 | ❌ 409 (dùng `PUT`) | ❌ 409 (dùng Xóa) |
| `OPEN` | ❌ 409 | ❌ 409 | — | ✅ `now < newT-12h`, cùng ngày, trong slot, kèm `reason` | ✅ `bookedSeats ≤ cap ≤ vehicle.cap`, tăng → đẩy hàng chờ | ✅ + đẩy hàng chờ | ✅ |
| `LOCKED` | ❌ | ❌ | — | ✅ **chỉ trễ hơn**, vẫn `LOCKED` (D2) | ❌ 409 | ✅ không đẩy hàng chờ (D3) | ✅ |
| `BOARDING` | ❌ | ❌ | — | ❌ 409 | ❌ 409 | ✅ không đẩy hàng chờ (D3) | ✅ |
| `COMPLETED`/`CANCELLED` | ❌ 409 | ❌ 409 | — | ❌ 409 | ❌ 409 | ❌ 409 | ❌ 409 |

### Ma trận Trạm / Xe

- **Tắt trạm:** `409 INVALID_STATE_TRANSITION` nếu `isCampus` hoặc còn chuyến (trạm là điểm đầu **hoặc** cuối) ở `DRAFT/OPEN/LOCKED/BOARDING`.
- **Sửa `name`/`address` trạm:** `409` nếu còn chuyến `LOCKED/BOARDING`; chuyến `OPEN` có vé active → gửi `STOP_INFO_UPDATED` (1 thông báo/vé).
- **Tắt xe:** luôn cho phép; trả `activeTripCount`; UI badge đỏ "Xe tạm ngưng — Cần đổi xe"; chặn Công bố (`DRAFT → OPEN`) và `start-boarding`.
- **Đổi `assignedStopId` xe:** `400 VALIDATION_ERROR` nếu còn chuyến `DRAFT/OPEN/LOCKED/BOARDING`. **Giảm `capacity`:** `400` nếu `< max(bookedSeats)` trên `OPEN/LOCKED/BOARDING` hoặc `< trip.capacity` trên `DRAFT`. **Sửa `licensePlate`/`color`:** `409 INVALID_STATE_TRANSITION` nếu xe đang gắn chuyến `LOCKED/BOARDING`.

## Global Constraints

- **3 lớp** theo `docs/CONVENTIONS.md` §2–§3; backend dùng class cụ thể, frontend strict TS không `any`, type từ `schema.d.ts`.
- **Chỉ dùng mã lỗi trong `05-API-SPEC.md` §1.2** (`AppException` + `ErrorCodes`); mã mới duy nhất của plan này là `VEHICLE_CONFLICT` (`409`), đã có trong docs #108.
- **Thời gian** qua `TimeProvider` (test: `FakeTimeProvider`); `ServiceDate` và `TripSlotSchedule` theo giờ VN (`+07:00`); mốc chốt `T - 12h` lấy từ hằng số hiện có (`TripLockHours`).
- **Frontend chỉ hiển thị tiếng Việt từ `ERROR_MESSAGES[code]`**; thêm `VEHICLE_CONFLICT`.
- `VehicleBadge` đặt ở `frontend/src/shared/components/` (dùng bởi trips, bookings, vehicles, coordinator).
- `TripStatus`/`NotificationType` lưu dạng **string** (`HasConversion<string>`) — thêm giá trị enum không làm lệch dữ liệu cũ; `Trip.Status` max length 20.
- Không thêm `Co-Authored-By`/"Generated with" vào commit; không push `main`; PR Draft đến khi đủ test cho mọi tiêu chí + mã lỗi.
- **CI gate mỗi PR:** `git add -A && node scripts/tree.mjs` (commit `docs/TREE.md`), `dotnet format backend --verify-no-changes --no-restore`, `dotnet build backend --no-restore`, `dotnet test backend --no-build`, `cd frontend && npm run lint && npm run typecheck && npm run format:check && npm run build && npm run test:e2e`.

## Review Focus

Các tình huống spec ngầm hiểu nhưng dễ vỡ nhất; mỗi dòng đã có test ở Task chỉ định.

1. **`DRAFT` lộ ra cho sinh viên/điều phối** qua search, chi tiết, đặt vé, chuyển chuyến, roster, worker → ẩn hoàn toàn, đặt vé trả `404` (Task 3).
2. **Đổi giờ `OPEN` sát mốc:** `newDeparture = now + 10h` phải `400 VALIDATION_ERROR` vì sinh viên đang giữ vé sẽ bất ngờ mất quyền hủy (Task 7).
3. **`publish-day` nửa chừng:** 1 nháp quá `T - 12h` hoặc gắn xe đã tắt → rollback toàn bộ, không chuyến nào đổi trạng thái, `details.failures` đủ (Task 6).
4. **Xe dự phòng (`assignedStopId = null`):** được chọn khi tạo/đổi xe với `isActive`, nhưng `OpenTripForm` mặc định chỉ hiện xe của trạm; không cho đổi qua lại trạm ↔ dự phòng khi còn chuyến chưa xong (Task 5, 6, 9).
5. **Đổi xe lớn hơn ở `LOCKED`:** xe 30 chỗ → 45 chỗ, `availableSeats` +15, vẫn `LOCKED`, không ai được đẩy, đặt vé mới vẫn `422` (Task 7).
6. **Chuyến cũ `vehicle_id = NULL`** vẫn đổi giờ / hủy / start-boarding / hiển thị được (Task 2, 7).

---

## Task 1: Docs — gộp thiết kế plan 3 vào `docs/` (PR docs-only, `Related #N`)

**Files:**
- Modify: `docs/02-BUSINESS-RULES.md` (`BR-04`, `BR-18`, `BR-23`), `docs/03-USER-STORIES-AND-USE-CASES.md` (`US-01`, `US-03`, `US-11`, `US-12`), `docs/04-DATA-DICTIONARY.md`, `docs/05-API-SPEC.md`, `docs/06-PLAN.md` (dòng traceability), `docs/08-MAIN-FEATURES.md` (`F-14`, `F-15`, `F-16`, `F-20`), `docs/product/vehicles-fleet-management.md`, `docs/architecture/vehicles-fleet-design.md`, `docs/TREE.md` (qua script)

**Interfaces:** Produces — các Task sau đọc docs sau PR này. Nội dung bắt buộc:
- `04`: `vehicles.assigned_stop_id` **nullable** (NULL = xe dự phòng); `TripStatus.DRAFT` + sơ đồ `DRAFT → OPEN`, `DRAFT → (xóa)`; `NotificationType` thêm `TRIP_VEHICLE_CHANGED`, `STOP_INFO_UPDATED`.
- `05`: §6.1 `PATCH /admin/stops` (guard + `activeTripCount`); §6.1b vehicles (`includeBackup`, `isBackup`, `activeTripCount`); §6.2 `publishNow`; §6.3 `PUT`/`DELETE`/`POST .../publish`/`POST .../publish-day`; `PATCH` theo D9; `GET /trips?includeDraft`; cả hai ma trận ở trên; D6, D7; nêu rõ đặt vé trên `DRAFT` → `404`.
- `02` `BR-18`: viết rõ D2 (chuyến `LOCKED` dời giờ vẫn `LOCKED`, rủi ro chấp nhận) và D3 (không đẩy hàng chờ ngoài `OPEN`).
- Thuật ngữ (D1) ghi một lần trong `08-MAIN-FEATURES.md`.

- [ ] **Step 1:** Sửa các file trên cho khớp nội dung "Quyết định đã chốt" và hai ma trận; không để mâu thuẫn với nhau (một khái niệm = một chỗ định nghĩa, nơi khác trỏ `BR-xx`).
- [ ] **Step 2: Kiểm tra từ ngữ** — Run: `rg -n -i "mở bán|bán ngay|publish cả|Publish " docs/ --glob '!docs/superpowers/**'` → Expected: không có dòng nào ngoài identifier trong backtick (`publishNow`, `/publish`).
- [ ] **Step 3: Kiểm tra không còn mâu thuẫn #108** — Run: `rg -n "assigned_stop_id|assignedStopId" docs/` → Expected: mọi chỗ mô tả là nullable/xe dự phòng, không còn "bắt buộc".
- [ ] **Step 4:** `git add -A && node scripts/tree.mjs && node scripts/tree.mjs --check` → Expected: `docs/TREE.md khớp với repo.`
- [ ] **Step 5: Commit** `docs: add DRAFT lifecycle, backup vehicle pool and stop/vehicle/trip guardrails`

---

## Task 2: Schema — `Vehicle` (xe dự phòng), `TripStatus.DRAFT`, notification types, seeder

**Files:**
- Create: `backend/FBus.Api/Infrastructure/Entities/Vehicle.cs`, `backend/FBus.Api/Infrastructure/Configurations/VehicleConfiguration.cs`
- Modify: `Infrastructure/Entities/Trip.cs` (thêm `DRAFT` vào `TripStatus`; `Guid? VehicleId`, `Vehicle? Vehicle`), `Entities/Notification.cs` (`TRIP_VEHICLE_CHANGED`, `STOP_INFO_UPDATED`), `Configurations/TripConfiguration.cs` (`VehicleLabel` max 80; FK `Restrict`; partial unique index), `Infrastructure/AppDbContext.cs` (`DbSet<Vehicle> Vehicles`), `Infrastructure/DatabaseSeeder.cs`
- Create: migration `AddVehiclesAndTripDraft` (`--output-dir Infrastructure/Migrations`)
- Test: `backend/FBus.Tests/Infrastructure/SchemaConstraintsTests.cs`

**Interfaces:** Produces `Vehicle { Guid Id; string Name; string LicensePlate; string Color; int Capacity; Guid? AssignedStopId; bool IsActive = true; DateTimeOffset CreatedAt, UpdatedAt; Stop? AssignedStop; ICollection<Trip> Trips }`. Index `ux_trips_active_slot_vehicle` trên `(ServiceDate, SlotKey, Direction, VehicleId)` filter `"status <> 'CANCELLED' AND vehicle_id IS NOT NULL"`; `ux_vehicles_license_plate` unique; `CHECK (capacity >= 1)`.

- [ ] **Step 1: Failing tests** trong `SchemaConstraintsTests`: `Vehicles_DuplicateLicensePlate_ThrowsUniqueViolation`; `Vehicles_AllowsNullAssignedStopIdForBackupPool`; `Vehicles_CapacityBelowOne_ThrowsCheckViolation`; `Trips_DraftAndOpenCollideOnSameVehicleSlotDirection_AndCancelledFreesVehicle`; `Trips_SameVehicleDifferentDirection_Allowed`; `Trips_NullVehicleId_NeverCollides` (D8); `Trip_DraftStatus_PersistsAsString`; `Notification_NewTypes_Persist`.
- [ ] **Step 2:** `dotnet test backend --filter SchemaConstraintsTests` → FAIL (biên dịch không qua).
- [ ] **Step 3:** Implement entity/config/enum/DbContext; chạy `dotnet ef migrations add AddVehiclesAndTripDraft --project backend/FBus.Api --output-dir Infrastructure/Migrations`. Seeder: mỗi trạm ngoài trường 1–2 xe + 1 xe dự phòng; gán `VehicleId` cho 3 chuyến mẫu **không trùng** index.
- [ ] **Step 4:** `dotnet test backend --filter SchemaConstraintsTests` → PASS; `dotnet test backend` toàn bộ vẫn PASS (đảm bảo `DatabaseSeeder` không gãy test cũ).
- [ ] **Step 5: Commit** `feat(db): add Vehicle with backup pool, TripStatus.DRAFT and slot-vehicle unique index`

---

## Task 3: `DRAFT` vô hình với người ngoài Admin (guard trên các endpoint hiện có)

Làm **trước** vòng đời DRAFT để không có lúc nào bản nháp lộ ra khi merge.

**Files:**
- Modify: `Features/Trips/Repositories/TripRepository.cs` (search + chi tiết: loại `DRAFT` trừ khi `includeDraft && Admin`), `Features/Trips/Dtos/TripSearchQuery.cs` (`bool IncludeDraft = false`), `TripsController.cs`/`TripService.cs` (chỉ `UserRole.ADMIN` mới giữ `IncludeDraft`)
- Modify: `Features/Bookings/Services/BookingService.cs` (~dòng 66–76: `DRAFT` → `ResourceNotFound` trước kiểm tra cửa sổ), `Features/Bookings/Repositories/BookingRepository.cs` (target chuyển chuyến `DRAFT` → 404)
- Modify: `Features/Coordinator/Repositories/CoordinatorRepository.cs` (danh sách chuyến + roster loại `DRAFT`)
- Test: `AdminTripsIntegrationTests`/`TripsIntegrationTests`, `Bookings/*`, `Coordinator/*`, `BackgroundJobs/TripLockWorkerTests.cs`, `PickupReminderWorkerTests.cs` (tạo chuyến `DRAFT` thẳng bằng DbContext vì endpoint tạo chưa có)

**Interfaces:** Consumes `TripStatus.DRAFT` (Task 2). Produces `TripSearchQuery.IncludeDraft`.

- [ ] **Step 1: Failing tests:** `Search_DraftTrip_HiddenFromStudentAndCoordinator`; `Search_IncludeDraft_ByNonAdmin_StillHidden`; `Search_IncludeDraft_ByAdmin_ReturnsDraft`; `GetTripDetail_Draft_Returns404ForStudent`; `CreateBooking_OnDraftTrip_Returns404ResourceNotFound`; `SwitchTrip_TargetIsDraft_Returns404`; `CoordinatorTrips_ExcludeDraft`; `CoordinatorRoster_Draft_Returns404`; `CancelTrip_Draft_Returns409InvalidStateTransition`; `TripLockWorker_DoesNotLockOrExpireDraftPastCutoff`; `PickupReminderWorker_IgnoresDraft`.
- [ ] **Step 2:** `dotnet test backend --filter "Trips|Bookings|Coordinator|TripLockWorker|PickupReminderWorker"` → các test mới FAIL.
- [ ] **Step 3:** Implement; kiểm tra trực tiếp `TripLockWorker`/`PickupReminderWorker` chỉ chọn `Status == OPEN` (thêm điều kiện nếu thiếu).
- [ ] **Step 4:** cùng lệnh → PASS (toàn bộ test cũ vẫn xanh).
- [ ] **Step 5: Commit** `feat(trips): hide DRAFT trips from students, coordinators and workers`

---

## Task 4: Guard Trạm — `StopService`

**Files:** Modify `Features/Stops/Dtos/StopResponse.cs` (`int ActiveTripCount`), `Repositories/StopRepository.cs`, `Services/StopService.cs` (~dòng 74–112), `Infrastructure/Entities/Notification.cs` đã có type (Task 2); Test `Features/Stops/StopsIntegrationTests.cs`

**Interfaces:** Produces `StopRepository.CountTripsByStopAsync(Guid stopId, TripStatus[] statuses, CancellationToken ct) -> Task<int>` (đếm chuyến mà trạm là điểm đầu **hoặc** cuối).

- [ ] **Step 1: Failing tests:** `UpdateStop_DisableCampusStop_Returns409`; `UpdateStop_DisableStopWithDraftOrOpenTrip_Returns409` (parameterized DRAFT/OPEN/LOCKED/BOARDING); `UpdateStop_DisableStop_AsDestinationOnly_Returns409`; `UpdateStop_DisableStopWithOnlyCompletedOrCancelledTrips_Succeeds`; `UpdateStop_RenameWithLockedOrBoardingTrip_Returns409`; `UpdateStop_RenameWithOpenTrip_SucceedsAndSendsOneStopInfoUpdatedPerActiveBooking`; `UpdateStop_RenameWithDraftTripOnly_SucceedsNoNotification`; `UpdateStop_SameNameSent_NoNotification`; `GetStops_ReturnsActiveTripCount`.
- [ ] **Step 2:** `dotnet test backend --filter StopsIntegrationTests` → FAIL.
- [ ] **Step 3:** Implement trong transaction; thông báo chỉ khi `name`/`address` thực sự đổi; type `STOP_INFO_UPDATED`.
- [ ] **Step 4:** → PASS.
- [ ] **Step 5: Commit** `feat(stops): guard stop disable and near-departure edits`

---

## Task 5: `Features/Vehicles` — CRUD, xe dự phòng, guardrails

**Files:** Create `Features/Vehicles/{Dtos/VehicleDtos.cs, Repositories/VehicleRepository.cs, Services/VehicleService.cs, Controllers/VehiclesController.cs}`; Modify `Program.cs` (DI); Create `FBus.Tests/Features/Vehicles/{VehiclesWebApplicationFactory.cs, AdminVehiclesIntegrationTests.cs}`

**Interfaces:** Produces `VehicleResponse(Guid Id, string Name, string LicensePlate, string Color, int Capacity, VehicleStopDto? AssignedStop, bool IsBackup, bool IsActive, int ActiveTripCount, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)`; `VehicleQuery(Guid? StopId, bool IncludeBackup = false, bool? OnlyActive, DateOnly? ServiceDate, string? SlotKey, TripDirection? Direction)` — `StopId` + `IncludeBackup=true` → `AssignedStopId == stopId || null`; `false` → `== stopId`; đủ `(ServiceDate, SlotKey, Direction)` → loại xe đang gắn chuyến `Status != CANCELLED` trong tổ hợp đó. `ActiveTripCount` đếm `DRAFT/OPEN/LOCKED/BOARDING`.

- [ ] **Step 1: Failing tests:** RBAC `401/403` cho GET/POST/PATCH; chuẩn hóa `" 51b-123.45 "` → `"51B-123.45"`; trùng biển số `400`; `assignedStopId` là campus `400`; tạo xe dự phòng (`assignedStopId: null`) `201` với `IsBackup = true`; lọc `stopId` ± `includeBackup`; lọc slot (chuyến `DRAFT` giữ xe, `CANCELLED` nhả xe); tắt xe → `200` + `ActiveTripCount`; đổi `AssignedStopId` (kể cả trạm ↔ dự phòng) khi còn chuyến chưa xong → `400`; giảm `capacity` < `bookedSeats` (OPEN/LOCKED/BOARDING) hoặc < `trip.capacity` (DRAFT) → `400`; sửa `licensePlate`/`color` khi đang `LOCKED`/`BOARDING` → `409 INVALID_STATE_TRANSITION`.
- [ ] **Step 2:** `dotnet test backend --filter AdminVehiclesIntegrationTests` → FAIL.
- [ ] **Step 3:** Implement theo 3 lớp; guard nằm trong `VehicleService.UpdateVehicleAsync`.
- [ ] **Step 4:** → PASS.
- [ ] **Step 5: Commit** `feat(vehicles): vehicles CRUD with backup pool and edit guardrails`

---

## Task 6: Tạo chuyến với xe + vòng đời `DRAFT` (sửa, xóa, công bố, công bố cả ngày) + chiếu `vehicle` vào DTO

**Files:** Modify `Common/ErrorCodes.cs` (`VehicleConflict = "VEHICLE_CONFLICT"`), `Trips/Dtos/{CreateTripRequest.cs (Guid VehicleId, bool PublishNow = false, int? Capacity), TripSummaryResponse.cs (TripVehicleDto? Vehicle)}`, `Bookings/Dtos/MyBookingResponse.cs`, `Coordinator` roster DTO (`vehicle`), `Trips/Repositories/TripRepository.cs`, `Trips/Services/TripService.cs`, `TripsController.cs`, `BookingRepository.cs`; Create `Trips/Dtos/{UpdateDraftTripRequest.cs, PublishDayTripsRequest.cs}`; Tests `AdminTripsIntegrationTests`, `TripsIntegrationTests`, `MyBookingsIntegrationTests`, coordinator roster test

**Interfaces:** Produces endpoints `POST /admin/trips`, `PUT /admin/trips/{tripId:guid}`, `DELETE /admin/trips/{tripId:guid}`, `POST /admin/trips/{tripId:guid}/publish`, `POST /admin/trips/publish-day` (`{ serviceDate }`); `TripVehicleDto(Guid Id, string Name, string LicensePlate, string Color, int Capacity, bool IsActive)`; giữ `vehicleLabel` (`Name (LicensePlate)`).

Quy tắc: tạo → xe `isActive`, `AssignedStopId == null || == nonCampusStopId`, `1 <= capacity <= vehicle.Capacity` (mặc định `vehicle.Capacity`), `23505` trên `ux_trips_active_slot_vehicle` → `409 VEHICLE_CONFLICT`; `PublishNow=false` → `DRAFT` (chỉ cần `departureTime > now`); `PublishNow=true` → thêm `now < T-12h` (`422 BOOKING_WINDOW_CLOSED`) rồi `OPEN`. `PUT`/`DELETE` chỉ `DRAFT` (ngoài ra `409`); `PUT` kiểm tra lại trùng xe trừ chính nó. `publish` theo D6 cho một chuyến (`422` nếu quá mốc, `400` nếu trạm/xe inactive); `publish-day` theo D6.

- [ ] **Step 1: Failing tests:** thiếu `vehicleId`/xe inactive/xe sai trạm/`capacity > vehicle.capacity` → `400`; xe dự phòng tạo được; `PublishNow=false` → status `DRAFT`; `PublishNow=true` sát giờ → `422`; trùng xe sau khi cả hai chưa hủy → `409 VEHICLE_CONFLICT`, chuyến cũ `CANCELLED` → `201`; **2 request song song cùng xe** → đúng 1 `201`, 1 `409`; `PUT` đủ trường trên `DRAFT`, `PUT`/`DELETE` trên `OPEN` → `409`; `DELETE` giải phóng xe ngay; `publish` thành công `DRAFT → OPEN` + sinh viên thấy được; `publish` quá mốc → `422`; `publish` xe inactive → `400`; `publish-day` có 1 nháp quá mốc → `422`, **không** chuyến nào đổi status, `details.failures` đủ; `publish-day` có xe inactive (không quá mốc) → `400`; `publish-day` thành công; DTO `vehicle` có trong search, `/bookings/my`, roster.
- [ ] **Step 2:** `dotnet test backend --filter "Trips|Bookings|Coordinator"` → FAIL.
- [ ] **Step 3:** Implement; `publish-day` chạy trong 1 transaction, validate hết trước khi ghi.
- [ ] **Step 4:** `dotnet test backend --filter "Trips|Bookings|Coordinator|TripLockWorker"` → PASS.
- [ ] **Step 5: Commit** `feat(trips): DRAFT lifecycle, batch publish, vehicle-slot constraint and vehicle DTO`

---

## Task 7: Ma trận sửa chuyến (`PATCH`), đổi xe, guard `start-boarding`

**Files:** Modify `Trips/Dtos/RescheduleTripRequest.cs` (`DepartureTime?`, `int? Capacity`, `string? Reason` — D9), `Trips/Services/TripService.cs` (`RescheduleOrUpdateTripAsync`, `ChangeTripVehicleAsync`), `TripRepository.cs`, `TripsController.cs` (`PATCH /admin/trips/{id}/vehicle`), `Coordinator/Repositories/CoordinatorRepository.cs:65` (start-boarding); Create `Trips/Dtos/ChangeTripVehicleRequest.cs`, `FBus.Tests/Features/Trips/AdminTripVehicleChangeIntegrationTests.cs`; Modify `AdminTripRescheduleIntegrationTests.cs` (**sửa test cũ** theo D9)

**Interfaces:** Consumes `TripService` hiện có (dòng ~190–290 reschedule, ~300–370 cancel) và `TripSlotSchedule.IsDepartureAllowed`. Produces `ChangeTripVehicleRequest(Guid VehicleId, string Reason)`.

Quy tắc theo ma trận chuyến. Chi tiết: `OPEN` đổi giờ cần `now < newT - 12h` (`400`), reset `ReminderSentAt`, gửi `TRIP_RESCHEDULED`; `LOCKED` đổi giờ cần `newT > oldT`, vẫn `LOCKED`, thông báo nêu "danh sách đã chốt, không hủy vé được" (D2); `capacity` chỉ `OPEN`, tăng thì đẩy hàng chờ `BR-14`; đổi xe chỉ `OPEN/LOCKED/BOARDING`, `reason` ≤ 500, `isActive`, đúng trạm (`null || nonCampusStopId`), `409 VEHICLE_CONFLICT`, `newCapacity >= bookedSeats` (`400`), cập nhật `VehicleId/VehicleLabel/Capacity/AvailableSeats`, đẩy hàng chờ **chỉ khi** `Status == OPEN && now < T-12h` (D3), gửi `TRIP_VEHICLE_CHANGED`. `start-boarding`: xe `isActive=false` → `409` (D7), bỏ qua khi `VehicleId == null`.

- [ ] **Step 1: Failing tests** (dùng `FakeTimeProvider`): `Patch_OpenTrip_EarlierToWithin12h_Returns400` (`newT = now+10h`); `Patch_OpenTrip_LaterWithReason_Succeeds_ResetsReminderAndNotifies`; `Patch_TimeChangedWithoutReason_Returns400`; `Patch_SameTimeSent_NoNotification`; `Patch_OpenTrip_CapacityIncrease_PromotesWaitlist`; `Patch_OpenTrip_CapacityBelowBooked_Returns400`; `Patch_OpenTrip_CapacityAboveVehicle_Returns400`; `Patch_LockedTrip_Earlier_Returns400`; `Patch_LockedTrip_Later_StaysLocked_NotifiesNoCancelNote`; `Patch_LockedTrip_Capacity_Returns409`; `Patch_BoardingTrip_TimeOrCapacity_Returns409`; `Patch_DraftCompletedCancelled_Returns409`; `ChangeVehicle_Open_Larger_PromotesWaitlistAndNotifies`; **`ChangeVehicle_Locked_Larger_RaisesAvailableSeats_StaysLocked_NoPromotion_BookingStill422`**; `ChangeVehicle_Boarding_Allowed_NoPromotion`; `ChangeVehicle_SmallerThanBooked_Returns400`; `ChangeVehicle_BusyInSlot_Returns409VehicleConflict`; `ChangeVehicle_Inactive_Returns400`; `ChangeVehicle_BackupVehicle_Allowed`; `ChangeVehicle_Draft_Returns409`; `ChangeVehicle_TripWithNullVehicleId_Succeeds`; `StartBoarding_InactiveVehicle_Returns409`; `StartBoarding_NullVehicle_Succeeds`; `Patch_TripWithNullVehicleId_Succeeds`.
- [ ] **Step 2:** `dotnet test backend --filter "AdminTripReschedule|AdminTripVehicleChange|Coordinator"` → FAIL.
- [ ] **Step 3:** Implement. Dùng chung 1 helper đẩy hàng chờ `BR-14` cho `capacity` tăng và đổi xe.
- [ ] **Step 4:** Chạy cổng backend đầy đủ (`dotnet format … && dotnet build … && dotnet test backend --no-build`) → PASS; chạy `npm run test:e2e -- e2e/admin-trips.spec.ts` để chắc dialog đổi giờ cũ (#104) không gãy — nếu gãy, chỉnh tối thiểu fixture/test cho khớp D9 và ghi vào mô tả PR.
- [ ] **Step 5: Commit** `feat(trips): state-tiered trip edits, change-vehicle endpoint and start-boarding guard`

---

## Task 8: Frontend — `gen:api`, `/admin/vehicles`, guard trên `/admin/stops`

**Files:** Modify `frontend/src/api/schema.d.ts` (`npm run gen:api`, API đang chạy), `shared/errorMessages.ts` (`VEHICLE_CONFLICT`), `shared/layouts/AdminLayout.tsx`, `app/router.tsx`, `features/stops/pages/AdminStopsPage.tsx`, `features/stops/components/EditStopDialog.tsx`, `e2e/fixtures.ts`, `e2e/admin-stops.spec.ts`; Create `features/vehicles/{types.ts, services/vehicles.service.ts, hooks/useVehicles.ts, components/VehicleFormDialog.tsx, pages/AdminVehiclesPage.tsx}`, `e2e/admin-vehicles.spec.ts`

- [ ] **Step 1:** `dotnet run --project backend/FBus.Api` rồi `cd frontend && npm run gen:api`.
- [ ] **Step 2: Failing E2E:** `admin-vehicles.spec.ts` — thêm/sửa xe trạm; tạo xe dự phòng (hiện nhãn "Dự phòng"); lọc theo trạm/trạng thái; tắt xe có chuyến hiện cảnh báo `activeTripCount` + nút sang `/admin/trips`; desktop **và** mobile. `admin-stops.spec.ts` — nút tắt bị disable với trạm campus / `activeTripCount > 0`; hiện cảnh báo khóa sửa khi có chuyến `LOCKED`/`BOARDING`.
- [ ] **Step 3:** `npm run test:e2e -- e2e/admin-vehicles.spec.ts e2e/admin-stops.spec.ts` → FAIL.
- [ ] **Step 4:** Implement; chuỗi lỗi lấy từ `ERROR_MESSAGES`.
- [ ] **Step 5:** `npm run lint && npm run typecheck && npm run format:check && npm run build && npm run test:e2e -- e2e/admin-vehicles.spec.ts e2e/admin-stops.spec.ts` → PASS.
- [ ] **Step 6: Commit** `feat(ui): vehicles management page with backup pool and stop guardrails`

---

## Task 9: Frontend — `VehicleBadge`, `OpenTripForm`, `AdminTripsPage` (DRAFT/Công bố/Sửa/Đổi xe/Hủy)

**Files:** Create `shared/components/VehicleBadge.tsx` (biển số `text-sm font-mono font-semibold` + chấm màu + tên xe), `features/trips/components/{EditDraftTripDialog.tsx, EditTripScheduleDialog.tsx, ChangeVehicleDialog.tsx}`; Modify `features/trips/types.ts` (`DRAFT: "Bản nháp"`), `services/trips.service.ts` + hooks (`useUpdateDraftTrip`, `useDeleteDraftTrip`, `usePublishTrip`, `usePublishDayTrips`, `useRescheduleOrUpdateTrip`, `useChangeTripVehicle`), `components/OpenTripForm.tsx`, `pages/AdminTripsPage.tsx`, `components/TripCard.tsx`, `features/bookings/components/BookingCard.tsx`, coordinator roster header; E2E `admin-trips.spec.ts`, `student-trips.spec.ts`, `my-tickets.spec.ts`

Copy cố định (D1): nút **"Lưu nháp"** / **"Công bố ngay"**; hàng **"Công bố"**; header ngày **"Công bố tất cả bản nháp"**; badge đỏ **"Xe tạm ngưng — Cần đổi xe"**; checkbox **"Gồm xe dự phòng"**; trong `ChangeVehicleDialog` có **"+ Thêm nhanh xe mới"**. `OpenTripForm` reset `vehicleId` mỗi khi đổi trạm/ngày/slot/chiều. Nút hiển thị/disable đúng theo ma trận chuyến (ví dụ `LOCKED`: chỉ "Dời trễ hơn", "Đổi xe", "Hủy"; `BOARDING`: ẩn đổi giờ/sức chứa).

- [ ] **Step 1: Failing E2E:** tạo nháp → sửa toàn bộ → công bố từng chuyến; "Công bố tất cả bản nháp" + trường hợp lỗi giữ nguyên toàn bộ nháp (hiện danh sách mã chuyến lỗi); xe dự phòng chỉ hiện khi bật checkbox; đổi xe có "+ Thêm nhanh xe mới"; badge xe tạm ngưng + nút Công bố disable; `VehicleBadge` hiện trên `TripCard`, `BookingCard`, `AdminTripsPage`; sinh viên **không** thấy chuyến `DRAFT`; ma trận nút ở `LOCKED`/`BOARDING`; không còn chuỗi "bán"/"publish" trên UI (`expect(page.getByText(/mở bán|publish/i)).toHaveCount(0)`).
- [ ] **Step 2:** `npm run test:e2e` → các test mới FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** `npm run lint && npm run typecheck && npm run format:check && npm run build && npm run test:e2e` → PASS desktop & mobile.
- [ ] **Step 5: Commit** `feat(ui): DRAFT publishing, vehicle selection and prominent VehicleBadge`

---

## Task 10: Đồng bộ cuối

- [ ] **Step 1:** `git add -A && node scripts/tree.mjs && node scripts/tree.mjs --check`, rồi chạy trọn CI gate (mục Global Constraints) → 0 lỗi, 100% pass backend + frontend desktop/mobile.
- [ ] **Step 2:** `rg -n "mở bán|bán ngay" docs/ frontend/src` → không còn kết quả; đối chiếu docs ↔ code: các mã lỗi/ma trận khớp `05-API-SPEC.md`.
- [ ] **Step 3:** Báo trưởng nhóm: các PR đã Draft, chưa tự đánh dấu Ready.

---

## Self-review

- **Spec coverage:** hai ý của Nhi → D1, D2/D3 + Task 7 test in đậm; 9 vấn đề từ phân tích → D4 (Task 3), D9 (Task 7), D2 (Task 1/7), D5 (Task 2/4), enum-string (Global), D7 (Task 7), D6 (Task 6), tách PR (đầu file), D8 (Task 2/7).
- **Nhất quán tên:** `TripVehicleDto`, `VehicleQuery.IncludeBackup`, `ChangeTripVehicleRequest`, `ux_trips_active_slot_vehicle`, `STOP_INFO_UPDATED` dùng đồng nhất ở Task 2→9.
- **Điểm cần xác nhận khi bắt tay Task 3:** có endpoint chi tiết chuyến công khai hay chỉ search; nếu chỉ search thì bỏ test `GetTripDetail_Draft_…`.

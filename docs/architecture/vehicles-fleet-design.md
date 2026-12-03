# Design: Quản lý Đội xe (`Vehicles`) & Chống trùng xe theo Slot

**Date:** 2026-12-03
**Status:** proposed
**Stack:** .NET 10 (ASP.NET Core + EF Core 10 + Npgsql / PostgreSQL 18) + React 19 (TypeScript strict + Vite 8 + Tailwind CSS v4 + shadcn/ui + OpenAPI `openapi-typescript`)

> *Ghi chú stack:* Toàn bộ dự án `FBus_J7` đang dùng `.NET 10 + PostgreSQL 18 + React/Vite + OpenAPI` (thay cho Go/Protobuf/Next.js) nên thiết kế này tuân thủ 100% kiến trúc 3 lớp và công cụ hiện hữu trong [`CONVENTIONS.md`](../CONVENTIONS.md) và [`07-TECH-STACK.md`](../07-TECH-STACK.md).

## Problem
Hiện `trips.vehicle_label` chỉ là chuỗi tùy chọn nhập tay nên sinh viên khó nhận ra xe, Admin phải nhập lặp lại biển số/sức chứa, và cùng 1 xe có thể bị gán cho nhiều chuyến chạy song song trong cùng một khung ca và chiều. Thiết kế này bổ sung thực thể `Vehicle` gắn với từng trạm ngoài trường, chống trùng xe ở cả tầng DB lẫn API, hỗ trợ đổi xe khi gặp sự cố, và hiển thị nổi bật biển số/màu xe trên toàn bộ luồng đặt vé và điều hành.

## Design

```mermaid
flowchart LR
    subgraph AdminUI["Admin UI (/admin/vehicles & /admin/trips)"]
        VP["AdminVehiclesPage"] --> VH["useVehicles / useSaveVehicle"]
        OF["OpenTripForm"] --> AVH["useAvailableVehicles(stopId, date, slot, dir)"]
        CD["ChangeVehicleDialog"] --> CVH["useChangeTripVehicle"]
    end

    subgraph API["FBus.Api (.NET 10)"]
        VC["VehiclesController"] --> VS["VehicleService"] --> VR["VehicleRepository"]
        TC["TripsController"] --> TS["TripService"] --> TR["TripRepository"]
        TR --> WP["Waitlist Promotion Helper (BR-14)"]
    end

    subgraph DB["PostgreSQL 18"]
        V[("vehicles\nUNIQUE(license_plate)\nFK assigned_stop_id")]
        T[("trips\nFK vehicle_id\nPartial UNIQUE (service_date, slot_key, direction, vehicle_id)\nWHERE status <> 'CANCELLED' AND vehicle_id IS NOT NULL")]
        N[("notifications\nTRIP_VEHICLE_CHANGED")]
    end

    VH -->|"/api/v1/admin/vehicles"| VC
    AVH -->|"/api/v1/admin/vehicles?..."| VC
    CVH -->|"PATCH /api/v1/admin/trips/{id}/vehicle"| TC
    VR --> V
    TR --> T
    TR --> N
```

### Luồng dữ liệu & Xử lý đồng thời
1. **Khai báo xe (`POST /admin/vehicles`, `PATCH /admin/vehicles/{id}`):** Chuẩn hóa `licensePlate = raw.Trim().ToUpperInvariant()`; kiểm tra trạm `assignedStopId` (nếu có) tồn tại và `IsCampus == false` (`null` = xe dự phòng); khi giảm `capacity`, truy vấn số ghế đã giữ lớn nhất trên các chuyến có `Status NOT IN (COMPLETED, CANCELLED)` của xe đó và từ chối nếu `newCapacity < maxBookedSeats`.
2. **Mở chuyến (`POST /admin/trips`):** Validate `vehicleId` bắt buộc, `vehicle.IsActive == true`, `vehicle.AssignedStopId == null || == nonCampusStop.Id`, `capacity` mặc định lấy `vehicle.Capacity` và kiểm tra `1 <= capacity <= vehicle.Capacity`. Bắt lỗi vi phạm `ux_trips_active_slot_vehicle` (SQLSTATE `23505`) và chuyển thành `409 VEHICLE_CONFLICT` để an toàn khi 2 Admin mở chuyến cùng xe song song.
3. **Đổi xe trên chuyến (`PATCH /admin/trips/{id}/vehicle`):** Mở transaction, khóa dòng trip bằng `SELECT ... FOR UPDATE`, kiểm tra trạng thái thuộc `OPEN`/`LOCKED`/`BOARDING`, kiểm tra xe mới `IsActive`, là xe dự phòng hoặc đúng trạm, chưa bận ở chuyến chưa hủy khác trong cùng `(serviceDate, slotKey, direction)`, và `newVehicle.Capacity >= bookedSeats` (`trip.Capacity - trip.AvailableSeats`). Cập nhật `vehicle_id`, `vehicle_label`, `capacity`, `available_seats = newVehicle.Capacity - bookedSeats`. Nếu chuyến còn `OPEN`, `now < departureTime - 12h`, và `available_seats > 0`, gọi helper đẩy hàng chờ (`BR-14`) theo `queue_seq` (tối đa bằng `available_seats`, bỏ qua sinh viên đang bị ban theo `BR-16`). Tạo thông báo `TRIP_VEHICLE_CHANGED` cho mọi vé active trong cùng transaction.

## Language choices
| Component | Language | Why this one | Type gate in CI |
| :--- | :--- | :--- | :--- |
| `FBus.Api` (`Features/Vehicles`, `Trips`, EF Migration) | C# (.NET 10) | Kiến trúc hiện tại của toàn backend & Npgsql concurrency | `dotnet build` + `dotnet format --verify-no-changes` |
| `FBus.Tests` (`Testcontainers`) | C# (.NET 10) | Chạy Postgres 18 thật để verify partial unique index & row lock | `dotnet test` |
| `frontend` (`features/vehicles`, `trips`, `bookings`) | TypeScript (`strict: true`) + React 19 | Frontend hiện hữu dùng OpenAPI client sinh từ `schema.d.ts` | `npm run typecheck` + `npm run lint` + `npm run test:e2e` |

## Contracts
- **Database Schema (`AppDbContext` + Migration `AddVehicles`):**
  - Bảng `vehicles`: `id` (`uuid PK`), `name` (`varchar(50)`), `license_plate` (`varchar(20)` unique index `ux_vehicles_license_plate`), `color` (`varchar(30)`), `capacity` (`int CHECK capacity >= 1`), `assigned_stop_id` (`uuid NULL FK -> stops.id`; NULL = xe dự phòng), `is_active` (`bool default true`), `created_at`, `updated_at`.
  - Bảng `trips`: thêm `vehicle_id` (`uuid NULL FK -> vehicles.id`, `OnDelete Restrict`), `vehicle_label` mở rộng lên `varchar(80)`, partial unique index `ux_trips_active_slot_vehicle` trên `(service_date, slot_key, direction, vehicle_id) WHERE status <> 'CANCELLED' AND vehicle_id IS NOT NULL`.
  - Enum `NotificationType`: thêm `TRIP_VEHICLE_CHANGED` (lưu `varchar(30)`, không thay đổi cấu trúc cột).
- **HTTP/OpenAPI Contract (`05-API-SPEC.md`):**
  - `GET/POST/PATCH /api/v1/admin/vehicles`
  - `POST /api/v1/admin/trips` (bắt buộc `vehicleId`, `capacity` tùy chọn `<= vehicle.capacity`, `publishNow` mặc định `false` → `DRAFT`)
  - `PATCH /api/v1/admin/trips/{tripId}/vehicle`
  - DTO `VehicleSummaryDto(Guid Id, string Name, string LicensePlate, string Color, int Capacity)` nhúng vào `TripSummaryResponse`, `MyBookingTripDto` (của `GET /bookings/my`), và `CoordinatorTripDto`.
  - Client TS sinh tự động bằng `npm run gen:api` → `frontend/src/api/schema.d.ts`.

## Bổ sung thiết kế (2026-12-03): `DRAFT`, xe dự phòng & guard
- **`TripStatus.DRAFT`** (lưu chuỗi): giữ xe trong unique index `ux_trips_active_slot_vehicle`; **ẩn** khỏi search/chi tiết/đặt vé/chuyển chuyến/roster của `STUDENT`/`COORDINATOR` (đặt vé trên `DRAFT` → `404`), `TripLockWorker`/`PickupReminderWorker` chỉ chọn `OPEN`. Endpoint: `PUT`/`DELETE /admin/trips/{id}`, `POST .../publish`, `POST /admin/trips/publish-day` (một transaction, validate hết rồi mới ghi; lỗi → `422` nếu có chuyến quá `T - 12 giờ`, ngược lại `400`, `details.failures[]` đủ chuyến lỗi).
- **Xe dự phòng:** `vehicles.assigned_stop_id` nullable; `GET /admin/vehicles?includeBackup=` trả xe trạm (+ xe dự phòng); chống trùng xe vẫn theo `(serviceDate, slotKey, direction)`.
- **Ma trận sửa chuyến** (`BR-18`): `PATCH /admin/trips/{id}` nhận `departureTime?`/`capacity?`/`reason?`; `OPEN` cần `now < newT - 12 giờ`; `LOCKED` chỉ dời trễ hơn, vẫn `LOCKED`; `BOARDING` không đổi giờ/sức chứa. Đổi xe: `newVehicle.capacity >= bookedSeats` mọi trạng thái; chỉ `OPEN` trước `T - 12 giờ` mới đẩy hàng chờ (`BR-14`).
- **Guard Trạm/Xe** (`BR-04`): tắt trạm/xe, đổi trạm của xe, giảm `capacity`, sửa biển số/màu, sửa tên/địa chỉ trạm đều có điều kiện chặn theo trạng thái chuyến; sửa trạm khi chuyến `OPEN` gửi `STOP_INFO_UPDATED`. Xe `isActive = false` chặn công bố và `start-boarding`.
- **Dữ liệu cũ:** `trips.vehicle_id` có thể `NULL` — chỉ bắt buộc xe khi tạo mới; mọi thao tác khác chịu được `NULL`.
- **Phân việc triển khai:** thay 5 slice ở dưới bằng các issue GitHub của Phase 3 (schema → ẩn DRAFT → guard Trạm / CRUD Xe → tạo chuyến + DRAFT → ma trận sửa chuyến → các màn hình FE).

## Test strategy
- **Backend Integration & Concurrency (`Testcontainers` Postgres 18 + `FakeTimeProvider`):**
  - `SchemaConstraintsTests`: kiểm chứng `ux_vehicles_license_plate` và `ux_trips_active_slot_vehicle` (chặn trùng khi cả hai chưa hủy, cho phép lại sau khi chuyến đầu `CANCELLED`, cho phép cùng xe chạy 1 chuyến `TO_CAMPUS` + 1 chuyến `FROM_CAMPUS` trong cùng slot).
  - `AdminVehiclesIntegrationTests`: RBAC (`401`/`403`), tạo/sửa xe, chuẩn hóa biển số + từ chối trùng (`400`), từ chối `assignedStopId` là campus (`400`), chặn giảm `capacity < bookedSeats` trên chuyến chưa kết thúc (`400`), lọc `available` theo `(stopId, serviceDate, slotKey, direction)`.
  - `AdminTripsIntegrationTests` (cập nhật): thiếu `vehicleId`, xe `isActive=false`, xe sai trạm, `capacity > vehicle.capacity` → `400`; xe đã chạy chuyến khác cùng `(serviceDate, slotKey, direction)` → `409 VEHICLE_CONFLICT`; 2 request mở chuyến cùng xe song song → chỉ 1 thành công, 1 nhận `409 VEHICLE_CONFLICT`; chuyến cũ `CANCELLED` → mở lại bằng xe đó thành công `201`.
  - `AdminTripVehicleChangeIntegrationTests`: đổi xe thành công, kiểm tra `COMPLETED`/`CANCELLED` (`409`), xe mới không đủ ghế cho `bookedCount` (`400`), xe mới đang bận (`409`), đổi xe to hơn trên chuyến `OPEN` tự đẩy `WAITLISTED` theo `BR-14` & gửi `TRIP_VEHICLE_CHANGED`, không tự đẩy nếu đã `LOCKED`.
- **Frontend (`npm run typecheck`, `lint`, `format:check`, `build`, `test:e2e`):**
  - `admin-vehicles.spec.ts`: thêm, sửa, lọc theo trạm, bật/tắt trạng thái trên desktop & mobile.
  - `admin-trips.spec.ts`: chọn tuyến tự lọc danh sách xe đúng trạm & chưa trùng slot, tự điền sức chứa, hiển thị empty-state khi hết xe, mở modal **Đổi xe**.
  - `student-trips.spec.ts` & `my-tickets.spec.ts`: kiểm tra hiển thị badge biển số + màu xe nổi bật trên cả thẻ tìm chuyến và thẻ vé.

## Delivery slices
1. **Slice 1 — Schema, `Vehicles` CRUD & Availability Query API (Contract + BE Foundation):** Thêm entity `Vehicle`, migration `AddVehicles`, `Features/Vehicles/*`, `DatabaseSeeder` xe mẫu, tests Testcontainers.
2. **Slice 2 — `POST /admin/trips` Vehicle Enforcement & DTO Embedding:** Ràng buộc `vehicleId`, chống trùng `(serviceDate, slotKey, direction, vehicleId)`, nhúng `vehicle` vào `TripSummaryResponse`, `MyBookingResponse`, `CoordinatorRoster`, kèm migration/seeder sync và test concurrency `409 VEHICLE_CONFLICT`.
3. **Slice 3 — `PATCH /admin/trips/{tripId}/vehicle` Change Vehicle API:** Đổi xe nguyên tử, đẩy hàng chờ khi dư ghế ở `OPEN`, gửi `TRIP_VEHICLE_CHANGED`, test `FakeTimeProvider`.
4. **Slice 4 — OpenAPI Regeneration & Admin `/admin/vehicles` UI:** Chạy `npm run gen:api`, xây dựng `features/vehicles/*`, gắn link điều hướng trong `AdminLayout` & `router.tsx`, Playwright E2E.
5. **Slice 5 — `OpenTripForm`, Modal Đổi xe & Nổi bật Biển số/Màu xe trên toàn UI:** Nâng cấp `OpenTripForm` dùng dropdown xe rảnh theo trạm + auto-fill ghế, thêm `ChangeVehicleDialog` ở `AdminTripsPage`, tạo shared `VehicleBadge` hiển thị nổi bật trên `TripCard`, `BookingCard`, `AdminTripsPage` (+ Coordinator nếu đã có), Playwright E2E desktop/mobile.

**Dependency chain:** `Slice 1 → Slice 2 → Slice 3 → Slice 4 → Slice 5` (tuy nhiên `Slice 4` có thể bắt đầu ngay sau `Slice 1`, và `Slice 5` chỉ phụ thuộc `Slice 2 + Slice 3 + Slice 4`).

## Deviations from the default stack
- Dùng `.NET 10 / EF Core 10 / OpenAPI` thay vì `Go / gRPC / protobuf / Next.js` vì toàn bộ hệ thống `FBus_J7` đang vận hành trên stack này.

## Rejected alternatives
1. **Chỉ giữ ô text `vehicleLabel` và validate chuỗi trùng:** Bị loại vì không quản lý được màu xe, số ghế mặc định, trạng thái hoạt động, dễ lệch chính tả biển số (`51B12345` vs `51B-123.45`) và không lọc được dropdown theo trạm.
2. **Chặn trùng xe theo cả ngày + slot bất kể chiều đi/về:** Bị loại vì một xe đưa sinh viên vào trường ca sáng (`05:30–06:30`) hoàn toàn có thể quay đầu đưa sinh viên về ở cuối ca đó (`09:30–10:15`, cách nhau ~3 tiếng).

# Bản đồ tuyến & Giờ đến dự kiến — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Admin nhập tọa độ trạm và tính tuyến thật (một lần, lưu DB); sinh viên xem tuyến trên bản đồ và thấy giờ đến dự kiến của từng chuyến.

**Architecture:** Backend thêm `latitude/longitude` cho `Stop`, bảng `stop_routes`, feature `Routing` (`IRouteProvider` → OpenRouteService) và `estimatedArrivalTime` trong kết quả tra cứu chuyến. Frontend dùng Leaflet + OpenStreetMap. Mọi lời gọi dịch vụ ngoài chỉ nằm ở thao tác admin; đường chạy của sinh viên chỉ đọc DB.

**Tech Stack:** .NET 10 + EF Core 10 + PostgreSQL 18, xUnit + Testcontainers; React 19 + TypeScript + `leaflet` + `react-leaflet` v5 + Playwright.

**Spec:** `docs/superpowers/specs/2026-12-03-map-and-eta-design.md` (cùng quy ước: `docs/CONVENTIONS.md`, `docs/07-TECH-STACK.md`).

## Global Constraints

- 3 lớp `Controller → Service → Repository` (backend), `Page/Component → Hook → Service → src/api/client` (frontend); không `any`.
- **Mã lỗi chỉ lấy từ `05-API-SPEC.md` §1.2.** Plan này thêm đúng một mã mới: `SERVICE_UNAVAILABLE` (`503`) — phải ghi vào docs ở Task 1 trước khi dùng; `FBus.Tests/Common/ErrorCodesTests` cập nhật theo.
- Khóa OpenRouteService nằm ở `backend/FBus.Api/.env` (`OpenRouteService:ApiKey`), **không commit**; `.env.example` chỉ có dòng mẫu đã comment.
- Gọi dịch vụ ngoài: timeout **10 giây**, lỗi/timeout/thiếu khóa ⇒ `503 SERVICE_UNAVAILABLE` với câu tiếng Việt; **không** gọi dịch vụ ngoài trong request của sinh viên.
- Bản đồ luôn hiện chú thích `© OpenStreetMap contributors` và gửi referrer bình thường (`strict-origin-when-cross-origin`).
- Thời gian qua `TimeProvider`; giờ hiển thị theo giờ Việt Nam (`+07:00`).
- Chuỗi hiển thị tiếng Việt qua `ERROR_MESSAGES[code]`; thuật ngữ "dự kiến", không dùng "chính xác".
- CI mỗi PR: `git add -A && node scripts/tree.mjs`, `dotnet format backend --verify-no-changes --no-restore`, `dotnet build backend --no-restore`, `dotnet test backend --no-build`, `cd frontend && npm run lint && npm run typecheck && npm run format:check && npm run build && npm run test:e2e`.

## Review Focus

1. **OpenRouteService treo hoặc lỗi** ⇒ trả `503` trong ≤ 10 giây, không treo 100 giây (Task 4).
2. **Đảo vĩ độ/kinh độ** (TP.HCM ≈ vĩ độ 10, kinh độ 106): chỉ kiểm khoảng hợp lệ `[-90,90]`/`[-180,180]` và "cùng có hoặc cùng không"; ghi chú rõ trên form (Task 3, 7).
3. **Đổi tọa độ trạm** ⇒ tuyến cũ bị xóa, giờ đến dự kiến biến mất cho tới khi tính lại (Task 3, 5).
4. **Trạm chưa có tuyến** ⇒ `estimatedArrivalTime = null`, UI ẩn dòng giờ đến và nút "Xem tuyến" thay vì báo lỗi (Task 5, 6).
5. **Ô bản đồ bị chặn hoặc offline** ⇒ trang vẫn dùng được; E2E không được gọi mạng thật (chặn `tile.openstreetmap.org`) (Task 6).

---

## Task 1: Docs — tọa độ, tuyến, giờ đến, mã lỗi `SERVICE_UNAVAILABLE` (PR docs-only, `Related #N`)

**Files:** Modify `docs/02-BUSINESS-RULES.md` (thêm `BR-28`), `docs/04-DATA-DICTIONARY.md`, `docs/05-API-SPEC.md`, `docs/06-PLAN.md`, `docs/08-MAIN-FEATURES.md` (thêm `F-21`), `docs/TREE.md`; commit luôn file spec và plan này.

**Interfaces:** Produces — các Task sau đọc docs đã merge. Bắt buộc có:
- `04`: `stops.latitude`, `stops.longitude` (`DOUBLE`, nullable, cùng null hoặc cùng có, khoảng hợp lệ); bảng `stop_routes(stop_id PK/FK, distance_meters INT, duration_seconds INT, geometry TEXT GeoJSON LineString, source VARCHAR(30), computed_at TIMESTAMPTZ)`.
- `05`: §1.2 thêm `503 SERVICE_UNAVAILABLE`; `GET /stops` (+ `latitude`, `longitude`); `GET /stops/routes`; `POST /admin/stops/{stopId}/route/refresh`; `PATCH/POST /admin/stops` nhận tọa độ; `GET /trips` thêm `estimatedArrivalTime`.
- `02` `BR-28`: giờ đến dự kiến = giờ khởi hành + thời gian tuyến lưu (lúc đường thoáng); thiếu tuyến thì không có; đổi tọa độ xóa tuyến.

- [ ] **Step 1:** Sửa các file trên cho khớp nhau (một khái niệm một chỗ định nghĩa, nơi khác trỏ `BR-28`).
- [ ] **Step 2:** `git add -A && node scripts/tree.mjs && node scripts/tree.mjs --check` → `docs/TREE.md khớp với repo.`
- [ ] **Step 3: Commit** `docs: add stop coordinates, stored routes, estimated arrival and SERVICE_UNAVAILABLE`

---

## Task 2: Schema — tọa độ trạm và bảng `stop_routes`

**Files:** Modify `backend/FBus.Api/Infrastructure/Entities/Stop.cs`, `Infrastructure/Configurations/StopConfiguration.cs`, `Infrastructure/AppDbContext.cs`; Create `Infrastructure/Entities/StopRoute.cs`, `Infrastructure/Configurations/StopRouteConfiguration.cs`, migration `AddStopCoordinatesAndRoutes` (`--output-dir Infrastructure/Migrations`); Test `backend/FBus.Tests/Infrastructure/SchemaConstraintsTests.cs`.

**Interfaces:** Produces `Stop.Latitude/Longitude : double?`; `StopRoute { Guid StopId; int DistanceMeters; int DurationSeconds; string Geometry; string Source; DateTimeOffset ComputedAt; Stop Stop }`; `AppDbContext.StopRoutes`. Check constraints: `(latitude IS NULL) = (longitude IS NULL)`, `latitude BETWEEN -90 AND 90`, `longitude BETWEEN -180 AND 180`. Seeder giữ tọa độ `null` (admin nhập; không seed số chưa kiểm chứng).

- [ ] **Step 1: Failing tests** (`SchemaConstraintsTests`): `Stops_LatitudeWithoutLongitude_ThrowsCheckViolation`, `Stops_CoordinatesOutOfRange_ThrowsCheckViolation`, `Stops_NullCoordinates_Allowed`, `StopRoutes_OnePerStop_DuplicateThrowsUniqueViolation`, `StopRoutes_DeleteStop_Restricted`.
- [ ] **Step 2:** `dotnet test backend --filter SchemaConstraintsTests` → FAIL (không biên dịch).
- [ ] **Step 3:** Implement entity/config/DbContext; `dotnet ef migrations add AddStopCoordinatesAndRoutes --project backend/FBus.Api --output-dir Infrastructure/Migrations`.
- [ ] **Step 4:** cùng lệnh → PASS; `dotnet test backend` toàn bộ vẫn xanh.
- [ ] **Step 5: Commit** `feat(db): add stop coordinates and stop_routes table`

---

## Task 3: API trạm — nhận và trả tọa độ

**Files:** Modify `Features/Stops/Dtos/{CreateStopRequest,UpdateStopRequest,StopResponse}.cs`, `Features/Stops/Services/StopService.cs`, `Features/Stops/Repositories/StopRepository.cs`; Test `backend/FBus.Tests/Features/Stops/StopsIntegrationTests.cs`.

**Interfaces:** `CreateStopRequest`/`UpdateStopRequest` thêm `double? Latitude = null, double? Longitude = null`; `StopResponse` thêm `double? Latitude, double? Longitude`; `StopRepository.DeleteRouteAsync(Guid stopId, CancellationToken ct)`. Trong `UpdateStopAsync`: chỉ một trong hai tọa độ ⇒ `400 VALIDATION_ERROR`; ngoài khoảng ⇒ `400`; tọa độ **thực sự đổi** ⇒ xóa `StopRoute` của trạm trong cùng lần lưu. Gửi `null` cả hai nghĩa là không đổi (xóa tọa độ không hỗ trợ).

- [ ] **Step 1: Failing tests:** `CreateStop_WithCoordinates_ReturnsThem`, `CreateStop_OnlyLatitude_Returns400`, `UpdateStop_CoordinatesOutOfRange_Returns400`, `UpdateStop_ChangedCoordinates_DeletesStaleRoute`, `UpdateStop_SameCoordinates_KeepsRoute`, `GetStops_ReturnsCoordinates`.
- [ ] **Step 2:** `dotnet test backend --filter StopsIntegrationTests` → FAIL.
- [ ] **Step 3:** Implement trong 3 lớp.
- [ ] **Step 4:** → PASS.
- [ ] **Step 5: Commit** `feat(stops): accept and return stop coordinates`

---

## Task 4: Routing — OpenRouteService, tính lại tuyến, danh sách tuyến

**Files:** Create `Features/Routing/{Dtos/RoutingDtos.cs, Services/IRouteProvider.cs, Services/OpenRouteServiceClient.cs, Services/RoutingService.cs, Repositories/RoutingRepository.cs, Controllers/RoutingController.cs, Options/OpenRouteServiceOptions.cs}`; Modify `Common/ErrorCodes.cs` (`ServiceUnavailable = "SERVICE_UNAVAILABLE"` → `503`), `Common/ErrorHandlingMiddleware.cs` (ánh xạ), `Program.cs` (DI + `AddHttpClient`, `Timeout = 10s`), `backend/FBus.Api/.env.example`; Tests `FBus.Tests/Features/Routing/{RoutingIntegrationTests.cs, OpenRouteServiceClientTests.cs}`, `FBus.Tests/Common/ErrorCodesTests.cs`.

**Interfaces:**
- `interface IRouteProvider { Task<RouteResult> GetRouteAsync(GeoPoint from, GeoPoint to, CancellationToken ct); }`, `record GeoPoint(double Lat, double Lng)`, `record RouteResult(int DistanceMeters, int DurationSeconds, IReadOnlyList<double[]> Coordinates)` (`[lng, lat]`), ném `RouteProviderUnavailableException` khi lỗi.
- `RoutingService.RefreshStopRouteAsync(Guid stopId, ct) -> Task<StopRouteResponse>`; `GetAllAsync(ct) -> Task<IReadOnlyList<StopRouteResponse>>`; `record StopRouteResponse(Guid StopId, int DistanceMeters, int DurationSeconds, IReadOnlyList<double[]> Geometry, DateTimeOffset ComputedAt)`.
- Endpoints: `GET /api/v1/stops/routes` (`STUDENT/COORDINATOR/ADMIN`), `POST /api/v1/admin/stops/{stopId:guid}/route/refresh` (`ADMIN`).
- `OpenRouteServiceClient`: `POST {BaseUrl}/v2/directions/driving-car/geojson`, header `Authorization: <ApiKey>`, body `{"coordinates":[[lng,lat],[lng,lat]]}`; đọc `features[0].properties.summary.{distance,duration}` và `features[0].geometry.coordinates`. `BaseUrl` cấu hình được, mặc định `https://api.heigit.org/openrouteservice` (không có `/` ở cuối; trang quản lý khóa của ORS thông báo địa chỉ cũ `api.openrouteservice.org` đã bị ngừng dùng). Đường gọi đầy đủ: `{BaseUrl}/v2/directions/driving-car/geojson`. Khóa dạng `ey…` do HeiGIT cấp; nếu địa chỉ mới trả `401/403` thì ghi lại mã lỗi và dừng để hỏi, không đoán.
- Trạm nguồn phải ngoài trường **và** có tọa độ; điểm đích là trạm trường đang hoạt động có tọa độ; thiếu ⇒ `400 VALIDATION_ERROR`; không thấy trạm ⇒ `404`.

- [ ] **Step 1: Failing tests:** `Refresh_WithoutToken_Returns401`, `Refresh_NonAdmin_Returns403`, `Refresh_UnknownStop_Returns404`, `Refresh_CampusStopOrNoCoordinates_Returns400`, `Refresh_Success_StoresRouteAndReplacesOldOne` (fake `IRouteProvider`), `Refresh_ProviderUnavailable_Returns503ServiceUnavailable`, `GetStopRoutes_ReturnsStoredRoutesForAllRoles`; `OpenRouteServiceClientTests`: `ParsesSummaryAndGeometry`, `Http429Or500_ThrowsProviderUnavailable`, `TimeoutOrMissingApiKey_ThrowsProviderUnavailable`; `ErrorCodesTests` có `SERVICE_UNAVAILABLE`.
- [ ] **Step 2:** `dotnet test backend --filter "Routing|ErrorCodes"` → FAIL.
- [ ] **Step 3:** Implement; `RoutingService` bắt `RouteProviderUnavailableException` → `AppException(ErrorCodes.ServiceUnavailable, "Dịch vụ tính đường tạm thời không khả dụng, vui lòng thử lại sau.")`. Test dùng `ConfigureTestServices` thay `IRouteProvider` bằng fake; không gọi mạng thật.
- [ ] **Step 4:** → PASS; `dotnet format backend --verify-no-changes --no-restore`.
- [ ] **Step 5: Commit** `feat(routing): refresh stop routes via OpenRouteService and list stored routes`

---

## Task 5: Giờ đến dự kiến trong tra cứu chuyến

**Files:** Modify `Features/Trips/Dtos/TripSummaryResponse.cs` (thêm `DateTimeOffset? EstimatedArrivalTime = null` ở cuối), `Features/Trips/Repositories/TripRepository.cs` (`SearchAsync`: nối `stop_routes` theo trạm ngoài trường — `Direction == TO_CAMPUS ? OriginStopId : DestinationStopId`), Test `backend/FBus.Tests/Features/Trips/TripsIntegrationTests.cs`.

**Interfaces:** `estimatedArrivalTime = departureTime + stop_routes.duration_seconds`; chỉ `SearchAsync` điền (các phản hồi admin khác để `null`). Không thêm truy vấn theo từng chuyến (N+1): một lượt nối.

- [ ] **Step 1: Failing tests:** `SearchTrips_StopWithRoute_ReturnsEstimatedArrival` (cả `TO_CAMPUS` và `FROM_CAMPUS`), `SearchTrips_StopWithoutRoute_ReturnsNullEstimatedArrival`, `SearchTrips_AfterCoordinatesChange_ArrivalDisappears`.
- [ ] **Step 2:** `dotnet test backend --filter TripsIntegrationTests` → FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** `dotnet test backend` → PASS (test cũ vẫn xanh).
- [ ] **Step 5: Commit** `feat(trips): estimated arrival time from stored stop routes`

---

## Task 6: Frontend — bản đồ tuyến và giờ đến cho sinh viên

**Files:** `npm install leaflet react-leaflet` + `npm install -D @types/leaflet` (dependency đã được duyệt trong spec); `npm run gen:api` (API đang chạy); Create `frontend/src/shared/components/RouteMap.tsx`, `features/trips/components/TripRouteDialog.tsx`, `features/trips/hooks/useStopRoutes.ts`; Modify `features/trips/components/TripCard.tsx`, `features/trips/services/trip.service.ts` (+ `getStopRoutes`), `features/trips/types.ts` (`estimatedArrivalTime`), `frontend/index.html` (`<meta name="referrer" content="strict-origin-when-cross-origin">`), `frontend/e2e/student-trips.spec.ts`.

**Interfaces:** `RouteMap({ stops: { id, name, latitude, longitude, isCampus }[], routes: StopRoute[], highlightStopId?: string })` — marker trạm, đường vẽ nét liền, chú thích OSM, ô bản đồ từ `https://tile.openstreetmap.org/{z}/{x}/{y}.png`. `TripCard` hiện "Dự kiến đến HH:mm" và nút **"Xem tuyến"** chỉ khi chuyến có `estimatedArrivalTime` và trạm có tọa độ + tuyến; dialog hiện bản đồ, khoảng cách (km) và thời gian dự kiến.

- [ ] **Step 1: Failing E2E** (`student-trips.spec.ts`, desktop + mobile; chặn mọi request tới `tile.openstreetmap.org`): chuyến có giờ đến ⇒ thấy "Dự kiến đến"; bấm "Xem tuyến" ⇒ dialog có `.leaflet-container`, đủ marker (`.leaflet-marker-icon` = số trạm) và một đường vẽ (`path.leaflet-interactive`), có chữ "OpenStreetMap"; chuyến không có giờ đến ⇒ **không** có "Dự kiến đến" và **không** có nút "Xem tuyến".
- [ ] **Step 2:** `npm run test:e2e -- e2e/student-trips.spec.ts` → FAIL.
- [ ] **Step 3:** Implement (CSS Leaflet nhập một lần; sửa lỗi biểu tượng marker mặc định của Leaflet khi bundler không kèm ảnh — dùng `L.divIcon` hoặc import ảnh).
- [ ] **Step 4:** `npm run lint && npm run typecheck && npm run format:check && npm run build && npm run test:e2e` → PASS.
- [ ] **Step 5: Commit** `feat(ui): route map dialog and estimated arrival on trip cards`

---

## Task 7: Frontend — admin nhập tọa độ và tính lại tuyến

**Files:** Modify `features/stops/components/{CreateStopDialog,EditStopDialog}.tsx`, `features/stops/pages/AdminStopsPage.tsx`, `features/stops/services/stop.service.ts`, `features/stops/hooks/` (thêm `useRefreshStopRoute.ts`), `shared/errorMessages.ts` (`SERVICE_UNAVAILABLE`), `frontend/e2e/admin-stops.spec.ts`.

**Interfaces:** Hai ô số "Vĩ độ"/"Kinh độ" (gợi ý "TP.HCM khoảng 10.8, 106.7"); chỉ nhập một ô ⇒ lỗi tại client; nút **"Tính lại tuyến"** cho trạm ngoài trường **có tọa độ**, hiện "Chưa có tọa độ" khi thiếu; sau khi thành công hiện khoảng cách và thời gian của tuyến.

- [ ] **Step 1: Failing E2E** (`admin-stops.spec.ts`, desktop + mobile): nhập đủ tọa độ lưu thành công (body có `latitude/longitude`); nhập một ô ⇒ lỗi; "Tính lại tuyến" bị khóa khi chưa có tọa độ; thành công hiện km/phút; API trả `503` ⇒ hiện câu tiếng Việt từ `ERROR_MESSAGES`.
- [ ] **Step 2:** `npm run test:e2e -- e2e/admin-stops.spec.ts` → FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** cổng frontend đầy đủ → PASS.
- [ ] **Step 5: Commit** `feat(ui): admin stop coordinates and route refresh`

---

## Task 8: Kiểm tra cuối (không code mới)

- [ ] **Step 1:** Chạy toàn bộ cổng CI (Global Constraints) → 0 lỗi.
- [ ] **Step 2:** Chạy thử thật (API + web): admin nhập tọa độ 4 trạm, bấm "Tính lại tuyến" với khóa ORS thật, sinh viên mở `/trips` thấy giờ đến và bản đồ. Ghi lại ảnh/kết quả vào PR.
- [ ] **Step 3:** Tìm sót: `rg -n "ApiKey|api_key" backend frontend --glob '!*.example'` → không có khóa thật bị commit.

---

## Self-review

- **Spec coverage:** tọa độ (T2–3), tuyến lưu một lần và 503 (T4), giờ đến (T5), bản đồ sinh viên (T6), admin (T7), docs/mã lỗi mới (T1), không gọi ngoài ở đường sinh viên (T5 chỉ đọc DB).
- **Nhất quán tên:** `IRouteProvider`, `StopRoute`, `StopRouteResponse`, `EstimatedArrivalTime`, `SERVICE_UNAVAILABLE` dùng đồng nhất.
- **Chưa kiểm chứng (người làm phải xác nhận lúc làm):** dạng phản hồi thật của `api.heigit.org` với khóa của nhóm; chính sách ô OSM; cách sửa biểu tượng marker Leaflet với Vite.

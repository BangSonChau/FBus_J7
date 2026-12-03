# Gợi ý hành trình F-Bus + phương tiện công cộng (mức 1) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Trang `/journey` cho sinh viên: bấm điểm nhà trên bản đồ, thấy chuyến F-Bus còn ghế ở 2 trạm gần nhà nhất, đặt chỗ, và xem phần xe buýt/metro bằng khung Google Maps nhúng (có nút mở Google Maps dự phòng).

**Architecture:** Chỉ frontend, trong `frontend/src/features/trips/`. Hàm thuần (`journey.ts`) lo khoảng cách, chọn trạm, lọc chuyến, ghép địa chỉ Google; hook `useJourneyTrips` gọi `tripService.searchTrips` cho từng trạm; trang `JourneyPage` ghép `CoordinatePickerMap`, `TripCard` và `TransitEmbed`. Không endpoint mới, không khóa API, không billing.

**Tech Stack:** React 19, TypeScript strict, TanStack Query (`useQueries`), react-leaflet (đã có `CoordinatePickerMap`), shadcn/ui, Tailwind v4, Playwright (E2E + test hàm thuần).

**Spec:** `docs/superpowers/specs/2026-12-04-journey-suggestion-design.md`

## Global Constraints

- Không backend mới, không đổi `docs/05-API-SPEC.md`, không mã lỗi mới, không khóa API, không billing.
- Text giao diện **tiếng Việt**; lỗi đặt chỗ hiển thị bằng `getErrorMessage` (đã có), không hiển thị `error.message` thô.
- Không viết tay kiểu API; dùng `TripSummary`, `StopWithCoordinates`, `TripDirection` trong `features/trips/types.ts`. Số trong schema có thể là `number | string` ⇒ bọc `Number()` (xem `StudentTripsPage.tsx:45`).
- Điểm nhà **không** được lưu (không `localStorage`/`sessionStorage`), **không** gửi lên backend; query tìm chuyến chỉ có ngày, chiều, trạm.
- Google chỉ được tải sau khi sinh viên bấm "Xem đường đi công cộng"; địa chỉ khung nhúng và đường dẫn mở Google Maps có đúng dạng:
  - Khung: `https://www.google.com/maps/embed?origin=mfe&pb=!1m10!4m9!3e3!4m3!3m2!1d{latĐi}!2d{lngĐi}!4m3!3m2!1d{latĐến}!2d{lngĐến}`
  - Mở Google Maps: `https://www.google.com/maps/dir/?api=1&origin={latĐi},{lngĐi}&destination={latĐến},{lngĐến}&travelmode=transit`
- Múi giờ: mọi so sánh giờ dùng Asia/Ho_Chi_Minh (UTC+7), không phụ thuộc múi giờ trình duyệt.
- Hằng số: số trạm gợi ý `2`, ngưỡng "xa trạm" `25` km, khóa danh sách `T − 12` giờ.
- Tính năng trong `features/trips/` không import từ tính năng khác (đặt chung vào `src/shared/` khi ≥ 2 tính năng dùng).
- CI: `npm run lint && npm run typecheck && npm run format:check && npm run build && npm run test:e2e` phải qua.

## Review Focus

Các trường hợp spec ngầm đòi mà không tiêu chí nào nhắc; mỗi dòng có test gắn ở task sở hữu.

- Điểm nhà ở xa mọi trạm (> 25 km): vẫn hiện 2 trạm gần nhất kèm lời nhắn "điểm này khá xa các trạm", không báo lỗi (Task 1: `isFarFromStops`; Task 2: hiện lời nhắn).
- Máy tính sinh viên đặt múi giờ khác Việt Nam: giờ "đi từ lúc" vẫn hiểu theo giờ Việt Nam (Task 1: `toVnDate`).
- Mọi chuyến của trạm đều không hợp lệ (hết ghế, đã chốt, trong vòng 12 giờ, trước giờ đi): hiện "Chưa có chuyến F-Bus phù hợp", nút Google Maps vẫn dùng được (Task 1: `pickJourneyTrip` trả `null`; Task 2: trạng thái rỗng).
- Trạm thiếu tọa độ hoặc ít hơn 2 trạm có tọa độ: bỏ qua trạm thiếu, hiện số có, không có trạm nào thì báo rõ (Task 1: `nearestStops`; Task 2: thông báo).
- Quyền riêng tư: chưa bấm "Xem đường đi công cộng" thì không có iframe và không có request nào tới `google.com`; query tìm chuyến không chứa tọa độ nhà (Task 2).

## File Structure

- Create `frontend/src/features/trips/journey.ts`: hàm thuần (không React).
- Create `frontend/src/features/trips/hooks/useJourneyTrips.ts`: tìm chuyến cho nhiều trạm.
- Create `frontend/src/features/trips/components/TransitEmbed.tsx`: nút + khung nhúng + đường dẫn dự phòng.
- Create `frontend/src/features/trips/components/JourneyStopCard.tsx`: một trạm gợi ý (thẻ chuyến + công cộng).
- Create `frontend/src/features/trips/pages/JourneyPage.tsx`: trang.
- Modify `frontend/src/app/router.tsx` (route `/journey`) và `frontend/src/shared/layouts/StudentLayout.tsx` (mục menu).
- Create `frontend/e2e/journey-helpers.spec.ts` (hàm thuần) và `frontend/e2e/journey.spec.ts` (trang).
- Modify `docs/08-MAIN-FEATURES.md`.

---

### Task 1: Hàm thuần `journey.ts`

**Files:**
- Create: `frontend/src/features/trips/journey.ts`
- Test: `frontend/e2e/journey-helpers.spec.ts` (dùng `test`/`expect` từ `@playwright/test`, không dùng `page`; import trực tiếp `../src/features/trips/journey`)

**Interfaces:**
- Produces (Task 2 dùng đúng các tên này):
  ```ts
  export interface LatLng { latitude: number; longitude: number }
  export const JOURNEY_STOP_COUNT = 2
  export const FAR_FROM_STOPS_KM = 25
  export function haversineKm(a: LatLng, b: LatLng): number
  export function nearestStops<T extends LatLng>(home: LatLng, stops: readonly T[], count?: number): Array<{ stop: T; distanceKm: number }>
  export function isFarFromStops(distanceKm: number): boolean
  export function toVnDate(date: string, time: string): Date
  export function pickJourneyTrip(trips: readonly TripSummary[], now: Date, notBefore: Date): TripSummary | null
  export function buildTransitEmbedUrl(origin: LatLng, destination: LatLng): string
  export function buildTransitLink(origin: LatLng, destination: LatLng): string
  ```
- Consumes: `TripSummary` từ `./types` (import type).

- [ ] **Step 1: Viết test thất bại** trong `journey-helpers.spec.ts`
  - `haversineKm_CampusToVinhomes_AboutTwoPointFourKm`: `haversineKm({latitude:10.8411,longitude:106.8098},{latitude:10.8425,longitude:106.8321})` `toBeCloseTo(2.44, 1)`; cùng một điểm ⇒ `0`.
  - `nearestStops_ThreeStops_ReturnsTwoNearestAscending`: home `{10.8425,106.8321}`; stops Vinhomes `{10.8425,106.8321}`, GTVT `{10.85,106.84}`, KTX `{10.878,106.806}` ⇒ thứ tự Vinhomes, GTVT, `distanceKm` tăng dần, KTX không có mặt.
  - `nearestStops_FewerStopsThanCount_ReturnsAll` (1 trạm ⇒ 1 phần tử) và `nearestStops_NoStops_ReturnsEmpty` (`[]`).
  - `isFarFromStops_Threshold`: `isFarFromStops(25)` là `false`, `isFarFromStops(25.01)` là `true`.
  - `toVnDate_SevenThirtyVietnam_IsZeroThirtyUtc`: `toVnDate('2026-12-05','07:30').toISOString()` bằng `'2026-12-05T00:30:00.000Z'`.
  - `pickJourneyTrip`: dùng `now = new Date('2026-12-05T00:00:00Z')`, `notBefore = toVnDate('2026-12-06','00:00')`, chuyến dựng bằng hàm trợ giúp trong file test (ép kiểu `TripSummary`). Các ca: (a) chọn chuyến `OPEN`, còn ghế, **sớm nhất** trong nhiều chuyến hợp lệ; (b) bỏ chuyến `availableSeats = 0`, bỏ `LOCKED`, bỏ `CANCELLED`; (c) với `notBefore = toVnDate('2026-12-05','00:00')`, bỏ chuyến khởi hành `2026-12-05T08:00:00+07:00` (`T − 12h` đã qua, dù `OPEN` còn ghế và sau `notBefore`) và chọn chuyến `2026-12-06T06:00:00+07:00`; (d) `notBefore = toVnDate('2026-12-06','06:30')` bỏ chuyến 06:00 và chọn chuyến 07:00; (e) không chuyến nào hợp lệ ⇒ `null`; (f) danh sách rỗng ⇒ `null`.
  - `buildTransitEmbedUrl_Exact`: `buildTransitEmbedUrl({latitude:10.8411,longitude:106.8099},{latitude:10.7769,longitude:106.7009})` bằng `https://www.google.com/maps/embed?origin=mfe&pb=!1m10!4m9!3e3!4m3!3m2!1d10.8411!2d106.8099!4m3!3m2!1d10.7769!2d106.7009`.
  - `buildTransitLink_Exact`: cùng hai điểm ⇒ `https://www.google.com/maps/dir/?api=1&origin=10.8411,106.8099&destination=10.7769,106.7009&travelmode=transit`.
  - `buildTransitUrls_LongCoordinates_RoundedToSixDecimals`: tọa độ `10.123456789` xuất hiện là `10.123457` (cả hai hàm).

- [ ] **Step 2: Chạy để thấy thất bại**
  Run: `cd frontend && npx playwright test e2e/journey-helpers.spec.ts`
  Expected: FAIL (không tìm thấy module `journey`).

- [ ] **Step 3: Cài đặt `journey.ts`** theo đúng chữ ký ở khối Interfaces.
  - `haversineKm`: công thức haversine, bán kính Trái Đất 6371 km.
  - `nearestStops`: sắp tăng theo khoảng cách, cắt `count` (mặc định `JOURNEY_STOP_COUNT`).
  - `toVnDate`: `new Date(`${date}T${time}:00+07:00`)`.
  - `pickJourneyTrip`: điều kiện `status === 'OPEN'`, `availableSeats > 0`, `departureTime − 12 giờ > now`, `departureTime ≥ notBefore`; trả chuyến có `departureTime` sớm nhất, không có thì `null`.
  - Hai hàm ghép địa chỉ dùng chung một hàm làm tròn 6 chữ số thập phân (`Number(value.toFixed(6))`).

- [ ] **Step 4: Chạy để thấy thành công**
  Run: `cd frontend && npx playwright test e2e/journey-helpers.spec.ts`
  Expected: PASS (mọi ca ở Step 1).

- [ ] **Step 5: Commit**
  ```bash
  git add frontend/src/features/trips/journey.ts frontend/e2e/journey-helpers.spec.ts
  git commit -m "feat(journey): pure helpers for nearest stops, trip eligibility and Google URLs"
  ```

---

### Task 2: Hook, component, trang, route và menu

**Files:**
- Create: `frontend/src/features/trips/hooks/useJourneyTrips.ts`, `components/TransitEmbed.tsx`, `components/JourneyStopCard.tsx`, `pages/JourneyPage.tsx`
- Modify: `frontend/src/app/router.tsx`, `frontend/src/shared/layouts/StudentLayout.tsx`
- Test: `frontend/e2e/journey.spec.ts`

**Interfaces:**
- Consumes: mọi hàm ở Task 1; `useActiveStops`, `useBookTrip`, `tripService.searchTrips`, `TripCard` (`onBook(trip, joinWaitlistIfFull)`), `CoordinatePickerMap` (`onPick(lat, lng)`, `referenceStops`), `getErrorMessage`, `formatLocalDateInput`, `formatTimeVN` (dùng `formatTimeVN(new Date().toISOString())` cho giờ mặc định).
- Produces:
  ```ts
  // hooks/useJourneyTrips.ts
  export function useJourneyTrips(args: { date: string; direction: TripDirection; stopIds: string[] }): UseQueryResult<TripSummary[]>[]
  // components/TransitEmbed.tsx
  export function TransitEmbed(props: { origin: LatLng; destination: LatLng; label: string }): JSX.Element
  // components/JourneyStopCard.tsx
  export function JourneyStopCard(props: { stopName: string; distanceKm: number; trip: TripSummary | null; loading: boolean; origin: LatLng; destination: LatLng; isBooking: boolean; onBook: (trip: TripSummary, join: boolean) => void }): JSX.Element
  ```

- [ ] **Step 1: Viết test thất bại** trong `journey.spec.ts`
  Chuẩn bị chung: chặn `**/*tile.openstreetmap.org/**` (như `student-trips.spec.ts:320`); chặn và đếm `**/www.google.com/maps/embed**` bằng `route.fulfill` trang HTML rỗng; `loginAs(page,'STUDENT')`; `mockApi(page,'/stops', …)` với 4 trạm có tọa độ: trường `{10.8411,106.8098}`, Vinhomes `{10.8425,106.8321}` (đứng đầu danh sách ngoài trường ⇒ bản đồ căn giữa tại đây), DH_GTVT `{10.85,106.84}`, KTX `{10.878,106.806}`; `page.route('**/api/v1/trips?*')` lọc theo `Direction`/`OriginStopId`/`DestinationStopId` như `student-trips.spec.ts:135`; mọi chuyến dùng ngày cách hôm nay 3 ngày (tránh dính `T − 12h`). Bấm vào giữa bản đồ (`page.locator('.leaflet-container').click()`) để đặt nhà ≈ tọa độ Vinhomes.
  - `journey_BeforePickingHome_AsksToPickAndShowsNoResults`: vào `/journey`, thấy lời nhắc bấm bản đồ, không có thẻ trạm, **không có iframe**, đếm request `google.com/maps/embed` bằng `0`.
  - `journey_FromCampus_ShowsTwoNearestStopsWithEligibleTripsOnly`: chiều "Từ trường về nhà" (mặc định); sau khi bấm bản đồ thấy thẻ Vinhomes và DH_GTVT, **không** thấy KTX; mỗi thẻ chỉ có chuyến hợp lệ sớm nhất (mock thêm chuyến hết ghế, chuyến `LOCKED`, chuyến sớm hơn giờ "đi từ lúc"; chúng không hiện); thấy "Dự kiến đến hh:mm" của chuyến hiện; query tìm chuyến có `Direction=FROM_CAMPUS` và `DestinationStopId` đúng từng trạm, và **không** khóa nào chứa tọa độ nhà (`Latitude`/`Longitude`/`lat`/`lng` đều vắng).
  - `journey_ToCampus_UsesOriginStopIdAndOriginIsHome`: đổi sang "Từ nhà đến trường"; query có `Direction=TO_CAMPUS` và `OriginStopId`; sau khi mở khung công cộng, `href` của đường dẫn dự phòng có `destination=` bằng tọa độ trạm và `origin=` là tọa độ nhà.
  - `journey_OpenTransitEmbed_LoadsIframeOnlyAfterClick`: bấm "Xem đường đi công cộng" ở thẻ Vinhomes ⇒ có đúng 1 iframe, `src` bắt đầu bằng `https://www.google.com/maps/embed?origin=mfe&pb=!1m10!4m9!3e3`, chứa `!1d10.8425!2d106.8321` (trạm là điểm đi ở chiều về nhà); đường dẫn "Mở trên Google Maps" nhìn thấy với `href` bắt đầu bằng `https://www.google.com/maps/dir/?api=1&origin=10.8425,106.8321` và kết thúc `&travelmode=transit`.
  - `journey_NoEligibleTrip_ShowsEmptyStateButKeepsGoogleLink`: trạm không có chuyến hợp lệ ⇒ thấy "Chưa có chuyến F-Bus phù hợp" và vẫn có nút "Xem đường đi công cộng".
  - `journey_NoStopHasCoordinates_ShowsExplanation`: mọi trạm `latitude: null` ⇒ thấy "Chưa có trạm nào có tọa độ", không có bản đồ chọn điểm lỗi.
  - `journey_BookTrip_UsesExistingBookingFlowAndShowsFeedback`: bấm "Đặt chỗ" ⇒ `POST /trips/{id}/bookings` với `joinWaitlistIfFull: false`, thấy thông báo "Đã có chỗ"; mock `409 TRIP_FULL` ⇒ thấy `ERROR_MESSAGES.TRIP_FULL`.
  - `journey_StudentNavigation_HasJourneyLink`: ở `/trips` có liên kết "Gợi ý hành trình" dẫn tới `/journey`.
  - `journey_PickedPointFarFromAllStops_ShowsFarHint`: bộ trạm mặc định; bấm nút thu nhỏ của Leaflet (`.leaflet-control-zoom-out`) 5 lần để bản đồ ở mức ~8 (mỗi điểm ảnh ≈ 600 m), rồi bấm vào `.leaflet-container` tại `position: { x: 40, y: 40 }` (cách trạm hàng chục km) ⇒ vẫn hiện đúng 2 thẻ trạm và thấy "Điểm này khá xa các trạm". Ca bấm giữa bản đồ ở `journey_FromCampus_…` thì **không** có lời nhắn này.

- [ ] **Step 2: Chạy để thấy thất bại**
  Run: `cd frontend && npx playwright test e2e/journey.spec.ts`
  Expected: FAIL (không có route `/journey`).

- [ ] **Step 3: `useJourneyTrips`** bằng `useQueries`, mỗi trạm một query `['trips','search', filters]` (cùng khóa với `useSearchTrips` để dùng chung cache), `filters` = `{ date, direction, destinationStopId: stopId }` khi `FROM_CAMPUS`, `{ date, direction, originStopId: stopId }` khi `TO_CAMPUS`; `queryFn` gọi `tripService.searchTrips`; `enabled: Boolean(date)`.

- [ ] **Step 4: `TransitEmbed`**: trạng thái mở/đóng nội bộ. Đóng: một nút "Xem đường đi công cộng". Mở: `<iframe>` cao cố định (≈ 360px, `loading="lazy"`, `title`={label}, `referrerPolicy="no-referrer"`, `className` theo Tailwind) với `src = buildTransitEmbedUrl(origin, destination)`, kèm đường dẫn `<a target="_blank" rel="noopener noreferrer">` "Mở trên Google Maps" tới `buildTransitLink(origin, destination)` luôn hiện cùng khung (kể cả khi khung chưa mở: hiện cạnh nút). Dòng chú thích nhỏ: "Thời gian do Google Maps hiển thị, chỉ để tham khảo."

- [ ] **Step 5: `JourneyStopCard`**: tiêu đề tên trạm + "cách nhà bạn khoảng X km (đường chim bay)"; khi `trip` có giá trị thì render `TripCard` (không truyền `onViewRoute`/`canViewRoute`), khi `loading` hiện "Đang tìm chuyến…", khi `trip === null` hiện "Chưa có chuyến F-Bus phù hợp"; luôn render `TransitEmbed`.

- [ ] **Step 6: `JourneyPage`** (export `JourneyPage`)
  - Trạng thái: `direction` (mặc định `FROM_CAMPUS`), `date` (`formatLocalDateInput(new Date())`), `time` (mặc định `formatTimeVN(new Date().toISOString())`), `home: LatLng | null` (không lưu đâu cả).
  - Đầu vào: chọn chiều bằng hai nút ("Từ trường về nhà", "Từ nhà đến trường"), ô ngày có nhãn "Ngày chạy", ô giờ có nhãn "Đi từ lúc".
  - Trạm khả dụng = trạm `isActive && !isCampus` có tọa độ hữu hạn (`Number()`); trường = trạm `isCampus` có tọa độ (nếu có). Nếu không có trạm khả dụng nào: hiện "Chưa có trạm nào có tọa độ", không dựng bản đồ chọn điểm.
  - `CoordinatePickerMap` với `referenceStops` là các trạm khả dụng, `latitude/longitude` của `home`.
  - Khi `home` có giá trị: `nearestStops(home, available)`; nếu khoảng cách nhỏ nhất `isFarFromStops` thì hiện "Điểm này khá xa các trạm"; gọi `useJourneyTrips`; với mỗi trạm `pickJourneyTrip(trips ?? [], new Date(), toVnDate(date, time))`.
  - Điểm đi/đến cho `TransitEmbed`: `FROM_CAMPUS` ⇒ `origin = trạm`, `destination = home`; `TO_CAMPUS` ⇒ `origin = home`, `destination = trạm`.
  - Dòng "Không dùng F-Bus": đường dẫn `buildTransitLink` giữa trường và nhà (đúng chiều), chỉ hiện khi có tọa độ trường.
  - Đặt chỗ: `useBookTrip`; thông báo thành công `role="status"` ("Đã có chỗ" / "Đang chờ #n") và lỗi `role="alert"` bằng `getErrorMessage`, cùng cách trình bày với `StudentTripsPage.tsx`.

- [ ] **Step 7: Route và menu**: thêm `<Route path="/journey" element={<JourneyPage />} />` vào nhóm sinh viên trong `router.tsx`; thêm mục "Gợi ý hành trình" (`to: '/journey'`, icon `MapPinned` của `lucide-react`) vào `STUDENT_NAV_ITEMS`.

- [ ] **Step 8: Chạy để thấy thành công**
  Run: `cd frontend && npx playwright test e2e/journey.spec.ts e2e/journey-helpers.spec.ts e2e/student-trips.spec.ts`
  Expected: PASS (kể cả test cũ của `student-trips`).

- [ ] **Step 9: Kiểm tra bằng trình duyệt thật** (khung Google không thể test E2E vì mock): chạy `npm run dev` và API, mở `/journey`, bấm một điểm ở TP.HCM, bấm "Xem đường đi công cộng", xác nhận khung hiện phương án xe buýt/metro. Nếu khung trống hoặc báo lỗi, ghi vào mô tả PR rằng chỉ còn đường dẫn dự phòng hoạt động.

- [ ] **Step 10: Commit**
  ```bash
  git add frontend/src frontend/e2e/journey.spec.ts
  git commit -m "feat(journey): journey suggestion page with nearest stops, booking and transit embed"
  ```

---

### Task 3: Tài liệu tính năng và kiểm tra cuối

**Files:**
- Modify: `docs/08-MAIN-FEATURES.md`, `docs/TREE.md` (tự sinh)

- [ ] **Step 1: Thêm tính năng `F-22` vào `docs/08-MAIN-FEATURES.md`**
  - Thêm một hàng vào bảng "Tính năng chính của Sinh viên (`STUDENT`)" theo đúng định dạng các hàng hiện có (cột: Mã, Tính năng chính, Mô tả, US/BR, API chính, Phase): `F-22` — "Gợi ý hành trình từ/đến nhà"; mô tả: bấm điểm nhà, hệ thống chọn 2 trạm gần nhất, hiện chuyến F-Bus còn ghế và đặt chỗ, phần xe buýt/metro xem bằng khung Google Maps nhúng hoặc nút mở Google Maps; không có tổng thời gian cả hành trình; `US-01`, không `BR` mới; API `GET /stops`, `GET /trips`, `POST /trips/{tripId}/bookings`; `Phase 4`.
  - Ở bảng "Tổng hợp phân bổ tính năng theo Phase", thêm `F-22` vào hàng Phase 4 (đổi nhãn "(bước 1)" thành phù hợp nếu cần).

- [ ] **Step 2: Cập nhật cây tệp và kiểm tra CI cục bộ**
  Run: `git add -A && node scripts/tree.mjs && git add docs/TREE.md` rồi `cd frontend && npm run lint && npm run typecheck && npm run format:check && npm run build && npm run test:e2e`
  Expected: tất cả PASS; nếu `format:check` lỗi, chạy `npm run format` rồi chạy lại.

- [ ] **Step 3: Commit, đẩy nhánh `feat/<số issue>-journey-suggestion`, mở PR Draft**
  ```bash
  git add docs/08-MAIN-FEATURES.md docs/TREE.md
  git commit -m "docs: add F-22 journey suggestion feature"
  git push -u origin HEAD
  gh pr create --draft --title "feat(journey): journey suggestion page (level 1)" --body "Closes #<số issue>. Frontend only; Google Maps embed is unofficial, fallback link included."
  ```
  Số issue do trưởng nhóm tạo bằng `/fbus-plan` sau khi duyệt plan này.

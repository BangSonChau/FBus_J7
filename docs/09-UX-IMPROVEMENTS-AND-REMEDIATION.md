# 09. UX IMPROVEMENTS & REMEDIATION PLAN — Kế hoạch Khắc phục & Hoàn thiện Hệ thống (`FBus_J7`)

> Tài liệu tổng hợp các điểm cần chỉnh sửa để nâng cao trải nghiệm người dùng trên giao diện hiện có, bổ sung chức năng xóa hiển thị lịch sử vé, hoàn thiện hệ thống thông báo In-app (`BR-23`, `BR-24`) và khép kín các tính năng còn thiếu ở Phase 2 & Phase 3 theo [`06-PLAN.md`](06-PLAN.md) và [`08-MAIN-FEATURES.md`](08-MAIN-FEATURES.md).

---

## 1. Các quyết định thiết kế đã chốt

1. **Không phân trang (No Pagination):** Các màn hình danh sách hiện tại (`GET /trips`, `GET /bookings/my`, `GET /stops`, `GET /notifications/my`) giữ nguyên trả toàn bộ danh sách phù hợp, không thêm phân trang.
2. **Lịch trình giờ chạy linh hoạt theo từng trạm & chiều, có kiểm soát khung giờ Slot (`BR-03`, `BR-09`, `BR-10`):**
   - Trong thực tế vận hành F-BUS (ví dụ Tuyến 1 chiều vô trường chạy `06:20, 06:40, 08:10, 09:20, 09:40, 11:50, 13:50, 17:30`, chiều về `06:30, 06:50, 08:20...`; Tuyến 2 chạy `06:30, 08:30, 10:10, 12:10, 14:30...`), **giờ khởi hành khác nhau giữa các trạm và giữa chiều đi – chiều về**.
   - **Lịch 4 ca học chuẩn ĐH FPT lưu trong cấu hình Backend (`appsettings.json`, không thêm bảng DB):**
     - `SLOT_1_MORNING`: `07:00 – 09:15` | `SLOT_2_MORNING`: `09:30 – 11:45` | `SLOT_3_AFTERNOON`: `12:30 – 14:45` | `SLOT_4_EVENING`: `15:00 – 17:15`.
   - **Kiểm soát giờ không được quá sớm hoặc quá trễ (`POST /admin/trips` & `OpenTripForm`):**
     - `TO_CAMPUS` (từ trạm khác đến FPT — trễ nhất 30p trước giờ vào slot): chỉ cho phép trong `[slotStart - 90 phút, slotStart - 30 phút]` (vd Slot 1: `05:30–06:30`, Slot 2: `08:00–09:00`, Slot 3: `11:00–12:00`, Slot 4: `13:30–14:30`).
     - `FROM_CAMPUS` (từ FPT về trạm — sớm nhất 15p sau khi kết thúc slot, trễ nhất 60p): chỉ cho phép trong `[slotEnd + 15 phút, slotEnd + 60 phút]` (vd Slot 1: `09:30–10:15`, Slot 2: `12:00–12:45`, Slot 3: `15:00–15:45`, Slot 4: `17:30–18:15`).
     - Sai khung giờ hợp lệ của Slot đã chọn → trả `400 VALIDATION_ERROR`.
     - *(Ghi chú đồng bộ PR `#64` trên `main`: cần bỏ tùy chọn nhập mã slot tự do `__CUSTOM__` ở `OpenTripForm`, bỏ ghi giờ cứng `(06:30)`/`(13:00)` khỏi `SLOT_OPTIONS`, và không tự ghi đè giờ Admin đang nhập).*
   - **`slotKey` dùng để gom 4 ca học** ở tầng nghiệp vụ nhằm chặn đặt trùng 2 chuyến sát giờ cùng ca (`BR-09`, ví dụ đặt `06:20` thì không đặt thêm `06:40`, nhưng đổi sang `06:40` được theo `BR-10`).
   - **Giao diện Sinh viên (`/trips`)** không dùng dropdown 4 nhãn `"Slot 1 · Sáng sớm..."` gây hiểu lầm mọi trạm chạy cùng giờ; thay bằng hiển thị và lọc nhanh theo **giờ khởi hành thực tế** rút động từ các chuyến đã mở của tuyến & chiều đang chọn.
3. **Xóa lịch sử vé chỉ trên giao diện (UI-only, không xóa dưới DB):**
   - Tại tab **Lịch sử (`HISTORY`)** ở `/my-tickets`, sinh viên có thể xóa/ẩn từng vé hoặc xóa toàn bộ danh sách đã qua **trên trình duyệt** (lưu `localStorage` gắn theo `userId`).
   - Không xóa bản ghi trong PostgreSQL và không thêm cột xóa dưới DB nhằm bảo toàn khóa ngoại `no_show_violations.booking_id` (`04-DATA-DICTIONARY.md` §2.5) và dữ liệu kiểm toán vi phạm 30 ngày (`BR-20`, `BR-21`).

---

## 2. Chi tiết các hạng mục cần khắc phục & bổ sung

### Hạng mục A — Cải thiện UX Tra cứu, Mở chuyến & Hiển thị Giờ chạy (`Phase 1 Polish`)

| Hạng mục | Vấn đề hiện tại | Hướng khắc phục | File liên quan dự kiến |
| :--- | :--- | :--- | :--- |
| **A1. Lọc giờ thực tế thay cho dropdown 4 slot cố định** | Dropdown `Khung slot` chỉ hiện `"Slot 1 · Sáng sớm"`… làm người dùng không biết giờ chạy thực tế và hiểu nhầm các trạm chạy cùng giờ | Bỏ dropdown 4 slot cố định trên `/trips`; thay bằng thanh chip **Giờ khởi hành** rút động từ kết quả `GET /trips` theo ngày + chiều + trạm đang chọn (vd `Tất cả giờ`, `06:20`, `06:40`, `08:10`...) | `frontend/src/features/trips/components/TripSearchFiltersBar.tsx`, `StudentTripsPage.tsx` |
| **A2. Làm nổi bật giờ khởi hành trên từng thẻ** | `departureTime` trên `TripCard` để nhỏ (`text-xs`) bên dưới, trong khi badge `"Slot 1 · Sáng"` nằm trên cùng | Đưa giờ khởi hành (`formatTimeVN(trip.departureTime)`) lên đầu `TripCard` với cỡ chữ lớn/đậm (`text-2xl font-bold tabular-nums`); bỏ badge `"Slot 1 · Sáng"` gây hiểu nhầm trên `TripCard` & `BookingCard` | `frontend/src/features/trips/components/TripCard.tsx`, `BookingCard.tsx` |
| **A3. Form Admin kiểm soát khung giờ Slot & giữ giờ nhập tự do** | `OpenTripForm` tự ghi đè giờ về `defaultTime` cố định khi đổi slot, cho nhập `__CUSTOM__` tự do và chưa chặn giờ sớm/trễ quá so với giờ học FPT | Bỏ `__CUSTOM__` và giữ đúng 4 `slotKey` ca học; không tự ghi đè giờ khi Admin đã nhập; hiển thị rõ khoảng giờ hợp lệ của `(slotKey, direction)` (`TO_CAMPUS`: `[slotStart - 90p, slotStart - 30p]`; `FROM_CAMPUS`: `[slotEnd + 15p, slotEnd + 60p]`); kiểm tra chặt ở cả `OpenTripForm` và `TripService.CreateTripAsync` (`appsettings.json`); cập nhật `DatabaseSeeder` mẫu lệch giờ theo 2 chiều | `OpenTripForm.tsx`, `types.ts`, `TripService.cs`, `appsettings.json`, `DatabaseSeeder.cs` |
| **A4. Trạng thái trống ngày hôm nay & Khóa `T - 12h`** | Mở `/trips` mặc định chọn `Hôm nay` thường trống (vì seed mẫu ở `today + 3` và chuyến trong ngày đã qua mốc `T - 12h`); chuyến còn `< 12h` vẫn cho bấm rồi mới báo lỗi | Trong empty state khi `date === today`, thêm nút chuyển nhanh sang ngày có chuyến sắp tới; trên `TripCard`, disable nút **Đặt chỗ** kèm nhãn `"Đã chốt (< 12h)"` nếu `now >= T - 12h`; thêm nút đóng (`×`) cho banner thông báo kết quả/lỗi | `frontend/src/features/trips/pages/StudentTripsPage.tsx`, `TripCard.tsx` |

---

### Hạng mục B — Nút Xóa Lịch Sử Đã Qua Trên Giao Diện (`/my-tickets`)

- **Phạm vi:** Chỉ áp dụng cho tab **`HISTORY`** (`BOARDED`, `NO_SHOW`, `CANCELLED`, `EXPIRED`); tab **`ACTIVE`** không hiển thị nút xóa (sinh viên muốn bỏ vé active phải dùng nút **Hủy vé** ở Phase 2).
- **Cơ chế lưu trữ:** Tạo hook `useHiddenHistoryBookings(userId)` lưu danh sách `bookingId` đã ẩn vào `localStorage` với khóa `fbus.hiddenHistoryBookings.${userId}` (bọc `try/catch` an toàn).
- **Giao diện:**
  - Trên mỗi `BookingCard` thuộc `HISTORY`: thêm nút **Xóa** (mở `Dialog` xác nhận *"Chỉ ẩn khỏi danh sách lịch sử trên trình duyệt này, không xóa dữ liệu hệ thống"*).
  - Trên đầu danh sách `HISTORY` (khi còn ít nhất 1 vé): thêm nút **Xóa tất cả khỏi lịch sử** kèm `Dialog` xác nhận.
- **Files liên quan:** `frontend/src/features/bookings/hooks/useHiddenHistoryBookings.ts`, `BookingCard.tsx`, `MyTicketsPage.tsx`, `frontend/e2e/my-tickets.spec.ts`.

---

### Hạng mục C — Hệ thống Thông báo In-app (`BR-23`, `BR-24`) — Đang Thiếu

Hiện tại hệ thống chưa có bảng `notifications`, chưa có API thông báo, chưa có `PickupReminderWorker` và chưa có UI chuông thông báo trên thanh điều hướng.

1. **Backend (`FBus.Api`):**
   - ✅ *(Đã xong qua PR `#65` / Issue `#58`)* Entity `Notification` (`NotificationType`: `PICKUP_REMINDER`, `TRIP_RESCHEDULED`, `TRIP_CANCELLED`, `WAITLIST_PROMOTED`, `WAITLIST_EXPIRED`, `NO_SHOW_WARNING`, `BOOKING_RESTRICTED`), `NotificationConfiguration`, `AppDbContext` và migration `AddNotifications`.
   - *(Còn làm)* Triển khai `Features/Notifications/` theo 3 lớp (`NotificationsController`, `NotificationService`, `NotificationRepository`):
     - `GET /api/v1/notifications/my?unreadOnly=false`
     - `PATCH /api/v1/notifications/{notificationId}/read` (kiểm tra quyền sở hữu `userId`)
     - `POST /api/v1/notifications/read-all`
   - Triển khai `BackgroundJobs/PickupReminderWorker.cs` (`PeriodicTimer` 5 phút): quét chuyến `OPEN`/`LOCKED` tại mốc `T - 45 phút` có `reminder_sent_at IS NULL`, tạo `PICKUP_REMINDER` cho toàn bộ vé `CONFIRMED` và cập nhật `reminder_sent_at = now` trong cùng transaction (chống gửi trùng).
2. **Frontend (`frontend/src/`):**
   - Tạo `features/notifications/` (`NotificationBell.tsx` gắn vào `AppShell.tsx` cho cả 3 role với badge số chưa đọc + popover xem nhanh; `NotificationsPage.tsx` ở route `/notifications` hỗ trợ lọc Tất cả / Chưa đọc, đánh dấu đã đọc từng mục hoặc tất cả, điều hướng nhanh tới vé/chuyến liên quan).

---

### Hạng mục D — Hoàn thiện Nghiệp vụ Phase 2 & Phase 3 Còn Thiếu

| Giai đoạn | Tính năng còn thiếu | API & Worker cần hoàn thiện | Giao diện cần hoàn thiện |
| :--- | :--- | :--- | :--- |
| **Phase 2** *(đang có `#59`–`#63`)* | Hủy vé trước `T - 12 giờ`, tự động đẩy waitlist, chốt danh sách & đổi chuyến | - `POST /bookings/{bookingId}/cancel` (`#59`) kèm đẩy hàng chờ FIFO + sinh `WAITLIST_PROMOTED`<br>- `TripLockWorker` (`#60`) chuyển `OPEN → LOCKED` tại `T - 12h`, `WAITLISTED → EXPIRED` + sinh `WAITLIST_EXPIRED`<br>- `POST /bookings/{bookingId}/switch-trip` (`#61`) nguyên tử | - Nút **Hủy vé** có confirm dialog & trạng thái `disabled` từ `T - 12h` trở đi (`#62`)<br>- Modal **Đổi chuyến** cùng `(serviceDate, slotKey, direction)` (`#63`) |
| **Phase 3 — `COORDINATOR`** | Đón khách, điểm danh tại trạm & chốt vi phạm No-Show | - Tạo entity `NoShowViolation` + migration<br>- `GET /coordinator/trips/{tripId}/roster` (tách riêng danh sách có chỗ & chờ)<br>- `POST .../start-boarding`, `PATCH .../attendance` (`BOARDED`/`NO_SHOW`), `POST .../complete` (chốt `>= 3` lần / 30 ngày khóa 7 ngày + sinh `NO_SHOW_WARNING` / `BOOKING_RESTRICTED`) | Thay `PlaceholderPage` tại `/coordinator` bằng màn hình danh sách chuyến trong ngày và màn hình điểm danh trực bến hiển thị real-time `boardedCount / confirmedCount / capacity` |
| **Phase 3 — `ADMIN` nâng cao** | Điều chỉnh sự cố chuyến & xử lý khiếu nại No-Show | - `PATCH /admin/trips/{tripId}` (đổi giờ + `TRIP_RESCHEDULED`)<br>- `POST /admin/trips/{tripId}/cancel` (hủy chuyến + `TRIP_CANCELLED`)<br>- `GET /admin/students/{id}/violations`, `POST /admin/students/{id}/unban` | - Bổ sung nút Đổi giờ / Hủy chuyến (kèm dialog nhập lý do) trên `AdminTripsPage`<br>- Thêm màn hình `/admin/violations` để tra cứu vi phạm và gỡ khóa đặt chỗ |

---

## 3. Thứ tự thực hiện đề xuất & Cổng kiểm tra

1. **Đợt 1 (Sửa UX + Xóa lịch sử UI — có thể làm ngay trên Phase 1):** Hạng mục **A** + **B**.
2. **Đợt 2 (Nền tảng Thông báo + Phase 2):** Hạng mục **C** (`#58` + `/notifications` + `PickupReminderWorker` + UI chuông thông báo) song song hoàn thiện `#59`–`#63`.
3. **Đợt 3 (Phase 3 Operations):** Luồng `COORDINATOR` + luồng `ADMIN` nâng cao + tích hợp thông báo `NO_SHOW_WARNING`, `BOOKING_RESTRICTED`, `TRIP_RESCHEDULED`, `TRIP_CANCELLED`.
4. **Cổng kiểm tra mỗi PR (`CONVENTIONS.md` §4–§5):**
   - Backend: `dotnet format --verify-no-changes`, `dotnet build`, `dotnet test` (Testcontainers Postgres 18 + `FakeTimeProvider`).
   - Frontend: `npm run gen:api` (khi BE đổi), `npm run lint`, `npm run typecheck`, `npm run format:check`, `npm run build`, `npm run test:e2e` (Playwright desktop & mobile).
   - Repo: `node scripts/tree.mjs --check`.

# 07. TECH STACK — Công nghệ đã chốt (`FBus_J7`)

> Quyết định ngày 2026-11-30. Lý do chi tiết và các phương án đã loại: [`superpowers/specs/2026-11-30-tech-stack-conventions-workflow-design.md`](superpowers/specs/2026-11-30-tech-stack-conventions-workflow-design.md).

## 1. Tổng quan

| Lớp | Công nghệ | Ghi chú |
| :--- | :--- | :--- |
| Backend | ASP.NET Core Web API, **.NET 10 LTS** (hỗ trợ tới 11/2028; .NET 8 đã hết hỗ trợ 11/2026). Gói EF Core/Npgsql ghim dòng `10.x` | Chia **theo tính năng**, mỗi tính năng 3 lớp Controller → Service → Repository — xem [`CONVENTIONS.md`](CONVENTIONS.md) |
| ORM | EF Core + Npgsql | Migration code-first |
| Database | **PostgreSQL 18** | Local chạy bằng `docker compose up -d` |
| Background jobs | `BackgroundService` (có sẵn trong .NET) | Không thêm Hangfire/Quartz |
| Test backend | xUnit + **Testcontainers** (Postgres thật) | Bắt buộc cho test concurrency/time-window |
| Frontend | React + TypeScript + Vite + Tailwind CSS v4 + shadcn/ui | Web responsive (dùng được trên điện thoại); component dùng chung ở `src/shared/components/ui`; E2E: Playwright (`frontend/e2e/`) |
| Gọi API (FE) | TanStack Query + API client sinh từ OpenAPI | Không viết tay kiểu dữ liệu API |
| Lint / format | `dotnet format` + `.editorconfig`; oxlint (mặc định của template Vite) + Prettier | CI chặn nếu sai |
| CI / Merge | GitHub Actions + GitHub auto-merge | CI xanh là tự merge — xem `CONVENTIONS.md` §5 |

**Lý do chính:** cả nhóm quen React và .NET; PostgreSQL nhẹ, chạy mọi máy (kể cả Mac ARM), miễn phí; chia theo tính năng cho phép mỗi người nhận trọn một tính năng, ít conflict; 3 lớp Controller/Service/Repository quen thuộc với cả nhóm.

## 2. Kỹ thuật bắt buộc cho các phần khó

Người code **không tự chế** cách khác cho các điểm dưới đây.

### 2.1. Đặt ghế cuối đồng thời (`BR-07`)
Trừ ghế bằng **một câu UPDATE có điều kiện**, không đọc-rồi-ghi:

```sql
UPDATE trips
SET available_seats = available_seats - 1, updated_at = now()
WHERE id = @tripId AND status = 'OPEN' AND available_seats > 0;
```

- 1 dòng bị ảnh hưởng ⇒ tạo booking `CONFIRMED` trong **cùng transaction**.
- 0 dòng ⇒ hết ghế ⇒ `joinWaitlistIfFull = true` thì vào `WAITLISTED` (cấp `queue_seq` cũng bằng UPDATE có `RETURNING`: `UPDATE trips SET next_queue_seq = next_queue_seq + 1 ... RETURNING next_queue_seq - 1`), ngược lại `409 TRIP_FULL`.
- Trong EF Core dùng `ExecuteUpdateAsync` hoặc `ExecuteSqlInterpolatedAsync`, kiểm tra số dòng trả về.

### 2.2. Một vé active mỗi `(service_date, slot_key, direction)` (`BR-09`)
Chặn ở tầng DB bằng unique partial index; trạng thái active lấy từ `04-DATA-DICTIONARY.md` §3.2:

```sql
CREATE UNIQUE INDEX ux_bookings_active_slot
ON bookings (student_id, service_date, slot_key, direction)
WHERE status IN ('CONFIRMED', 'WAITLISTED');
```

Vi phạm index (Postgres `23505`) ⇒ map sang `409 SLOT_CONFLICT`.

### 2.3. Đổi chuyến (`BR-10`, `BR-11`)
Một transaction: trừ ghế chuyến đích (như 2.1) → hủy vé cũ + tự động đẩy người đầu hàng chờ chuyến cũ lên `CONFIRMED` hoặc trả ghế chuyến cũ → tạo vé mới. Trừ ghế đích thất bại ⇒ rollback, trả `409 TARGET_TRIP_FULL`, vé cũ giữ nguyên.

### 2.4. Thời gian
- Lưu `timestamptz` (UTC). So sánh giới hạn đặt trước tối đa `30 ngày` (1 tháng), mốc chốt danh sách / khóa hủy `T - 12 giờ` và nhắc giờ đón `T - 45 phút` ở backend bằng giờ server.
- Lấy giờ qua `TimeProvider` (inject) để test giả lập được thời gian — **không gọi `DateTime.UtcNow` trực tiếp** trong logic nghiệp vụ.

### 2.5. Background jobs (`06-PLAN.md` §3)
`TripLockWorker`, `PickupReminderWorker` — mỗi worker là một `BackgroundService` dùng `PeriodicTimer`, mỗi vòng mở scope + transaction riêng, thao tác idempotent (chạy lại không sinh trùng).

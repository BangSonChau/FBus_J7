# 04. DATA DICTIONARY — Từ điển dữ liệu & Mô hình thực thể (`FBus_J7`)

> Tài liệu sử dụng kiểu dữ liệu logic độc lập tech stack (`UUID`, `STRING`, `INT`, `BOOLEAN`, `DATE`, `DATETIME`, `ENUM`) để nhóm kỹ thuật ánh xạ sang bất kỳ hệ quản trị CSDL nào (PostgreSQL, MySQL, MongoDB, v.v.).

---

## 1. Tổng quan quan hệ thực thể (ER Overview)

```text
User (1) ──────< (N) Booking (N) >────── (1) Trip (N) >────── (1) Vehicle
  │                                           │                   │
  │ (1)                                       │ (N)               │ (N)
  ├──< (N) NoShowViolation                    ├──> (1) Stop [originStopId]
  │                                           ├──> (1) Stop [destinationStopId]
  └──< (N) Notification                       └──  (Stop [assignedStopId] <── Vehicle)
```

---

## 2. Chi tiết các bảng / thực thể

### 2.1. `users` — Người dùng hệ thống
| Tên cột | Kiểu dữ liệu | Bắt buộc | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `UUID` | Có | `PK` | Mã định danh duy nhất của người dùng. |
| `google_subject` | `STRING(100)` | Không | `UNIQUE` (`NULL` cho tài khoản seed chưa từng đăng nhập Google) | Định danh ổn định từ Google (`sub` trong Google ID Token) phục vụ liên kết đăng nhập (`BR-25`, `BR-26`). |
| `student_code` | `STRING(20)` | Không | `UNIQUE` (null nếu là Coordinator/Admin) | Mã số sinh viên (vd: `SE181234`). |
| `full_name` | `STRING(100)` | Có | — | Họ và tên hiển thị trên danh sách điểm danh. |
| `email` | `STRING(150)` | Có | `UNIQUE` | Email đăng nhập Google (Gmail bất kỳ, vd `@fpt.edu.vn` hoặc `@gmail.com`). |
| `phone` | `STRING(20)` | Không | — | Số điện thoại liên hệ khi cần thiết. |
| `role` | `ENUM` | Có | `STUDENT` \| `COORDINATOR` \| `ADMIN` | Vai trò phân quyền RBAC (`STUDENT` mặc định khi tự đăng nhập Google lần đầu; `COORDINATOR`/`ADMIN` cấp qua seed/config — `BR-26`, `BR-27`). |
| `booking_banned_until` | `DATETIME` | Không | `NULL` | Mốc hết hạn tạm khóa quyền đặt chỗ do vi phạm `NO_SHOW`. |
| `created_at` | `DATETIME` | Có | Default `now()` | Thời điểm tạo tài khoản. |

---

### 2.2. `stops` — Điểm tập kết / Trạm xe bus cố định
| Tên cột | Kiểu dữ liệu | Bắt buộc | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `UUID` | Có | `PK` | Mã định danh trạm. |
| `code` | `STRING(30)` | Có | `UNIQUE` | Mã trạm chuẩn (vd: `FPTU_HCM`, `VINHOMES`, `KTX_DHQG`, `DH_GTVT`). |
| `name` | `STRING(150)` | Có | — | Tên hiển thị của trạm (vd: `Trạm xe bus KTX ĐHQG TP.HCM`). |
| `address` | `STRING(255)` | Không | — | Mô tả vị trí đón cụ thể tại cổng/bãi tập kết. |
| `is_campus` | `BOOLEAN` | Có | Default `false` | `true` nếu là cơ sở Đại học FPT; `false` nếu là điểm tập kết ngoài. |
| `is_active` | `BOOLEAN` | Có | Default `true` | Trạm có đang khai thác hay không. |
| `latitude` | `DOUBLE` | Không | `NULL` được phép; `CHECK (latitude BETWEEN -90 AND 90)`; cùng `NULL`/cùng có giá trị với `longitude` | Vĩ độ trạm (`BR-28`). |
| `longitude` | `DOUBLE` | Không | `NULL` được phép; `CHECK (longitude BETWEEN -180 AND 180)` | Kinh độ trạm (`BR-28`). |

---

### 2.3. `trips` — Chuyến xe bus theo lịch
| Tên cột | Kiểu dữ liệu | Bắt buộc | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `UUID` | Có | `PK` | Mã chuyến. |
| `trip_code` | `STRING(30)` | Có | `UNIQUE` | Mã chuyến dễ đọc (vd: `FB-20261201-M1-01`). |
| `service_date` | `DATE` | Có | Index | Ngày chạy của chuyến (`YYYY-MM-DD`). |
| `slot_key` | `STRING(30)` | Có | Index | Mã khung giờ / slot (vd: `SLOT_1_MORNING`, `SLOT_2_MORNING`, `SLOT_3_AFTERNOON`, `SLOT_4_EVENING` hoặc mã tùy chỉnh). |
| `direction` | `ENUM` | Có | `TO_CAMPUS` \| `FROM_CAMPUS` | Chiều di chuyển: đến ĐH FPT hoặc rời ĐH FPT. |
| `origin_stop_id` | `UUID` | Có | `FK -> stops.id` | Điểm xuất phát cố định. |
| `destination_stop_id` | `UUID` | Có | `FK -> stops.id` | Điểm kết thúc cố định (`!= origin_stop_id`). |
| `departure_time` | `DATETIME` | Có | Index | Thời điểm khởi hành dự kiến (`T`). |
| `capacity` | `INT` | Có | `CHECK (capacity >= 1)` | Tổng số ghế tối đa của xe. |
| `available_seats` | `INT` | Có | `CHECK (available_seats >= 0 AND available_seats <= capacity)` | Số ghế còn trống khả dụng để đặt ngay (đã trừ `CONFIRMED`, `BOARDED`, `NO_SHOW`). |
| `next_queue_seq` | `INT` | Có | Default `1` | Bộ đếm tăng dần cấp số thứ tự hàng chờ FIFO cho chuyến này. |
| `vehicle_id` | `UUID` | Có *(chuyến mới)* | `FK -> vehicles.id`, Partial Unique Index `(service_date, slot_key, direction, vehicle_id) WHERE status <> 'CANCELLED' AND vehicle_id IS NOT NULL` | Xe bus được phân công chạy chuyến (`BR-04`). |
| `vehicle_label` | `STRING(80)` | Không | Đồng bộ từ `Vehicle` (`name` + `license_plate`) | Nhãn/biển số xe snapshot hiển thị nhanh tại điểm đón. |
| `status` | `ENUM` (lưu dạng chuỗi) | Có | Default `OPEN` ở mức DB; API tạo chuyến đặt tường minh `DRAFT` (mặc định) hoặc `OPEN` (`publishNow = true`) | Trạng thái chuyến (xem mục 3.1). |
| `reminder_sent_at` | `DATETIME` | Không | `NULL` | Thời điểm đã gửi thông báo nhắc giờ đón (`PICKUP_REMINDER`), tránh gửi trùng. |
| `created_by` | `UUID` | Có | `FK -> users.id` | Quản trị viên (`ADMIN`) mở chuyến. |
| `version` | `INT` | Có | Default `0` | Phiên bản phục vụ Optimistic Locking (nếu dùng) khi xử lý concurrency. |
| `created_at` | `DATETIME` | Có | Default `now()` | Thời điểm mở chuyến. |
| `updated_at` | `DATETIME` | Có | Default `now()` | Thời điểm cập nhật gần nhất. |

---

### 2.4. `bookings` — Vé đăng ký / Lượt hàng chờ của sinh viên
| Tên cột | Kiểu dữ liệu | Bắt buộc | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `UUID` | Có | `PK` | Mã vé. |
| `trip_id` | `UUID` | Có | `FK -> trips.id`, Index | Chuyến xe tương ứng. |
| `student_id` | `UUID` | Có | `FK -> users.id`, Index | Sinh viên đăng ký vé. |
| `service_date` | `DATE` | Có | Lưu đồng bộ từ `Trip` | Ngày chạy (phục vụ constraint chống trùng slot). |
| `slot_key` | `STRING(30)` | Có | Lưu đồng bộ từ `Trip` | Khung slot (phục vụ constraint chống trùng slot). |
| `direction` | `ENUM` | Có | `TO_CAMPUS` \| `FROM_CAMPUS` | Chiều di chuyển (phục vụ constraint chống trùng slot). |
| `status` | `ENUM` | Có | Index | Trạng thái vé (xem mục 3.2). |
| `queue_seq` | `INT` | Không | `NULL` nếu đặt thẳng `CONFIRMED` | Số thứ tự vào hàng chờ FIFO trên chuyến (chỉ cấp khi vào `WAITLISTED`). |
| `is_active_slot_hold` | `BOOLEAN` | Có | Computed/Maintained | `true` khi `status IN ('CONFIRMED','WAITLISTED')`; `NULL`/`false` khi kết thúc. Dùng cho `UNIQUE (student_id, service_date, slot_key, direction) WHERE is_active_slot_hold = true` để đảm bảo `BR-09` ở tầng DB. |
| `boarded_at` | `DATETIME` | Không | `NULL` | Thời điểm Điều phối viên đánh dấu đã lên xe (`BOARDED`). |
| `checked_by` | `UUID` | Không | `FK -> users.id`, `NULL` | Điều phối viên thực hiện điểm danh vé này. |
| `cancelled_at` | `DATETIME` | Không | `NULL` | Thời điểm hủy vé (nếu có). |
| `created_at` | `DATETIME` | Có | Default `now()` | Thời điểm đăng ký. |
| `updated_at` | `DATETIME` | Có | Default `now()` | Thời điểm cập nhật trạng thái gần nhất. |

---

### 2.5. `no_show_violations` — Nhật ký vi phạm vắng mặt
| Tên cột | Kiểu dữ liệu | Bắt buộc | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `UUID` | Có | `PK` | Mã bản ghi vi phạm. |
| `student_id` | `UUID` | Có | `FK -> users.id`, Index | Sinh viên vi phạm. |
| `booking_id` | `UUID` | Có | `FK -> bookings.id`, `UNIQUE` | Mỗi vé `NO_SHOW` chỉ sinh tối đa 1 bản ghi vi phạm. |
| `trip_id` | `UUID` | Có | `FK -> trips.id` | Chuyến xe bị vắng mặt. |
| `occurred_at` | `DATETIME` | Có | Index | Thời điểm ghi nhận vi phạm (khi chuyến hoàn tất). |

---

### 2.6. `notifications` — Thông báo trong ứng dụng (In-app)
| Tên cột | Kiểu dữ liệu | Bắt buộc | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `UUID` | Có | `PK` | Mã thông báo. |
| `user_id` | `UUID` | Có | `FK -> users.id`, Index | Người nhận thông báo. |
| `type` | `ENUM` | Có | Xem mục 3.3 | Loại thông báo nghiệp vụ. |
| `title` | `STRING(150)` | Có | — | Tiêu đề ngắn gọn. |
| `message` | `STRING(500)` | Có | — | Nội dung chi tiết (kèm giờ chạy, trạm, hạn Accept...). |
| `related_trip_id` | `UUID` | Không | `FK -> trips.id`, `NULL` | Chuyến liên quan để client điều hướng nhanh. |
| `related_booking_id` | `UUID` | Không | `FK -> bookings.id`, `NULL` | Vé liên quan (nếu có). |
| `is_read` | `BOOLEAN` | Có | Default `false` | Trạng thái đã đọc hay chưa. |
| `created_at` | `DATETIME` | Có | Default `now()`, Index | Thời điểm phát sinh thông báo. |

---

### 2.7. `vehicles` — Danh mục xe bus theo trạm hoặc xe dự phòng (`BR-04`)
| Tên cột | Kiểu dữ liệu | Bắt buộc | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `UUID` | Có | `PK` | Mã định danh duy nhất của xe. |
| `name` | `STRING(50)` | Có | — | Tên/mã đội xe dễ đọc (vd: `F-Bus Vinhomes 01`). |
| `license_plate` | `STRING(20)` | Có | `UNIQUE` (chuẩn hóa `Trim().ToUpperInvariant()`) | Biển số xe duy nhất toàn hệ thống (vd: `51B-123.45`). |
| `color` | `STRING(30)` | Có | — | Màu nhận diện thân xe (vd: `Cam`, `Trắng`, `Xanh dương`). |
| `capacity` | `INT` | Có | `CHECK (capacity >= 1)` | Số ghế thiết kế thật của xe. |
| `assigned_stop_id` | `UUID` | **Không** | `FK -> stops.id`, `NULL` được phép; khi có giá trị phải là trạm `is_campus = false` | Trạm ngoài trường xe phụ trách; **`NULL` = xe dự phòng dùng chung mọi trạm**. |
| `is_active` | `BOOLEAN` | Có | Default `true` | Xe còn khai thác hay tạm ngưng/bảo trì. |
| `fuel_consumption_liters_per_100km` | `NUMERIC(5,2)` | **Không** | `NULL` được phép; `CHECK (fuel_consumption_liters_per_100km > 0)` khi có giá trị | Mức tiêu hao nhiên liệu (lít/100 km); dùng cho gợi ý đổi xe (`BR-29`). Xe để `NULL` không tham gia gợi ý. |
| `average_speed_kmh` | `NUMERIC(5,2)` | **Không** | `NULL` được phép; `CHECK (average_speed_kmh > 0)` khi có giá trị | Vận tốc trung bình (km/h); tính giờ đến dự kiến (`BR-28`, `BR-29`). Xe để `NULL` dùng thời gian tuyến đã lưu và không tham gia gợi ý. |
| `created_at` | `DATETIME` | Có | Default `now()` | Thời điểm tạo bản ghi xe. |
| `updated_at` | `DATETIME` | Có | Default `now()` | Thời điểm cập nhật gần nhất. |

### 2.8. `stop_routes` — Tuyến đường lưu sẵn từ trạm ngoài trường tới trường (`BR-28`)
| Tên cột | Kiểu dữ liệu | Bắt buộc | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :---: | :--- | :--- |
| `stop_id` | `UUID` | Có | `PK`, `FK -> stops.id` (`ON DELETE RESTRICT`) | Trạm ngoài trường; **một dòng cho mỗi trạm**. |
| `distance_meters` | `INT` | Có | `>= 0` | Quãng đường của tuyến (mét). |
| `duration_seconds` | `INT` | Có | `>= 0` | Thời gian di chuyển dự kiến lúc đường thoáng (giây). |
| `geometry` | `TEXT` | Có | GeoJSON `LineString`, thứ tự `[kinh độ, vĩ độ]` | Đường vẽ trên bản đồ (chiều trạm → trường; chiều ngược lại đảo thứ tự). |
| `source` | `STRING(30)` | Có | Vd `openrouteservice` | Nguồn tính đường. |
| `computed_at` | `DATETIME` | Có | — | Thời điểm tính tuyến gần nhất. |

---

## 3. Các Enum & Vòng đời trạng thái (State Machines)

### 3.1. `TripStatus`
| Giá trị | Ý nghĩa | Chuyển đổi hợp lệ |
| :--- | :--- | :--- |
| `DRAFT` | **Bản nháp** do Admin tạo để kiểm tra trước khi công bố. Chỉ `ADMIN` thấy; sinh viên/điều phối không thấy, không đặt vé được; worker bỏ qua. Vẫn giữ xe trong `(service_date, slot_key, direction)`. | → `OPEN` (công bố, cần `now < T - 12 giờ` và trạm + xe `is_active`), → *(xóa hẳn khỏi DB)* |
| `OPEN` | Đang mở cho sinh viên tra cứu, đăng ký (trong vòng 30 ngày / 1 tháng tới) và hủy/đổi chuyến. | → `LOCKED` (tại mốc `T - 12 giờ`), → `CANCELLED` |
| `LOCKED` | Đã chốt danh sách hành khách & khóa hủy vé (trong vòng `12 giờ` trước giờ chạy). | → `BOARDING`, → `CANCELLED` |
| `BOARDING` | Điều phối viên đang đón khách và điểm danh tại trạm. | → `COMPLETED`, → `CANCELLED` |
| `COMPLETED` | Chuyến đã khởi hành & chốt xong danh sách điểm danh. | *(Trạng thái kết thúc)* |
| `CANCELLED` | Chuyến bị Quản trị viên hủy. | *(Trạng thái kết thúc)* |

### 3.2. `BookingStatus`
| Giá trị | Ý nghĩa | Chiếm ghế (`occupied`)? | Active Slot (`BR-09`)? |
| :--- | :--- | :---: | :---: |
| `CONFIRMED` | Đã có chỗ chính thức (đặt trực tiếp hoặc tự động đẩy từ hàng chờ). | Có | Có |
| `WAITLISTED` | Đang xếp hàng chờ theo `queue_seq`. | Không | Có |
| `BOARDED` | Đã lên xe (chốt từ `CONFIRMED`). | Có | Không |
| `NO_SHOW` | Vắng mặt khi xe chạy (chốt từ `CONFIRMED`). | Có | Không |
| `CANCELLED` | Đã hủy trước mốc chốt danh sách 12 giờ / do đổi chuyến / do chuyến hủy. | Không | Không |
| `EXPIRED` | Hết hạn hàng chờ khi chuyến chốt danh sách tại `T - 12 giờ` (hoặc bị bỏ qua do tài khoản đang bị ban). | Không | Không |

**Sơ đồ chuyển trạng thái `BookingStatus`:**
```text
                 (Còn ghế)
[Đăng ký mới] ──────────────► CONFIRMED ──► BOARDED   (Lên xe)
      │                        │  ▲     └──► NO_SHOW   (Vắng mặt + cảnh báo)
      │                        │  │ (Tự động đẩy lên khi có người hủy < T-12h)
      │ (Hết ghế)              ▼  │
      ▼                     CANCELLED (Hủy < T-12h / Đổi chuyến / Hủy chuyến)
  WAITLISTED ─────────────────────┘
      ├──► CANCELLED (Tự hủy < T-12h / Hủy chuyến)
      └──► EXPIRED   (Chuyến chốt danh sách tại T-12h / Bị ban khi xét đẩy)
```

### 3.3. `NotificationType`
- `PICKUP_REMINDER` — Nhắc giờ đón (trước `T - 45 phút`).
- `TRIP_RESCHEDULED` — Quản trị viên đổi giờ khởi hành chuyến.
- `TRIP_VEHICLE_CHANGED` — Quản trị viên đổi xe chạy chuyến (kèm biển số và màu xe mới).
- `TRIP_CANCELLED` — Quản trị viên hủy chuyến.
- `STOP_INFO_UPDATED` — Quản trị viên sửa tên/địa chỉ trạm khi trạm có chuyến `OPEN` kèm vé active (cập nhật điểm đón).
- `WAITLIST_PROMOTED` — Tự động được đẩy từ hàng chờ lên `CONFIRMED` (kèm lời nhắc hủy trước mốc chốt danh sách `T - 12 giờ` nếu không còn nhu cầu đi để đẩy người đứng sau lên).
- `WAITLIST_EXPIRED` — Chuyến đã chốt danh sách tại `T - 12 giờ` mà vé chờ chưa được đẩy lên (hoặc bị bỏ qua do đang bị khóa đặt chỗ).
- `NO_SHOW_WARNING` — Cảnh báo vắng mặt (lần 1, lần 2).
- `BOOKING_RESTRICTED` — Thông báo tạm khóa quyền đặt chỗ (khi đạt 3 lần `NO_SHOW`).

### 3.4. `UserRole`
| Giá trị | Đối tượng | Cách cấp quyền (`BR-26`) | Phạm vi quyền chính (`BR-27`) |
| :--- | :--- | :--- | :--- |
| `STUDENT` | Sinh viên | Tự động tạo khi đăng nhập Google lần đầu bằng email mới (hoặc seed mẫu). | Tra cứu trạm/chuyến, đặt chỗ/vào hàng chờ, quản lý vé cá nhân, xem thông báo cá nhân. |
| `COORDINATOR` | Điều phối viên trực bến | Chỉ cấp qua seed / cấu hình hệ thống (không tự nâng quyền). | Tra cứu trạm/chuyến, xem roster tách biệt, bắt đầu đón, điểm danh, hoàn tất chuyến, xem thông báo cá nhân. |
| `ADMIN` | Quản trị viên / Điều hành | Chỉ cấp qua seed / cấu hình hệ thống (không tự nâng quyền). | Tra cứu trạm/chuyến (kể cả bản nháp), quản lý trạm và đội xe, tạo/sửa/xóa/công bố bản nháp, đổi giờ/đổi xe/hủy chuyến, xem vi phạm & gỡ khóa `NO_SHOW`, xem thông báo cá nhân. |

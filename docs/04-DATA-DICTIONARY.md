# 04. DATA DICTIONARY — Từ điển dữ liệu & Mô hình thực thể (`FBus_J7`)

> Tài liệu sử dụng kiểu dữ liệu logic độc lập tech stack (`UUID`, `STRING`, `INT`, `BOOLEAN`, `DATE`, `DATETIME`, `ENUM`) để nhóm kỹ thuật ánh xạ sang bất kỳ hệ quản trị CSDL nào (PostgreSQL, MySQL, MongoDB, v.v.).

---

## 1. Tổng quan quan hệ thực thể (ER Overview)

```text
User (1) ──────< (N) Booking (N) >────── (1) Trip
  │                                           │
  │ (1)                                       │ (N)
  ├──< (N) NoShowViolation                    ├──> (1) Stop [originStopId]
  │                                           └──> (1) Stop [destinationStopId]
  └──< (N) Notification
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

---

### 2.3. `trips` — Chuyến xe bus theo lịch
| Tên cột | Kiểu dữ liệu | Bắt buộc | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `UUID` | Có | `PK` | Mã chuyến. |
| `trip_code` | `STRING(30)` | Có | `UNIQUE` | Mã chuyến dễ đọc (vd: `FB-20261201-M1-01`). |
| `service_date` | `DATE` | Có | Index | Ngày chạy của chuyến (`YYYY-MM-DD`). |
| `slot_key` | `STRING(30)` | Có | Index | Mã khung slot cố định (vd: `SLOT_1_MORNING`, `SLOT_2_MORNING`, `SLOT_3_AFTERNOON`, `SLOT_4_EVENING`). |
| `direction` | `ENUM` | Có | `TO_CAMPUS` \| `FROM_CAMPUS` | Chiều di chuyển: đến ĐH FPT hoặc rời ĐH FPT. |
| `origin_stop_id` | `UUID` | Có | `FK -> stops.id` | Điểm xuất phát cố định. |
| `destination_stop_id` | `UUID` | Có | `FK -> stops.id` | Điểm kết thúc cố định (`!= origin_stop_id`). |
| `departure_time` | `DATETIME` | Có | Index | Thời điểm khởi hành dự kiến (`T`). |
| `capacity` | `INT` | Có | `CHECK (capacity >= 1)` | Tổng số ghế tối đa của xe. |
| `available_seats` | `INT` | Có | `CHECK (available_seats >= 0 AND available_seats <= capacity)` | Số ghế còn trống khả dụng để đặt ngay (đã trừ `CONFIRMED`, `OFFERED`, `BOARDED`, `NO_SHOW`). |
| `next_queue_seq` | `INT` | Có | Default `1` | Bộ đếm tăng dần cấp số thứ tự hàng chờ FIFO cho chuyến này. |
| `vehicle_label` | `STRING(50)` | Không | — | Tên/biển số xe hiển thị hỗ trợ nhận diện tại điểm đón. |
| `status` | `ENUM` | Có | Default `OPEN` | Trạng thái chuyến (xem mục 3.1). |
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
| `offer_expires_at` | `DATETIME` | Không | Index, `NULL` | Hạn chót sinh viên phải Accept khi `status == OFFERED` (`now + 5 phút`). |
| `is_active_slot_hold` | `BOOLEAN` | Có | Computed/Maintained | `true` khi `status IN ('CONFIRMED','WAITLISTED','OFFERED')`; `NULL`/`false` khi kết thúc. Dùng cho `UNIQUE (student_id, service_date, slot_key, direction) WHERE is_active_slot_hold = true` để đảm bảo `BR-09` ở tầng DB. |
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

## 3. Các Enum & Vòng đời trạng thái (State Machines)

### 3.1. `TripStatus`
| Giá trị | Ý nghĩa | Chuyển đổi hợp lệ |
| :--- | :--- | :--- |
| `OPEN` | Đang mở cho sinh viên tra cứu và đăng ký. | → `LOCKED` (tại mốc `T - 30p`), → `CANCELLED` |
| `LOCKED` | Đã chốt đăng ký & khóa hủy vé (trong vòng `30p` trước giờ chạy). | → `BOARDING`, → `CANCELLED` |
| `BOARDING` | Điều phối viên đang đón khách và điểm danh tại trạm. | → `COMPLETED`, → `CANCELLED` |
| `COMPLETED` | Chuyến đã khởi hành & chốt xong danh sách điểm danh. | *(Trạng thái kết thúc)* |
| `CANCELLED` | Chuyến bị Điều phối viên hủy. | *(Trạng thái kết thúc)* |

### 3.2. `BookingStatus`
| Giá trị | Ý nghĩa | Chiếm ghế (`occupied`)? | Active Slot (`BR-09`)? |
| :--- | :--- | :---: | :---: |
| `CONFIRMED` | Đã có chỗ chính thức. | Có | Có |
| `WAITLISTED` | Đang xếp hàng chờ theo `queue_seq`. | Không | Có |
| `OFFERED` | Đang được giữ chỗ tạm 5 phút chờ sinh viên Accept. | Có | Có |
| `BOARDED` | Đã lên xe (chốt từ `CONFIRMED`). | Có | Không |
| `NO_SHOW` | Vắng mặt khi xe chạy (chốt từ `CONFIRMED`). | Có | Không |
| `CANCELLED` | Đã hủy trước hạn 30p / do đổi chuyến / do chuyến hủy. | Không | Không |
| `DECLINED` | Sinh viên từ chối Offer hàng chờ. | Không | Không |
| `EXPIRED` | Quá 5 phút Offer chưa Accept hoặc đóng hàng chờ sát giờ. | Không | Không |

**Sơ đồ chuyển trạng thái `BookingStatus`:**
```text
                 (Còn ghế)
[Đăng ký mới] ──────────────► CONFIRMED ──► BOARDED   (Lên xe)
      │                        │  ▲     └──► NO_SHOW   (Vắng mặt)
      │                        │  │ (Accept trước 5p)
      │ (Hết ghế)              ▼  │
      ▼                     CANCELLED (Hủy < T-30p / Đổi chuyến / Hủy chuyến)
  WAITLISTED ───(Có ghế)──► OFFERED
      │                        ├──► DECLINED (Bấm từ chối)
      │                        └──► EXPIRED  (Quá 5p / Đóng sát giờ)
      ├──► CANCELLED (Tự hủy < T-30p / Hủy chuyến)
      └──► EXPIRED   (Chuyến đóng waitlist sát giờ)
```

### 3.3. `NotificationType`
- `PICKUP_REMINDER` — Nhắc giờ đón (trước `T - 45 phút`).
- `TRIP_RESCHEDULED` — Điều phối viên đổi giờ khởi hành chuyến.
- `TRIP_CANCELLED` — Điều phối viên hủy chuyến.
- `WAITLIST_OFFER_RECEIVED` — Có ghế trống từ hàng chờ, giữ tạm 5 phút chờ xác nhận.
- `WAITLIST_OFFER_EXPIRED` — Offer 5 phút đã hết hạn hoặc hàng chờ đóng sát giờ.
- `NO_SHOW_WARNING` — Cảnh báo vắng mặt (lần 1, lần 2).
- `BOOKING_RESTRICTED` — Thông báo tạm khóa quyền đặt chỗ (khi đạt 3 lần `NO_SHOW`).

### 3.4. `UserRole`
| Giá trị | Đối tượng | Cách cấp quyền (`BR-26`) | Phạm vi quyền chính (`BR-27`) |
| :--- | :--- | :--- | :--- |
| `STUDENT` | Sinh viên | Tự động tạo khi đăng nhập Google lần đầu bằng email mới (hoặc seed mẫu). | Tra cứu trạm/chuyến, đặt chỗ/vào hàng chờ, quản lý vé cá nhân, xem thông báo cá nhân. |
| `COORDINATOR` | Điều phối viên trực bến | Chỉ cấp qua seed / cấu hình hệ thống (không tự nâng quyền). | Tra cứu trạm/chuyến, xem roster tách biệt, bắt đầu đón, điểm danh, hoàn tất chuyến, xem thông báo cá nhân. |
| `ADMIN` | Quản trị viên / Điều hành | Chỉ cấp qua seed / cấu hình hệ thống (không tự nâng quyền). | Tra cứu trạm/chuyến, quản lý trạm, mở/đổi giờ/hủy chuyến, xem vi phạm & gỡ khóa `NO_SHOW`, xem thông báo cá nhân. |

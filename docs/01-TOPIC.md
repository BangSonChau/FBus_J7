# 01. TOPIC — Hệ thống Quản lý Đăng ký Chỗ F-BUS Theo Chuyến (`FBus_J7`)

## 1. Tổng quan đề tài
**FBus_J7** là hệ thống quản lý đặt chỗ xe bus tuyến cố định phục vụ sinh viên Đại học FPT (TP.HCM) di chuyển giữa cơ sở trường học và các điểm tập kết sinh viên sinh sống. Hệ thống giúp số hóa quy trình mở chuyến, đăng ký giữ chỗ, duy trì hàng chờ công bằng, hạn chế giữ chỗ ảo (no-show) và hỗ trợ điều phối viên điểm danh, đối chiếu sức chứa trực tiếp tại điểm đón.

## 2. Bối cảnh & Bài toán thực tế
- Xe bus hoạt động theo **lịch trình cố định** (phục vụ các khung giờ vào slot học và tan học theo buổi/chiều đi – chiều về).
- Tuyến chạy **điểm đầu – điểm cuối cố định (point-to-point)**, **không dừng đón trả khách giữa chặng**.
  - Ví dụ các điểm tập kết: **Đại học FPT** ↔ **Trạm xe bus Vinhomes**, **KTX ĐHQG TP.HCM**, **Đại học Giao thông Vận tải**.
- Nhu cầu sinh viên tập trung cao vào một số khung giờ cao điểm dẫn đến:
  1. Dễ xảy ra **xung đột đồng thời (race condition)** khi nhiều sinh viên cùng đặt ghế cuối cùng trên một chuyến.
  2. Tình trạng hết chỗ nhưng có người hủy sát giờ, cần có **hàng chờ (waitlist)** minh bạch theo thứ tự và giới hạn thời gian xác nhận chỗ trống.
  3. Tình trạng sinh viên giữ nhiều vé cùng khung giờ hoặc đặt chỗ nhưng **không lên xe (no-show)** gây lãng phí ghế.
  4. Điều phối viên cần công cụ xem tách biệt danh sách chính thức / danh sách chờ và **đối chiếu số sinh viên thực tế lên xe với sức chứa xe**.

## 3. Mục tiêu hệ thống
1. **Minh bạch sức chứa theo chuyến:** Sinh viên tra cứu chuyến theo ngày, chiều di chuyển và điểm đón/trả để xem giờ khởi hành, sức chứa và số chỗ còn lại theo thời gian thực.
2. **Đảm bảo tính đúng đắn khi đặt chỗ đồng thời:** Khi nhiều sinh viên cùng đặt ghế cuối cùng, hệ thống chỉ xác nhận **tối đa 1 lượt** giữ ghế, các lượt còn lại được xếp vào hàng chờ theo đúng thứ tự.
3. **Vận hành hàng chờ công bằng có kiểm soát:** Khi có vé được hủy trước hạn 30 phút, hệ thống giữ chỗ tạm thời trong **5 phút** để người đầu hàng chờ xác nhận; nếu từ chối hoặc quá hạn, cơ hội chuyển ngay cho người tiếp theo.
4. **Chống giữ chỗ bừa bãi:** Giới hạn tối đa **1 vé/sinh viên trong cùng 1 khung slot & chiều**, khóa hủy sát giờ (`< 30 phút`), và ghi nhận vi phạm vắng mặt (`NO_SHOW`) để cảnh báo/hạn chế quyền đặt chỗ tạm thời.
5. **Tách bạch điều hành & trực bến:** Quản trị viên (`ADMIN`) chịu trách nhiệm mở chuyến, quản lý trạm và xử lý ngoại lệ; Điều phối viên (`COORDINATOR`) tập trung điểm danh sinh viên lên xe (`BOARDED` / `NO_SHOW`) và đối chiếu sức chứa tại trạm đón.

## 4. Đối tượng sử dụng (Actors)

> **Ghi chú thiết kế phân quyền:** Để bám sát thực tế vận hành, hệ thống tách vai trò *"Điều phối viên"* trong mô tả bài toán gốc thành 2 vai trò tách biệt: **Quản trị viên (`ADMIN`)** quản lý lịch trình/mở chuyến ở tuyến trên và **Điều phối viên (`COORDINATOR`)** chuyên trách đón khách và điểm danh tại bến.

| Actor | Role Code | Trách nhiệm chính |
| :--- | :--- | :--- |
| **Sinh viên** | `STUDENT` | Tra cứu chuyến, đăng ký chỗ / vào hàng chờ, xác nhận hoặc từ chối Offer từ hàng chờ, đổi chuyến, hủy vé trước hạn, xem vé & thông báo. |
| **Điều phối viên** | `COORDINATOR` | Xem riêng danh sách có chỗ và danh sách chờ của chuyến trong ngày, thực hiện điểm danh lên xe (`BOARDED` / `NO_SHOW`), đối chiếu sức chứa và hoàn tất chuyến. |
| **Quản trị viên** | `ADMIN` | Quản lý danh mục điểm tập kết (`Stop`), mở đăng ký chuyến mới, cập nhật lịch / hủy chuyến, xem lịch sử vi phạm và gỡ khóa `NO_SHOW` khi có khiếu nại hợp lệ. |

## 5. Phạm vi dự án (Scope)

### 5.1. Trong phạm vi (In-Scope)
- Xác thực người dùng bằng tài khoản Google (JWT) và phân quyền theo vai trò (RBAC) tách bạch cho `STUDENT`, `COORDINATOR`, `ADMIN` (email mới tự tạo `STUDENT`; vai trò đặc quyền cấp qua seed/config).
- Quản lý danh mục điểm tập kết cố định (`Stop`) và các khung slot giờ chạy (`Slot`) cho `ADMIN`.
- Mở chuyến, cập nhật giờ chạy, hủy chuyến cho `ADMIN`.
- Tra cứu chuyến theo ngày, chiều di chuyển (`TO_CAMPUS` / `FROM_CAMPUS`) và điểm đón.
- Đăng ký vé (`CONFIRMED` hoặc `WAITLISTED`), xử lý đồng thời ghế cuối.
- Cơ chế Waitlist Offer có thời hạn `5 phút` (`OFFERED`) khi có chỗ trống trước hạn `30 phút`.
- Hủy vé trước `30 phút`; khóa hủy khi còn dưới `30 phút` trước giờ khởi hành.
- Giới hạn tối đa `1` vé active mỗi khung slot + chiều; chức năng **Đổi chuyến** sang chuyến còn ghế trống cùng khung slot.
- Điểm danh lên xe (`BOARDED` / `NO_SHOW`), đối chiếu sức chứa và hoàn tất chuyến cho `COORDINATOR`.
- Ghi nhận vi phạm `NO_SHOW`, tự động tạm khóa đặt chỗ khi vượt ngưỡng và cho phép `ADMIN` xem/gỡ khóa ngoại lệ.
- Thông báo trong ứng dụng (**In-app Notification**): nhắc giờ đón, thông báo đổi lịch/hủy chuyến, thông báo có Offer waitlist, cảnh báo/khóa do `NO_SHOW`.

### 5.2. Ngoài phạm vi (Out-of-Scope)
- Định vị GPS xe theo thời gian thực, bản đồ lộ trình hoặc tìm trạm gần nhất theo tọa độ.
- Đón/trả khách giữa chặng.
- Thanh toán, bán vé, ví điện tử hay hoàn tiền (F-BUS phục vụ sinh viên không thu phí).
- Quản lý tài xế, phân ca lái xe, hồ sơ bảo trì phương tiện.
- Gửi thông báo qua hạ tầng ngoài (SMS, Email, Firebase Push) — chỉ chuẩn hóa dữ liệu **In-app Notification** trong phiên bản này.
- Lựa chọn công nghệ cụ thể (Framework, Database engine, Cloud) — tài liệu độc lập về tech stack để nhóm kỹ thuật tự triển khai.

## 6. Luồng nghiệp vụ tổng quát (End-to-End Flow)

```text
[Admin] Mở chuyến (Ngày, Slot, Chiều, Điểm đầu -> Điểm cuối, Giờ chạy, Sức chứa)
        │
        ▼
[Sinh viên] Tra cứu chuyến theo ngày & điểm đón
        │
        ├─► Còn ghế trống ──► Đặt chỗ thành công (CONFIRMED)
        │
        └─► Hết ghế ────────► Xếp vào hàng chờ theo thứ tự (WAITLISTED #1, #2, ...)
                                    ▲
                                    │ (Khi có người CONFIRMED hủy trước T - 30p)
                                    ▼
                        Giữ chỗ tạm 5 phút (OFFERED) cho người #1
                           ├─ Accept trước hết hạn ──► CONFIRMED
                           └─ Decline / Quá 5 phút ──► Chuyển OFFERED cho người kế tiếp
        │
        ▼  (Mốc T - 30p trước giờ chạy)
[Hệ thống] Đóng đăng ký mới & khóa hủy vé; chốt danh sách đón khách
        │
        ▼  (Tại trạm đón)
[Điều phối viên] Mở danh sách Có chỗ ──► Đánh dấu BOARDED / NO_SHOW & đối chiếu sức chứa
        │
        ▼  (Khi hoàn tất chuyến)
[Hệ thống] Tổng hợp NO_SHOW ──► Cảnh báo / Tạm khóa đặt chỗ nếu vượt ngưỡng vi phạm
```

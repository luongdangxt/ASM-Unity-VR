## 1. UI sẽ có 4 tab:
- tab 1: tab chức năng: các chức năng chính của ứng dụng.
- tab 2: tab thông tin: lưu các thông tin, status của mẫu giọng nói của user.
- tab 3: tab kết quả: nơi hiển thị các message mà AI trả về sau khi đã phân tích.
- tab 4: tab cài đặt: các cài đặt của ứng dụng.

## 2. Chức năng (hiện tại và có thể mở rộng trong tương lai):
- mô phỏng phòng chống lừa đảo.
- nhận diện lừa đảo trực tiếp.
- nhận diện lừa đảo qua phân tích web.
- nhận diện lừa đảo qua cuộc gọi.

### 2.1 Tự động nhận diện trường hợp (Auto-Context Detection)
App sẽ **tự động phát hiện ngữ cảnh** và chuyển sang chế độ phù hợp, thay vì bắt user phải chọn thủ công.
Mục tiêu: giảm thao tác cho user, phản ứng nhanh hơn, trải nghiệm thông minh hơn.

#### Bảng logic tự động chuyển chế độ:

| Trạng thái | Chế độ kích hoạt | Cách phát hiện |
|---|---|---|
| **Mặc định** (vào app) | Nhận diện lừa đảo trực tiếp | Passthrough + mic phát hiện giọng nói xung quanh |
| **Có cuộc gọi đến** | Nhận diện lừa đảo qua cuộc gọi | Phát hiện qua API điện thoại hoặc trigger từ companion app |
| **User mở trình duyệt/link** | Nhận diện lừa đảo qua phân tích web | Phát hiện URL/link được chia sẻ hoặc user kích hoạt thủ công |
| **Chế độ học** | Mô phỏng phòng chống lừa đảo | User chọn thủ công (vì đây là training mode) |

#### Lưu ý quan trọng:
- **Vẫn giữ nút chuyển chế độ thủ công** ở tab Chức năng → để user có thể override khi cần.
- **Hiển thị chế độ hiện tại** rõ ràng trên UI (ví dụ: icon hoặc badge nhỏ) để user luôn biết app đang ở chế độ nào - nên để text để bất cứ ai cũng có thể dễ dàng theo dõi.
- **Thông báo khi tự động chuyển chế độ** → ví dụ khi phát hiện cuộc gọi, hiện popup/notification nhỏ "Đã chuyển sang chế độ phân tích cuộc gọi" để user không bị bất ngờ.


## 3. Tương tác
Phần tương tác này sẽ chia đều cho 2 tay:

### 3.1 Tay trái: Điều hướng & Menu
Tay trái sẽ là nơi để user thực hiện các tương tác về việc bật tắt menu, chuyển tab:
- Bật/tắt menu: thực hiện bằng pose hand mở và nắm bàn tay.
- Chọn các tab: giơ số ngón tay tương ứng với số thứ tự của tab đó.
  - Giơ 1 ngón tay → tab 1 (Chức năng)
  - Giơ 2 ngón tay → tab 2 (Thông tin)
  - Giơ 3 ngón tay → tab 3 (Kết quả)
  - Giơ 4 ngón tay → tab 4 (Cài đặt)

### 3.2 Tay phải: Lựa chọn & Tương tác nội dung
Tay phải sẽ là nơi để user thực hiện các tương tác bên trong mỗi tab:
- Chọn chức năng/lựa chọn: giơ các ngón tay tương ứng với thứ tự lựa chọn đó.
  - Giơ 1 ngón tay → lựa chọn 1
  - Giơ 2 ngón tay → lựa chọn 2
  - Giơ 3 ngón tay → lựa chọn 3
  - Giơ 4 ngón tay → lựa chọn 4
- **Xác nhận / Từ chối cảnh báo AI**: ví dụ thumbs up 👍 để xác nhận, thumbs down 👎 để bỏ qua.
- **Đánh dấu tin nhắn quan trọng**: gesture đặc biệt (ví dụ: nắm tay ✊) để bookmark message từ AI.

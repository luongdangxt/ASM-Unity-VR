# Kế hoạch: Điều khiển UI bằng Hand Pose

## Tổng quan
Kết nối hệ thống nhận diện cử chỉ tay (HandPoseTest) với UI (MainUIController + TabManager + Panels),
cho phép người dùng điều khiển toàn bộ giao diện ứng dụng bằng cử chỉ tay trên Meta Quest 3.

## Trạng thái: ✅ Đã tạo code

---

## Kiến trúc hệ thống

```
HandPoseTest (nhận diện pose)
    ↓ OnPoseDetected / OnPoseLost events
HandPoseUIController (cầu nối - CỚ MỚI)
    ↓ chuyển đổi pose → hành động UI
MainUIController
    ├── TabManager → SwitchToTab()
    ├── FunctionPanel → SelectFunctionByIndex()
    ├── InfoPanel
    ├── SettingsPanel
    └── Notification popup
```

---

## Mapping cử chỉ → hành động

### 🫲 Tay trái: Điều hướng & Menu
| Cử chỉ | Pose name | Hành động |
|---------|-----------|-----------|
| 🖐️ Mở bàn tay | Open Hand | Bật menu UI |
| ✊ Nắm tay | Fist | Tắt menu UI |
| 👆 1 ngón (trỏ) | Pointing | → Tab 1 (Chức năng) |
| ✌️ 2 ngón | Peace Sign | → Tab 2 (Thông tin) |
| 🤟 3 ngón | Three Fingers | → Tab 3 (Kết quả) |
| 🖖 4 ngón | Four Fingers | → Tab 4 (Cài đặt) |

### 🫱 Tay phải: Lựa chọn & Tương tác nội dung
| Cử chỉ | Pose name | Hành động |
|---------|-----------|-----------|
| 👆 1 ngón | Pointing | Lựa chọn 1 trong tab hiện tại |
| ✌️ 2 ngón | Peace Sign | Lựa chọn 2 |
| 🤟 3 ngón | Three Fingers | Lựa chọn 3 |
| 🖖 4 ngón | Four Fingers | Lựa chọn 4 |
| 👍 Ngón cái lên | Thumbs Up | Xác nhận cảnh báo AI |
| 👎 Ngón cái xuống | Thumbs Down | Từ chối / bỏ qua cảnh báo |
| ✊ Nắm tay | Fist | Bookmark / đánh dấu tin nhắn |

---

## Files đã tạo/chỉnh sửa

### ✅ Tạo mới
- `Assets/Scripts/HandPose/HandPoseUIController.cs`
  - Script cầu nối chính giữa HandPoseTest và UI
  - Lắng nghe event OnPoseDetected/OnPoseLost
  - Chuyển đổi pose → hành động UI tương ứng
  - Hỗ trợ visual feedback

### ✅ Chỉnh sửa
- `Assets/Scripts/UI/MainUIController.cs`
  - Thêm references cho FunctionPanel, InfoPanel, SettingsPanel
  - HandleRightHandGesture() giờ delegate tới đúng panel đang active
  - Thêm HandleInfoPanelSelection(), HandleResultsPanelSelection(), HandleSettingsPanelSelection()

---

## Hướng dẫn setup trong Unity

### Bước 1: Tạo HandPoseUIController GameObject
1. Tạo Empty GameObject, đặt tên **"HandPoseUIController"**
2. Gắn script `HandPoseUIController.cs` vào

### Bước 2: Gán references trong Inspector
| Field | Gán cho |
|-------|---------|
| `handPoseTest` | GameObject có HandPoseTest component |
| `mainUIController` | GameObject có MainUIController component |
| `uiCanvas` | Canvas chứa UI menu chính |
| `gestureStatusText` | (Tùy chọn) TextMeshProUGUI hiển thị debug |
| `gestureFeedbackPanel` | (Tùy chọn) Panel popup feedback |
| `gestureFeedbackText` | (Tùy chọn) Text trong feedback panel |

### Bước 3: Cập nhật MainUIController
Trong Inspector của MainUIController, gán thêm:
| Field | Gán cho |
|-------|---------|
| `functionPanel` | GameObject có FunctionPanel component (Panel_Function) |
| `infoPanel` | GameObject có InfoPanel component (Panel_Info) |
| `settingsPanel` | GameObject có SettingsPanel component (Panel_Settings) |

### Bước 4: Kiểm tra HandPoseTest
Đảm bảo HandPoseTest đã setup đầy đủ:
- `leftHandPoseEntries` đã có các pose: Fist, Open Hand, Pointing, Peace Sign, Three Fingers, Four Fingers
- `rightHandPoseEntries` đã có các pose: Fist, Pointing, Peace Sign, Three Fingers, Four Fingers, Thumbs Up, Thumbs Down

---

## Test trong Editor
Có thể test bằng Context Menu (chuột phải trên component):
- "Test: Bật Menu" / "Test: Tắt Menu"
- "Test: Tab 1" → "Test: Tab 4"
- "Test: Chọn mục 1" → "Test: Chọn mục 2"
- "Test: Xác nhận (👍)" / "Test: Từ chối (👎)" / "Test: Bookmark (✊)"
- "In Mapping Info" — in toàn bộ bảng mapping ra Console

---

## Mở rộng trong tương lai
- [ ] Thêm animation khi chuyển tab bằng gesture
- [ ] Thêm xử lý chi tiết cho InfoPanel (ghi lại mẫu, xóa profile)
- [ ] Thêm xử lý chi tiết cho ResultsPanel (cuộn, xem chi tiết)
- [ ] Thêm xử lý chi tiết cho SettingsPanel (toggle từng cài đặt)
- [ ] Kết nối Thumbs Up/Down với hệ thống cảnh báo AI thực tế
- [ ] Kết nối Fist (bookmark) với hệ thống lưu trữ tin nhắn

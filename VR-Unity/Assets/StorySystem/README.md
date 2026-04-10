# DanielLuong Story System

Hệ thống **story/dialogue** dựa trên JSON cho Unity.  
Hỗ trợ visual node editor, localization, media (BGM/SFX/Voice), command pipeline, animation, save/load.

---

## 📦 Cài đặt

### Cách 1: Copy thư mục (đơn giản nhất)
1. Copy toàn bộ thư mục `StorySystem/` vào `Assets/` của project mới
2. Đảm bảo project đã có các package sau (qua Package Manager):
   - **Newtonsoft Json** (`com.unity.nuget.newtonsoft-json`)
   - **TextMeshPro** (`com.unity.textmeshpro`)
   - **Input System** (`com.unity.inputsystem`)
3. Unity sẽ tự detect Assembly Definitions và compile

### Cách 2: Unity Package Manager (Local)
1. Trong Unity → **Window > Package Manager**
2. Click **+** → **Add package from disk...**
3. Chọn file `package.json` trong thư mục `StorySystem/`

---

## 🚀 Quick Start

### 1. Tạo Controller
- Tạo một **Empty GameObject** trong Scene
- Gắn component **StorySystemController**
- Controller sẽ tự khởi tạo tất cả sub-system

### 2. Chuẩn bị Story Data
Tạo thư mục cho story trong `Assets/Resources/Story/`:
```
Resources/
└── Story/
    └── MyStory/
        ├── MyStory.json              ← File story chính
        └── Localization/
            └── MyStory_vi-VN.json    ← File ngôn ngữ (tùy chọn)
```

### 3. Tạo Story bằng Editor
- Menu **Story System > Story Editor** để mở visual node editor
- Thiết kế luồng story bằng cách kéo thả nodes
- Save story ra file JSON

### 4. Kích hoạt Story
```csharp
// Cách 1: Dùng StoryTrigger component (kéo thả trong Inspector)
// Gắn StoryTrigger vào NPC hoặc Trigger Area, điền Story ID

// Cách 2: Gọi từ code
StorySystemController.Instance.LoadStoryById("MyStory");
```

### 5. Hiển thị UI
- Gắn component **StoryPlayerUI** vào Canvas
- Liên kết các UI elements (Text, Panel, Buttons) trong Inspector

---

## 📁 Cấu trúc Module

```
StorySystem/
├── Runtime/          ← Code chạy lúc game
│   ├── Core/         ← Logic chính (StoryManager, Parser, Localization...)
│   ├── Models/       ← Data models (StoryData, StoryNode, StoryChoice...)
│   └── UI/           ← UI components (StoryPlayerUI, StoryTrigger)
├── Editor/           ← Story Editor (chỉ chạy trong Unity Editor)
└── Samples~/         ← Ví dụ mẫu (không tự import)
```

---

## 🔧 Tính năng chính

| Tính năng | Mô tả |
|-----------|--------|
| **Visual Node Editor** | Thiết kế story bằng graph, kéo thả nodes |
| **JSON-driven** | Toàn bộ story data lưu trong JSON, dễ version control |
| **Localization** | Hỗ trợ đa ngôn ngữ (vi-VN, en-US, ...) |
| **Media System** | BGM crossfade, SFX pool, Voice-over |
| **Command Pipeline** | Hệ thống lệnh mở rộng (animation, VFX, camera...) |
| **Animation Director** | Điều khiển animation, VFX, camera shake/zoom |
| **Save/Load** | Lưu và load tiến độ story |
| **Variables** | Biến runtime cho branching logic |

---

## 📋 Dependencies

| Package | ID |
|---------|----|
| Newtonsoft Json | `com.unity.nuget.newtonsoft-json` |
| TextMeshPro | `com.unity.textmeshpro` |
| Input System | `com.unity.inputsystem` |

---

## 📖 Namespace

Tất cả script sử dụng namespace `DanielLuong.StorySystem.*`:
- `DanielLuong.StorySystem.Core`
- `DanielLuong.StorySystem.Models`
- `DanielLuong.StorySystem.Runtime`
- `DanielLuong.StorySystem.Editor`

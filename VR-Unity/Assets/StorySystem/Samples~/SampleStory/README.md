# Sample Story

Ví dụ mẫu cho DanielLuong Story System.

## Cách sử dụng

1. Copy thư mục `SampleStory/` vào `Assets/Resources/Story/` trong project của bạn
2. Copy file `SampleStory_vi-VN.json` vào `Assets/Resources/Story/SampleStory/Localization/`
3. Tạo Scene mới, thêm:
   - **StorySystemController** (Empty GameObject)
   - **StoryPlayerUI** (Canvas với các UI elements)
   - **StoryTrigger** hoặc gắn `TestStory.cs` để tự load khi Start

## Files

- `SampleStory.json` — File story data mẫu
- `Localization/SampleStory_vi-VN.json` — Bản dịch tiếng Việt
- `TestStory.cs` — Script test tự động load story khi Start

# VoiceAI – Tối ưu Performance

> Cập nhật: 2026-02-12

## Vấn đề gốc

Khi dừng nói, mất ~3.5 giây để debug nhảy sang "Speech ended" và nhận được text từ Wit.AI.

### Phân tích nguyên nhân (đã xác định 3 thủ phạm):

| # | Nguyên nhân | Thời gian lãng phí | Trạng thái |
|---|---|---|---|
| 1 | Đếm trùng silence (Sherpa VAD + State machine) | ~300ms | ✅ Đã sửa |
| 2 | `ComputePowerSpectrum` dùng DFT naïve O(N²) | ~1-2 giây | ✅ Đã sửa |
| 3 | Wit.AI network roundtrip | ~1-2 giây | ⏳ Chưa tối ưu |

---

## ✅ Đã hoàn thành

### 1. Sửa đếm trùng silence (`VoiceActivityDetector.cs`)

- **Vấn đề**: Sherpa VAD model đã chờ `MinSilenceDuration` bên trong trước khi flip `IsSpeechDetected()→false`. State machine bên ngoài lại đếm thêm lần nữa → x2 thời gian chờ.
- **Sửa**: Khi Sherpa model active (`_isInitialized`), state machine bên ngoài chuyển trạng thái ngay khi Sherpa báo silence, không đếm thêm.
- **Kết quả**: Tiết kiệm ~300ms. Biến `minSilenceDurationMs` trong Inspector giờ là nơi duy nhất điều khiển.

### 2. Thay DFT naïve → Cooley-Tukey FFT (`SentisEmbeddingExtractor.cs`)

- **Vấn đề**: `ComputePowerSpectrum` dùng DFT thô O(N²) → 298 frames × 201 bins × 400 ops = ~24 triệu lần `Cos/Sin`.
- **Sửa**: Cooley-Tukey radix-2 FFT O(N log N), zero-pad từ N=400 → 512 (power of 2). Reusable buffer tránh GC.
- **Kết quả**: Nhanh hơn ~20-35x (~50ms thay vì 1-2 giây).
- **Lưu ý**: FFT size thay đổi (400→512) nên Mel filterbank cũng thay đổi → cần **re-enroll giọng** sau update. Frequency resolution thực tế tốt hơn (31.25 Hz/bin thay vì 40 Hz/bin).

---

## ⏳ Đề xuất tối ưu trong tương lai

### 3. Giảm kích thước audio gửi Wit.AI

Hiện tại gửi WAV raw (~41 KB cho 1.3 giây). Có thể tối ưu:

#### 3a. VAD Trimming trước khi gửi (Dễ — khuyến nghị làm trước)

- Dùng `_vad.FilterSpeechOnly()` (đã có sẵn) để lọc bỏ khoảng lặng trong speech buffer trước khi encode WAV.
- Giảm ~20-30% kích thước.
- Không ảnh hưởng chất lượng STT.
- Chỉ cần thêm 1-2 dòng code trong `ProcessSpeechBuffer()`.

#### 3b. Nén audio (Opus/OGG) (Khó — cần thư viện ngoài)

- Wit.AI hỗ trợ: `audio/mpeg3`, `audio/ogg`, `audio/flac`, `audio/ulaw`.
- Opus nén cực tốt cho giọng nói: 41 KB WAV → ~3 KB Opus (~14x nhỏ hơn).
- Cần thêm thư viện encode Opus trong Unity (NuGet hoặc native plugin).
- Bottleneck chính là server processing time, không phải upload size → lợi ích thực tế giới hạn.

#### 3c. Giảm sample rate (Cân nhắc kỹ)

- 16kHz → 8kHz: giảm 50% kích thước.
- Nhưng **giảm nhẹ chất lượng** nhận diện tiếng Việt (mất dải tần 4-8 kHz chứa phụ âm).
- Không khuyến nghị.

### 4. Streaming STT (Thay đổi kiến trúc lớn)

- Thay vì chờ nói xong → gửi cả đoạn, chuyển sang gửi audio **realtime** trong khi đang nói.
- Wit.AI **không hỗ trợ** streaming trực tiếp.
- Nếu cần: chuyển sang dịch vụ khác (Google Speech-to-Text Streaming, Azure Speech, Whisper local).
- Ưu điểm: Text xuất hiện gần như realtime, không có delay sau khi dừng nói.
- Nhược điểm: Thay đổi kiến trúc lớn, tốn chi phí API, phức tạp hơn nhiều.

### 5. Chạy Embedding song song với Wit.AI

- Gửi WAV lên Wit.AI **đồng thời** với trích xuất embedding + verify.
- Sau khi sửa FFT, embedding chỉ mất ~50ms → lợi ích chỉ ~50ms.
- **Không đáng** tăng độ phức tạp code cho 50ms.

---

## Thứ tự ưu tiên đề xuất

1. ~~Sửa đếm trùng silence~~ ✅
2. ~~Thay DFT → FFT~~ ✅
3. **VAD Trimming trước gửi Wit.AI** ← Dễ làm, nên làm tiếp
4. Nén audio (nếu cần thiết)
5. Streaming STT (nếu muốn realtime)

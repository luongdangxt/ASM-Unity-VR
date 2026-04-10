# Hướng Dẫn Sử Dụng Unity Sentis với Model voxceleb_resnet34_LM.onnx

## 📋 Tổng Quan

Bạn đã được cung cấp 2 scripts mới để chạy model ONNX speaker embedding với Unity Sentis 2.5.0:

1. **SentisEmbeddingExtractor.cs** - Class chính để load và chạy model
2. **SentisModelTester.cs** - Script test/demo trong Unity Editor

## 🚀 Cách Sử Dụng

### Bước 1: Setup Model trong Unity

1. Mở Unity Editor
2. Đảm bảo file `voxceleb_resnet34_LM.onnx` đã ở trong folder `Assets/ModelAI/`
3. Chọn file ONNX trong Project window
4. Trong Inspector, Unity sẽ tự động import nó như một `ModelAsset`

### Bước 2: Tạo Test Scene

1. Tạo một Empty GameObject mới trong scene (GameObject → Create Empty)
2. Đặt tên là "SentisModelTester"
3. Attach script `SentisModelTester.cs` vào GameObject này:
   - Kéo thả script vào GameObject, hoặc
   - Click "Add Component" và tìm "SentisModelTester"

### Bước 3: Configure Inspector

Trong Inspector của GameObject "SentisModelTester":

1. **Model Asset**: Kéo file `voxceleb_resnet34_LM.onnx` từ folder `Assets/ModelAI/` vào đây
2. **Backend Type**: Chọn:
   - `CPU` - Chạy trên CPU (ổn định nhất, khuyến nghị cho test)
   - `GPUCompute` - Chạy trên GPU (nhanh hơn nếu có GPU tốt)
3. **Test Audio Clip**: Kéo một AudioClip (.wav) vào để test

### Bước 4: Test Model

Có 2 cách test:

#### Cách 1: Tự động khi Play
- Nhấn Play trong Unity Editor
- Model sẽ tự động load khi Start()
- Xem kết quả trong Console

#### Cách 2: Thủ công qua Context Menu
1. Right-click vào script trong Inspector
2. Chọn các menu items:
   - **"1. Load Model"** - Load model ONNX
   - **"2. Test Extract Embedding"** - Extract embedding từ audio clip
   - **"3. Test Compare Two Audio Clips"** - Hướng dẫn so sánh 2 audio

### Bước 5: Xem Kết Quả

Trong Console, bạn sẽ thấy:
```
[SentisTest] ✓ Model loaded thành công!
[SentisTest] Embedding dimension: 256
[SentisTest] Backend: CPU
[SentisTest] ✓ Extract thành công!
[SentisTest] Thời gian xử lý: 45.23ms
[SentisTest] Embedding preview: [0.1234, -0.5678, 0.9012, ...]
```

## 💻 Sử Dụng Trong Code

### Ví dụ 1: Load model và extract embedding

```csharp
using VoiceAI;
using Unity.Sentis;

// Khởi tạo
var extractor = new SentisEmbeddingExtractor();

// Load model
bool success = extractor.Initialize(modelAsset, BackendType.CPU);

if (success)
{
    // Extract embedding từ audio samples
    float[] samples = GetAudioSamples(); // 16kHz, mono
    float[] embedding = extractor.ExtractEmbedding(samples);
    
    if (embedding != null)
    {
        Debug.Log($"Embedding dimension: {embedding.Length}");
    }
}

// Cleanup khi không dùng nữa
extractor.Dispose();
```

### Ví dụ 2: So sánh 2 giọng nói

```csharp
// Extract embeddings từ 2 audio clips
float[] embedding1 = extractor.ExtractEmbedding(audioSamples1);
float[] embedding2 = extractor.ExtractEmbedding(audioSamples2);

// Tính cosine similarity
float similarity = SentisEmbeddingExtractor.CosineSimilarity(embedding1, embedding2);

// Similarity score:
// > 0.8  = Rất giống (có thể cùng người)
// 0.5-0.8 = Tương đối giống
// < 0.5  = Khác nhau (khác người)

Debug.Log($"Similarity: {similarity:F3}");
```

### Ví dụ 3: Tích hợp vào hệ thống hiện có

Nếu bạn muốn thay thế `SpeakerEmbeddingExtractor` cũ bằng Sentis:

```csharp
// Thay đổi trong VoiceProfileManager.cs hoặc nơi bạn dùng
// FROM:
// private SpeakerEmbeddingExtractor _extractor;

// TO:
private SentisEmbeddingExtractor _extractor;

// Khi initialize:
_extractor = new SentisEmbeddingExtractor();
_extractor.Initialize(modelAsset, BackendType.CPU);

// Các method còn lại tương tự:
float[] embedding = _extractor.ExtractEmbedding(samples);
```

## ⚙️ Yêu Cầu Model Input

Model `voxceleb_resnet34_LM.onnx` thường yêu cầu:

- **Sample rate**: 16000 Hz (16kHz)
- **Channels**: Mono (1 channel)
- **Input length**: Có thể thay đổi, thường 1-10 giây
- **Format**: Float array [-1.0, 1.0]

Script đã tự động xử lý:
- ✅ Normalize audio
- ✅ Truncate hoặc pad về độ dài chuẩn
- ✅ Convert stereo → mono
- ✅ Resample về 16kHz (nếu cần)

## 🔧 Troubleshooting

### Lỗi: "Model asset is null"
- Kiểm tra bạn đã kéo file ONNX vào Inspector chưa
- File ONNX phải nằm trong folder Assets/

### Lỗi: "Failed to load model"
- Kiểm tra Sentis package version (cần 2.5.0+)
- Thử đổi Backend Type thành CPU
- Kiểm tra file ONNX có corrupt không

### Model chạy chậm
- Đổi Backend Type thành GPUCompute (nếu có GPU)
- Giảm độ dài audio input
- Build project thay vì chạy trong Editor

### Embedding dimension khác với expected
- Kiểm tra Console logs khi load model để xem actual output shape
- Cập nhật `EXPECTED_INPUT_LENGTH` trong SentisEmbeddingExtractor.cs
- Model khác nhau có output shape khác nhau

## 📊 So Sánh với Sherpa-ONNX

| Feature | Sherpa-ONNX (Cũ) | Unity Sentis (Mới) |
|---------|------------------|-------------------|
| Platform | Native DLL | Pure C# + Burst |
| Cross-platform | Cần DLL riêng cho từng OS | Unity handles tất cả |
| Performance | Nhanh | Tương đương/Nhanh hơn |
| Stability | Dễ crash trong Editor | Ổn định hơn |
| GPU Support | Limited | Full support |
| Debugging | Khó (native code) | Dễ (managed code) |

## 🎯 Next Steps

1. Test với audio clips thực tế
2. Fine-tune `EXPECTED_INPUT_LENGTH` cho model của bạn
3. Integrate vào `VoiceProfileManager` hoặc các scripts khác
4. Profile performance và tối ưu nếu cần
5. Build và test trên các platforms khác nhau

## ❓ Câu Hỏi Thường Gặp

**Q: Có thể dùng model .sentis thay vì .onnx không?**
A: Có! Unity Sentis có thể import file ONNX và convert thành .sentis để load nhanh hơn.

**Q: Backend nào nên dùng?**
A: 
- Development: CPU (ổn định, dễ debug)
- Production: GPUCompute (nhanh hơn nếu có GPU)

**Q: Model này có thể chạy trên mobile không?**
A: Có! Sentis hỗ trợ iOS và Android. Test trên device thực để đảm bảo performance.

**Q: Làm sao để optimize performance?**
A:
- Dùng GPUCompute backend
- Reduce audio length nếu có thể
- Cache embeddings thay vì compute lại mỗi lần
- Build với IL2CPP và Burst enabled

---

**Tạo bởi**: Antigravity AI Assistant
**Ngày**: 2026-02-11
**Version**: 1.0

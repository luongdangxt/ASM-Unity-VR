# 🎤 Unity Sentis Speaker Embedding - Quick Start

## 📦 Files Đã Tạo

Bạn đã nhận được 5 files mới để chạy model ONNX với Unity Sentis:

### Core Files (Bắt buộc)
1. **`SentisEmbeddingExtractor.cs`** 
   - Class chính để load và chạy model ONNX
   - Thay thế cho Sherpa-ONNX
   - Location: `Assets/Scripts/VoiceAI/`

2. **`SentisEmbeddingManager.cs`**
   - MonoBehaviour wrapper với singleton pattern
   - Dễ dàng sử dụng từ các scripts khác
   - Location: `Assets/Scripts/VoiceAI/`

### Demo & Test Files (Optional)
3. **`SentisModelTester.cs`**
   - Script test model trong Unity Editor
   - Có Context Menu để test nhanh
   - Location: `Assets/Scripts/`

4. **`SentisIntegrationExample.cs`**
   - Ví dụ các use cases thực tế
   - Enrollment, Verification, Multi-speaker
   - Location: `Assets/Scripts/`

### Documentation
5. **`SENTIS_GUIDE.md`**
   - Hướng dẫn chi tiết đầy đủ
   - Location: `Assets/Scripts/VoiceAI/`

---

## ⚡ Quick Start (5 phút)

### Bước 1️⃣: Setup Scene

1. Tạo Empty GameObject tên **"SentisManager"**
2. Attach script `SentisEmbeddingManager.cs`
3. Trong Inspector:
   - **Model Asset**: Kéo `voxceleb_resnet34_LM.onnx` vào
   - **Backend Type**: Chọn `CPU`
   - **Auto Load On Awake**: ✅ Check

### Bước 2️⃣: Test Model

**Cách 1: Dùng SentisModelTester**
1. Tạo GameObject mới tên **"ModelTester"**
2. Attach script `SentisModelTester.cs`
3. Gán Model Asset và Test Audio Clip
4. Play → Check Console

**Cách 2: Từ Code**
```csharp
// Lấy reference đến manager
var manager = SentisEmbeddingManager.Instance;

// Extract embedding
float[] samples = ...; // Audio samples 16kHz
float[] embedding = manager.ExtractEmbedding(samples);

// So sánh 2 giọng
float similarity = manager.ComputeSimilarity(emb1, emb2);
```

### Bước 3️⃣: Integrate vào Code Hiện Tại

Xem file `SentisIntegrationExample.cs` để hiểu cách integrate vào các use cases:
- Voice Enrollment
- Voice Verification  
- Multi-Speaker Detection
- Real-time Monitoring

---

## 🔄 Migration từ Sherpa-ONNX

Nếu bạn đang dùng `SpeakerEmbeddingExtractor` (Sherpa-ONNX), đây là cách migrate:

### Before (Sherpa-ONNX)
```csharp
using VoiceAI;

private SpeakerEmbeddingExtractor _extractor;

void Start() {
    _extractor = new SpeakerEmbeddingExtractor();
    _extractor.Initialize("path/to/model.onnx");
    
    float[] embedding = _extractor.ExtractEmbedding(samples);
}
```

### After (Sentis) - Option 1: Direct Use
```csharp
using VoiceAI;
using Unity.Sentis;

private SentisEmbeddingExtractor _extractor;
private ModelAsset _modelAsset; // Assign in Inspector

void Start() {
    _extractor = new SentisEmbeddingExtractor();
    _extractor.Initialize(_modelAsset, BackendType.CPU);
    
    float[] embedding = _extractor.ExtractEmbedding(samples);
}
```

### After (Sentis) - Option 2: Use Manager (Recommended)
```csharp
using VoiceAI;

// Setup SentisEmbeddingManager trong scene trước
private SentisEmbeddingManager _manager;

void Start() {
    _manager = SentisEmbeddingManager.Instance;
    float[] embedding = _manager.ExtractEmbedding(samples);
}
```

---

## 📊 Model Requirements

Model `voxceleb_resnet34_LM.onnx`:

| Property | Value |
|----------|-------|
| Sample Rate | 16000 Hz |
| Channels | Mono (1 channel) |
| Input Length | ~3 seconds (48000 samples) |
| Output | 256-dim vector (thường) |
| Format | Float32 [-1, 1] |

Script tự động xử lý:
- ✅ Normalize audio
- ✅ Resample về 16kHz
- ✅ Convert stereo → mono
- ✅ Pad/truncate về độ dài chuẩn

---

## 🎯 Use Cases

### 1. Voice Enrollment (Đăng ký)
```csharp
float[] userVoice = GetMicAudio();
float[] embedding = manager.ExtractEmbedding(userVoice);
SaveToDatabase(userId, embedding);
```

### 2. Voice Verification (Xác thực)
```csharp
float[] stored = LoadFromDatabase(userId);
float[] current = manager.ExtractEmbedding(GetMicAudio());
bool verified = manager.VerifySameSpeaker(stored, current);
```

### 3. Multi-Speaker Detection
```csharp
float[] emb1 = manager.ExtractEmbedding(clip1);
float[] emb2 = manager.ExtractEmbedding(clip2);
float similarity = manager.ComputeSimilarity(emb1, emb2);

if (similarity > 0.8f) {
    Debug.Log("Cùng người");
}
```

---

## 🐛 Troubleshooting

| Vấn đề | Giải pháp |
|--------|-----------|
| "Model asset is null" | Kiểm tra đã gán file ONNX trong Inspector chưa |
| "Failed to load model" | Đổi Backend Type → CPU, check Sentis version |
| Model chạy chậm | Đổi Backend → GPUCompute (nếu có GPU) |
| Crash khi Play | Check Unity console logs, có thể model format không đúng |
| Embedding dimension sai | Check Console logs khi load model, update EXPECTED_INPUT_LENGTH |

---

## ⚙️ Configuration

### Tuning Performance

**Development (Editor)**
```csharp
backendType = BackendType.CPU; // Ổn định, dễ debug
```

**Production (Build)**
```csharp
backendType = BackendType.GPUCompute; // Nhanh hơn nếu có GPU
```

### Model Input Length

Trong `SentisEmbeddingExtractor.cs`, dòng 21:
```csharp
private const int EXPECTED_INPUT_LENGTH = 48000; // 3s @ 16kHz
```

Thay đổi theo model của bạn:
- 1 giây = 16000
- 2 giây = 32000
- 3 giây = 48000
- 5 giây = 80000

### Similarity Threshold

Trong verification:
```csharp
bool verified = manager.VerifySameSpeaker(
    emb1, emb2, 
    threshold: 0.75f  // Thay đổi từ 0.5-0.9
);
```

Recommended thresholds:
- **0.95+** = Rất chặt (ít false positive, nhiều false negative)
- **0.80-0.90** = Balanced (khuyến nghị)
- **0.70-0.75** = Lỏng hơn (nhiều false positive)

---

## 📈 Performance Tips

1. **Cache embeddings**: Không extract lại nếu audio không đổi
2. **Batch processing**: Process nhiều clips cùng lúc nếu có thể
3. **GPU backend**: Dùng GPUCompute cho production builds
4. **Reduce audio length**: Dùng audio ngắn nhất có thể (1-3s)
5. **Build optimizations**: Enable IL2CPP + Burst

---

## 🔗 Next Steps

1. ✅ Test với model trong Unity Editor
2. ✅ Integrate vào code hiện có (VoiceProfileManager, etc.)
3. ✅ Test với audio samples thực tế
4. ⬜ Profile performance và optimize
5. ⬜ Build và test trên target platforms (Windows/Android/iOS)
6. ⬜ Fine-tune thresholds dựa trên data thực tế

---

## 📚 Additional Resources

- **Sentis Documentation**: [Unity Sentis Manual](https://docs.unity3d.com/Packages/com.unity.sentis@latest)
- **ONNX Models**: Tìm thêm pre-trained models tại [ONNX Model Zoo](https://github.com/onnx/models)
- **Speaker Embedding**: [VoxCeleb Dataset](https://www.robots.ox.ac.uk/~vgg/data/voxceleb/)

---

## ❓ FAQs

**Q: Có thể dùng model khác ngoài VoxCeleb không?**  
A: Có! Bất kỳ ONNX model nào có input audio và output embedding vector.

**Q: Performance so với Sherpa-ONNX?**  
A: Tương đương hoặc nhanh hơn, đặc biệt khi dùng GPU backend.

**Q: Có support mobile không?**  
A: Có! Sentis hỗ trợ iOS và Android. Test trên device thực.

**Q: Làm sao debug nếu model không hoạt động?**  
A: Check Console logs khi load model, verify input/output shapes.

---

**Created by**: Antigravity AI Assistant  
**Date**: 2026-02-11  
**Sentis Version**: 2.5.0  
**Unity Version**: 2022.3+ recommended

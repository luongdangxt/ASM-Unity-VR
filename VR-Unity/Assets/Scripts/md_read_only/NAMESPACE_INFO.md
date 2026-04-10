# ⚠️ QUAN TRỌNG: Namespace Của Unity Sentis

## 🔍 Vấn Đề

Khi sử dụng package **`com.unity.ai.inference` version 2.5.0**, namespace ĐÚNG là:

```csharp
using Unity.Sentis;  // ✅ ĐÚNG cho Sentis 2.5.0
```

**KHÔNG PHẢI**:
```csharp
using Unity.InferenceEngine;  // ❌ SAI - Đây là namespace cũ
```

## 📦 Package vs Namespace

| Package Name | Unity Package | Namespace |
|--------------|---------------|-----------|
| `com.unity.ai.inference` 2.5.0 | Unity Sentis 2.5.0 | **`Unity.Sentis`** |
| `com.unity.barracuda` (deprecated) | Barracuda | `Unity.Barracuda` |

## 🛠️ Các Classes Chính

Với `using Unity.Sentis;`, bạn sẽ có access đến:

```csharp
// Model & Loading
ModelAsset
Model
ModelLoader

// Execution
Worker
BackendType (CPU, GPUCompute, etc.)

// Tensors
TensorFloat
TensorInt
TensorShape

// Device
DeviceType
```

## ✅ Code Mẫu Đúng

```csharp
using UnityEngine;
using Unity.Sentis;  // ← QUAN TRỌNG!

public class MyAIScript : MonoBehaviour
{
    [SerializeField] private ModelAsset modelAsset;
    private Model model;
    private Worker worker;
    
    void Start()
    {
        // Load model
        model = ModelLoader.Load(modelAsset);
        
        // Create worker
        worker = new Worker(model, BackendType.CPU);
        
        // Create input tensor
        var inputShape = new TensorShape(1, 224, 224, 3);
        var inputTensor = new TensorFloat(inputShape, new float[224*224*3]);
        
        // Run inference
        worker.Schedule(inputTensor);
        
        // Get output
        var output = worker.PeekOutput() as TensorFloat;
        output.CompleteOperationsAndDownload();
        
        // Cleanup
        inputTensor.Dispose();
        worker.Dispose();
    }
}
```

## 🚫 Lỗi Thường Gặp

### Lỗi 1: Type not found
```
error CS0246: The type or namespace name 'IWorker' could not be found
error CS0246: The type or namespace name 'TensorFloat' could not be found
```

**Nguyên nhân**: Thiếu `using Unity.Sentis;`

**Giải pháp**: Thêm `using Unity.Sentis;` ở đầu file

### Lỗi 2: Wrong namespace
```
error CS0234: The type or namespace name 'InferenceEngine' does not exist
```

**Nguyên nhân**: Đang dùng namespace cũ `Unity.InferenceEngine`

**Giải pháp**: Đổi thành `Unity.Sentis`

## 📝 Checklist Khi Gặp Lỗi

- [ ] Đã add `using Unity.Sentis;` chưa?
- [ ] Có đang dùng `Unity.InferenceEngine` không? (phải đổi thành `Unity.Sentis`)
- [ ] Package `com.unity.ai.inference` đã được install chưa?
- [ ] Version của package có đúng 2.5.0 không?

## 🔗 Tài Liệu Tham Khảo

- [Unity Sentis Manual](https://docs.unity3d.com/Packages/com.unity.sentis@latest)
- [Sentis API Reference](https://docs.unity3d.com/Packages/com.unity.sentis@latest/api/Unity.Sentis.html)

---

**Ghi chú**: Nếu bạn thấy bất kỳ reference nào đến `Unity.InferenceEngine` trong code, đó là lỗi và cần đổi thành `Unity.Sentis`.

**Tạo**: 2026-02-11  
**Package**: com.unity.ai.inference 2.5.0

using UnityEngine;

namespace VoiceAI
{
    /// <summary>
    /// ScriptableObject cấu hình tập trung cho toàn bộ hệ thống Voice AI.
    /// Tạo asset qua menu: Create > VoiceAI > Config
    /// Kéo thả vào VoiceAIManager — mọi cài đặt ở 1 nơi duy nhất.
    /// </summary>
    [CreateAssetMenu(fileName = "VoiceAIConfig", menuName = "VoiceAI/Config", order = 0)]
    public class VoiceAIConfig : ScriptableObject
    {
        // ═══════════════════════════════════════
        //  AUDIO
        // ═══════════════════════════════════════
        [Header("═══ Audio Settings ═══")]
        
        [Tooltip("Tần số lấy mẫu (Hz). 16000 là chuẩn cho speech")]
        public int sampleRate = 16000;
        
        [Tooltip("Kích thước buffer microphone (giây). Tăng lên nếu nói liên tục quá thời gian này")]
        public int recordingLengthSec = 60;
        
        [Tooltip("Kích thước mỗi chunk xử lý (ms). Nhỏ hơn = phản hồi nhanh hơn nhưng tốn CPU")]
        public float chunkDurationMs = 100f;

        // ═══════════════════════════════════════
        //  VAD (Voice Activity Detection)
        // ═══════════════════════════════════════
        [Header("═══ VAD (Voice Activity Detection) ═══")]
        
        [Range(0.3f, 0.8f)]
        [Tooltip("Ngưỡng xác suất để phát hiện giọng nói (0-1). Cao hơn = ít false positive")]
        public float vadSpeechThreshold = 0.5f;
        
        [Range(100, 2000)]
        [Tooltip("Thời gian im lặng để coi như KẾT THÚC câu nói (ms). Tăng lên nếu hay bị ngắt khi lấy hơi")]
        public int minSilenceDurationMs = 500;
        
        [Range(100, 1000)]
        [Tooltip("Thời gian có tiếng nói để coi như BẮT ĐẦU nói (ms)")]
        public int minSpeechStartDurationMs = 250;
        
        [Range(200, 1500)]
        [Tooltip("Thời gian buffer TRƯỚC khi phát hiện speech (ms). Giúp tránh mất đoạn đầu câu nói")]
        public int preSpeechBufferDurationMs = 500;

        // ═══════════════════════════════════════
        //  SPEAKER VERIFICATION
        // ═══════════════════════════════════════
        [Header("═══ Speaker Verification ═══")]
        
        [Range(0f, 1f)]
        [Tooltip("Ngưỡng similarity để nhận diện. Thấp hơn = dễ match hơn (khuyến nghị: 0.4-0.5)")]
        public float verificationThreshold = 0.45f;
        
        [Range(0f, 0.2f)]
        [Tooltip("Vùng không chắc chắn quanh threshold. Cao hơn = ít flip-flop hơn")]
        public float confidenceMargin = 0.08f;
        
        [Tooltip("Thời lượng giọng nói tối thiểu để verification (giây)")]
        public float minSpeechDurationSec = 1.0f;
        
        [Range(3f, 15f)]
        [Tooltip("Thời gian ghi âm khi enrollment/add sample (giây). Càng dài = càng chính xác")]
        public float enrollmentDurationSec = 10f;

        // ═══════════════════════════════════════
        //  MODEL SETTINGS
        // ═══════════════════════════════════════
        [Header("═══ Model Settings ═══")]
        
        [Tooltip("Đường dẫn VAD model (relative tới StreamingAssets)")]
        public string vadModelName = "VoiceModels/silero_vad.onnx";
        
        [Tooltip("Backend type cho Sentis inference")]
        public Unity.InferenceEngine.BackendType sentisBackendType = Unity.InferenceEngine.BackendType.CPU;

        // ═══════════════════════════════════════
        //  DEBUG
        // ═══════════════════════════════════════
        [Header("═══ Debug ═══")]
        
        [Tooltip("Bật/tắt log debug trong Console")]
        public bool logDebugInfo = true;
        
        [Tooltip("Tự động lưu audio segment ra file WAV để debug")]
        public bool saveAudioSegments = true;
    }
}

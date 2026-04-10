using System;

namespace VoiceAI
{
    /// <summary>
    /// Interface cho Speaker Embedding Extractor
    /// Hiện tại sử dụng Unity Sentis (SentisEmbeddingExtractor)
    /// 
    /// QUAN TRỌNG: Unity Sentis Worker.Schedule() và ReadbackAndClone() 
    /// sử dụng NativeArray với Allocator.Temp, CHỈ ĐƯỢC PHÉP chạy trên main thread.
    /// 
    /// Pipeline 3 phase (ZERO main thread blocking):
    ///   1. PrepareMelFeatures() — Thread-safe, chạy trên background thread (~40ms)
    ///   2. StartInferenceAsync() — Main thread, chỉ schedule + request readback (~1ms)
    ///   3. Poll IsInferenceReady() mỗi frame → CompleteInference() khi xong (~1ms)
    /// </summary>
    public interface IEmbeddingExtractor : IDisposable
    {
        /// <summary>True nếu model đã được load thành công</summary>
        bool IsInitialized { get; }
        
        /// <summary>Số chiều của embedding vector</summary>
        int EmbeddingDimension { get; }
        
        /// <summary>True nếu đang có inference async đang chạy</summary>
        bool IsInferenceRunning { get; }
        
        /// <summary>
        /// Trích xuất embedding ĐỒNG BỘ — BLOCKING (MAIN THREAD ONLY)
        /// Chỉ dùng cho enrollment flow (hiếm khi gọi).
        /// </summary>
        float[] ExtractEmbedding(float[] samples);
        
        /// <summary>
        /// Phase 1: Tiền xử lý audio → Mel Filterbank features (THREAD-SAFE)
        /// Chạy được trên background thread — chỉ C# thuần, không Unity API.
        /// Đây là phần nặng nhất (~30-60ms).
        /// </summary>
        MelFeaturesData PrepareMelFeatures(float[] samples);
        
        // ═══════════════════════════════════════
        //  ASYNC INFERENCE (NON-BLOCKING)
        // ═══════════════════════════════════════
        
        /// <summary>
        /// Phase 2a: Bắt đầu inference KHÔNG BLOCKING (MAIN THREAD ONLY, ~1ms)
        /// Gọi Schedule() + ReadbackRequest() rồi return ngay.
        /// Computation chạy song song trên Burst job worker threads.
        /// </summary>
        /// <returns>True nếu bắt đầu thành công</returns>
        bool StartInferenceAsync(MelFeaturesData melData);
        
        /// <summary>
        /// Phase 2b: Kiểm tra inference đã xong chưa (MAIN THREAD, ~0ms)
        /// Gọi mỗi frame. Khi return true → gọi CompleteInference().
        /// </summary>
        bool IsInferenceReady();
        
        /// <summary>
        /// Phase 2c: Lấy embedding khi inference xong (MAIN THREAD, ~1-2ms)
        /// Chỉ gọi SAU KHI IsInferenceReady() return true.
        /// </summary>
        /// <returns>Embedding vector hoặc null nếu lỗi</returns>
        float[] CompleteInference();
        
        /// <summary>
        /// [DEPRECATED] Giữ lại để tương thích — dùng async flow thay thế.
        /// </summary>
        float[] RunInference(MelFeaturesData melData);
    }
    
    /// <summary>
    /// Cấu trúc lưu dữ liệu Mel features đã tiền xử lý
    /// Truyền từ background thread → main thread để chạy inference
    /// </summary>
    public class MelFeaturesData
    {
        /// <summary>Mel features đã flatten thành 1D array</summary>
        public float[] FlatFeatures;
        
        /// <summary>Số frames (chiều thời gian)</summary>
        public int NumFrames;
        
        /// <summary>Số mel bins (thường = 80)</summary>
        public int NumMels;
        
        /// <summary>Audio samples gốc (để fallback nếu cần)</summary>
        public float[] OriginalSamples;
    }
}

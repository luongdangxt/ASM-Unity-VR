using System;
using System.Collections.Generic;
using UnityEngine;

namespace VoiceAI
{
    /// <summary>
    /// Xác minh người nói bằng cách so sánh embedding với profile đã đăng ký
    /// Hỗ trợ multi-sample enrollment và score smoothing
    /// </summary>
    public class SpeakerVerifier
    {
        // Multi-sample enrollment: lưu nhiều embedding samples
        private List<float[]> _ownerEmbeddings;
        private float[] _averageEmbedding;
        private float _threshold;
        
        // Score smoothing để tránh dao động
        private Queue<float> _recentScores;
        private const int MAX_SCORE_HISTORY = 5;
        
        // Confidence margin - khoảng không chắc chắn quanh threshold
        private float _confidenceMargin = 0.08f;
        
        // Tracking cho debug
        private int _consecutiveUserCount = 0;
        private int _consecutiveStrangerCount = 0;
        private const int CONSECUTIVE_THRESHOLD = 2; // Cần 2 lần liên tiếp mới đổi kết quả
        
        private SpeakerRole _lastStableRole = SpeakerRole.UNKNOWN;
        
        /// <summary>True nếu đã có profile chủ nhân</summary>
        public bool HasOwnerProfile => _averageEmbedding != null;
        
        /// <summary>Số lượng embedding samples đã đăng ký</summary>
        public int EnrollmentSampleCount => _ownerEmbeddings?.Count ?? 0;
        
        /// <summary>Ngưỡng cosine similarity để coi là match</summary>
        public float Threshold
        {
            get => _threshold;
            set => _threshold = Mathf.Clamp(value, 0f, 1f);
        }
        
        /// <summary>Confidence margin quanh threshold</summary>
        public float ConfidenceMargin
        {
            get => _confidenceMargin;
            set => _confidenceMargin = Mathf.Clamp(value, 0f, 0.2f);
        }

        /// <summary>
        /// Khởi tạo SpeakerVerifier
        /// </summary>
        /// <param name="threshold">Ngưỡng similarity (0-1). Cao hơn = khó match hơn</param>
        public SpeakerVerifier(float threshold = 0.5f)
        {
            _threshold = Mathf.Clamp(threshold, 0f, 1f);
            _ownerEmbeddings = new List<float[]>();
            _recentScores = new Queue<float>();
        }

        /// <summary>
        /// Đăng ký embedding của chủ nhân (thêm vào danh sách samples)
        /// </summary>
        /// <param name="embedding">Embedding vector từ giọng mẫu</param>
        /// <param name="replaceExisting">True để thay thế tất cả samples cũ</param>
        public void RegisterOwner(float[] embedding, bool replaceExisting = true)
        {
            if (embedding == null || embedding.Length == 0)
            {
                Debug.LogError("[Verifier] Cannot register null or empty embedding");
                return;
            }

            if (replaceExisting)
            {
                _ownerEmbeddings.Clear();
            }
            
            // Copy embedding
            float[] copy = new float[embedding.Length];
            Array.Copy(embedding, copy, embedding.Length);
            _ownerEmbeddings.Add(copy);
            
            // Recalculate average embedding
            UpdateAverageEmbedding();
            
            Debug.Log($"[Verifier] Owner registered. Embedding dim: {embedding.Length}, Total samples: {_ownerEmbeddings.Count}");
        }
        
        /// <summary>
        /// Thêm một embedding sample mới (không xóa cũ)
        /// </summary>
        public void AddOwnerSample(float[] embedding)
        {
            RegisterOwner(embedding, replaceExisting: false);
        }
        
        /// <summary>
        /// Cập nhật average embedding từ tất cả samples
        /// </summary>
        private void UpdateAverageEmbedding()
        {
            if (_ownerEmbeddings.Count == 0)
            {
                _averageEmbedding = null;
                return;
            }
            
            int dim = _ownerEmbeddings[0].Length;
            _averageEmbedding = new float[dim];
            
            // Sum all embeddings
            foreach (var emb in _ownerEmbeddings)
            {
                for (int i = 0; i < dim; i++)
                {
                    _averageEmbedding[i] += emb[i];
                }
            }
            
            // Average
            for (int i = 0; i < dim; i++)
            {
                _averageEmbedding[i] /= _ownerEmbeddings.Count;
            }
            
            // Normalize
            float norm = 0f;
            for (int i = 0; i < dim; i++)
            {
                norm += _averageEmbedding[i] * _averageEmbedding[i];
            }
            norm = Mathf.Sqrt(norm);
            
            if (norm > 0)
            {
                for (int i = 0; i < dim; i++)
                {
                    _averageEmbedding[i] /= norm;
                }
            }
        }

        /// <summary>
        /// Xác minh một embedding có phải của chủ nhân không
        /// MỖI LẦN VERIFY LÀ ĐỘC LẬP - không dùng score history
        /// </summary>
        /// <param name="embedding">Embedding cần xác minh</param>
        /// <returns>Kết quả verification với role và score</returns>
        public VerificationResult Verify(float[] embedding)
        {
            var result = new VerificationResult
            {
                Role = SpeakerRole.UNKNOWN,
                Score = 0f,
                RawScore = 0f,
                Confidence = VerificationConfidence.Unknown
            };

            if (!HasOwnerProfile)
            {
                Debug.LogWarning("[Verifier] No owner profile registered. Returning STRANGER.");
                result.Role = SpeakerRole.STRANGER;
                result.Confidence = VerificationConfidence.High;
                return result;
            }

            if (embedding == null)
            {
                result.Role = SpeakerRole.UNKNOWN;
                return result;
            }

            // Calculate cosine similarity với average embedding
            float avgScore = SentisEmbeddingExtractor.CosineSimilarity(_averageEmbedding, embedding);
            result.RawScore = avgScore;
            
            // Tính score với từng sample và lấy MAX - đây là score quyết định
            float maxScore = avgScore;
            if (_ownerEmbeddings.Count > 1)
            {
                foreach (var ownerEmb in _ownerEmbeddings)
                {
                    float sampleScore = SentisEmbeddingExtractor.CosineSimilarity(ownerEmb, embedding);
                    maxScore = Mathf.Max(maxScore, sampleScore);
                }
            }
            
            // KHÔNG DÙNG SMOOTHING - trực tiếp dùng maxScore
            result.Score = maxScore;
            
            // Xác định confidence level
            float lowerBound = _threshold - _confidenceMargin;
            float upperBound = _threshold + _confidenceMargin;
            
            if (maxScore >= upperBound)
            {
                result.Confidence = VerificationConfidence.High;
                result.Role = SpeakerRole.USER;
            }
            else if (maxScore <= lowerBound)
            {
                result.Confidence = VerificationConfidence.High;
                result.Role = SpeakerRole.STRANGER;
            }
            else
            {
                // Trong vùng không chắc chắn - vẫn quyết định nhưng confidence thấp
                result.Confidence = VerificationConfidence.Low;
                result.Role = maxScore >= _threshold ? SpeakerRole.USER : SpeakerRole.STRANGER;
            }
            
            // Detailed logging - không còn queue
            Debug.Log($"[Verifier] Avg: {avgScore:F3}, Max: {maxScore:F3}, " +
                     $"Threshold: {_threshold:F3}±{_confidenceMargin:F3}, " +
                     $"Role: {result.Role}, Confidence: {result.Confidence}");

            return result;
        }
        
        /// <summary>
        /// Tính smoothed score từ history sử dụng MEDIAN
        /// Median không bị ảnh hưởng bởi outliers (score thấp do audio ngắn)
        /// </summary>
        private float CalculateSmoothedScore()
        {
            if (_recentScores.Count == 0) return 0f;
            
            float[] scores = _recentScores.ToArray();
            
            // Sort để tính median
            Array.Sort(scores);
            
            int count = scores.Length;
            float median;
            
            if (count % 2 == 0)
            {
                // Số chẵn: trung bình 2 giá trị giữa
                median = (scores[count / 2 - 1] + scores[count / 2]) / 2f;
            }
            else
            {
                // Số lẻ: giá trị giữa
                median = scores[count / 2];
            }
            
            return median;
        }

        /// <summary>
        /// Lấy embedding trung bình của chủ nhân (copy)
        /// </summary>
        public float[] GetOwnerEmbedding()
        {
            if (_averageEmbedding == null) return null;
            
            float[] copy = new float[_averageEmbedding.Length];
            Array.Copy(_averageEmbedding, copy, _averageEmbedding.Length);
            return copy;
        }
        
        /// <summary>
        /// Lấy tất cả embedding samples
        /// </summary>
        public List<float[]> GetAllOwnerEmbeddings()
        {
            var result = new List<float[]>();
            foreach (var emb in _ownerEmbeddings)
            {
                float[] copy = new float[emb.Length];
                Array.Copy(emb, copy, emb.Length);
                result.Add(copy);
            }
            return result;
        }

        /// <summary>
        /// Load embedding trực tiếp (từ storage)
        /// </summary>
        public void LoadOwnerEmbedding(float[] embedding)
        {
            if (embedding != null && embedding.Length > 0)
            {
                RegisterOwner(embedding, replaceExisting: true);
            }
        }
        
        /// <summary>
        /// Load nhiều embeddings (từ storage)
        /// </summary>
        public void LoadOwnerEmbeddings(List<float[]> embeddings)
        {
            if (embeddings == null || embeddings.Count == 0) return;
            
            _ownerEmbeddings.Clear();
            foreach (var emb in embeddings)
            {
                if (emb != null && emb.Length > 0)
                {
                    float[] copy = new float[emb.Length];
                    Array.Copy(emb, copy, emb.Length);
                    _ownerEmbeddings.Add(copy);
                }
            }
            UpdateAverageEmbedding();
            
            Debug.Log($"[Verifier] Loaded {_ownerEmbeddings.Count} owner embeddings");
        }

        /// <summary>
        /// Xóa profile chủ nhân
        /// </summary>
        public void ClearOwnerProfile()
        {
            _ownerEmbeddings.Clear();
            _averageEmbedding = null;
            _recentScores.Clear();
            _consecutiveUserCount = 0;
            _consecutiveStrangerCount = 0;
            _lastStableRole = SpeakerRole.UNKNOWN;
            Debug.Log("[Verifier] Owner profile cleared");
        }
        
        /// <summary>
        /// Reset score history (gọi khi bắt đầu session mới)
        /// </summary>
        public void ResetScoreHistory()
        {
            _recentScores.Clear();
            _consecutiveUserCount = 0;
            _consecutiveStrangerCount = 0;
            Debug.Log("[Verifier] Score history reset");
        }
    }

    /// <summary>
    /// Mức độ tin cậy của kết quả verification
    /// </summary>
    public enum VerificationConfidence
    {
        Unknown,
        Low,    // Score nằm trong vùng không chắc chắn (gần threshold)
        High    // Score rõ ràng trên hoặc dưới threshold
    }

    /// <summary>
    /// Kết quả xác minh người nói
    /// </summary>
    public struct VerificationResult
    {
        /// <summary>Vai trò: USER, STRANGER, hoặc UNKNOWN</summary>
        public SpeakerRole Role;
        
        /// <summary>Smoothed cosine similarity score (0-1)</summary>
        public float Score;
        
        /// <summary>Raw score trước khi smoothing</summary>
        public float RawScore;
        
        /// <summary>Mức độ tin cậy của kết quả</summary>
        public VerificationConfidence Confidence;
        
        public override string ToString()
        {
            return $"Role: {Role}, Score: {Score:F3} (raw: {RawScore:F3}), Confidence: {Confidence}";
        }
    }
}

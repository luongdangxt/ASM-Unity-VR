using System;
using System.Collections.Generic;

namespace ScamDetection
{
    /// <summary>
    /// Mức độ nguy hiểm của cuộc hội thoại
    /// </summary>
    public enum RiskLevel
    {
        SAFE,       // An toàn
        LOW,        // Thấp - có vài dấu hiệu nhẹ
        MEDIUM,     // Trung bình - cần cảnh giác
        HIGH,       // Cao - nhiều dấu hiệu lừa đảo
        CRITICAL    // Nghiêm trọng - gần như chắc chắn lừa đảo
    }

    /// <summary>
    /// Kết quả phân tích lừa đảo từ AI
    /// </summary>
    [Serializable]
    public class ScamAnalysisResult
    {
        /// <summary>Mức độ nguy hiểm</summary>
        public RiskLevel RiskLevel;

        /// <summary>Điểm nguy hiểm 0-100</summary>
        public int RiskScore;

        /// <summary>Loại lừa đảo (nếu có)</summary>
        public string ScamType;

        /// <summary>Tóm tắt tình huống</summary>
        public string Summary;

        /// <summary>Cảnh báo hiển thị cho người dùng</summary>
        public string WarningMessage;

        /// <summary>Lời khuyên cụ thể</summary>
        public string Advice;

        /// <summary>Các câu/cụm từ đáng ngờ</summary>
        public List<string> SuspiciousPhrase;

        /// <summary>Tóm tắt tích lũy của cuộc hội thoại (dùng cho Chiến lược 3)</summary>
        public string ConversationSummary;

        /// <summary>Thời điểm phân tích</summary>
        public long AnalysisTimestamp;

        public ScamAnalysisResult()
        {
            RiskLevel = RiskLevel.SAFE;
            RiskScore = 0;
            ScamType = "Không phát hiện";
            Summary = "";
            WarningMessage = "";
            Advice = "";
            SuspiciousPhrase = new List<string>();
            ConversationSummary = "";
            AnalysisTimestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }
    }
}

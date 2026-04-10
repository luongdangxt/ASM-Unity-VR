using System;
using System.Collections.Generic;
using UnityEngine;

namespace ScamDetection
{
    /// <summary>
    /// Parse JSON response từ AI thành ScamAnalysisResult
    /// Không dùng thư viện ngoài (tương tự cách project VoiceAI đã làm)
    /// </summary>
    public static class ScamResponseParser
    {
        /// <summary>
        /// Parse raw JSON string từ AI thành ScamAnalysisResult
        /// </summary>
        public static ScamAnalysisResult Parse(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                Debug.LogWarning("[ScamParser] JSON rỗng, trả về kết quả mặc định");
                return new ScamAnalysisResult();
            }

            var result = new ScamAnalysisResult();

            try
            {
                // Parse risk_level
                string riskLevelStr = ExtractStringValue(json, "risk_level");
                result.RiskLevel = ParseRiskLevel(riskLevelStr);

                // Parse risk_score
                result.RiskScore = ExtractIntValue(json, "risk_score");

                // Parse string fields
                result.ScamType = ExtractStringValue(json, "scam_type") ?? "Không phát hiện";
                result.Summary = ExtractStringValue(json, "summary") ?? "";
                result.WarningMessage = ExtractStringValue(json, "warning_message") ?? "";
                result.Advice = ExtractStringValue(json, "advice") ?? "";
                result.ConversationSummary = ExtractStringValue(json, "conversation_summary") ?? "";

                // Parse suspicious_phrases array
                result.SuspiciousPhrase = ExtractStringArray(json, "suspicious_phrases");

                result.AnalysisTimestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            }
            catch (Exception e)
            {
                Debug.LogError($"[ScamParser] Lỗi parse JSON: {e.Message}");
                result.Summary = "Lỗi phân tích response từ AI";
            }

            return result;
        }

        /// <summary>
        /// Trích xuất giá trị string từ JSON theo key
        /// </summary>
        private static string ExtractStringValue(string json, string key)
        {
            string searchKey = $"\"{key}\"";
            int keyIdx = json.IndexOf(searchKey);
            if (keyIdx == -1) return null;

            // Tìm dấu : sau key
            int colonIdx = json.IndexOf(":", keyIdx + searchKey.Length);
            if (colonIdx == -1) return null;

            // Bỏ qua whitespace
            int pos = colonIdx + 1;
            while (pos < json.Length && char.IsWhiteSpace(json[pos])) pos++;

            if (pos >= json.Length || json[pos] != '"') return null;

            // Tìm closing quote
            int startQuote = pos;
            int endQuote = startQuote + 1;
            bool escaped = false;

            while (endQuote < json.Length)
            {
                if (json[endQuote] == '\\')
                {
                    escaped = !escaped;
                }
                else if (json[endQuote] == '"' && !escaped)
                {
                    break;
                }
                else
                {
                    escaped = false;
                }
                endQuote++;
            }

            if (endQuote >= json.Length) return null;

            string value = json.Substring(startQuote + 1, endQuote - startQuote - 1);
            // Unescape
            value = value.Replace("\\\"", "\"").Replace("\\n", "\n").Replace("\\r", "\r").Replace("\\\\", "\\");
            return value;
        }

        /// <summary>
        /// Trích xuất giá trị int từ JSON theo key
        /// </summary>
        private static int ExtractIntValue(string json, string key)
        {
            string searchKey = $"\"{key}\"";
            int keyIdx = json.IndexOf(searchKey);
            if (keyIdx == -1) return 0;

            int colonIdx = json.IndexOf(":", keyIdx + searchKey.Length);
            if (colonIdx == -1) return 0;

            // Tìm số
            int pos = colonIdx + 1;
            while (pos < json.Length && (char.IsWhiteSpace(json[pos]))) pos++;

            int end = pos;
            while (end < json.Length && (char.IsDigit(json[end]) || json[end] == '-')) end++;

            if (end <= pos) return 0;

            string numStr = json.Substring(pos, end - pos);
            return int.TryParse(numStr, out int val) ? val : 0;
        }

        /// <summary>
        /// Trích xuất mảng string từ JSON theo key
        /// </summary>
        private static List<string> ExtractStringArray(string json, string key)
        {
            var list = new List<string>();

            string searchKey = $"\"{key}\"";
            int keyIdx = json.IndexOf(searchKey);
            if (keyIdx == -1) return list;

            // Tìm dấu [
            int bracketStart = json.IndexOf("[", keyIdx);
            if (bracketStart == -1) return list;

            // Tìm dấu ] tương ứng
            int bracketEnd = FindMatchingBracket(json, bracketStart);
            if (bracketEnd == -1) return list;

            string arrayContent = json.Substring(bracketStart + 1, bracketEnd - bracketStart - 1);

            // Trích xuất từng string trong array
            int pos = 0;
            while (pos < arrayContent.Length)
            {
                int startQuote = arrayContent.IndexOf('"', pos);
                if (startQuote == -1) break;

                int endQuote = startQuote + 1;
                bool escaped = false;
                while (endQuote < arrayContent.Length)
                {
                    if (arrayContent[endQuote] == '\\')
                        escaped = !escaped;
                    else if (arrayContent[endQuote] == '"' && !escaped)
                        break;
                    else
                        escaped = false;
                    endQuote++;
                }

                if (endQuote < arrayContent.Length)
                {
                    string item = arrayContent.Substring(startQuote + 1, endQuote - startQuote - 1);
                    item = item.Replace("\\\"", "\"").Replace("\\n", "\n").Replace("\\\\", "\\");
                    list.Add(item);
                }

                pos = endQuote + 1;
            }

            return list;
        }

        /// <summary>
        /// Tìm dấu ] đóng tương ứng với dấu [ mở
        /// </summary>
        private static int FindMatchingBracket(string json, int openIdx)
        {
            int depth = 0;
            bool inString = false;
            bool escaped = false;

            for (int i = openIdx; i < json.Length; i++)
            {
                char c = json[i];

                if (escaped)
                {
                    escaped = false;
                    continue;
                }

                if (c == '\\')
                {
                    escaped = true;
                    continue;
                }

                if (c == '"')
                {
                    inString = !inString;
                    continue;
                }

                if (!inString)
                {
                    if (c == '[') depth++;
                    else if (c == ']')
                    {
                        depth--;
                        if (depth == 0) return i;
                    }
                }
            }

            return -1;
        }

        /// <summary>
        /// Parse string thành RiskLevel enum
        /// </summary>
        private static RiskLevel ParseRiskLevel(string levelStr)
        {
            if (string.IsNullOrEmpty(levelStr)) return RiskLevel.SAFE;

            switch (levelStr.ToUpper().Trim())
            {
                case "LOW": return RiskLevel.LOW;
                case "MEDIUM": return RiskLevel.MEDIUM;
                case "HIGH": return RiskLevel.HIGH;
                case "CRITICAL": return RiskLevel.CRITICAL;
                default: return RiskLevel.SAFE;
            }
        }
    }
}

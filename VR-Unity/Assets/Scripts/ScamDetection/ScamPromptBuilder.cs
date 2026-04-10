using System.Text;
using System.Text.RegularExpressions;

namespace ScamDetection
{
    /// <summary>
    /// Xây dựng prompt phân tích lừa đảo (Single Responsibility)
    /// Chiến lược 3: Tóm tắt tích lũy + Chi tiết gần
    /// </summary>
    public static class ScamPromptBuilder
    {
        /// <summary>
        /// Xây dựng prompt phân tích lừa đảo
        /// </summary>
        /// <param name="newMessages">Các tin nhắn mới chưa phân tích</param>
        /// <param name="previousSummary">Tóm tắt tích lũy từ lần phân tích trước (null nếu lần đầu)</param>
        /// <param name="previousRiskLevel">Mức nguy hiểm trước đó (null nếu lần đầu)</param>
        /// <returns>Prompt hoàn chỉnh để gửi AI</returns>
        public static string BuildAnalysisPrompt(string newMessages, string previousSummary = null, string previousRiskLevel = null)
        {
            StringBuilder sb = new StringBuilder();

            sb.AppendLine("Bạn là chuyên gia phân tích lừa đảo qua điện thoại tại Việt Nam.");
            sb.AppendLine();
            sb.AppendLine("Nhiệm vụ: Phân tích đoạn hội thoại giữa [USER] (người nhận cuộc gọi) và [STRANGER] (người gọi đến), xác định xem STRANGER có đang thực hiện hành vi lừa đảo hay không.");
            sb.AppendLine();

            // === Các dạng lừa đảo ===
            sb.AppendLine("## Các dạng lừa đảo phổ biến cần phát hiện:");
            sb.AppendLine("1. **Giả danh cơ quan nhà nước**: Công an, viện kiểm sát, tòa án, thuế, bảo hiểm xã hội");
            sb.AppendLine("2. **Giả danh ngân hàng/tài chính**: Nhân viên ngân hàng, tổng đài ngân hàng, khoản vay");
            sb.AppendLine("3. **Lừa đảo đầu tư**: Đầu tư tài chính, crypto, forex, cổ phiếu với lợi nhuận cao");
            sb.AppendLine("4. **Giả danh người thân**: Giả giọng con cái, người thân gặp nạn cần tiền gấp");
            sb.AppendLine("5. **Lừa trúng thưởng**: Thông báo trúng thưởng, nhận quà, khuyến mãi");
            sb.AppendLine("6. **Lừa tuyển dụng**: Việc nhẹ lương cao, làm việc online");
            sb.AppendLine("7. **Yêu cầu cài app/link lạ**: Cài đặt ứng dụng, truy cập link để \"xác minh\"");
            sb.AppendLine("8. **Yêu cầu chuyển tiền gấp**: Tạo áp lực thời gian, đe dọa, hối thúc chuyển tiền");
            sb.AppendLine("9. **Thu thập thông tin cá nhân**: Hỏi CCCD, số tài khoản, mã OTP, mật khẩu");
            sb.AppendLine();

            // === Dấu hiệu ===
            sb.AppendLine("## Dấu hiệu cần chú ý:");
            sb.AppendLine("- Tạo cảm giác khẩn cấp, sợ hãi");
            sb.AppendLine("- Yêu cầu giữ bí mật, không nói cho ai");
            sb.AppendLine("- Yêu cầu cung cấp thông tin cá nhân nhạy cảm");
            sb.AppendLine("- Đề cập đến tiền bạc, chuyển khoản");
            sb.AppendLine("- Mạo danh tổ chức uy tín");
            sb.AppendLine("- Lời hứa lợi ích quá hấp dẫn");
            sb.AppendLine("- Đe dọa hậu quả pháp lý");
            sb.AppendLine();

            // === Chiến lược 3: Tóm tắt + Chi tiết gần ===
            if (!string.IsNullOrEmpty(previousSummary))
            {
                sb.AppendLine("## BỐI CẢNH TRƯỚC ĐÓ (tóm tắt tích lũy):");
                sb.AppendLine($"Mức nguy hiểm trước đó: {previousRiskLevel ?? "CHƯA ĐÁNH GIÁ"}");
                sb.AppendLine(previousSummary);
                sb.AppendLine();
                sb.AppendLine("## CÁC TIN NHẮN MỚI (cần phân tích kết hợp với bối cảnh trên):");
            }
            else
            {
                sb.AppendLine("## Đoạn hội thoại cần phân tích (CUỘC GỌI MỚI BẮT ĐẦU):");
            }

            // Redact thông tin nhạy cảm trước khi gửi
            string redactedMessages = RedactSensitiveInfo(newMessages);
            sb.AppendLine(redactedMessages);
            sb.AppendLine();

            // === Lưu ý quan trọng ===
            sb.AppendLine("## Lưu ý quan trọng:");
            sb.AppendLine("- KẾT HỢP bối cảnh trước đó với tin nhắn mới để đánh giá tổng thể");
            sb.AppendLine("- Chú ý pattern leo thang: ban đầu lịch sự → dần dần yêu cầu thông tin/tiền");
            sb.AppendLine("- Nếu USER đã tiết lộ thông tin nhạy cảm (có tag [ĐÃ_ẨN]), cảnh báo NGAY");
            sb.AppendLine("- conversation_summary phải TÓM TẮT TOÀN BỘ cuộc hội thoại (bao gồm bối cảnh cũ + mới)");
            sb.AppendLine("- conversation_summary sẽ được dùng làm bối cảnh cho lần phân tích tiếp theo");
            sb.AppendLine();

            // === Format output === 
            sb.AppendLine("## Trả lời bằng JSON hợp lệ với format sau:");
            sb.AppendLine("{");
            sb.AppendLine("  \"risk_level\": \"<SAFE|LOW|MEDIUM|HIGH|CRITICAL>\",");
            sb.AppendLine("  \"risk_score\": <0-100>,");
            sb.AppendLine("  \"scam_type\": \"<Loại lừa đảo nếu có, hoặc 'Không phát hiện'>\",");
            sb.AppendLine("  \"summary\": \"<Tóm tắt ngắn gọn tình huống hiện tại>\",");
            sb.AppendLine("  \"warning_message\": \"<Cảnh báo ngắn gọn cho người dùng>\",");
            sb.AppendLine("  \"advice\": \"<Lời khuyên cụ thể cho người dùng>\",");
            sb.AppendLine("  \"suspicious_phrases\": [\"<Các câu/cụm từ đáng ngờ từ STRANGER>\"],");
            sb.AppendLine("  \"conversation_summary\": \"<TÓM TẮT TOÀN BỘ cuộc hội thoại đến hiện tại, dùng cho lần phân tích tiếp>\"");
            sb.AppendLine("}");
            sb.AppendLine();
            sb.AppendLine("Chỉ trả về JSON, không thêm giải thích bên ngoài.");

            return sb.ToString();
        }

        /// <summary>
        /// Che thông tin nhạy cảm trước khi gửi lên AI
        /// Phát hiện và thay thế: CCCD, số tài khoản, OTP, số điện thoại, v.v.
        /// </summary>
        public static string RedactSensitiveInfo(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;

            string result = text;

            // CCCD/CMND (12 hoặc 9 số liên tiếp)
            result = Regex.Replace(result, @"\b(\d{9}|\d{12})\b", "[CCCD_ĐÃ_ẨN]");

            // Số tài khoản ngân hàng (8-19 số, có thể có khoảng trắng/dấu gạch)
            result = Regex.Replace(result, @"\b\d{4}[\s\-]?\d{4}[\s\-]?\d{4}[\s\-]?\d{0,7}\b", "[SỐ_TK_ĐÃ_ẨN]");

            // OTP (4-6 số, thường đi kèm từ "OTP", "mã", "code")
            result = Regex.Replace(result, @"(?i)(otp|mã\s*xác\s*nhận|mã\s*xác\s*minh|mã\s*code|mã)\s*[:.]?\s*(\d{4,6})", "$1 [OTP_ĐÃ_ẨN]");

            // Mật khẩu
            result = Regex.Replace(result, @"(?i)(mật\s*khẩu|password|pass)\s*[:.]?\s*\S+", "$1 [MẬT_KHẨU_ĐÃ_ẨN]");

            return result;
        }
    }
}

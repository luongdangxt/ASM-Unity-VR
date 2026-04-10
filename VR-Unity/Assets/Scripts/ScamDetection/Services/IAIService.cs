using System;
using System.Collections;

namespace ScamDetection
{
    /// <summary>
    /// Interface cho AI Service (Open/Closed Principle)
    /// Cho phép dễ dàng thay đổi provider (Groq, OpenAI, Gemini, v.v.)
    /// mà không cần sửa code phân tích
    /// </summary>
    public interface IAIService
    {
        /// <summary>
        /// Gửi prompt đến AI và nhận response
        /// </summary>
        /// <param name="prompt">Nội dung prompt</param>
        /// <param name="onSuccess">Callback khi thành công, trả về raw JSON string</param>
        /// <param name="onError">Callback khi lỗi</param>
        /// <returns>Coroutine</returns>
        IEnumerator SendPrompt(string prompt, Action<string> onSuccess, Action<string> onError);
    }
}

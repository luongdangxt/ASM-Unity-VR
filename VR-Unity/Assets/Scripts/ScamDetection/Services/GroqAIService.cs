using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace ScamDetection
{
    /// <summary>
    /// Triển khai IAIService cho Groq API (Llama 3.3 70B)
    /// Đọc cấu hình từ file .env
    /// </summary>
    public class GroqAIService : IAIService
    {
        private readonly string apiKey;
        private readonly string model;
        private readonly int maxTokens;
        private readonly float temperature;
        private readonly bool verboseLogging;

        // Groq API endpoint
        private const string GROQ_API_URL = "https://api.groq.com/openai/v1/chat/completions";

        public GroqAIService(string apiKey, string model = "llama-3.3-70b-versatile", 
            int maxTokens = 2048, float temperature = 0.7f, bool verboseLogging = true)
        {
            this.apiKey = apiKey;
            this.model = model;
            this.maxTokens = maxTokens;
            this.temperature = temperature;
            this.verboseLogging = verboseLogging;
        }

        /// <summary>
        /// Gửi prompt đến Groq API
        /// Format: OpenAI-compatible Chat Completions API
        /// </summary>
        public IEnumerator SendPrompt(string prompt, Action<string> onSuccess, Action<string> onError)
        {
            if (string.IsNullOrEmpty(apiKey))
            {
                onError?.Invoke("Groq API Key chưa được cấu hình!");
                yield break;
            }

            // Xây dựng request body (OpenAI-compatible format)
            string requestBody = BuildRequestBody(prompt);

            if (verboseLogging)
                Debug.Log($"[GroqAI] Đang gửi request ({requestBody.Length} chars)...");

            using (UnityWebRequest www = new UnityWebRequest(GROQ_API_URL, "POST"))
            {
                byte[] bodyRaw = Encoding.UTF8.GetBytes(requestBody);
                www.uploadHandler = new UploadHandlerRaw(bodyRaw);
                www.downloadHandler = new DownloadHandlerBuffer();

                www.SetRequestHeader("Authorization", "Bearer " + apiKey);
                www.SetRequestHeader("Content-Type", "application/json");

                yield return www.SendWebRequest();

                if (www.result != UnityWebRequest.Result.Success)
                {
                    string errorMsg = $"Groq API Error: {www.error}";
                    if (www.downloadHandler != null && !string.IsNullOrEmpty(www.downloadHandler.text))
                    {
                        errorMsg += $" | Response: {www.downloadHandler.text}";
                    }
                    if (verboseLogging) Debug.LogError($"[GroqAI] {errorMsg}");
                    onError?.Invoke(errorMsg);
                }
                else
                {
                    string responseJson = www.downloadHandler.text;
                    if (verboseLogging) Debug.Log($"[GroqAI] Response nhận được ({responseJson.Length} chars)");

                    // Trích xuất content từ response
                    string content = ExtractContentFromResponse(responseJson);
                    if (!string.IsNullOrEmpty(content))
                    {
                        onSuccess?.Invoke(content);
                    }
                    else
                    {
                        onError?.Invoke("Không thể parse response từ Groq API");
                    }
                }
            }
        }

        /// <summary>
        /// Xây dựng request body theo format OpenAI Chat Completions
        /// </summary>
        private string BuildRequestBody(string prompt)
        {
            // Escape JSON special characters trong prompt
            string escapedPrompt = EscapeJsonString(prompt);

            return $@"{{
                ""model"": ""{model}"",
                ""messages"": [
                    {{
                        ""role"": ""system"",
                        ""content"": ""Bạn là hệ thống phân tích lừa đảo qua điện thoại. Luôn trả lời bằng JSON hợp lệ.""
                    }},
                    {{
                        ""role"": ""user"",
                        ""content"": ""{escapedPrompt}""
                    }}
                ],
                ""max_tokens"": {maxTokens},
                ""temperature"": {temperature.ToString(System.Globalization.CultureInfo.InvariantCulture)},
                ""response_format"": {{ ""type"": ""json_object"" }}
            }}";
        }

        /// <summary>
        /// Trích xuất nội dung "content" từ Groq/OpenAI response format
        /// Format: { "choices": [{ "message": { "content": "..." } }] }
        /// </summary>
        private string ExtractContentFromResponse(string json)
        {
            try
            {
                // Tìm "content" trong response - tìm occurrence cuối (trong message)
                string key = "\"content\"";
                int lastIdx = json.LastIndexOf(key);
                if (lastIdx == -1) return null;

                // Tìm dấu : sau key 
                int colonIdx = json.IndexOf(":", lastIdx + key.Length);
                if (colonIdx == -1) return null;

                // Bỏ qua whitespace sau dấu :
                int pos = colonIdx + 1;
                while (pos < json.Length && char.IsWhiteSpace(json[pos])) pos++;

                if (pos >= json.Length) return null;

                // Check xem value là string hay không
                if (json[pos] == '"')
                {
                    // Tìm closing quote (xử lý escaped quotes)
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

                    string content = json.Substring(startQuote + 1, endQuote - startQuote - 1);
                    // Unescape JSON string
                    content = UnescapeJsonString(content);
                    return content;
                }

                return null;
            }
            catch (Exception e)
            {
                Debug.LogError($"[GroqAI] Parse error: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// Escape các ký tự đặc biệt cho JSON string
        /// </summary>
        private string EscapeJsonString(string input)
        {
            if (string.IsNullOrEmpty(input)) return "";

            StringBuilder sb = new StringBuilder(input.Length);
            foreach (char c in input)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        /// <summary>
        /// Unescape JSON string
        /// </summary>
        private string UnescapeJsonString(string input)
        {
            if (string.IsNullOrEmpty(input)) return "";

            return input
                .Replace("\\\"", "\"")
                .Replace("\\\\", "\\")
                .Replace("\\n", "\n")
                .Replace("\\r", "\r")
                .Replace("\\t", "\t");
        }
    }
}

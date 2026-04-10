using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using VoiceAI;

namespace ScamDetection
{
    /// <summary>
    /// Manager chính điều phối phân tích lừa đảo
    /// Chiến lược 3: Tóm tắt tích lũy + Chi tiết gần
    /// 
    /// Kết nối:
    /// - ConversationManager (VoiceAI) → lấy DialogueEntry mới
    /// - ScamPromptBuilder → xây dựng prompt
    /// - IAIService (GroqAIService) → gửi API
    /// - ScamResponseParser → parse kết quả
    /// - ScamDetectionUI → hiển thị kết quả lên UI message object
    /// </summary>
    public class ScamDetectionManager : MonoBehaviour
    {
        [Header("Kết nối VoiceAI")]
        [SerializeField] private ConversationManager conversationManager;

        [Header("UI")]
        [SerializeField] private ScamDetectionUI scamUI;

        [Header("Cài đặt phân tích")]
        [Tooltip("Số tin nhắn mới tối thiểu trước khi kích hoạt phân tích")]
        [SerializeField] private int minMessagesBeforeAnalysis = 2;
        
        [Tooltip("Thời gian chờ tối thiểu giữa 2 lần phân tích (giây)")]
        [SerializeField] private float analysisCooldownSeconds = 10f;

        [Tooltip("Tự động phân tích khi có tin nhắn mới")]
        [SerializeField] private bool autoAnalyze = true;

        [Header("Debug")]
        [SerializeField] private bool debugLogs = true;

        [Header("Testing")]
        [Tooltip("Tự động chạy test phân tích mẫu khi Play")]
        [SerializeField] private bool testOnStart = false;

        // === State cho Chiến lược 3 ===
        /// <summary>Tóm tắt tích lũy từ AI (chuyền qua mỗi lần phân tích)</summary>
        private string accumulatedSummary = "";

        /// <summary>Mức nguy hiểm từ lần phân tích trước</summary>
        private string previousRiskLevel = "";

        /// <summary>Kết quả phân tích mới nhất</summary>
        private ScamAnalysisResult latestResult;

        /// <summary>Số tin nhắn đã xử lý (đã gửi phân tích)</summary>
        private int lastAnalyzedIndex = 0;

        /// <summary>Thời điểm phân tích cuối</summary>
        private float lastAnalysisTime = -999f;

        /// <summary>Đang phân tích?</summary>
        private bool isAnalyzing = false;

        /// <summary>Toàn bộ lịch sử kết quả phân tích</summary>
        private List<ScamAnalysisResult> analysisHistory = new List<ScamAnalysisResult>();

        // AI Service instance
        private IAIService aiService;

        // === Events ===
        /// <summary>Khi có kết quả phân tích mới</summary>
        public event Action<ScamAnalysisResult> OnAnalysisComplete;

        /// <summary>Khi bắt đầu phân tích</summary>
        public event Action OnAnalysisStarted;

        // === Public Properties ===
        public ScamAnalysisResult LatestResult => latestResult;
        public bool IsAnalyzing => isAnalyzing;
        public List<ScamAnalysisResult> AnalysisHistory => analysisHistory;

        private void Start()
        {
            Debug.Log("[ScamDetection] ===== BẮT ĐẦU KHỞI TẠO =====");

            // Load cấu hình .env
            EnvConfig.Load();

            // Khởi tạo AI Service từ .env
            InitializeAIService();

            // Auto-find dependencies nếu chưa gán
            if (conversationManager == null)
                conversationManager = FindObjectOfType<ConversationManager>();
            
            if (scamUI == null)
                scamUI = FindObjectOfType<ScamDetectionUI>();

            if (conversationManager == null)
            {
                Debug.LogWarning("[ScamDetection] ConversationManager không tìm thấy. Có thể test thủ công.");
            }

            Debug.Log($"[ScamDetection] AI Service: {(aiService != null ? "OK" : "CHƯA KHỞI TẠO")}");
            Debug.Log($"[ScamDetection] ScamUI: {(scamUI != null ? "OK" : "CHƯA GÁN")}");
            Debug.Log("[ScamDetection] ===== KHỞI TẠO HOÀN TẤT =====");

            // Tự động chạy test nếu bật
            if (testOnStart)
            {
                Debug.Log("[ScamDetection] testOnStart = true → Chạy test phân tích mẫu...");
                TestWithSample();
            }
        }

        /// <summary>
        /// Khởi tạo AI Service từ cấu hình .env
        /// </summary>
        private void InitializeAIService()
        {
            string apiKey = EnvConfig.Get("GROQ_API_KEY");
            string model = EnvConfig.Get("AI_MODEL", "llama-3.3-70b-versatile");
            int maxTokens = EnvConfig.GetInt("AI_MAX_TOKENS", 2048);
            float temperature = EnvConfig.GetFloat("AI_TEMPERATURE", 0.7f);

            if (string.IsNullOrEmpty(apiKey))
            {
                Debug.LogError("[ScamDetection] GROQ_API_KEY chưa cấu hình trong .env!");
                return;
            }

            aiService = new GroqAIService(apiKey, model, maxTokens, temperature, debugLogs);
            Log($"AI Service: Groq ({model})");
        }

        private void Update()
        {
            if (!autoAnalyze || conversationManager == null || isAnalyzing) return;

            // Check xem có đủ tin nhắn mới chưa
            var history = conversationManager.GetHistory();
            int newMessageCount = CountNewSuccessMessages(history);

            if (newMessageCount >= minMessagesBeforeAnalysis)
            {
                // Check cooldown
                if (Time.time - lastAnalysisTime >= analysisCooldownSeconds)
                {
                    TriggerAnalysis();
                }
            }
        }

        /// <summary>
        /// Đếm số tin nhắn mới (Success) chưa phân tích
        /// </summary>
        private int CountNewSuccessMessages(List<DialogueEntry> history)
        {
            int count = 0;
            for (int i = lastAnalyzedIndex; i < history.Count; i++)
            {
                if (history[i].Status == DialogueStatus.Success)
                    count++;
            }
            return count;
        }

        /// <summary>
        /// Kích hoạt phân tích (có thể gọi thủ công hoặc tự động)
        /// </summary>
        [ContextMenu("Kích hoạt phân tích")]
        public void TriggerAnalysis()
        {
            if (isAnalyzing)
            {
                Log("Đang phân tích, vui lòng đợi...");
                return;
            }

            if (aiService == null)
            {
                Debug.LogError("[ScamDetection] AI Service chưa khởi tạo!");
                return;
            }

            StartCoroutine(AnalyzeCoroutine());
        }

        /// <summary>
        /// Test phân tích với tin nhắn tùy chỉnh (không cần ConversationManager)
        /// </summary>
        public void TestAnalyze(string testConversation)
        {
            if (isAnalyzing)
            {
                Log("Đang phân tích, vui lòng đợi...");
                return;
            }

            if (aiService == null)
            {
                InitializeAIService();
                if (aiService == null) return;
            }

            StartCoroutine(AnalyzeWithTextCoroutine(testConversation));
        }

        /// <summary>
        /// Coroutine phân tích chính - lấy tin nhắn mới từ ConversationManager
        /// </summary>
        private IEnumerator AnalyzeCoroutine()
        {
            if (conversationManager == null)
            {
                Debug.LogError("[ScamDetection] ConversationManager is null!");
                yield break;
            }

            var history = conversationManager.GetHistory();
            
            // Thu thập tin nhắn mới
            StringBuilder newMessages = new StringBuilder();
            int processedCount = 0;

            for (int i = lastAnalyzedIndex; i < history.Count; i++)
            {
                var entry = history[i];
                if (entry.Status != DialogueStatus.Success) continue;

                string roleTag = entry.Role == SpeakerRole.USER ? "[USER]" : "[STRANGER]";
                newMessages.AppendLine($"{roleTag}: {entry.Content}");
                processedCount++;
            }

            if (processedCount == 0)
            {
                Log("Không có tin nhắn mới để phân tích");
                yield break;
            }

            // Cập nhật index
            lastAnalyzedIndex = history.Count;

            yield return AnalyzeWithTextCoroutine(newMessages.ToString());
        }

        /// <summary>
        /// Coroutine phân tích với text đã cho
        /// </summary>
        private IEnumerator AnalyzeWithTextCoroutine(string messageText)
        {
            isAnalyzing = true;
            lastAnalysisTime = Time.time;

            OnAnalysisStarted?.Invoke();
            scamUI?.ShowAnalyzing();

            Log($"Bắt đầu phân tích...\nTin nhắn mới:\n{messageText}");
            if (!string.IsNullOrEmpty(accumulatedSummary))
                Log($"Bối cảnh tích lũy: {accumulatedSummary}");

            // Xây dựng prompt theo Chiến lược 3
            string prompt = ScamPromptBuilder.BuildAnalysisPrompt(
                messageText,
                string.IsNullOrEmpty(accumulatedSummary) ? null : accumulatedSummary,
                string.IsNullOrEmpty(previousRiskLevel) ? null : previousRiskLevel
            );

            ScamAnalysisResult result = null;
            string error = null;

            // Gửi API
            yield return aiService.SendPrompt(prompt,
                (responseJson) =>
                {
                    Log($"AI Response: {responseJson}");
                    result = ScamResponseParser.Parse(responseJson);
                },
                (errMsg) =>
                {
                    error = errMsg;
                }
            );

            if (error != null)
            {
                Debug.LogError($"[ScamDetection] Lỗi: {error}");
                scamUI?.ShowError(error);
            }
            else if (result != null)
            {
                // === Cập nhật state Chiến lược 3 ===
                accumulatedSummary = result.ConversationSummary;
                previousRiskLevel = result.RiskLevel.ToString();
                latestResult = result;
                analysisHistory.Add(result);

                Log($"Kết quả: {result.RiskLevel} ({result.RiskScore}/100) - {result.ScamType}");
                Log($"Cảnh báo: {result.WarningMessage}");
                Log($"Tóm tắt tích lũy mới: {accumulatedSummary}");

                // Hiển thị lên UI
                scamUI?.ShowResult(result);

                // Fire event
                OnAnalysisComplete?.Invoke(result);
            }

            isAnalyzing = false;
        }

        /// <summary>
        /// Reset toàn bộ state (cuộc gọi mới)
        /// </summary>
        [ContextMenu("Reset phân tích")]
        public void ResetAnalysis()
        {
            accumulatedSummary = "";
            previousRiskLevel = "";
            latestResult = null;
            lastAnalyzedIndex = 0;
            lastAnalysisTime = -999f;
            isAnalyzing = false;
            analysisHistory.Clear();

            scamUI?.ClearUI();
            Log("Đã reset phân tích");
        }

        private void Log(string message)
        {
            if (debugLogs)
                Debug.Log($"[ScamDetection] {message}");
        }

        #region Testing
        [SerializeField] [TextArea(5, 10)] 
        private string testConversation = "[STRANGER]: Alô, tôi là thiếu tá Nguyễn Văn A, công an thành phố\n[USER]: Dạ?\n[STRANGER]: CCCD của anh liên quan đến vụ rửa tiền, anh cần chuyển tiền vào tài khoản an toàn";

        [ContextMenu("Test phân tích mẫu")]
        public void TestWithSample()
        {
            Debug.Log($"[ScamDetection] TestWithSample() được gọi. Nội dung test:\n{testConversation}");
            TestAnalyze(testConversation);
        }
        #endregion
    }
}

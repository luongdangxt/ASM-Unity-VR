using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using WifiComm;

namespace GlassesHUD
{
    /// <summary>
    /// Trạng thái HUD hiển thị qua StatusIcon.
    /// </summary>
    public enum HUDStatus
    {
        Active,     // Xanh lá - đang hoạt động bình thường
        Warning,    // Đỏ - cảnh báo scam
        Processing, // Vàng - đang xử lý/phân tích
        Idle        // Xám - chờ/standby
    }

    /// <summary>
    /// Controller quản lý toàn bộ UI elements trong HUD kính.
    /// 
    /// Hoàn toàn TÁCH BIỆT khỏi AppUI.MainUIController.
    /// Cung cấp public API để các hệ thống khác liên kết sau này.
    /// </summary>
    public class GlassesHUDUI : MonoBehaviour
    {
        [Header("=== UI References ===")]
        [Tooltip("Nền chính của HUD")]
        public Image background;

        [Tooltip("Nút Scam Simulater")]
        public Button btnScamSimulater;

        [Tooltip("Nút Web Scam Simulater")]
        public Button btnWebScamSimulater;

        [Tooltip("Text hiển thị tin nhắn AI")]
        public TextMeshProUGUI aiMessageText;

        [Tooltip("Icon trạng thái (đổi màu theo status)")]
        public Image statusIcon;

        [Tooltip("Text hiển thị chế độ hiện tại")]
        public TextMeshProUGUI modeText;

        [Header("=== Menu Kịch Bản (Scam Simulator) ===")]
        [Tooltip("Text chứa danh sách các kịch bản đang chọn")]
        public TextMeshProUGUI scenarioListText;

        [Tooltip("Manager quản lý các kịch bản lừa đảo")]
        public ScamScenarioManager scenarioManager;

        public bool isSelectionMenuActive = false;

        [Header("=== Màu Status Icon ===")]
        public Color activeColor = new Color(0.2f, 0.9f, 0.4f, 1f);     // Xanh lá sáng
        public Color warningColor = new Color(1f, 0.3f, 0.3f, 1f);      // Đỏ
        public Color processingColor = new Color(1f, 0.85f, 0.2f, 1f);   // Vàng
        public Color idleColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);     // Xám

        [Header("=== Animation ===")]
        [Tooltip("Tốc độ nhấp nháy status icon khi xử lý")]
        public float pulseSpeed = 2f;

        [Tooltip("Thời gian hiển thị notification (giây)")]
        public float notificationDuration = 3f;

        // Trạng thái nội bộ
        private HUDStatus currentStatus = HUDStatus.Idle;
        private Coroutine pulseCoroutine;
        private Coroutine typewriterCoroutine;
        private string defaultMessage = "Ready for analysis...";

        private string GetLocalizedText(string key, string fallback)
        {
            if (DanielLuong.StorySystem.Core.StorySystemController.Instance != null && 
                DanielLuong.StorySystem.Core.StorySystemController.Instance.Localization != null)
            {
                return DanielLuong.StorySystem.Core.StorySystemController.Instance.Localization.GetText(key, fallback);
            }
            return fallback;
        }

        void Start()
        {
            // Setup ban đầu
            defaultMessage = GetLocalizedText("ui_ready_analyze", "Ready for analysis...");

            // Tắt tự động chỉnh cỡ chữ cho text thông báo để tránh nhảy size linh tinh
            if (aiMessageText != null) aiMessageText.enableAutoSizing = false;
            if (modeText != null) modeText.enableAutoSizing = false;
            
            // RIÊNG danh sách kịch bản thì BẬT Auto Sizing để nó tự co giãn khi danh sách dài
            if (scenarioListText != null) scenarioListText.enableAutoSizing = true;

            SetStatus(HUDStatus.Active);
            SetMode(GetLocalizedText("ui_mode_direct", "Direct"));
            SetAIMessage(defaultMessage);

            // Gắn event cho buttons
            if (btnScamSimulater != null)
                btnScamSimulater.onClick.AddListener(OnScamSimulaterClicked);

            if (btnWebScamSimulater != null)
                btnWebScamSimulater.onClick.AddListener(OnWebScamSimulaterClicked);

            // Gắn event tắt story
            if (DanielLuong.StorySystem.Core.StorySystemController.Instance != null && 
                DanielLuong.StorySystem.Core.StorySystemController.Instance.StoryManager != null)
            {
                DanielLuong.StorySystem.Core.StorySystemController.Instance.StoryManager.OnStoryEnded += HandleStoryEnded;
            }

            // Lắng nghe dữ liệu từ điện thoại TCP
            if (WifiCommClient.Instance != null)
            {
                WifiCommClient.Instance.OnDataReceived += HandleDataReceived;
            }
        }

        private void HandleStoryEnded(string storyId)
        {
            ResetToDefault();
        }

        [System.Serializable]
        private class ScamPayload {
            public string riskLevel;
            public int riskScore;
            public string scamType;
            public string warningMessage;
            public string advice;
        }

        private void HandleDataReceived(CommMessage message)
        {
            if (message.Type == MessageType.JSON)
            {
                string action = message.GetMeta("action");
                if (!string.IsNullOrEmpty(action))
                {
                    if (action == "SCAM_ALERT")
                    {
                        try {
                            // Phân tích JSON đầy đủ bằng JsonUtility
                            string jsonStr = message.DataAsString;
                            ScamPayload payload = JsonUtility.FromJson<ScamPayload>(jsonStr);
                            
                            string fullMsg = "Dangerous scam detected!";
                            if (payload != null) {
                                fullMsg = "";
                                if (!string.IsNullOrEmpty(payload.warningMessage)) {
                                    fullMsg += payload.warningMessage;
                                }
                                if (!string.IsNullOrEmpty(payload.advice)) {
                                    if (!string.IsNullOrEmpty(fullMsg)) fullMsg += "\n\n";
                                    fullMsg += "💡 " + payload.advice;
                                }
                                
                                if (string.IsNullOrEmpty(fullMsg)) fullMsg = "Dangerous scam detected!";
                            }
                            
                            ShowScamWarning(fullMsg);
                        } catch (System.Exception ex) {
                            Debug.LogError("Error parsing SCAM_ALERT JSON: " + ex.Message);
                            ShowScamWarning("Scam detected!");
                        }
                    }
                    else if (action == "SCAM_SAFE")
                    {
                        try {
                            string jsonStr = message.DataAsString;
                            ScamPayload payload = JsonUtility.FromJson<ScamPayload>(jsonStr);
                            string advice = (payload != null && !string.IsNullOrEmpty(payload.advice)) 
                                    ? payload.advice : "Conversation is safe";
                            ShowSafeResult(advice);
                        } catch {
                            ShowSafeResult("Conversation is safe");
                        }
                    }
                    else if (action == "SCAM_PROCESSING")
                    {
                        ShowProcessing("Analyzing...");
                    }
                    else if (action == "NAVIGATE_MODE")
                    {
                        try {
                            NavPayload payload = JsonUtility.FromJson<NavPayload>(message.DataAsString);
                            if (payload != null && !string.IsNullOrEmpty(payload.mode))
                                HandleNavigateMode(payload.mode);
                        } catch (System.Exception ex) {
                            Debug.LogError("[GlassesHUDUI] NAVIGATE_MODE parse error: " + ex.Message);
                        }
                    }
                }
            }
        }

        [System.Serializable]
        private class NavPayload { public string mode; }

        private void HandleNavigateMode(string mode)
        {
            switch (mode)
            {
                case "SimulationMode":
                    OpenScenarioSelectionMenu();
                    break;
                case "DirectDetection":
                    ResetToDefault();
                    break;
                case "WebAnalysis":
                    CloseScenarioSelectionMenu();
                    if (scenarioManager != null) scenarioManager.DeactivateAllScenarios();
                    SetMode(GetLocalizedText("ui_mode_webscam", "Web Scam"));
                    ShowProcessing(GetLocalizedText("ui_analyzing_web", "Analyzing web scam"));
                    break;
                default:
                    Debug.LogWarning("[GlassesHUDUI] Unknown NAVIGATE_MODE: " + mode);
                    break;
            }
        }

        // ===== PUBLIC API =====

        /// <summary>
        /// Cập nhật tin nhắn AI hiển thị trên HUD.
        /// </summary>
        /// <param name="message">Nội dung tin nhắn</param>
        /// <param name="useTypewriter">True = hiệu ứng đánh máy từng chữ</param>
        public void SetAIMessage(string message, bool useTypewriter = false)
        {
            if (aiMessageText == null) return;

            if (useTypewriter)
            {
                if (typewriterCoroutine != null)
                    StopCoroutine(typewriterCoroutine);
                typewriterCoroutine = StartCoroutine(TypewriterEffect(message));
            }
            else
            {
                aiMessageText.text = message;
            }
        }

        /// <summary>
        /// Đổi trạng thái HUD (thay đổi màu StatusIcon).
        /// </summary>
        public void SetStatus(HUDStatus status)
        {
            currentStatus = status;

            if (statusIcon == null) return;

            // Dừng pulse cũ
            if (pulseCoroutine != null)
            {
                StopCoroutine(pulseCoroutine);
                pulseCoroutine = null;
            }

            switch (status)
            {
                case HUDStatus.Active:
                    statusIcon.color = activeColor;
                    break;

                case HUDStatus.Warning:
                    statusIcon.color = warningColor;
                    // Nhấp nháy khi cảnh báo
                    pulseCoroutine = StartCoroutine(PulseIcon(warningColor));
                    break;

                case HUDStatus.Processing:
                    statusIcon.color = processingColor;
                    // Nhấp nháy khi đang xử lý
                    pulseCoroutine = StartCoroutine(PulseIcon(processingColor));
                    break;

                case HUDStatus.Idle:
                    statusIcon.color = idleColor;
                    break;
            }
        }

        /// <summary>
        /// Cập nhật text chế độ hiện tại.
        /// </summary>
        /// <param name="modeName">Mode name (e.g., "Direct", "Call", "Web", "Simulation")</param>
        public void SetMode(string modeName)
        {
            if (modeText != null)
            {
                modeText.text = modeName;
            }
        }

        /// <summary>
        /// Hiển thị cảnh báo scam trên HUD.
        /// </summary>
        public void ShowScamWarning(string warningMessage)
        {
            SetStatus(HUDStatus.Warning);
            SetAIMessage($"{GetLocalizedText("ui_warning", "<color=#FF4444>WARNING:</color> ")}{warningMessage}", true);
        }

        /// <summary>
        /// Hiển thị thông báo an toàn.
        /// </summary>
        public void ShowSafeResult(string message)
        {
            SetStatus(HUDStatus.Active);
            SetAIMessage($"{GetLocalizedText("ui_safe", "<color=#4ADE80>SAFE:</color> ")}{message}", true);
        }

        /// <summary>
        /// Hiển thị trạng thái đang xử lý.
        /// </summary>
        public void ShowProcessing(string contextInfo = "")
        {
            SetStatus(HUDStatus.Processing);
            string msg = GetLocalizedText("ui_analyzing", "Analyzing...");
            // Loại bỏ size cố định để Auto Sizing hoạt động tốt hơn nếu có
            if (!string.IsNullOrEmpty(contextInfo))
                msg += $"\n<color=#AAAAAA>{contextInfo}</color>";
            SetAIMessage(msg);
        }

        /// <summary>
        /// Reset về trạng thái mặc định.
        /// </summary>
        public void ResetToDefault()
        {
            CloseScenarioSelectionMenu();
            if (scenarioManager != null)
            {
                scenarioManager.DeactivateAllScenarios();
            }
            SetStatus(HUDStatus.Active);
            SetMode(GetLocalizedText("ui_mode_direct", "Direct"));
            SetAIMessage(defaultMessage);
        }

        /// <summary>
        /// Lấy trạng thái hiện tại.
        /// </summary>
        public HUDStatus CurrentStatus => currentStatus;

        // ===== BUTTON HANDLERS =====

        private void OnScamSimulaterClicked()
        {
            Debug.Log("[GlassesHUD] btn_scamsimulater clicked - Mở menu chọn kịch bản");
            OpenScenarioSelectionMenu();
        }

        private void OnWebScamSimulaterClicked()
        {
            Debug.Log("[GlassesHUD] btn_webcamsimulater clicked");
            CloseScenarioSelectionMenu();
            if (scenarioManager != null)
            {
                scenarioManager.DeactivateAllScenarios();
            }
            SetMode(GetLocalizedText("ui_mode_webscam", "Web Scam"));
            ShowProcessing(GetLocalizedText("ui_analyzing_web", "Analyzing web scam"));
        }

        // ===== SCENARIO SELECTION =====

        public void OpenScenarioSelectionMenu()
        {
            isSelectionMenuActive = true;
            SetMode(GetLocalizedText("ui_mode_select_scenario", "Select Scenario"));
            SetStatus(HUDStatus.Processing);
            
            // Nếu chưa có Text chuyên dụng, tạm dùng AI Message Text
            if (scenarioManager != null)
            {
                UpdateScenarioMenuUI();
            }
            else
            {
                SetAIMessage(GetLocalizedText("ui_error_no_manager", "Error: ScamScenarioManager not found!"));
            }
        }

        public void UpdateScenarioMenuUI()
        {
            if (scenarioManager == null) return;

            string menuContent = GetLocalizedText("ui_scenario_list_title", "<color=#00D4FF>-- SCENARIO LIST --</color>\n");
            
            // Xây dựng chuỗi danh sách, highlight mục đang chọn
            for (int i = 0; i < scenarioManager.scenarios.Count; i++)
            {
                string localizedName = GetLocalizedText(scenarioManager.scenarios[i].scenarioName, scenarioManager.scenarios[i].scenarioName);
                if (i == scenarioManager.CurrentIndex)
                {
                    menuContent += $"<color=#00FF00>▶ {localizedName}</color>\n";
                }
                else
                {
                    menuContent += $"  {localizedName}\n";
                }
            }

            // Loại bỏ thẻ <size=70%> để tự động co giãn theo Auto Sizing của TMP
            menuContent += GetLocalizedText("ui_scenario_list_guide", "\n<color=#AAAAAA>(Hold 1 finger: Scroll | Fist: Select)</color>");

            // Cập nhật lên UI
            if (scenarioListText != null)
            {
                scenarioListText.text = menuContent;
                scenarioListText.gameObject.SetActive(true);
                if(aiMessageText != null) aiMessageText.gameObject.SetActive(false); // Ẩn tin nhắn thường
            }
            else
            {
                // Fallback dùng AI Message Text
                SetAIMessage(menuContent, false);
            }
        }

        public void CloseScenarioSelectionMenu()
        {
            isSelectionMenuActive = false;
            if (scenarioListText != null)
            {
                scenarioListText.gameObject.SetActive(false);
                if(aiMessageText != null) aiMessageText.gameObject.SetActive(true);
            }
        }



        // ===== COROUTINES =====

        /// <summary>
        /// Hiệu ứng nhấp nháy StatusIcon.
        /// </summary>
        private IEnumerator PulseIcon(Color baseColor)
        {
            float t = 0f;
            while (true)
            {
                t += Time.deltaTime * pulseSpeed;
                float alpha = Mathf.Lerp(0.3f, 1f, (Mathf.Sin(t * Mathf.PI * 2f) + 1f) / 2f);
                if (statusIcon != null)
                {
                    Color c = baseColor;
                    c.a = alpha;
                    statusIcon.color = c;
                }
                yield return null;
            }
        }

        /// <summary>
        /// Hiệu ứng đánh máy (typewriter) cho AI message.
        /// </summary>
        private IEnumerator TypewriterEffect(string fullText)
        {
            if (aiMessageText == null) yield break;

            aiMessageText.text = "";
            
            // Parse rich text: bỏ qua tags, chỉ type nội dung
            bool inTag = false;
            string currentText = "";

            for (int i = 0; i < fullText.Length; i++)
            {
                char c = fullText[i];

                if (c == '<')
                {
                    inTag = true;
                    // Thêm nguyên tag
                    int closeIdx = fullText.IndexOf('>', i);
                    if (closeIdx >= 0)
                    {
                        currentText += fullText.Substring(i, closeIdx - i + 1);
                        i = closeIdx;
                        inTag = false;
                    }
                }
                else
                {
                    currentText += c;
                    aiMessageText.text = currentText;
                    yield return new WaitForSeconds(0.02f); // Tốc độ đánh máy
                }
            }

            aiMessageText.text = fullText; // Đảm bảo hiển thị đủ
        }

        void OnDestroy()
        {
            if (btnScamSimulater != null)
                btnScamSimulater.onClick.RemoveListener(OnScamSimulaterClicked);
            if (btnWebScamSimulater != null)
                btnWebScamSimulater.onClick.RemoveListener(OnWebScamSimulaterClicked);

            if (DanielLuong.StorySystem.Core.StorySystemController.Instance != null && 
                DanielLuong.StorySystem.Core.StorySystemController.Instance.StoryManager != null)
            {
                DanielLuong.StorySystem.Core.StorySystemController.Instance.StoryManager.OnStoryEnded -= HandleStoryEnded;
            }

            if (WifiCommClient.Instance != null)
            {
                WifiCommClient.Instance.OnDataReceived -= HandleDataReceived;
            }
        }
    }
}

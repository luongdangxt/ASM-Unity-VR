using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VoiceAI;

namespace ScamDetection
{
    /// <summary>
    /// Hiển thị kết quả phân tích lừa đảo lên UI
    /// Mỗi kết quả phân tích → 1 message object riêng trong ScrollView Content
    /// 
    /// Cấu trúc UI:
    /// ScrollRect
    /// └── Viewport
    ///     └── Content (VerticalLayoutGroup)
    ///         └── Conversation Entry (1) ← tạo runtime (USER/STRANGER)
    ///         └── Conversation Entry (2) ← tạo runtime
    ///         └── AI Analysis Message (1) ← tạo runtime
    ///         └── ...
    /// </summary>
    public class ScamDetectionUI : MonoBehaviour
    {
        [Header("UI Components")]
        [Tooltip("Content transform trong ScrollView - nơi chứa các message objects")]
        [SerializeField] private RectTransform contentParent;

        [Tooltip("ScrollRect để auto-scroll")]
        [SerializeField] private ScrollRect scrollRect;

        [Tooltip("Template message object (sẽ được clone). Nếu null sẽ tạo tự động")]
        [SerializeField] private GameObject messageTemplate;

        [Header("Màu sắc theo mức nguy hiểm")]
        [SerializeField] private Color safeColor = new Color(0.2f, 0.85f, 0.4f);      // Xanh lá
        [SerializeField] private Color lowColor = new Color(0.95f, 0.9f, 0.3f);         // Vàng
        [SerializeField] private Color mediumColor = new Color(1f, 0.65f, 0.2f);        // Cam
        [SerializeField] private Color highColor = new Color(1f, 0.3f, 0.2f);           // Đỏ
        [SerializeField] private Color criticalColor = new Color(0.8f, 0.1f, 0.1f);     // Đỏ đậm
        [SerializeField] private Color analyzingColor = new Color(0.6f, 0.6f, 0.6f);    // Xám
        [SerializeField] private Color errorColor = new Color(0.9f, 0.2f, 0.2f);        // Đỏ lỗi

        [Header("Cài đặt")]
        [SerializeField] private float fontSize = 28f;
        [SerializeField] private int maxMessages = 20;

        [Header("Màu hội thoại")]
        [SerializeField] private Color userEntryColor = new Color(0.2f, 0.6f, 0.9f, 0.3f);      // Xanh dương nhạt
        [SerializeField] private Color strangerEntryColor = new Color(0.9f, 0.3f, 0.2f, 0.3f);   // Đỏ nhạt
        [SerializeField] private Color unknownEntryColor = new Color(0.5f, 0.5f, 0.5f, 0.3f);    // Xám

        // Danh sách message objects đã tạo
        private List<GameObject> messageObjects = new List<GameObject>();

        /// <summary>
        /// Hiển thị trạng thái "Đang phân tích..."
        /// </summary>
        public void ShowAnalyzing()
        {
            CreateMessageObject(
                "🔄 Đang phân tích cuộc hội thoại...",
                analyzingColor,
                true
            );
        }

        /// <summary>
        /// Hiển thị kết quả phân tích lừa đảo
        /// </summary>
        public void ShowResult(ScamAnalysisResult result)
        {
            if (result == null) return;

            // Xóa message "Đang phân tích..." nếu có
            RemoveLastAnalyzingMessage();

            // Xây dựng nội dung hiển thị
            string displayText = BuildDisplayText(result);
            Color bgColor = GetColorForRiskLevel(result.RiskLevel);

            CreateMessageObject(displayText, bgColor, false);
        }

        /// <summary>
        /// Hiển thị lỗi
        /// </summary>
        public void ShowError(string errorMessage)
        {
            RemoveLastAnalyzingMessage();

            CreateMessageObject(
                $"⚠️ Lỗi phân tích: {errorMessage}",
                errorColor,
                false
            );
        }

        /// <summary>
        /// Xóa tất cả message
        /// </summary>
        public void ClearUI()
        {
            foreach (var obj in messageObjects)
            {
                if (obj != null) Destroy(obj);
            }
            messageObjects.Clear();
        }

        #region Conversation Entries

        /// <summary>
        /// Thêm một dòng hội thoại với nhãn USER/STRANGER
        /// Được gọi từ MainUIController khi nhận AudioPacket
        /// </summary>
        public void AddConversationEntry(SpeakerRole role, float durationSeconds, float verificationScore)
        {
            string roleIcon;
            string roleText;
            Color entryColor;

            switch (role)
            {
                case SpeakerRole.USER:
                    roleIcon = "👤";
                    roleText = "Chủ nhân";
                    entryColor = userEntryColor;
                    break;
                case SpeakerRole.STRANGER:
                    roleIcon = "🚫";
                    roleText = "Người lạ";
                    entryColor = strangerEntryColor;
                    break;
                default:
                    roleIcon = "❓";
                    roleText = "Chưa xác định";
                    entryColor = unknownEntryColor;
                    break;
            }

            string timeStr = System.DateTime.Now.ToString("HH:mm:ss");
            string displayText = $"{roleIcon} <b>{roleText}</b> | {timeStr} | {durationSeconds:F1}s | điểm: {verificationScore:F2}";

            CreateMessageObject(displayText, entryColor, false);
        }

        #endregion

        /// <summary>
        /// Xây dựng text hiển thị từ kết quả phân tích
        /// </summary>
        private string BuildDisplayText(ScamAnalysisResult result)
        {
            string emoji = GetEmojiForRiskLevel(result.RiskLevel);
            System.Text.StringBuilder sb = new System.Text.StringBuilder();

            // Header
            sb.AppendLine($"{emoji} <b>Mức nguy hiểm: {result.RiskLevel} ({result.RiskScore}/100)</b>");

            // Loại lừa đảo
            if (result.ScamType != "Không phát hiện")
            {
                sb.AppendLine($"📋 Loại: {result.ScamType}");
            }

            // Tóm tắt
            if (!string.IsNullOrEmpty(result.Summary))
            {
                sb.AppendLine($"\n📝 {result.Summary}");
            }

            // Cảnh báo (bold)
            if (!string.IsNullOrEmpty(result.WarningMessage))
            {
                sb.AppendLine($"\n<b>{result.WarningMessage}</b>");
            }

            // Lời khuyên
            if (!string.IsNullOrEmpty(result.Advice))
            {
                sb.AppendLine($"\n💡 {result.Advice}");
            }

            // Câu đáng ngờ
            if (result.SuspiciousPhrase != null && result.SuspiciousPhrase.Count > 0)
            {
                sb.AppendLine("\n🔍 Câu đáng ngờ:");
                foreach (var phrase in result.SuspiciousPhrase)
                {
                    sb.AppendLine($"  • \"{phrase}\"");
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Tạo message object mới trong Content
        /// </summary>
        private void CreateMessageObject(string text, Color backgroundColor, bool isTemporary)
        {
            if (contentParent == null)
            {
                Debug.LogWarning("[ScamUI] Content parent chưa được gán!");
                return;
            }

            // Giới hạn số lượng message
            if (messageObjects.Count >= maxMessages)
            {
                var oldest = messageObjects[0];
                messageObjects.RemoveAt(0);
                if (oldest != null) Destroy(oldest);
            }

            GameObject msgObj;

            if (messageTemplate != null)
            {
                // Clone từ template
                msgObj = Instantiate(messageTemplate, contentParent);
                msgObj.SetActive(true);

                // Tìm và set text
                var tmpText = msgObj.GetComponentInChildren<TextMeshProUGUI>();
                if (tmpText != null)
                {
                    tmpText.text = text;
                    tmpText.enableWordWrapping = true;
                }

                // Set background color
                var bgImage = msgObj.GetComponent<Image>();
                if (bgImage != null) bgImage.color = backgroundColor;
            }
            else
            {
                // Tạo message object tự động
                msgObj = CreateDefaultMessageObject(text, backgroundColor);
            }

            // Đánh dấu temporary (để xóa sau)
            if (isTemporary)
            {
                msgObj.name = "Message_Analyzing";
            }
            else
            {
                msgObj.name = $"Message_Analysis_{messageObjects.Count}";
            }

            messageObjects.Add(msgObj);

            // Auto scroll to bottom
            if (gameObject.activeInHierarchy)
            {
                StartCoroutine(ScrollToBottom());
            }
        }

        /// <summary>
        /// Tạo message object mặc định khi không có template
        /// Cấu trúc: Message (Image + VerticalLayoutGroup + ContentSizeFitter) → Text (TMP)
        /// </summary>
        private GameObject CreateDefaultMessageObject(string text, Color backgroundColor)
        {
            // === Message container ===
            GameObject container = new GameObject("Message", typeof(RectTransform));
            container.transform.SetParent(contentParent, false);
            container.layer = 5; // UI layer

            RectTransform containerRT = container.GetComponent<RectTransform>();
            containerRT.anchorMin = new Vector2(0, 1);
            containerRT.anchorMax = new Vector2(1, 1);
            containerRT.sizeDelta = new Vector2(-20, 0);
            containerRT.pivot = new Vector2(0.5f, 1f);

            // LayoutElement để đảm bảo container stretch theo parent width
            LayoutElement layoutElement = container.AddComponent<LayoutElement>();
            layoutElement.flexibleWidth = 1f;

            // Background image
            Image bgImage = container.AddComponent<Image>();
            bgImage.color = new Color(backgroundColor.r, backgroundColor.g, backgroundColor.b, 0.3f);

            // Layout
            VerticalLayoutGroup vlg = container.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 10, 10);
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;

            // Auto-fit height
            ContentSizeFitter containerFitter = container.AddComponent<ContentSizeFitter>();
            containerFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // === Text child ===
            GameObject textObj = new GameObject("Text", typeof(RectTransform));
            textObj.transform.SetParent(container.transform, false);
            textObj.layer = 5;

            TextMeshProUGUI tmpText = textObj.AddComponent<TextMeshProUGUI>();
            tmpText.text = text;
            tmpText.fontSize = fontSize;
            tmpText.color = Color.white;
            tmpText.enableWordWrapping = true;
            tmpText.richText = true;
            tmpText.alignment = TextAlignmentOptions.TopLeft;
            tmpText.overflowMode = TextOverflowModes.Overflow;

            // Text auto-fit height
            ContentSizeFitter textFitter = textObj.AddComponent<ContentSizeFitter>();
            textFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            return container;
        }

        /// <summary>
        /// Xóa message "Đang phân tích..." cuối cùng
        /// </summary>
        private void RemoveLastAnalyzingMessage()
        {
            for (int i = messageObjects.Count - 1; i >= 0; i--)
            {
                if (messageObjects[i] != null && messageObjects[i].name == "Message_Analyzing")
                {
                    Destroy(messageObjects[i]);
                    messageObjects.RemoveAt(i);
                    break;
                }
            }
        }

        /// <summary>
        /// Lấy màu theo mức nguy hiểm
        /// </summary>
        private Color GetColorForRiskLevel(RiskLevel level)
        {
            switch (level)
            {
                case RiskLevel.SAFE: return safeColor;
                case RiskLevel.LOW: return lowColor;
                case RiskLevel.MEDIUM: return mediumColor;
                case RiskLevel.HIGH: return highColor;
                case RiskLevel.CRITICAL: return criticalColor;
                default: return safeColor;
            }
        }

        /// <summary>
        /// Lấy emoji theo mức nguy hiểm
        /// </summary>
        private string GetEmojiForRiskLevel(RiskLevel level)
        {
            switch (level)
            {
                case RiskLevel.SAFE: return "✅";
                case RiskLevel.LOW: return "💛";
                case RiskLevel.MEDIUM: return "🟠";
                case RiskLevel.HIGH: return "🔴";
                case RiskLevel.CRITICAL: return "🚨";
                default: return "❓";
            }
        }

        private IEnumerator ScrollToBottom()
        {
            // Đợi 1 frame để Unity xử lý layout
            yield return null;

            // Force rebuild layout để content size được cập nhật chính xác
            if (contentParent != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(contentParent);
            }

            // Đợi thêm 1 frame sau khi rebuild
            yield return null;

            // Cuộn xuống cuối
            if (scrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                scrollRect.verticalNormalizedPosition = 0f;
            }
        }
    }
}

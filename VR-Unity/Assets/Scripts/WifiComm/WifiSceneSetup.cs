using UnityEngine;
using UnityEngine.UI;
using TMPro;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace WifiComm
{
    /// <summary>
    /// Editor Helper — tự động tạo toàn bộ UI cho scene WiFi Connection.
    ///
    /// Sử dụng:
    ///   1. Trong Unity Editor, tạo 1 Empty GameObject
    ///   2. Gắn script WifiSceneSetup
    ///   3. Click chuột phải → "Setup WiFi Scene"
    ///   4. Toàn bộ Canvas + UI sẽ được tạo tự động
    ///   5. Save scene thành "WifiConnection.unity"
    ///
    /// Cấu trúc tạo ra:
    /// WifiCanvas (World Space cho VR)
    /// ├── Background
    /// ├── TitleBar ("WiFi Connection")
    /// ├── ConnectionCard
    /// │   ├── StatusRow (dot + text)
    /// │   ├── IpRow (label + input)
    /// │   ├── PortRow (label + input)
    /// │   └── ConnectButton
    /// ├── SendCard (ẩn mặc định)
    /// │   ├── MessageInput
    /// │   └── ButtonRow (Send Text, Send JSON)
    /// └── LogCard
    ///     ├── HeaderRow (title + Clear button)
    ///     └── LogScrollView
    /// </summary>
    public class WifiSceneSetup : MonoBehaviour
    {
        [Header("Canvas Settings")]
        [SerializeField] private RenderMode renderMode = RenderMode.WorldSpace;
        [SerializeField] private Vector2 canvasSize = new Vector2(0.7f, 0.5f);
        [SerializeField] private float distanceFromCamera = 1.5f;

        [Header("Colors")]
        [SerializeField] private Color bgColor = new Color(0.06f, 0.06f, 0.10f, 0.95f);
        [SerializeField] private Color cardColor = new Color(0.10f, 0.10f, 0.16f, 0.95f);
        [SerializeField] private Color titleBarColor = new Color(0.04f, 0.04f, 0.07f, 1f);
        [SerializeField] private Color accentColor = new Color(0.24f, 0.56f, 1f, 1f);
        [SerializeField] private Color btnColor = new Color(0.24f, 0.56f, 1f, 1f);
        [SerializeField] private Color btnTextColor = Color.white;
        [SerializeField] private Color inputBgColor = new Color(0.14f, 0.14f, 0.20f, 1f);
        [SerializeField] private Color textColor = new Color(0.85f, 0.85f, 0.90f, 1f);
        [SerializeField] private Color labelColor = new Color(0.50f, 0.50f, 0.60f, 1f);

        [ContextMenu("Setup WiFi Scene")]
        public void SetupWifiScene()
        {
            Debug.Log("[WifiSceneSetup] Bắt đầu tạo WiFi Connection UI...");

            // ─── Canvas ───
            // Phải thêm Canvas trước bằng cách kiểm tra kỹ
            Canvas canvas = GetComponent<Canvas>();
            if (canvas == null)
            {
                // Thêm Canvas — Unity sẽ tự thêm RectTransform
                canvas = gameObject.AddComponent<Canvas>();
            }

            // Đợi Unity xử lý xong component
            if (canvas == null)
            {
                Debug.LogError("[WifiSceneSetup] Không thể tạo Canvas! Hãy thêm Canvas component thủ công trước rồi chạy lại.");
                return;
            }

            canvas.renderMode = renderMode;

            if (renderMode == RenderMode.WorldSpace)
            {
                var rt = canvas.GetComponent<RectTransform>();
                rt.sizeDelta = canvasSize * 1000f;
                rt.localScale = Vector3.one * 0.001f;
                canvas.transform.localPosition = new Vector3(0, 0, distanceFromCamera);
            }

            // CanvasScaler
            CanvasScaler scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 10;

            // GraphicRaycaster
            if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();

            Transform root = canvas.transform;

            // ─── Background ───
            var bg = MakeUI("Background", root);
            Stretch(bg);
            bg.AddComponent<Image>().color = bgColor;

            // ─── Title Bar ───
            var titleBar = MakeUI("TitleBar", root);
            var titleBarRT = titleBar.GetComponent<RectTransform>();
            titleBarRT.anchorMin = new Vector2(0, 1);
            titleBarRT.anchorMax = new Vector2(1, 1);
            titleBarRT.pivot = new Vector2(0.5f, 1);
            titleBarRT.sizeDelta = new Vector2(0, 45);
            titleBar.AddComponent<Image>().color = titleBarColor;

            var titleGO = MakeUI("TitleText", titleBar.transform);
            Stretch(titleGO);
            var titleTMP = titleGO.AddComponent<TextMeshProUGUI>();
            titleTMP.text = "WiFi Connection";
            titleTMP.fontSize = 22;
            titleTMP.fontStyle = FontStyles.Bold;
            titleTMP.color = accentColor;
            titleTMP.alignment = TextAlignmentOptions.Center;

            // ─── Content Area (below title) ───
            var content = MakeUI("Content", root);
            var contentRT = content.GetComponent<RectTransform>();
            contentRT.anchorMin = Vector2.zero;
            contentRT.anchorMax = Vector2.one;
            contentRT.offsetMin = new Vector2(12, 8);
            contentRT.offsetMax = new Vector2(-12, -50);

            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(0, 0, 0, 0);
            vlg.spacing = 10;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // ═══════════════ Connection Card ═══════════════
            var connCard = CreateCard("ConnectionCard", content.transform, 155);

            // Status Row
            var statusRow = MakeUI("StatusRow", connCard.transform);
            statusRow.AddComponent<HorizontalLayoutGroup>().Apply(hlg2 =>
            {
                hlg2.spacing = 8;
                hlg2.childAlignment = TextAnchor.MiddleLeft;
                hlg2.childForceExpandWidth = false;
                hlg2.childForceExpandHeight = true;
            });
            var statusRowLE = statusRow.AddComponent<LayoutElement>();
            statusRowLE.preferredHeight = 25;

            var dotGO = MakeUI("StatusDot", statusRow.transform);
            var dotImg = dotGO.AddComponent<Image>();
            dotImg.color = new Color(1f, 0.34f, 0.13f, 1f);
            var dotLE = dotGO.AddComponent<LayoutElement>();
            dotLE.preferredWidth = 12;
            dotLE.preferredHeight = 12;

            var statusTextGO = MakeUI("StatusText", statusRow.transform);
            var statusTMP = statusTextGO.AddComponent<TextMeshProUGUI>();
            statusTMP.text = "Chưa kết nối";
            statusTMP.fontSize = 16;
            statusTMP.fontStyle = FontStyles.Bold;
            statusTMP.color = textColor;

            // IP Row
            var ipRow = CreateLabelInputRow("IpRow", "IP Server", "192.168.43.1", connCard.transform);

            // Port Row
            var portRow = CreateLabelInputRow("PortRow", "Port", "9876", connCard.transform);

            // Connect Button
            var connectBtnGO = MakeUI("ConnectButton", connCard.transform);
            var connectBtnImg = connectBtnGO.AddComponent<Image>();
            connectBtnImg.color = btnColor;
            var connectBtn = connectBtnGO.AddComponent<Button>();
            connectBtn.targetGraphic = connectBtnImg;
            var connectBtnLE = connectBtnGO.AddComponent<LayoutElement>();
            connectBtnLE.preferredHeight = 36;

            var connectBtnTextGO = MakeUI("Text", connectBtnGO.transform);
            Stretch(connectBtnTextGO);
            var connectBtnTMP = connectBtnTextGO.AddComponent<TextMeshProUGUI>();
            connectBtnTMP.text = "Kết nối";
            connectBtnTMP.fontSize = 16;
            connectBtnTMP.fontStyle = FontStyles.Bold;
            connectBtnTMP.color = btnTextColor;
            connectBtnTMP.alignment = TextAlignmentOptions.Center;

            // ═══════════════ Send Card ═══════════════
            var sendCard = CreateCard("SendCard", content.transform, 140);
            sendCard.SetActive(false);

            var titleSendGO = MakeUI("SendTitle", sendCard.transform);
            var titleSendTMP = titleSendGO.AddComponent<TextMeshProUGUI>();
            titleSendTMP.text = "Gửi tin nhắn";
            titleSendTMP.fontSize = 14;
            titleSendTMP.color = labelColor;
            var titleSendLE = titleSendGO.AddComponent<LayoutElement>();
            titleSendLE.preferredHeight = 18;

            // Message Input
            var msgInputGO = CreateInputField("MessageInput", "Nhập nội dung...", sendCard.transform, 40);

            // Button row
            var sendBtnRow = MakeUI("SendButtonRow", sendCard.transform);
            sendBtnRow.AddComponent<HorizontalLayoutGroup>().Apply(hlg3 =>
            {
                hlg3.spacing = 8;
                hlg3.childForceExpandWidth = true;
                hlg3.childForceExpandHeight = true;
            });
            var sendBtnRowLE = sendBtnRow.AddComponent<LayoutElement>();
            sendBtnRowLE.preferredHeight = 32;

            var sendTextBtn = CreateSmallButton("SendTextBtn", "Gửi Text", sendBtnRow.transform);
            var sendJsonBtn = CreateSmallButton("SendJsonBtn", "Gửi JSON", sendBtnRow.transform);

            // Media button row
            var mediaBtnRow = MakeUI("MediaButtonRow", sendCard.transform);
            mediaBtnRow.AddComponent<HorizontalLayoutGroup>().Apply(hlg5 =>
            {
                hlg5.spacing = 6;
                hlg5.childForceExpandWidth = true;
                hlg5.childForceExpandHeight = true;
            });
            var mediaBtnRowLE = mediaBtnRow.AddComponent<LayoutElement>();
            mediaBtnRowLE.preferredHeight = 32;

            var sendImageBtn = CreateSmallButton("SendImageBtn", "📷 Ảnh", mediaBtnRow.transform);
            var sendVideoBtn = CreateSmallButton("SendVideoBtn", "🎬 Video", mediaBtnRow.transform);
            var sendAudioBtn = CreateSmallButton("SendAudioBtn", "🎵 Audio", mediaBtnRow.transform);

            // ═══════════════ Log Card ═══════════════
            var logCard = CreateCard("LogCard", content.transform, 180);

            // Log header row
            var logHeader = MakeUI("LogHeader", logCard.transform);
            logHeader.AddComponent<HorizontalLayoutGroup>().Apply(hlg4 =>
            {
                hlg4.childForceExpandWidth = true;
                hlg4.childForceExpandHeight = true;
            });
            var logHeaderLE = logHeader.AddComponent<LayoutElement>();
            logHeaderLE.preferredHeight = 22;

            var logLabelGO = MakeUI("LogLabel", logHeader.transform);
            var logLabelTMP = logLabelGO.AddComponent<TextMeshProUGUI>();
            logLabelTMP.text = "Log";
            logLabelTMP.fontSize = 14;
            logLabelTMP.color = labelColor;
            logLabelTMP.alignment = TextAlignmentOptions.MidlineLeft;

            var clearBtnGO = MakeUI("ClearLogBtn", logHeader.transform);
            var clearBtnImg = clearBtnGO.AddComponent<Image>();
            clearBtnImg.color = new Color(0.3f, 0.3f, 0.4f, 0.5f);
            var clearBtn = clearBtnGO.AddComponent<Button>();
            clearBtn.targetGraphic = clearBtnImg;
            var clearBtnTxtGO = MakeUI("Text", clearBtnGO.transform);
            Stretch(clearBtnTxtGO);
            var clearBtnTMP = clearBtnTxtGO.AddComponent<TextMeshProUGUI>();
            clearBtnTMP.text = "Xoá";
            clearBtnTMP.fontSize = 12;
            clearBtnTMP.color = labelColor;
            clearBtnTMP.alignment = TextAlignmentOptions.Center;
            var clearBtnLE = clearBtnGO.AddComponent<LayoutElement>();
            clearBtnLE.preferredWidth = 50;

            // Log ScrollView
            var logScrollGO = MakeUI("LogScroll", logCard.transform);
            var logScrollLE = logScrollGO.AddComponent<LayoutElement>();
            logScrollLE.flexibleHeight = 1;
            var logScrollBg = logScrollGO.AddComponent<Image>();
            logScrollBg.color = new Color(0, 0, 0, 0.25f);

            var viewport = MakeUI("Viewport", logScrollGO.transform);
            Stretch(viewport);
            viewport.AddComponent<RectMask2D>();

            var logContent = MakeUI("LogContent", viewport.transform);
            var logContentRT = logContent.GetComponent<RectTransform>();
            logContentRT.anchorMin = new Vector2(0, 1);
            logContentRT.anchorMax = new Vector2(1, 1);
            logContentRT.pivot = new Vector2(0.5f, 1);
            logContentRT.sizeDelta = new Vector2(0, 0);
            logContent.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var logVlg = logContent.AddComponent<VerticalLayoutGroup>();
            logVlg.padding = new RectOffset(6, 6, 4, 4);
            logVlg.childForceExpandWidth = true;
            logVlg.childForceExpandHeight = false;

            var logTextGO = MakeUI("LogText", logContent.transform);
            var logTMP = logTextGO.AddComponent<TextMeshProUGUI>();
            logTMP.text = "Sẵn sàng...\n";
            logTMP.fontSize = 11;
            logTMP.color = textColor;
            logTMP.alignment = TextAlignmentOptions.TopLeft;

            var scrollRect = logScrollGO.AddComponent<ScrollRect>();
            scrollRect.viewport = viewport.GetComponent<RectTransform>();
            scrollRect.content = logContentRT;
            scrollRect.horizontal = false;

            // ═══════════════ Gắn WifiCommUI ═══════════════
            var ui = canvas.gameObject.AddComponent<WifiCommUI>();

            // Assign serialized fields qua SerializedObject
#if UNITY_EDITOR
            var so = new SerializedObject(ui);
            so.FindProperty("ipInput").objectReferenceValue = ipRow.GetComponentInChildren<TMP_InputField>();
            so.FindProperty("portInput").objectReferenceValue = portRow.GetComponentInChildren<TMP_InputField>();
            so.FindProperty("connectButton").objectReferenceValue = connectBtn;
            so.FindProperty("connectButtonText").objectReferenceValue = connectBtnTMP;
            so.FindProperty("statusText").objectReferenceValue = statusTMP;
            so.FindProperty("statusDot").objectReferenceValue = dotImg;
            so.FindProperty("sendPanel").objectReferenceValue = sendCard;
            so.FindProperty("messageInput").objectReferenceValue = msgInputGO.GetComponent<TMP_InputField>();
            so.FindProperty("sendTextButton").objectReferenceValue = sendTextBtn.GetComponent<Button>();
            so.FindProperty("sendJsonButton").objectReferenceValue = sendJsonBtn.GetComponent<Button>();
            so.FindProperty("sendImageButton").objectReferenceValue = sendImageBtn.GetComponent<Button>();
            so.FindProperty("sendVideoButton").objectReferenceValue = sendVideoBtn.GetComponent<Button>();
            so.FindProperty("sendAudioButton").objectReferenceValue = sendAudioBtn.GetComponent<Button>();
            so.FindProperty("logText").objectReferenceValue = logTMP;
            so.FindProperty("logScrollRect").objectReferenceValue = scrollRect;
            so.FindProperty("clearLogButton").objectReferenceValue = clearBtn;
            so.ApplyModifiedProperties();
#endif

            Debug.Log("[WifiSceneSetup] ✅ WiFi Connection UI đã được tạo thành công!");
            Debug.Log("[WifiSceneSetup] 📋 Bước tiếp theo: Save scene (Ctrl+S) rồi chạy Play Mode để test.");
        }

        // ───────────── Helper Methods ─────────────

        private GameObject CreateCard(string name, Transform parent, float height)
        {
            var card = MakeUI(name, parent);
            var img = card.AddComponent<Image>();
            img.color = cardColor;

            var le = card.AddComponent<LayoutElement>();
            le.preferredHeight = height;

            var vlgCard = card.AddComponent<VerticalLayoutGroup>();
            vlgCard.padding = new RectOffset(12, 12, 8, 8);
            vlgCard.spacing = 6;
            vlgCard.childForceExpandWidth = true;
            vlgCard.childForceExpandHeight = false;

            return card;
        }

        private GameObject CreateLabelInputRow(string name, string label, string placeholder, Transform parent)
        {
            var row = MakeUI(name, parent);
            row.AddComponent<HorizontalLayoutGroup>().Apply(hlg =>
            {
                hlg.spacing = 8;
                hlg.childAlignment = TextAnchor.MiddleLeft;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = true;
            });
            var rowLE = row.AddComponent<LayoutElement>();
            rowLE.preferredHeight = 30;

            // Label
            var labelGO = MakeUI("Label", row.transform);
            var labelTMP = labelGO.AddComponent<TextMeshProUGUI>();
            labelTMP.text = label;
            labelTMP.fontSize = 14;
            labelTMP.color = labelColor;
            var labelLE = labelGO.AddComponent<LayoutElement>();
            labelLE.preferredWidth = 80;

            // Input
            var inputGO = CreateInputField("Input", placeholder, row.transform, 30);
            var inputLE = inputGO.GetComponent<LayoutElement>() ?? inputGO.AddComponent<LayoutElement>();
            inputLE.flexibleWidth = 1;
            inputLE.preferredHeight = 30;

            return row;
        }

        private GameObject CreateInputField(string name, string placeholder, Transform parent, float height)
        {
            var inputGO = MakeUI(name, parent);
            var inputBg = inputGO.AddComponent<Image>();
            inputBg.color = inputBgColor;
            var inputLE = inputGO.AddComponent<LayoutElement>();
            inputLE.preferredHeight = height;

            var textArea = MakeUI("TextArea", inputGO.transform);
            Stretch(textArea);
            var textAreaRT = textArea.GetComponent<RectTransform>();
            textAreaRT.offsetMin = new Vector2(6, 2);
            textAreaRT.offsetMax = new Vector2(-6, -2);

            var text = MakeUI("Text", textArea.transform);
            Stretch(text);
            var textTMP = text.AddComponent<TextMeshProUGUI>();
            textTMP.fontSize = 14;
            textTMP.color = textColor;

            var placeholderGO = MakeUI("Placeholder", textArea.transform);
            Stretch(placeholderGO);
            var placeholderTMP = placeholderGO.AddComponent<TextMeshProUGUI>();
            placeholderTMP.text = placeholder;
            placeholderTMP.fontSize = 14;
            placeholderTMP.color = new Color(labelColor.r, labelColor.g, labelColor.b, 0.5f);
            placeholderTMP.fontStyle = FontStyles.Italic;

            var input = inputGO.AddComponent<TMP_InputField>();
            input.textViewport = textArea.GetComponent<RectTransform>();
            input.textComponent = textTMP;
            input.placeholder = placeholderTMP;
            input.text = placeholder.Contains("192.") ? placeholder : "";

            return inputGO;
        }

        private GameObject CreateSmallButton(string name, string label, Transform parent)
        {
            var btnGO = MakeUI(name, parent);
            var btnImg = btnGO.AddComponent<Image>();
            btnImg.color = new Color(btnColor.r, btnColor.g, btnColor.b, 0.2f);
            var btn = btnGO.AddComponent<Button>();
            btn.targetGraphic = btnImg;

            var btnTxtGO = MakeUI("Text", btnGO.transform);
            Stretch(btnTxtGO);
            var btnTMP = btnTxtGO.AddComponent<TextMeshProUGUI>();
            btnTMP.text = label;
            btnTMP.fontSize = 13;
            btnTMP.color = accentColor;
            btnTMP.alignment = TextAlignmentOptions.Center;

            return btnGO;
        }

        private GameObject MakeUI(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private void Stretch(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;
        }
    }

    // ───────────── Extension helper ─────────────
    internal static class HLGExtensions
    {
        public static void Apply(this HorizontalLayoutGroup hlg, System.Action<HorizontalLayoutGroup> configure)
        {
            configure?.Invoke(hlg);
        }
    }
}

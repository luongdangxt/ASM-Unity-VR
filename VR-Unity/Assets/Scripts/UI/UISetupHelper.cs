using UnityEngine;
using UnityEngine.UI;
using TMPro;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace AppUI
{
    /// <summary>
    /// Helper tự động tạo cấu trúc UI Tab System trong Unity Editor.
    /// 
    /// Sử dụng: 
    /// 1. Tạo một empty GameObject trong Scene
    /// 2. Gắn script UISetupHelper vào
    /// 3. Click chuột phải → "Setup Tab UI" trong context menu
    /// 4. Toàn bộ cấu trúc UI sẽ được tạo tự động
    /// 
    /// Cấu trúc sẽ được tạo:
    /// MainCanvas (World Space)
    /// ├── Background (Image - nền panel chính)
    /// ├── StatusBar
    /// │   ├── ModeText — "Chế độ: Nhận diện trực tiếp"
    /// │   └── StatusText — Trạng thái hệ thống
    /// ├── TabBar (HorizontalLayoutGroup)
    /// │   ├── Tab_Function  (TabButton)
    /// │   ├── Tab_Info      (TabButton)
    /// │   ├── Tab_Results   (TabButton)
    /// │   └── Tab_Settings  (TabButton)
    /// ├── TabContent
    /// │   ├── Panel_Function  (FunctionPanel)
    /// │   ├── Panel_Info      (InfoPanel)
    /// │   ├── Panel_Results   (placeholder — dùng ScamDetectionUI có sẵn)
    /// │   └── Panel_Settings  (SettingsPanel)
    /// └── NotificationPopup (ẩn mặc định)
    /// </summary>
    public class UISetupHelper : MonoBehaviour
    {
        [Header("Canvas Settings")]
        [Tooltip("Render mode cho Canvas (World Space cho VR)")]
        [SerializeField] private RenderMode renderMode = RenderMode.WorldSpace;

        [Tooltip("Kích thước Canvas (World Space)")]
        [SerializeField] private Vector2 canvasSize = new Vector2(0.8f, 0.5f);

        [Tooltip("Khoảng cách từ camera (World Space)")]
        [SerializeField] private float distanceFromCamera = 1.5f;

        [Header("Colors")]
        [SerializeField] private Color backgroundColor = new Color(0.08f, 0.08f, 0.12f, 0.95f);
        [SerializeField] private Color tabBarColor = new Color(0.1f, 0.1f, 0.15f, 1f);
        [SerializeField] private Color statusBarColor = new Color(0.05f, 0.05f, 0.08f, 1f);
        [SerializeField] private Color tabActiveColor = new Color(0.2f, 0.6f, 1f, 1f);
        [SerializeField] private Color tabInactiveColor = new Color(0.15f, 0.15f, 0.2f, 0.9f);
        [SerializeField] private Color accentColor = new Color(0.3f, 0.7f, 1f, 1f);

        /// <summary>
        /// Tạo toàn bộ cấu trúc UI Tab System
        /// </summary>
        [ContextMenu("Setup Tab UI")]
        public void SetupTabUI()
        {
            Debug.Log("[UISetupHelper] Bắt đầu tạo UI Tab System...");

            // 1. Tạo Canvas
            var canvas = SetupCanvas();

            // 2. Tạo Background
            var background = CreateBackground(canvas.transform);

            // 3. Tạo StatusBar
            var (statusBar, modeText, statusText) = CreateStatusBar(canvas.transform);

            // 4. Tạo TabBar + Tab Buttons
            var (tabBar, tabButtons) = CreateTabBar(canvas.transform);

            // 5. Tạo Tab Content + Panels
            var (tabContent, panels) = CreateTabContent(canvas.transform);

            // 6. Tạo Notification Popup
            var (notifPanel, notifText) = CreateNotificationPopup(canvas.transform);

            // 7. Gắn TabManager
            var tabManager = canvas.gameObject.AddComponent<TabManager>();

            // 8. Gắn MainUIController
            var mainUI = canvas.gameObject.AddComponent<MainUIController>();

            // 9. Gắn panel scripts
            if (panels.Length > 0 && panels[0] != null)
                panels[0].AddComponent<FunctionPanel>();
            if (panels.Length > 1 && panels[1] != null)
                panels[1].AddComponent<InfoPanel>();
            // Panel 2 (Results) — sẽ dùng ScamDetectionUI có sẵn
            if (panels.Length > 3 && panels[3] != null)
                panels[3].AddComponent<SettingsPanel>();

            Debug.Log("[UISetupHelper] ✅ UI Tab System đã được tạo thành công!");
            Debug.Log("[UISetupHelper] 📋 Tiếp theo cần làm:");
            Debug.Log("  1. Gán các SerializeField trong Inspector cho TabManager");
            Debug.Log("  2. Gán các SerializeField trong Inspector cho MainUIController");
            Debug.Log("  3. Gán ScamDetectionUI vào Panel_Results");
            Debug.Log("  4. Customize nội dung từng panel");
        }

        private Canvas SetupCanvas()
        {
            Canvas canvas = GetComponent<Canvas>();
            if (canvas == null)
                canvas = gameObject.AddComponent<Canvas>();

            canvas.renderMode = renderMode;

            if (renderMode == RenderMode.WorldSpace)
            {
                var rt = canvas.GetComponent<RectTransform>();
                rt.sizeDelta = canvasSize * 1000; // Convert to pixel units
                rt.localScale = Vector3.one * 0.001f; // Scale down for world space

                // Position in front of camera
                canvas.transform.localPosition = new Vector3(0, 0, distanceFromCamera);
            }

            // CanvasScaler
            var scaler = GetComponent<CanvasScaler>();
            if (scaler == null)
                scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 10;

            // GraphicRaycaster
            if (GetComponent<GraphicRaycaster>() == null)
                gameObject.AddComponent<GraphicRaycaster>();

            return canvas;
        }

        private GameObject CreateBackground(Transform parent)
        {
            var bg = CreateUIElement("Background", parent);
            StretchFill(bg);

            var image = bg.AddComponent<Image>();
            image.color = backgroundColor;

            return bg;
        }

        private (GameObject, TextMeshProUGUI, TextMeshProUGUI) CreateStatusBar(Transform parent)
        {
            var statusBar = CreateUIElement("StatusBar", parent);
            var rt = statusBar.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.sizeDelta = new Vector2(0, 40);
            rt.anchoredPosition = Vector2.zero;

            var bgImage = statusBar.AddComponent<Image>();
            bgImage.color = statusBarColor;

            // Horizontal layout
            var hlg = statusBar.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(15, 15, 5, 5);
            hlg.spacing = 20;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            // Mode text
            var modeGO = CreateUIElement("ModeText", statusBar.transform);
            var modeText = modeGO.AddComponent<TextMeshProUGUI>();
            modeText.text = "Chế độ: Nhận diện trực tiếp";
            modeText.fontSize = 16;
            modeText.color = accentColor;
            modeText.alignment = TextAlignmentOptions.MidlineLeft;

            // Status text
            var statusGO = CreateUIElement("StatusText", statusBar.transform);
            var statusText = statusGO.AddComponent<TextMeshProUGUI>();
            statusText.text = "Sẵn sàng";
            statusText.fontSize = 14;
            statusText.color = new Color(0.5f, 0.5f, 0.6f);
            statusText.alignment = TextAlignmentOptions.MidlineRight;

            return (statusBar, modeText, statusText);
        }

        private (GameObject, TabButton[]) CreateTabBar(Transform parent)
        {
            var tabBar = CreateUIElement("TabBar", parent);
            var rt = tabBar.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.sizeDelta = new Vector2(0, 50);
            rt.anchoredPosition = new Vector2(0, -40); // Below status bar

            var bgImage = tabBar.AddComponent<Image>();
            bgImage.color = tabBarColor;

            var hlg = tabBar.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(5, 5, 3, 3);
            hlg.spacing = 3;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            string[] tabNames = { "Chức năng", "Thông tin", "Kết quả", "Cài đặt" };
            TabButton[] tabButtons = new TabButton[4];

            for (int i = 0; i < tabNames.Length; i++)
            {
                var tabGO = CreateUIElement($"Tab_{tabNames[i]}", tabBar.transform);

                // Button background
                var btnImage = tabGO.AddComponent<Image>();
                btnImage.color = tabInactiveColor;

                // Button component
                var btn = tabGO.AddComponent<Button>();
                var colors = btn.colors;
                colors.highlightedColor = new Color(0.25f, 0.25f, 0.35f);
                colors.pressedColor = new Color(0.15f, 0.15f, 0.25f);
                btn.colors = colors;

                // Label text
                var labelGO = CreateUIElement("Label", tabGO.transform);
                StretchFill(labelGO);
                var label = labelGO.AddComponent<TextMeshProUGUI>();
                label.text = tabNames[i];
                label.fontSize = 18;
                label.color = new Color(0.6f, 0.6f, 0.7f);
                label.alignment = TextAlignmentOptions.Center;

                // TabButton component
                tabButtons[i] = tabGO.AddComponent<TabButton>();
            }

            return (tabBar, tabButtons);
        }

        private (GameObject, GameObject[]) CreateTabContent(Transform parent)
        {
            var tabContent = CreateUIElement("TabContent", parent);
            var rt = tabContent.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 1);
            rt.offsetMin = new Vector2(0, 0); // bottom
            rt.offsetMax = new Vector2(0, -90); // top (below statusbar + tabbar)

            string[] panelNames = { "Panel_Function", "Panel_Info", "Panel_Results", "Panel_Settings" };
            GameObject[] panels = new GameObject[4];

            for (int i = 0; i < panelNames.Length; i++)
            {
                var panel = CreateUIElement(panelNames[i], tabContent.transform);
                StretchFill(panel);

                // Mỗi panel có một ScrollRect để scroll nội dung
                var scrollView = CreateScrollView(panel.transform);

                // Panel placeholder text
                var placeholderGO = CreateUIElement("PlaceholderText", scrollView.transform);
                StretchFill(placeholderGO);
                var placeholder = placeholderGO.AddComponent<TextMeshProUGUI>();
                placeholder.text = $"— {panelNames[i]} —\nNội dung sẽ được thêm vào đây";
                placeholder.fontSize = 20;
                placeholder.color = new Color(0.4f, 0.4f, 0.5f);
                placeholder.alignment = TextAlignmentOptions.Center;

                // Ẩn tất cả trừ panel đầu
                panel.SetActive(i == 0);

                panels[i] = panel;
            }

            return (tabContent, panels);
        }

        private GameObject CreateScrollView(Transform parent)
        {
            var viewport = CreateUIElement("Viewport", parent);
            StretchFill(viewport);

            var mask = viewport.AddComponent<RectMask2D>();

            var content = CreateUIElement("Content", viewport.transform);
            var contentRT = content.GetComponent<RectTransform>();
            contentRT.anchorMin = new Vector2(0, 1);
            contentRT.anchorMax = new Vector2(1, 1);
            contentRT.pivot = new Vector2(0.5f, 1);
            contentRT.sizeDelta = new Vector2(0, 0);

            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 10, 10);
            vlg.spacing = 8;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = content.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // ScrollRect on parent
            var scrollRect = parent.gameObject.AddComponent<ScrollRect>();
            scrollRect.viewport = viewport.GetComponent<RectTransform>();
            scrollRect.content = contentRT;
            scrollRect.horizontal = false;

            return content;
        }

        private (GameObject, TextMeshProUGUI) CreateNotificationPopup(Transform parent)
        {
            var notif = CreateUIElement("NotificationPopup", parent);
            var rt = notif.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.2f, 0.35f);
            rt.anchorMax = new Vector2(0.8f, 0.65f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;

            var bgImage = notif.AddComponent<Image>();
            bgImage.color = new Color(0.1f, 0.1f, 0.15f, 0.95f);

            // Outline
            var outline = notif.AddComponent<Outline>();
            outline.effectColor = accentColor;
            outline.effectDistance = new Vector2(2, 2);

            // Text
            var textGO = CreateUIElement("NotifText", notif.transform);
            StretchFill(textGO);
            var notifText = textGO.AddComponent<TextMeshProUGUI>();
            notifText.text = "Thông báo";
            notifText.fontSize = 20;
            notifText.color = Color.white;
            notifText.alignment = TextAlignmentOptions.Center;

            notif.SetActive(false);

            return (notif, notifText);
        }

        #region Utility Methods

        private GameObject CreateUIElement(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private void StretchFill(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;
        }

        #endregion
    }
}

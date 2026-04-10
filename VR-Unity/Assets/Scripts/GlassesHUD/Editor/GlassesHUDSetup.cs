using UnityEngine;
using UnityEngine.UI;
using TMPro;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GlassesHUD
{
#if UNITY_EDITOR
    /// <summary>
    /// Editor script tạo tự động toàn bộ Hierarchy cho GlassesHUD Canvas.
    /// 
    /// Menu: Tools > Glasses HUD > Create HUD Canvas
    /// Tự động tạo Canvas, Background, Buttons, Texts, Waveform và gắn scripts.
    /// </summary>
    public class GlassesHUDSetup : UnityEditor.Editor
    {
        // ===== Màu sắc thiết kế =====
        private static readonly Color BG_COLOR = new Color(0.04f, 0.06f, 0.12f, 0.85f);         // Navy dark
        private static readonly Color BTN_BG_COLOR = new Color(0.15f, 0.18f, 0.28f, 0.9f);       // Button nền
        private static readonly Color BTN_TEXT_COLOR = new Color(0.85f, 0.9f, 1f, 1f);            // Trắng hơi xanh
        private static readonly Color AI_TEXT_COLOR = new Color(0.9f, 0.92f, 0.95f, 1f);          // Trắng nhạt
        private static readonly Color MODE_TEXT_COLOR = new Color(0f, 0.83f, 1f, 0.9f);           // Cyan
        private static readonly Color STATUS_ACTIVE_COLOR = new Color(0.2f, 0.9f, 0.4f, 1f);     // Xanh lá
        private static readonly Color ACCENT_CYAN = new Color(0f, 0.83f, 1f, 1f);                // #00D4FF
        private static readonly Color ACCENT_PURPLE = new Color(0.545f, 0.361f, 0.965f, 1f);     // #8B5CF6

        // Kích thước Canvas (pixel)
        private const float CANVAS_W = 150f;
        private const float CANVAS_H = 250f;

        // Kích cỡ elements
        private const float BG_PADDING = 8f;
        private const float BTN_WIDTH = 60f;
        private const float BTN_HEIGHT = 16f;
        private const float BTN_SPACING = 4f;
        private const float STATUS_ICON_SIZE = 8f;
        private const float WAVE_HEIGHT = 30f;

        [MenuItem("Tools/Glasses HUD/Create HUD Canvas")]
        public static void CreateHUDCanvas()
        {
            // ===== 1. TẠO ROOT OBJECT =====
            GameObject root = new GameObject("GlassesHUD");
            Undo.RegisterCreatedObjectUndo(root, "Create GlassesHUD");

            // ===== 2. TẠO CANVAS =====
            GameObject canvasObj = new GameObject("GlassesHUD_Canvas");
            canvasObj.transform.SetParent(root.transform, false);

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 10f;

            canvasObj.AddComponent<GraphicRaycaster>();
            canvasObj.AddComponent<CanvasGroup>();

            RectTransform canvasRT = canvasObj.GetComponent<RectTransform>();
            canvasRT.sizeDelta = new Vector2(CANVAS_W, CANVAS_H);
            canvasRT.localScale = new Vector3(0.001f, 0.001f, 0.001f);

            // ===== 3. TẠO BACKGROUND =====
            GameObject bgObj = CreateUIElement("Background", canvasObj.transform);
            Image bgImage = bgObj.AddComponent<Image>();
            bgImage.color = BG_COLOR;
            bgImage.type = Image.Type.Sliced;

            RectTransform bgRT = bgObj.GetComponent<RectTransform>();
            SetStretch(bgRT); // Stretch full canvas

            // ===== 4. TẠO BUTTONS (phía trên) =====
            // btn_scamsimulater
            GameObject btnScam = CreateButton("btn_scamsimulater", bgObj.transform, "Scam Sim", 
                new Vector2(-BTN_WIDTH / 2f - BTN_SPACING / 2f, CANVAS_H / 2f - 20f));
            
            // btn_webcamsimulater  
            GameObject btnWeb = CreateButton("btn_webcamsimulater", bgObj.transform, "Web Scam",
                new Vector2(BTN_WIDTH / 2f + BTN_SPACING / 2f, CANVAS_H / 2f - 20f));

            // ===== 5. TẠO STATUS AREA =====
            // StatusIcon (hình tròn nhỏ)
            GameObject statusObj = CreateUIElement("StatusIcon", bgObj.transform);
            Image statusImg = statusObj.AddComponent<Image>();
            statusImg.color = STATUS_ACTIVE_COLOR;

            RectTransform statusRT = statusObj.GetComponent<RectTransform>();
            statusRT.anchorMin = new Vector2(0f, 1f);
            statusRT.anchorMax = new Vector2(0f, 1f);
            statusRT.pivot = new Vector2(0f, 1f);
            statusRT.anchoredPosition = new Vector2(BG_PADDING, -35f);
            statusRT.sizeDelta = new Vector2(STATUS_ICON_SIZE, STATUS_ICON_SIZE);

            // Mode_text (bên phải StatusIcon)
            GameObject modeObj = CreateUIElement("Mode_text", bgObj.transform);
            TextMeshProUGUI modeText = modeObj.AddComponent<TextMeshProUGUI>();
            modeText.text = "Direct";
            modeText.fontSize = 8f;
            modeText.color = MODE_TEXT_COLOR;
            modeText.fontStyle = FontStyles.Bold;
            modeText.alignment = TextAlignmentOptions.Left;

            RectTransform modeRT = modeObj.GetComponent<RectTransform>();
            modeRT.anchorMin = new Vector2(0f, 1f);
            modeRT.anchorMax = new Vector2(1f, 1f);
            modeRT.pivot = new Vector2(0.5f, 1f);
            modeRT.anchoredPosition = new Vector2(BG_PADDING + STATUS_ICON_SIZE + 4f, -34f);
            modeRT.sizeDelta = new Vector2(-(BG_PADDING * 2 + STATUS_ICON_SIZE + 4f), 12f);

            // ===== 6. TẠO AI MESSAGE =====
            GameObject aiObj = CreateUIElement("AI_message", bgObj.transform);
            TextMeshProUGUI aiText = aiObj.AddComponent<TextMeshProUGUI>();
            aiText.text = "Ready for analysis...";
            aiText.fontSize = 7f;
            aiText.color = AI_TEXT_COLOR;
            aiText.alignment = TextAlignmentOptions.TopLeft;
            aiText.enableWordWrapping = true;
            aiText.overflowMode = TextOverflowModes.Ellipsis;

            RectTransform aiRT = aiObj.GetComponent<RectTransform>();
            aiRT.anchorMin = new Vector2(0f, 0f);
            aiRT.anchorMax = new Vector2(1f, 1f);
            aiRT.pivot = new Vector2(0.5f, 0.5f);
            // Vùng giữa: từ dưới status đến trên waveform
            aiRT.offsetMin = new Vector2(BG_PADDING, WAVE_HEIGHT + BG_PADDING); // left, bottom
            aiRT.offsetMax = new Vector2(-BG_PADDING, -50f); // right, top
            
            // ===== 6.5. TẠO SCENARIO LIST TEXT (ẨN MẶC ĐỊNH) =====
            GameObject listObj = CreateUIElement("ScenarioList_text", bgObj.transform);
            TextMeshProUGUI listText = listObj.AddComponent<TextMeshProUGUI>();
            listText.text = "";
            listText.fontSize = 7f;
            listText.color = AI_TEXT_COLOR;
            listText.alignment = TextAlignmentOptions.TopLeft;
            listText.enableWordWrapping = true;
            listText.overflowMode = TextOverflowModes.Ellipsis;
            listText.richText = true;

            RectTransform listRT = listObj.GetComponent<RectTransform>();
            listRT.anchorMin = new Vector2(0f, 0f);
            listRT.anchorMax = new Vector2(1f, 1f);
            listRT.pivot = new Vector2(0.5f, 0.5f);
            listRT.offsetMin = new Vector2(BG_PADDING, WAVE_HEIGHT + BG_PADDING); 
            listRT.offsetMax = new Vector2(-BG_PADDING, -50f);
            listObj.SetActive(false); // Ẩn mặc định

            // ===== 7. TẠO SOUNDWAVE =====
            GameObject waveObj = new GameObject("Soundwave");
            waveObj.transform.SetParent(bgObj.transform, false);

            RectTransform waveRT = waveObj.AddComponent<RectTransform>();
            waveRT.anchorMin = new Vector2(0f, 0f);
            waveRT.anchorMax = new Vector2(1f, 0f);
            waveRT.pivot = new Vector2(0.5f, 0f);
            waveRT.anchoredPosition = new Vector2(0, BG_PADDING);
            waveRT.sizeDelta = new Vector2(0, WAVE_HEIGHT);

            // Gắn HUDWaveVisualizer (giờ là UI Graphic, tự lấy size từ RectTransform)
            HUDWaveVisualizer waveVis = waveObj.AddComponent<HUDWaveVisualizer>();

            // ===== 8. GẮN SCRIPTS VÀO ROOT =====
            GlassesHUDCanvas hudCanvas = root.AddComponent<GlassesHUDCanvas>();
            hudCanvas.hudCanvas = canvas;
            hudCanvas.canvasWidth = CANVAS_W / 1000f;
            hudCanvas.canvasHeight = CANVAS_H / 1000f;

            GlassesHUDUI hudUI = root.AddComponent<GlassesHUDUI>();
            hudUI.background = bgImage;
            hudUI.btnScamSimulater = btnScam.GetComponent<Button>();
            hudUI.btnWebScamSimulater = btnWeb.GetComponent<Button>();
            hudUI.aiMessageText = aiText;
            hudUI.statusIcon = statusImg;
            hudUI.modeText = modeText;
            hudUI.scenarioListText = listText; // Gán reference

            // ===== 8.5. GẮN COMPONENT MỚI =====
            root.AddComponent<GlassesHUDHandController>();
            ScamScenarioManager manager = root.AddComponent<ScamScenarioManager>();
            hudUI.scenarioManager = manager; // Link đến HUD

            // ===== 9. CHỌN OBJECT MỚI =====
            Selection.activeGameObject = root;
            
            Debug.Log("[GlassesHUD Setup] ✅ GlassesHUD Canvas created successfully!\n" +
                      "Hierarchy: GlassesHUD > GlassesHUD_Canvas > Background > (Buttons, StatusIcon, Mode_text, AI_message, ScenarioList_text, Soundwave)\n" +
                      "Components: GlassesHUDCanvas, GlassesHUDUI, GlassesHUDHandController.\n" +
                      "• Drag AudioSource to Soundwave > HUDWaveVisualizer if you want music-reactive waves.\n" +
                      "• Press Play to see idle animation.");

            EditorUtility.SetDirty(root);
        }

        [MenuItem("Tools/Glasses HUD/Create HUD Canvas", true)]
        public static bool ValidateCreateHUD()
        {
            // Chỉ enable khi không có GlassesHUD trong scene
            return GameObject.Find("GlassesHUD") == null;
        }

        // ===== HELPER METHODS =====

        /// <summary>
        /// Tạo một UI element cơ bản (có RectTransform).
        /// </summary>
        private static GameObject CreateUIElement(string name, Transform parent)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<RectTransform>();
            return obj;
        }

        /// <summary>
        /// Tạo Button với text.
        /// </summary>
        private static GameObject CreateButton(string name, Transform parent, string label, Vector2 position)
        {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(parent, false);

            // RectTransform
            RectTransform btnRT = btnObj.AddComponent<RectTransform>();
            btnRT.anchorMin = new Vector2(0.5f, 0.5f);
            btnRT.anchorMax = new Vector2(0.5f, 0.5f);
            btnRT.pivot = new Vector2(0.5f, 0.5f);
            btnRT.anchoredPosition = position;
            btnRT.sizeDelta = new Vector2(BTN_WIDTH, BTN_HEIGHT);

            // Image (nền button)
            Image btnImg = btnObj.AddComponent<Image>();
            btnImg.color = BTN_BG_COLOR;

            // Button component
            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = btnImg;

            // Color tint animation
            ColorBlock colors = btn.colors;
            colors.normalColor = BTN_BG_COLOR;
            colors.highlightedColor = new Color(0.2f, 0.25f, 0.4f, 0.95f);
            colors.pressedColor = new Color(0.1f, 0.12f, 0.2f, 1f);
            colors.selectedColor = colors.highlightedColor;
            btn.colors = colors;

            // Text con của button
            GameObject textObj = new GameObject("Text");
            textObj.transform.SetParent(btnObj.transform, false);

            RectTransform textRT = textObj.AddComponent<RectTransform>();
            SetStretch(textRT);

            TextMeshProUGUI tmpText = textObj.AddComponent<TextMeshProUGUI>();
            tmpText.text = label;
            tmpText.fontSize = 6f;
            tmpText.color = BTN_TEXT_COLOR;
            tmpText.alignment = TextAlignmentOptions.Center;
            tmpText.fontStyle = FontStyles.Bold;

            return btnObj;
        }

        /// <summary>
        /// Set RectTransform stretch full parent.
        /// </summary>
        private static void SetStretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
#endif
}

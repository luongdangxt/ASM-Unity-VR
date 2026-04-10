using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.InputSystem;
using DanielLuong.StorySystem.Models;
using DanielLuong.StorySystem.Core;

namespace DanielLuong.StorySystem.Runtime
{
    /// <summary>
    /// UI duy nhất cho Story System.
    /// Gộp chức năng từ StoryPlayerUI (typewriter, input) và StoryUIManager (fade, CG).
    /// Tham chiếu tới StorySystemController thay vì singleton riêng lẻ.
    /// </summary>
    public class StoryPlayerUI : MonoBehaviour
    {
        [Header("UI References")]
        public GameObject dialogueBox;
        public TextMeshProUGUI characterNameText;
        public TextMeshProUGUI dialogueText;
        
        [Header("Choice References")]
        public GameObject choicePanel;
        public GameObject choiceButtonPrefab;
        public Transform choiceButtonContainer;

        [Header("Fade Screen")]
        [Tooltip("CanvasGroup bao phủ toàn màn hình để làm hiệu ứng fade (fallback khi không dùng OVR)")]
        public CanvasGroup fadeOverlay;
        [Tooltip("Image component của fade overlay (để đổi màu)")]
        public Image fadeOverlayImage;

        [Header("VR Fade (OVRScreenFade)")]
        [Tooltip("Bật để dùng OVRScreenFade thay cho Canvas fade — tránh che UI World Space")]
        public bool useOVRScreenFade = true;
        [Tooltip("Render Queue cho OVR fade mesh. Đặt < 3000 để UI World Space vẽ đè lên trên lớp fade")]
        public int ovrFadeRenderQueue = 2900;
        [Tooltip("Màu fade cho OVRScreenFade")]
        public Color ovrFadeColor = Color.black;

        [Header("CG Image")]
        [Tooltip("Image component để hiện ảnh CG / illustration")]
        public Image cgImage;
        [Tooltip("CanvasGroup cho CG image (dùng cho fade transition)")]
        public CanvasGroup cgCanvasGroup;

        [Header("Typewriter Settings")]
        public float typingSpeed = 0.03f;
        [Tooltip("Có đồng bộ tốc độ typewriter với voice duration không")]
        public bool syncTypingWithVoice = false;
        [Header("Auto Advance Settings")]
        [Tooltip("Enable or disable Auto mode by default.")]
        public bool autoAdvanceEnabledByDefault = false;
        [Tooltip("Delay before auto-continue when typewriter ends naturally.")]
        public float autoAdvanceDelayAfterNatural = 1f;
        [Tooltip("Delay before auto-continue when user skips typewriter.")]
        public float autoAdvanceDelayAfterSkip = 3f;
        [Tooltip("Auto-create an Auto button in dialogueBox if none is assigned.")]
        public bool autoCreateAutoButtonIfMissing = true;
        [Tooltip("Optional toggle button reference from scene.")]
        public Button autoAdvanceToggleButton;
        [Tooltip("Optional label for the Auto toggle button.")]
        public TextMeshProUGUI autoAdvanceToggleLabel;
        [Header("Canvas Layering")]
        [Tooltip("Auto arrange render layers: Scene -> Fade -> UI")]
        public bool autoArrangeCanvasLayers = true;
        [Tooltip("Sorting order for scene canvas content")]
        public int sceneCanvasSortingOrder = 100;
        [Tooltip("Sorting order for fade canvas")]
        public int fadeCanvasSortingOrder = 200;
        [Tooltip("Sorting order for top UI canvas")]
        public int uiCanvasSortingOrder = 300;
        
        // OVRScreenFade cached reference
        private OVRScreenFade _ovrScreenFade;

        private Coroutine _typewriterCoroutine;
        private string _fullCurrentText;
        private bool _isTyping;
        private bool _isWaitingForInput;
        private bool _autoAdvanceEnabled;
        private Coroutine _autoAdvanceCoroutine;
        private StoryNode _scheduledAutoAdvanceNode;
        private bool _autoButtonListenerRegistered;
        private const string AutoLabelOn = "Auto: ON";
        private const string AutoLabelOff = "Auto: OFF";

        // Cached references
        private StoryManager _storyManager;
        private LocalizationManager _localization;
        private MediaManager _media;
        private bool _initialized;
        private Canvas _storyCanvas;
        private Canvas _fadeCanvas;
        private Canvas _sceneCanvas;

        private void Awake()
        {
            ApplyCanvasLayering();
            // Khởi tạo fade overlay ẩn
            if (fadeOverlay != null) fadeOverlay.alpha = 0f;
            if (cgCanvasGroup != null)
            {
                cgCanvasGroup.alpha = 0f;
                cgCanvasGroup.blocksRaycasts = false;
            }

            // Thiết lập OVRScreenFade nếu bật useOVRScreenFade
            if (useOVRScreenFade)
            {
                SetupOVRScreenFade();
            }

            SetupAutoAdvanceToggleButton();
            SetAutoAdvanceEnabled(autoAdvanceEnabledByDefault);

            // Thêm tương tác cho dialogueBox để VR hand có thể click (Poke) được
            if (dialogueBox != null)
            {
                SetupDialogueBoxInteraction();
            }

            // Thử subscribe ngay (nếu StorySystemController đã Awake trước)
            TryInitialize();
        }

        private void Start()
        {
            ApplyCanvasLayering();
            // Thử lại lần nữa trong Start (đảm bảo mọi Awake đã chạy xong)
            TryInitialize();
        }

        private void SetupDialogueBoxInteraction()
        {
            UnityEngine.UI.Graphic graphic = dialogueBox.GetComponent<UnityEngine.UI.Graphic>();
            if (graphic != null)
            {
                graphic.raycastTarget = true;
            }

            Button btn = dialogueBox.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.AddListener(() => HandleUserInput());
            }
            else
            {
                UnityEngine.EventSystems.EventTrigger trigger = dialogueBox.GetComponent<UnityEngine.EventSystems.EventTrigger>();
                if (trigger == null)
                {
                    trigger = dialogueBox.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                }
                
                bool hasPointerClick = false;
                if (trigger.triggers != null)
                {
                    foreach (var entry in trigger.triggers)
                    {
                        if (entry.eventID == UnityEngine.EventSystems.EventTriggerType.PointerClick)
                        {
                            hasPointerClick = true;
                            break;
                        }
                    }
                }

                if (!hasPointerClick)
                {
                    UnityEngine.EventSystems.EventTrigger.Entry clickEntry = new UnityEngine.EventSystems.EventTrigger.Entry();
                    clickEntry.eventID = UnityEngine.EventSystems.EventTriggerType.PointerClick;
                    clickEntry.callback.AddListener((data) => { HandleUserInput(); });
                    trigger.triggers.Add(clickEntry);
                }
            }
        }

        
        private void RefreshCanvasReferences()
        {
            _storyCanvas = GetComponent<Canvas>() ?? GetComponentInParent<Canvas>();

            _fadeCanvas = null;
            if (fadeOverlay != null)
            {
                _fadeCanvas = fadeOverlay.GetComponent<Canvas>() ?? fadeOverlay.GetComponentInParent<Canvas>();
            }

            _sceneCanvas = null;
            if (_fadeCanvas == null) return;

            Transform current = _fadeCanvas.transform.parent;
            while (current != null)
            {
                Canvas parentCanvas = current.GetComponent<Canvas>();
                if (parentCanvas != null)
                {
                    _sceneCanvas = parentCanvas;
                    break;
                }
                current = current.parent;
            }
        }

        private static void SetCanvasSorting(Canvas canvas, int sortingOrder)
        {
            if (canvas == null) return;
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
        }

        private void PromoteRootUICanvases(int minOrder)
        {
            Canvas[] canvases = FindObjectsOfType<Canvas>(true);
            foreach (Canvas canvas in canvases)
            {
                if (canvas == null || canvas == _sceneCanvas || canvas == _fadeCanvas) continue;
                if (canvas.rootCanvas != canvas) continue;
                if (canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;

                bool shouldStayOnTop = canvas == _storyCanvas
                    || canvas.gameObject.name.IndexOf("ui", StringComparison.OrdinalIgnoreCase) >= 0;

                if (!shouldStayOnTop) continue;
                SetCanvasSorting(canvas, Mathf.Max(canvas.sortingOrder, minOrder));
            }
        }

        private void ApplyCanvasLayering()
        {
            if (!autoArrangeCanvasLayers) return;

            RefreshCanvasReferences();

            int safeFadeOrder = Mathf.Max(fadeCanvasSortingOrder, sceneCanvasSortingOrder + 1);
            int safeUiOrder = Mathf.Max(uiCanvasSortingOrder, safeFadeOrder + 1);

            if (_sceneCanvas != null && _sceneCanvas != _fadeCanvas)
            {
                SetCanvasSorting(_sceneCanvas, sceneCanvasSortingOrder);
            }

            if (_fadeCanvas != null)
            {
                SetCanvasSorting(_fadeCanvas, safeFadeOrder);
            }

            if (_storyCanvas != null)
            {
                SetCanvasSorting(_storyCanvas, safeUiOrder);
            }

            // If fade lives in the same canvas as UI, keep fade behind UI elements.
            if (_fadeCanvas != null && _fadeCanvas == _storyCanvas && fadeOverlay != null)
            {
                fadeOverlay.transform.SetAsFirstSibling();
            }

            PromoteRootUICanvases(safeUiOrder);
        }

        private void TryInitialize()
        {
            if (_initialized) return;
            if (StorySystemController.Instance == null) return;

            _storyManager = StorySystemController.Instance.StoryManager;
            _localization = StorySystemController.Instance.Localization;
            _media = StorySystemController.Instance.Media;

            // Subscribe vào các event
            _storyManager.OnNodeStarted += HandleNodeStarted;
            _storyManager.OnChoicesAvailable += HandleChoicesAvailable;
            _storyManager.OnStoryEnded += HandleStoryEnded;

            _initialized = true;
            Debug.Log("[StoryPlayerUI] ✅ Đã subscribe thành công vào StoryManager events.");
        }

        private void OnDestroy()
        {
            // Unsubscribe khi bị huỷ
            if (_storyManager != null)
            {
                _storyManager.OnNodeStarted -= HandleNodeStarted;
                _storyManager.OnChoicesAvailable -= HandleChoicesAvailable;
                _storyManager.OnStoryEnded -= HandleStoryEnded;
            }

            CancelAutoAdvanceTimer();

            if (autoAdvanceToggleButton != null && _autoButtonListenerRegistered)
            {
                autoAdvanceToggleButton.onClick.RemoveListener(ToggleAutoAdvance);
                _autoButtonListenerRegistered = false;
            }
        }

        private void OnDisable()
        {
            CancelAutoAdvanceTimer();
        }

        private void Update()
        {
            // Player nhấn Click chuột hoặc phím Space để gõ nốt chữ hoặc qua thoại
            bool clicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            bool spacePressed = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
            bool touched = Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame;

            if (clicked || spacePressed || touched)
            {
                HandleUserInput();
            }
        }

        public void HandleUserInput()
        {
            if (_storyManager == null) return;

            // Khi UI khác đang xử lý node hiện tại → không can thiệp
            if (PhoneChatController.IsHandlingCurrentNode || NotificationPanelUI.IsHandlingCurrentNode) return;

            // Nếu chữ đang gõ dở -> Tua nhanh (Gõ full chữ)
            if (_isTyping)
            {
                SkipTypewriter();
            }
            // Nếu chữ đã gõ xong và đang chờ Input -> Cho Next
            else if (_isWaitingForInput && !_storyManager.IsWaitingForCommands)
            {
                if (_autoAdvanceEnabled)
                {
                    CancelAutoAdvanceTimer();
                }

                _isWaitingForInput = false;
                if (CanContinueCurrentDialogue())
                {
                    _storyManager.Continue();
                }
            }
        }

        #region Node & Choice Handlers

        private void HandleNodeStarted(StoryNode node)
        {
            CancelAutoAdvanceTimer();

            // Tạm thời Ẩn Choice Panel
            if (choicePanel != null) choicePanel.SetActive(false);

            // Kiểm tra trực tiếp node.UiTag: nếu node này thuộc về UI khác (phone, notification) → bỏ qua
            if (!string.IsNullOrEmpty(node.UiTag) && node.UiTag != "dialogue")
            {
                if (dialogueBox != null) dialogueBox.SetActive(false);
                return;
            }

            if (node.Type == NodeType.Dialogue)
            {
                if (dialogueBox != null) dialogueBox.SetActive(true);
                
                // === Dịch Character ID (nếu có key trong bảng dịch, nếu không thì dùng ID gốc) ===
                if (!string.IsNullOrEmpty(node.CharacterId))
                {
                    characterNameText.text = (_localization != null && _localization.HasKey(node.CharacterId))
                        ? _localization.GetText(node.CharacterId)
                        : node.CharacterId;
                }
                else
                {
                    characterNameText.text = "???";
                }
                
                // === Dịch Nội Dung Text Key sang ngôn ngữ tương ứng ===
                if (_localization != null && !string.IsNullOrEmpty(node.TextKey))
                {
                    _fullCurrentText = _localization.GetText(node.TextKey);
                    if (_fullCurrentText == node.TextKey)
                    {
                        Debug.LogWarning($"[StoryPlayerUI] Dịch thất bại: {node.TextKey}. JSON Ngôn Ngữ chưa được load hoặc thiếu Key.");
                    }
                }
                else
                {
                    _fullCurrentText = string.IsNullOrEmpty(node.TextKey) ? "..." : node.TextKey; 
                    Debug.LogWarning("[StoryPlayerUI] LocalizationManager == null hoặc TextKey rỗng!");
                }
                
                // Tính toán typing speed đồng bộ với voice nếu bật
                float effectiveSpeed = typingSpeed;
                if (syncTypingWithVoice && _media != null && _media.IsVoicePlaying)
                {
                    float voiceDuration = _media.CurrentVoiceDuration;
                    if (voiceDuration > 0 && _fullCurrentText.Length > 0)
                    {
                        effectiveSpeed = voiceDuration / _fullCurrentText.Length;
                    }
                }

                StartTypewriter(_fullCurrentText, effectiveSpeed);
            }
            else
            {
                // Không hiển thị Box thoại cho các node không phải hội thoại
                if (dialogueBox != null) dialogueBox.SetActive(false);
            }
        }

        private void HandleChoicesAvailable(List<StoryChoice> choices)
        {
            Debug.Log($"[StoryPlayerUI] Hiển thị {choices.Count} lựa chọn.");

            // Chặn bấm qua thoại
            _isWaitingForInput = false;
            CancelAutoAdvanceTimer();
            
            // Hiện Panel chứa các nút rẽ nhánh
            if (choicePanel != null) choicePanel.SetActive(true);
            
            // Xóa các nút cũ
            if (choiceButtonContainer != null)
            {
                foreach (Transform child in choiceButtonContainer)
                {
                    Destroy(child.gameObject);
                }

                // Tự thêm VerticalLayoutGroup nếu container chưa có (tránh button chồng lên nhau)
                if (choiceButtonContainer.GetComponent<VerticalLayoutGroup>() == null)
                {
                    var layout = choiceButtonContainer.gameObject.AddComponent<VerticalLayoutGroup>();
                    layout.spacing = 10f;
                    layout.childAlignment = TextAnchor.MiddleCenter;
                    layout.childControlWidth = true;
                    layout.childControlHeight = false;
                    layout.childForceExpandWidth = true;
                    layout.childForceExpandHeight = false;
                }
            }

            // Sinh nút mới
            foreach (var choice in choices)
            {
                var btnGo = Instantiate(choiceButtonPrefab, choiceButtonContainer);
                btnGo.SetActive(true);
                var btn = btnGo.GetComponent<Button>();
                var txt = btnGo.GetComponentInChildren<TextMeshProUGUI>();

                // Dịch Text Choice
                if (txt != null)
                {
                    string translatedText = (_localization != null && !string.IsNullOrEmpty(choice.TextKey)) 
                        ? _localization.GetText(choice.TextKey) 
                        : choice.TextKey;
                    txt.text = translatedText;
                    Debug.Log($"[StoryPlayerUI] Choice: {choice.TextKey} → {translatedText}");
                }

                // Gắn Event click
                btn.onClick.AddListener(() => {
                    if (choicePanel != null) choicePanel.SetActive(false);
                    _storyManager.SelectChoice(choice);
                });
            }
        }

        private void HandleStoryEnded(string storyId)
        {
            CancelAutoAdvanceTimer();
            if (dialogueBox != null) dialogueBox.SetActive(false);
            if (choicePanel != null) choicePanel.SetActive(false);
            
            // Dọn dẹp hiệu ứng fade màn hình và ảnh CG nếu còn đang hiện
            SetFadeAlpha(0f);
            if (cgCanvasGroup != null)
            {
                cgCanvasGroup.alpha = 0f;
                cgCanvasGroup.blocksRaycasts = false;
            }

            _isTyping = false;
            _isWaitingForInput = false;
            _fullCurrentText = "";
            if (dialogueText != null) dialogueText.text = "";

            Debug.Log($"[StoryPlayerUI] Màn chơi cốt truyện {storyId} đã kết thúc.");
        }

        #endregion

        #region Typewriter Logic

        private void StartTypewriter(string text, float speed = -1f)
        {
            if (_typewriterCoroutine != null) StopCoroutine(_typewriterCoroutine);

            CancelAutoAdvanceTimer();
            dialogueText.text = "";
            _isTyping = true;
            _isWaitingForInput = false;

            float effectiveSpeed = speed > 0 ? speed : typingSpeed;
            _typewriterCoroutine = StartCoroutine(TypewriterRoutine(text, effectiveSpeed));
        }

        private void SkipTypewriter()
        {
            if (_typewriterCoroutine != null) StopCoroutine(_typewriterCoroutine);

            _typewriterCoroutine = null;
            dialogueText.text = _fullCurrentText;
            _isTyping = false;
            _isWaitingForInput = true;
            OnTypewriterCompleted(skippedByUser: true);
        }

        private IEnumerator TypewriterRoutine(string text, float speed)
        {
            foreach (char c in text)
            {
                dialogueText.text += c;
                yield return new WaitForSeconds(speed);
            }

            _isTyping = false;
            _isWaitingForInput = true;
            _typewriterCoroutine = null;
            OnTypewriterCompleted(skippedByUser: false);
        }

        private void OnTypewriterCompleted(bool skippedByUser)
        {
            if (!_autoAdvanceEnabled) return;
            if (!CanContinueCurrentDialogue()) return;

            float delay = skippedByUser ? autoAdvanceDelayAfterSkip : autoAdvanceDelayAfterNatural;
            StoryNode currentNode = _storyManager.CurrentNode;
            ScheduleAutoAdvance(Mathf.Max(0f, delay), currentNode);
        }

        private void ScheduleAutoAdvance(float delaySeconds, StoryNode sourceNode)
        {
            CancelAutoAdvanceTimer();
            if (!_autoAdvanceEnabled || sourceNode == null) return;

            _scheduledAutoAdvanceNode = sourceNode;
            _autoAdvanceCoroutine = StartCoroutine(AutoAdvanceAfterDelayRoutine(delaySeconds, sourceNode));
        }

        private IEnumerator AutoAdvanceAfterDelayRoutine(float delaySeconds, StoryNode sourceNode)
        {
            if (delaySeconds > 0f)
            {
                yield return new WaitForSeconds(delaySeconds);
            }

            if (_media != null && _media.IsVoicePlaying)
            {
                while (_media != null && _media.IsVoicePlaying)
                {
                    yield return null;
                }
                
                // Đợi thêm 1 giây sau khi thoại (voice) kết thúc
                yield return new WaitForSeconds(1f);
            }

            _autoAdvanceCoroutine = null;

            if (!_autoAdvanceEnabled)
            {
                _scheduledAutoAdvanceNode = null;
                yield break;
            }

            if (_storyManager == null || _storyManager.IsWaitingForCommands)
            {
                _scheduledAutoAdvanceNode = null;
                yield break;
            }

            if (!ReferenceEquals(_storyManager.CurrentNode, sourceNode))
            {
                _scheduledAutoAdvanceNode = null;
                yield break;
            }

            if (!CanContinueCurrentDialogue())
            {
                _scheduledAutoAdvanceNode = null;
                yield break;
            }

            _isWaitingForInput = false;
            _scheduledAutoAdvanceNode = null;
            _storyManager.Continue();
        }

        private void CancelAutoAdvanceTimer()
        {
            if (_autoAdvanceCoroutine != null)
            {
                StopCoroutine(_autoAdvanceCoroutine);
                _autoAdvanceCoroutine = null;
            }

            _scheduledAutoAdvanceNode = null;
        }

        private bool CanContinueCurrentDialogue()
        {
            if (_storyManager == null || _storyManager.IsWaitingForCommands) return false;
            if (PhoneChatController.IsHandlingCurrentNode || NotificationPanelUI.IsHandlingCurrentNode) return false;
            if (choicePanel != null && choicePanel.activeSelf) return false;

            StoryNode node = _storyManager.CurrentNode;
            if (node == null || node.Type != NodeType.Dialogue) return false;
            if (!string.IsNullOrEmpty(node.UiTag) && node.UiTag != "dialogue") return false;
            if (string.IsNullOrEmpty(node.NextNode)) return false;

            return true;
        }

        #endregion

        #region Auto Advance UI

        private void SetupAutoAdvanceToggleButton()
        {
            if (autoAdvanceToggleButton == null && autoCreateAutoButtonIfMissing)
            {
                CreateAutoAdvanceToggleButton();
            }

            if (autoAdvanceToggleButton != null && !_autoButtonListenerRegistered)
            {
                autoAdvanceToggleButton.onClick.AddListener(ToggleAutoAdvance);
                _autoButtonListenerRegistered = true;
            }

            if (autoAdvanceToggleLabel == null && autoAdvanceToggleButton != null)
            {
                autoAdvanceToggleLabel = autoAdvanceToggleButton.GetComponentInChildren<TextMeshProUGUI>();
            }

            UpdateAutoAdvanceToggleVisual();
        }

        private void CreateAutoAdvanceToggleButton()
        {
            if (dialogueBox == null)
            {
                Debug.LogWarning("[StoryPlayerUI] dialogueBox is null, cannot auto-create auto advance button.");
                return;
            }

            GameObject buttonObject = new GameObject(
                "AutoAdvanceToggleButton",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button));

            buttonObject.transform.SetParent(dialogueBox.transform, false);

            RectTransform rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-20f, -20f);
            rect.sizeDelta = new Vector2(180f, 48f);

            Image bg = buttonObject.GetComponent<Image>();
            bg.color = new Color(0.05f, 0.05f, 0.05f, 0.65f);

            autoAdvanceToggleButton = buttonObject.GetComponent<Button>();
            autoAdvanceToggleButton.targetGraphic = bg;

            GameObject labelObject = new GameObject(
                "Label",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));

            labelObject.transform.SetParent(buttonObject.transform, false);
            RectTransform labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(8f, 4f);
            labelRect.offsetMax = new Vector2(-8f, -4f);

            autoAdvanceToggleLabel = labelObject.GetComponent<TextMeshProUGUI>();
            autoAdvanceToggleLabel.fontSize = 24f;
            autoAdvanceToggleLabel.alignment = TextAlignmentOptions.Center;
            autoAdvanceToggleLabel.color = Color.white;
            autoAdvanceToggleLabel.raycastTarget = false;
            if (dialogueText != null && dialogueText.font != null)
            {
                autoAdvanceToggleLabel.font = dialogueText.font;
            }
        }

        private void UpdateAutoAdvanceToggleVisual()
        {
            if (autoAdvanceToggleLabel != null)
            {
                autoAdvanceToggleLabel.text = _autoAdvanceEnabled ? AutoLabelOn : AutoLabelOff;
            }

            if (autoAdvanceToggleButton != null)
            {
                Image bg = autoAdvanceToggleButton.targetGraphic as Image;
                if (bg == null)
                {
                    bg = autoAdvanceToggleButton.GetComponent<Image>();
                }

                if (bg != null)
                {
                    bg.color = _autoAdvanceEnabled
                        ? new Color(0.18f, 0.55f, 0.22f, 0.9f)
                        : new Color(0.05f, 0.05f, 0.05f, 0.65f);
                }
            }
        }

        #endregion

        #region Fade Screen

        /// <summary>
        /// Tự tìm hoặc gắn OVRScreenFade vào VR Camera (CenterEyeAnchor hoặc Main Camera).
        /// </summary>
        private void SetupOVRScreenFade()
        {
            // Ưu tiên dùng instance có sẵn
            if (OVRScreenFade.instance != null)
            {
                _ovrScreenFade = OVRScreenFade.instance;
            }
            else
            {
                // Tìm Camera VR: CenterEyeAnchor (OVRCameraRig) hoặc Main Camera
                Camera vrCamera = null;

                // Cách 1: Tìm qua OVRCameraRig
                var cameraRig = FindObjectOfType<OVRCameraRig>();
                if (cameraRig != null)
                {
                    vrCamera = cameraRig.centerEyeAnchor?.GetComponent<Camera>();
                }

                // Cách 2: Fallback về Main Camera
                if (vrCamera == null)
                {
                    vrCamera = Camera.main;
                }

                if (vrCamera != null)
                {
                    _ovrScreenFade = vrCamera.GetComponent<OVRScreenFade>();
                    if (_ovrScreenFade == null)
                    {
                        _ovrScreenFade = vrCamera.gameObject.AddComponent<OVRScreenFade>();
                        _ovrScreenFade.fadeOnStart = false; // Không tự fade khi Start
                        Debug.Log("[StoryPlayerUI] ✅ Đã tự gắn OVRScreenFade vào VR Camera.");
                    }
                }
                else
                {
                    Debug.LogWarning("[StoryPlayerUI] ⚠️ Không tìm thấy VR Camera để gắn OVRScreenFade! Sẽ fallback về Canvas fade.");
                    useOVRScreenFade = false;
                    return;
                }
            }

            // Cấu hình OVRScreenFade
            _ovrScreenFade.fadeTime = 1f; // Giá trị mặc định, sẽ bị override khi gọi FadeScreen
            _ovrScreenFade.fadeColor = ovrFadeColor;
            _ovrScreenFade.renderQueue = ovrFadeRenderQueue;
            _ovrScreenFade.fadeOnStart = false;

            // Đảm bảo ban đầu là trong suốt
            _ovrScreenFade.SetExplicitFade(0f);

            Debug.Log($"[StoryPlayerUI] ✅ OVRScreenFade đã sẵn sàng (RenderQueue={ovrFadeRenderQueue})");
        }

        /// <summary>
        /// Fade màn hình. fadeToBlack=true → fade đen, false → fade clear.
        /// Tự động chọn OVRScreenFade (VR) hoặc CanvasGroup (fallback).
        /// </summary>
        public Coroutine FadeScreen(bool fadeToBlack, float duration = 1f, Color? color = null)
        {
            // === Chế độ VR: Dùng OVRScreenFade ===
            if (useOVRScreenFade && _ovrScreenFade != null)
            {
                if (color.HasValue)
                {
                    _ovrScreenFade.fadeColor = color.Value;
                }
                return StartCoroutine(DoOVRFade(fadeToBlack, duration));
            }

            // === Fallback: Dùng Canvas CanvasGroup ===
            ApplyCanvasLayering();
            if (fadeOverlay == null)
            {
                Debug.LogWarning("[StoryPlayerUI] fadeOverlay chưa được gán và OVRScreenFade không khả dụng.");
                return null;
            }

            if (fadeOverlayImage != null && color.HasValue)
            {
                Color c = color.Value;
                c.a = fadeOverlayImage.color.a;
                fadeOverlayImage.color = c;
            }

            return StartCoroutine(DoCanvasFade(fadeToBlack, duration));
        }

        /// <summary>
        /// Set alpha fade trực tiếp (không animation). Dùng cho UICommandHandler set from alpha.
        /// </summary>
        public void SetFadeAlpha(float alpha)
        {
            if (useOVRScreenFade && _ovrScreenFade != null)
            {
                _ovrScreenFade.SetExplicitFade(alpha);
            }
            else if (fadeOverlay != null)
            {
                fadeOverlay.alpha = alpha;
            }
        }

        /// <summary>
        /// Fade bằng OVRScreenFade — mesh 3D trước mắt camera, không che UI World Space.
        /// </summary>
        private IEnumerator DoOVRFade(bool fadeToBlack, float duration)
        {
            float startAlpha = _ovrScreenFade.currentAlpha;
            float targetAlpha = fadeToBlack ? 1f : 0f;
            float timer = 0f;

            Debug.Log($"[StoryPlayerUI] OVR Fade: {startAlpha} → {targetAlpha} trong {duration}s");

            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                float alpha = Mathf.Lerp(startAlpha, targetAlpha, Mathf.Clamp01(timer / duration));
                _ovrScreenFade.SetExplicitFade(alpha);
                yield return null;
            }

            _ovrScreenFade.SetExplicitFade(targetAlpha);
        }

        /// <summary>
        /// Fade bằng CanvasGroup (fallback cho non-VR).
        /// </summary>
        private IEnumerator DoCanvasFade(bool fadeToBlack, float duration)
        {
            float startAlpha = fadeOverlay.alpha;
            float targetAlpha = fadeToBlack ? 1f : 0f;
            float timer = 0f;

            fadeOverlay.blocksRaycasts = fadeToBlack;

            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                fadeOverlay.alpha = Mathf.Lerp(startAlpha, targetAlpha, timer / duration);
                yield return null;
            }

            fadeOverlay.alpha = targetAlpha;
        }

        #endregion

        #region CG Image

        /// <summary>
        /// Hiển thị ảnh CG / illustration.
        /// </summary>
        public Coroutine ShowCGImage(string imageKey, float duration = 0.5f, string transition = "fade")
        {
            if (cgImage == null || cgCanvasGroup == null)
            {
                Debug.LogWarning("[StoryPlayerUI] CG Image components not assigned.");
                return null;
            }

            var sprite = Resources.Load<Sprite>($"CG/{imageKey}");
            if (sprite == null)
            {
                Debug.LogWarning($"[StoryPlayerUI] CG Image not found: CG/{imageKey}");
                return null;
            }

            cgImage.sprite = sprite;
            return StartCoroutine(FadeCG(true, duration));
        }

        /// <summary>
        /// Ẩn ảnh CG.
        /// </summary>
        public Coroutine HideCGImage(float duration = 0.5f, string transition = "fade")
        {
            if (cgCanvasGroup == null) return null;
            return StartCoroutine(FadeCG(false, duration));
        }

        private IEnumerator FadeCG(bool show, float duration)
        {
            float startAlpha = cgCanvasGroup.alpha;
            float targetAlpha = show ? 1f : 0f;
            float timer = 0f;

            cgCanvasGroup.blocksRaycasts = show;

            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                cgCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, timer / duration);
                yield return null;
            }

            cgCanvasGroup.alpha = targetAlpha;
        }

        #endregion

        #region Public Methods (cho Button OnClick hoặc script khác gọi)

        /// <summary>
        /// Gọi từ UI Button khi click vào vùng thoại.
        /// Tương thích với cả chuột lẫn touch.
        /// </summary>
        public void OnClickDialogueArea()
        {
            HandleUserInput();
        }

        public void ToggleAutoAdvance()
        {
            SetAutoAdvanceEnabled(!_autoAdvanceEnabled);
        }

        public void SetAutoAdvanceEnabled(bool enabled)
        {
            _autoAdvanceEnabled = enabled;

            if (!_autoAdvanceEnabled)
            {
                CancelAutoAdvanceTimer();
            }
            else if (_isWaitingForInput && CanContinueCurrentDialogue())
            {
                ScheduleAutoAdvance(Mathf.Max(0f, autoAdvanceDelayAfterNatural), _storyManager.CurrentNode);
            }

            UpdateAutoAdvanceToggleVisual();
        }

        #endregion
    }
}

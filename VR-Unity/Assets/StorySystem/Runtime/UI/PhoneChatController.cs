using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.InputSystem;
using DanielLuong.StorySystem.Core;
using DanielLuong.StorySystem.Models;
using UnityEngine.EventSystems;

namespace DanielLuong.StorySystem.Runtime
{
    /// <summary>
    /// Điều khiển giao diện Chat Điện Thoại cho Scene 1.
    /// Khi scene "scene1_phone" đang active, script này sẽ:
    ///   1. Chặn StoryPlayerUI không hiện DialogueBox thường
    ///   2. Tự tạo bong bóng chat cho mỗi tin nhắn hội thoại
    ///   3. Cho phép người chơi tap/click để hiện tin nhắn tiếp theo
    /// 
    /// Gắn script này lên GameObject "Scene1_Phone".
    /// </summary>
    public class PhoneChatController : MonoBehaviour, IPointerClickHandler
    {
        [Header("=== UI Của Điện Thoại ===")]
        [Tooltip("Kéo GameObject 'Content' (con của Viewport, con của ScrollView) vào đây")]
        public Transform chatContentContainer;

        [Tooltip("Kéo cái Scroll View vào đây")]
        public ScrollRect chatScrollRect;

        [Tooltip("Kéo MessageBubble Prefab vào đây (xem hướng dẫn bên dưới)")]
        public GameObject messageBubblePrefab;

        [Header("=== Màu Nhân Vật ===")]
        public Color zellyBubbleColor = new Color(0.14f, 0.47f, 0.85f);   // Xanh phải (Zelly gửi)
        public Color datBubbleColor  = new Color(0.88f, 0.88f, 0.88f);   // Xám nhạt trái (Đạt nhận)
        public Color narratorColor   = new Color(0.5f, 0.5f, 0.5f, 0.7f);// Xám nhạt trong (Narrator)

        [Header("=== Tương tác Gửi Tin ===")]
        [Tooltip("Thời gian chờ Đạt phản hồi (giây)")]
        public float partnerReplyDelay = 5.0f;

        [Tooltip("Trường Text hiển thị tin nhắn nháp (tin Hùng sắp gửi)")]
        public TextMeshProUGUI draftText;

        [Tooltip("Nút Gửi Tin Nhắn")]
        public Button sendButton;

        // ====== Internal State ======
        /// <summary>
        /// TRUE khi PhoneChatController đang active (Scene1_Phone đang bật).
        /// </summary>
        public static bool IsPhoneActive { get; private set; }

        /// <summary>
        /// TRUE khi node hiện tại đang được Phone xử lý (tin nhắn chat).
        /// FALSE khi node là Narrator / suy nghĩ → StoryPlayerUI sẽ hiện TextBox thường.
        /// </summary>
        public static bool IsHandlingCurrentNode { get; private set; }

        private StoryManager _storyManager;
        private LocalizationManager _localization;
        
        private string _pendingCharacterId;
        private string _pendingMessageText;
        private bool _isSkippingPartnerReply;

        // ===================================================================
        //                        LIFECYCLE
        // ===================================================================

        private void OnEnable()
        {
            IsPhoneActive = true;
            IsHandlingCurrentNode = false;
            _pendingCharacterId = null;
            _pendingMessageText = null;
            _isSkippingPartnerReply = false;

            if (draftText != null) draftText.text = "";
            if (sendButton != null) sendButton.interactable = false;

            // Xóa ngay các tin nhắn cũ lỡ đọt chạy trước chưa kịp dọn
            if (chatContentContainer != null)
            {
                for (int i = 0; i < chatContentContainer.childCount; i++)
                {
                    var child = chatContentContainer.GetChild(i).gameObject;
                    child.SetActive(false); // Ẩn ngay lập tức
                    Destroy(child);
                }
            }

            if (StorySystemController.Instance != null)
            {
                _storyManager = StorySystemController.Instance.StoryManager;
                _localization = StorySystemController.Instance.Localization;

                if (_storyManager != null)
                {
                    _storyManager.OnNodeStarted += HandleNodeStarted;
                    _storyManager.OnStoryEnded += HandleStoryEnded;
                }

                if (sendButton != null)
                {
                    sendButton.onClick.AddListener(OnSendButtonClicked);
                }

                Debug.Log("[PhoneChatController] ✅ Đã bật và subscribe vào StoryManager.");
            }
            else
            {
                Debug.LogWarning("[PhoneChatController] StorySystemController.Instance chưa sẵn sàng!");
            }
        }

        private void OnDisable()
        {
            IsPhoneActive = false;
            IsHandlingCurrentNode = false;

            if (_storyManager != null)
            {
                _storyManager.OnNodeStarted -= HandleNodeStarted;
                _storyManager.OnStoryEnded -= HandleStoryEnded;
            }

            if (sendButton != null)
            {
                sendButton.onClick.RemoveListener(OnSendButtonClicked);
            }

            Debug.Log("[PhoneChatController] 🔴 Đã tắt và unsubscribe khỏi StoryManager.");
        }

        private void Update()
        {
            if (!IsPhoneActive) return;

            bool clicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            bool spacePressed = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
            bool touched = Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame;

            if (clicked || spacePressed || touched)
            {
                HandlePhoneCanvasTapped();
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            HandlePhoneCanvasTapped();
        }

        public void HandlePhoneCanvasTapped()
        {
            if (!IsHandlingCurrentNode) return;

            // Nếu là lượt Zelly gửi, chạm là tự bấm nút Gửi
            if (_pendingCharacterId == "Zelly" && sendButton != null && sendButton.interactable)
            {
                OnSendButtonClicked();
            }
            else 
            {
                // Nếu đang chờ nhận tin nhắn thì tua nhanh
                _isSkippingPartnerReply = true;
            }
        }

        // ===================================================================
        //                   XỬ LÝ TIN NHẮN TỪ STORY
        // ===================================================================

        private void HandleNodeStarted(StoryNode node)
        {
            if (node.Type == NodeType.Dialogue && node.UiTag == "phone")
            {
                IsHandlingCurrentNode = true;

                string characterId = node.CharacterId ?? "Zelly";
                string messageText = GetLocalizedText(node.TextKey);

                if (characterId == "Zelly")
                {
                    // Lượt của Zelly: Hiển thị nháp và chờ ấn Gửi
                    _pendingCharacterId = characterId;
                    _pendingMessageText = messageText;

                    if (draftText != null) draftText.text = messageText;
                    if (sendButton != null) sendButton.interactable = true;
                }
                else
                {
                    // Lượt của người khác: Node đã bắt đầu, hiện tin nhắn luôn.
                    // Việc chờ đối tác gõ (5 giây) đã được đưa ra TRƯỚC khi nhảy vào Node này
                    StartCoroutine(PartnerReplyCoroutine(characterId, messageText));
                }
            }
            else
            {
                IsHandlingCurrentNode = false;
            }
        }

        private IEnumerator PartnerReplyCoroutine(string characterId, string messageText)
        {
            _isSkippingPartnerReply = false;

            // Xóa chữ Đang gõ...
            if (draftText != null) draftText.text = "";

            // Hiện một chút delay nhẹ để giao diện mượt
            if (!_isSkippingPartnerReply) yield return new WaitForSeconds(0.2f);
            CreateMessageBubble(characterId, messageText);
            
            // Thời gian chờ để người chơi đọc được tin nhắn
            float wait1 = 1.5f;
            while (wait1 > 0 && !_isSkippingPartnerReply) { wait1 -= Time.deltaTime; yield return null; }

            // Hiện Đang gõ... cho tin nhắn tiếp theo
            if (draftText != null) draftText.text = GetLocalizedText("ui_typing", "Đang gõ...");

            // Chờ delay theo cấu hình trước khi nhảy sang Node tiếp (của Đạt hoặc Hùng)
            float wait2 = partnerReplyDelay;
            while (wait2 > 0 && !_isSkippingPartnerReply) { wait2 -= Time.deltaTime; yield return null; }

            if (_storyManager != null && !_storyManager.IsWaitingForCommands)
            {
                _storyManager.Continue();
            }
        }

        private void OnSendButtonClicked()
        {
            if (!IsHandlingCurrentNode || _pendingCharacterId != "Zelly") return;

            // 1. Dọn trống nháp, khóa nút
            if (draftText != null) draftText.text = "";
            if (sendButton != null) sendButton.interactable = false;

            // 2. Tạo bubble tin nhắn trên UI
            CreateMessageBubble(_pendingCharacterId, _pendingMessageText);
            _pendingCharacterId = null;

            // 3. Quá trình chuyển sang tin nhắn kế tiếp
            StartCoroutine(ContinueAfterSendCoroutine());
        }

        private IEnumerator ContinueAfterSendCoroutine()
        {
            _isSkippingPartnerReply = false;

            // Hiện chữ Zelly đang chờ trả lời từ đối tác
            if (draftText != null) draftText.text = GetLocalizedText("ui_typing", "Đang gõ...");

            // Chờ một khoảng thời gian trước khi cho nhảy tiếp sang node của Đạt
            float wait = partnerReplyDelay;
            while (wait > 0 && !_isSkippingPartnerReply) { wait -= Time.deltaTime; yield return null; }

            if (_storyManager != null && !_storyManager.IsWaitingForCommands)
            {
                _storyManager.Continue();
            }
        }

        // ===================================================================
        //                      TẠO BONG BÓNG CHAT
        // ===================================================================

        private void CreateMessageBubble(string characterId, string messageText)
        {
            if (messageBubblePrefab == null || chatContentContainer == null)
            {
                Debug.LogError("[PhoneChatController] messageBubblePrefab hoặc chatContentContainer chưa được gán!");
                return;
            }

            // Sinh Prefab ChatBubble
            GameObject newBubble = Instantiate(messageBubblePrefab, chatContentContainer);
            newBubble.SetActive(true);

            // Lấy component Text & Bg
            TextMeshProUGUI txt = newBubble.GetComponentInChildren<TextMeshProUGUI>();
            Image bg = newBubble.GetComponentInChildren<Image>();
            HorizontalLayoutGroup alignment = newBubble.GetComponent<HorizontalLayoutGroup>();

            if (txt == null)
            {
                Debug.LogError("[PhoneChatController] Không tìm thấy TextMeshProUGUI trong MessageBubble Prefab!");
                return;
            }

            txt.text = messageText;

            // ----- Phân biệt kiểu tin nhắn -----
            if (characterId == "Zelly")
            {
                // Tin nhắn GỬI (canh phải, màu xanh)
                if (alignment != null) alignment.childAlignment = TextAnchor.MiddleRight;
                if (bg != null) bg.color = zellyBubbleColor;
                txt.color = Color.white;
            }
            else if (characterId == "Narrator")
            {
                // Tin nhắn Narrator (canh giữa, nhỏ, nghiêng)
                if (alignment != null) alignment.childAlignment = TextAnchor.MiddleCenter;
                if (bg != null) bg.color = narratorColor;
                txt.color = Color.white;
                txt.fontStyle = FontStyles.Italic;
                txt.fontSize = txt.fontSize * 0.85f;
            }
            else
            {
                // Tin nhắn NHẬN (canh trái, màu xám)
                if (alignment != null) alignment.childAlignment = TextAnchor.MiddleLeft;
                if (bg != null) bg.color = datBubbleColor;
                txt.color = Color.black;
            }

            // Cuộn xuống dưới cùng
            StartCoroutine(ScrollToBottom());
        }

        private IEnumerator ScrollToBottom()
        {
            // Chờ 1 frame để Layout Group tính toán kích thước
            yield return null;
            Canvas.ForceUpdateCanvases();

            if (chatScrollRect != null)
            {
                chatScrollRect.verticalNormalizedPosition = 0f;
            }
        }

        // ===================================================================
        //                   LOCALIZATION HELPER
        // ===================================================================

        private string GetLocalizedText(string textKey, string fallback = null)
        {
            if (string.IsNullOrEmpty(textKey)) return "...";

            if (_localization != null && _localization.HasKey(textKey))
            {
                return _localization.GetText(textKey);
            }

            // Fallback: trả về key gốc
            return fallback != null ? fallback : textKey;
        }

        // ===================================================================
        //                   PUBLIC: XÓA TIN NHẮN (reset)
        // ===================================================================

        /// <summary>
        /// Xóa toàn bộ tin nhắn cũ (dùng khi reset scene hoặc restart story).
        /// </summary>
        public void ClearAllMessages()
        {
            if (draftText != null) draftText.text = "";
            if (sendButton != null) sendButton.interactable = false;

            if (chatContentContainer == null) return;

            // Xóa toàn bộ con của chatContentContainer
            for (int i = 0; i < chatContentContainer.childCount; i++)
            {
                var child = chatContentContainer.GetChild(i).gameObject;
                child.SetActive(false); // Ẩn ngay lập tức
                Destroy(child);
            }
        }

        private void HandleStoryEnded(string storyId)
        {
            IsHandlingCurrentNode = false;
            ClearAllMessages();
        }
    }
}

using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.InputSystem;
using DanielLuong.StorySystem.Core;
using DanielLuong.StorySystem.Models;

namespace DanielLuong.StorySystem.Runtime
{
    /// <summary>
    /// Panel thông báo toàn màn hình cho các cảnh cảnh báo / tổng kết.
    /// Lắng nghe StoryManager.OnNodeStarted, kiểm tra node.UiTag == "notification".
    /// Hiện nội dung trên một panel riêng, có nút "Tiếp tục" để qua node tiếp.
    /// </summary>
    public class NotificationPanelUI : MonoBehaviour
    {
        [Header("=== UI References ===")]
        [Tooltip("Panel gốc chứa toàn bộ UI thông báo (bật/tắt khi cần)")]
        public GameObject notificationPanel;

        [Tooltip("Text tiêu đề (ví dụ: ⚠️ CẢNH BÁO)")]
        public TextMeshProUGUI titleText;

        [Tooltip("Text nội dung chính")]
        public TextMeshProUGUI contentText;

        [Tooltip("Nút Tiếp tục")]
        public Button continueButton;

        [Header("=== Settings ===")]
        [Tooltip("Tiêu đề mặc định nếu không có character_id")]
        public string defaultTitle = "⚠️ THÔNG BÁO";

        // ====== Static State ======
        /// <summary>
        /// TRUE khi NotificationPanelUI đang hiển thị nội dung.
        /// StoryPlayerUI sẽ đọc biến này để biết có nên ẩn DialogueBox không.
        /// </summary>
        public static bool IsHandlingCurrentNode { get; private set; }

        private StoryManager _storyManager;
        private LocalizationManager _localization;

        // ===================================================================
        //                        LIFECYCLE
        // ===================================================================

        private void Start()
        {
            if (notificationPanel != null) notificationPanel.SetActive(false);

            if (StorySystemController.Instance != null)
            {
                _storyManager = StorySystemController.Instance.StoryManager;
                _localization = StorySystemController.Instance.Localization;

                if (_storyManager != null)
                {
                    _storyManager.OnNodeStarted += HandleNodeStarted;
                    _storyManager.OnStoryEnded += HandleStoryEnded;
                }
            }

            if (continueButton != null)
            {
                continueButton.onClick.AddListener(OnContinueClicked);
            }
        }

        private void OnDestroy()
        {
            if (_storyManager != null)
            {
                _storyManager.OnNodeStarted -= HandleNodeStarted;
                _storyManager.OnStoryEnded -= HandleStoryEnded;
            }
        }

        // ===================================================================
        //                   XỬ LÝ NODE
        // ===================================================================

        private void HandleNodeStarted(StoryNode node)
        {
            if (node.Type == NodeType.Dialogue && node.UiTag == "notification")
            {
                IsHandlingCurrentNode = true;
                ShowNotification(node);
            }
            else
            {
                IsHandlingCurrentNode = false;

                // Ẩn panel nếu đang hiện
                if (notificationPanel != null && notificationPanel.activeSelf)
                {
                    notificationPanel.SetActive(false);
                }
            }
        }

        private void HandleStoryEnded(string storyId)
        {
            IsHandlingCurrentNode = false;
            if (notificationPanel != null)
            {
                notificationPanel.SetActive(false);
            }
        }

        private void ShowNotification(StoryNode node)
        {
            if (notificationPanel == null) return;

            notificationPanel.SetActive(true);

            // Tiêu đề: dùng character_id, nếu không có thì dùng mặc định
            if (titleText != null)
            {
                if (!string.IsNullOrEmpty(node.CharacterId) && node.CharacterId != "Narrator")
                {
                    titleText.text = GetLocalizedText(node.CharacterId);
                }
                else
                {
                    titleText.text = defaultTitle;
                }
            }

            // Nội dung
            if (contentText != null)
            {
                contentText.text = GetLocalizedText(node.TextKey);
            }
        }

        private void OnContinueClicked()
        {
            IsHandlingCurrentNode = false;

            if (notificationPanel != null) notificationPanel.SetActive(false);

            if (_storyManager != null)
            {
                // Khi bật Cảnh báo thì việc ấn vào nút xác nhận sẽ đóng hẳn story
                _storyManager.StopStory();
            }
        }

        // ===================================================================
        //                   LOCALIZATION HELPER
        // ===================================================================

        private string GetLocalizedText(string textKey)
        {
            if (string.IsNullOrEmpty(textKey)) return "...";

            if (_localization != null && _localization.HasKey(textKey))
            {
                return _localization.GetText(textKey);
            }

            return textKey;
        }
    }
}

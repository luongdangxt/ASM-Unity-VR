using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace DanielLuong.StorySystem.Runtime
{
    /// <summary>
    /// Script điều khiển giao diện tin nhắn (Bubble Chat) phiên bản cải tiến.
    /// Hỗ trợ bo góc, avatar, và timestamp.
    /// Thường được instantiate bởi PhoneChatController hoặc dùng độc lập.
    /// </summary>
    public class PhoneMessageUI : MonoBehaviour
    {
        [Header("UI Nội Dung")]
        public TextMeshProUGUI messageText;
        public TextMeshProUGUI timestampText;
        public TextMeshProUGUI senderNameText;
        public Image avatarImage;
        public Image bubbleBackground;

        [Header("Cấu Hình Layout")]
        public RectTransform bubbleRect;
        public HorizontalLayoutGroup alignmentGroup; // Dùng để đẩy tin nhắn sang trái/phải

        [Header("Màu Sắc & Style")]
        public Color senderColor = new Color(0.14f, 0.47f, 0.85f); // Zelly (Phải)
        public Color receiverColor = new Color(0.88f, 0.88f, 0.88f); // Đối diện (Trái)
        public Color textColorSender = Color.white;
        public Color textColorReceiver = Color.black;

        /// <summary>
        /// Setup nội dung cho một tin nhắn chat.
        /// </summary>
        /// <param name="senderId">ID người gửi (để phân biệt trái/phải)</param>
        /// <param name="content">Nội dung tin nhắn</param>
        /// <param name="avatar">Sprite avatar (nullable)</param>
        /// <param name="isPlayer">Nếu true, căn phải (tin nhắn đi)</param>
        public void SetupMessage(string senderId, string senderName, string content, Sprite avatar, bool isPlayer)
        {
            if (messageText != null) messageText.text = content;
            if (senderNameText != null) senderNameText.text = senderName;
            if (timestampText != null) timestampText.text = DateTime.Now.ToString("HH:mm");
            
            if (avatarImage != null)
            {
                if (avatar != null)
                {
                    avatarImage.sprite = avatar;
                    avatarImage.gameObject.SetActive(true);
                }
                else
                {
                    avatarImage.gameObject.SetActive(false);
                }
            }

            ApplyVisuals(isPlayer);
        }

        private void ApplyVisuals(bool isPlayer)
        {
            if (alignmentGroup != null)
            {
                // IsPlayer -> Phải (Right), Ngược lại -> Trái (Left)
                alignmentGroup.childAlignment = isPlayer ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                
                // Đảo thứ tự Avatar và Bubble nếu cần (Zelly thì không cần avatar bên phải tùy UI design)
                if (isPlayer)
                {
                    if (avatarImage != null) avatarImage.transform.SetAsLastSibling();
                    if (bubbleRect != null) bubbleRect.SetAsFirstSibling();
                }
                else
                {
                    if (avatarImage != null) avatarImage.transform.SetAsFirstSibling();
                    if (bubbleRect != null) bubbleRect.SetAsLastSibling();
                }
            }

            if (bubbleBackground != null)
            {
                bubbleBackground.color = isPlayer ? senderColor : receiverColor;
            }

            if (messageText != null)
            {
                messageText.color = isPlayer ? textColorSender : textColorReceiver;
            }
        }

        /// <summary>
        /// Hiệu ứng gõ (Typing) nhấp nháy 3 chấm giả lập tin nhắn đang đến.
        /// </summary>
        public IEnumerator DoTypingAnimation()
        {
            if (messageText == null) yield break;
            
            string[] frames = { ".", "..", "..." };
            int i = 0;
            while (true)
            {
                messageText.text = frames[i % frames.Length];
                i++;
                yield return new WaitForSeconds(0.4f);
            }
        }
    }
}

using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace DanielLuong.StorySystem.Runtime
{
    /// <summary>
    /// Giao diện giả lập chuyển khoản ngân hàng.
    /// Thiết kế lấy cảm hứng từ các app ngân hàng Việt Nam (Vietcombank, MB Bank).
    /// </summary>
    public class FakeBankTransferUI : MonoBehaviour
    {
        [Header("Header")]
        public Image bankLogo;
        public TextMeshProUGUI bankNameText;

        [Header("Thông Tin Người Nhận")]
        public TextMeshProUGUI recipientAccountText;
        public TextMeshProUGUI recipientNameText;

        [Header("Thông Tin Giao Dịch")]
        public TextMeshProUGUI amountText;
        public TextMeshProUGUI feeText;
        public TextMeshProUGUI messageText;

        [Header("Điều Khiển")]
        public Button confirmButton;
        public Button cancelButton;

        /// <summary>
        /// Setup thông tin chuyển khoản từ Story Event.
        /// </summary>
        public void SetupTransfer(string amount, string recipientName, string recipientAcc, string bankName, string description)
        {
            if (amountText != null) amountText.text = $"{amount} VND";
            if (recipientNameText != null) recipientNameText.text = recipientName.ToUpper();
            if (recipientAccountText != null) recipientAccountText.text = recipientAcc;
            if (bankNameText != null) bankNameText.text = bankName;
            if (messageText != null) messageText.text = description;
            
            if (feeText != null) feeText.text = "0 VND"; // Scammer thường để miễn phí phí giao dịch
        }
    }
}

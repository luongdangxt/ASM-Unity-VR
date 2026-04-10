using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace DanielLuong.StorySystem.Runtime
{
    /// <summary>
    /// Giao diện giả lập nhập mã OTP xác thực.
    /// </summary>
    public class FakeOTPInputUI : MonoBehaviour
    {
        [Header("Labels")]
        public TextMeshProUGUI titleText;
        public TextMeshProUGUI descriptionText;
        public TextMeshProUGUI timerText;

        [Header("Input Fields (6 digits)")]
        public TMP_InputField[] otpInputFields; // Mảng 6 ô nhập

        [Header("Buttons")]
        public Button verifyButton;
        public Button resendButton;

        /// <summary>
        /// Setup thông tin OTP.
        /// </summary>
        public void SetupOTP(string phoneLastDigits, string title = "Xác Thực OTP")
        {
            if (titleText != null) titleText.text = title;
            if (descriptionText != null) 
                descriptionText.text = $"Mã OTP đã được gửi về số điện thoại kết thúc bằng ****{phoneLastDigits}.";
            
            ClearInputs();
        }

        public void ClearInputs()
        {
            foreach (var field in otpInputFields)
            {
                if (field != null) field.text = "";
            }
        }
    }
}

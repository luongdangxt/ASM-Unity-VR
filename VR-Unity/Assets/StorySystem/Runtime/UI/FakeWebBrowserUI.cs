using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace DanielLuong.StorySystem.Runtime
{
    /// <summary>
    /// Giao diện giả lập Trình duyệt Web (Link lừa đảo).
    /// </summary>
    public class FakeWebBrowserUI : MonoBehaviour
    {
        [Header("Address Bar")]
        public TMP_InputField urlInputField;
        public Image lockIcon; // Xanh = an toàn, Đỏ = không an toàn

        [Header("Web Content")]
        public TextMeshProUGUI pageTitleText;
        public GameObject loginForm; // Chứa username/password giả
        public GameObject rewardContent; // Chứa thông báo trúng thưởng giả

        [Header("Controls")]
        public Button actionButton; // "Đăng nhập" hoặc "Nhận quà"
        public Button closeButton;

        public void SetupBrowser(string url, string title, bool showLogin, bool isSecure = false)
        {
            if (urlInputField != null) urlInputField.text = url;
            if (pageTitleText != null) pageTitleText.text = title;
            
            if (lockIcon != null) lockIcon.color = isSecure ? Color.green : Color.red;

            if (loginForm != null) loginForm.SetActive(showLogin);
            if (rewardContent != null) rewardContent.SetActive(!showLogin);

            if (actionButton != null)
            {
                var btnText = actionButton.GetComponentInChildren<TextMeshProUGUI>();
                if (btnText != null) btnText.text = showLogin ? "ĐĂNG NHẬP" : "NHẬN THƯỞNG NGAY";
            }
        }
    }
}

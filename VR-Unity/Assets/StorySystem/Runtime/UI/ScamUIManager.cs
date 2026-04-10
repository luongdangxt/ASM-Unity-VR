using UnityEngine;
using System;
using DanielLuong.StorySystem.Core;

namespace DanielLuong.StorySystem.Runtime
{
    /// <summary>
    /// Quản lý trung tâm cho các màn hình giả lập lừa đảo.
    /// Lắng nghe sự kiện từ StoryManager và bật UI tương ứng.
    /// </summary>
    public class ScamUIManager : MonoBehaviour
    {
        [Header("UI Panels")]
        public FakeBankTransferUI bankUI;
        public FakeOTPInputUI otpUI;
        public FakeCameraUI cameraUI;
        public FakeWebBrowserUI browserUI;

        private StoryManager _storyManager;

        private void Start()
        {
            // Ẩn tất cả lúc bắt đầu
            if (bankUI != null) bankUI.gameObject.SetActive(false);
            if (otpUI != null) otpUI.gameObject.SetActive(false);
            if (cameraUI != null) cameraUI.gameObject.SetActive(false);
            if (browserUI != null) browserUI.gameObject.SetActive(false);

            if (StorySystemController.Instance != null)
            {
                _storyManager = StorySystemController.Instance.StoryManager;
                if (_storyManager != null)
                {
                    _storyManager.OnStoryEvent += HandleStoryEvent;
                }
            }
        }

        private void OnDestroy()
        {
            if (_storyManager != null)
            {
                _storyManager.OnStoryEvent -= HandleStoryEvent;
            }
        }

        private void HandleStoryEvent(string eventName, string[] parameters)
        {
            switch (eventName)
            {
                case "ShowBankTransfer":
                    if (bankUI != null)
                    {
                        bankUI.gameObject.SetActive(true);
                        // Params: [amount, name, account, bank, description]
                        string amount = parameters.Length > 0 ? parameters[0] : "0";
                        string name = parameters.Length > 1 ? parameters[1] : "UNKNOWN";
                        string acc = parameters.Length > 2 ? parameters[2] : "000000";
                        string bank = parameters.Length > 3 ? parameters[3] : "NGAN HANG";
                        string desc = parameters.Length > 4 ? parameters[4] : "Chuyen khoan";
                        bankUI.SetupTransfer(amount, name, acc, bank, desc);
                    }
                    break;

                case "ShowOTP":
                    if (otpUI != null)
                    {
                        otpUI.gameObject.SetActive(true);
                        string lastDigits = parameters.Length > 0 ? parameters[0] : "1234";
                        otpUI.SetupOTP(lastDigits);
                    }
                    break;

                case "ShowCameraCCCD":
                    if (cameraUI != null)
                    {
                        cameraUI.gameObject.SetActive(true);
                        cameraUI.SetMode(FakeCameraUI.FrameType.CCCD);
                    }
                    break;

                case "ShowCameraFace":
                    if (cameraUI != null)
                    {
                        cameraUI.gameObject.SetActive(true);
                        cameraUI.SetMode(FakeCameraUI.FrameType.Face);
                    }
                    break;

                case "ShowFakeBrowser":
                    if (browserUI != null)
                    {
                        browserUI.gameObject.SetActive(true);
                        string url = parameters.Length > 0 ? parameters[0] : "http://scam-link.com";
                        string title = parameters.Length > 1 ? parameters[1] : "Trang Web";
                        bool showLogin = parameters.Length > 2 && parameters[2].ToLower() == "true";
                        browserUI.SetupBrowser(url, title, showLogin);
                    }
                    break;

                case "CloseScamUI":
                    CloseAllPanels();
                    break;
            }
        }

        public void CloseAllPanels()
        {
            if (bankUI != null) bankUI.gameObject.SetActive(false);
            if (otpUI != null) otpUI.gameObject.SetActive(false);
            if (cameraUI != null) cameraUI.gameObject.SetActive(false);
            if (browserUI != null) browserUI.gameObject.SetActive(false);
        }
    }
}

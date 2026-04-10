using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace DanielLuong.StorySystem.Runtime
{
    /// <summary>
    /// Giao diện giả lập Camera chụp CCCD / Xác thực khuôn mặt.
    /// </summary>
    public class FakeCameraUI : MonoBehaviour
    {
        public enum FrameType { CCCD, Face }

        [Header("Overlay Frames")]
        public GameObject cccdFrame;
        public GameObject faceFrame;

        [Header("UI Nội Dung")]
        public TextMeshProUGUI instructionText;
        public Image flashOverlay; // Dùng để làm hiệu ứng nháy trắng khi chụp

        [Header("Buttons")]
        public Button captureButton;
        public Button flipCameraButton;

        public void SetMode(FrameType type)
        {
            if (cccdFrame != null) cccdFrame.SetActive(type == FrameType.CCCD);
            if (faceFrame != null) faceFrame.SetActive(type == FrameType.Face);

            if (instructionText != null)
            {
                instructionText.text = type == FrameType.CCCD 
                    ? "Vui lòng đặt mặt trước CCCD vào khung hình" 
                    : "Giữ khuôn mặt trong khung tròn và nhìn thẳng";
            }
        }
    }
}

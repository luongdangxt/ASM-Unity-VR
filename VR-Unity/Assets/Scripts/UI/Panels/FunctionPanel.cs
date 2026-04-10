using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace AppUI
{
    /// <summary>
    /// Panel Tab 1: Chức năng
    /// 
    /// Hiển thị các chức năng chính của ứng dụng:
    /// 1. Mô phỏng phòng chống lừa đảo
    /// 2. Nhận diện lừa đảo trực tiếp
    /// 3. Nhận diện lừa đảo qua phân tích web
    /// 4. Nhận diện lừa đảo qua cuộc gọi
    /// 
    /// Cấu trúc UI:
    /// Panel_Function
    /// ├── Header (TextMeshProUGUI) — "Chức năng"
    /// ├── ModeStatus (TextMeshProUGUI) — Hiển thị chế độ auto-context hiện tại
    /// ├── FunctionList (VerticalLayoutGroup)
    /// │   ├── Btn_Simulation
    /// │   ├── Btn_DirectDetection
    /// │   ├── Btn_WebAnalysis
    /// │   └── Btn_CallDetection
    /// └── AutoModeToggle — Bật/tắt auto-context detection
    /// </summary>
    public class FunctionPanel : MonoBehaviour
    {
        [Header("Tham chiếu tới MainUIController")]
        [SerializeField] private MainUIController mainUIController;

        [Header("Function Buttons")]
        [Tooltip("Nút: Mô phỏng phòng chống lừa đảo")]
        [SerializeField] private Button btnSimulation;

        [Tooltip("Nút: Nhận diện lừa đảo trực tiếp")]
        [SerializeField] private Button btnDirectDetection;

        [Tooltip("Nút: Nhận diện lừa đảo qua phân tích web")]
        [SerializeField] private Button btnWebAnalysis;

        [Tooltip("Nút: Nhận diện lừa đảo qua cuộc gọi")]
        [SerializeField] private Button btnCallDetection;

        [Header("Mode Display")]
        [Tooltip("Text hiển thị chế độ hiện tại")]
        [SerializeField] private TextMeshProUGUI currentModeStatusText;

        [Tooltip("Toggle bật/tắt auto-context detection")]
        [SerializeField] private Toggle autoModeToggle;

        [Header("Visual Feedback")]
        [Tooltip("Màu nút khi chế độ đang active")]
        [SerializeField] private Color activeModeColor = new Color(0.2f, 0.7f, 0.4f, 1f);

        [Tooltip("Màu nút mặc định")]
        [SerializeField] private Color defaultButtonColor = new Color(0.2f, 0.2f, 0.3f, 0.9f);

        [Tooltip("Text hiển thị trạng thái recording")]
        [SerializeField] private TextMeshProUGUI recordingStatusText;

        /// <summary>
        /// Auto-context detection có đang bật không
        /// </summary>
        public bool IsAutoModeEnabled { get; private set; } = true;

        private void Start()
        {
            // Đăng ký click events cho các nút chức năng
            if (btnSimulation != null)
                btnSimulation.onClick.AddListener(() => OnFunctionSelected(MainUIController.DetectionMode.SimulationMode));

            if (btnDirectDetection != null)
                btnDirectDetection.onClick.AddListener(() => OnFunctionSelected(MainUIController.DetectionMode.DirectDetection));

            if (btnWebAnalysis != null)
                btnWebAnalysis.onClick.AddListener(() => OnFunctionSelected(MainUIController.DetectionMode.WebAnalysis));

            if (btnCallDetection != null)
                btnCallDetection.onClick.AddListener(() => OnFunctionSelected(MainUIController.DetectionMode.CallDetection));

            // Auto mode toggle
            if (autoModeToggle != null)
            {
                autoModeToggle.isOn = IsAutoModeEnabled;
                autoModeToggle.onValueChanged.AddListener(OnAutoModeToggled);
            }

            UpdateModeDisplay();
            UpdateRecordingDisplay(false);
        }

        /// <summary>
        /// Được gọi khi user chọn một chức năng (thủ công)
        /// </summary>
        private void OnFunctionSelected(MainUIController.DetectionMode mode)
        {
            if (mainUIController != null)
            {
                // Chuyển chế độ thủ công (isAutoSwitch = false)
                mainUIController.SetDetectionMode(mode, isAutoSwitch: false);
                UpdateModeDisplay();
            }

            Debug.Log($"[FunctionPanel] User chọn chế độ: {mode}");
        }

        /// <summary>
        /// Được gọi khi user toggle auto-context detection
        /// </summary>
        private void OnAutoModeToggled(bool isOn)
        {
            IsAutoModeEnabled = isOn;
            Debug.Log($"[FunctionPanel] Auto-context detection: {(isOn ? "BẬT" : "TẮT")}");
        }

        /// <summary>
        /// Cập nhật hiển thị chế độ hiện tại
        /// </summary>
        public void UpdateModeDisplay()
        {
            if (currentModeStatusText != null && mainUIController != null)
            {
                var modeName = mainUIController.GetModeName(mainUIController.CurrentMode);
                currentModeStatusText.text = $"Chế độ hiện tại: {modeName}";
            }

            UpdateButtonHighlights();
        }

        /// <summary>
        /// Highlight nút chức năng đang active
        /// </summary>
        private void UpdateButtonHighlights()
        {
            if (mainUIController == null) return;

            var currentMode = mainUIController.CurrentMode;

            SetButtonColor(btnSimulation, currentMode == MainUIController.DetectionMode.SimulationMode);
            SetButtonColor(btnDirectDetection, currentMode == MainUIController.DetectionMode.DirectDetection);
            SetButtonColor(btnWebAnalysis, currentMode == MainUIController.DetectionMode.WebAnalysis);
            SetButtonColor(btnCallDetection, currentMode == MainUIController.DetectionMode.CallDetection);
        }

        /// <summary>
        /// Đổi màu nền của button
        /// </summary>
        private void SetButtonColor(Button btn, bool isActive)
        {
            if (btn == null) return;

            var image = btn.GetComponent<Image>();
            if (image != null)
            {
                image.color = isActive ? activeModeColor : defaultButtonColor;
            }
        }

        /// <summary>
        /// API cho hand gesture tay phải — chọn chức năng theo số ngón tay.
        /// 1 ngón → Mô phỏng
        /// 2 ngón → Nhận diện trực tiếp
        /// 3 ngón → Phân tích web
        /// 4 ngón → Cuộc gọi
        /// </summary>
        public void SelectFunctionByIndex(int index)
        {
            switch (index)
            {
                case 1:
                    OnFunctionSelected(MainUIController.DetectionMode.SimulationMode);
                    break;
                case 2:
                    OnFunctionSelected(MainUIController.DetectionMode.DirectDetection);
                    break;
                case 3:
                    OnFunctionSelected(MainUIController.DetectionMode.WebAnalysis);
                    break;
                case 4:
                    OnFunctionSelected(MainUIController.DetectionMode.CallDetection);
                    break;
            }
        }

        /// <summary>
        /// Cập nhật trạng thái recording indicator
        /// Được gọi từ MainUIController khi VoiceAI bật/tắt recording
        /// </summary>
        public void SetRecordingState(bool isRecording)
        {
            UpdateRecordingDisplay(isRecording);
        }

        private void UpdateRecordingDisplay(bool isRecording)
        {
            if (recordingStatusText != null)
            {
                // KHÔNG dùng emoji Unicode vì TMP SubMeshUI bị lỗi
                // Dùng TMP rich text tags thay thế
                recordingStatusText.text = isRecording ? "<color=#FF4444>[REC]</color> Dang thu am" : "";
                recordingStatusText.alpha = isRecording ? 1f : 0f;

                // Đảm bảo GameObject luôn active để không bị lỗi TMP
                if (!recordingStatusText.gameObject.activeSelf)
                    recordingStatusText.gameObject.SetActive(true);
            }
        }
    }
}

using UnityEngine;
using TMPro;
using VoiceAI;
using ScamDetection;
using WifiComm;

namespace AppUI
{
    /// <summary>
    /// Controller chính điều phối toàn bộ UI của ứng dụng.
    /// 
    /// Chịu trách nhiệm:
    /// - Quản lý status bar (hiển thị chế độ nhận diện hiện tại)
    /// - Nhận thông báo khi chế độ tự động thay đổi
    /// - Hiển thị notification khi chuyển chế độ
    /// - Kết nối TabManager với các hệ thống khác
    /// 
    /// Gắn vào root Canvas hoặc Manager GameObject.
    /// </summary>
    public class MainUIController : MonoBehaviour
    {
        [Header("Tab System")]
        [Tooltip("Tham chiếu tới TabManager")]
        [SerializeField] private TabManager tabManager;

        [Header("Panel References")]
        [Tooltip("Tham chiếu tới FunctionPanel (Tab 1)")]
        [SerializeField] private FunctionPanel functionPanel;

        [Tooltip("Tham chiếu tới InfoPanel (Tab 2)")]
        [SerializeField] private InfoPanel infoPanel;

        [Tooltip("Tham chiếu tới ScamDetectionUI (Tab 3 - Kết quả)")]
        [SerializeField] private ScamDetectionUI scamDetectionUI;

        [Tooltip("Tham chiếu tới SettingsPanel (Tab 4)")]
        [SerializeField] private SettingsPanel settingsPanel;

        [Header("Status Bar")]
        [Tooltip("Text hiển thị chế độ nhận diện hiện tại")]
        [SerializeField] private TextMeshProUGUI currentModeText;

        [Tooltip("Text hiển thị trạng thái kết nối/hệ thống")]
        [SerializeField] private TextMeshProUGUI statusText;

        [Header("Notification")]
        [Tooltip("Panel notification popup khi chuyển chế độ")]
        [SerializeField] private GameObject notificationPanel;

        [Tooltip("Text nội dung notification")]
        [SerializeField] private TextMeshProUGUI notificationText;

        [Tooltip("Thời gian hiển thị notification (giây)")]
        [SerializeField] private float notificationDuration = 3f;

        [Header("Voice AI")]
        [Tooltip("Tham chiếu tới VoiceAIManager")]
        [SerializeField] private VoiceAIManager voiceManager;

        /// <summary>
        /// Enum các chế độ nhận diện của ứng dụng
        /// (tương ứng với bảng auto-context detection trong Function.md)
        /// </summary>
        public enum DetectionMode
        {
            DirectDetection,    // Nhận diện lừa đảo trực tiếp (mặc định)
            CallDetection,      // Nhận diện lừa đảo qua cuộc gọi
            WebAnalysis,        // Nhận diện lừa đảo qua phân tích web
            SimulationMode      // Mô phỏng phòng chống lừa đảo (training)
        }

        /// <summary>
        /// Chế độ nhận diện hiện tại
        /// </summary>
        public DetectionMode CurrentMode { get; private set; } = DetectionMode.DirectDetection;

        /// <summary>
        /// True nếu VoiceAI đang thu âm
        /// </summary>
        public bool IsVoiceRecording => voiceManager != null && voiceManager.IsRecording;

        private Coroutine hideNotificationCoroutine;
        private bool _subscribedVoiceEvents = false;

        [System.Serializable]
        private class NavPayload { public string mode; }

        private void Start()
        {
            // Listen tab changed event
            if (tabManager != null)
            {
                tabManager.OnTabChanged.AddListener(OnTabChanged);
            }

            // Ẩn notification ban đầu
            if (notificationPanel != null)
                notificationPanel.SetActive(false);

            // Kết nối VoiceAI events
            SubscribeVoiceEvents();

            // Set mode mặc định
            UpdateModeDisplay();

            // ═══ Hiển thị trạng thái ban đầu trên StatusText ═══
            // Dùng Invoke delay 0.1s để đảm bảo chạy SAU tất cả Start() của các script khác
            Invoke(nameof(UpdateInitialStatus), 0.1f);

            // Lắng nghe lệnh điều hướng từ Android
            if (WifiCommClient.Instance != null)
                WifiCommClient.Instance.OnDataReceived += HandleNavigateMode;
        }

        private void LateUpdate()
        {
            // ═══ BẢO VỆ: Đảm bảo statusText luôn active ═══
            // Một số script khác có thể disable nó, ta cần bật lại
            if (statusText != null && !statusText.gameObject.activeInHierarchy)
            {
                EnsureActive(statusText.gameObject);
            }
        }

        private void OnDestroy()
        {
            if (tabManager != null)
            {
                tabManager.OnTabChanged.RemoveListener(OnTabChanged);
            }
            UnsubscribeVoiceEvents();
            if (WifiCommClient.Instance != null)
                WifiCommClient.Instance.OnDataReceived -= HandleNavigateMode;
        }

        /// <summary>
        /// Xử lý khi tab thay đổi
        /// </summary>
        private void OnTabChanged(int tabIndex)
        {
            // Có thể thêm logic đặc biệt khi chuyển tab
            // Ví dụ: refresh dữ liệu khi vào tab Kết quả
            Debug.Log($"[MainUIController] Tab changed to: {tabIndex}");
        }

        /// <summary>
        /// Hiển thị trạng thái ban đầu phù hợp trên StatusText.
        /// Được gọi 1 lần trong Start() để người dùng thấy ngay trạng thái hiện tại.
        /// </summary>
        private void UpdateInitialStatus()
        {
            // Cảnh báo nếu các text field chưa được gán trong Inspector
            if (statusText == null)
            {
                Debug.LogWarning("[MainUIController] statusText chua duoc gan trong Inspector! StatusText se khong hien thi.");
            }
            if (currentModeText == null)
            {
                Debug.LogWarning("[MainUIController] currentModeText chua duoc gan trong Inspector!");
            }

            // Đảm bảo StatusText hiển thị được (màu sáng, font size đủ lớn)
            EnsureStatusTextVisible();

            // ═══ QUAN TRỌNG: Bật recording tự động cho mode hiện tại ═══
            // SetDetectionMode() có guard "if (newMode == CurrentMode) return"
            // nên khi app khởi động với mode mặc định, HandleAutoRecording không được gọi.
            // Ta phải gọi trực tiếp ở đây.
            HandleAutoRecording(CurrentMode);
        }

        #region Detection Mode Management

        /// <summary>
        /// Chuyển chế độ nhận diện (có thể được gọi tự động hoặc thủ công)
        /// </summary>
        /// <param name="newMode">Chế độ mới</param>
        /// <param name="isAutoSwitch">True nếu là chuyển tự động (sẽ hiện notification)</param>
        public void SetDetectionMode(DetectionMode newMode, bool isAutoSwitch = false)
        {
            if (newMode == CurrentMode) return;

            DetectionMode oldMode = CurrentMode;
            CurrentMode = newMode;

            UpdateModeDisplay();

            // ═══ AUTO RECORDING: bật/tắt mic theo chế độ ═══
            HandleAutoRecording(newMode);

            if (isAutoSwitch)
            {
                ShowModeChangeNotification(oldMode, newMode);
            }

            Debug.Log($"[MainUIController] Chế độ nhận diện: {GetModeName(oldMode)} → {GetModeName(newMode)} " +
                      $"({(isAutoSwitch ? "tự động" : "thủ công")})");
        }

        /// <summary>
        /// Cập nhật text hiển thị chế độ hiện tại trên status bar
        /// </summary>
        private void UpdateModeDisplay()
        {
            if (currentModeText != null)
            {
                EnsureActive(currentModeText.gameObject);
                currentModeText.text = $"Chế độ: {GetModeName(CurrentMode)}";
            }
        }

        /// <summary>
        /// Hiển thị notification khi tự động chuyển chế độ
        /// (theo yêu cầu trong Function.md section 2.1)
        /// </summary>
        private void ShowModeChangeNotification(DetectionMode oldMode, DetectionMode newMode)
        {
            if (notificationPanel == null || notificationText == null) return;

            notificationText.text = $"Đã chuyển sang chế độ:\n{GetModeName(newMode)}";
            notificationPanel.SetActive(true);

            // Tự động ẩn sau N giây
            if (hideNotificationCoroutine != null)
                StopCoroutine(hideNotificationCoroutine);

            hideNotificationCoroutine = StartCoroutine(HideNotificationAfterDelay());
        }

        private System.Collections.IEnumerator HideNotificationAfterDelay()
        {
            yield return new WaitForSeconds(notificationDuration);
            if (notificationPanel != null)
                notificationPanel.SetActive(false);
        }

        /// <summary>
        /// Lấy tên hiển thị của chế độ (tiếng Việt)
        /// </summary>
        public string GetModeName(DetectionMode mode)
        {
            switch (mode)
            {
                case DetectionMode.DirectDetection:
                    return "Nhận diện trực tiếp";
                case DetectionMode.CallDetection:
                    return "Phân tích cuộc gọi";
                case DetectionMode.WebAnalysis:
                    return "Phân tích web";
                case DetectionMode.SimulationMode:
                    return "Mô phỏng (Học)";
                default:
                    return "Không xác định";
            }
        }

        /// <summary>
        /// Xử lý lệnh NAVIGATE_MODE từ Android: chuyển chế độ tương ứng trên kính.
        /// </summary>
        private void HandleNavigateMode(CommMessage message)
        {
            if (message.Type != MessageType.JSON) return;
            if (message.GetMeta("action") != "NAVIGATE_MODE") return;

            try
            {
                NavPayload payload = JsonUtility.FromJson<NavPayload>(message.DataAsString);
                if (payload == null || string.IsNullOrEmpty(payload.mode)) return;

                DetectionMode newMode;
                switch (payload.mode)
                {
                    case "DirectDetection": newMode = DetectionMode.DirectDetection; break;
                    case "WebAnalysis":     newMode = DetectionMode.WebAnalysis;     break;
                    case "SimulationMode":  newMode = DetectionMode.SimulationMode;  break;
                    default:
                        Debug.LogWarning("[MainUIController] Unknown NAVIGATE_MODE: " + payload.mode);
                        return;
                }
                SetDetectionMode(newMode, isAutoSwitch: true);
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[MainUIController] NAVIGATE_MODE parse error: " + ex.Message);
            }
        }

        #endregion

        #region Status Bar

        /// <summary>
        /// Cập nhật text trạng thái hệ thống.
        /// CHÚ Ý: Không dùng emoji Unicode vì font LiberationSans SDF không hỗ trợ,
        /// sẽ gây lỗi TMP SubMeshUI bị destroy và text biến mất.
        /// Dùng TMP rich text tags để tạo hiệu ứng màu sắc thay thế.
        /// </summary>
        public void SetStatus(string status)
        {
            if (statusText != null)
            {
                // Đảm bảo StatusText và các parent đều được bật
                EnsureActive(statusText.gameObject);

                statusText.text = status;

                Debug.Log($"[MainUIController] StatusText = \"{status}\"");
            }
        }

        /// <summary>
        /// Đảm bảo StatusText có visual properties đúng để hiển thị.
        /// Gọi 1 lần khi Start.
        /// </summary>
        private void EnsureStatusTextVisible()
        {
            if (statusText == null) return;

            // Đảm bảo màu trắng sáng để thấy rõ trên nền tối
            statusText.color = Color.white;

            // Font size tối thiểu 14
            if (statusText.fontSize < 14f)
                statusText.fontSize = 14f;

            // Đảm bảo overflow = Overflow (không cắt text)
            statusText.overflowMode = TMPro.TextOverflowModes.Overflow;

            // Đảm bảo rich text bật (cho color tags)
            statusText.richText = true;

            // Bật GameObject
            EnsureActive(statusText.gameObject);
        }

        /// <summary>
        /// Đảm bảo một GameObject và tất cả parent của nó đều active.
        /// </summary>
        private void EnsureActive(GameObject go)
        {
            if (go == null) return;

            if (!go.activeSelf)
                go.SetActive(true);

            Transform parent = go.transform.parent;
            while (parent != null && !parent.gameObject.activeSelf)
            {
                parent.gameObject.SetActive(true);
                parent = parent.parent;
            }
        }

        // ═══ Format helpers: dùng TMP rich text, KHÔNG dùng emoji Unicode ═══

        private string FormatRecording(string modeName)
        {
            return $"<color=#FF4444>[REC]</color> Dang ghi am - {modeName}";
        }

        private string FormatRecordingWait(string modeName)
        {
            return $"<color=#FF4444>[REC]</color> Dang ghi am - cho giong noi ({modeName})";
        }

        private string FormatSpeechDetected(string modeName)
        {
            return $"<color=#44FF44>[MIC]</color> Dang phat hien giong noi - {modeName}";
        }

        private string FormatStopped(string modeName)
        {
            return $"<color=#AAAAAA>[STOP]</color> Dung ghi am - {modeName}";
        }

        private string FormatReady(string modeName)
        {
            return $"<color=#44AAFF>[READY]</color> San sang - {modeName}";
        }

        private string FormatWarning(string message)
        {
            return $"<color=#FFAA00>[!]</color> {message}";
        }

        private string FormatSimulation()
        {
            return "<color=#AAAAFF>[SIM]</color> Che do mo phong - khong ghi am";
        }

        private string FormatSuccess(string message)
        {
            return $"<color=#44FF44>[OK]</color> {message}";
        }

        private string FormatSpeaker(string roleText, float score)
        {
            return $"{roleText} (diem: {score:F2})";
        }

        #endregion

        #region Voice AI Integration

        /// <summary>
        /// Bật/tắt recording tự động theo chế độ detection
        /// </summary>
        private void HandleAutoRecording(DetectionMode mode)
        {
            if (voiceManager == null)
            {
                SetStatus(FormatWarning("VoiceAI chua ket noi"));
                return;
            }

            // Simulation mode → dừng recording
            if (mode == DetectionMode.SimulationMode)
            {
                if (voiceManager.IsRecording)
                {
                    voiceManager.StopRecording();
                }
                SetStatus(FormatSimulation());
                if (functionPanel != null)
                    functionPanel.SetRecordingState(false);
                return;
            }

            // Các mode detection → tự động bật recording
            if (!voiceManager.IsRecording)
            {
                voiceManager.StartRecording();
            }

            SetStatus(FormatRecording(GetModeName(mode)));
            if (functionPanel != null)
                functionPanel.SetRecordingState(true);
        }

        private void SubscribeVoiceEvents()
        {
            if (_subscribedVoiceEvents || voiceManager == null) return;

            voiceManager.OnRecordingStarted += OnVoiceRecordingStarted;
            voiceManager.OnRecordingStopped += OnVoiceRecordingStopped;
            voiceManager.OnSpeechStateChanged += OnVoiceSpeechStateChanged;
            voiceManager.OnSpeakerIdentified += OnVoiceSpeakerIdentified;
            voiceManager.OnAudioPacketReady += OnVoiceAudioPacketReady;
            voiceManager.OnOwnerEnrolled += OnVoiceOwnerEnrolled;

            _subscribedVoiceEvents = true;
        }

        private void UnsubscribeVoiceEvents()
        {
            if (!_subscribedVoiceEvents || voiceManager == null) return;

            voiceManager.OnRecordingStarted -= OnVoiceRecordingStarted;
            voiceManager.OnRecordingStopped -= OnVoiceRecordingStopped;
            voiceManager.OnSpeechStateChanged -= OnVoiceSpeechStateChanged;
            voiceManager.OnSpeakerIdentified -= OnVoiceSpeakerIdentified;
            voiceManager.OnAudioPacketReady -= OnVoiceAudioPacketReady;
            voiceManager.OnOwnerEnrolled -= OnVoiceOwnerEnrolled;

            _subscribedVoiceEvents = false;
        }

        private void OnVoiceRecordingStarted()
        {
            SetStatus(FormatRecording(GetModeName(CurrentMode)));
            if (functionPanel != null)
                functionPanel.SetRecordingState(true);
        }

        private void OnVoiceRecordingStopped()
        {
            SetStatus(FormatStopped(GetModeName(CurrentMode)));
            if (functionPanel != null)
                functionPanel.SetRecordingState(false);
        }

        private void OnVoiceSpeechStateChanged(bool isSpeaking)
        {
            if (isSpeaking)
                SetStatus(FormatSpeechDetected(GetModeName(CurrentMode)));
            else if (voiceManager != null && voiceManager.IsRecording)
                SetStatus(FormatRecordingWait(GetModeName(CurrentMode)));
        }

        private void OnVoiceSpeakerIdentified(SpeakerRole role, float score)
        {
            string roleText = role == SpeakerRole.USER
                ? "<color=#44FF44>[CHU NHAN]</color>"
                : "<color=#FF4444>[NGUOI LA]</color>";
            SetStatus(FormatSpeaker(roleText, score));

            // Cập nhật InfoPanel
            if (infoPanel != null)
                infoPanel.UpdateVerificationResult(role, score);
        }

        private void OnVoiceAudioPacketReady(AudioPacket packet)
        {
            // Forward xuống ScamDetectionUI để ghi hội thoại
            if (scamDetectionUI != null)
            {
                scamDetectionUI.AddConversationEntry(packet.Role, packet.DurationSeconds, packet.VerificationScore);
            }
        }

        private void OnVoiceOwnerEnrolled()
        {
            SetStatus(FormatSuccess("Da dang ky giong noi thanh cong"));
            // Refresh InfoPanel
            if (infoPanel != null)
                infoPanel.RefreshVoiceProfileInfo();
        }

        /// <summary>
        /// Truy cập VoiceAIManager (cho các panel con sử dụng)
        /// </summary>
        public VoiceAIManager VoiceManager => voiceManager;

        #endregion

        #region Public API for Hand Gesture System

        /// <summary>
        /// Chuyển tab từ hand gesture (tay trái).
        /// Được gọi từ HandPoseController khi nhận diện được gesture.
        /// 
        /// Mapping theo Function.md section 3.1:
        /// - 1 ngón → tab 0 (Chức năng)
        /// - 2 ngón → tab 1 (Thông tin)
        /// - 3 ngón → tab 2 (Kết quả)
        /// - 4 ngón → tab 3 (Cài đặt)
        /// </summary>
        /// <param name="fingerCount">Số ngón tay giơ lên (1-4)</param>
        public void HandleLeftHandGesture(int fingerCount)
        {
            if (tabManager == null) return;

            // Finger count 1-4 maps to tab index 0-3
            int tabIndex = fingerCount - 1;
            tabManager.SwitchToTab(tabIndex);
        }

        /// <summary>
        /// Xử lý gesture tay phải (lựa chọn trong tab).
        /// Được gọi từ HandPoseController.
        /// 
        /// Mapping theo Function.md section 3.2:
        /// - 1 ngón → lựa chọn 1
        /// - 2 ngón → lựa chọn 2
        /// - 3 ngón → lựa chọn 3
        /// - 4 ngón → lựa chọn 4
        /// </summary>
        /// <param name="fingerCount">Số ngón tay giơ lên (1-4)</param>
        public void HandleRightHandGesture(int fingerCount)
        {
            if (tabManager == null) return;

            int currentTab = tabManager.CurrentTabIndex;
            string tabName = tabManager.GetCurrentTabName();

            Debug.Log($"[MainUIController] Tay phải: lựa chọn {fingerCount} trong tab {tabName}");

            // Delegate tới panel đang active
            switch (currentTab)
            {
                case 0: // Tab Chức năng
                    if (functionPanel != null)
                        functionPanel.SelectFunctionByIndex(fingerCount);
                    break;

                case 1: // Tab Thông tin
                    // InfoPanel hiện chưa có lựa chọn bằng ngón tay
                    // Có thể mở rộng sau (ví dụ: 1=Ghi lại mẫu, 2=Xóa profile)
                    HandleInfoPanelSelection(fingerCount);
                    break;

                case 2: // Tab Kết quả
                    // ResultsPanel - scroll / xem chi tiết message
                    HandleResultsPanelSelection(fingerCount);
                    break;

                case 3: // Tab Cài đặt
                    // SettingsPanel - toggle các cài đặt
                    HandleSettingsPanelSelection(fingerCount);
                    break;

                default:
                    Debug.LogWarning($"[MainUIController] Tab {currentTab} chưa có xử lý gesture tay phải");
                    break;
            }
        }

        /// <summary>
        /// Xử lý gesture tay phải cho Tab Thông tin.
        /// 1 ngón = Tạo profile mới (thay thế profile cũ nếu có)
        /// 2 ngón = Thêm mẫu giọng nói vào profile hiện có
        /// 3 ngón = Xóa profile giọng nói
        /// </summary>
        private void HandleInfoPanelSelection(int fingerCount)
        {
            if (infoPanel == null)
            {
                Debug.LogWarning("[MainUIController] InfoPanel chưa được gán!");
                return;
            }

            switch (fingerCount)
            {
                case 1:
                    Debug.Log("[MainUIController] Info Panel: 1 ngón → Tạo profile mới");
                    infoPanel.OnAddProfileClicked();
                    break;

                case 2:
                    Debug.Log("[MainUIController] Info Panel: 2 ngón → Thêm mẫu giọng nói");
                    infoPanel.OnAddSampleClicked();
                    break;

                case 3:
                    Debug.Log("[MainUIController] Info Panel: 3 ngón → Xóa profile");
                    infoPanel.OnDeleteProfileClicked();
                    break;

                default:
                    Debug.Log($"[MainUIController] Info Panel: lựa chọn {fingerCount} — chưa có xử lý");
                    break;
            }
        }

        /// <summary>
        /// Xử lý gesture tay phải cho Tab Kết quả.
        /// 1 = Xem chi tiết message được chọn
        /// 2 = Cuộn lên
        /// 3 = Cuộn xuống
        /// 4 = Quay lại danh sách
        /// </summary>
        private void HandleResultsPanelSelection(int fingerCount)
        {
            Debug.Log($"[MainUIController] Results Panel: lựa chọn {fingerCount}");
        }

        /// <summary>
        /// Xử lý gesture tay phải cho Tab Cài đặt.
        /// Toggle các cài đặt theo thứ tự hiển thị.
        /// </summary>
        private void HandleSettingsPanelSelection(int fingerCount)
        {
            Debug.Log($"[MainUIController] Settings Panel: lựa chọn {fingerCount}");
            // Có thể toggle setting tương ứng: 1=AutoMode, 2=Haptic, 3=Sound, 4=Reset
        }

        #endregion

#if UNITY_EDITOR
        [ContextMenu("Test: Set Direct Detection")]
        private void TestDirectMode() => SetDetectionMode(DetectionMode.DirectDetection, true);

        [ContextMenu("Test: Set Call Detection")]
        private void TestCallMode() => SetDetectionMode(DetectionMode.CallDetection, true);

        [ContextMenu("Test: Set Web Analysis")]
        private void TestWebMode() => SetDetectionMode(DetectionMode.WebAnalysis, true);

        [ContextMenu("Test: Set Simulation")]
        private void TestSimMode() => SetDetectionMode(DetectionMode.SimulationMode, true);
#endif
    }
}

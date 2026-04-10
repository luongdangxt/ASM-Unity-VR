using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using VoiceAI;

namespace AppUI
{
    /// <summary>
    /// Panel Tab 2: Thông tin
    /// 
    /// Hiển thị thông tin và trạng thái mẫu giọng nói của user.
    /// 
    /// Cấu trúc UI:
    /// Panel_Info
    /// ├── Header (TextMeshProUGUI) — "Thông tin giọng nói"
    /// ├── VoiceProfileSection
    /// │   ├── ProfileStatus (TextMeshProUGUI) — "Đã đăng ký: 5/5 mẫu"
    /// │   ├── ConfidenceLevel (Slider + Text) — Độ tin cậy nhận dạng
    /// │   └── LastUpdated (TextMeshProUGUI) — Lần cập nhật cuối
    /// ├── VoiceQualitySection  
    /// │   ├── QualityIndicator (Image) — Icon chất lượng
    /// │   └── QualityText (TextMeshProUGUI) — "Tốt / Trung bình / Kém"
    /// └── ActionButtons
    ///     ├── Btn_AddProfile — Tạo profile mới
    ///     ├── Btn_AddSample — Thêm mẫu vào profile hiện có
    ///     └── Btn_DeleteProfile — Xóa profile
    /// </summary>
    public class InfoPanel : MonoBehaviour
    {
        /// <summary>
        /// Loại thông báo hiển thị trên InfoPanel
        /// </summary>
        public enum NotificationType
        {
            Info,       // Thông tin chung (trắng/xanh nhạt)
            Success,    // Thành công (xanh lá)
            Warning,    // Cảnh báo (vàng)
            Error       // Lỗi (đỏ)
        }
        [Header("Voice Profile Info")]
        [Tooltip("Text hiển thị trạng thái đăng ký giọng nói")]
        [SerializeField] private TextMeshProUGUI profileStatusText;

        [Tooltip("Text hiển thị số mẫu đã đăng ký")]
        [SerializeField] private TextMeshProUGUI sampleCountText;

        [Tooltip("Slider hiển thị độ tin cậy")]
        [SerializeField] private Slider confidenceSlider;

        [Tooltip("Text hiển thị % độ tin cậy")]
        [SerializeField] private TextMeshProUGUI confidenceText;

        [Tooltip("Text hiển thị thời gian cập nhật cuối")]
        [SerializeField] private TextMeshProUGUI lastUpdatedText;

        [Header("Voice Quality")]
        [Tooltip("Image icon chất lượng giọng nói")]
        [SerializeField] private Image qualityIcon;

        [Tooltip("Text hiển thị mức chất lượng")]
        [SerializeField] private TextMeshProUGUI qualityText;

        [Header("Action Buttons")]
        [Tooltip("Nút tạo profile mới (thay thế profile cũ nếu có)")]
        [SerializeField] private Button btnAddProfile;

        [Tooltip("Nút thêm mẫu giọng nói vào profile hiện có")]
        [SerializeField] private Button btnAddSample;

        [Tooltip("Nút xóa profile giọng nói")]
        [SerializeField] private Button btnDeleteProfile;

        [Header("Voice AI")]
        [Tooltip("Tham chiếu tới VoiceAIManager")]
        [SerializeField] private VoiceAIManager voiceManager;

        [Header("Quality Colors")]
        [SerializeField] private Color qualityGoodColor = new Color(0.2f, 0.8f, 0.4f);
        [SerializeField] private Color qualityMediumColor = new Color(1f, 0.8f, 0.2f);
        [SerializeField] private Color qualityPoorColor = new Color(1f, 0.3f, 0.3f);

        [Header("Enrollment Progress")]
        [Tooltip("Text hiển thị tiến trình enrollment")]
        [SerializeField] private TextMeshProUGUI enrollmentProgressText;

        [Header("Notification Toast")]
        [Tooltip("GameObject chứa notification (panel nền)")]
        [SerializeField] private GameObject notificationPanel;

        [Tooltip("Text hiển thị nội dung thông báo")]
        [SerializeField] private TextMeshProUGUI notificationMessageText;

        [Tooltip("Thời gian hiển thị thông báo (giây)")]
        [SerializeField] private float notificationDisplayDuration = 3f;

        [Header("Notification Colors")]
        [SerializeField] private Color notifInfoColor = new Color(0.7f, 0.85f, 1f);       // Xanh nhạt
        [SerializeField] private Color notifSuccessColor = new Color(0.2f, 0.9f, 0.4f);   // Xanh lá
        [SerializeField] private Color notifWarningColor = new Color(1f, 0.85f, 0.2f);     // Vàng
        [SerializeField] private Color notifErrorColor = new Color(1f, 0.35f, 0.35f);      // Đỏ

        private bool _isEnrolling = false;
        private Coroutine _hideNotificationCoroutine;

        /// <summary>
        /// True khi đang trong quá trình enrollment (ghi âm profile/sample).
        /// Dùng để block hand pose gesture từ bên ngoài.
        /// </summary>
        public bool IsEnrolling => _isEnrolling;

        private void Start()
        {
            if (btnAddProfile != null)
                btnAddProfile.onClick.AddListener(OnAddProfileClicked);

            if (btnAddSample != null)
                btnAddSample.onClick.AddListener(OnAddSampleClicked);

            if (btnDeleteProfile != null)
                btnDeleteProfile.onClick.AddListener(OnDeleteProfileClicked);

            // Ẩn notification ban đầu
            if (notificationPanel != null)
                notificationPanel.SetActive(false);

            // Load thông tin ban đầu
            RefreshVoiceProfileInfo();
        }

        /// <summary>
        /// Cập nhật toàn bộ thông tin hiển thị.
        /// Gọi khi vào tab hoặc khi có thay đổi data.
        /// </summary>
        public void RefreshVoiceProfileInfo()
        {
            if (voiceManager == null)
            {
                UpdateProfileStatus(false, 0, 0);
                UpdateConfidence(0f);
                UpdateQuality("Không xác định");
                UpdateLastUpdated("Không có VoiceAIManager");
                return;
            }

            bool hasProfile = voiceManager.HasOwnerProfile;
            int sampleCount = voiceManager.EnrollmentSampleCount;

            UpdateProfileStatus(hasProfile, sampleCount, sampleCount);
            
            // Quality dựa trên số mẫu
            if (!hasProfile)
                UpdateQuality("Chưa đăng ký");
            else if (sampleCount >= 3)
                UpdateQuality("Tốt");
            else if (sampleCount >= 2)
                UpdateQuality("Trung bình");
            else
                UpdateQuality("Cần thêm mẫu");

            UpdateLastUpdated(hasProfile ? $"{sampleCount} mẫu giọng nói" : "Chưa có dữ liệu");
        }

        /// <summary>
        /// Cập nhật trạng thái profile
        /// </summary>
        public void UpdateProfileStatus(bool isRegistered, int currentSamples, int requiredSamples)
        {
            if (profileStatusText != null)
            {
                profileStatusText.text = isRegistered
                    ? "[OK] Da dang ky giong noi"
                    : "[X] Chua dang ky giong noi";
            }

            if (sampleCountText != null)
            {
                sampleCountText.text = $"Mẫu: {currentSamples}/{requiredSamples}";
            }
        }

        /// <summary>
        /// Cập nhật độ tin cậy nhận dạng (0-1)
        /// </summary>
        public void UpdateConfidence(float confidence)
        {
            if (confidenceSlider != null)
                confidenceSlider.value = confidence;

            if (confidenceText != null)
                confidenceText.text = $"Độ tin cậy: {confidence * 100:F0}%";
        }

        /// <summary>
        /// Cập nhật chất lượng giọng nói
        /// </summary>
        public void UpdateQuality(string quality)
        {
            if (qualityText != null)
                qualityText.text = $"Chất lượng: {quality}";

            if (qualityIcon != null)
            {
                switch (quality.ToLower())
                {
                    case "tốt":
                    case "good":
                        qualityIcon.color = qualityGoodColor;
                        break;
                    case "trung bình":
                    case "medium":
                        qualityIcon.color = qualityMediumColor;
                        break;
                    default:
                        qualityIcon.color = qualityPoorColor;
                        break;
                }
            }
        }

        /// <summary>
        /// Cập nhật thời gian cập nhật cuối
        /// </summary>
        public void UpdateLastUpdated(string timeText)
        {
            if (lastUpdatedText != null)
                lastUpdatedText.text = $"Cập nhật: {timeText}";
        }

        /// <summary>
        /// Tạo profile mới (thay thế profile cũ nếu có)
        /// </summary>
        public void OnAddProfileClicked()
        {
            if (voiceManager == null)
            {
                ShowNotification("[!] VoiceAIManager chua duoc gan!", NotificationType.Error);
                Debug.LogWarning("[InfoPanel] VoiceAIManager chưa được gán!");
                return;
            }

            if (_isEnrolling)
            {
                ShowNotification("Dang trong qua trinh ghi am, vui long doi...", NotificationType.Warning);
                Debug.Log("[InfoPanel] Đang trong quá trình enrollment...");
                return;
            }

            _isEnrolling = true;
            float duration = voiceManager.EnrollmentDuration;

            ShowNotification($"Bat dau ghi profile moi ({duration:F0}s)...\nHay noi vao micro!", NotificationType.Info, duration + 2f);

            if (enrollmentProgressText != null)
            {
                enrollmentProgressText.text = $"Dang ghi profile moi ({duration:F0}s)...";
                enrollmentProgressText.gameObject.SetActive(true);
            }

            voiceManager.StartEnrollmentRecording(duration, (samples) =>
            {
                _isEnrolling = false;

                if (enrollmentProgressText != null)
                    enrollmentProgressText.gameObject.SetActive(false);

                if (samples != null)
                {
                    // addToExisting = false → thay thế profile cũ
                    bool success = voiceManager.EnrollOwnerVoice(samples, false);
                    if (success)
                    {
                        ShowNotification("Tao profile moi thanh cong!", NotificationType.Success);
                        Debug.Log("[InfoPanel] Tạo profile mới thành công!");
                        RefreshVoiceProfileInfo();
                    }
                    else
                    {
                        ShowNotification("Tao profile that bai!\nVui long thu lai.", NotificationType.Error);
                        Debug.LogWarning("[InfoPanel] Tạo profile thất bại!");
                    }
                }
                else
                {
                    ShowNotification("Khong nhan duoc du lieu am thanh!\nKiem tra micro.", NotificationType.Error);
                }
            });

            Debug.Log($"[InfoPanel] Bắt đầu ghi profile mới ({duration}s)");
        }

        /// <summary>
        /// Thêm mẫu giọng nói vào profile hiện có
        /// </summary>
        public void OnAddSampleClicked()
        {
            if (voiceManager == null)
            {
                ShowNotification("[!] VoiceAIManager chua duoc gan!", NotificationType.Error);
                Debug.LogWarning("[InfoPanel] VoiceAIManager chưa được gán!");
                return;
            }

            if (!voiceManager.HasOwnerProfile)
            {
                ShowNotification("[!] Chua co profile!\nHay tao profile truoc (gio 1 ngon).", NotificationType.Warning);
                Debug.LogWarning("[InfoPanel] Chưa có profile! Hãy tạo profile trước.");
                return;
            }

            if (_isEnrolling)
            {
                ShowNotification("Dang trong qua trinh ghi am, vui long doi...", NotificationType.Warning);
                Debug.Log("[InfoPanel] Đang trong quá trình enrollment...");
                return;
            }

            _isEnrolling = true;
            float duration = voiceManager.EnrollmentDuration;

            int currentSamples = voiceManager.EnrollmentSampleCount;
            ShowNotification($"Them mau giong noi ({duration:F0}s)...\nMau hien co: {currentSamples}. Hay noi vao micro!", NotificationType.Info, duration + 2f);

            if (enrollmentProgressText != null)
            {
                enrollmentProgressText.text = $"Them mau ({duration:F0}s)...";
                enrollmentProgressText.gameObject.SetActive(true);
            }

            voiceManager.StartEnrollmentRecording(duration, (samples) =>
            {
                _isEnrolling = false;

                if (enrollmentProgressText != null)
                    enrollmentProgressText.gameObject.SetActive(false);

                if (samples != null)
                {
                    // addToExisting = true → thêm vào profile hiện có
                    bool success = voiceManager.EnrollOwnerVoice(samples, true);
                    if (success)
                    {
                        int newCount = voiceManager.EnrollmentSampleCount;
                        ShowNotification($"Them mau thanh cong!\nTong mau: {newCount}", NotificationType.Success);
                        Debug.Log("[InfoPanel] Thêm mẫu thành công!");
                        RefreshVoiceProfileInfo();
                    }
                    else
                    {
                        ShowNotification("Them mau that bai!\nVui long thu lai.", NotificationType.Error);
                        Debug.LogWarning("[InfoPanel] Thêm mẫu thất bại!");
                    }
                }
                else
                {
                    ShowNotification("Khong nhan duoc du lieu am thanh!\nKiem tra micro.", NotificationType.Error);
                }
            });

            Debug.Log($"[InfoPanel] Bắt đầu ghi thêm mẫu ({duration}s)");
        }

        public void OnDeleteProfileClicked()
        {
            if (voiceManager == null)
            {
                ShowNotification("[!] VoiceAIManager chua duoc gan!", NotificationType.Error);
                Debug.LogWarning("[InfoPanel] VoiceAIManager chưa được gán!");
                return;
            }

            if (!voiceManager.HasOwnerProfile)
            {
                ShowNotification("Khong co profile de xoa.", NotificationType.Warning);
                Debug.Log("[InfoPanel] Không có profile để xóa.");
                return;
            }

            if (_isEnrolling)
            {
                ShowNotification("Dang ghi am, khong the xoa luc nay!", NotificationType.Warning);
                return;
            }

            voiceManager.DeleteOwnerProfile();
            RefreshVoiceProfileInfo();
            ShowNotification("Da xoa profile giong noi thanh cong.", NotificationType.Success);
            Debug.Log("[InfoPanel] Đã xóa profile giọng nói");
        }

        /// <summary>
        /// Cập nhật kết quả verification mới nhất (gọi từ MainUIController)
        /// </summary>
        public void UpdateVerificationResult(SpeakerRole role, float score)
        {
            UpdateConfidence(score);

            string roleText = role == SpeakerRole.USER ? "[OK] Chu nhan" : "[!] Nguoi la";
            if (profileStatusText != null)
            {
                profileStatusText.text = $"{roleText} (điểm: {score:F2})";
            }
        }

        #region Notification System

        /// <summary>
        /// Hiển thị thông báo toast trên InfoPanel.
        /// </summary>
        /// <param name="message">Nội dung thông báo</param>
        /// <param name="type">Loại thông báo (Info, Success, Warning, Error)</param>
        /// <param name="customDuration">Thời gian hiển thị tùy chỉnh (0 = dùng mặc định)</param>
        public void ShowNotification(string message, NotificationType type = NotificationType.Info, float customDuration = 0f)
        {
            if (notificationPanel == null || notificationMessageText == null)
            {
                Debug.Log($"[InfoPanel Notification] {message}");
                return;
            }

            // Đặt nội dung
            notificationMessageText.text = message;

            // Đặt màu theo loại thông báo
            Color color = type switch
            {
                NotificationType.Success => notifSuccessColor,
                NotificationType.Warning => notifWarningColor,
                NotificationType.Error   => notifErrorColor,
                _                        => notifInfoColor
            };
            notificationMessageText.color = color;

            // Hiển thị panel
            notificationPanel.SetActive(true);

            // Hủy coroutine cũ nếu có
            if (_hideNotificationCoroutine != null)
                StopCoroutine(_hideNotificationCoroutine);

            // Tự động ẩn sau thời gian
            float duration = customDuration > 0f ? customDuration : notificationDisplayDuration;
            _hideNotificationCoroutine = StartCoroutine(HideNotificationAfterDelay(duration));

            Debug.Log($"[InfoPanel Notification][{type}] {message}");
        }

        /// <summary>
        /// Ẩn thông báo ngay lập tức
        /// </summary>
        public void HideNotification()
        {
            if (_hideNotificationCoroutine != null)
            {
                StopCoroutine(_hideNotificationCoroutine);
                _hideNotificationCoroutine = null;
            }

            if (notificationPanel != null)
                notificationPanel.SetActive(false);
        }

        private IEnumerator HideNotificationAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (notificationPanel != null)
                notificationPanel.SetActive(false);
            _hideNotificationCoroutine = null;
        }

        #endregion
    }
}

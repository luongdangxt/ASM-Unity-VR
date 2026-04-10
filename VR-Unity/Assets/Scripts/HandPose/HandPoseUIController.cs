using UnityEngine;
using TMPro;
using HandPoseDetection;

namespace AppUI
{
    /// <summary>
    /// Cầu nối giữa hệ thống nhận diện Hand Pose và UI.
    /// 
    /// Script này lắng nghe event từ HandPoseTest và chuyển đổi
    /// các pose thành hành động UI tương ứng theo Function.md:
    /// 
    /// === TAY TRÁI: Điều hướng & Menu ===
    /// - Open Hand (🖐️) → Bật menu UI
    /// - Fist (✊)       → Tắt menu UI
    /// - Pointing (👆)   → Tab 1 (Chức năng)  — 1 ngón
    /// - Peace Sign (✌️) → Tab 2 (Thông tin)   — 2 ngón
    /// - Three Fingers   → Tab 3 (Kết quả)     — 3 ngón
    /// - Four Fingers    → Tab 4 (Cài đặt)     — 4 ngón
    /// 
    /// === TAY PHẢI: Lựa chọn & Tương tác nội dung ===
    /// - Pointing (👆)   → Lựa chọn 1
    /// - Peace Sign (✌️) → Lựa chọn 2
    /// - Three Fingers   → Lựa chọn 3
    /// - Four Fingers    → Lựa chọn 4
    /// - Thumbs Up (👍)  → Xác nhận / Đồng ý
    /// - Thumbs Down (👎)→ Từ chối / Bỏ qua
    /// - Fist (✊)       → Bookmark / Đánh dấu
    /// 
    /// === SETUP TRONG UNITY ===
    /// 1. Gắn script này vào cùng GameObject với HandPoseTest hoặc một Manager object
    /// 2. Kéo thả HandPoseTest vào field handPoseTest
    /// 3. Kéo thả MainUIController vào field mainUIController
    /// 4. (Tùy chọn) Kéo thả Canvas chứa UI vào field uiCanvas để bật/tắt menu
    /// 5. (Tùy chọn) Gắn TextMeshProUGUI cho gestureStatusText để hiển thị trạng thái
    /// </summary>
    public class HandPoseUIController : MonoBehaviour
    {
        #region References

        [Header("=== THAM CHIẾU BẮT BUỘC ===")]
        [Tooltip("HandPoseTest component - nguồn nhận diện pose")]
        [SerializeField] private HandPoseTest handPoseTest;

        [Tooltip("MainUIController - điều khiển UI chính")]
        [SerializeField] private MainUIController mainUIController;

        [Tooltip("InfoPanel - kiểm tra trạng thái enrollment để block gesture")]
        [SerializeField] private InfoPanel infoPanel;

        [Header("=== THAM CHIẾU UI (TÙY CHỌN) ===")]
        [Tooltip("Canvas chứa UI menu chính (để bật/tắt bằng Open Hand / Fist)")]
        [SerializeField] private GameObject uiCanvas;

        [Tooltip("Text hiển thị trạng thái gesture hiện tại (debug UI)")]
        [SerializeField] private TextMeshProUGUI gestureStatusText;

        [Tooltip("Panel hiển thị visual feedback khi nhận gesture")]
        [SerializeField] private GameObject gestureFeedbackPanel;

        [Tooltip("Text trong panel feedback")]
        [SerializeField] private TextMeshProUGUI gestureFeedbackText;

        #endregion

        #region Settings

        [Header("=== CÀI ĐẶT ===")]
        [Tooltip("Thời gian hiển thị feedback sau khi nhận gesture (giây)")]
        [SerializeField] private float feedbackDuration = 1.5f;

        [Tooltip("Bật/tắt log debug vào Console")]
        [SerializeField] private bool enableDebugLog = true;

        [Tooltip("Có tự động tìm HandPoseTest và MainUIController nếu chưa gán không")]
        [SerializeField] private bool autoFindReferences = true;

        #endregion

        #region State

        /// <summary>
        /// Menu UI đang hiển thị hay không
        /// </summary>
        public bool IsMenuVisible { get; private set; } = true;

        /// <summary>
        /// Gesture gần nhất được nhận diện (tay trái)
        /// </summary>
        public string LastLeftGesture { get; private set; } = "None";

        /// <summary>
        /// Gesture gần nhất được nhận diện (tay phải)
        /// </summary>
        public string LastRightGesture { get; private set; } = "None";

        private Coroutine hideFeedbackCoroutine;

        #endregion

        #region Pose Name Constants

        // Tên pose phải khớp với poseName trong HandPoseTest.PoseEntry
        private const string POSE_FIST = "Fist";
        private const string POSE_OPEN_HAND = "Open Hand";
        private const string POSE_THUMBS_UP = "Thumbs Up";
        private const string POSE_THUMBS_DOWN = "Thumbs Down";
        private const string POSE_POINTING = "Pointing";
        private const string POSE_PEACE_SIGN = "Peace Sign";
        private const string POSE_THREE_FINGERS = "Three Fingers";
        private const string POSE_FOUR_FINGERS = "Four Fingers";

        #endregion

        #region Unity Lifecycle

        private void Start()
        {
            // Tự động tìm references nếu chưa gán
            if (autoFindReferences)
            {
                if (handPoseTest == null)
                    handPoseTest = FindObjectOfType<HandPoseTest>();

                if (mainUIController == null)
                    mainUIController = FindObjectOfType<MainUIController>();

                if (infoPanel == null)
                    infoPanel = FindObjectOfType<InfoPanel>();
            }

            // Validate
            if (handPoseTest == null)
            {
                Debug.LogError("[HandPoseUIController] ❌ Chưa gán HandPoseTest! Script sẽ không hoạt động.");
                enabled = false;
                return;
            }

            if (mainUIController == null)
            {
                Debug.LogWarning("[HandPoseUIController] ⚠️ Chưa gán MainUIController. Chỉ log gesture, không điều khiển UI.");
            }

            // Đăng ký event từ HandPoseTest
            handPoseTest.OnPoseDetected += OnPoseDetected;
            handPoseTest.OnPoseLost += OnPoseLost;

            // Ẩn feedback panel ban đầu
            if (gestureFeedbackPanel != null)
                gestureFeedbackPanel.SetActive(false);

            // Set trạng thái menu ban đầu
            IsMenuVisible = uiCanvas != null && uiCanvas.activeSelf;

            Log("✅ HandPoseUIController đã khởi tạo thành công!");
            Log("📋 Mapping tay trái: Open Hand=Bật menu, Fist=Tắt menu, 1-4 ngón=chuyển tab");
            Log("📋 Mapping tay phải: 1-4 ngón=chọn mục, 👍=xác nhận, 👎=từ chối, ✊=bookmark");

            UpdateGestureStatusText();
        }

        private void OnDestroy()
        {
            // Hủy đăng ký event
            if (handPoseTest != null)
            {
                handPoseTest.OnPoseDetected -= OnPoseDetected;
                handPoseTest.OnPoseLost -= OnPoseLost;
            }
        }

        #endregion

        #region Event Handlers

        /// <summary>
        /// Xử lý khi HandPoseTest phát hiện một pose
        /// </summary>
        private void OnPoseDetected(string poseName, int index, HandPoseTest.HandSide hand)
        {
            // ═══ BLOCK TẤT CẢ GESTURE KHI ĐANG ENROLLMENT ═══
            if (infoPanel != null && infoPanel.IsEnrolling)
            {
                string handLabel = hand == HandPoseTest.HandSide.Left ? "Trái" : "Phải";
                Log($"🚫 Tay {handLabel}: '{poseName}' — BỊ BLOCK (đang ghi âm enrollment)");
                ShowFeedback("🚫 Đang ghi âm, vui lòng đợi...", hand);
                return;
            }

            if (hand == HandPoseTest.HandSide.Left)
            {
                HandleLeftHandPose(poseName);
            }
            else
            {
                HandleRightHandPose(poseName);
            }

            UpdateGestureStatusText();
        }

        /// <summary>
        /// Xử lý khi pose bị mất
        /// </summary>
        private void OnPoseLost(string poseName, int index, HandPoseTest.HandSide hand)
        {
            if (hand == HandPoseTest.HandSide.Left)
            {
                LastLeftGesture = "None";
            }
            else
            {
                LastRightGesture = "None";
            }

            UpdateGestureStatusText();
        }

        #endregion

        #region Left Hand — Điều hướng & Menu

        /// <summary>
        /// Xử lý pose tay trái theo Function.md section 3.1
        /// </summary>
        private void HandleLeftHandPose(string poseName)
        {
            LastLeftGesture = poseName;

            switch (poseName)
            {
                case POSE_OPEN_HAND:
                    // 🖐️ Bật menu
                    ShowMenu();
                    ShowFeedback("🖐️ Bật menu", HandPoseTest.HandSide.Left);
                    break;

                case POSE_FIST:
                    // ✊ Tắt menu
                    HideMenu();
                    ShowFeedback("✊ Tắt menu", HandPoseTest.HandSide.Left);
                    break;

                case POSE_POINTING:
                    // 👆 1 ngón → Tab 1 (Chức năng)
                    SwitchTab(1);
                    ShowFeedback("👆 Tab 1: Chức năng", HandPoseTest.HandSide.Left);
                    break;

                case POSE_PEACE_SIGN:
                    // ✌️ 2 ngón → Tab 2 (Thông tin)
                    SwitchTab(2);
                    ShowFeedback("✌️ Tab 2: Thông tin", HandPoseTest.HandSide.Left);
                    break;

                case POSE_THREE_FINGERS:
                    // 🤟 3 ngón → Tab 3 (Kết quả)
                    SwitchTab(3);
                    ShowFeedback("🤟 Tab 3: Kết quả", HandPoseTest.HandSide.Left);
                    break;

                case POSE_FOUR_FINGERS:
                    // 🖖 4 ngón → Tab 4 (Cài đặt)
                    SwitchTab(4);
                    ShowFeedback("🖖 Tab 4: Cài đặt", HandPoseTest.HandSide.Left);
                    break;

                default:
                    Log($"🫲 Tay trái: pose '{poseName}' không có mapping UI");
                    break;
            }
        }

        #endregion

        #region Right Hand — Lựa chọn & Tương tác nội dung

        /// <summary>
        /// Xử lý pose tay phải theo Function.md section 3.2
        /// </summary>
        private void HandleRightHandPose(string poseName)
        {
            LastRightGesture = poseName;

            switch (poseName)
            {
                case POSE_POINTING:
                    // 👆 1 ngón → Lựa chọn 1
                    SelectOption(1);
                    ShowFeedback("👆 Chọn mục 1", HandPoseTest.HandSide.Right);
                    break;

                case POSE_PEACE_SIGN:
                    // ✌️ 2 ngón → Lựa chọn 2
                    SelectOption(2);
                    ShowFeedback("✌️ Chọn mục 2", HandPoseTest.HandSide.Right);
                    break;

                case POSE_THREE_FINGERS:
                    // 🤟 3 ngón → Lựa chọn 3
                    SelectOption(3);
                    ShowFeedback("🤟 Chọn mục 3", HandPoseTest.HandSide.Right);
                    break;

                case POSE_FOUR_FINGERS:
                    // 🖖 4 ngón → Lựa chọn 4
                    SelectOption(4);
                    ShowFeedback("🖖 Chọn mục 4", HandPoseTest.HandSide.Right);
                    break;

                case POSE_THUMBS_UP:
                    // 👍 Xác nhận / Đồng ý
                    HandleConfirm();
                    ShowFeedback("👍 Xác nhận", HandPoseTest.HandSide.Right);
                    break;

                case POSE_THUMBS_DOWN:
                    // 👎 Từ chối / Bỏ qua
                    HandleReject();
                    ShowFeedback("👎 Từ chối", HandPoseTest.HandSide.Right);
                    break;

                case POSE_FIST:
                    // ✊ Bookmark / Đánh dấu tin nhắn
                    HandleBookmark();
                    ShowFeedback("✊ Đánh dấu", HandPoseTest.HandSide.Right);
                    break;

                default:
                    Log($"🫱 Tay phải: pose '{poseName}' không có mapping UI");
                    break;
            }
        }

        #endregion

        #region UI Actions

        /// <summary>
        /// Bật menu UI (Open Hand tay trái)
        /// </summary>
        private void ShowMenu()
        {
            if (uiCanvas != null)
            {
                uiCanvas.SetActive(true);
                IsMenuVisible = true;
                Log("🖐️ Menu UI đã BẬT");
            }
            else
            {
                Log("🖐️ Menu UI: chưa gán uiCanvas");
            }
        }

        /// <summary>
        /// Tắt menu UI (Fist tay trái)
        /// </summary>
        private void HideMenu()
        {
            if (uiCanvas != null)
            {
                uiCanvas.SetActive(false);
                IsMenuVisible = false;
                Log("✊ Menu UI đã TẮT");
            }
            else
            {
                Log("✊ Menu UI: chưa gán uiCanvas");
            }
        }

        /// <summary>
        /// Chuyển tab (1-4 ngón tay trái)
        /// </summary>
        private void SwitchTab(int fingerCount)
        {
            // Đảm bảo menu đang hiển thị trước khi chuyển tab
            if (uiCanvas != null && !uiCanvas.activeSelf)
            {
                ShowMenu();
            }

            if (mainUIController != null)
            {
                mainUIController.HandleLeftHandGesture(fingerCount);
                Log($"🫲 Chuyển tab: {fingerCount} ngón → Tab {fingerCount}");
            }
            else
            {
                Log($"🫲 Chuyển tab: chưa gán MainUIController");
            }
        }

        /// <summary>
        /// Chọn lựa chọn trong tab hiện tại (1-4 ngón tay phải)
        /// </summary>
        private void SelectOption(int fingerCount)
        {
            if (mainUIController != null)
            {
                mainUIController.HandleRightHandGesture(fingerCount);
                Log($"🫱 Chọn mục: {fingerCount} trong tab hiện tại");
            }
            else
            {
                Log($"🫱 Chọn mục: chưa gán MainUIController");
            }
        }

        /// <summary>
        /// Xác nhận cảnh báo AI (Thumbs Up tay phải)
        /// </summary>
        private void HandleConfirm()
        {
            Log("👍 Xác nhận cảnh báo AI");
            // TODO: Kết nối với hệ thống cảnh báo AI
            // Ví dụ: aiWarningManager?.ConfirmWarning();
        }

        /// <summary>
        /// Từ chối / bỏ qua cảnh báo AI (Thumbs Down tay phải)
        /// </summary>
        private void HandleReject()
        {
            Log("👎 Từ chối / bỏ qua cảnh báo AI");
            // TODO: Kết nối với hệ thống cảnh báo AI
            // Ví dụ: aiWarningManager?.DismissWarning();
        }

        /// <summary>
        /// Đánh dấu tin nhắn quan trọng (Fist tay phải)
        /// </summary>
        private void HandleBookmark()
        {
            Log("✊ Đánh dấu tin nhắn quan trọng");
            // TODO: Kết nối với hệ thống tin nhắn
            // Ví dụ: messageManager?.BookmarkCurrentMessage();
        }

        #endregion

        #region Visual Feedback

        /// <summary>
        /// Hiển thị feedback ngắn khi nhận gesture
        /// </summary>
        private void ShowFeedback(string message, HandPoseTest.HandSide hand)
        {
            if (gestureFeedbackPanel != null && gestureFeedbackText != null)
            {
                string handLabel = hand == HandPoseTest.HandSide.Left ? "🫲 Trái" : "🫱 Phải";
                gestureFeedbackText.text = $"{handLabel}: {message}";
                gestureFeedbackPanel.SetActive(true);

                // Tự ẩn sau N giây
                if (hideFeedbackCoroutine != null)
                    StopCoroutine(hideFeedbackCoroutine);

                hideFeedbackCoroutine = StartCoroutine(HideFeedbackAfterDelay());
            }
        }

        private System.Collections.IEnumerator HideFeedbackAfterDelay()
        {
            yield return new WaitForSeconds(feedbackDuration);
            if (gestureFeedbackPanel != null)
                gestureFeedbackPanel.SetActive(false);
        }

        /// <summary>
        /// Cập nhật text trạng thái gesture (debug UI)
        /// </summary>
        private void UpdateGestureStatusText()
        {
            if (gestureStatusText != null)
            {
                gestureStatusText.text =
                    $"<b>🎮 ĐIỀU KHIỂN BẰNG TAY</b>\n" +
                    $"━━━━━━━━━━━━━━━━━━━━\n" +
                    $"🫲 Trái: <color=#00FF00><b>{LastLeftGesture}</b></color>\n" +
                    $"🫱 Phải: <color=#00BFFF><b>{LastRightGesture}</b></color>\n" +
                    $"━━━━━━━━━━━━━━━━━━━━\n" +
                    $"Menu: {(IsMenuVisible ? "🟢 Hiện" : "🔴 Ẩn")}";
            }
        }

        #endregion

        #region Public API

        /// <summary>
        /// Bật/tắt menu bằng code (có thể gọi từ bên ngoài)
        /// </summary>
        public void ToggleMenu()
        {
            if (IsMenuVisible)
                HideMenu();
            else
                ShowMenu();
        }

        /// <summary>
        /// Kiểm tra có đang nhận gesture nào không
        /// </summary>
        public bool IsAnyGestureActive()
        {
            return LastLeftGesture != "None" || LastRightGesture != "None";
        }

        #endregion

        #region Logging

        private void Log(string message)
        {
            if (enableDebugLog)
                Debug.Log($"[HandPoseUIController] {message}");
        }

        #endregion

#if UNITY_EDITOR
        [ContextMenu("Test: Bật Menu")]
        private void TestShowMenu() => ShowMenu();

        [ContextMenu("Test: Tắt Menu")]
        private void TestHideMenu() => HideMenu();

        [ContextMenu("Test: Tab 1")]
        private void TestTab1() => SwitchTab(1);

        [ContextMenu("Test: Tab 2")]
        private void TestTab2() => SwitchTab(2);

        [ContextMenu("Test: Tab 3")]
        private void TestTab3() => SwitchTab(3);

        [ContextMenu("Test: Tab 4")]
        private void TestTab4() => SwitchTab(4);

        [ContextMenu("Test: Chọn mục 1")]
        private void TestSelect1() => SelectOption(1);

        [ContextMenu("Test: Chọn mục 2")]
        private void TestSelect2() => SelectOption(2);

        [ContextMenu("Test: Xác nhận (👍)")]
        private void TestConfirm() => HandleConfirm();

        [ContextMenu("Test: Từ chối (👎)")]
        private void TestReject() => HandleReject();

        [ContextMenu("Test: Bookmark (✊)")]
        private void TestBookmark() => HandleBookmark();

        [ContextMenu("In Mapping Info")]
        private void PrintMapping()
        {
            Debug.Log(
                "\n╔══════════════════════════════════════════════════════╗\n" +
                "║         HAND POSE → UI MAPPING                      ║\n" +
                "╠══════════════════════════════════════════════════════╣\n" +
                "║ 🫲 TAY TRÁI (Điều hướng & Menu):                    ║\n" +
                "║   🖐️ Open Hand  → Bật menu UI                       ║\n" +
                "║   ✊ Fist        → Tắt menu UI                       ║\n" +
                "║   👆 Pointing   → Tab 1 (Chức năng)                  ║\n" +
                "║   ✌️ Peace Sign  → Tab 2 (Thông tin)                  ║\n" +
                "║   🤟 Three Fing. → Tab 3 (Kết quả)                   ║\n" +
                "║   🖖 Four Fing.  → Tab 4 (Cài đặt)                   ║\n" +
                "╠══════════════════════════════════════════════════════╣\n" +
                "║ 🫱 TAY PHẢI (Lựa chọn & Tương tác):                 ║\n" +
                "║   👆 Pointing   → Lựa chọn 1                        ║\n" +
                "║   ✌️ Peace Sign  → Lựa chọn 2                        ║\n" +
                "║   🤟 Three Fing. → Lựa chọn 3                        ║\n" +
                "║   🖖 Four Fing.  → Lựa chọn 4                        ║\n" +
                "║   👍 Thumbs Up  → Xác nhận cảnh báo AI              ║\n" +
                "║   👎 Thumbs Down → Từ chối / Bỏ qua                  ║\n" +
                "║   ✊ Fist        → Bookmark tin nhắn                  ║\n" +
                "╚══════════════════════════════════════════════════════╝"
            );
        }
#endif
    }
}

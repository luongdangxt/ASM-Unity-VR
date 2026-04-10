using System;
using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.PoseDetection;
using UnityEngine;
using TMPro;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
using UnityEditor;
#endif

namespace HandPoseDetection
{
    /// <summary>
    /// Script test chính cho các hand pose - HỖ TRỢ CẢ HAI TAY.
    /// Sử dụng ShapeRecognizerActiveState từ Meta Interaction SDK
    /// để phát hiện các cử chỉ tay và hiển thị kết quả.
    /// 
    /// === HƯỚNG DẪN SETUP TRONG UNITY ===
    /// 
    /// 1. Tạo một Empty GameObject, đặt tên "HandPoseTest"
    /// 2. Gắn script HandPoseTest.cs vào GameObject đó
    /// 3. Tạo các child GameObject cho MỖI pose CỦA MỖI TAY:
    ///    Ví dụ: "LeftFistDetector", "RightFistDetector", ...
    ///    Mỗi child cần có:
    ///    - FingerFeatureStateProvider component (trỏ tới Hand data source tương ứng - Left hoặc Right)
    ///    - ShapeRecognizerActiveState component (trỏ tới ShapeRecognizer asset tương ứng)
    /// 4. Trong Inspector của HandPoseTest:
    ///    - Kéo các ShapeRecognizerActiveState TAY TRÁI vào danh sách leftHandPoseEntries
    ///    - Kéo các ShapeRecognizerActiveState TAY PHẢI vào danh sách rightHandPoseEntries
    ///    - (Tùy chọn) Gắn TextMeshProUGUI cho statusText, historyText để hiển thị UI
    /// </summary>
    public class HandPoseTest : MonoBehaviour
    {
        #region Enums

        /// <summary>
        /// Enum xác định tay nào đang được xử lý
        /// </summary>
        public enum HandSide
        {
            Left,
            Right
        }

        #endregion

        #region Cấu hình Pose

        [Serializable]
        public class PoseEntry
        {
            [Tooltip("Tên hiển thị của pose (ví dụ: Fist, Open Hand, ...)")]
            public string poseName;

            [Tooltip("Emoji đại diện cho pose")]
            public string emoji;

            [Tooltip("ShapeRecognizerActiveState component đã setup")]
            public ShapeRecognizerActiveState activeState;

            [Tooltip("Thời gian giữ pose tối thiểu (giây) trước khi kích hoạt")]
            public float holdDuration = 0.5f;

            [HideInInspector]
            public float holdTimer = 0f;

            [HideInInspector]
            public bool isConfirmed = false;

            [HideInInspector]
            public int activationCount = 0;

            [HideInInspector]
            public float lastActivationTime = 0f;
        }

        [Header("=== TAY TRÁI - DANH SÁCH CÁC POSE ===")]
        [Tooltip("Kéo thả các ShapeRecognizerActiveState cho TAY TRÁI vào đây")]
        [SerializeField]
        private List<PoseEntry> leftHandPoseEntries = new List<PoseEntry>();

        [Header("=== TAY PHẢI - DANH SÁCH CÁC POSE ===")]
        [Tooltip("Kéo thả các ShapeRecognizerActiveState cho TAY PHẢI vào đây")]
        [SerializeField]
        private List<PoseEntry> rightHandPoseEntries = new List<PoseEntry>();

        #endregion

        #region UI & Debug

        [Header("=== UI HIỂN THỊ ===")]
        [Tooltip("Text hiển thị trạng thái pose (để trống nếu không cần UI)")]
        [SerializeField]
        private TextMeshProUGUI statusText;

        [Tooltip("Text hiển thị lịch sử pose đã nhận diện")]
        [SerializeField]
        private TextMeshProUGUI historyText;

        [Header("=== CÀI ĐẶT DEBUG ===")]
        [Tooltip("Bật/tắt log vào Console")]
        [SerializeField]
        private bool enableDebugLog = true;

        [Tooltip("Bật/tắt log chi tiết từng frame")]
        [SerializeField]
        private bool verboseLog = false;

        [Tooltip("Thời gian cooldown giữa các lần kích hoạt cùng một pose (giây)")]
        [SerializeField]
        private float activationCooldown = 1.0f;

        [Tooltip("Số lượng lịch sử pose tối đa hiển thị")]
        [SerializeField]
        private int maxHistoryCount = 10;

        #endregion

        #region Haptic Feedback

        [Header("=== HAPTIC FEEDBACK ===")]
        [Tooltip("Bật/tắt rung khi nhận diện pose")]
        [SerializeField]
        private bool enableHaptics = true;

        [Tooltip("Tần số rung (0-1)")]
        [SerializeField, Range(0f, 1f)]
        private float hapticFrequency = 0.5f;

        [Tooltip("Cường độ rung (0-1)")]
        [SerializeField, Range(0f, 1f)]
        private float hapticAmplitude = 0.8f;

        [Tooltip("Thời gian rung (giây)")]
        [SerializeField]
        private float hapticDuration = 0.1f;

        #endregion

        #region Events

        /// <summary>
        /// Event được gọi khi một pose được nhận diện thành công.
        /// Tham số: tên pose, index trong danh sách, tay nào (Left/Right)
        /// </summary>
        public event Action<string, int, HandSide> OnPoseDetected;

        /// <summary>
        /// Event được gọi khi một pose bị mất (tay không còn giữ pose đó).
        /// Tham số: tên pose, index trong danh sách, tay nào (Left/Right)
        /// </summary>
        public event Action<string, int, HandSide> OnPoseLost;

        #endregion

        // Trạng thái nội bộ - tách riêng cho mỗi tay
        private string _currentLeftPose = "None";
        private string _currentRightPose = "None";
        private List<string> _poseHistory = new List<string>();
        private float _testStartTime;
        private int _totalDetections = 0;
        private int _leftHandDetections = 0;
        private int _rightHandDetections = 0;

#if UNITY_EDITOR
        // ═══ EDITOR GUI SIMULATION ═══
        [Header("=== EDITOR GUI TEST ===")]
        [Tooltip("Bật/tắt GUI test trên Game View khi Play trong Editor")]
        [SerializeField]
        private bool enableEditorGUI = true;

        [Tooltip("Bật/tắt keyboard shortcuts (1-8: tay trái, F1-F8: tay phải)")]
        [SerializeField]
        private bool enableKeyboardShortcuts = true;

        // Trạng thái GUI
        private bool _guiCollapsed = false;
        private Vector2 _guiScrollPosition;
        private string _simulatedLeftPose = null;
        private string _simulatedRightPose = null;
        private float _simulationAutoReleaseTime = 0.5f; // Tự nhả pose sau Xs
        private float _leftSimTimer = 0f;
        private float _rightSimTimer = 0f;
#endif

        #region Unity Lifecycle

        private void Start()
        {
            _testStartTime = Time.time;

            // Tự động tìm nếu chưa setup
            AutoFindInSceneRuntime();

            bool hasLeftPoses = leftHandPoseEntries.Count > 0;
            bool hasRightPoses = rightHandPoseEntries.Count > 0;

            if (!hasLeftPoses && !hasRightPoses)
            {
                LogWarning("Chưa có pose nào được setup! Hãy dùng HandPoseAutoSetup hoặc kéo thả ShapeRecognizerActiveState vào Inspector.");
            }
            else
            {
                Log($"=== HAND POSE TEST BẮT ĐẦU (CẢ HAI TAY) ===");

                if (hasLeftPoses)
                {
                    Log($"--- TAY TRÁI: {leftHandPoseEntries.Count} pose ---");
                    for (int i = 0; i < leftHandPoseEntries.Count; i++)
                    {
                        var entry = leftHandPoseEntries[i];
                        string status = entry.activeState != null ? "✅ OK" : "❌ THIẾU ActiveState";
                        Log($"  [L{i}] {entry.emoji} {entry.poseName} - {status} (Hold: {entry.holdDuration}s)");
                    }
                }
                else
                {
                    LogWarning("TAY TRÁI: Chưa setup pose nào.");
                }

                if (hasRightPoses)
                {
                    Log($"--- TAY PHẢI: {rightHandPoseEntries.Count} pose ---");
                    for (int i = 0; i < rightHandPoseEntries.Count; i++)
                    {
                        var entry = rightHandPoseEntries[i];
                        string status = entry.activeState != null ? "✅ OK" : "❌ THIẾU ActiveState";
                        Log($"  [R{i}] {entry.emoji} {entry.poseName} - {status} (Hold: {entry.holdDuration}s)");
                    }
                }
                else
                {
                    LogWarning("TAY PHẢI: Chưa setup pose nào.");
                }

                Log($"==============================================");
            }

            UpdateUI();
        }

        private void Update()
        {
            // Xử lý tay trái
            ProcessHand(leftHandPoseEntries, HandSide.Left, ref _currentLeftPose);

            // Xử lý tay phải
            ProcessHand(rightHandPoseEntries, HandSide.Right, ref _currentRightPose);

#if UNITY_EDITOR
            // Xử lý auto-release cho simulated poses
            HandleSimulationTimers();

            // Xử lý keyboard shortcuts
            if (enableKeyboardShortcuts)
                HandleKeyboardShortcuts();
#endif
        }

        /// <summary>
        /// Xử lý nhận diện pose cho một tay cụ thể
        /// </summary>
        private void ProcessHand(List<PoseEntry> entries, HandSide hand, ref string currentPose)
        {
            bool anyPoseActive = false;

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry.activeState == null) continue;

                bool isActive = entry.activeState.Active;

                if (isActive)
                {
                    anyPoseActive = true;

                    // Tích lũy thời gian giữ pose
                    entry.holdTimer += Time.deltaTime;

                    if (verboseLog)
                    {
                        string handLabel = hand == HandSide.Left ? "TRÁI" : "PHẢI";
                        Log($"[DETECTING {handLabel}] {entry.emoji} {entry.poseName} - Hold: {entry.holdTimer:F2}s / {entry.holdDuration:F2}s");
                    }

                    // Kiểm tra đã giữ đủ thời gian chưa
                    if (!entry.isConfirmed && entry.holdTimer >= entry.holdDuration)
                    {
                        // Kiểm tra cooldown
                        if (Time.time - entry.lastActivationTime >= activationCooldown)
                        {
                            ConfirmPose(entry, i, hand, ref currentPose);
                        }
                    }
                }
                else
                {
                    // Pose bị mất
                    if (entry.isConfirmed)
                    {
                        LosePose(entry, i, hand);
                    }
                    entry.holdTimer = 0f;
                }
            }

            if (!anyPoseActive && currentPose != "None")
            {
                currentPose = "None";
                UpdateUI();
            }
        }

        #endregion

        #region Pose Detection Logic

        private void ConfirmPose(PoseEntry entry, int index, HandSide hand, ref string currentPose)
        {
            entry.isConfirmed = true;
            entry.activationCount++;
            entry.lastActivationTime = Time.time;
            _totalDetections++;
            currentPose = entry.poseName;

            // Cập nhật counter theo tay
            if (hand == HandSide.Left)
                _leftHandDetections++;
            else
                _rightHandDetections++;

            // Thêm vào lịch sử
            string handLabel = hand == HandSide.Left ? "🫲 Trái" : "🫱 Phải";
            string historyEntry = $"[{DateTime.Now:HH:mm:ss}] {handLabel} {entry.emoji} {entry.poseName} (#{entry.activationCount})";
            _poseHistory.Insert(0, historyEntry);
            if (_poseHistory.Count > maxHistoryCount)
            {
                _poseHistory.RemoveAt(_poseHistory.Count - 1);
            }

            string handLogLabel = hand == HandSide.Left ? "TAY TRÁI" : "TAY PHẢI";
            Log($"✅ POSE DETECTED [{handLogLabel}]: {entry.emoji} {entry.poseName} (Lần thứ #{entry.activationCount}, Tổng: {_totalDetections})");

            // Haptic feedback - rung đúng tay được nhận diện
            if (enableHaptics)
            {
                TriggerHapticFeedback(hand);
            }

            // Fire event
            OnPoseDetected?.Invoke(entry.poseName, index, hand);

            UpdateUI();
        }

        private void LosePose(PoseEntry entry, int index, HandSide hand)
        {
            entry.isConfirmed = false;
            entry.holdTimer = 0f;

            string handLogLabel = hand == HandSide.Left ? "TAY TRÁI" : "TAY PHẢI";
            Log($"❌ POSE LOST [{handLogLabel}]: {entry.emoji} {entry.poseName}");

            // Fire event
            OnPoseLost?.Invoke(entry.poseName, index, hand);
        }

        #endregion

        #region Haptic Feedback

        /// <summary>
        /// Rung haptic cho đúng tay được nhận diện
        /// </summary>
        private void TriggerHapticFeedback(HandSide hand)
        {
            try
            {
                OVRInput.Controller controller = hand == HandSide.Left
                    ? OVRInput.Controller.LHand
                    : OVRInput.Controller.RHand;

                OVRInput.SetControllerVibration(hapticFrequency, hapticAmplitude, controller);

                // Tắt rung sau khoảng thời gian - dùng tên method khác nhau cho mỗi tay
                if (hand == HandSide.Left)
                    Invoke(nameof(StopLeftHaptics), hapticDuration);
                else
                    Invoke(nameof(StopRightHaptics), hapticDuration);
            }
            catch (Exception e)
            {
                if (verboseLog)
                    LogWarning($"Haptic feedback không khả dụng: {e.Message}");
            }
        }

        private void StopLeftHaptics()
        {
            OVRInput.SetControllerVibration(0, 0, OVRInput.Controller.LHand);
        }

        private void StopRightHaptics()
        {
            OVRInput.SetControllerVibration(0, 0, OVRInput.Controller.RHand);
        }

        #endregion

        #region UI

        private void UpdateUI()
        {
            if (statusText != null)
            {
                float elapsed = Time.time - _testStartTime;
                string leftPoseDisplay = GetPoseDisplay(leftHandPoseEntries, _currentLeftPose);
                string rightPoseDisplay = GetPoseDisplay(rightHandPoseEntries, _currentRightPose);

                statusText.text =
                    $"<b>🖐️ HAND POSE TEST (CẢ HAI TAY)</b>\n" +
                    $"━━━━━━━━━━━━━━━━━━━━━━━━━━━━\n" +
                    $"🫲 Tay trái:  <color=#00FF00><b>{leftPoseDisplay}</b></color>\n" +
                    $"🫱 Tay phải: <color=#00BFFF><b>{rightPoseDisplay}</b></color>\n" +
                    $"━━━━━━━━━━━━━━━━━━━━━━━━━━━━\n" +
                    $"Tổng phát hiện: {_totalDetections} (L:{_leftHandDetections} | R:{_rightHandDetections})\n" +
                    $"Thời gian test: {elapsed:F0}s\n" +
                    $"━━━━━━━━━━━━━━━━━━━━━━━━━━━━\n" +
                    GetPoseStatusSummary();
            }

            if (historyText != null)
            {
                historyText.text = "<b>📋 LỊCH SỬ POSE</b>\n";
                if (_poseHistory.Count == 0)
                {
                    historyText.text += "<i>Chưa có pose nào được phát hiện...</i>";
                }
                else
                {
                    foreach (var h in _poseHistory)
                    {
                        historyText.text += h + "\n";
                    }
                }
            }
        }

        /// <summary>
        /// Lấy chuỗi hiển thị cho pose hiện tại (có emoji)
        /// </summary>
        private string GetPoseDisplay(List<PoseEntry> entries, string currentPose)
        {
            if (currentPose == "None") return "None";

            foreach (var entry in entries)
            {
                if (entry.poseName == currentPose)
                {
                    return $"{entry.emoji} {entry.poseName}";
                }
            }
            return currentPose;
        }

        private string GetPoseStatusSummary()
        {
            string summary = "";

            // Tay trái
            if (leftHandPoseEntries.Count > 0)
            {
                summary += "<b>🫲 TAY TRÁI:</b>\n";
                summary += GetHandPoseStatus(leftHandPoseEntries);
            }

            // Tay phải
            if (rightHandPoseEntries.Count > 0)
            {
                summary += "<b>🫱 TAY PHẢI:</b>\n";
                summary += GetHandPoseStatus(rightHandPoseEntries);
            }

            return summary;
        }

        /// <summary>
        /// Lấy trạng thái chi tiết từng pose của một tay
        /// </summary>
        private string GetHandPoseStatus(List<PoseEntry> entries)
        {
            string status_text = "";
            foreach (var entry in entries)
            {
                string status;
                if (entry.activeState == null)
                {
                    status = "⚠️ Chưa setup";
                }
                else if (entry.isConfirmed)
                {
                    status = $"<color=#00FF00>🟢 ACTIVE</color>";
                }
                else if (entry.holdTimer > 0)
                {
                    float progress = Mathf.Clamp01(entry.holdTimer / entry.holdDuration) * 100f;
                    status = $"<color=#FFFF00>🟡 {progress:F0}%</color>";
                }
                else
                {
                    status = "⚪ Chờ...";
                }

                status_text += $"  {entry.emoji} {entry.poseName}: {status} (x{entry.activationCount})\n";
            }
            return status_text;
        }

        #endregion

        #region Public API

        /// <summary>
        /// Lấy tên pose đang active của tay trái
        /// </summary>
        public string GetCurrentLeftPose() => _currentLeftPose;

        /// <summary>
        /// Lấy tên pose đang active của tay phải
        /// </summary>
        public string GetCurrentRightPose() => _currentRightPose;

        /// <summary>
        /// Lấy tên pose đang active (backward compatible - trả về tay trái)
        /// </summary>
        public string GetCurrentPose() => _currentLeftPose;

        /// <summary>
        /// Lấy tên pose theo tay cụ thể
        /// </summary>
        public string GetCurrentPose(HandSide hand)
        {
            return hand == HandSide.Left ? _currentLeftPose : _currentRightPose;
        }

        /// <summary>
        /// Kiểm tra xem một pose cụ thể có đang active trên tay nào đó không
        /// </summary>
        public bool IsPoseActive(string poseName, HandSide hand)
        {
            var entries = hand == HandSide.Left ? leftHandPoseEntries : rightHandPoseEntries;
            foreach (var entry in entries)
            {
                if (entry.poseName == poseName)
                    return entry.isConfirmed;
            }
            return false;
        }

        /// <summary>
        /// Kiểm tra pose trên bất kỳ tay nào (backward compatible)
        /// </summary>
        public bool IsPoseActive(string poseName)
        {
            return IsPoseActive(poseName, HandSide.Left) || IsPoseActive(poseName, HandSide.Right);
        }

        /// <summary>
        /// Lấy số lần kích hoạt của một pose trên tay cụ thể
        /// </summary>
        public int GetActivationCount(string poseName, HandSide hand)
        {
            var entries = hand == HandSide.Left ? leftHandPoseEntries : rightHandPoseEntries;
            foreach (var entry in entries)
            {
                if (entry.poseName == poseName)
                    return entry.activationCount;
            }
            return 0;
        }

        /// <summary>
        /// Lấy tổng số lần kích hoạt trên cả hai tay (backward compatible)
        /// </summary>
        public int GetActivationCount(string poseName)
        {
            return GetActivationCount(poseName, HandSide.Left) + GetActivationCount(poseName, HandSide.Right);
        }

        /// <summary>
        /// Reset tất cả counter và lịch sử
        /// </summary>
        public void ResetTest()
        {
            ResetEntries(leftHandPoseEntries);
            ResetEntries(rightHandPoseEntries);

            _currentLeftPose = "None";
            _currentRightPose = "None";
            _totalDetections = 0;
            _leftHandDetections = 0;
            _rightHandDetections = 0;
            _poseHistory.Clear();
            _testStartTime = Time.time;

            Log("🔄 Test đã được reset!");
            UpdateUI();
        }

        private void ResetEntries(List<PoseEntry> entries)
        {
            foreach (var entry in entries)
            {
                entry.holdTimer = 0f;
                entry.isConfirmed = false;
                entry.activationCount = 0;
                entry.lastActivationTime = 0f;
            }
        }

        /// <summary>
        /// In báo cáo tổng kết vào Console
        /// </summary>
        public void PrintReport()
        {
            float elapsed = Time.time - _testStartTime;
            string report = "\n" +
                "╔══════════════════════════════════════════╗\n" +
                "║      BÁO CÁO HAND POSE TEST (2 TAY)     ║\n" +
                "╠══════════════════════════════════════════╣\n" +
                $"║ Thời gian test: {elapsed:F1}s\n" +
                $"║ Tổng phát hiện: {_totalDetections} (Trái: {_leftHandDetections} | Phải: {_rightHandDetections})\n" +
                "╠══════════════════════════════════════════╣\n";

            if (leftHandPoseEntries.Count > 0)
            {
                report += "║ 🫲 TAY TRÁI:\n";
                foreach (var entry in leftHandPoseEntries)
                {
                    string activeStateStatus = entry.activeState != null ? "✅" : "❌";
                    report += $"║   {activeStateStatus} {entry.emoji} {entry.poseName}: {entry.activationCount} lần\n";
                }
            }

            if (rightHandPoseEntries.Count > 0)
            {
                report += "║ 🫱 TAY PHẢI:\n";
                foreach (var entry in rightHandPoseEntries)
                {
                    string activeStateStatus = entry.activeState != null ? "✅" : "❌";
                    report += $"║   {activeStateStatus} {entry.emoji} {entry.poseName}: {entry.activationCount} lần\n";
                }
            }

            report +=
                "╠══════════════════════════════════════════╣\n" +
                "║ LỊCH SỬ GẦN NHẤT:                       ║\n";

            int showCount = Mathf.Min(5, _poseHistory.Count);
            for (int i = 0; i < showCount; i++)
            {
                report += $"║   {_poseHistory[i]}\n";
            }

            report += "╚══════════════════════════════════════════╝\n";

            Debug.Log(report);
        }

        #endregion

        #region Logging

        private void Log(string message)
        {
            if (enableDebugLog)
                Debug.Log($"[HandPoseTest] {message}");
        }

        private void LogWarning(string message)
        {
            Debug.LogWarning($"[HandPoseTest] {message}");
        }

        #endregion

        #region Context Menu (Tiện ích trong Editor)

        [ContextMenu("In Báo Cáo")]
        private void ContextMenuPrintReport() => PrintReport();

        [ContextMenu("Reset Test")]
        private void ContextMenuResetTest() => ResetTest();

        [ContextMenu("Tạo Pose Entries Mặc Định (Cả 2 Tay)")]
        private void CreateDefaultPoseEntries()
        {
            leftHandPoseEntries.Clear();
            leftHandPoseEntries.Add(new PoseEntry { poseName = "Fist", emoji = "✊", holdDuration = 0.5f });
            leftHandPoseEntries.Add(new PoseEntry { poseName = "Open Hand", emoji = "🖐️", holdDuration = 0.5f });
            leftHandPoseEntries.Add(new PoseEntry { poseName = "Thumbs Up", emoji = "👍", holdDuration = 0.5f });
            leftHandPoseEntries.Add(new PoseEntry { poseName = "Pointing", emoji = "👆", holdDuration = 0.5f });
            leftHandPoseEntries.Add(new PoseEntry { poseName = "Peace Sign", emoji = "✌️", holdDuration = 0.5f });
            leftHandPoseEntries.Add(new PoseEntry { poseName = "Three Fingers", emoji = "🤟", holdDuration = 0.5f });
            leftHandPoseEntries.Add(new PoseEntry { poseName = "Four Fingers", emoji = "🖖", holdDuration = 0.5f });
            leftHandPoseEntries.Add(new PoseEntry { poseName = "Thumbs Down", emoji = "👎", holdDuration = 0.5f });

            rightHandPoseEntries.Clear();
            rightHandPoseEntries.Add(new PoseEntry { poseName = "Fist", emoji = "✊", holdDuration = 0.5f });
            rightHandPoseEntries.Add(new PoseEntry { poseName = "Open Hand", emoji = "🖐️", holdDuration = 0.5f });
            rightHandPoseEntries.Add(new PoseEntry { poseName = "Thumbs Up", emoji = "👍", holdDuration = 0.5f });
            rightHandPoseEntries.Add(new PoseEntry { poseName = "Pointing", emoji = "👆", holdDuration = 0.5f });
            rightHandPoseEntries.Add(new PoseEntry { poseName = "Peace Sign", emoji = "✌️", holdDuration = 0.5f });
            rightHandPoseEntries.Add(new PoseEntry { poseName = "Three Fingers", emoji = "🤟", holdDuration = 0.5f });
            rightHandPoseEntries.Add(new PoseEntry { poseName = "Four Fingers", emoji = "🖖", holdDuration = 0.5f });
            rightHandPoseEntries.Add(new PoseEntry { poseName = "Thumbs Down", emoji = "👎", holdDuration = 0.5f });

            Debug.Log("[HandPoseTest] Đã tạo 8 pose entries mặc định cho MỖI tay (tổng 16).");
        }

        [ContextMenu("Tạo Pose Entries Mặc Định (Chỉ Tay Trái)")]
        private void CreateDefaultLeftPoseEntries()
        {
            leftHandPoseEntries.Clear();
            leftHandPoseEntries.Add(new PoseEntry { poseName = "Fist", emoji = "✊", holdDuration = 0.5f });
            leftHandPoseEntries.Add(new PoseEntry { poseName = "Open Hand", emoji = "🖐️", holdDuration = 0.5f });
            leftHandPoseEntries.Add(new PoseEntry { poseName = "Thumbs Up", emoji = "👍", holdDuration = 0.5f });
            leftHandPoseEntries.Add(new PoseEntry { poseName = "Pointing", emoji = "👆", holdDuration = 0.5f });
            leftHandPoseEntries.Add(new PoseEntry { poseName = "Peace Sign", emoji = "✌️", holdDuration = 0.5f });
            leftHandPoseEntries.Add(new PoseEntry { poseName = "Three Fingers", emoji = "🤟", holdDuration = 0.5f });
            leftHandPoseEntries.Add(new PoseEntry { poseName = "Four Fingers", emoji = "🖖", holdDuration = 0.5f });
            leftHandPoseEntries.Add(new PoseEntry { poseName = "Thumbs Down", emoji = "👎", holdDuration = 0.5f });
            Debug.Log("[HandPoseTest] Đã tạo 8 pose entries mặc định cho TAY TRÁI.");
        }

        [ContextMenu("Tạo Pose Entries Mặc Định (Chỉ Tay Phải)")]
        private void CreateDefaultRightPoseEntries()
        {
            rightHandPoseEntries.Clear();
            rightHandPoseEntries.Add(new PoseEntry { poseName = "Fist", emoji = "✊", holdDuration = 0.5f });
            rightHandPoseEntries.Add(new PoseEntry { poseName = "Open Hand", emoji = "🖐️", holdDuration = 0.5f });
            rightHandPoseEntries.Add(new PoseEntry { poseName = "Thumbs Up", emoji = "👍", holdDuration = 0.5f });
            rightHandPoseEntries.Add(new PoseEntry { poseName = "Pointing", emoji = "👆", holdDuration = 0.5f });
            rightHandPoseEntries.Add(new PoseEntry { poseName = "Peace Sign", emoji = "✌️", holdDuration = 0.5f });
            rightHandPoseEntries.Add(new PoseEntry { poseName = "Three Fingers", emoji = "🤟", holdDuration = 0.5f });
            rightHandPoseEntries.Add(new PoseEntry { poseName = "Four Fingers", emoji = "🖖", holdDuration = 0.5f });
            rightHandPoseEntries.Add(new PoseEntry { poseName = "Thumbs Down", emoji = "👎", holdDuration = 0.5f });
            Debug.Log("[HandPoseTest] Đã tạo 8 pose entries mặc định cho TAY PHẢI.");
        }

        #endregion

        #region Auto Find (Tự động tìm trong Scene)

        /// <summary>
        /// Runtime: Tự động tìm ShapeRecognizerActiveState nếu chưa có pose nào.
        /// Tìm trong children của GameObject hiện tại và parent.
        /// </summary>
        private void AutoFindInSceneRuntime()
        {
            bool hasLeft = leftHandPoseEntries.Count > 0 && leftHandPoseEntries.Exists(e => e.activeState != null);
            bool hasRight = rightHandPoseEntries.Count > 0 && rightHandPoseEntries.Exists(e => e.activeState != null);

            if (hasLeft && hasRight) return; // Đã setup đủ

            // Tìm HandPoseAutoSetup
            var autoSetup = GetComponent<HandPoseAutoSetup>();
            if (autoSetup == null) autoSetup = GetComponentInParent<HandPoseAutoSetup>();
            if (autoSetup == null) autoSetup = GetComponentInChildren<HandPoseAutoSetup>();

            if (autoSetup != null)
            {
                if (!hasLeft && autoSetup.LeftHandActiveStates != null && autoSetup.LeftHandActiveStates.Count > 0)
                {
                    FillEntriesFromActiveStates(leftHandPoseEntries, autoSetup.LeftHandActiveStates);
                    Log($"🔍 Tự động tìm {autoSetup.LeftHandActiveStates.Count} pose TAY TRÁI từ HandPoseAutoSetup");
                }
                if (!hasRight && autoSetup.RightHandActiveStates != null && autoSetup.RightHandActiveStates.Count > 0)
                {
                    FillEntriesFromActiveStates(rightHandPoseEntries, autoSetup.RightHandActiveStates);
                    Log($"🔍 Tự động tìm {autoSetup.RightHandActiveStates.Count} pose TAY PHẢI từ HandPoseAutoSetup");
                }
                return;
            }

            // Fallback: Tìm tất cả ShapeRecognizerActiveState trong children
            var allActiveStates = GetComponentsInChildren<ShapeRecognizerActiveState>(true);
            if (allActiveStates.Length == 0) return;

            Log($"🔍 Tìm thấy {allActiveStates.Length} ShapeRecognizerActiveState trong children");

            // Phân loại theo tay dựa vào tên parent
            var leftStates = new List<ShapeRecognizerActiveState>();
            var rightStates = new List<ShapeRecognizerActiveState>();

            foreach (var state in allActiveStates)
            {
                string path = GetHierarchyPath(state.transform).ToLower();
                if (path.Contains("left"))
                    leftStates.Add(state);
                else if (path.Contains("right"))
                    rightStates.Add(state);
                else
                {
                    // Không rõ tay nào, gán cả 2
                    leftStates.Add(state);
                    rightStates.Add(state);
                }
            }

            if (!hasLeft && leftStates.Count > 0)
            {
                FillEntriesFromActiveStatesRaw(leftHandPoseEntries, leftStates);
                Log($"🔍 Tự động gán {leftStates.Count} pose cho TAY TRÁI");
            }
            if (!hasRight && rightStates.Count > 0)
            {
                FillEntriesFromActiveStatesRaw(rightHandPoseEntries, rightStates);
                Log($"🔍 Tự động gán {rightStates.Count} pose cho TAY PHẢI");
            }
        }

        /// <summary>
        /// Điền PoseEntry từ danh sách ShapeRecognizerActiveState (IReadOnlyList).
        /// </summary>
        private void FillEntriesFromActiveStates(List<PoseEntry> entries,
            System.Collections.Generic.IReadOnlyList<ShapeRecognizerActiveState> activeStates)
        {
            entries.Clear();
            foreach (var state in activeStates)
            {
                if (state == null) continue;
                var (displayName, emoji) = GuessNameFromGameObject(state.gameObject.name);
                entries.Add(new PoseEntry
                {
                    poseName = displayName,
                    emoji = emoji,
                    activeState = state,
                    holdDuration = 0.5f
                });
            }
        }

        /// <summary>
        /// Điền PoseEntry từ danh sách ShapeRecognizerActiveState (List).
        /// </summary>
        private void FillEntriesFromActiveStatesRaw(List<PoseEntry> entries,
            List<ShapeRecognizerActiveState> activeStates)
        {
            entries.Clear();
            foreach (var state in activeStates)
            {
                if (state == null) continue;
                var (displayName, emoji) = GuessNameFromGameObject(state.gameObject.name);
                entries.Add(new PoseEntry
                {
                    poseName = displayName,
                    emoji = emoji,
                    activeState = state,
                    holdDuration = 0.5f
                });
            }
        }

        /// <summary>
        /// Bảng tra cứu tên Shape → emoji
        /// </summary>
        private static readonly Dictionary<string, (string displayName, string emoji)> _shapeNameLookup
            = new Dictionary<string, (string, string)>
        {
            { "fist",          ("Fist",          "✊") },
            { "open hand",     ("Open Hand",     "🖐️") },
            { "openhand",      ("Open Hand",     "🖐️") },
            { "thumbs up",     ("Thumbs Up",     "👍") },
            { "thumbsup",      ("Thumbs Up",     "👍") },
            { "pointing",      ("Pointing",      "👆") },
            { "peace sign",    ("Peace Sign",    "✌️") },
            { "peacesign",     ("Peace Sign",    "✌️") },
            { "peace",         ("Peace Sign",    "✌️") },
            { "three fingers", ("Three Fingers", "🤟") },
            { "threefingers",  ("Three Fingers", "🤟") },
            { "four fingers",  ("Four Fingers",  "🖖") },
            { "fourfingers",   ("Four Fingers",  "🖖") },
            { "thumbs down",   ("Thumbs Down",   "👎") },
            { "thumbsdown",    ("Thumbs Down",   "👎") },
        };

        /// <summary>
        /// Đoán tên và emoji từ tên GameObject.
        /// </summary>
        private (string displayName, string emoji) GuessNameFromGameObject(string goName)
        {
            string lower = goName.ToLower();
            foreach (var kvp in _shapeNameLookup)
            {
                if (lower.Contains(kvp.Key))
                    return kvp.Value;
            }
            // Fallback: dùng tên gốc
            return (goName, "🤚");
        }

        /// <summary>
        /// Lấy đường dẫn hierarchy của transform.
        /// </summary>
        private string GetHierarchyPath(Transform t)
        {
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }

#if UNITY_EDITOR
        [ContextMenu("🔍 Tự Động Tìm & Gán Pose Trong Scene")]
        private void EditorAutoFindAndAssign()
        {
            // Tìm HandPoseAutoSetup trước
            var autoSetup = GetComponent<HandPoseAutoSetup>();
            if (autoSetup == null) autoSetup = GetComponentInParent<HandPoseAutoSetup>();
            if (autoSetup == null) autoSetup = GetComponentInChildren<HandPoseAutoSetup>();

            if (autoSetup != null)
            {
                // Chạy OneClick trên AutoSetup (sẽ tự điền vào HandPoseTest)
                autoSetup.OneClickSetup();
                Debug.Log("[HandPoseTest] ✅ Đã gọi HandPoseAutoSetup.OneClickSetup() — xong!");
                return;
            }

            // Fallback: tìm trực tiếp
            AutoFindInSceneRuntime();
            EditorUtility.SetDirty(this);
            Debug.Log("[HandPoseTest] ✅ Đã tự động tìm và gán pose entries.");
        }
#endif

        #endregion

        #region Editor GUI Simulation

#if UNITY_EDITOR
        /// <summary>
        /// Giả lập một pose (gọi từ GUI hoặc code test).
        /// Sẽ fire event OnPoseDetected giống hệt như khi dùng VR.
        /// </summary>
        /// <param name="poseName">Tên pose (phải khớp với poseName trong PoseEntry)</param>
        /// <param name="hand">Tay trái hoặc phải</param>
        public void SimulatePose(string poseName, HandSide hand)
        {
            var entries = hand == HandSide.Left ? leftHandPoseEntries : rightHandPoseEntries;
            string currentPose = hand == HandSide.Left ? _currentLeftPose : _currentRightPose;

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry.poseName == poseName)
                {
                    // Nhả pose cũ nếu có
                    if (currentPose != "None" && currentPose != poseName)
                    {
                        SimulatePoseLost(currentPose, hand);
                    }

                    // Confirm trực tiếp (bỏ qua hold timer)
                    if (hand == HandSide.Left)
                        ConfirmPose(entry, i, hand, ref _currentLeftPose);
                    else
                        ConfirmPose(entry, i, hand, ref _currentRightPose);

                    // Set timer để auto-release
                    if (hand == HandSide.Left)
                    {
                        _simulatedLeftPose = poseName;
                        _leftSimTimer = _simulationAutoReleaseTime;
                    }
                    else
                    {
                        _simulatedRightPose = poseName;
                        _rightSimTimer = _simulationAutoReleaseTime;
                    }

                    Log($"🎮 [SIMULATE] {(hand == HandSide.Left ? "TAY TRÁI" : "TAY PHẢI")}: {entry.emoji} {poseName}");
                    return;
                }
            }

            LogWarning($"🎮 [SIMULATE] Không tìm thấy pose '{poseName}' cho {(hand == HandSide.Left ? "tay trái" : "tay phải")}!");
        }

        /// <summary>
        /// Giả lập mất pose
        /// </summary>
        public void SimulatePoseLost(string poseName, HandSide hand)
        {
            var entries = hand == HandSide.Left ? leftHandPoseEntries : rightHandPoseEntries;

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry.poseName == poseName && entry.isConfirmed)
                {
                    LosePose(entry, i, hand);

                    if (hand == HandSide.Left)
                        _currentLeftPose = "None";
                    else
                        _currentRightPose = "None";

                    UpdateUI();
                    return;
                }
            }
        }

        /// <summary>
        /// Xử lý auto-release cho simulated poses
        /// </summary>
        private void HandleSimulationTimers()
        {
            if (_simulatedLeftPose != null)
            {
                _leftSimTimer -= Time.deltaTime;
                if (_leftSimTimer <= 0f)
                {
                    SimulatePoseLost(_simulatedLeftPose, HandSide.Left);
                    _simulatedLeftPose = null;
                }
            }

            if (_simulatedRightPose != null)
            {
                _rightSimTimer -= Time.deltaTime;
                if (_rightSimTimer <= 0f)
                {
                    SimulatePoseLost(_simulatedRightPose, HandSide.Right);
                    _simulatedRightPose = null;
                }
            }
        }

        /// <summary>
        /// Xử lý keyboard shortcuts cho simulation
        /// Tay trái: Alpha1-Alpha8 (phím số 1-8)
        /// Tay phải: F1-F8
        /// </summary>
        private void HandleKeyboardShortcuts()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            // Mapping phím số 1-8 cho tay trái
            Key[] leftKeys = new Key[]
            {
                Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4,
                Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8
            };

            for (int i = 0; i < leftHandPoseEntries.Count && i < leftKeys.Length; i++)
            {
                if (keyboard[leftKeys[i]].wasPressedThisFrame)
                {
                    SimulatePose(leftHandPoseEntries[i].poseName, HandSide.Left);
                    return;
                }
            }

            // Mapping phím F1-F8 cho tay phải
            Key[] rightKeys = new Key[]
            {
                Key.F1, Key.F2, Key.F3, Key.F4,
                Key.F5, Key.F6, Key.F7, Key.F8
            };

            for (int i = 0; i < rightHandPoseEntries.Count && i < rightKeys.Length; i++)
            {
                if (keyboard[rightKeys[i]].wasPressedThisFrame)
                {
                    SimulatePose(rightHandPoseEntries[i].poseName, HandSide.Right);
                    return;
                }
            }
        }

        /// <summary>
        /// Vẽ GUI test trên Game View khi Play trong Editor
        /// </summary>
        private void OnGUI()
        {
            if (!enableEditorGUI || !Application.isPlaying) return;

            // Style chung
            GUIStyle headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            headerStyle.normal.textColor = Color.white;

            GUIStyle subHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            GUIStyle statusStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleLeft
            };

            GUIStyle buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            GUIStyle activeButtonStyle = new GUIStyle(buttonStyle);
            activeButtonStyle.normal.textColor = Color.green;

            GUIStyle shortcutStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 9,
                alignment = TextAnchor.MiddleRight
            };
            shortcutStyle.normal.textColor = new Color(0.6f, 0.6f, 0.6f);

            // Vị trí panel - góc trên bên trái
            float panelWidth = _guiCollapsed ? 200f : 420f;
            float panelX = 10f;
            float panelY = 10f;

            // Nút toggle collapse
            if (_guiCollapsed)
            {
                Rect collapsedRect = new Rect(panelX, panelY, panelWidth, 35f);
                GUI.Box(collapsedRect, "");
                if (GUI.Button(new Rect(panelX + 5, panelY + 5, panelWidth - 10, 25f), "🖐 Hand Pose Test [+]", headerStyle))
                {
                    _guiCollapsed = false;
                }
                return;
            }

            // Tính chiều cao panel
            int maxPoses = Mathf.Max(leftHandPoseEntries.Count, rightHandPoseEntries.Count);
            float panelHeight = 130f + (maxPoses * 32f) + 60f; // header + poses + footer

            Rect panelRect = new Rect(panelX, panelY, panelWidth, panelHeight);

            // Nền panel bán trong suốt
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Box(panelRect, "");
            GUI.color = Color.white;

            GUILayout.BeginArea(panelRect);
            GUILayout.Space(5);

            // ═══ HEADER ═══
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label("🖐 HAND POSE EDITOR TEST", headerStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("[-]", GUILayout.Width(30)))
            {
                _guiCollapsed = true;
            }
            GUILayout.EndHorizontal();

            // Trạng thái hiện tại
            GUILayout.BeginHorizontal();
            GUILayout.Label($"  🫲 Trái: ", statusStyle, GUILayout.Width(70));
            GUI.color = _currentLeftPose != "None" ? Color.green : Color.gray;
            GUILayout.Label(_currentLeftPose, statusStyle);
            GUI.color = Color.white;
            GUILayout.Label($"  🫱 Phải: ", statusStyle, GUILayout.Width(70));
            GUI.color = _currentRightPose != "None" ? Color.cyan : Color.gray;
            GUILayout.Label(_currentRightPose, statusStyle);
            GUI.color = Color.white;
            GUILayout.EndHorizontal();

            // Tổng phát hiện
            statusStyle.normal.textColor = new Color(0.7f, 0.7f, 0.7f);
            GUILayout.Label($"  Tổng: {_totalDetections}  (L:{_leftHandDetections} | R:{_rightHandDetections})", statusStyle);
            statusStyle.normal.textColor = Color.white;

            GUILayout.Space(5);

            // Đường kẻ phân cách
            Rect separatorRect = GUILayoutUtility.GetRect(panelWidth - 20, 1);
            GUI.color = new Color(0.5f, 0.5f, 0.5f);
            GUI.DrawTexture(separatorRect, Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUILayout.Space(5);

            // ═══ 2 CỘT: TAY TRÁI | TAY PHẢI ═══
            GUILayout.BeginHorizontal();

            // ─── CỘT TRÁI ───
            GUILayout.BeginVertical(GUILayout.Width(panelWidth / 2 - 10));
            subHeaderStyle.normal.textColor = Color.green;
            GUILayout.Label("🫲 TAY TRÁI", subHeaderStyle);
            GUILayout.Space(3);

            for (int i = 0; i < leftHandPoseEntries.Count; i++)
            {
                var entry = leftHandPoseEntries[i];
                bool isActive = entry.isConfirmed || _simulatedLeftPose == entry.poseName;

                GUILayout.BeginHorizontal();

                // Nút pose
                GUIStyle btnStyle = isActive ? activeButtonStyle : buttonStyle;
                string label = $"{entry.emoji} {entry.poseName}";
                if (isActive)
                {
                    GUI.backgroundColor = new Color(0.2f, 0.8f, 0.2f);
                }

                if (GUILayout.Button(label, btnStyle, GUILayout.Height(28)))
                {
                    SimulatePose(entry.poseName, HandSide.Left);
                }
                GUI.backgroundColor = Color.white;

                // Shortcut hint
                if (enableKeyboardShortcuts && i < 8)
                {
                    GUILayout.Label($"{i + 1}", shortcutStyle, GUILayout.Width(18));
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.EndVertical();

            // Đường phân cách dọc
            GUILayout.Space(5);

            // ─── CỘT PHẢI ───
            GUILayout.BeginVertical(GUILayout.Width(panelWidth / 2 - 10));
            subHeaderStyle.normal.textColor = Color.cyan;
            GUILayout.Label("🫱 TAY PHẢI", subHeaderStyle);
            GUILayout.Space(3);

            for (int i = 0; i < rightHandPoseEntries.Count; i++)
            {
                var entry = rightHandPoseEntries[i];
                bool isActive = entry.isConfirmed || _simulatedRightPose == entry.poseName;

                GUILayout.BeginHorizontal();

                // Nút pose
                GUIStyle btnStyle = isActive ? activeButtonStyle : buttonStyle;
                string label = $"{entry.emoji} {entry.poseName}";
                if (isActive)
                {
                    GUI.backgroundColor = new Color(0.2f, 0.6f, 1f);
                }

                if (GUILayout.Button(label, btnStyle, GUILayout.Height(28)))
                {
                    SimulatePose(entry.poseName, HandSide.Right);
                }
                GUI.backgroundColor = Color.white;

                // Shortcut hint
                if (enableKeyboardShortcuts && i < 8)
                {
                    GUILayout.Label($"F{i + 1}", shortcutStyle, GUILayout.Width(22));
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.EndVertical();

            GUILayout.EndHorizontal();

            GUILayout.Space(5);

            // ═══ FOOTER ═══
            Rect footerSeparator = GUILayoutUtility.GetRect(panelWidth - 20, 1);
            GUI.color = new Color(0.5f, 0.5f, 0.5f);
            GUI.DrawTexture(footerSeparator, Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUILayout.Space(3);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🔄 Reset", GUILayout.Height(22)))
            {
                ResetTest();
            }
            if (GUILayout.Button("📋 Report", GUILayout.Height(22)))
            {
                PrintReport();
            }

            // Toggle keyboard shortcuts
            GUIStyle toggleStyle = new GUIStyle(GUI.skin.toggle) { fontSize = 10 };
            enableKeyboardShortcuts = GUILayout.Toggle(enableKeyboardShortcuts, "⌨ Keys", toggleStyle, GUILayout.Width(65));
            GUILayout.EndHorizontal();

            // Hint text
            GUIStyle hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 9,
                alignment = TextAnchor.MiddleCenter
            };
            hintStyle.normal.textColor = new Color(0.5f, 0.5f, 0.5f);
            if (enableKeyboardShortcuts)
            {
                GUILayout.Label("Phím 1-8: Tay trái  |  F1-F8: Tay phải", hintStyle);
            }

            GUILayout.EndArea();
        }
#endif

        #endregion
    }
}

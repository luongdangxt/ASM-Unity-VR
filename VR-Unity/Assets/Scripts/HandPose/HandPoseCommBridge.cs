using UnityEngine;
using WifiComm;

namespace HandPoseDetection
{
    /// <summary>
    /// Cầu nối giữa HandPoseTest và WifiCommClient.
    /// 
    /// Lắng nghe events từ HandPoseTest (OnPoseDetected / OnPoseLost),
    /// serialize thành JSON qua HandPoseCommData, rồi gửi tới Android
    /// qua WifiCommClient dưới dạng CommMessage JSON với action "hand_pose".
    /// 
    /// === HƯỚNG DẪN SETUP ===
    /// 1. Gắn script này vào cùng GameObject với HandPoseTest hoặc một Manager object
    /// 2. Kéo HandPoseTest vào field handPoseTest trong Inspector
    /// 3. Đảm bảo WifiCommClient đã kết nối tới Android Server
    /// 4. Khi pose được phát hiện/mất, JSON sẽ tự động gửi tới Android
    /// </summary>
    public class HandPoseCommBridge : MonoBehaviour
    {
        #region Inspector Fields

        [Header("=== THAM CHIẾU ===")]
        [Tooltip("HandPoseTest component để lắng nghe events")]
        [SerializeField]
        private HandPoseTest handPoseTest;

        [Header("=== CẤU HÌNH GỬI ===")]
        [Tooltip("Gửi khi phát hiện pose")]
        [SerializeField]
        private bool sendOnDetected = true;

        [Tooltip("Gửi khi mất pose")]
        [SerializeField]
        private bool sendOnLost = true;

        [Tooltip("Thời gian tối thiểu giữa 2 lần gửi cùng một pose (giây) — tránh spam")]
        [SerializeField]
        private float sendCooldown = 0.3f;

        [Header("=== DEBUG ===")]
        [Tooltip("Bật/tắt log debug")]
        [SerializeField]
        private bool enableDebugLog = true;

        #endregion

        #region Internal State

        // Cooldown tracker: key = "hand_poseName", value = thời điểm gửi gần nhất
        private readonly System.Collections.Generic.Dictionary<string, float> _lastSendTimes
            = new System.Collections.Generic.Dictionary<string, float>();

        // Đếm số lần gửi thành công
        private int _totalSent = 0;

        #endregion

        #region Unity Lifecycle

        private void Start()
        {
            // Tự tìm HandPoseTest nếu chưa assign
            if (handPoseTest == null)
            {
                handPoseTest = GetComponent<HandPoseTest>();
            }

            if (handPoseTest == null)
            {
                Debug.LogError("[HandPoseCommBridge] ❌ Chưa gắn HandPoseTest! Hãy kéo thả vào Inspector.");
                enabled = false;
                return;
            }

            // Subscribe events
            handPoseTest.OnPoseDetected += HandlePoseDetected;
            handPoseTest.OnPoseLost += HandlePoseLost;

            Log("✅ Đã khởi tạo — lắng nghe events từ HandPoseTest");
            Log($"   Gửi khi detected: {sendOnDetected} | Gửi khi lost: {sendOnLost} | Cooldown: {sendCooldown}s");
        }

        private void OnDestroy()
        {
            if (handPoseTest != null)
            {
                handPoseTest.OnPoseDetected -= HandlePoseDetected;
                handPoseTest.OnPoseLost -= HandlePoseLost;
            }
        }

        #endregion

        #region Event Handlers

        /// <summary>
        /// Xử lý khi HandPoseTest phát hiện một pose thành công.
        /// </summary>
        private void HandlePoseDetected(string poseName, int poseIndex, HandPoseTest.HandSide handSide)
        {
            if (!sendOnDetected) return;

            // Kiểm tra cooldown
            string cooldownKey = GetCooldownKey(handSide, poseName);
            if (!CheckCooldown(cooldownKey)) return;

            // Tạo data
            var data = HandPoseCommData.CreateDetected(poseName, poseIndex, handSide);

            // Gửi JSON
            SendToAndroid(data);
        }

        /// <summary>
        /// Xử lý khi HandPoseTest mất một pose.
        /// </summary>
        private void HandlePoseLost(string poseName, int poseIndex, HandPoseTest.HandSide handSide)
        {
            if (!sendOnLost) return;

            // Tạo data (không check cooldown cho lost — luôn gửi)
            var data = HandPoseCommData.CreateLost(poseName, poseIndex, handSide);

            // Gửi JSON
            SendToAndroid(data);
        }

        #endregion

        #region Core Logic

        /// <summary>
        /// Serialize HandPoseCommData thành JSON và gửi qua WifiCommClient.
        /// </summary>
        private void SendToAndroid(HandPoseCommData data)
        {
            // Kiểm tra kết nối
            var client = WifiCommClient.Instance;
            if (client == null || !client.IsConnected)
            {
                if (enableDebugLog)
                    Log($"⚠️ Chưa kết nối WiFi — bỏ qua: {data}");
                return;
            }

            // Serialize thành JSON
            string json = data.ToJson();

            // Tạo CommMessage với action "hand_pose"
            var message = CommMessage.CreateJsonWithAction(HandPoseCommData.ACTION_KEY, json);

            // Gửi
            client.Send(message);
            _totalSent++;

            if (enableDebugLog)
            {
                string handLabel = data.hand == HandPoseCommData.HAND_LEFT ? "🫲 Trái" : "🫱 Phải";
                string eventLabel = data.eventType == HandPoseCommData.EVENT_DETECTED ? "✅ DETECTED" : "❌ LOST";
                Log($"📡 Đã gửi [{_totalSent}]: {handLabel} {eventLabel} — {data.poseName}");
                Log($"   JSON: {json}");
            }
        }

        #endregion

        #region Helpers

        /// <summary>
        /// Tạo key cho cooldown tracker.
        /// </summary>
        private string GetCooldownKey(HandPoseTest.HandSide hand, string poseName)
        {
            return $"{hand}_{poseName}";
        }

        /// <summary>
        /// Kiểm tra có đủ thời gian cooldown chưa. Nếu đủ, cập nhật thời gian và trả về true.
        /// </summary>
        private bool CheckCooldown(string key)
        {
            float currentTime = Time.time;

            if (_lastSendTimes.TryGetValue(key, out float lastTime))
            {
                if (currentTime - lastTime < sendCooldown)
                {
                    return false; // Chưa đủ cooldown
                }
            }

            _lastSendTimes[key] = currentTime;
            return true;
        }

        private void Log(string message)
        {
            if (enableDebugLog)
                Debug.Log($"[HandPoseCommBridge] {message}");
        }

        #endregion

        #region Public API

        /// <summary>
        /// Lấy tổng số lần đã gửi thành công.
        /// </summary>
        public int TotalSent => _totalSent;

        /// <summary>
        /// Bật/tắt gửi khi phát hiện pose (runtime).
        /// </summary>
        public bool SendOnDetected
        {
            get => sendOnDetected;
            set => sendOnDetected = value;
        }

        /// <summary>
        /// Bật/tắt gửi khi mất pose (runtime).
        /// </summary>
        public bool SendOnLost
        {
            get => sendOnLost;
            set => sendOnLost = value;
        }

        /// <summary>
        /// Reset bộ đếm và cooldown tracker.
        /// </summary>
        public void ResetStats()
        {
            _totalSent = 0;
            _lastSendTimes.Clear();
            Log("🔄 Đã reset stats");
        }

        /// <summary>
        /// Gửi thủ công một pose tới Android (dùng cho testing).
        /// </summary>
        public void ManualSend(string poseName, int poseIndex, HandPoseTest.HandSide handSide, bool isDetected = true)
        {
            var data = isDetected
                ? HandPoseCommData.CreateDetected(poseName, poseIndex, handSide)
                : HandPoseCommData.CreateLost(poseName, poseIndex, handSide);

            SendToAndroid(data);
        }

        #endregion

        #region Context Menu

        [ContextMenu("📊 In Thống Kê")]
        private void PrintStats()
        {
            Debug.Log($"[HandPoseCommBridge] 📊 Tổng đã gửi: {_totalSent}");
            Debug.Log($"[HandPoseCommBridge] Kết nối WiFi: {(WifiCommClient.Instance?.IsConnected == true ? "✅" : "❌")}");
            Debug.Log($"[HandPoseCommBridge] Gửi khi detected: {sendOnDetected} | Gửi khi lost: {sendOnLost}");
        }

        [ContextMenu("🧪 Test Gửi Thumbs Up (Tay Phải)")]
        private void TestSendThumbsUp()
        {
            ManualSend("Thumbs Up", 2, HandPoseTest.HandSide.Right, true);
        }

        [ContextMenu("🧪 Test Gửi Fist (Tay Trái)")]
        private void TestSendFist()
        {
            ManualSend("Fist", 0, HandPoseTest.HandSide.Left, true);
        }

        [ContextMenu("🔄 Reset Stats")]
        private void ContextMenuResetStats() => ResetStats();

        #endregion
    }
}

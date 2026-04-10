using System;
using System.Collections.Generic;
using UnityEngine;
using WifiComm;

namespace HandPoseDetection
{
    /// <summary>
    /// Quick Test cho Hand Pose → Android Communication.
    /// Chỉ cần gắn vào scene — tự tìm HandPoseTest, log JSON ra Console,
    /// và hiển thị trạng thái kết nối WiFi + gửi thử.
    ///
    /// === HƯỚNG DẪN ===
    /// 1. Gắn script vào bất kỳ GameObject nào (cùng object có HandPoseTest càng tốt)
    /// 2. Chạy app → xem Console để thấy JSON được tạo khi thực hiện pose
    /// 3. Nếu đã kết nối WiFi → JSON sẽ tự gửi tới Android
    /// </summary>
    public class HandPoseCommQuickTest : MonoBehaviour
    {
        [Header("=== THAM CHIẾU ===")]
        [Tooltip("HandPoseTest — để trống sẽ tự tìm")]
        [SerializeField]
        private HandPoseTest handPoseTest;

        [Header("=== CẤU HÌNH ===")]
        [Tooltip("Tự động gửi JSON qua WiFi khi có pose (cần kết nối WiFi)")]
        [SerializeField]
        private bool autoSendToAndroid = true;

        [Tooltip("Log JSON ra Console")]
        [SerializeField]
        private bool logJson = true;

        [Tooltip("Hiện GUI trên Game View (Editor)")]
        [SerializeField]
        private bool showGUI = true;

        // Thống kê
        private int _totalDetected = 0;
        private int _totalLost = 0;
        private int _totalSent = 0;
        private int _sendErrors = 0;
        private string _lastJson = "";
        private string _lastPose = "None";
        private string _lastHand = "-";
        private float _startTime;

        // Lịch sử gần nhất
        private List<string> _history = new List<string>();
        private const int MAX_HISTORY = 8;

        private void Start()
        {
            _startTime = Time.time;

            // Tự tìm HandPoseTest
            if (handPoseTest == null)
                handPoseTest = GetComponent<HandPoseTest>();
            if (handPoseTest == null)
                handPoseTest = GetComponentInParent<HandPoseTest>();
            if (handPoseTest == null)
                handPoseTest = FindObjectOfType<HandPoseTest>();

            if (handPoseTest == null)
            {
                Debug.LogError("[CommQuickTest] ❌ Không tìm thấy HandPoseTest trong scene!");
                enabled = false;
                return;
            }

            handPoseTest.OnPoseDetected += OnPoseDetected;
            handPoseTest.OnPoseLost += OnPoseLost;

            bool wifiOk = WifiCommClient.Instance?.IsConnected == true;

            Debug.Log("╔═══════════════════════════════════════════╗");
            Debug.Log("║  📡 HAND POSE COMM QUICK TEST             ║");
            Debug.Log("╠═══════════════════════════════════════════╣");
            Debug.Log($"║ HandPoseTest: ✅ {handPoseTest.gameObject.name}");
            Debug.Log($"║ WiFi:         {(wifiOk ? "✅ Đã kết nối" : "❌ Chưa kết nối")}");
            Debug.Log($"║ Auto Send:    {(autoSendToAndroid ? "✅" : "❌")}");
            Debug.Log("╚═══════════════════════════════════════════╝");
        }

        private void OnDestroy()
        {
            if (handPoseTest != null)
            {
                handPoseTest.OnPoseDetected -= OnPoseDetected;
                handPoseTest.OnPoseLost -= OnPoseLost;
            }
        }

        // ───────────── Event Handlers ─────────────

        private void OnPoseDetected(string poseName, int poseIndex, HandPoseTest.HandSide handSide)
        {
            _totalDetected++;
            _lastPose = poseName;
            _lastHand = handSide == HandPoseTest.HandSide.Left ? "🫲 Trái" : "🫱 Phải";

            var data = HandPoseCommData.CreateDetected(poseName, poseIndex, handSide);
            _lastJson = data.ToJson();

            AddHistory($"✅ {_lastHand} {poseName}");

            if (logJson)
            {
                Debug.Log($"<color=#00FF00>[CommQuickTest] ✅ DETECTED: {_lastHand} {poseName}</color>");
                Debug.Log($"<color=#88FF88>[CommQuickTest] JSON: {_lastJson}</color>");
            }

            if (autoSendToAndroid)
                TrySend(data);
        }

        private void OnPoseLost(string poseName, int poseIndex, HandPoseTest.HandSide handSide)
        {
            _totalLost++;
            string hand = handSide == HandPoseTest.HandSide.Left ? "🫲 Trái" : "🫱 Phải";

            var data = HandPoseCommData.CreateLost(poseName, poseIndex, handSide);
            string json = data.ToJson();

            AddHistory($"❌ {hand} {poseName}");

            if (logJson)
            {
                Debug.Log($"<color=#FF6600>[CommQuickTest] ❌ LOST: {hand} {poseName}</color>");
                Debug.Log($"<color=#FFAA66>[CommQuickTest] JSON: {json}</color>");
            }

            if (autoSendToAndroid)
                TrySend(data);
        }

        // ───────────── Send ─────────────

        private void TrySend(HandPoseCommData data)
        {
            var client = WifiCommClient.Instance;
            if (client == null || !client.IsConnected)
            {
                if (logJson)
                    Debug.Log("<color=#888888>[CommQuickTest] ⚠️ WiFi chưa kết nối — chỉ log, không gửi</color>");
                return;
            }

            try
            {
                string json = data.ToJson();
                var message = CommMessage.CreateJsonWithAction(HandPoseCommData.ACTION_KEY, json);
                client.Send(message);
                _totalSent++;

                if (logJson)
                    Debug.Log($"<color=#00BFFF>[CommQuickTest] 📡 Đã gửi → Android ({_totalSent})</color>");
            }
            catch (Exception e)
            {
                _sendErrors++;
                Debug.LogError($"[CommQuickTest] 💥 Lỗi gửi: {e.Message}");
            }
        }

        // ───────────── Helpers ─────────────

        private void AddHistory(string entry)
        {
            string time = DateTime.Now.ToString("HH:mm:ss");
            _history.Insert(0, $"[{time}] {entry}");
            if (_history.Count > MAX_HISTORY)
                _history.RemoveAt(_history.Count - 1);
        }

        // ───────────── Context Menu ─────────────

        [ContextMenu("🧪 Test: Gửi Thumbs Up (Phải)")]
        private void TestThumbsUp()
        {
            var data = HandPoseCommData.CreateDetected("Thumbs Up", 2, HandPoseTest.HandSide.Right);
            _lastJson = data.ToJson();
            Debug.Log($"[CommQuickTest] 🧪 Test JSON: {_lastJson}");
            TrySend(data);
        }

        [ContextMenu("🧪 Test: Gửi Fist (Trái)")]
        private void TestFist()
        {
            var data = HandPoseCommData.CreateDetected("Fist", 0, HandPoseTest.HandSide.Left);
            _lastJson = data.ToJson();
            Debug.Log($"[CommQuickTest] 🧪 Test JSON: {_lastJson}");
            TrySend(data);
        }

        [ContextMenu("📊 In Thống Kê")]
        private void PrintStats()
        {
            float elapsed = Time.time - _startTime;
            bool wifiOk = WifiCommClient.Instance?.IsConnected == true;
            Debug.Log($"\n📊 COMM QUICK TEST STATS (sau {elapsed:F1}s):");
            Debug.Log($"  ✅ Detected: {_totalDetected}");
            Debug.Log($"  ❌ Lost:     {_totalLost}");
            Debug.Log($"  📡 Sent:     {_totalSent}");
            Debug.Log($"  💥 Errors:   {_sendErrors}");
            Debug.Log($"  🌐 WiFi:     {(wifiOk ? "Connected" : "Disconnected")}");
            Debug.Log($"  📝 Last:     {_lastJson}");
        }

        [ContextMenu("🔄 Reset")]
        private void ResetStats()
        {
            _totalDetected = 0;
            _totalLost = 0;
            _totalSent = 0;
            _sendErrors = 0;
            _lastJson = "";
            _lastPose = "None";
            _lastHand = "-";
            _history.Clear();
            _startTime = Time.time;
            Debug.Log("[CommQuickTest] 🔄 Reset!");
        }

        // ───────────── Editor GUI ─────────────

#if UNITY_EDITOR
        private bool _guiCollapsed = false;

        private void OnGUI()
        {
            if (!showGUI || !Application.isPlaying) return;

            // Style
            GUIStyle header = new GUIStyle(GUI.skin.label)
            { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            header.normal.textColor = Color.white;

            GUIStyle subHeader = new GUIStyle(GUI.skin.label)
            { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };

            GUIStyle label = new GUIStyle(GUI.skin.label) { fontSize = 11 };
            label.normal.textColor = Color.white;

            GUIStyle jsonStyle = new GUIStyle(GUI.skin.label)
            { fontSize = 9, wordWrap = true };
            jsonStyle.normal.textColor = new Color(0.6f, 1f, 0.6f);

            GUIStyle btnStyle = new GUIStyle(GUI.skin.button)
            { fontSize = 11, fontStyle = FontStyle.Bold };

            GUIStyle activeBtnStyle = new GUIStyle(btnStyle);
            activeBtnStyle.normal.textColor = Color.green;

            GUIStyle histStyle = new GUIStyle(GUI.skin.label) { fontSize = 10 };
            histStyle.normal.textColor = new Color(0.8f, 0.8f, 0.8f);

            float w = 440f;
            float x = Screen.width - w - 10f;
            float y = 10f;

            // Collapsed
            if (_guiCollapsed)
            {
                Rect colRect = new Rect(x + w - 200, y, 200, 30);
                GUI.color = new Color(0f, 0f, 0f, 0.85f);
                GUI.Box(colRect, "");
                GUI.color = Color.white;
                if (GUI.Button(new Rect(colRect.x + 5, y + 3, 190, 24), "📡 Comm Test [+]", header))
                    _guiCollapsed = false;
                return;
            }

            // Lấy pose entries từ HandPoseTest
            int leftCount = 0, rightCount = 0;
            if (handPoseTest != null)
            {
                string leftPose = handPoseTest.GetCurrentLeftPose();
                string rightPose = handPoseTest.GetCurrentRightPose();
            }

            // Tính chiều cao
            int maxPoses = 8; // 8 pose mặc định
            float h = 280f + (maxPoses * 30f) + (_history.Count * 16f);
            Rect panel = new Rect(x, y, w, h);

            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Box(panel, "");
            GUI.color = Color.white;

            GUILayout.BeginArea(panel);
            GUILayout.Space(5);

            // Header
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label("📡 HAND POSE → ANDROID TEST", header);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("[-]", GUILayout.Width(30)))
                _guiCollapsed = true;
            GUILayout.EndHorizontal();

            // WiFi status
            bool wifiOk = WifiCommClient.Instance?.IsConnected == true;
            GUILayout.BeginHorizontal();
            GUI.color = wifiOk ? Color.green : Color.red;
            GUILayout.Label($"  WiFi: {(wifiOk ? "✅ Connected" : "❌ Disconnected")}", label);
            GUI.color = Color.white;
            GUILayout.Label($"  Detected: {_totalDetected} | Sent: {_totalSent}", label);
            GUILayout.EndHorizontal();

            GUILayout.Space(3);

            // ═══ 2 CỘT: TAY TRÁI | TAY PHẢI ═══
            GUILayout.BeginHorizontal();

            // ─── CỘT TRÁI ───
            GUILayout.BeginVertical(GUILayout.Width(w / 2 - 10));
            subHeader.normal.textColor = Color.green;
            GUILayout.Label("🫲 TAY TRÁI", subHeader);
            GUILayout.Space(2);

            DrawPoseButtons(HandPoseTest.HandSide.Left, btnStyle, activeBtnStyle);

            GUILayout.EndVertical();

            GUILayout.Space(5);

            // ─── CỘT PHẢI ───
            GUILayout.BeginVertical(GUILayout.Width(w / 2 - 10));
            subHeader.normal.textColor = Color.cyan;
            GUILayout.Label("🫱 TAY PHẢI", subHeader);
            GUILayout.Space(2);

            DrawPoseButtons(HandPoseTest.HandSide.Right, btnStyle, activeBtnStyle);

            GUILayout.EndVertical();

            GUILayout.EndHorizontal();

            GUILayout.Space(5);

            // Last JSON
            if (!string.IsNullOrEmpty(_lastJson))
            {
                GUILayout.Label("  📝 Last JSON:", label);
                GUILayout.Label($"  {_lastJson}", jsonStyle);
            }

            GUILayout.Space(3);

            // Lịch sử
            if (_history.Count > 0)
            {
                GUILayout.Label("  📋 Lịch sử:", label);
                foreach (var entry in _history)
                {
                    GUILayout.Label($"    {entry}", histStyle);
                }
            }

            GUILayout.Space(3);

            // Footer
            GUILayout.BeginHorizontal();
            GUILayout.Space(10);
            autoSendToAndroid = GUILayout.Toggle(autoSendToAndroid, " Auto Send", GUILayout.Width(90));
            logJson = GUILayout.Toggle(logJson, " Log JSON", GUILayout.Width(80));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("📊", GUILayout.Width(30), GUILayout.Height(22)))
                PrintStats();
            if (GUILayout.Button("🔄", GUILayout.Width(30), GUILayout.Height(22)))
                ResetStats();
            GUILayout.Space(10);
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        /// <summary>
        /// Vẽ nút cho tất cả pose của 1 tay.
        /// Bấm nút = tạo JSON + gửi thử.
        /// </summary>
        private void DrawPoseButtons(HandPoseTest.HandSide hand, GUIStyle btnStyle, GUIStyle activeBtnStyle)
        {
            // 8 pose mặc định
            var poses = new (string name, string emoji)[]
            {
                ("Fist",          "✊"),
                ("Open Hand",     "🖐️"),
                ("Thumbs Up",     "👍"),
                ("Pointing",      "👆"),
                ("Peace Sign",    "✌️"),
                ("Three Fingers", "🤟"),
                ("Four Fingers",  "🖖"),
                ("Thumbs Down",   "👎"),
            };

            string currentPose = handPoseTest != null
                ? (hand == HandPoseTest.HandSide.Left
                    ? handPoseTest.GetCurrentLeftPose()
                    : handPoseTest.GetCurrentRightPose())
                : "None";

            for (int i = 0; i < poses.Length; i++)
            {
                bool isActive = currentPose == poses[i].name;
                GUIStyle style = isActive ? activeBtnStyle : btnStyle;

                if (isActive)
                {
                    GUI.backgroundColor = hand == HandPoseTest.HandSide.Left
                        ? new Color(0.2f, 0.8f, 0.2f)
                        : new Color(0.2f, 0.6f, 1f);
                }

                string btnLabel = $"{poses[i].emoji} {poses[i].name}";
                if (GUILayout.Button(btnLabel, style, GUILayout.Height(26)))
                {
                    // Bấm nút → tạo JSON + gửi thử
                    var data = HandPoseCommData.CreateDetected(poses[i].name, i, hand);
                    _lastJson = data.ToJson();
                    _lastPose = poses[i].name;
                    _lastHand = hand == HandPoseTest.HandSide.Left ? "🫲 Trái" : "🫱 Phải";
                    _totalDetected++;

                    string handLabel = hand == HandPoseTest.HandSide.Left ? "Trái" : "Phải";
                    AddHistory($"🧪 {_lastHand} {poses[i].name}");

                    if (logJson)
                        Debug.Log($"<color=#FFFF00>[CommQuickTest] 🧪 TEST [{handLabel}] {poses[i].emoji} {poses[i].name} → {_lastJson}</color>");

                    if (autoSendToAndroid)
                        TrySend(data);
                }

                GUI.backgroundColor = Color.white;
            }
        }
#endif
    }
}

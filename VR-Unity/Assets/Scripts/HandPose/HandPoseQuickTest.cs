using System;
using System.Collections.Generic;
using Oculus.Interaction.PoseDetection;
using UnityEngine;

namespace HandPoseDetection
{
    /// <summary>
    /// Script test nhanh (Quick Test) - chỉ log ra Console, không cần UI.
    /// Phù hợp để debug và validate các pose nhanh chóng.
    ///
    /// === HƯỚNG DẪN ===
    /// 1. Gắn script vào bất kỳ GameObject nào trong scene
    /// 2. Kéo các ShapeRecognizerActiveState vào danh sách
    /// 3. Chạy app và xem Console để thấy kết quả nhận diện
    /// </summary>
    public class HandPoseQuickTest : MonoBehaviour
    {
        [Serializable]
        public class QuickPoseConfig
        {
            public string label = "Pose";
            public ShapeRecognizerActiveState activeState;
            [HideInInspector] public bool wasActive = false;
        }

        [Header("=== POSE DETECTORS ===")]
        [SerializeField]
        private List<QuickPoseConfig> poses = new List<QuickPoseConfig>();

        [Header("=== SETTINGS ===")]
        [Tooltip("Interval giữa các lần log trạng thái (giây)")]
        [SerializeField]
        private float logInterval = 2.0f;

        [Tooltip("Chỉ log khi có thay đổi trạng thái")]
        [SerializeField]
        private bool logOnChangeOnly = true;

        private float _nextLogTime = 0f;

        // Thống kê
        private Dictionary<string, int> _detectionCounts = new Dictionary<string, int>();
        private float _startTime;

        private void Start()
        {
            _startTime = Time.time;
            Debug.Log("╔══════════════════════════════════════╗");
            Debug.Log("║    🖐️ HAND POSE QUICK TEST           ║");
            Debug.Log("╠══════════════════════════════════════╣");

            foreach (var pose in poses)
            {
                string status = pose.activeState != null ? "✅" : "❌";
                Debug.Log($"║ {status} {pose.label}");
                _detectionCounts[pose.label] = 0;
            }

            Debug.Log("╚══════════════════════════════════════╝");
        }

        private void Update()
        {
            bool stateChanged = false;

            foreach (var pose in poses)
            {
                if (pose.activeState == null) continue;

                bool isActive = pose.activeState.Active;

                if (isActive && !pose.wasActive)
                {
                    // Pose vừa được phát hiện
                    _detectionCounts[pose.label]++;
                    Debug.Log($"<color=#00FF00>✅ [ON]  {pose.label}</color> (lần #{_detectionCounts[pose.label]})");
                    stateChanged = true;
                }
                else if (!isActive && pose.wasActive)
                {
                    // Pose vừa bị mất
                    Debug.Log($"<color=#FF6600>❌ [OFF] {pose.label}</color>");
                    stateChanged = true;
                }

                pose.wasActive = isActive;
            }

            // Log định kỳ (nếu không phải mode "chỉ khi thay đổi")
            if (!logOnChangeOnly && Time.time >= _nextLogTime)
            {
                _nextLogTime = Time.time + logInterval;
                LogCurrentState();
            }

            // Log khi có thay đổi (nếu ở mode "chỉ khi thay đổi")  
            if (logOnChangeOnly && stateChanged)
            {
                LogCurrentState();
            }
        }

        private void LogCurrentState()
        {
            string states = "🖐️ Trạng thái: ";
            foreach (var pose in poses)
            {
                if (pose.activeState == null) continue;
                string icon = pose.wasActive ? "🟢" : "⚪";
                states += $"{icon}{pose.label} ";
            }
            Debug.Log(states);
        }

        [ContextMenu("📊 In Thống Kê")]
        public void PrintStats()
        {
            float elapsed = Time.time - _startTime;
            Debug.Log($"\n📊 THỐNG KÊ QUICK TEST (sau {elapsed:F1}s):");
            foreach (var kvp in _detectionCounts)
            {
                Debug.Log($"  {kvp.Key}: {kvp.Value} lần");
            }
        }

        [ContextMenu("🔄 Reset")]
        public void ResetStats()
        {
            foreach (var key in new List<string>(_detectionCounts.Keys))
            {
                _detectionCounts[key] = 0;
            }
            foreach (var pose in poses)
            {
                pose.wasActive = false;
            }
            _startTime = Time.time;
            Debug.Log("🔄 Quick Test đã reset!");
        }

        [ContextMenu("Tạo Labels Mặc Định")]
        private void CreateDefaultLabels()
        {
            if (poses.Count >= 5)
            {
                string[] defaultNames = { "✊ Fist", "🖐️ Open Hand", "👍 Thumbs Up", "👆 Pointing", "✌️ Peace Sign" };
                for (int i = 0; i < Mathf.Min(poses.Count, defaultNames.Length); i++)
                {
                    poses[i].label = defaultNames[i];
                }
                Debug.Log("✅ Đã cập nhật labels mặc định!");
            }
            else
            {
                Debug.LogWarning("Cần ít nhất 5 pose entries trong danh sách.");
            }
        }
    }
}

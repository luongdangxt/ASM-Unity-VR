using System;

namespace HandPoseDetection
{
    /// <summary>
    /// Model dữ liệu JSON chứa thông tin Hand Pose gửi tới Android.
    /// 
    /// JSON output mẫu:
    /// {
    ///   "eventType": "pose_detected",
    ///   "poseName": "Thumbs Up",
    ///   "poseIndex": 2,
    ///   "hand": "right",
    ///   "timestamp": 1740484412000
    /// }
    /// </summary>
    [Serializable]
    public class HandPoseCommData
    {
        /// <summary>Loại event: "pose_detected" hoặc "pose_lost"</summary>
        public string eventType;

        /// <summary>Tên pose: "Fist", "Open Hand", "Thumbs Up", ...</summary>
        public string poseName;

        /// <summary>Index của pose trong danh sách PoseEntry</summary>
        public int poseIndex;

        /// <summary>Tay nào: "left" hoặc "right"</summary>
        public string hand;

        /// <summary>Unix timestamp (milliseconds)</summary>
        public long timestamp;

        // ───────────── Constants ─────────────

        public const string EVENT_DETECTED = "pose_detected";
        public const string EVENT_LOST = "pose_lost";
        public const string HAND_LEFT = "left";
        public const string HAND_RIGHT = "right";

        /// <summary>Action key dùng trong CommMessage metadata</summary>
        public const string ACTION_KEY = "hand_pose";

        // ───────────── Factory methods ─────────────

        /// <summary>
        /// Tạo HandPoseCommData khi phát hiện pose.
        /// </summary>
        public static HandPoseCommData CreateDetected(string poseName, int poseIndex, HandPoseTest.HandSide handSide)
        {
            return new HandPoseCommData
            {
                eventType = EVENT_DETECTED,
                poseName = poseName,
                poseIndex = poseIndex,
                hand = handSide == HandPoseTest.HandSide.Left ? HAND_LEFT : HAND_RIGHT,
                timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
        }

        /// <summary>
        /// Tạo HandPoseCommData khi mất pose.
        /// </summary>
        public static HandPoseCommData CreateLost(string poseName, int poseIndex, HandPoseTest.HandSide handSide)
        {
            return new HandPoseCommData
            {
                eventType = EVENT_LOST,
                poseName = poseName,
                poseIndex = poseIndex,
                hand = handSide == HandPoseTest.HandSide.Left ? HAND_LEFT : HAND_RIGHT,
                timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
        }

        /// <summary>
        /// Serialize thành JSON string (sử dụng UnityEngine.JsonUtility).
        /// </summary>
        public string ToJson()
        {
            return UnityEngine.JsonUtility.ToJson(this);
        }

        public override string ToString()
        {
            return $"[HandPose] {eventType} | {hand} | {poseName} (idx={poseIndex})";
        }
    }
}

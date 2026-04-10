using UnityEngine;
using HandPoseDetection; // Sử dụng namespace của HandPoseTest

namespace GlassesHUD
{
    /// <summary>
    /// Điều khiển GlassesHUD bằng Hand Pose (cử chỉ ngón tay).
    /// </summary>
    public class GlassesHUDHandController : MonoBehaviour
    {
        [Header("=== References ===")]
        [Tooltip("Tham chiếu tới GlassesHUDUI để điều khiển HUD")]
        [SerializeField] private GlassesHUDUI glassesHUD;

        [Tooltip("Tham chiếu tới HandPoseTest để nhận diện cử chỉ")]
        [SerializeField] private HandPoseTest handPoseTest;

        [Header("=== Cài đặt ===")]
        [Tooltip("Bật/tắt log debug")]
        [SerializeField] private bool enableDebugLog = true;

        [Tooltip("Mặc định chỉ nhận cử chỉ từ tay này")]
        [SerializeField] private HandPoseTest.HandSide targetHand = HandPoseTest.HandSide.Right;

        // Tên các cử chỉ (theo chuẩn cấu hình trong HandPoseTest)
        private const string POSE_POINTING = "Pointing";         // 1 ngón
        private const string POSE_PEACE_SIGN = "Peace Sign";     // 2 ngón
        private const string POSE_THREE_FINGERS = "Three Fingers"; // 3 ngón
        private const string POSE_FIST = "Fist";                 // Nắm đấm

        [Header("=== Menu Navigation ===")]
        [Tooltip("Thời gian giữ 1 ngón (giây) để nhảy sang mục tiếp theo")]
        [SerializeField] private float scrollInterval = 1.0f;
        
        private float scrollTimer = 0f;
        private bool isHoldingPointing = false;

        void Start()
        {
            // Tự động tìm reference nếu chưa gán
            if (glassesHUD == null)
            {
                glassesHUD = FindObjectOfType<GlassesHUDUI>();
            }

            if (handPoseTest == null)
            {
                handPoseTest = FindObjectOfType<HandPoseTest>();
            }

            if (glassesHUD == null)
            {
                Debug.LogError("[GlassesHUDHandController] GlassesHUDUI not found!");
                enabled = false;
                return;
            }

            if (handPoseTest == null)
            {
                Debug.LogError("[GlassesHUDHandController] HandPoseTest not found!");
                enabled = false;
                return;
            }

            // Đăng ký nhận sự kiện từ HandPoseTest
            handPoseTest.OnPoseDetected += OnPoseDetected;
            
            Log("Initialization complete. Ready for Hand Pose detection on " + targetHand);
        }

        private void Update()
        {
            // Xử lý giữ 1 ngón tay để cuộn menu
            if (isHoldingPointing && glassesHUD != null && glassesHUD.isSelectionMenuActive)
            {
                // Gọi kiểm tra trực tiếp từ HandPoseTest nếu có hàm (ở đây giả lập bằng timer)
                // Để chính xác nhất, lý ra phải check handPoseTest.IsPoseActive nhưng script đó
                // có thể giới hạn cách gọi. Ta dùng biến isHoldingPointing set từ OnPoseDetected/Lost
                
                scrollTimer += Time.deltaTime;
                if (scrollTimer >= scrollInterval)
                {
                    scrollTimer = 0f; // reset timer
                    if (glassesHUD.scenarioManager != null)
                    {
                        glassesHUD.scenarioManager.NextScenario();
                        glassesHUD.UpdateScenarioMenuUI();
                        Log("🔄 Scrolling to next scenario.");
                    }
                }
            }
        }

        private void OnDestroy()
        {
            // Hủy đăng ký sự kiện khi object bị hủy
            if (handPoseTest != null)
            {
                handPoseTest.OnPoseDetected -= OnPoseDetected;
                handPoseTest.OnPoseLost -= OnPoseLost;
            }
        }

        private void OnPoseDetected(string poseName, int index, HandPoseTest.HandSide hand)
        {
            // Bỏ qua nếu không đúng tay cần bắt (thường là tay phải)
            if (hand != targetHand) return;

            Log($"Gesture detected: {poseName} (Hand: {hand})");

            // Nếu Menu Chọn Kịch Bản ĐANG BẬT
            if (glassesHUD != null && glassesHUD.isSelectionMenuActive)
            {
                switch (poseName)
                {
                    case POSE_POINTING: // 1 ngón tay -> Bắt đầu cuộn
                        isHoldingPointing = true;
                        scrollTimer = scrollInterval; // Cho nhảy ngay lập tức lần đầu tiên
                        break;

                    case POSE_FIST: // Nắm đấm -> Xác nhận chọn kịch bản
                        Log("✊ Selecting current scenario");
                        if (glassesHUD.scenarioManager != null)
                        {
                            glassesHUD.scenarioManager.ConfirmCurrentScenario(glassesHUD);
                        }
                        break;

                    case POSE_THREE_FINGERS: // 3 ngón tay -> Thoát Menu
                        Log("🤟 Exiting scenario selection menu");
                        glassesHUD.ResetToDefault();
                        break;
                }
                
                return; // Kết thúc xử lý event cho Menu, không chạy logic bên dưới
            }

            // DƯỚI ĐÂY LÀ LOGIC KHI MENU ĐANG TẮT (TRẠNG THÁI BÌNH THƯỜNG)
            switch (poseName)
            {
                case POSE_POINTING: // 1 ngón tay
                    Log("👉 1 finger gesture: Activating Scam Simulator");
                    if (glassesHUD.btnScamSimulater != null)
                    {
                        glassesHUD.btnScamSimulater.onClick.Invoke();
                    }
                    else
                    {
                        Debug.LogWarning("[GlassesHUDHandController] Scam Simulator button not assigned in GlassesHUDUI!");
                    }
                    break;

                case POSE_PEACE_SIGN: // 2 ngón tay
                    Log("✌️ 2 finger gesture: Activating Web Scam Simulator");
                    if (glassesHUD.btnWebScamSimulater != null)
                    {
                        glassesHUD.btnWebScamSimulater.onClick.Invoke();
                    }
                    else
                    {
                        Debug.LogWarning("[GlassesHUDHandController] Web Scam Simulator button not assigned in GlassesHUDUI!");
                    }
                    break;

                case POSE_THREE_FINGERS: // 3 ngón tay
                    Log("🤟 3 finger gesture: Back to default (Android Connection)");
                    glassesHUD.ResetToDefault();
                    // Hiển thị một tin nhắn cụ thể cho người dùng biết đã quay lại mặc định
                    glassesHUD.SetAIMessage("Returned to Android connection and audio streaming mode.");
                    break;
                
                default:
                    // Các cử chỉ khác không xử lý
                    break;
            }
        }

        private void OnPoseLost(string poseName, int index, HandPoseTest.HandSide hand)
        {
            if (hand != targetHand) return;

            if (poseName == POSE_POINTING)
            {
                isHoldingPointing = false;
                scrollTimer = 0f;
            }
        }

        private void Log(string message)
        {
            if (enableDebugLog)
            {
                Debug.Log($"[GlassesHUDHandController] {message}");
            }
        }
    }
}

using UnityEngine;
using System.Collections.Generic;

namespace GlassesHUD
{
    [System.Serializable]
    public class ScamScenario
    {
        public string scenarioName; // Tên hiển thị trên list (VD: "Sự cố chuyển nhận tiền")
        public string tagName;      // Tag dùng để tìm object (VD: "Scam_BankCall")
        [Tooltip("ID của cốt truyện sẽ được khởi động khi kịch bản chạy (tùy chọn)")]
        public string storyId;      // ID của StorySystem (VD: "CaiGiaCuaSuTuChoi")
    }

    /// <summary>
    /// Quản lý danh sách các tình huống Scam và kích hoạt/hủy kích hoạt Object theo Tag tương ứng.
    /// </summary>
    public class ScamScenarioManager : MonoBehaviour
    {
        [Header("=== Cấu hình kịch bản ===")]
        [Tooltip("Danh sách các tình huống Scam có sẵn để chọn")]
        public List<ScamScenario> scenarios = new List<ScamScenario>();

        private int currentIndex = 0;
        public int CurrentIndex => currentIndex;

        private string GetLocalizedText(string key, string fallback)
        {
            if (DanielLuong.StorySystem.Core.StorySystemController.Instance != null && 
                DanielLuong.StorySystem.Core.StorySystemController.Instance.Localization != null)
            {
                return DanielLuong.StorySystem.Core.StorySystemController.Instance.Localization.GetText(key, fallback);
            }
            return fallback;
        }

        void Start()
        {
            // Thiết lập giá trị mặc định nếu rỗng
            if (scenarios.Count == 0)
            {
                scenarios.Add(new ScamScenario { scenarioName = "Money transfer issue (Bank)", tagName = "Scam_BankCall", storyId = "CaiGiaCuaSuTuChoi" });
                scenarios.Add(new ScamScenario { scenarioName = "Impersonating police/authority", tagName = "Scam_Police", storyId = "" });
                scenarios.Add(new ScamScenario { scenarioName = "Large lottery prize scam", tagName = "Scam_Lottery", storyId = "" });
                scenarios.Add(new ScamScenario { scenarioName = "Easy job high salary recruitment", tagName = "Scam_Job", storyId = "" });
            }
        }

        /// <summary>
        /// Lấy tên kịch bản hiện tại đang chọn
        /// </summary>
        public string GetCurrentScenarioName()
        {
            if (scenarios.Count == 0) return GetLocalizedText("ui_no_scenario", "No scenario selected");
            return GetLocalizedText(scenarios[currentIndex].scenarioName, scenarios[currentIndex].scenarioName);
        }

        /// <summary>
        /// Chuyển focus sang kịch bản tiếp theo (cuộn tròn)
        /// </summary>
        public void NextScenario()
        {
            if (scenarios.Count == 0) return;
            currentIndex = (currentIndex + 1) % scenarios.Count;
        }

        /// <summary>
        /// Tắt tất cả các GameObjects thuộc tất cả kịch bản.
        /// Đồng thời dừng story hiện tại nếu có.
        /// </summary>
        public void DeactivateAllScenarios()
        {
            // Dừng story đang chạy nếu có
            if (DanielLuong.StorySystem.Core.StorySystemController.Instance != null && 
                DanielLuong.StorySystem.Core.StorySystemController.Instance.StoryManager != null)
            {
                DanielLuong.StorySystem.Core.StorySystemController.Instance.StoryManager.StopStory();
            }

            foreach (var sec in scenarios)
            {
                try
                {
                    GameObject[] activeObjects = GameObject.FindGameObjectsWithTag(sec.tagName);
                    foreach (GameObject obj in activeObjects)
                    {
                        obj.SetActive(false);
                    }
                }
                catch (UnityException e)
                {
                }
            }
            Debug.Log("[ScamScenarioManager] Deactivated all scenario objects.");
        }

        /// <summary>
        /// Xác nhận kịch bản hiện tại: Bật tất cả các object có Tag tương ứng.
        /// </summary>
        public void ConfirmCurrentScenario(GlassesHUDUI hudUI)
        {
            if (scenarios.Count == 0) return;

            ScamScenario currentSec = scenarios[currentIndex];

            // 1. Tắt tất cả các Object của tình huống cũ trước khi bật cái mới
            DeactivateAllScenarios();

            // 2. Tìm và Bật tất cả Object có Tag tương ứng tình huống mới bao gồm Inactive
            ActivateObjectsWithTag(currentSec.tagName);

            // 3. Cập nhật UI GlassesHUD
            Debug.Log($"[ScamScenarioManager] Activated scenario: {currentSec.scenarioName} (Tag: {currentSec.tagName})");
            
            if (hudUI != null)
            {
                hudUI.CloseScenarioSelectionMenu();
                hudUI.SetMode(GetLocalizedText("ui_mode_scam_sim", "Scam Simulation"));
                hudUI.ShowProcessing($"{GetLocalizedText("ui_running_scenario", "Running scenario:")}\n{GetLocalizedText(currentSec.scenarioName, currentSec.scenarioName)}");
            }

            // 4. Khởi động Story (nếu có cấu hình storyId)
            if (!string.IsNullOrEmpty(currentSec.storyId))
            {
                if (DanielLuong.StorySystem.Core.StorySystemController.Instance != null)
                {
                    Debug.Log($"[ScamScenarioManager] Starting story: {currentSec.storyId}");
                    DanielLuong.StorySystem.Core.StorySystemController.Instance.LoadStoryById(currentSec.storyId);
                }
                else
                {
                    Debug.LogWarning("[ScamScenarioManager] storyId configured but StorySystemController not found in Scene!");
                }
            }
        }

        /// <summary>
        /// Bật tất cả GameObjects (bao gồm cả Inactive) có chứa đoạn Tag được chỉ định
        /// Hàm này có thể hơi nặng nên chỉ gọi 1 lần khi Confirm.
        /// </summary>
        private void ActivateObjectsWithTag(string tag)
        {
            try
            {
                // Cách an toàn để tìm object đang tắt (inactive):
                Transform[] allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
                int count = 0;
                foreach (Transform t in allTransforms)
                {
                    // Tránh tác động đến prefabs chưa spawn (ẩn trong Asset)
                    if (t.hideFlags == HideFlags.None || t.hideFlags == HideFlags.HideInHierarchy)
                    {
                        if (t.CompareTag(tag))
                        {
                            t.gameObject.SetActive(true);
                            count++;
                        }
                    }
                }
                Debug.Log($"[ScamScenarioManager] Activated {count} objects with Tag '{tag}'");
            }
            catch (UnityException e)
            {
                Debug.LogWarning($"[ScamScenarioManager] Error finding Tag '{tag}'. Make sure this Tag is defined in the Tags & Layers window. Error details: {e.Message}");
            }
        }
    }
}

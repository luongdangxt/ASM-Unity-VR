using UnityEngine;
using DanielLuong.StorySystem.Core;

namespace DanielLuong.StorySystem.Runtime
{
    /// <summary>
    /// Script tiện ích để test kịch bản trong scene riêng.
    /// Gắn vào một GameObject trong scene test, set storyId trong Inspector,
    /// bấm Play là chạy ngay — không cần vào scene chính.
    /// </summary>
    public class StoryTestLoader : MonoBehaviour
    {
        [Header("Kịch Bản Cần Test")]
        [Tooltip("ID của story trong Resources/Story/<storyId>/<storyId>.json")]
        public string storyId = "TestScamDynamic";

        [Header("Cài Đặt")]
        [Tooltip("Tự động load và chạy story ngay khi vào Play Mode")]
        public bool autoLoadOnStart = true;

        [Tooltip("Delay (giây) trước khi tự động load. Dùng để chờ UI khởi tạo xong.")]
        public float loadDelay = 0.5f;

        private void Start()
        {
            if (autoLoadOnStart)
            {
                Invoke(nameof(LoadStory), loadDelay);
            }
        }

        /// <summary>
        /// Load kịch bản test. Có thể gọi thủ công hoặc bind vào nút trong Editor.
        /// </summary>
        [ContextMenu("Load Story Now")]
        public void LoadStory()
        {
            if (string.IsNullOrEmpty(storyId))
            {
                Debug.LogError("[StoryTestLoader] storyId chưa được điền trong Inspector!");
                return;
            }

            // --- Tự bootstrap StorySystemController nếu chưa có trong scene ---
            if (StorySystemController.Instance == null)
            {
                Debug.Log("[StoryTestLoader] Không tìm thấy StorySystemController → tự tạo...");
                GameObject sscGo = new GameObject("StorySystemController [Auto-Bootstrap]");
                StorySystemController ssc = sscGo.AddComponent<StorySystemController>();
                ssc.persistAcrossScenes = false; // Scene test không cần DontDestroyOnLoad
                // Chờ 1 frame để Awake() của StorySystemController hoàn tất
                Invoke(nameof(DoLoad), 0.05f);
                return;
            }

            DoLoad();
        }

        private void DoLoad()
        {
            // --- Bật PhoneChatPanel để PhoneChatController subscribe events qua OnEnable ---
            // PhoneChatController chỉ hoạt động khi GameObject của nó đang enabled.
            var phoneChatCtrl = FindObjectOfType<PhoneChatController>(includeInactive: true);
            if (phoneChatCtrl != null)
            {
                phoneChatCtrl.gameObject.SetActive(true);
                Debug.Log("[StoryTestLoader] ✅ Đã bật PhoneChatPanel.");
            }
            else
            {
                Debug.LogWarning("[StoryTestLoader] ⚠ Không tìm thấy PhoneChatController trong scene. " +
                                 "Hãy kéo ScamUICanvas prefab vào scene và bấm 'Build Scam UI Hierarchy'.");
            }

            Debug.Log($"[StoryTestLoader] ▶ Loading story: '{storyId}'");
            StorySystemController.Instance.LoadStoryById(storyId);
        }

        /// <summary>Dừng story hiện tại.</summary>
        [ContextMenu("Stop Story")]
        public void StopStory()
        {
            if (StorySystemController.Instance?.StoryManager != null)
            {
                StorySystemController.Instance.StoryManager.StopStory();
                Debug.Log("[StoryTestLoader] ⏹ Story đã dừng.");
            }
        }

        /// <summary>Restart: dừng rồi load lại từ đầu.</summary>
        [ContextMenu("Restart Story")]
        public void RestartStory()
        {
            StopStory();
            Invoke(nameof(LoadStory), 0.1f);
        }
    }
}

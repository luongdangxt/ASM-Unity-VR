using System.Collections;
using DanielLuong.StorySystem.Models;
using UnityEngine;

namespace DanielLuong.StorySystem.Core
{
    /// <summary>
    /// Controller tổng hợp duy nhất cho Story System.
    /// Chỉ cần gắn 1 script này trên 1 GameObject trong Scene.
    /// Nó sẽ tự khởi tạo và quản lý tất cả sub-manager bên trong.
    /// </summary>
    public class StorySystemController : MonoBehaviour
    {
        public static StorySystemController Instance { get; private set; }

        // ====== Public properties để các script khác truy cập ======
        public StoryManager StoryManager { get; private set; }
        public LocalizationManager Localization { get; private set; }
        public MediaManager Media { get; private set; }
        public StoryCommandProcessor CommandProcessor { get; private set; }
        public StorySceneManager SceneManager { get; private set; }
        public VariablesManager Variables { get; private set; }
        public SaveLoadManager SaveLoad { get; private set; }

        [Header("Story Settings")]
        [Tooltip("Có tự động DontDestroyOnLoad không?")]
        public bool persistAcrossScenes = true;

        [Header("Audio Settings")]
        [Tooltip("Tự động ngắt SFX khi người chơi chuyển sang Node mới (bấm Skip)")]
        public bool autoStopSFXOnNodeChange = true;

        [Header("Scene Management")]
        [Tooltip("Transform gốc chứa các scene GameObjects (VD: Environment)")]
        [SerializeField] private Transform environmentRoot;

        private void Awake()
        {
            // Singleton pattern — chỉ có 1 instance duy nhất
            if (Instance == null)
            {
                Instance = this;
                if (persistAcrossScenes)
                {
                    DontDestroyOnLoad(gameObject);
                }
                InitializeAllSystems();
            }
            else
            {
                Destroy(gameObject);
            }
        }

        /// <summary>
        /// Khởi tạo tất cả sub-system theo đúng thứ tự.
        /// Thứ tự quan trọng: Localization phải sẵn sàng trước khi Story play.
        /// </summary>
        private void InitializeAllSystems()
        {
            // 1. Plain classes — khởi tạo trước (không cần MonoBehaviour)
            Localization = new LocalizationManager();
            Variables = new VariablesManager();

            TextAsset globalLocAsset = Resources.Load<TextAsset>("UI/Global_en-US");
            if (globalLocAsset != null)
            {
                Localization.LoadGlobalLocalization(globalLocAsset.text);
            }
            else
            {
                Debug.LogWarning("[StorySystemController] Không tìm thấy file UI/Global_en-US.json");
            }

            // 2. MonoBehaviour components — add vào cùng GameObject
            Media = gameObject.AddComponent<MediaManager>();
            Media.Initialize();

            CommandProcessor = gameObject.AddComponent<StoryCommandProcessor>();
            CommandProcessor.Initialize();

            // 3. StorySceneManager (plain class)
            SceneManager = new StorySceneManager();

            // Đăng ký SceneCommandHandler vào CommandProcessor
            CommandProcessor.RegisterHandler(new SceneCommandHandler(SceneManager));

            // 4. StoryManager (plain class) — inject dependencies
            StoryManager = new StoryManager(Localization, Media, CommandProcessor);
            StoryManager.AutoStopSFXOnNodeChange = autoStopSFXOnNodeChange;

            // 5. SaveLoadManager — cần StoryManager reference
            SaveLoad = new SaveLoadManager(StoryManager);

            StoryManager.OnStoryEnded += HandleStoryEnded;

            Debug.Log("[StorySystemController] ✅ Tất cả hệ thống Story đã khởi tạo thành công!");
        }

        private void OnDestroy()
        {
            if (StoryManager != null)
            {
                StoryManager.OnStoryEnded -= HandleStoryEnded;
            }
        }

        private void HandleStoryEnded(string storyId)
        {
            if (SceneManager != null)
            {
                SceneManager.DeactivateAllScenes();
            }
            if (Variables != null)
            {
                Variables.ResetAll();
            }
            Debug.Log($"[StorySystemController] Đã dọn dẹp biến và scene cho story: {storyId}");
        }

        /// <summary>
        /// Tiện ích: Load story bằng story ID trực tiếp.
        /// </summary>
        public void LoadStoryById(string storyId)
        {
            TextAsset storyFile = Resources.Load<TextAsset>($"Story/{storyId}/{storyId}");
            if (storyFile != null)
            {
                Debug.Log($"[StorySystemController] Đang load story: {storyId}");
                
                // Bước 1: Load story KHÔNG auto-start (cần setup scene config trước)
                StoryManager.LoadStory(storyFile.text, autoStart: false);

                // Bước 2: Setup Scene Manager TRƯỚC khi story bắt đầu chạy
                if (StoryManager.CurrentStory?.SceneConfig != null && environmentRoot != null)
                {
                    SceneManager.SetupConfig(StoryManager.CurrentStory.SceneConfig, environmentRoot);
                    Debug.Log($"[StorySystemController] ✅ Scene config đã được setup cho story: {storyId}");
                }
                else if (environmentRoot == null)
                {
                    Debug.LogWarning($"[StorySystemController] environmentRoot chưa được gán trong Inspector. Scene management sẽ không hoạt động.");
                }

                // Bước 3: Bây giờ mới start story — scene commands sẽ hoạt động đúng
                StoryManager.StartStory();
            }
            else
            {
                Debug.LogError($"[StorySystemController] Không tìm thấy file JSON: Resources/Story/{storyId}/{storyId}");
            }
        }
    }
}

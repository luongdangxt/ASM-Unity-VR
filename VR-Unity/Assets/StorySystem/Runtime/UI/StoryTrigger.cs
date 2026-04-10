using UnityEngine;
using UnityEngine.Events;
using DanielLuong.StorySystem.Core;

namespace DanielLuong.StorySystem.Runtime
{
    /// <summary>
    /// Component gắn vào NPC hoặc Trigger Area để kích hoạt Story.
    /// Tham chiếu tới StorySystemController thay vì StoryManager singleton.
    /// </summary>
    public class StoryTrigger : MonoBehaviour
    {
        [Header("Story Settings")]
        [Tooltip("ID của Story (tên file JSON) muốn play.")]
        public string storyId;
        
        [Tooltip("Có tự động Play khi Start Scene không?")]
        public bool playOnStart = false;

        [Header("Events")]
        public UnityEvent onStoryTriggered;

        private void Start()
        {
            if (playOnStart)
            {
                StartCoroutine(TriggerStoryDelayed());
            }
        }

        private System.Collections.IEnumerator TriggerStoryDelayed()
        {
            // Chờ 2 frame để đảm bảo mọi Awake() và Start() đã chạy xong
            // (StorySystemController.Awake → StoryPlayerUI.Start → rồi mới TriggerStory)
            yield return null;
            yield return null;
            TriggerStory();
        }

        /// <summary>
        /// Gọi hàm này từ UI Button, hoặc các script khác (ví dụ: lại gần NPC nhấn E, Player đi vào Trigger Area...)
        /// </summary>
        public void TriggerStory()
        {
            if (string.IsNullOrEmpty(storyId))
            {
                Debug.LogWarning("[StoryTrigger] Chưa điền Story ID để chạy!");
                return;
            }

            if (StorySystemController.Instance == null)
            {
                Debug.LogError("[StoryTrigger] Không tìm thấy StorySystemController trong Scene!");
                return;
            }

            // Gọi Event tiện ích cho các chức năng khác (VD: Tắt Move của Player)
            onStoryTriggered?.Invoke();

            // Load story thông qua Controller
            StorySystemController.Instance.LoadStoryById(storyId);
        }

        // Ví dụ: Bật Story khi có Player đi vào vùng Collider
        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                TriggerStory();
            }
        }
    }
}

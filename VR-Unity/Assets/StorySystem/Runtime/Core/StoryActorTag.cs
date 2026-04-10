using UnityEngine;

namespace DanielLuong.StorySystem.Core
{
    /// <summary>
    /// Component gắn vào GameObject trong scene để đăng ký nó với AnimationDirector.
    /// Cho phép Story System tham chiếu đến object này theo tên trong JSON commands.
    /// </summary>
    public class StoryActorTag : MonoBehaviour
    {
        [Tooltip("ID duy nhất để Story System tham chiếu đến object này. Ví dụ: 'Warrior', 'Boss', 'Door_01'")]
        public string actorId;

        private void Awake()
        {
            if (AnimationDirector.Instance != null)
            {
                RegisterSelf();
            }
        }

        private void Start()
        {
            // Thử đăng ký lại nếu AnimationDirector chưa sẵn sàng lúc Awake
            if (AnimationDirector.Instance != null)
            {
                RegisterSelf();
            }
        }

        private void RegisterSelf()
        {
            if (!string.IsNullOrEmpty(actorId))
            {
                AnimationDirector.Instance.RegisterActor(actorId, gameObject);
            }
            else
            {
                Debug.LogWarning($"[StoryActorTag] Actor ID is empty on: {gameObject.name}. Using gameObject name instead.");
                actorId = gameObject.name;
                AnimationDirector.Instance.RegisterActor(actorId, gameObject);
            }
        }

        private void OnDestroy()
        {
            if (AnimationDirector.Instance != null && !string.IsNullOrEmpty(actorId))
            {
                AnimationDirector.Instance.UnregisterActor(actorId);
            }
        }
    }
}

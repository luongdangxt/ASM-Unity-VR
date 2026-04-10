using System.Collections;
using UnityEngine;
using DanielLuong.StorySystem.Models;

namespace DanielLuong.StorySystem.Core
{
    /// <summary>
    /// ICommandHandler xử lý các lệnh liên quan đến Scene Management.
    /// Hỗ trợ 2 loại command:
    /// - "scene_setup": Bật scene ngay lập tức (không hiệu ứng), dùng cho scene đầu tiên.
    /// - "scene_transition": Chuyển sang scene mới (tắt scene cũ, bật scene mới).
    /// 
    /// Ví dụ trong JSON:
    /// {
    ///     "type": "scene_setup",
    ///     "target": "scene1_phone",
    ///     "params": {},
    ///     "wait": true
    /// }
    /// {
    ///     "type": "scene_transition",
    ///     "target": "scene2_interview_room",
    ///     "params": {},
    ///     "wait": true
    /// }
    /// </summary>
    public class SceneCommandHandler : ICommandHandler
    {
        private StorySceneManager _sceneManager;

        public SceneCommandHandler(StorySceneManager sceneManager)
        {
            _sceneManager = sceneManager;
        }

        public bool CanHandle(string commandType)
        {
            return commandType == "scene_setup" || commandType == "scene_transition";
        }

        public IEnumerator ExecuteCommand(StoryCommand command)
        {
            if (_sceneManager == null)
            {
                Debug.LogWarning("[SceneCommandHandler] StorySceneManager chưa được khởi tạo!");
                yield break;
            }

            string sceneId = command.Target;

            if (string.IsNullOrEmpty(sceneId))
            {
                Debug.LogWarning($"[SceneCommandHandler] Command '{command.CommandType}' thiếu target (scene_id).");
                yield break;
            }

            switch (command.CommandType)
            {
                case "scene_setup":
                    _sceneManager.SetupScene(sceneId);
                    break;

                case "scene_transition":
                    _sceneManager.TransitionScene(sceneId);
                    break;
            }

            yield return null;
        }
    }
}

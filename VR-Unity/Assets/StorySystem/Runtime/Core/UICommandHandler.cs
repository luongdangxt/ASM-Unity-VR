using System.Collections;
using UnityEngine;
using DanielLuong.StorySystem.Models;
using DanielLuong.StorySystem.Runtime;

namespace DanielLuong.StorySystem.Core
{
    /// <summary>
    /// Handler xử lý các lệnh UI: ui_fade (fade đen/sáng màn hình).
    /// 
    /// Ví dụ JSON:
    /// {
    ///     "type": "ui_fade",
    ///     "target": "screen",
    ///     "params": { "from": 0.0, "to": 1.0, "duration": 1.0 },
    ///     "wait": true
    /// }
    /// </summary>
    public class UICommandHandler : ICommandHandler
    {
        public bool CanHandle(string commandType)
        {
            // Trim để tránh lỗi khoảng trắng thừa trong JSON
            string cmd = commandType.Trim();
            return cmd == "ui_fade" 
                || cmd == "ui_show_image" 
                || cmd == "ui_hide_image";
        }

        public IEnumerator ExecuteCommand(StoryCommand command)
        {
            // Tìm StoryPlayerUI trong scene
            var playerUI = Object.FindObjectOfType<StoryPlayerUI>();
            if (playerUI == null)
            {
                Debug.LogWarning("[UICommandHandler] Không tìm thấy StoryPlayerUI trong scene!");
                yield break;
            }

            string cmd = command.CommandType.Trim();
            switch (cmd)
            {
                case "ui_fade":
                    yield return HandleFade(playerUI, command);
                    break;

                case "ui_show_image":
                    yield return HandleShowImage(playerUI, command);
                    break;

                case "ui_hide_image":
                    yield return HandleHideImage(playerUI, command);
                    break;
            }
        }

        /// <summary>
        /// Xử lý ui_fade.
        /// Params hỗ trợ:
        ///   - from (float): Alpha bắt đầu (mặc định 0)
        ///   - to (float): Alpha kết thúc (mặc định 1)
        ///   - duration (float): Thời gian fade (giây, mặc định 1)
        ///   - hold (float): Thời gian giữ nguyên alpha SAU khi fade xong (giây, mặc định 0)
        ///   - autoReverse (bool): Tự động fade ngược sau hold (mặc định true nếu có hold)
        /// 
        /// Ví dụ JSON (fade đen, giữ 2 giây, tự sáng lại):
        /// { "from": 0, "to": 1, "duration": 1.0, "hold": 2.0 }
        /// 
        /// Ví dụ JSON (fade đen, giữ mãi, KHÔNG tự sáng):
        /// { "from": 0, "to": 1, "duration": 1.0, "hold": 2.0, "autoReverse": false }
        /// </summary>
        private IEnumerator HandleFade(StoryPlayerUI playerUI, StoryCommand command)
        {
            float from = command.GetFloat("from", 0f);
            float to = command.GetFloat("to", 1f);
            float duration = command.GetFloat("duration", 1f);
            float hold = command.GetFloat("hold", 0f);
            // Mặc định autoReverse = true khi có hold, giúp fade tự quay về trạng thái ban đầu
            bool autoReverse = command.GetBool("autoReverse", hold > 0f);

            bool fadeToBlack = to > from;

            Debug.Log($"[UICommandHandler] ui_fade: from={from} to={to} duration={duration} hold={hold} autoReverse={autoReverse}");

            // Set alpha ban đầu (tương thích cả OVR fade và Canvas fade)
            playerUI.SetFadeAlpha(from);

            // Chạy fade (from → to)
            var fadeCoroutine = playerUI.FadeScreen(fadeToBlack, duration);
            if (fadeCoroutine != null)
            {
                yield return fadeCoroutine;
            }

            // Giữ nguyên alpha (hold) nếu có
            if (hold > 0f)
            {
                yield return new WaitForSeconds(hold);
            }

            // Tự động fade ngược (to → from) sau hold
            if (autoReverse)
            {
                bool reverseFadeToBlack = from > to; // Ngược lại hướng ban đầu
                var reverseCoroutine = playerUI.FadeScreen(reverseFadeToBlack, duration);
                if (reverseCoroutine != null)
                {
                    yield return reverseCoroutine;
                }
                Debug.Log($"[UICommandHandler] ui_fade: auto-reverse hoàn tất → alpha={from}");
            }
        }

        private IEnumerator HandleShowImage(StoryPlayerUI playerUI, StoryCommand command)
        {
            string imageKey = command.Target;
            float duration = command.GetFloat("duration", 0.5f);
            string transition = command.GetString("transition", "fade");

            Debug.Log($"[UICommandHandler] ui_show_image: {imageKey}");

            var routine = playerUI.ShowCGImage(imageKey, duration, transition);
            if (routine != null)
            {
                yield return routine;
            }
        }

        private IEnumerator HandleHideImage(StoryPlayerUI playerUI, StoryCommand command)
        {
            float duration = command.GetFloat("duration", 0.5f);
            string transition = command.GetString("transition", "fade");

            Debug.Log($"[UICommandHandler] ui_hide_image");

            var routine = playerUI.HideCGImage(duration, transition);
            if (routine != null)
            {
                yield return routine;
            }
        }
    }
}

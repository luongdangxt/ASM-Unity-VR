using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DanielLuong.StorySystem.Models;

namespace DanielLuong.StorySystem.Core
{
    /// <summary>
    /// Giao diện cho các Handler chuyên biệt (VD: AnimHandler, VfxHandler)
    /// </summary>
    public interface ICommandHandler
    {
        bool CanHandle(string commandType);
        IEnumerator ExecuteCommand(StoryCommand command);
    }

    /// <summary>
    /// Pipeline trung tâm diễn giải mảng Commands thành các hành động thực tế trên Scene.
    /// Không còn là singleton — được Controller tạo như component con.
    /// </summary>
    public class StoryCommandProcessor : MonoBehaviour
    {
        private List<ICommandHandler> _handlers = new List<ICommandHandler>();

        public void Initialize()
        {
            RegisterDefaultHandlers();
        }

        /// <summary>
        /// Cho phép game khác nhau tự đăng ký bộ Handler 3D/2D riêng biệt của nó.
        /// Handler mới sẽ được chèn trước DebugCommandHandler (fallback) nếu có,
        /// đảm bảo handler chuyên biệt luôn được kiểm tra ưu tiên.
        /// </summary>
        public void RegisterHandler(ICommandHandler handler)
        {
            if (_handlers.Contains(handler)) return;

            // Tìm vị trí của DebugCommandHandler (fallback) — luôn phải ở cuối
            int fallbackIndex = _handlers.FindIndex(h => h is DebugCommandHandler);
            if (fallbackIndex >= 0)
            {
                // Chèn trước fallback
                _handlers.Insert(fallbackIndex, handler);
            }
            else
            {
                _handlers.Add(handler);
            }
        }

        private void RegisterDefaultHandlers()
        {
            // Đăng ký Handler thực tế để tương tác với Animation, Audio, UI...
            RegisterHandler(new AnimCommandHandler());
            RegisterHandler(new UICommandHandler());
            RegisterHandler(new AudioCommandHandler());
            
            // Xóa hoặc comment DebugCommandHandler để nó không hiển thị các lệnh ảo nữa,
            // (hoặc chỉ đăng ký nó như fallback)
            RegisterHandler(new DebugCommandHandler());
        }

        /// <summary>
        /// Điểm vào (Entry point) để StoryManager báo chạy một đống commands.
        /// </summary>
        public void Execute(List<StoryCommand> commands, Action onComplete)
        {
            if (commands == null || commands.Count == 0)
            {
                onComplete?.Invoke();
                return;
            }

            StartCoroutine(ExecuteRoutine(commands, onComplete));
        }

        private IEnumerator ExecuteRoutine(List<StoryCommand> commands, Action onComplete)
        {
            foreach (var cmd in commands)
            {
                if (string.IsNullOrEmpty(cmd.CommandType)) continue;

                ICommandHandler validHandler = null;

                foreach (var handler in _handlers)
                {
                    if (handler.CanHandle(cmd.CommandType))
                    {
                        validHandler = handler;
                        break;
                    }
                }

                if (validHandler != null)
                {
                    if (cmd.Wait)
                    {
                        yield return StartCoroutine(validHandler.ExecuteCommand(cmd));
                    }
                    else
                    {
                        StartCoroutine(validHandler.ExecuteCommand(cmd));
                    }
                }
                else
                {
                    Debug.LogWarning($"[StoryCommand] Không tìm thấy Handler nào hỗ trợ lệnh: {cmd.CommandType}");
                }
            }

            onComplete?.Invoke();
        }

        /// <summary>
        /// Dừng tất cả các lệnh đang chạy.
        /// </summary>
        public void StopAllCommands()
        {
            StopAllCoroutines();
        }
    }

    /// <summary>
    /// Handler xử lý các lệnh liên quan đến Animation của Actor
    /// </summary>
    public class AnimCommandHandler : ICommandHandler
    {
        public bool CanHandle(string commandType)
        {
            return commandType == "anim_trigger" || commandType == "anim_play";
        }

        public IEnumerator ExecuteCommand(StoryCommand command)
        {
            if (AnimationDirector.Instance == null)
            {
                Debug.LogWarning("[AnimCommandHandler] AnimationDirector is missing in the scene!");
                yield break;
            }

            if (command.CommandType == "anim_trigger")
            {
                if (command.Params != null && command.Params.TryGetValue("trigger", out object triggerObj))
                {
                    AnimationDirector.Instance.SetAnimTrigger(command.Target, triggerObj.ToString());
                }
                // Anim Trigger thường không có duration chờ chính xác, 
                // nhưng nếu cần wait, có thể wait một 1s hoặc viết thêm logic.
                if (command.Wait) yield return new WaitForSeconds(0.5f);
            }
            else if (command.CommandType == "anim_play")
            {
                if (command.Params != null && command.Params.TryGetValue("clip", out object clipObj))
                {
                    var routine = AnimationDirector.Instance.PlayAnimation(command.Target, clipObj.ToString());
                    if (command.Wait && routine != null)
                    {
                        yield return routine;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Handler Test ảo để bắn Debug.Log cho các lệnh chưa được lập trình thực tế
    /// </summary>
    public class DebugCommandHandler : ICommandHandler
    {
        public bool CanHandle(string commandType)
        {
            // Trở thành fallback cho các lệnh chưa có handler
            return true;
        }

        public IEnumerator ExecuteCommand(StoryCommand command)
        {
            string log = $"[CommandHandler Debug] Skip lệnh chưa có logic: {command.CommandType} | Target: {command.Target}";
            Debug.Log(log);

            if (command.Wait)
            {
                yield return new WaitForSeconds(0.5f);
            }
        }
    }

    /// <summary>
    /// Handler xử lý các lệnh liên quan đến Audio (hiệu ứng SFX)
    /// </summary>
    public class AudioCommandHandler : ICommandHandler
    {
        public bool CanHandle(string commandType)
        {
            return commandType == "audio_sfx";
        }

        public IEnumerator ExecuteCommand(StoryCommand command)
        {
            if (StorySystemController.Instance?.Media == null)
            {
                Debug.LogWarning("[AudioCommandHandler] MediaManager is missing!");
                yield break;
            }

            if (command.CommandType == "audio_sfx")
            {
                float volume = 1f;
                if (command.Params != null && command.Params.TryGetValue("volume", out object volObj))
                {
                    if (float.TryParse(volObj.ToString(), out float parsedVol))
                    {
                        volume = parsedVol;
                    }
                }

                // Gọi PlaySFX từ MediaManager hiện tại
                StorySystemController.Instance.Media.PlaySFX(command.Target, volume);

                // SFX thường có wait = false, nhưng lỡ set = true thì wait 1 tẹo
                if (command.Wait)
                {
                    yield return new WaitForSeconds(0.5f);
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace DanielLuong.StorySystem.Models
{
    [Serializable]
    public class StoryData
    {
        [JsonProperty("story_id")]
        public string StoryId { get; set; }

        [JsonProperty("start_node_id")]
        public string StartNodeId { get; set; }

        [JsonProperty("scene_config")]
        public StorySceneConfig SceneConfig { get; set; }

        [JsonProperty("nodes")]
        public Dictionary<string, StoryNode> Nodes { get; set; } = new Dictionary<string, StoryNode>();
    }

    [Serializable]
    public class StoryNode
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("type")]
        [JsonConverter(typeof(StringEnumConverter))]
        public NodeType Type { get; set; }

        [JsonProperty("character_id")]
        public string CharacterId { get; set; }

        [JsonProperty("text_key")]
        public string TextKey { get; set; }

        [JsonProperty("next_node")]
        public string NextNode { get; set; }

        [JsonProperty("choices")]
        public List<StoryChoice> Choices { get; set; }

        [JsonProperty("event_name")]
        public string EventName { get; set; }

        [JsonProperty("event_params")]
        public string[] EventParams { get; set; }

        [JsonProperty("target_story_id")]
        public string TargetStoryId { get; set; }

        [JsonProperty("target_node_id")]
        public string TargetNodeId { get; set; }

        // ===== MỚI: Media & Command System =====

        /// <summary>
        /// Dữ liệu media shortcut (voice, bgm) gắn inline vào node.
        /// </summary>
        [JsonProperty("media")]
        public NodeMediaData Media { get; set; }

        /// <summary>
        /// Danh sách lệnh (commands) sẽ được thực thi khi node được kích hoạt.
        /// Pipeline xử lý tuần tự hoặc song song tùy thuộc vào thuộc tính "wait" của mỗi command.
        /// </summary>
        [JsonProperty("commands")]
        public List<StoryCommand> Commands { get; set; }

        /// <summary>
        /// Tag xác định loại UI sẽ hiển thị nội dung node này.
        /// Giá trị: null/"dialogue" (TextBox thường), "phone" (Phone Chat), "notification" (Panel thông báo).
        /// </summary>
        [JsonProperty("ui_tag")]
        public string UiTag { get; set; }

        // Vị trí Node trên Graph Editor (không dùng cho runtime nhưng cần để lưu file)
        [JsonProperty("editor_position_x")]
        public float EditorPositionX { get; set; }

        [JsonProperty("editor_position_y")]
        public float EditorPositionY { get; set; }
    }

    [Serializable]
    public enum NodeType
    {
        Dialogue,
        Branch,
        Event,
        LinkStory,
        Start,
        End
    }

    [Serializable]
    public class StoryChoice
    {
        [JsonProperty("text_key")]
        public string TextKey { get; set; }

        [JsonProperty("next_node")]
        public string NextNode { get; set; }

        [JsonProperty("condition")]
        public StoryCondition Condition { get; set; }
    }

    [Serializable]
    public class StoryCondition
    {
        [JsonProperty("var")]
        public string VariableName { get; set; }

        [JsonProperty("op")]
        public string Operator { get; set; } // ">=", "==", "<=", "!=", ">", "<"

        [JsonProperty("value")]
        public object Value { get; set; }
    }

    // ===== SCENE CONFIG =====

    /// <summary>
    /// Cấu hình danh sách các cảnh (scene) trong story.
    /// Cho phép engine biết scene_id nào map với GameObject nào trong hierarchy.
    /// </summary>
    [Serializable]
    public class StorySceneConfig
    {
        [JsonProperty("scenes")]
        public List<SceneDefinition> Scenes { get; set; } = new List<SceneDefinition>();
    }

    /// <summary>
    /// Định nghĩa một cảnh (scene) trong story.
    /// </summary>
    [Serializable]
    public class SceneDefinition
    {
        /// <summary>
        /// ID duy nhất của scene, dùng để tham chiếu từ commands.
        /// Ví dụ: "scene1_phone", "scene2_interview_room"
        /// </summary>
        [JsonProperty("scene_id")]
        public string SceneId { get; set; }

        /// <summary>
        /// Tên GameObject chính xác trong Unity Hierarchy (con của Environment root).
        /// Ví dụ: "Scene1_Phone", "Scene2_InterviewRoom"
        /// </summary>
        [JsonProperty("gameobject_name")]
        public string GameObjectName { get; set; }

        /// <summary>
        /// Node ID đầu tiên khi scene này bắt đầu (tùy chọn, dùng để tham chiếu).
        /// </summary>
        [JsonProperty("start_node")]
        public string StartNode { get; set; }
    }

    // ===== CÁC CLASS MỚI =====

    /// <summary>
    /// Dữ liệu media shortcut thường dùng cho Dialogue Node.
    /// Cho phép cấu hình nhanh voice và BGM mà không cần viết command đầy đủ.
    /// </summary>
    [Serializable]
    public class NodeMediaData
    {
        /// <summary>
        /// Key của voice-over AudioClip trong Resources/Audio/Voice/
        /// </summary>
        [JsonProperty("voice_clip")]
        public string VoiceClip { get; set; }

        /// <summary>
        /// Key của nhạc nền AudioClip trong Resources/Audio/BGM/
        /// </summary>
        [JsonProperty("bgm_key")]
        public string BgmKey { get; set; }

        /// <summary>
        /// Volume của voice (0.0 - 1.0), mặc định 1.0
        /// </summary>
        [JsonProperty("voice_volume")]
        public float VoiceVolume { get; set; } = 1f;

        /// <summary>
        /// Volume của BGM (0.0 - 1.0), mặc định 0.8
        /// </summary>
        [JsonProperty("bgm_volume")]
        public float BgmVolume { get; set; } = 0.8f;

        /// <summary>
        /// Thời gian fade in BGM (giây), mặc định 1.0
        /// </summary>
        [JsonProperty("bgm_fade_in")]
        public float BgmFadeIn { get; set; } = 1f;
    }

    /// <summary>
    /// Đơn vị lệnh trong Command Pipeline.
    /// Mỗi StoryCommand đại diện cho một hành động cụ thể (phát audio, chạy animation, v.v.)
    /// </summary>
    [Serializable]
    public class StoryCommand
    {
        /// <summary>
        /// Loại lệnh. Ví dụ: "audio_bgm", "audio_sfx", "audio_voice", "audio_stop",
        /// "anim_play", "anim_trigger", "anim_param",
        /// "vfx_play", "vfx_screen",
        /// "cam_shake", "cam_move", "cam_zoom",
        /// "ui_fade", "ui_show_image", "ui_hide_image",
        /// "scene_setup", "scene_transition",
        /// "wait"
        /// </summary>
        [JsonProperty("type")]
        public string CommandType { get; set; }

        /// <summary>
        /// Đối tượng mục tiêu (tên clip, tên object, prefab key, v.v.)
        /// </summary>
        [JsonProperty("target")]
        public string Target { get; set; }

        /// <summary>
        /// Dictionary tham số linh hoạt. Ví dụ: { "volume": 0.8, "fade_in": 2.0 }
        /// </summary>
        [JsonProperty("params")]
        public Dictionary<string, object> Params { get; set; } = new Dictionary<string, object>();

        /// <summary>
        /// Nếu true, pipeline sẽ đợi command này hoàn thành trước khi chạy command tiếp theo.
        /// Nếu false (mặc định), command sẽ fire-and-forget.
        /// </summary>
        [JsonProperty("wait")]
        public bool Wait { get; set; } = false;

        // === Helper methods để lấy params an toàn ===

        public float GetFloat(string key, float defaultValue = 0f)
        {
            if (Params != null && Params.TryGetValue(key, out object val))
            {
                try { return Convert.ToSingle(val); }
                catch { return defaultValue; }
            }
            return defaultValue;
        }

        public int GetInt(string key, int defaultValue = 0)
        {
            if (Params != null && Params.TryGetValue(key, out object val))
            {
                try { return Convert.ToInt32(val); }
                catch { return defaultValue; }
            }
            return defaultValue;
        }

        public string GetString(string key, string defaultValue = "")
        {
            if (Params != null && Params.TryGetValue(key, out object val))
            {
                return val?.ToString() ?? defaultValue;
            }
            return defaultValue;
        }

        public bool GetBool(string key, bool defaultValue = false)
        {
            if (Params != null && Params.TryGetValue(key, out object val))
            {
                try { return Convert.ToBoolean(val); }
                catch { return defaultValue; }
            }
            return defaultValue;
        }
    }
}

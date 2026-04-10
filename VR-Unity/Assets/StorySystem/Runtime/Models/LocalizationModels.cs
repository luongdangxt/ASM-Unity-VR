using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace DanielLuong.StorySystem.Models
{
    [Serializable]
    public class LocalizationData
    {
        [JsonProperty("language_code")]
        public string LanguageCode { get; set; } // e.g., "vi-VN", "en-US"

        [JsonProperty("entries")]
        public Dictionary<string, string> Entries { get; set; } = new Dictionary<string, string>();
    }
}

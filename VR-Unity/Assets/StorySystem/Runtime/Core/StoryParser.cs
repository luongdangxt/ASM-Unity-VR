using Newtonsoft.Json;
using DanielLuong.StorySystem.Models;
using UnityEngine;

namespace DanielLuong.StorySystem.Core
{
    public static class StoryParser
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            Formatting = Formatting.Indented
        };

        public static StoryData DeserializeStory(string json)
        {
            try
            {
                return JsonConvert.DeserializeObject<StoryData>(json, Settings);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[StoryParser] Failed to deserialize story: {e.Message}");
                return null;
            }
        }

        public static string SerializeStory(StoryData data)
        {
            return JsonConvert.SerializeObject(data, Settings);
        }

        public static LocalizationData DeserializeLocalization(string json)
        {
            try
            {
                return JsonConvert.DeserializeObject<LocalizationData>(json, Settings);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[StoryParser] Failed to deserialize localization: {e.Message}");
                return null;
            }
        }

        public static string SerializeLocalization(LocalizationData data)
        {
            return JsonConvert.SerializeObject(data, Settings);
        }
    }
}

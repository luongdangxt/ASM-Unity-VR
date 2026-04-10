using System.Collections.Generic;
using DanielLuong.StorySystem.Models;
using UnityEngine;

namespace DanielLuong.StorySystem.Core
{
    /// <summary>
    /// Quản lý dữ liệu ngôn ngữ cho Story System.
    /// Không còn là MonoBehaviour — được Controller khởi tạo trực tiếp.
    /// </summary>
    public class LocalizationManager
    {
        private Dictionary<string, string> _globalLocalization = new Dictionary<string, string>();
        private Dictionary<string, string> _storyLocalization = new Dictionary<string, string>();
        
        public string CurrentLanguage { get; private set; } = "vi-VN";

        public void LoadGlobalLocalization(string json)
        {
            var data = StoryParser.DeserializeLocalization(json);
            if (data != null)
            {
                _globalLocalization = data.Entries;
                CurrentLanguage = data.LanguageCode;
                Debug.Log($"[LocalizationManager] Loaded Global UI language: {CurrentLanguage}. Words: {(_globalLocalization != null ? _globalLocalization.Count : 0)}");
            }
        }

        public void LoadStoryLocalization(string json)
        {
            var data = StoryParser.DeserializeLocalization(json);
            if (data != null)
            {
                _storyLocalization = data.Entries;
                // Keep the language code from the global or update
                // CurrentLanguage = data.LanguageCode;
                Debug.Log($"[LocalizationManager] Loaded Story language. Words: {(_storyLocalization != null ? _storyLocalization.Count : 0)}");
            }
            else
            {
                Debug.LogError("[LocalizationManager] Dữ liệu json ngôn ngữ bị null sau khi parse!");
            }
        }

        /// <summary>
        /// Kiểm tra key có tồn tại trong bảng dịch không (không log warning).
        /// </summary>
        public bool HasKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            return _storyLocalization.ContainsKey(key) || _globalLocalization.ContainsKey(key);
        }

        public string GetText(string key, string fallback = null)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            
            if (_storyLocalization.TryGetValue(key, out string value))
            {
                return value;
            }
            if (_globalLocalization.TryGetValue(key, out string globalValue))
            {
                return globalValue;
            }
            
            // Debug.LogWarning($"[LocalizationManager] Key not found: {key}");
            return fallback != null ? fallback : key;
        }
    }
}

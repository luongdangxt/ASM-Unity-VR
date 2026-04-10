using System;
using System.Collections.Generic;
using UnityEngine;

namespace DanielLuong.StorySystem.Core
{
    /// <summary>
    /// Quản lý lưu/load tiến độ Story.
    /// Không còn là MonoBehaviour — được Controller khởi tạo trực tiếp.
    /// </summary>
    public class SaveLoadManager
    {
        private const string SAVE_KEY = "DanielLuongStorySave";

        private StoryManager _storyManager;

        [Serializable]
        public class StorySaveData
        {
            public string CurrentStoryId;
            public string CurrentNodeId;
            public List<string> VisitedNodes = new List<string>();
        }

        public SaveLoadManager(StoryManager storyManager)
        {
            _storyManager = storyManager;
        }

        public void SaveGame()
        {
            if (_storyManager.CurrentStory == null) return;

            var data = new StorySaveData
            {
                CurrentStoryId = _storyManager.CurrentStory.StoryId,
                CurrentNodeId = _storyManager.CurrentNode.Id,
            };

            string json = JsonUtility.ToJson(data);
            PlayerPrefs.SetString(SAVE_KEY, json);
            PlayerPrefs.Save();
            Debug.Log("[SaveLoadManager] Game Saved.");
        }

        public void LoadGame()
        {
            if (!PlayerPrefs.HasKey(SAVE_KEY)) return;

            string json = PlayerPrefs.GetString(SAVE_KEY);
            var data = JsonUtility.FromJson<StorySaveData>(json);

            Debug.Log($"[SaveLoadManager] Loading story: {data.CurrentStoryId}, Node: {data.CurrentNodeId}");

            // Load lại story JSON từ Resources
            var storyFile = Resources.Load<TextAsset>($"Story/{data.CurrentStoryId}/{data.CurrentStoryId}");
            if (storyFile != null)
            {
                // Load story nhưng KHÔNG auto-start (cần setup scene config trước nếu có)
                _storyManager.LoadStory(storyFile.text, autoStart: false);

                // Nhảy đến node đã lưu thay vì bắt đầu từ đầu
                if (!string.IsNullOrEmpty(data.CurrentNodeId))
                {
                    _storyManager.GoToNode(data.CurrentNodeId);
                }
                else
                {
                    _storyManager.StartStory();
                }
            }
            else
            {
                Debug.LogError($"[SaveLoadManager] Không tìm thấy file story: Story/{data.CurrentStoryId}/{data.CurrentStoryId}");
            }
        }
    }
}

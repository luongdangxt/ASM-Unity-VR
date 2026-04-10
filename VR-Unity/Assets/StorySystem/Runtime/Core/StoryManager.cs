using System;
using System.Collections.Generic;
using DanielLuong.StorySystem.Models;
using UnityEngine;

namespace DanielLuong.StorySystem.Core
{
    /// <summary>
    /// Quản lý luồng story chính: load, phát, chuyển node.
    /// Không còn là singleton — được Controller khởi tạo và quản lý.
    /// </summary>
    public class StoryManager
    {
        public StoryData CurrentStory { get; private set; }
        public StoryNode CurrentNode { get; private set; }

        // Events for UI and other systems
        public Action<StoryNode> OnNodeStarted;
        public Action<List<StoryChoice>> OnChoicesAvailable;
        public Action<string, string[]> OnStoryEvent;
        public Action<string> OnStoryEnded;

        /// <summary>
        /// True nếu hệ thống đang đợi Command Pipeline xử lý xong trước khi tiếp tục.
        /// </summary>
        public bool IsWaitingForCommands { get; private set; }

            // References tới các sub-manager (được controller inject)
            private LocalizationManager _localization;
            private MediaManager _media;
            private StoryCommandProcessor _commandProcessor;

            public bool AutoStopSFXOnNodeChange { get; set; } = true;
            public bool AutoStopVoiceOnNodeChange { get; set; } = true;

            public StoryManager(LocalizationManager localization, MediaManager media, StoryCommandProcessor commandProcessor)
        {
            _localization = localization;
            _media = media;
            _commandProcessor = commandProcessor;
        }

        /// <summary>
        /// Load story từ JSON string.
        /// </summary>
        /// <param name="json">JSON string của story</param>
        /// <param name="autoStart">Nếu true, tự động gọi StartStory() sau khi load xong.
        /// Đặt false khi cần setup thêm (VD: Scene config) trước khi start.</param>
        public void LoadStory(string json, bool autoStart = true)
        {
            CurrentStory = StoryParser.DeserializeStory(json);
            if (CurrentStory != null)
            {
                Debug.Log($"[StoryManager] Story loaded: {CurrentStory.StoryId}");
                
                // Cung cấp Path cho MediaManager
                if (_media != null)
                {
                    _media.CurrentStoryId = CurrentStory.StoryId;
                }
                
                // Tự động Load file ngôn ngữ dựa theo LocalizationManager
                if (_localization != null)
                {
                    string lang = _localization.CurrentLanguage;
                    var locAsset = Resources.Load<TextAsset>($"Story/{CurrentStory.StoryId}/Localization/{CurrentStory.StoryId}_{lang}");
                    if (locAsset != null)
                    {
                        _localization.LoadStoryLocalization(locAsset.text);
                    }
                    else
                    {
                        Debug.LogWarning($"[StoryManager] Không tìm thấy file ngôn ngữ: Story/{CurrentStory.StoryId}/Localization/{CurrentStory.StoryId}_{lang}");
                    }
                }

                if (autoStart)
                {
                    StartStory();
                }
            }
        }

        public void StartStory()
        {
            if (CurrentStory == null || string.IsNullOrEmpty(CurrentStory.StartNodeId)) return;
            GoToNode(CurrentStory.StartNodeId);
        }

        /// <summary>
        /// Dừng story hiện tại thủ công (ví dụ: khi người dùng chuyển chế độ)
        /// </summary>
        public void StopStory()
        {
            if (CurrentStory == null) return;
            
            Debug.Log("[StoryManager] Stopping current story manually.");
            
            if (_media != null)
            {
                _media.StopChannel("sfx");
                _media.StopVoice();
                _media.StopBGM();
            }

            if (_commandProcessor != null)
            {
                _commandProcessor.StopAllCommands();
            }

            string endedId = CurrentStory.StoryId;
            CurrentStory = null;
            CurrentNode = null;
            IsWaitingForCommands = false;
            OnStoryEnded?.Invoke(endedId);
        }

        public void GoToNode(string nodeId)
        {
            if (CurrentStory == null || !CurrentStory.Nodes.ContainsKey(nodeId))
            {
                Debug.LogError($"[StoryManager] Node not found: {nodeId}");
                return;
            }

            // Nếu người chơi chuyển sang Node mới, ngắt toàn bộ SFX và Voice của Node cũ đi nếu setup bật
            if (_media != null && CurrentNode != null)
            {
                if (AutoStopSFXOnNodeChange)
                    _media.StopChannel("sfx");
                    
                if (AutoStopVoiceOnNodeChange)
                    _media.StopVoice();
            }

            CurrentNode = CurrentStory.Nodes[nodeId];
            ProcessCurrentNode();
        }

        private void ProcessCurrentNode()
        {
            if (CurrentNode == null) return;

            // Xử lý Media shortcut (voice, bgm)
            ProcessNodeMedia(CurrentNode);

            // Xử lý Command Pipeline
            if (CurrentNode.Commands != null && CurrentNode.Commands.Count > 0)
            {
                if (_commandProcessor != null)
                {
                    IsWaitingForCommands = true;
                    _commandProcessor.Execute(CurrentNode.Commands, () =>
                    {
                        IsWaitingForCommands = false;
                        ProcessNodeAfterCommands();
                    });
                }
                else
                {
                    ProcessNodeAfterCommands();
                }
            }
            else
            {
                ProcessNodeAfterCommands();
            }
        }

        /// <summary>
        /// Xử lý media shortcut gắn inline trên node.
        /// </summary>
        private void ProcessNodeMedia(StoryNode node)
        {
            if (node.Media == null || _media == null) return;

            if (!string.IsNullOrEmpty(node.Media.VoiceClip))
            {
                _media.PlayVoice(node.Media.VoiceClip, node.Media.VoiceVolume);
            }

            if (!string.IsNullOrEmpty(node.Media.BgmKey))
            {
                _media.PlayBGM(node.Media.BgmKey, node.Media.BgmVolume, node.Media.BgmFadeIn);
            }
        }

        /// <summary>
        /// Xử lý node sau khi Command Pipeline (nếu có) đã hoàn thành.
        /// </summary>
        private void ProcessNodeAfterCommands()
        {
            OnNodeStarted?.Invoke(CurrentNode);

            switch (CurrentNode.Type)
            {
                case NodeType.Start:
                    if (!string.IsNullOrEmpty(CurrentNode.NextNode))
                        GoToNode(CurrentNode.NextNode);
                    break;

                case NodeType.Dialogue:
                    // Chờ UI báo xong hoặc tự động đi tiếp nếu không chuyển branch
                    break;

                case NodeType.Branch:
                    OnChoicesAvailable?.Invoke(CurrentNode.Choices);
                    break;

                case NodeType.Event:
                    OnStoryEvent?.Invoke(CurrentNode.EventName, CurrentNode.EventParams);
                    if (!string.IsNullOrEmpty(CurrentNode.NextNode))
                        GoToNode(CurrentNode.NextNode);
                    break;

                case NodeType.LinkStory:
                    HandleLinkStory(CurrentNode.TargetStoryId, CurrentNode.TargetNodeId);
                    break;

                case NodeType.End:
                    OnStoryEnded?.Invoke(CurrentStory.StoryId);
                    break;
            }
        }

        public void SelectChoice(StoryChoice choice)
        {
            if (!string.IsNullOrEmpty(choice.NextNode))
            {
                GoToNode(choice.NextNode);
            }
        }

        public void Continue()
        {
            // Không cho phép continue khi đang đợi commands
            if (IsWaitingForCommands) return;

            if (CurrentNode.Type == NodeType.Dialogue && !string.IsNullOrEmpty(CurrentNode.NextNode))
            {
                GoToNode(CurrentNode.NextNode);
            }
        }

        private void HandleLinkStory(string targetId, string targetNode)
        {
            Debug.Log($"[StoryManager] Linking to new story: {targetId}");
            var textAsset = Resources.Load<TextAsset>($"Story/{targetId}/{targetId}");
            if (textAsset != null)
            {
                LoadStory(textAsset.text);
                if (!string.IsNullOrEmpty(targetNode))
                {
                    GoToNode(targetNode);
                }
            }
            else
            {
                Debug.LogError($"[StoryManager] Story file not found: Story/{targetId}/{targetId}");
            }
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;
using DanielLuong.StorySystem.Models;
using DanielLuong.StorySystem.Core;
using System.IO;

namespace DanielLuong.StorySystem.Editor
{
    public class GraphSaveUtility
    {
        private StoryGraphView _targetGraphView;
        private List<Edge> Edges => _targetGraphView.edges.ToList();
        private List<StoryNodeView> Nodes => _targetGraphView.nodes.ToList().Cast<StoryNodeView>().ToList();

        /// <summary>
        /// Lưu trữ scene_config từ JSON khi load, để ghi lại khi save.
        /// Nếu chưa load lần nào thì sẽ là null.
        /// </summary>
        private StorySceneConfig _cachedSceneConfig;

        public static GraphSaveUtility GetInstance(StoryGraphView graphView)
        {
            return new GraphSaveUtility
            {
                _targetGraphView = graphView
            };
        }

        public void SaveGraph(string fileName)
        {
            var storyData = new StoryData
            {
                StoryId = fileName,
                StartNodeId = Nodes.FirstOrDefault(x => x.EntryPoint)?.NodeId ?? "",
                SceneConfig = _cachedSceneConfig  // Giữ lại scene_config đã load
            };

            var connectedPorts = Edges.Where(x => x.input.node != null).ToArray();

            foreach (var node in Nodes)
            {
                var storyNode = new StoryNode
                {
                    Id = node.NodeId,
                    Type = node.Type,
                    CharacterId = node.CharacterId,
                    TextKey = node.TextKey,
                    EventName = node.EventName,
                    EventParams = node.EventParams.ToArray(),
                    TargetStoryId = node.TargetStoryId,
                    TargetNodeId = node.TargetNodeId,
                    UiTag = node.UiTag,
                    EditorPositionX = node.GetPosition().x,
                    EditorPositionY = node.GetPosition().y
                };

                // ===== MỚI: Serialize Media data =====
                if (!string.IsNullOrEmpty(node.VoiceClip) || !string.IsNullOrEmpty(node.BgmKey))
                {
                    storyNode.Media = new NodeMediaData
                    {
                        VoiceClip = node.VoiceClip,
                        BgmKey = node.BgmKey,
                        VoiceVolume = node.VoiceVolume,
                        BgmVolume = node.BgmVolume,
                        BgmFadeIn = node.BgmFadeIn
                    };
                }

                // ===== MỚI: Serialize Commands =====
                if (node.Commands != null && node.Commands.Count > 0)
                {
                    storyNode.Commands = new List<StoryCommand>(node.Commands);
                }

                // Tìm kết nối cho NextNode (cho các node đơn luồng)
                var outputEdge = connectedPorts.FirstOrDefault(x => x.output.node == node);
                if (node.Type != NodeType.Branch && outputEdge != null)
                {
                    storyNode.NextNode = ((StoryNodeView)outputEdge.input.node).NodeId;
                }
                else if (node.Type == NodeType.Branch)
                {
                    storyNode.NextNode = null;
                }

                // Nếu là Branch, cần lưu Choices
                if (node.Type == NodeType.Branch)
                {
                    storyNode.Choices = new List<StoryChoice>();
                    var branchEdges = Edges.Where(x => x.output.node == node).ToList();
                    foreach (var edge in branchEdges)
                    {
                        string nextNodeId = ((StoryNodeView)edge.input.node).NodeId;
                        
                        // Lấy text key cũ từ runtime nếu có (do user edit trong NodeInspectorView)
                        var oldChoice = node.Choices?.FirstOrDefault(c => c.NextNode == nextNodeId);
                        string tKey = (oldChoice != null && !string.IsNullOrEmpty(oldChoice.TextKey))
                                        ? oldChoice.TextKey 
                                        : "choice_key_here";

                        storyNode.Choices.Add(new StoryChoice
                        {
                            NextNode = nextNodeId,
                            TextKey = tKey
                        });
                    }
                    // Ghi ngược lại node RAM để UI Update nếu đang mở
                    node.Choices = new List<StoryChoice>(storyNode.Choices);
                }

                storyData.Nodes.Add(storyNode.Id, storyNode);
            }

            string json = StoryParser.SerializeStory(storyData);
            
            // Cấu trúc thư mục mới: Assets/Resources/Story/{fileName}/
            string storyRootPath = $"Assets/Resources/Story";
            string currentStoryPath = $"{storyRootPath}/{fileName}";

            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(storyRootPath)) AssetDatabase.CreateFolder("Assets/Resources", "Story");
            if (!AssetDatabase.IsValidFolder(currentStoryPath)) AssetDatabase.CreateFolder(storyRootPath, fileName);

            // Tạo các sub-folders
            string[] subFolders = { "Audio", "CG", "VFX", "Localization" };
            foreach (var folder in subFolders)
            {
                if (!AssetDatabase.IsValidFolder($"{currentStoryPath}/{folder}"))
                {
                    AssetDatabase.CreateFolder(currentStoryPath, folder);
                }
            }

            // Ghi file Story JSON chính
            File.WriteAllText($"{currentStoryPath}/{fileName}.json", json);

            // Tự động tạo file Localization rỗng nếu chưa có
            string locFilePath = $"{currentStoryPath}/Localization/{fileName}_vi-VN.json";
            if (!File.Exists(locFilePath))
            {
                if (StoryGraphWindow.PreviewLocalizationData != null && StoryGraphWindow.PreviewLocalizationData.Entries.Count > 0)
                {
                    // Copy dữ liệu localization hiện tại sang story mới khi dùng chức năng Save As
                    File.WriteAllText(locFilePath, Newtonsoft.Json.JsonConvert.SerializeObject(StoryGraphWindow.PreviewLocalizationData, Newtonsoft.Json.Formatting.Indented));
                }
                else
                {
                    // Tạo file rỗng nếu không có dữ liệu
                    var locData = new LocalizationData 
                    { 
                        LanguageCode = "vi-VN", 
                        Entries = new Dictionary<string, string>() 
                    };
                    File.WriteAllText(locFilePath, Newtonsoft.Json.JsonConvert.SerializeObject(locData, Newtonsoft.Json.Formatting.Indented));
                }
            }

            AssetDatabase.Refresh();
            Debug.Log($"[GraphSaveUtility] Story and folders created at: {currentStoryPath}");
        }

        public void LoadGraph(string fileName)
        {
            string currentStoryPath = $"Assets/Resources/Story/{fileName}";
            string path = $"{currentStoryPath}/{fileName}.json";
            if (!File.Exists(path))
            {
                Debug.LogError($"File not found: {path}. Trying fallback path...");
                // Thử load ở path cũ để tương thích ngược nếu cần
                path = $"Assets/Resources/Stories/{fileName}.json";
                if (!File.Exists(path)) return;
            }

            string json = File.ReadAllText(path);
            var storyData = StoryParser.DeserializeStory(json);
            if (storyData == null) return;

            // Lưu lại scene_config để không bị mất khi save
            _cachedSceneConfig = storyData.SceneConfig;

            // Load Localization Preview Data cho Editor
            LoadLocalizationPreview(fileName, currentStoryPath);

            ClearGraph();
            CreateNodes(storyData);
            ConnectNodes(storyData);

            Debug.Log($"[GraphSaveUtility] Story loaded: {fileName}.json");
        }

        private void LoadLocalizationPreview(string fileName, string currentStoryPath)
        {
            // Tạm thời Load vi-VN mặc định để preview
            string locFilePath = $"{currentStoryPath}/Localization/{fileName}_vi-VN.json";
            if (File.Exists(locFilePath))
            {
                string locJson = File.ReadAllText(locFilePath);
                StoryGraphWindow.PreviewLocalizationData = StoryParser.DeserializeLocalization(locJson);
            }
            else 
            {
                StoryGraphWindow.PreviewLocalizationData = null;
            }
        }

        private void ClearGraph()
        {
            Nodes.Find(x => x.EntryPoint).NodeId = "start"; // Giữ lại entry point
            foreach (var node in Nodes)
            {
                if (node.EntryPoint) continue;
                _targetGraphView.RemoveElement(node);
            }

            foreach (var edge in Edges)
            {
                _targetGraphView.RemoveElement(edge);
            }
        }

        private void CreateNodes(StoryData storyData)
        {
            foreach (var nodeData in storyData.Nodes.Values)
            {
                var tempNode = _targetGraphView.CreateStoryNode(
                    nodeData.Type.ToString(),
                    nodeData.Type,
                    new Vector2(nodeData.EditorPositionX, nodeData.EditorPositionY)
                );

                tempNode.NodeId = nodeData.Id;
                tempNode.CharacterId = nodeData.CharacterId;
                tempNode.TextKey = nodeData.TextKey;
                tempNode.EventName = nodeData.EventName;
                tempNode.EventParams = nodeData.EventParams?.ToList() ?? new List<string>();
                tempNode.TargetStoryId = nodeData.TargetStoryId;
                tempNode.TargetNodeId = nodeData.TargetNodeId;
                tempNode.UiTag = nodeData.UiTag;

                // ===== MỚI: Load Media data =====
                if (nodeData.Media != null)
                {
                    tempNode.VoiceClip = nodeData.Media.VoiceClip;
                    tempNode.BgmKey = nodeData.Media.BgmKey;
                    tempNode.VoiceVolume = nodeData.Media.VoiceVolume;
                    tempNode.BgmVolume = nodeData.Media.BgmVolume;
                    tempNode.BgmFadeIn = nodeData.Media.BgmFadeIn;
                }

                // ===== MỚI: Load Commands =====
                if (nodeData.Commands != null)
                {
                    tempNode.Commands = new List<StoryCommand>(nodeData.Commands);
                }

                // ===== MỚI: Load Choices =====
                if (nodeData.Choices != null)
                {
                    tempNode.Choices = new List<StoryChoice>(nodeData.Choices);
                }

                // Cập nhật UI
                tempNode.Draw();

                // Nếu là Start Node đặc biệt (vì EntryPoint luôn được tạo sẵn)
                if (nodeData.Type == NodeType.Start)
                {
                    var startNode = Nodes.FirstOrDefault(x => x.EntryPoint);
                    if (startNode != null)
                    {
                        startNode.SetPosition(new Rect(
                            new Vector2(nodeData.EditorPositionX, nodeData.EditorPositionY),
                            new Vector2(100, 150)
                        ));
                        startNode.NodeId = nodeData.Id;
                    }
                }
                else
                {
                    _targetGraphView.AddElement(tempNode);
                }
            }
        }

        private void ConnectNodes(StoryData storyData)
        {
            var entryNode = Nodes.FirstOrDefault(x => x.EntryPoint);
            if (entryNode != null && !string.IsNullOrEmpty(storyData.StartNodeId) && entryNode.NodeId != storyData.StartNodeId)
            {
                var targetNode = Nodes.FirstOrDefault(x => x.NodeId == storyData.StartNodeId);
                if (targetNode != null)
                {
                    LinkNodes(entryNode.outputContainer[0].Q<Port>(), targetNode.inputContainer[0].Q<Port>());
                }
            }

            foreach (var node in Nodes)
            {
                if (storyData.Nodes.TryGetValue(node.NodeId, out var nodeData))
                {
                    // Kết nối NextNode
                    if (node.Type != NodeType.Branch && !string.IsNullOrEmpty(nodeData.NextNode))
                    {
                        var targetNode = Nodes.FirstOrDefault(x => x.NodeId == nodeData.NextNode);
                        if (targetNode != null)
                        {
                            LinkNodes(node.outputContainer[0].Q<Port>(), targetNode.inputContainer[0].Q<Port>());
                        }
                    }

                    // Kết nối cho Choices (Branch)
                    if (nodeData.Choices != null)
                    {
                        foreach (var choice in nodeData.Choices)
                        {
                            var targetNode = Nodes.FirstOrDefault(x => x.NodeId == choice.NextNode);
                            if (targetNode != null)
                            {
                                LinkNodes(node.outputContainer[0].Q<Port>(), targetNode.inputContainer[0].Q<Port>());
                            }
                        }
                    }
                }
            }
        }

        private void LinkNodes(Port output, Port input)
        {
            var tempEdge = new Edge
            {
                output = output,
                input = input
            };
            tempEdge.input.Connect(tempEdge);
            tempEdge.output.Connect(tempEdge);
            _targetGraphView.Add(tempEdge);
        }
    }
}

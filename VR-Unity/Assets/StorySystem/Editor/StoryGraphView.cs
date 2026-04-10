using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;
using DanielLuong.StorySystem.Models;

namespace DanielLuong.StorySystem.Editor
{
    public class StoryGraphView : GraphView
    {
        public StoryGraphView()
        {
            SetupZoom(ContentZoomer.DefaultMinScale, ContentZoomer.DefaultMaxScale);

            this.AddManipulator(new ContentDragger());
            this.AddManipulator(new SelectionDragger());
            this.AddManipulator(new RectangleSelector());

            var grid = new GridBackground();
            Insert(0, grid);
            grid.StretchToParentSize();

            AddSearchWindow();
            AddElement(GenerateEntryPointNode());
        }

        private void AddSearchWindow()
        {
            var searchWindow = ScriptableObject.CreateInstance<StorySearchWindow>();
            searchWindow.Init(this);
            nodeCreationRequest = context => SearchWindow.Open(new SearchWindowContext(context.screenMousePosition), searchWindow);
        }

        public override List<Port> GetCompatiblePorts(Port startPort, NodeAdapter nodeAdapter)
        {
            var compatiblePorts = new List<Port>();
            ports.ForEach(port =>
            {
                if (startPort != port && startPort.node != port.node)
                {
                    compatiblePorts.Add(port);
                }
            });
            return compatiblePorts;
        }

        private StoryNodeView GenerateEntryPointNode()
        {
            var node = new StoryNodeView
            {
                title = "START",
                GUID = "start_node",
                NodeId = "start",
                Type = NodeType.Start,
                EntryPoint = true
            };

            var generatedPort = GeneratePort(node, Direction.Output);
            generatedPort.portName = "Next";
            node.outputContainer.Add(generatedPort);

            node.RefreshExpandedState();
            node.RefreshPorts();

            node.SetPosition(new Rect(100, 200, 100, 150));
            return node;
        }

        public Port GeneratePort(StoryNodeView node, Direction portDirection, Port.Capacity capacity = Port.Capacity.Single)
        {
            return node.InstantiatePort(Orientation.Horizontal, portDirection, capacity, typeof(float)); // Kiểu dummy float
        }

        public void CreateNode(string nodeName, NodeType type, Vector2 position)
        {
            AddElement(CreateStoryNode(nodeName, type, position));
        }

        public StoryNodeView CreateStoryNode(string nodeName, NodeType type, Vector2 position)
        {
            var storyNode = new StoryNodeView
            {
                title = nodeName,
                NodeId = System.Guid.NewGuid().ToString(),
                Type = type,
                GUID = System.Guid.NewGuid().ToString()
            };

            var inputPort = GeneratePort(storyNode, Direction.Input, Port.Capacity.Multi);
            inputPort.portName = "Input";
            storyNode.inputContainer.Add(inputPort);

            var outputPort = GeneratePort(storyNode, Direction.Output);
            outputPort.portName = "Next";
            storyNode.outputContainer.Add(outputPort);

            storyNode.Draw();
            storyNode.RefreshExpandedState();
            storyNode.RefreshPorts();
            storyNode.SetPosition(new Rect(position, new Vector2(200, 250)));

            return storyNode;
        }
    }

    /// <summary>
    /// Visual node trong Story Graph Editor.
    /// Hỗ trợ hiển thị dữ liệu: Dialogue, Event, Media, Commands.
    /// </summary>
    public class StoryNodeView : Node
    {
        public string GUID;
        public string NodeId;
        public NodeType Type;
        public bool EntryPoint = false;

        // Data Fields
        public string CharacterId;
        public string TextKey;
        public string EventName;
        public List<string> EventParams = new List<string>();
        public string TargetStoryId;
        public string TargetNodeId;

        // ===== MỚI: Media & Commands =====
        public string VoiceClip;
        public string BgmKey;
        public float VoiceVolume = 1f;
        public float BgmVolume = 0.8f;
        public float BgmFadeIn = 1f;
        public List<StoryCommand> Commands = new List<StoryCommand>();
        public List<StoryChoice> Choices = new List<StoryChoice>();
        public string UiTag;

        // Màu sắc cho từng loại node
        private static readonly Dictionary<NodeType, Color> NodeColors = new Dictionary<NodeType, Color>
        {
            { NodeType.Dialogue, new Color(0.2f, 0.5f, 0.8f) },   // Xanh dương
            { NodeType.Branch,   new Color(0.9f, 0.7f, 0.1f) },   // Vàng
            { NodeType.Event,    new Color(0.9f, 0.4f, 0.1f) },   // Cam
            { NodeType.LinkStory,new Color(0.6f, 0.3f, 0.8f) },   // Tím
            { NodeType.Start,    new Color(0.2f, 0.8f, 0.2f) },   // Xanh lá
            { NodeType.End,      new Color(0.8f, 0.2f, 0.2f) },   // Đỏ
        };

        public void Draw()
        {
            // Áp dụng màu sắc theo type
            if (NodeColors.TryGetValue(Type, out Color nodeColor))
            {
                titleContainer.style.backgroundColor = new StyleColor(nodeColor);
            }

            // Đổi màu chữ của tiêu đề sang đen
            var titleLabel = titleContainer.Q<Label>();
            if (titleLabel != null)
            {
                titleLabel.style.color = new StyleColor(Color.black);
            }

            // Xóa extension cũ để tránh duplicate khi redraw
            extensionContainer.Clear();

            switch (Type)
            {
                case NodeType.Dialogue:
                    DrawDialogueFields();
                    break;

                case NodeType.Event:
                    DrawEventFields();
                    break;

                case NodeType.LinkStory:
                    DrawLinkStoryFields();
                    break;

                case NodeType.Branch:
                    DrawBranchFields();
                    break;
            }

            // Media fields cho tất cả các loại node (trừ Start/End)
            if (Type != NodeType.Start && Type != NodeType.End)
            {
                DrawMediaFields();
                DrawCommandsSummary();
            }

            RefreshExpandedState();
        }

        private void DrawDialogueFields()
        {
            var charLabel = new Label($"Khách: <b>{(string.IsNullOrEmpty(CharacterId) ? "???" : CharacterId)}</b>");
            extensionContainer.Add(charLabel);

            var textLabel = new Label($"Text: <i>{(string.IsNullOrEmpty(TextKey) ? "Empty" : TextKey)}</i>");
            textLabel.style.color = new StyleColor(Color.gray);
            extensionContainer.Add(textLabel);
        }

        private void DrawEventFields()
        {
            var eventLabel = new Label($"Event: <b>{(string.IsNullOrEmpty(EventName) ? "None" : EventName)}</b>");
            extensionContainer.Add(eventLabel);
        }

        private void DrawLinkStoryFields()
        {
            var targetStoryLabel = new Label($"Story: <b>{(string.IsNullOrEmpty(TargetStoryId) ? "N/A" : TargetStoryId)}</b>");
            extensionContainer.Add(targetStoryLabel);

            var targetNodeLabel = new Label($"Node: <i>{(string.IsNullOrEmpty(TargetNodeId) ? "Start" : TargetNodeId)}</i>");
            targetNodeLabel.style.color = new StyleColor(Color.gray);
            extensionContainer.Add(targetNodeLabel);
        }

        private void DrawBranchFields()
        {
            var label = new Label("Choice / Branch Node");
            label.style.color = new StyleColor(Color.yellow);
            label.style.fontSize = 11;
            extensionContainer.Add(label);
        }

        /// <summary>
        /// Chỉ vẽ Label báo hiệu có Media (âm thanh) hay không thay vì vẽ cả cái InputField rườm rà.
        /// </summary>
        private void DrawMediaFields()
        {
            if (HasMedia)
            {
                var mediaLabel = new Label("🔊 [Có Media đính kèm]");
                mediaLabel.style.color = new StyleColor(new Color(0.4f, 0.8f, 0.4f)); 
                mediaLabel.style.fontSize = 10;
                mediaLabel.style.marginTop = 5;
                extensionContainer.Add(mediaLabel);
            }
        }

        /// <summary>
        /// Chỉ vẽ tóm tắt Command nếu có.
        /// </summary>
        private void DrawCommandsSummary()
        {
            if (HasCommands)
            {
                var cmdLabel = new Label($"⚡ [Chứa {Commands.Count} Commands]");
                cmdLabel.style.color = new StyleColor(new Color(0.8f, 0.6f, 0.2f));
                cmdLabel.style.fontSize = 10;
                extensionContainer.Add(cmdLabel);
            }
        }

        /// <summary>
        /// Kiểm tra xem node có media/commands gắn kèm không (dùng cho icon badge).
        /// </summary>
        public bool HasMedia => !string.IsNullOrEmpty(VoiceClip) || !string.IsNullOrEmpty(BgmKey);
        public bool HasCommands => Commands != null && Commands.Count > 0;
    }
}

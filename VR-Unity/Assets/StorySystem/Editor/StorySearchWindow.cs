using System.Collections.Generic;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;
using DanielLuong.StorySystem.Models;

namespace DanielLuong.StorySystem.Editor
{
    public class StorySearchWindow : ScriptableObject, ISearchWindowProvider
    {
        private StoryGraphView _graphView;
        private Texture2D _indentationIcon;

        public void Init(StoryGraphView graphView)
        {
            _graphView = graphView;
            _indentationIcon = new Texture2D(1, 1);
            _indentationIcon.SetPixel(0, 0, new Color(1, 1, 1, 0));
            _indentationIcon.Apply();
        }

        public List<SearchTreeEntry> CreateSearchTree(SearchWindowContext context)
        {
            var tree = new List<SearchTreeEntry>
            {
                new SearchTreeGroupEntry(new GUIContent("Create Elements"), 0),

                // ===== Story Nodes =====
                new SearchTreeGroupEntry(new GUIContent("📖 Story Nodes"), 1),
                new SearchTreeEntry(new GUIContent("💬 Dialogue Node", _indentationIcon))
                {
                    userData = NodeType.Dialogue,
                    level = 2
                },
                new SearchTreeEntry(new GUIContent("🔀 Branch Node", _indentationIcon))
                {
                    userData = NodeType.Branch,
                    level = 2
                },
                new SearchTreeEntry(new GUIContent("⚡ Event Node", _indentationIcon))
                {
                    userData = NodeType.Event,
                    level = 2
                },
                new SearchTreeEntry(new GUIContent("🔗 Link Story Node", _indentationIcon))
                {
                    userData = NodeType.LinkStory,
                    level = 2
                },
                new SearchTreeEntry(new GUIContent("🔴 End Node", _indentationIcon))
                {
                    userData = NodeType.End,
                    level = 2
                }
            };
            return tree;
        }

        public bool OnSelectEntry(SearchTreeEntry searchTreeEntry, SearchWindowContext context)
        {
            var mousePosition = context.screenMousePosition;
            // Chuyển đổi tọa độ từ Screen sang Graph local
            var localMousePosition = _graphView.contentViewContainer.WorldToLocal(mousePosition);

            var type = (NodeType)searchTreeEntry.userData;
            _graphView.CreateNode(searchTreeEntry.content.text, type, localMousePosition);

            return true;
        }
    }
}

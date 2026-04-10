using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using DanielLuong.StorySystem.Models;

namespace DanielLuong.StorySystem.Editor
{
    public class NodeInspectorView : ScrollView
    {
        private StoryNodeView _currentNodeView;
        private Label _headerLabel;
        private VisualElement _contentContainer;

        public NodeInspectorView()
        {
            this.style.paddingLeft = 8;
            this.style.paddingRight = 8;
            this.style.paddingTop = 15; // Tăng Padding Top lên để không bị lẹm vào thành cửa sổ
            this.style.paddingBottom = 8;
            // Thêm margin top nếu SplitView dính quá sát
            this.style.marginTop = 10;
            this.style.backgroundColor = new StyleColor(new Color(0.18f, 0.18f, 0.18f));

            _headerLabel = new Label("Inspector");
            _headerLabel.style.fontSize = 14;
            _headerLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _headerLabel.style.marginTop = 5; // Cố tình đẩy Label này thấp xuống một chút
            _headerLabel.style.marginBottom = 10;
            _headerLabel.style.borderBottomWidth = 1;
            _headerLabel.style.borderBottomColor = new StyleColor(Color.gray);
            this.Add(_headerLabel);

            _contentContainer = new VisualElement();
            this.Add(_contentContainer);

            ClearSelection();
        }

        public void ClearSelection()
        {
            _currentNodeView = null;
            _headerLabel.text = "Inspector - No Selection";
            _contentContainer.Clear();

            var hint = new Label("Chọn một node trên Graph để xem chi tiết...");
            hint.style.color = new StyleColor(Color.gray);
            hint.style.unityFontStyleAndWeight = FontStyle.Italic;
            _contentContainer.Add(hint);
        }

        public void UpdateSelection(StoryNodeView nodeView)
        {
            _currentNodeView = nodeView;
            _headerLabel.text = $"Inspector - {nodeView.Type} Node";
            _contentContainer.Clear();

            // Vẽ UI chung
            DrawCommonProperties();

            // Vẽ trường đặc tả theo từng Type
            switch (nodeView.Type)
            {
                case NodeType.Dialogue:
                    DrawDialogueProperties();
                    break;
                case NodeType.Event:
                    DrawEventProperties();
                    break;
                case NodeType.LinkStory:
                    DrawLinkStoryProperties();
                    break;
                case NodeType.Branch:
                    DrawBranchProperties();
                    break;
            }

            // Vẽ Commands và Media cho các node hợp lệ
            if (nodeView.Type != NodeType.Start && nodeView.Type != NodeType.End)
            {
                DrawCommandsProperties();
                DrawMediaProperties();
            }

            // Gọi force draw lại node đang chọn trên GraphView để cập nhật icon
            nodeView.Draw();
        }

        private void DrawCommonProperties()
        {
            var idField = new TextField("Node ID") { value = _currentNodeView.NodeId };
            idField.isReadOnly = true; 
            _contentContainer.Add(idField);

            var space = new VisualElement { style = { height = 10 } };
            _contentContainer.Add(space);
        }

        private void DrawDialogueProperties()
        {
            var charField = new TextField("Character ID") { value = _currentNodeView.CharacterId ?? "" };
            charField.RegisterValueChangedCallback(evt => {
                _currentNodeView.CharacterId = evt.newValue;
                _currentNodeView.Draw();
            });
            _contentContainer.Add(charField);

            var textKeyField = new TextField("Text Key") { value = _currentNodeView.TextKey ?? "" };
            
            // Preview Label
            var previewLabel = new Label();
            previewLabel.style.whiteSpace = WhiteSpace.Normal;
            previewLabel.style.color = new StyleColor(new Color(0.9f, 0.8f, 0.4f)); 
            previewLabel.style.marginTop = 4;
            previewLabel.style.marginBottom = 10;
            previewLabel.style.paddingLeft = 5;
            previewLabel.style.paddingRight = 5;
            previewLabel.style.paddingTop = 5;
            previewLabel.style.paddingBottom = 5;
            previewLabel.style.backgroundColor = new StyleColor(new Color(0.1f, 0.1f, 0.1f, 0.5f));
            previewLabel.style.borderLeftColor = new StyleColor(Color.yellow);
            previewLabel.style.borderLeftWidth = 3;

            // Hàm cập nhật preview
            System.Action<string> UpdatePreview = (key) => 
            {
                if (string.IsNullOrEmpty(key)) 
                {
                    previewLabel.text = "<i>[Trống]</i>";
                    return;
                }

                if (StoryGraphWindow.PreviewLocalizationData != null)
                {
                    if (StoryGraphWindow.PreviewLocalizationData.Entries.TryGetValue(key, out string content))
                    {
                        previewLabel.text = $"\"{content}\"";
                    }
                    else
                    {
                        previewLabel.text = $"<color=#ff5555>⚠ Không tìm thấy TextKey này trong file vi-VN.</color>";
                    }
                }
                else
                {
                    previewLabel.text = "<i>(Chưa có file Localization _vi-VN.json)</i>";
                }
            };

            // Khởi chạy lần đầu
            UpdatePreview(_currentNodeView.TextKey);

            textKeyField.RegisterValueChangedCallback(evt => {
                _currentNodeView.TextKey = evt.newValue;
                UpdatePreview(evt.newValue);
                _currentNodeView.Draw();
            });

            _contentContainer.Add(textKeyField);
            _contentContainer.Add(previewLabel);

            // ===== UI Tag Dropdown =====
            var uiTagChoices = new List<string> { "dialogue", "phone", "notification" };
            string currentUiTag = string.IsNullOrEmpty(_currentNodeView.UiTag) ? "dialogue" : _currentNodeView.UiTag;
            int defaultIndex = uiTagChoices.IndexOf(currentUiTag);
            if (defaultIndex < 0) defaultIndex = 0;
            var uiTagDropdown = new PopupField<string>(
                "UI Tag", uiTagChoices, defaultIndex
            );
            uiTagDropdown.RegisterValueChangedCallback(evt => {
                _currentNodeView.UiTag = evt.newValue == "dialogue" ? null : evt.newValue;
            });
            _contentContainer.Add(uiTagDropdown);
        }

        private void DrawEventProperties()
        {
            var eventField = new TextField("Event Name") { value = _currentNodeView.EventName ?? "" };
            eventField.RegisterValueChangedCallback(evt => {
                _currentNodeView.EventName = evt.newValue;
                _currentNodeView.Draw();
            });
            _contentContainer.Add(eventField);

            var header = new Label("Event Params (Mỗi dòng 1 tham số)");
            header.style.marginTop = 10;
            _contentContainer.Add(header);

            string paramsText = _currentNodeView.EventParams != null ? string.Join("\n", _currentNodeView.EventParams) : "";
            var paramsField = new TextField { value = paramsText, multiline = true };
            paramsField.style.minHeight = 60;
            paramsField.RegisterValueChangedCallback(evt => {
                var lines = evt.newValue.Split(new[] { '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries);
                _currentNodeView.EventParams = new System.Collections.Generic.List<string>(lines);
                _currentNodeView.Draw();
            });
            _contentContainer.Add(paramsField);
        }

        private void DrawCommandsProperties()
        {
            var header = new Label("⚡ Commands Pipeline");
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.marginTop = 15;
            header.style.marginBottom = 5;
            _contentContainer.Add(header);

            if (_currentNodeView.Commands == null)
            {
                _currentNodeView.Commands = new System.Collections.Generic.List<StoryCommand>();
            }

            var listContainer = new VisualElement();
            _contentContainer.Add(listContainer);

            System.Action refreshList = null;
            refreshList = () =>
            {
                listContainer.Clear();
                for (int i = 0; i < _currentNodeView.Commands.Count; i++)
                {
                    int index = i;
                    var cmd = _currentNodeView.Commands[index];
                    
                    var box = new Box();
                    box.style.backgroundColor = new StyleColor(new Color(0.25f, 0.25f, 0.25f));
                    box.style.marginBottom = 5;
                    box.style.paddingLeft = 5;
                    box.style.paddingTop = 5;
                    box.style.paddingRight = 5;
                    box.style.paddingBottom = 5;

                    var headerRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween } };
                    headerRow.Add(new Label($"Command [{index}]") { style = { unityFontStyleAndWeight = FontStyle.Bold, color = new StyleColor(new Color(0.8f, 0.6f, 0.2f)) } });
                    
                    var btnRemove = new Button(() => {
                        _currentNodeView.Commands.RemoveAt(index);
                        _currentNodeView.Draw();
                        refreshList();
                    }) { text = "X" };
                    btnRemove.style.height = 18;
                    headerRow.Add(btnRemove);
                    box.Add(headerRow);

                    var typeField = new TextField("Type") { value = cmd.CommandType ?? "" };
                    typeField.RegisterValueChangedCallback(evt => { cmd.CommandType = evt.newValue; _currentNodeView.Draw(); });
                    box.Add(typeField);

                    var targetField = new TextField("Target") { value = cmd.Target ?? "" };
                    targetField.RegisterValueChangedCallback(evt => { cmd.Target = evt.newValue; _currentNodeView.Draw(); });
                    box.Add(targetField);

                    var waitToggle = new UnityEngine.UIElements.Toggle("Wait before next?") { value = cmd.Wait };
                    waitToggle.RegisterValueChangedCallback(evt => { cmd.Wait = evt.newValue; _currentNodeView.Draw(); });
                    box.Add(waitToggle);

                    var paramsLabel = new Label("Params phức tạp/Dictionary vui lòng config JSON.");
                    paramsLabel.style.fontSize = 10;
                    paramsLabel.style.color = Color.gray;
                    box.Add(paramsLabel);

                    listContainer.Add(box);
                }

                var btnAdd = new Button(() => {
                    _currentNodeView.Commands.Add(new StoryCommand { CommandType = "NewCommand" });
                    _currentNodeView.Draw();
                    refreshList();
                }) { text = "+ Thêm Command Mới" };
                btnAdd.style.marginTop = 5;
                listContainer.Add(btnAdd);
            };

            refreshList();
        }

        private void DrawLinkStoryProperties()
        {
            var storyIdField = new TextField("Target Story ID") { value = _currentNodeView.TargetStoryId ?? "" };
            storyIdField.RegisterValueChangedCallback(evt => {
                _currentNodeView.TargetStoryId = evt.newValue;
                _currentNodeView.Draw();
            });
            _contentContainer.Add(storyIdField);

            var nodeIdField = new TextField("Target Node ID") { value = _currentNodeView.TargetNodeId ?? "" };
            nodeIdField.RegisterValueChangedCallback(evt => {
                _currentNodeView.TargetNodeId = evt.newValue;
                _currentNodeView.Draw();
            });
            _contentContainer.Add(nodeIdField);
        }

        private void DrawBranchProperties()
        {
            var header = new Label("🔀 Branch Choices");
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.marginTop = 15;
            header.style.marginBottom = 5;
            _contentContainer.Add(header);

            var helpBtn = new Label("Lưu ý: Nối dây từ node này sang các node kết quả trước -> Nhấn nút 'Lưu / Save Story'.\nSau đó bấm lại vào node này, danh sách Choice TextKey sẽ hiện ra để bạn sửa bên dưới!");
            helpBtn.style.color = new StyleColor(new Color(0.8f, 0.4f, 0.4f));
            helpBtn.style.whiteSpace = WhiteSpace.Normal;
            helpBtn.style.marginBottom = 10;
            _contentContainer.Add(helpBtn);

            if (_currentNodeView.Choices != null && _currentNodeView.Choices.Count > 0)
            {
                for (int i = 0; i < _currentNodeView.Choices.Count; i++)
                {
                    int index = i;
                    var choice = _currentNodeView.Choices[index];
                    
                    var box = new Box();
                    box.style.backgroundColor = new StyleColor(new Color(0.25f, 0.25f, 0.25f));
                    box.style.marginBottom = 5;
                    box.style.paddingLeft = 5; box.style.paddingRight = 5; box.style.paddingTop = 5; box.style.paddingBottom = 5;

                    var targetLabel = new Label($"➜ Dây nối tới node: {choice.NextNode}");
                    targetLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
                    targetLabel.style.color = new StyleColor(new Color(0.4f, 0.8f, 1f));
                    box.Add(targetLabel);

                    var textKeyField = new TextField("Text Key (Nhập key cho nút)") { value = choice.TextKey ?? "" };
                    textKeyField.RegisterValueChangedCallback(evt => { 
                        choice.TextKey = evt.newValue; 
                        _currentNodeView.Draw(); 
                    });
                    box.Add(textKeyField);

                    _contentContainer.Add(box);
                }
            }
            else
            {
                var emptyLabel = new Label("<i>(Chưa phát hiện dây nối. Hãy nối dây và Save)</i>");
                emptyLabel.style.color = new StyleColor(Color.gray);
                _contentContainer.Add(emptyLabel);
            }
        }

        private void DrawMediaProperties()
        {
            var header = new Label("🔊 Media / Audio");
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.marginTop = 15;
            header.style.marginBottom = 5;
            _contentContainer.Add(header);

            // Voice Clip Field
            var voiceField = new TextField("Voice Clip (Tên file)") { value = _currentNodeView.VoiceClip ?? "" };
            voiceField.RegisterValueChangedCallback(evt => {
                _currentNodeView.VoiceClip = evt.newValue;
                _currentNodeView.Draw();
            });
            _contentContainer.Add(voiceField);

            var voiceVolField = new UnityEngine.UIElements.FloatField("Voice Volume") { value = _currentNodeView.VoiceVolume };
            voiceVolField.RegisterValueChangedCallback(evt => _currentNodeView.VoiceVolume = evt.newValue);
            _contentContainer.Add(voiceVolField);

            var sep = new VisualElement { style = { height = 10 } };
            _contentContainer.Add(sep);

            // BGM Field
            var bgmField = new TextField("BGM Key (Tên file)") { value = _currentNodeView.BgmKey ?? "" };
            bgmField.RegisterValueChangedCallback(evt => {
                _currentNodeView.BgmKey = evt.newValue;
                _currentNodeView.Draw();
            });
            _contentContainer.Add(bgmField);

            var bgmVolField = new UnityEngine.UIElements.FloatField("BGM Volume") { value = _currentNodeView.BgmVolume };
            bgmVolField.RegisterValueChangedCallback(evt => _currentNodeView.BgmVolume = evt.newValue);
            _contentContainer.Add(bgmVolField);

            var bgmFadeField = new UnityEngine.UIElements.FloatField("BGM Fade In") { value = _currentNodeView.BgmFadeIn };
            bgmFadeField.RegisterValueChangedCallback(evt => _currentNodeView.BgmFadeIn = evt.newValue);
            _contentContainer.Add(bgmFadeField);
        }
    }
}

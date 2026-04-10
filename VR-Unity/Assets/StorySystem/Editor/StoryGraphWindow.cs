using System;
using System.IO;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;
using DanielLuong.StorySystem.Models;

namespace DanielLuong.StorySystem.Editor
{
    public class StoryGraphWindow : EditorWindow
    {
        private StoryGraphView _graphView;
        private NodeInspectorView _inspectorView;
        private GraphSaveUtility _saveUtility;
        private string _fileName = "NewStory";
        private Label _currentFileLabel;
        private TextField _fileNameTextField;

        // Dữ liệu Localization nạp tạm để Preview
        public static LocalizationData PreviewLocalizationData;

        [MenuItem("Story System/Story Editor")]
        public static void Open()
        {
            var window = GetWindow<StoryGraphWindow>();
            window.titleContent = new GUIContent("Story Editor");
        }

        private void OnEnable()
        {
            ConstructGraphAndInspector();
            GenerateToolbar();
        }

        private void OnDisable()
        {
            if (_graphView != null)
                _graphView.graphViewChanged -= OnGraphViewChanged;
        }

        private void ConstructGraphAndInspector()
        {
            // Tạo Split View
            var splitView = new TwoPaneSplitView(0, 250, TwoPaneSplitViewOrientation.Horizontal);
            splitView.StretchToParentSize();

            // Khởi tạo Graph
            _graphView = new StoryGraphView { name = "Story Graph" };
            
            // Khởi tạo Inspector
            _inspectorView = new NodeInspectorView();

            // Bố trí UI
            splitView.Add(_graphView);
            splitView.Add(_inspectorView);

            rootVisualElement.Add(splitView);

            // Đăng ký event Node Selection
            _graphView.RegisterCallback<MouseUpEvent>(evt => UpdateInspectorSelection());
            _graphView.RegisterCallback<KeyUpEvent>(evt => UpdateInspectorSelection());
            
            // Cần delay nhẹ 1 frame đợi Unity GraphView cập nhật list selection
            EditorApplication.delayCall += UpdateInspectorSelection;
        }

        private void UpdateInspectorSelection()
        {
            if (_graphView == null || _inspectorView == null) return;
            
            var selection = _graphView.selection;
            if (selection.Count == 1 && selection[0] is StoryNodeView nodeView)
            {
                _inspectorView.UpdateSelection(nodeView);
            }
            else
            {
                _inspectorView.ClearSelection();
            }
        }

        private GraphViewChange OnGraphViewChanged(GraphViewChange graphViewChange)
        {
            UpdateInspectorSelection();
            return graphViewChange;
        }

        private void GenerateToolbar()
        {
            var toolbar = new UnityEditor.UIElements.Toolbar();

            // === SAVE SECTION ===
            var saveLabel = new Label("💾 Save As:");
            saveLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            saveLabel.style.marginLeft = 4;
            toolbar.Add(saveLabel);

            _fileNameTextField = new TextField();
            _fileNameTextField.SetValueWithoutNotify(_fileName);
            _fileNameTextField.style.minWidth = 120;
            _fileNameTextField.RegisterValueChangedCallback(evt => _fileName = evt.newValue);
            toolbar.Add(_fileNameTextField);

            var saveButton = new Button(() => SaveData()) { text = "Save Story" };
            saveButton.style.backgroundColor = new StyleColor(new Color(0.2f, 0.5f, 0.2f));
            toolbar.Add(saveButton);

            // === SEPARATOR ===
            var separator = new VisualElement();
            separator.style.width = 2;
            separator.style.backgroundColor = new StyleColor(new Color(0.3f, 0.3f, 0.3f));
            separator.style.marginLeft = 8;
            separator.style.marginRight = 8;
            toolbar.Add(separator);

            // === LOAD SECTION ===
            var loadButton = new Button(() => LoadDataFromDialog()) { text = "📂 Open Story Folder..." };
            loadButton.style.backgroundColor = new StyleColor(new Color(0.2f, 0.35f, 0.6f));
            toolbar.Add(loadButton);

            // === CURRENT FILE LABEL ===
            _currentFileLabel = new Label("  No story loaded");
            _currentFileLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            _currentFileLabel.style.color = new StyleColor(new Color(0.6f, 0.6f, 0.6f));
            _currentFileLabel.style.unityFontStyleAndWeight = FontStyle.Italic;
            toolbar.Add(_currentFileLabel);

            rootVisualElement.Add(toolbar);
        }

        private void SaveData()
        {
            if (string.IsNullOrEmpty(_fileName))
            {
                EditorUtility.DisplayDialog("Lỗi", "Vui lòng nhập tên file/folder để lưu.", "OK");
                return;
            }

            string path = $"Assets/Resources/Story/{_fileName}/{_fileName}.json";
            if (File.Exists(path))
            {
                bool confirm = EditorUtility.DisplayDialog(
                    "Xác nhận ghi đè",
                    $"Story \"{_fileName}\" đã tồn tại.\nBạn có muốn ghi đè Story Data không?",
                    "Ghi đè", "Hủy"
                );
                if (!confirm) return;
            }

            if (_saveUtility == null) _saveUtility = GraphSaveUtility.GetInstance(_graphView);
            _saveUtility.SaveGraph(_fileName);
            _currentFileLabel.text = $"  📁 Story/{_fileName}";
            _currentFileLabel.style.color = new StyleColor(new Color(0.4f, 0.8f, 0.4f));
        }

        private void LoadDataFromDialog()
        {
            string defaultDir = Path.GetFullPath("Assets/Resources/Story");
            if (!Directory.Exists(defaultDir))
                defaultDir = Path.GetFullPath("Assets/Resources");

            string filePath = EditorUtility.OpenFilePanel("Chọn file Story JSON", defaultDir, "json");
            if (string.IsNullOrEmpty(filePath)) return; 

            string fileNameWithoutExt = Path.GetFileNameWithoutExtension(filePath);
            _fileName = fileNameWithoutExt;

            if (_saveUtility == null) _saveUtility = GraphSaveUtility.GetInstance(_graphView);
            _saveUtility.LoadGraph(_fileName);

            if (_fileNameTextField != null) _fileNameTextField.SetValueWithoutNotify(_fileName);
            _currentFileLabel.text = $"  📁 Story/{_fileName}";
            _currentFileLabel.style.color = new StyleColor(new Color(0.3f, 0.7f, 1f));
            
            // Refresh Inspector in case language data was just loaded
            UpdateInspectorSelection();
        }
    }
}

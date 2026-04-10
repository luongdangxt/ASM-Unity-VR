using UnityEngine;
using UnityEditor;

namespace VoiceAI.Editor
{
    /// <summary>
    /// Editor tool để tự động setup scene cho hệ thống Voice AI.
    /// Menu: Tools > VoiceAI > Auto Setup Scene
    /// Tạo tất cả GameObjects cần thiết và gán references.
    /// </summary>
    public class VoiceAIAutoSetup : UnityEditor.Editor
    {
        [MenuItem("Tools/VoiceAI/Auto Setup Scene")]
        public static void AutoSetupScene()
        {
            // 1. Tìm hoặc tạo Config asset
            VoiceAIConfig config = FindOrCreateConfig();
            
            // 2. Tìm hoặc tạo VoiceAI Manager GameObject
            var managerGO = FindOrCreateGameObject("[VoiceAI Manager]");
            var manager = managerGO.GetComponent<VoiceAIManager>();
            if (manager == null)
            {
                manager = managerGO.AddComponent<VoiceAIManager>();
            }
            
            // 3. Gán config vào manager
            var serializedManager = new SerializedObject(manager);
            var configProp = serializedManager.FindProperty("config");
            if (configProp != null && configProp.objectReferenceValue == null)
            {
                configProp.objectReferenceValue = config;
                serializedManager.ApplyModifiedProperties();
            }
            
            // 4. Tìm hoặc tạo Debug UI (optional)
            var debugGO = FindOrCreateGameObject("[VoiceAI Debug]");
            var debugUI = debugGO.GetComponent<VoiceAIDebugUI>();
            if (debugUI == null)
            {
                debugUI = debugGO.AddComponent<VoiceAIDebugUI>();
            }
            
            // Gán manager reference cho debug UI
            var serializedDebug = new SerializedObject(debugUI);
            var managerRef = serializedDebug.FindProperty("voiceManager");
            if (managerRef != null && managerRef.objectReferenceValue == null)
            {
                managerRef.objectReferenceValue = manager;
                serializedDebug.ApplyModifiedProperties();
            }
            
            // 5. Tìm hoặc setup ConversationManager
            var convManager = Object.FindObjectOfType<ConversationManager>();
            if (convManager == null)
            {
                var convGO = FindOrCreateGameObject("[VoiceAI Conversation]");
                convManager = convGO.AddComponent<ConversationManager>();
                
                // Thêm WitAIIntegration vào cùng GameObject
                if (convGO.GetComponent<WitAIIntegration>() == null)
                {
                    convGO.AddComponent<WitAIIntegration>();
                }
            }
            
            Debug.Log("[VoiceAI Setup] ✅ Scene setup hoàn tất!\n" +
                      "  - [VoiceAI Manager]: VoiceAIManager + VoiceAIConfig\n" +
                      "  - [VoiceAI Debug]: VoiceAIDebugUI\n" +
                      "  - [VoiceAI Conversation]: ConversationManager + WitAIIntegration\n" +
                      "\n⚠ Nhớ kiểm tra:\n" +
                      "  1. VoiceAIConfig đã có settings phù hợp\n" +
                      "  2. Sentis Model Asset đã gán (nếu dùng Sentis)\n" +
                      "  3. WitAI token đã cấu hình");
            
            // Highlight manager trong hierarchy
            Selection.activeGameObject = managerGO;
        }
        
        [MenuItem("Tools/VoiceAI/Create Config Asset")]
        public static void CreateConfigAsset()
        {
            var config = FindOrCreateConfig();
            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
        }
        
        [MenuItem("Tools/VoiceAI/Select Config")]
        public static void SelectConfig()
        {
            string[] guids = AssetDatabase.FindAssets("t:VoiceAIConfig");
            if (guids.Length > 0)
            {
                var config = AssetDatabase.LoadAssetAtPath<VoiceAIConfig>(AssetDatabase.GUIDToAssetPath(guids[0]));
                Selection.activeObject = config;
                EditorGUIUtility.PingObject(config);
            }
            else
            {
                EditorUtility.DisplayDialog("VoiceAI", "Chưa có VoiceAIConfig! Dùng 'Create Config Asset' hoặc 'Auto Setup Scene'.", "OK");
            }
        }
        
        private static VoiceAIConfig FindOrCreateConfig()
        {
            // Tìm config hiện có
            string[] guids = AssetDatabase.FindAssets("t:VoiceAIConfig");
            if (guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                Debug.Log($"[VoiceAI Setup] Tìm thấy config: {path}");
                return AssetDatabase.LoadAssetAtPath<VoiceAIConfig>(path);
            }
            
            // Tạo mới
            var config = ScriptableObject.CreateInstance<VoiceAIConfig>();
            string configPath = "Assets/Scripts/VoiceAI/Core/VoiceAIConfig.asset";
            
            // Đảm bảo thư mục tồn tại
            string dir = System.IO.Path.GetDirectoryName(configPath);
            if (!AssetDatabase.IsValidFolder(dir))
            {
                System.IO.Directory.CreateDirectory(dir);
                AssetDatabase.Refresh();
            }
            
            AssetDatabase.CreateAsset(config, configPath);
            AssetDatabase.SaveAssets();
            
            Debug.Log($"[VoiceAI Setup] Đã tạo config mới: {configPath}");
            return config;
        }
        
        private static GameObject FindOrCreateGameObject(string name)
        {
            var existing = GameObject.Find(name);
            if (existing != null) return existing;
            
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, $"Create {name}");
            return go;
        }
    }
}

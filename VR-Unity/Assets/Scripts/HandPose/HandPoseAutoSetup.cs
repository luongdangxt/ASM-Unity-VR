using System.Collections.Generic;
using System.Linq;
using Oculus.Interaction.PoseDetection;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace HandPoseDetection
{
    /// <summary>
    /// Script tự động setup TOÀN BỘ hand pose detector trong scene.
    /// CHỈ CẦN 1 NÚT — tự động tìm ShapeRecognizer assets, FingerFeatureStateProvider,
    /// tạo detector cho cả 2 tay, và điền vào HandPoseTest.
    ///
    /// === HƯỚNG DẪN SỬ DỤNG ===
    ///
    /// 1. Tạo Empty GameObject, gắn script này + HandPoseTest vào
    /// 2. Nhấn Context Menu → "🚀 One-Click: Tự Động Tìm & Setup Tất Cả"
    /// 3. Xong! Mọi thứ đã sẵn sàng.
    ///
    /// Script sẽ tự động:
    ///   - Tìm tất cả ShapeRecognizer .asset trong project
    ///   - Tìm FingerFeatureStateProvider cho tay trái và tay phải trong scene
    ///   - Tạo child GameObject detector cho mỗi pose, mỗi tay
    ///   - Điền ShapeRecognizerActiveState vào HandPoseTest (nếu có)
    /// </summary>
    public class HandPoseAutoSetup : MonoBehaviour
    {
        [Header("=== KẾT QUẢ AUTO SETUP ===")]
        [Tooltip("Danh sách detector TAY TRÁI đã tạo")]
        [SerializeField]
        private List<ShapeRecognizerActiveState> leftHandActiveStates = new List<ShapeRecognizerActiveState>();

        [Tooltip("Danh sách detector TAY PHẢI đã tạo")]
        [SerializeField]
        private List<ShapeRecognizerActiveState> rightHandActiveStates = new List<ShapeRecognizerActiveState>();

        [Header("=== THAM CHIẾU TÌM ĐƯỢC ===")]
        [Tooltip("FingerFeatureStateProvider tay trái (tự động tìm)")]
        [SerializeField]
        private FingerFeatureStateProvider leftHandProvider;

        [Tooltip("FingerFeatureStateProvider tay phải (tự động tìm)")]
        [SerializeField]
        private FingerFeatureStateProvider rightHandProvider;

        [Tooltip("ShapeRecognizer assets tìm được trong project")]
        [SerializeField]
        private ShapeRecognizer[] foundShapes;

        /// <summary>
        /// Tên và emoji tương ứng cho từng shape
        /// </summary>
        private static readonly Dictionary<string, (string displayName, string emoji)> ShapeInfo
            = new Dictionary<string, (string, string)>
        {
            { "FistShape",         ("Fist",          "✊") },
            { "OpenHandShape",     ("Open Hand",     "🖐️") },
            { "ThumbsUpShape",     ("Thumbs Up",     "👍") },
            { "PointingShape",     ("Pointing",      "👆") },
            { "PeaceSignShape",    ("Peace Sign",    "✌️") },
            { "ThreeFingersShape", ("Three Fingers", "🤟") },
            { "FourFingersShape",  ("Four Fingers",  "🖖") },
            { "ThumbsDownShape",   ("Thumbs Down",   "👎") },
        };

        // ───────────── Public Properties ─────────────

        public IReadOnlyList<ShapeRecognizerActiveState> LeftHandActiveStates => leftHandActiveStates;
        public IReadOnlyList<ShapeRecognizerActiveState> RightHandActiveStates => rightHandActiveStates;

#if UNITY_EDITOR
        // ═══════════════════════════════════════════════════════════════
        //  ONE-CLICK SETUP — TỰ ĐỘNG TÌM & TẠO TẤT CẢ
        // ═══════════════════════════════════════════════════════════════

        [ContextMenu("🚀 One-Click: Tự Động Tìm & Setup Tất Cả")]
        public void OneClickSetup()
        {
            Debug.Log("╔══════════════════════════════════════════════════╗");
            Debug.Log("║   🚀 ONE-CLICK AUTO SETUP — BẮT ĐẦU            ║");
            Debug.Log("╠══════════════════════════════════════════════════╣");

            // Bước 1: Tìm ShapeRecognizer assets trong project
            FindAllShapeAssets();

            if (foundShapes == null || foundShapes.Length == 0)
            {
                Debug.LogError("[AutoSetup] ❌ Không tìm thấy ShapeRecognizer nào trong project!");
                return;
            }

            // Bước 2: Tìm FingerFeatureStateProvider cho cả 2 tay
            FindFingerProviders();

            if (leftHandProvider == null && rightHandProvider == null)
            {
                Debug.LogError("[AutoSetup] ❌ Không tìm thấy FingerFeatureStateProvider nào trong scene!\n" +
                    "Hãy đảm bảo đã setup OVR Hand tracking (có OVRHand + FingerFeatureStateProvider).");
                return;
            }

            // Bước 3: Xóa setup cũ
            CleanupOldSetup();

            // Bước 4: Tạo detectors cho mỗi tay
            if (leftHandProvider != null)
            {
                CreateDetectorsForHand("Left", leftHandProvider, leftHandActiveStates);
            }
            else
            {
                Debug.LogWarning("[AutoSetup] ⚠️ Không tìm thấy FingerFeatureStateProvider cho TAY TRÁI — bỏ qua.");
            }

            if (rightHandProvider != null)
            {
                CreateDetectorsForHand("Right", rightHandProvider, rightHandActiveStates);
            }
            else
            {
                Debug.LogWarning("[AutoSetup] ⚠️ Không tìm thấy FingerFeatureStateProvider cho TAY PHẢI — bỏ qua.");
            }

            // Bước 5: Tự động điền vào HandPoseTest nếu có
            AutoFillHandPoseTest();

            // Bước 6: Đánh dấu dirty
            EditorUtility.SetDirty(gameObject);

            Debug.Log("╠══════════════════════════════════════════════════╣");
            Debug.Log($"║ ✅ HOÀN TẤT! Trái: {leftHandActiveStates.Count} | Phải: {rightHandActiveStates.Count} detectors");
            Debug.Log("╚══════════════════════════════════════════════════╝");
        }

        // ───────────── Bước 1: Tìm Shape Assets ─────────────

        [ContextMenu("🔍 Tìm ShapeRecognizer Assets")]
        private void FindAllShapeAssets()
        {
            // Tìm ShapeRecognizer CHỈ trong folder Assets/Posehand (tránh lấy assets của Meta SDK)
            string[] guids = AssetDatabase.FindAssets("t:ShapeRecognizer", new[] { "Assets/Posehand" });
            var shapes = new List<ShapeRecognizer>();

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var shape = AssetDatabase.LoadAssetAtPath<ShapeRecognizer>(path);
                if (shape != null)
                {
                    shapes.Add(shape);
                    string name = shape.name;
                    string emoji = ShapeInfo.ContainsKey(name) ? ShapeInfo[name].emoji : "🤚";
                    Debug.Log($"[AutoSetup] 📦 Tìm thấy Shape: {emoji} {name} ({path})");
                }
            }

            foundShapes = shapes.ToArray();
            Debug.Log($"[AutoSetup] 📦 Tổng cộng: {foundShapes.Length} ShapeRecognizer assets");
        }

        // ───────────── Bước 2: Tìm FingerFeatureStateProvider ─────────────

        [ContextMenu("🔍 Tìm FingerFeatureStateProvider")]
        private void FindFingerProviders()
        {
            // Tìm tất cả FingerFeatureStateProvider trong scene
            var allProviders = FindObjectsOfType<FingerFeatureStateProvider>(true);

            Debug.Log($"[AutoSetup] 🔍 Tìm thấy {allProviders.Length} FingerFeatureStateProvider trong scene");

            leftHandProvider = null;
            rightHandProvider = null;

            foreach (var provider in allProviders)
            {
                string objName = provider.gameObject.name.ToLower();
                string parentName = provider.transform.parent != null
                    ? provider.transform.parent.name.ToLower()
                    : "";

                // Tìm FullPath để check
                string fullPath = GetFullPath(provider.transform).ToLower();

                // Phân loại theo tên
                if (IsLeftHand(objName, parentName, fullPath))
                {
                    leftHandProvider = provider;
                    Debug.Log($"[AutoSetup] 🫲 TAY TRÁI: {GetFullPath(provider.transform)}");
                }
                else if (IsRightHand(objName, parentName, fullPath))
                {
                    rightHandProvider = provider;
                    Debug.Log($"[AutoSetup] 🫱 TAY PHẢI: {GetFullPath(provider.transform)}");
                }
                else
                {
                    // Nếu không thể phân biệt, gán theo thứ tự
                    if (leftHandProvider == null)
                    {
                        leftHandProvider = provider;
                        Debug.Log($"[AutoSetup] 🤚 Gán cho TAY TRÁI (không rõ): {GetFullPath(provider.transform)}");
                    }
                    else if (rightHandProvider == null)
                    {
                        rightHandProvider = provider;
                        Debug.Log($"[AutoSetup] 🤚 Gán cho TAY PHẢI (không rõ): {GetFullPath(provider.transform)}");
                    }
                }
            }
        }

        // ───────────── Bước 3: Tạo Detectors ─────────────

        private void CreateDetectorsForHand(string handLabel, FingerFeatureStateProvider provider,
            List<ShapeRecognizerActiveState> targetList)
        {
            targetList.Clear();
            string handEmoji = handLabel == "Left" ? "🫲" : "🫱";

            // Tạo container cho tay
            GameObject handContainer = new GameObject($"{handEmoji} {handLabel}Hand_Detectors");
            handContainer.transform.SetParent(transform);
            handContainer.transform.localPosition = Vector3.zero;

            foreach (var shape in foundShapes)
            {
                if (shape == null) continue;

                // Tên hiển thị
                string shapeName = shape.name;
                string displayName = ShapeInfo.ContainsKey(shapeName) ? ShapeInfo[shapeName].displayName : shapeName;
                string emoji = ShapeInfo.ContainsKey(shapeName) ? ShapeInfo[shapeName].emoji : "🤚";

                // Tạo child detector
                string childName = $"{emoji} {displayName}";
                GameObject child = new GameObject(childName);
                child.transform.SetParent(handContainer.transform);
                child.transform.localPosition = Vector3.zero;

                // Thêm ShapeRecognizerActiveState
                var activeState = child.AddComponent<ShapeRecognizerActiveState>();
                activeState.InjectFingerFeatureStateProvider(provider);
                activeState.InjectShapes(new ShapeRecognizer[] { shape });

                targetList.Add(activeState);

                Debug.Log($"[AutoSetup] ✅ [{handLabel}] Tạo detector: {emoji} {displayName}");
            }

            Debug.Log($"[AutoSetup] {handEmoji} {handLabel}: {targetList.Count} detectors đã tạo");
        }

        // ───────────── Bước 5: Tự động điền HandPoseTest ─────────────

        [ContextMenu("📋 Tự Động Điền Vào HandPoseTest")]
        private void AutoFillHandPoseTest()
        {
            var handPoseTest = GetComponent<HandPoseTest>();
            if (handPoseTest == null)
            {
                handPoseTest = GetComponentInParent<HandPoseTest>();
            }
            if (handPoseTest == null)
            {
                handPoseTest = GetComponentInChildren<HandPoseTest>();
            }

            if (handPoseTest == null)
            {
                Debug.LogWarning("[AutoSetup] ⚠️ Không tìm thấy HandPoseTest component.\n" +
                    "Bạn có thể gắn HandPoseTest vào cùng GameObject rồi chạy lại, " +
                    "hoặc dùng Context Menu '📋 Tự Động Điền Vào HandPoseTest' sau.");
                return;
            }

            // Dùng SerializedObject để set private fields
            var serializedObj = new SerializedObject(handPoseTest);

            // Điền tay trái
            var leftProp = serializedObj.FindProperty("leftHandPoseEntries");
            if (leftProp != null && leftHandActiveStates.Count > 0)
            {
                leftProp.ClearArray();
                for (int i = 0; i < leftHandActiveStates.Count; i++)
                {
                    var activeState = leftHandActiveStates[i];
                    leftProp.InsertArrayElementAtIndex(i);
                    var element = leftProp.GetArrayElementAtIndex(i);

                    string shapeName = activeState.gameObject.name;
                    // Lấy tên gốc (bỏ emoji phía trước)
                    string displayName = shapeName;
                    string emoji = "🤚";
                    foreach (var kvp in ShapeInfo)
                    {
                        if (shapeName.Contains(kvp.Value.displayName))
                        {
                            displayName = kvp.Value.displayName;
                            emoji = kvp.Value.emoji;
                            break;
                        }
                    }

                    element.FindPropertyRelative("poseName").stringValue = displayName;
                    element.FindPropertyRelative("emoji").stringValue = emoji;
                    element.FindPropertyRelative("activeState").objectReferenceValue = activeState;
                    element.FindPropertyRelative("holdDuration").floatValue = 0.5f;
                }
            }

            // Điền tay phải
            var rightProp = serializedObj.FindProperty("rightHandPoseEntries");
            if (rightProp != null && rightHandActiveStates.Count > 0)
            {
                rightProp.ClearArray();
                for (int i = 0; i < rightHandActiveStates.Count; i++)
                {
                    var activeState = rightHandActiveStates[i];
                    rightProp.InsertArrayElementAtIndex(i);
                    var element = rightProp.GetArrayElementAtIndex(i);

                    string shapeName = activeState.gameObject.name;
                    string displayName = shapeName;
                    string emoji = "🤚";
                    foreach (var kvp in ShapeInfo)
                    {
                        if (shapeName.Contains(kvp.Value.displayName))
                        {
                            displayName = kvp.Value.displayName;
                            emoji = kvp.Value.emoji;
                            break;
                        }
                    }

                    element.FindPropertyRelative("poseName").stringValue = displayName;
                    element.FindPropertyRelative("emoji").stringValue = emoji;
                    element.FindPropertyRelative("activeState").objectReferenceValue = activeState;
                    element.FindPropertyRelative("holdDuration").floatValue = 0.5f;
                }
            }

            serializedObj.ApplyModifiedProperties();
            EditorUtility.SetDirty(handPoseTest);

            Debug.Log($"[AutoSetup] 📋 Đã tự động điền HandPoseTest: " +
                $"Trái={leftHandActiveStates.Count} | Phải={rightHandActiveStates.Count} pose entries");
        }

        // ───────────── Cleanup ─────────────

        [ContextMenu("🗑️ Xóa Setup Cũ")]
        public void CleanupOldSetup()
        {
            List<GameObject> toDestroy = new List<GameObject>();
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (child.name.Contains("Detector") || child.name.Contains("_Detectors"))
                {
                    toDestroy.Add(child.gameObject);
                }
            }

            foreach (var obj in toDestroy)
            {
                DestroyImmediate(obj);
            }

            leftHandActiveStates.Clear();
            rightHandActiveStates.Clear();

            if (toDestroy.Count > 0)
                Debug.Log($"[AutoSetup] 🗑️ Đã xóa {toDestroy.Count} setup cũ.");
        }

        // ───────────── Check Status ─────────────

        [ContextMenu("📋 Kiểm Tra Trạng Thái")]
        public void CheckStatus()
        {
            Debug.Log("╔══════════════════════════════════════════════╗");
            Debug.Log("║   📋 TRẠNG THÁI HAND POSE AUTO SETUP        ║");
            Debug.Log("╠══════════════════════════════════════════════╣");

            // Shapes
            int shapeCount = foundShapes?.Length ?? 0;
            Debug.Log($"║ 📦 ShapeRecognizer: {shapeCount}");
            if (foundShapes != null)
            {
                foreach (var s in foundShapes)
                {
                    string name = s != null ? s.name : "NULL";
                    string emoji = ShapeInfo.ContainsKey(name) ? ShapeInfo[name].emoji : "❓";
                    Debug.Log($"║    {emoji} {name}");
                }
            }

            // Providers
            Debug.Log($"║ 🫲 Left Provider:  {(leftHandProvider != null ? "✅ " + GetFullPath(leftHandProvider.transform) : "❌ Chưa tìm được")}");
            Debug.Log($"║ 🫱 Right Provider: {(rightHandProvider != null ? "✅ " + GetFullPath(rightHandProvider.transform) : "❌ Chưa tìm được")}");

            // Active States
            Debug.Log($"║ 🫲 Left Detectors:  {leftHandActiveStates.Count}");
            Debug.Log($"║ 🫱 Right Detectors: {rightHandActiveStates.Count}");

            // HandPoseTest
            var hpt = GetComponent<HandPoseTest>();
            Debug.Log($"║ 🎮 HandPoseTest:   {(hpt != null ? "✅" : "❌ Chưa gắn")}");

            Debug.Log("╚══════════════════════════════════════════════╝");
        }

        // ───────────── Helpers ─────────────

        private bool IsLeftHand(string objName, string parentName, string fullPath)
        {
            return objName.Contains("left") || parentName.Contains("left") ||
                   fullPath.Contains("lefthand") || fullPath.Contains("left_hand") ||
                   fullPath.Contains("l_hand") || fullPath.Contains("lhand") ||
                   objName.Contains("_l_") || objName.EndsWith("_l");
        }

        private bool IsRightHand(string objName, string parentName, string fullPath)
        {
            return objName.Contains("right") || parentName.Contains("right") ||
                   fullPath.Contains("righthand") || fullPath.Contains("right_hand") ||
                   fullPath.Contains("r_hand") || fullPath.Contains("rhand") ||
                   objName.Contains("_r_") || objName.EndsWith("_r");
        }

        private string GetFullPath(Transform t)
        {
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }
#endif
    }
}

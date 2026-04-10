using System;
using System.Collections.Generic;
using UnityEngine;
using DanielLuong.StorySystem.Models;

namespace DanielLuong.StorySystem.Core
{
    /// <summary>
    /// Quản lý các cảnh (scene) trong story.
    /// Mỗi scene tương ứng với một GameObject con nằm dưới Environment root.
    /// StorySceneManager sẽ bật/tắt các GameObject để chuyển cảnh.
    /// </summary>
    public class StorySceneManager
    {
        /// <summary>
        /// Scene ID hiện tại đang active.
        /// </summary>
        public string CurrentSceneId { get; private set; }

        // Map scene_id → SceneDefinition
        private Dictionary<string, SceneDefinition> _sceneLookup = new Dictionary<string, SceneDefinition>();

        // Map scene_id → GameObject (đã tìm sẵn từ hierarchy)
        private Dictionary<string, GameObject> _sceneObjects = new Dictionary<string, GameObject>();

        // Transform gốc chứa tất cả scene GameObjects (VD: "Environment")
        private Transform _environmentRoot;

        /// <summary>
        /// Khởi tạo Scene Manager với config từ JSON và root transform trong scene Unity.
        /// </summary>
        /// <param name="config">Cấu hình scene từ JSON story (có thể null nếu story không có scene_config)</param>
        /// <param name="environmentRoot">Transform gốc chứa các scene GameObjects</param>
        public void SetupConfig(StorySceneConfig config, Transform environmentRoot)
        {
            _environmentRoot = environmentRoot;
            _sceneLookup.Clear();
            _sceneObjects.Clear();
            CurrentSceneId = null;

            if (config == null || config.Scenes == null || config.Scenes.Count == 0)
            {
                Debug.LogWarning("[StorySceneManager] Không có scene_config hoặc danh sách scenes rỗng.");
                return;
            }

            if (_environmentRoot == null)
            {
                Debug.LogWarning("[StorySceneManager] Environment root chưa được gán. Scene management sẽ không hoạt động.");
                return;
            }

            foreach (var scene in config.Scenes)
            {
                if (string.IsNullOrEmpty(scene.SceneId))
                {
                    Debug.LogWarning("[StorySceneManager] Phát hiện scene thiếu scene_id, bỏ qua.");
                    continue;
                }

                _sceneLookup[scene.SceneId] = scene;

                // Tìm GameObject con trong hierarchy đệ quy
                Transform child = FindChildRecursive(_environmentRoot, scene.GameObjectName);
                if (child != null)
                {
                    _sceneObjects[scene.SceneId] = child.gameObject;
                    // Mặc định tắt tất cả scene khi khởi tạo
                    child.gameObject.SetActive(false);
                    Debug.Log($"[StorySceneManager] Đã tìm thấy scene: {scene.SceneId} → {scene.GameObjectName}");
                }
                else
                {
                    Debug.LogWarning($"[StorySceneManager] Không tìm thấy GameObject '{scene.GameObjectName}' trong '{_environmentRoot.name}' cho scene '{scene.SceneId}'");
                }
            }

            Debug.Log($"[StorySceneManager] ✅ Đã setup {_sceneObjects.Count}/{config.Scenes.Count} scenes thành công.");
        }

        /// <summary>
        /// Bật một scene (tắt tất cả scene khác). Không có hiệu ứng chuyển cảnh.
        /// Thường dùng cho scene đầu tiên.
        /// </summary>
        /// <param name="sceneId">ID của scene cần bật</param>
        public void SetupScene(string sceneId)
        {
            if (!_sceneObjects.ContainsKey(sceneId))
            {
                Debug.LogWarning($"[StorySceneManager] Scene '{sceneId}' không tồn tại trong config.");
                return;
            }

            // Tắt tất cả scene
            foreach (var kvp in _sceneObjects)
            {
                kvp.Value.SetActive(false);
            }

            // Bật scene được yêu cầu
            _sceneObjects[sceneId].SetActive(true);
            CurrentSceneId = sceneId;

            Debug.Log($"[StorySceneManager] 🎬 SetupScene: {sceneId}");
        }

        /// <summary>
        /// Chuyển sang scene mới. Tắt scene cũ, bật scene mới.
        /// Hiệu ứng fade được xử lý bởi các command ui_fade riêng biệt trong JSON.
        /// </summary>
        /// <param name="sceneId">ID của scene cần chuyển đến</param>
        public void TransitionScene(string sceneId)
        {
            if (!_sceneObjects.ContainsKey(sceneId))
            {
                Debug.LogWarning($"[StorySceneManager] Scene '{sceneId}' không tồn tại trong config.");
                return;
            }

            // Tắt scene cũ
            if (!string.IsNullOrEmpty(CurrentSceneId) && _sceneObjects.ContainsKey(CurrentSceneId))
            {
                _sceneObjects[CurrentSceneId].SetActive(false);
                Debug.Log($"[StorySceneManager] Tắt scene cũ: {CurrentSceneId}");
            }

            // Bật scene mới
            _sceneObjects[sceneId].SetActive(true);
            CurrentSceneId = sceneId;

            Debug.Log($"[StorySceneManager] 🎬 TransitionScene: {sceneId}");
        }

        /// <summary>
        /// Kiểm tra xem scene_id có tồn tại trong config không.
        /// </summary>
        public bool HasScene(string sceneId)
        {
            return _sceneLookup.ContainsKey(sceneId);
        }

        /// <summary>
        /// Lấy SceneDefinition theo scene_id.
        /// </summary>
        public SceneDefinition GetSceneDefinition(string sceneId)
        {
            _sceneLookup.TryGetValue(sceneId, out SceneDefinition def);
            return def;
        }

        /// <summary>
        /// Tắt tất cả scene (ví dụ: khi kết thúc story).
        /// </summary>
        public void DeactivateAllScenes()
        {
            foreach (var kvp in _sceneObjects)
            {
                kvp.Value.SetActive(false);
            }
            CurrentSceneId = null;
            Debug.Log("[StorySceneManager] Đã tắt tất cả scenes.");
        }

        private Transform FindChildRecursive(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform child in parent)
            {
                Transform found = FindChildRecursive(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}

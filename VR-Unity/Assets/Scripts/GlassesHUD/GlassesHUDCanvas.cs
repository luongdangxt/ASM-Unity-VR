using UnityEngine;
using UnityEngine.UI;

namespace GlassesHUD
{
    /// <summary>
    /// Tạo và cấu hình World Space Canvas gắn vào mắt phải của kính Meta Quest.
    /// 
    /// Canvas này hoàn toàn TÁCH BIỆT khỏi hệ thống UI hiện tại (AppUI).
    /// Gắn script này vào một Empty GameObject trong scene.
    /// Nó sẽ tự động tìm CenterEyeAnchor và gắn Canvas vào đó.
    /// </summary>
    public class GlassesHUDCanvas : MonoBehaviour
    {
        [Header("=== Cấu hình Canvas ===")]
        [Tooltip("Chiều rộng Canvas (mét)")]
        public float canvasWidth = 0.15f;

        [Tooltip("Chiều cao Canvas (mét)")]
        public float canvasHeight = 0.25f;

        [Tooltip("Offset X sang phải so với mắt (mét)")]
        public float offsetX = 0.08f;

        [Tooltip("Offset Y xuống dưới so với mắt (mét)")]
        public float offsetY = -0.02f;

        [Tooltip("Khoảng cách Z phía trước mắt (mét)")]
        public float offsetZ = 0.5f;

        [Header("=== Tùy chọn ===")]
        [Tooltip("Tự động tìm CenterEyeAnchor khi Start")]
        public bool autoFindEyeAnchor = true;

        [Tooltip("Transform mắt để gắn Canvas (nếu không auto find)")]
        public Transform eyeAnchor;

        [Tooltip("Canvas đã tạo sẵn (nếu null sẽ tự tìm trên object)")]
        public Canvas hudCanvas;

        // Trạng thái hiển thị
        private bool isHUDVisible = true;
        private CanvasGroup canvasGroup;

        // Animation
        private float targetAlpha = 1f;
        private float fadeSpeed = 5f;

        void Start()
        {
            SetupCanvas();
            AttachToEye();
        }

        void Update()
        {
            // Smooth fade in/out
            if (canvasGroup != null)
            {
                canvasGroup.alpha = Mathf.Lerp(canvasGroup.alpha, targetAlpha, Time.deltaTime * fadeSpeed);
            }
        }

        /// <summary>
        /// Setup Canvas component với các thông số World Space phù hợp VR.
        /// </summary>
        private void SetupCanvas()
        {
            // Tìm hoặc tạo Canvas
            if (hudCanvas == null)
                hudCanvas = GetComponentInChildren<Canvas>();

            if (hudCanvas == null)
            {
                Debug.LogError("[GlassesHUD] Canvas not found! Please attach a Canvas to the object or run Editor Setup.");
                return;
            }

            // Cấu hình World Space
            hudCanvas.renderMode = RenderMode.WorldSpace;
            hudCanvas.sortingOrder = 100;

            // Đặt kích thước RectTransform
            RectTransform rt = hudCanvas.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(canvasWidth * 1000f, canvasHeight * 1000f); // Pixel
            rt.localScale = new Vector3(0.001f, 0.001f, 0.001f); // 1 pixel = 0.001m

            // Thêm CanvasGroup để fade in/out
            canvasGroup = hudCanvas.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = hudCanvas.gameObject.AddComponent<CanvasGroup>();

            // Thêm CanvasScaler
            CanvasScaler scaler = hudCanvas.GetComponent<CanvasScaler>();
            if (scaler == null)
                scaler = hudCanvas.gameObject.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 10f;

            // GraphicRaycaster cho tương tác
            if (hudCanvas.GetComponent<GraphicRaycaster>() == null)
                hudCanvas.gameObject.AddComponent<GraphicRaycaster>();

            Debug.Log($"[GlassesHUD] Canvas setup complete: {canvasWidth}m x {canvasHeight}m");
        }

        /// <summary>
        /// Gắn Canvas vào CenterEyeAnchor của OVR Camera Rig.
        /// </summary>
        private void AttachToEye()
        {
            if (autoFindEyeAnchor && eyeAnchor == null)
            {
                eyeAnchor = FindEyeAnchor();
            }

            if (eyeAnchor != null)
            {
                // Set parent
                transform.SetParent(eyeAnchor, false);

                // Position offset sang phải
                transform.localPosition = new Vector3(offsetX, offsetY, offsetZ);
                transform.localRotation = Quaternion.identity;
                transform.localScale = Vector3.one;

                Debug.Log($"[GlassesHUD] Attached to {eyeAnchor.name}, offset: ({offsetX}, {offsetY}, {offsetZ})");
            }
            else
            {
                Debug.LogWarning("[GlassesHUD] CenterEyeAnchor not found. Canvas will remain at current position.");
            }
        }

        /// <summary>
        /// Tìm CenterEyeAnchor trong scene (OVR Camera Rig hierarchy).
        /// </summary>
        private Transform FindEyeAnchor()
        {
            // Tìm theo tên phổ biến của OVR CameraRig
            string[] possibleNames = {
                "CenterEyeAnchor",
                "RightEyeAnchor", 
                "TrackingSpace/CenterEyeAnchor"
            };

            foreach (string name in possibleNames)
            {
                GameObject found = GameObject.Find(name);
                if (found != null)
                {
                    Debug.Log($"[GlassesHUD] Tìm thấy eye anchor: {found.name}");
                    return found.transform;
                }
            }

            // Tìm trong OVRCameraRig nếu có
            var cameraRig = FindFirstObjectByType<OVRCameraRig>();
            if (cameraRig != null)
            {
                return cameraRig.centerEyeAnchor;
            }

            // Fallback: dùng main camera
            if (Camera.main != null)
            {
                Debug.Log("[GlassesHUD] Fallback: using Main Camera as anchor");
                return Camera.main.transform;
            }

            return null;
        }

        // ===== PUBLIC API =====

        /// <summary>
        /// Hiển thị HUD (fade in).
        /// </summary>
        public void ShowHUD()
        {
            isHUDVisible = true;
            targetAlpha = 1f;
            if (canvasGroup != null)
                canvasGroup.interactable = true;
        }

        /// <summary>
        /// Ẩn HUD (fade out).
        /// </summary>
        public void HideHUD()
        {
            isHUDVisible = false;
            targetAlpha = 0f;
            if (canvasGroup != null)
                canvasGroup.interactable = false;
        }

        /// <summary>
        /// Toggle bật/tắt HUD.
        /// </summary>
        public void ToggleHUD()
        {
            if (isHUDVisible)
                HideHUD();
            else
                ShowHUD();
        }

        /// <summary>
        /// Kiểm tra HUD có đang hiển thị không.
        /// </summary>
        public bool IsVisible => isHUDVisible;

        /// <summary>
        /// Cập nhật vị trí offset runtime (ví dụ: user muốn đẩy xa hơn).
        /// </summary>
        public void SetOffset(float x, float y, float z)
        {
            offsetX = x;
            offsetY = y;
            offsetZ = z;
            if (eyeAnchor != null)
            {
                transform.localPosition = new Vector3(offsetX, offsetY, offsetZ);
            }
        }
    }
}

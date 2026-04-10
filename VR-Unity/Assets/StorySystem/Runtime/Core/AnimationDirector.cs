using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DanielLuong.StorySystem.Core
{
    /// <summary>
    /// Singleton điều phối animation, VFX và camera trong Story System.
    /// Dùng DOTween cho tween đơn giản, Cinemachine cho camera nâng cao.
    /// </summary>
    public class AnimationDirector : MonoBehaviour
    {
        public static AnimationDirector Instance { get; private set; }

        [Header("Camera")]
        [SerializeField] private Camera mainCamera;
        [SerializeField] private Cinemachine.CinemachineVirtualCamera virtualCamera;

        // Registry: actorId → GameObject (đăng ký bởi StoryActorTag)
        private Dictionary<string, GameObject> _actorRegistry = new Dictionary<string, GameObject>();

        // VFX Prefab cache
        private Dictionary<string, GameObject> _vfxCache = new Dictionary<string, GameObject>();

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
                if (mainCamera == null) mainCamera = Camera.main;
            }
            else
            {
                Destroy(gameObject);
            }
        }

        #region Actor Registry

        /// <summary>
        /// Đăng ký một actor (GameObject) vào registry theo id.
        /// Được gọi tự động bởi StoryActorTag.
        /// </summary>
        public void RegisterActor(string actorId, GameObject obj)
        {
            if (string.IsNullOrEmpty(actorId)) return;
            _actorRegistry[actorId] = obj;
            Debug.Log($"[AnimationDirector] Actor registered: {actorId}");
        }

        /// <summary>
        /// Hủy đăng ký actor.
        /// </summary>
        public void UnregisterActor(string actorId)
        {
            if (_actorRegistry.ContainsKey(actorId))
            {
                _actorRegistry.Remove(actorId);
            }
        }

        /// <summary>
        /// Lấy GameObject từ registry theo id.
        /// </summary>
        public GameObject GetActor(string actorId)
        {
            if (_actorRegistry.TryGetValue(actorId, out GameObject obj))
                return obj;

            Debug.LogWarning($"[AnimationDirector] Actor not found: {actorId}");
            return null;
        }

        #endregion

        #region Animation

        /// <summary>
        /// Chạy animation trên object theo tên. Tìm Animator trên object.
        /// </summary>
        public Coroutine PlayAnimation(string objectName, string clipName, float speed = 1f, int layer = 0)
        {
            var actor = GetActor(objectName);
            if (actor == null) return null;

            var animator = actor.GetComponent<Animator>();
            if (animator == null)
            {
                Debug.LogWarning($"[AnimationDirector] No Animator on: {objectName}");
                return null;
            }

            animator.speed = speed;
            animator.Play(clipName, layer);

            return StartCoroutine(WaitForAnimationComplete(animator, clipName, layer));
        }

        /// <summary>
        /// Set trigger cho Animator.
        /// </summary>
        public void SetAnimTrigger(string objectName, string triggerName)
        {
            var actor = GetActor(objectName);
            if (actor == null) return;

            var animator = actor.GetComponent<Animator>();
            if (animator == null) return;

            animator.SetTrigger(triggerName);
        }

        /// <summary>
        /// Set parameter cho Animator (hỗ trợ float, int, bool).
        /// </summary>
        public void SetAnimParam(string objectName, string paramName, object value)
        {
            var actor = GetActor(objectName);
            if (actor == null) return;

            var animator = actor.GetComponent<Animator>();
            if (animator == null) return;

            if (value is float f)
                animator.SetFloat(paramName, f);
            else if (value is int i)
                animator.SetInteger(paramName, i);
            else if (value is bool b)
                animator.SetBool(paramName, b);
            else if (value is double d)
                animator.SetFloat(paramName, (float)d);
            else if (value is long l)
                animator.SetInteger(paramName, (int)l);
        }

        private IEnumerator WaitForAnimationComplete(Animator animator, string clipName, int layer)
        {
            // Đợi 1 frame để Animator bắt đầu
            yield return null;

            while (animator != null)
            {
                var stateInfo = animator.GetCurrentAnimatorStateInfo(layer);
                if (stateInfo.IsName(clipName) && stateInfo.normalizedTime >= 1f)
                    yield break;

                // Nếu đã chuyển sang state khác, cũng stop
                if (!stateInfo.IsName(clipName))
                    yield break;

                yield return null;
            }
        }

        #endregion

        #region VFX

        /// <summary>
        /// Phát VFX prefab tại vị trí chỉ định. Tự hủy sau duration.
        /// </summary>
        public Coroutine PlayVFX(string prefabKey, Vector3 position, float duration = 3f, Transform parent = null)
        {
            var prefab = GetVFXPrefab(prefabKey);
            if (prefab == null) return null;

            var instance = parent != null
                ? Instantiate(prefab, parent)
                : Instantiate(prefab, position, Quaternion.identity);

            if (parent != null)
                instance.transform.localPosition = Vector3.zero;

            return StartCoroutine(DestroyAfterDuration(instance, duration));
        }

        /// <summary>
        /// Phát VFX và gắn vào actor.
        /// </summary>
        public Coroutine PlayVFXOnActor(string prefabKey, string actorId, float duration = 3f)
        {
            var actor = GetActor(actorId);
            if (actor == null)
                return PlayVFX(prefabKey, Vector3.zero, duration);

            return PlayVFX(prefabKey, actor.transform.position, duration, actor.transform);
        }

        private GameObject GetVFXPrefab(string key)
        {
            if (_vfxCache.TryGetValue(key, out GameObject cached))
                return cached;

            var prefab = Resources.Load<GameObject>($"VFX/{key}");
            if (prefab != null)
            {
                _vfxCache[key] = prefab;
                return prefab;
            }

            Debug.LogWarning($"[AnimationDirector] VFX prefab not found: {key}");
            return null;
        }

        private IEnumerator DestroyAfterDuration(GameObject obj, float duration)
        {
            yield return new WaitForSeconds(duration);
            if (obj != null) Destroy(obj);
        }

        #endregion

        #region Screen Effects

        /// <summary>
        /// Hiệu ứng flash toàn màn hình (trắng → fade out).
        /// </summary>
        public Coroutine ScreenFlash(float intensity = 1f, float duration = 0.3f, Color? color = null)
        {
            return StartCoroutine(DoScreenFlash(intensity, duration, color ?? Color.white));
        }

        private IEnumerator DoScreenFlash(float intensity, float duration, Color color)
        {
            // Tạo overlay tạm thời
            var flashObj = new GameObject("ScreenFlash");
            var canvas = flashObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9999;

            var img = flashObj.AddComponent<UnityEngine.UI.Image>();
            color.a = intensity;
            img.color = color;

            float timer = 0f;
            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                color.a = Mathf.Lerp(intensity, 0f, timer / duration);
                img.color = color;
                yield return null;
            }

            Destroy(flashObj);
        }

        #endregion

        #region Camera Control

        /// <summary>
        /// Rung camera.
        /// </summary>
        public Coroutine ShakeCamera(float intensity = 0.5f, float duration = 0.3f, float frequency = 25f)
        {
            if (virtualCamera != null)
            {
                return StartCoroutine(DoCinemachineShake(intensity, duration));
            }
            else if (mainCamera != null)
            {
                return StartCoroutine(DoSimpleShake(mainCamera.transform, intensity, duration, frequency));
            }
            return null;
        }

        private IEnumerator DoCinemachineShake(float intensity, float duration)
        {
            var noise = virtualCamera.GetCinemachineComponent<Cinemachine.CinemachineBasicMultiChannelPerlin>();
            if (noise == null)
            {
                Debug.LogWarning("[AnimationDirector] CinemachineBasicMultiChannelPerlin not found on virtual camera");
                yield break;
            }

            noise.m_AmplitudeGain = intensity;
            yield return new WaitForSeconds(duration);
            noise.m_AmplitudeGain = 0f;
        }

        private IEnumerator DoSimpleShake(Transform camTransform, float intensity, float duration, float frequency)
        {
            Vector3 originalPos = camTransform.localPosition;
            float timer = 0f;

            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                float dampening = 1f - (timer / duration);
                float offsetX = UnityEngine.Random.Range(-1f, 1f) * intensity * dampening;
                float offsetY = UnityEngine.Random.Range(-1f, 1f) * intensity * dampening;
                camTransform.localPosition = originalPos + new Vector3(offsetX, offsetY, 0f);
                yield return null;
            }

            camTransform.localPosition = originalPos;
        }

        /// <summary>
        /// Di chuyển camera đến vị trí mới.
        /// </summary>
        public Coroutine MoveCamera(Vector3 targetPosition, float duration = 1f, string easeType = "InOutQuad")
        {
            if (mainCamera == null) return null;
            return StartCoroutine(DoMoveCamera(mainCamera.transform, targetPosition, duration, easeType));
        }

        private IEnumerator DoMoveCamera(Transform camTransform, Vector3 target, float duration, string easeType)
        {
            Vector3 start = camTransform.position;
            float timer = 0f;

            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / duration);
                t = ApplyEase(t, easeType);
                camTransform.position = Vector3.Lerp(start, target, t);
                yield return null;
            }

            camTransform.position = target;
        }

        /// <summary>
        /// Zoom camera (orthographic size hoặc FOV).
        /// </summary>
        public Coroutine ZoomCamera(float targetValue, float duration = 1f, string easeType = "InOutQuad")
        {
            if (mainCamera == null) return null;
            return StartCoroutine(DoZoomCamera(targetValue, duration, easeType));
        }

        private IEnumerator DoZoomCamera(float targetValue, float duration, string easeType)
        {
            float startValue = mainCamera.orthographic ? mainCamera.orthographicSize : mainCamera.fieldOfView;
            float timer = 0f;

            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / duration);
                t = ApplyEase(t, easeType);

                float value = Mathf.Lerp(startValue, targetValue, t);
                if (mainCamera.orthographic)
                    mainCamera.orthographicSize = value;
                else
                    mainCamera.fieldOfView = value;

                yield return null;
            }

            if (mainCamera.orthographic)
                mainCamera.orthographicSize = targetValue;
            else
                mainCamera.fieldOfView = targetValue;
        }

        #endregion

        #region Utility

        /// <summary>
        /// Áp dụng easing function đơn giản.
        /// </summary>
        private float ApplyEase(float t, string easeType)
        {
            switch (easeType)
            {
                case "Linear": return t;
                case "InQuad": return t * t;
                case "OutQuad": return t * (2f - t);
                case "InOutQuad": return t < 0.5f ? 2f * t * t : -1f + (4f - 2f * t) * t;
                case "InCubic": return t * t * t;
                case "OutCubic": return (--t) * t * t + 1f;
                case "InOutCubic": return t < 0.5f ? 4f * t * t * t : (t - 1f) * (2f * t - 2f) * (2f * t - 2f) + 1f;
                case "InExpo": return t == 0f ? 0f : Mathf.Pow(2f, 10f * (t - 1f));
                case "OutExpo": return t == 1f ? 1f : 1f - Mathf.Pow(2f, -10f * t);
                default: return t < 0.5f ? 2f * t * t : -1f + (4f - 2f * t) * t; // Default InOutQuad
            }
        }

        #endregion
    }
}

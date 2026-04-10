using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using MicTest;

namespace GlassesHUD
{
    /// <summary>
    /// Hiệu ứng sóng âm thanh cho HUD kính, vẽ bằng UI Graphic.
    /// 
    /// Kế thừa MaskableGraphic nên render TRONG Canvas pipeline,
    /// không bị chìm hay đè bởi các UI element khác.
    /// 
    /// Vẽ 3 lớp sóng chồng lên nhau với gradient cyan → purple.
    /// Lấy loudness từ MicManager (mic tập trung).
    /// Khi không có âm thanh, sóng vẫn dao động nhẹ (idle animation).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class HUDWaveVisualizer : MaskableGraphic
    {
        [Header("=== Audio Input ===")]
        [Tooltip("AudioSource để lấy dữ liệu âm thanh (kéo thả vào đây)")]
        public AudioSource audioSource;

        [Tooltip("Độ nhạy khuếch đại âm lượng")]
        public float sensitivity = 15f;

        [Header("=== Wave Configuration ===")]
        [Tooltip("Số điểm vẽ mỗi sóng (nhiều hơn = mượt hơn)")]
        public int pointCount = 100;

        [Tooltip("Độ dày đường sóng chủ (pixel)")]
        public float lineThickness = 2f;

        [Tooltip("Tốc độ sóng chạy ngang")]
        public float waveSpeed = 2.5f;

        [Tooltip("Tần số sóng (số lượng uốn lượn)")]
        public float waveFrequency = 4f;

        [Header("=== Idle Animation ===")]
        [Tooltip("Biên độ khi không có âm thanh (idle)")]
        public float idleAmplitude = 0.15f;

        [Header("=== Gradient Colors ===")]
        [Tooltip("Màu đầu gradient (Cyan)")]
        public Color colorStart = new Color(0f, 0.83f, 1f, 1f);       // #00D4FF

        [Tooltip("Màu giữa gradient")]
        public Color colorMid = new Color(0.4f, 0.4f, 1f, 1f);        // #6666FF

        [Tooltip("Màu cuối gradient (Purple)")]
        public Color colorEnd = new Color(0.545f, 0.361f, 0.965f, 1f); // #8B5CF6

        [Header("=== Smoothing ===")]
        [Tooltip("Tốc độ smoothing (nhỏ = mượt hơn)")]
        public float smoothSpeed = 12f;

        // Audio data
        private float[] audioSamples = new float[512];
        private float smoothedLoudness = 0f;
        private float currentLoudness = 0f;

        protected override void Start()
        {
            base.Start();
        }

        void Update()
        {
            // 1. Lấy loudness từ MicManager hoặc AudioSource
            UpdateAudioLoudness();

            // 2. Smoothing
            float targetLoudness = currentLoudness;
            if (targetLoudness < idleAmplitude)
                targetLoudness = idleAmplitude;

            smoothedLoudness = Mathf.Lerp(smoothedLoudness, targetLoudness, Time.deltaTime * smoothSpeed);
            smoothedLoudness = Mathf.Max(smoothedLoudness, idleAmplitude * 0.5f);

            // 3. Yêu cầu vẽ lại mỗi frame
            SetVerticesDirty();
        }

        /// <summary>
        /// Vẽ sóng bằng UI mesh (trong Canvas pipeline).
        /// </summary>
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            Rect rect = rectTransform.rect;
            float width = rect.width;
            float height = rect.height;
            float halfHeight = height / 2f;
            float time = Time.time;

            // Vẽ 3 lớp sóng (từ dưới lên trên)
            DrawWaveStrip(vh, rect, time, waveFrequency, waveSpeed, 1f, lineThickness, 1f);
            DrawWaveStrip(vh, rect, time, waveFrequency * 1.4f, -waveSpeed * 0.7f, 0.6f, lineThickness * 0.7f, 0.5f);
            DrawWaveStrip(vh, rect, time, waveFrequency * 2.1f, waveSpeed * 0.4f, 0.3f, lineThickness * 0.5f, 0.3f);
        }

        /// <summary>
        /// Vẽ một lớp sóng dạng triangle strip (ribbon).
        /// </summary>
        private void DrawWaveStrip(VertexHelper vh, Rect rect, float time,
            float frequency, float speed, float amplitudeMult, float thickness, float opacityMult)
        {
            float width = rect.width;
            float height = rect.height;
            float halfHeight = height / 2f;
            float maxAmplitude = halfHeight * 0.8f; // Max 80% chiều cao
            float timeOffset = time * speed;

            int baseIndex = vh.currentVertCount;

            for (int i = 0; i < pointCount; i++)
            {
                float t = (float)i / (pointCount - 1); // 0 → 1
                float xPos = rect.xMin + t * width;

                // === TOÁN HỌC SÓNG ===
                float y1 = Mathf.Sin((t * frequency * Mathf.PI * 2f) + timeOffset);
                float y2 = Mathf.Sin((t * frequency * 1.7f * Mathf.PI * 2f) - timeOffset * 0.6f) * 0.4f;
                float noise = (Mathf.PerlinNoise(t * 3f + time * 0.5f, time * 0.3f) - 0.5f) * 0.3f;

                float combinedY = (y1 + y2 + noise) * maxAmplitude * smoothedLoudness * amplitudeMult;

                // Fade hai đầu
                float edgeFade = Mathf.Sin(t * Mathf.PI);
                edgeFade = edgeFade * edgeFade;
                combinedY *= edgeFade;

                float yCenter = rect.center.y + combinedY;

                // Gradient màu theo vị trí X
                Color col = GetGradientColor(t);
                col.a *= opacityMult * edgeFade; // Fade alpha ở 2 đầu

                // Tạo 2 vertex (trên và dưới) cho triangle strip
                Vector3 posTop = new Vector3(xPos, yCenter + thickness / 2f, 0);
                Vector3 posBot = new Vector3(xPos, yCenter - thickness / 2f, 0);

                UIVertex vertTop = UIVertex.simpleVert;
                vertTop.position = posTop;
                vertTop.color = col;

                UIVertex vertBot = UIVertex.simpleVert;
                vertBot.position = posBot;
                vertBot.color = col;

                vh.AddVert(vertTop);
                vh.AddVert(vertBot);

                // Nối triangle với điểm trước đó
                if (i > 0)
                {
                    int idx = baseIndex + i * 2;
                    // Triangle 1
                    vh.AddTriangle(idx - 2, idx - 1, idx);
                    // Triangle 2
                    vh.AddTriangle(idx - 1, idx + 1, idx);
                }
            }
        }

        /// <summary>
        /// Lấy màu gradient theo vị trí t (0→1).
        /// </summary>
        private Color GetGradientColor(float t)
        {
            if (t < 0.5f)
            {
                return Color.Lerp(colorStart, colorMid, t * 2f);
            }
            else
            {
                return Color.Lerp(colorMid, colorEnd, (t - 0.5f) * 2f);
            }
        }

        /// <summary>
        /// Lấy dữ liệu âm thanh từ MicManager hoặc AudioSource.
        /// </summary>
        private void UpdateAudioLoudness()
        {
            currentLoudness = 0f;

            // ★ Ưu tiên lấy từ MicManager (mic tập trung)
            var micMgr = MicManager.Instance;
            if (micMgr != null && micMgr.IsMicActive)
            {
                currentLoudness = micMgr.Loudness;
                return;
            }

            // Fallback: AudioSource
            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.GetOutputData(audioSamples, 0);
                currentLoudness = CalculateRMS(audioSamples) * sensitivity;
            }
        }

        private float CalculateRMS(float[] samples)
        {
            float sum = 0f;
            for (int i = 0; i < samples.Length; i++)
                sum += samples[i] * samples[i];
            return Mathf.Sqrt(sum / samples.Length);
        }

        // ===== PUBLIC API =====

        public void SetAudioSource(AudioSource source)
        {
            audioSource = source;
        }

        public void SetColors(Color start, Color mid, Color end)
        {
            colorStart = start;
            colorMid = mid;
            colorEnd = end;
        }

        public void SetLoudnessOverride(float value)
        {
            smoothedLoudness = value;
        }
    }
}

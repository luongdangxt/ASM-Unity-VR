using UnityEngine;

namespace AppUI
{
    [RequireComponent(typeof(LineRenderer))]
    public class RibbonSiriWave : MonoBehaviour
    {
        [Header("Audio Source")]
        [Tooltip("Kéo thả AudioSource chứa đoạn nhạc của bạn vào đây")]
        public AudioSource audioSource;
        
        [Tooltip("Độ nhạy của sóng nhạc (nhân dải âm lượng lên mấy lần để sóng cao hơn)")]
        public float sensitivity = 10f;

        [Header("Wave Settings")]
        [Tooltip("Số lượng điểm vẽ sóng (càng cao càng mượt, gợi ý: 100-200)")]
        public int pointCount = 150;
        
        [Tooltip("Chiều rộng của sóng (kéo dài trục X) - Tính bằng Pixel nếu để trong Canvas")]
        public float width = 800f; // Tăng lên nhiều lần vì tọa độ UI rất lớn
        
        [Tooltip("Độ cao cơ bản của sóng khi có tiếng (Pixel)")]
        public float amplitudeConfig = 100f; // Phóng to cho chuẩn UI Canvas
        
        [Tooltip("Tốc độ sóng chạy ngang (liên tục)")]
        public float waveSpeed = 2f;
        
        [Tooltip("Độ dài uốn lượn (tần số sóng)")]
        public float waveLength = 5f;

        [Header("Smoothness")]
        [Tooltip("Tốc độ làm mượt sự thay đổi âm lượng, số nhỏ mượt hơn chậm cập nhật")]
        public float smoothness = 15f;

        [Header("UI Fix cho Canvas")]
        [Tooltip("Tích vào đây nếu object này nằm trong Canvas (để nó đè lên nút bấm UI)")]
        public bool renderOnTopOfUI = true;
        [Tooltip("Độ dày đường line (Tính bằng Pixel)")]
        public float lineWidth = 5f;

        private LineRenderer lineRenderer;
        private float[] audioSamples = new float[256]; // Mảng lấy cường độ âm thanh
        private float smoothedLoudness = 0f;

        void Awake()
        {
            lineRenderer = GetComponent<LineRenderer>();
            lineRenderer.positionCount = pointCount;
            lineRenderer.useWorldSpace = false; // Quan trọng: Cho line vẽ theo object Local (để di chuyển UI nó đi theo)
            
            // Fix để LineRenderer đè được lên UI Canvas (Screen Space Overlay / Camera)
            if (renderOnTopOfUI)
            {
                lineRenderer.sortingOrder = 32000; // Số to để nổi lên trên cùng Canvas
            }
            
            // Chỉnh độ dày mỏng
            lineRenderer.startWidth = lineWidth;
            lineRenderer.endWidth = lineWidth;

            // Tự tìm AudioSource trên chính object này nếu chưa gán
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
            }
        }

        void Update()
        {
            float currentLoudness = 0f;

            // 1. Lấy độ ồn thực tế từ bài hát
            if (audioSource != null && audioSource.isPlaying)
            {
                // Lấy spectrum (âm thanh thực) từ AudioSource
                audioSource.GetOutputData(audioSamples, 0);
                
                // Tính trung bình cộng biên độ âm lượng (RMS - Root Mean Square)
                float sum = 0f;
                for (int i = 0; i < audioSamples.Length; i++)
                {
                    sum += audioSamples[i] * audioSamples[i]; // bình phương để bỏ số âm
                }
                currentLoudness = Mathf.Sqrt(sum / audioSamples.Length) * sensitivity;
            }

            // 2. Làm mượt (Lerp) biên độ nhảy của sóng (cực kỳ quan trọng để ra dải lụa mượt)
            smoothedLoudness = Mathf.Lerp(smoothedLoudness, currentLoudness, Time.deltaTime * smoothness);

            // Giới hạn max để nó không bay vút mất màn hình nếu tiếng quá to
            smoothedLoudness = Mathf.Clamp(smoothedLoudness, 0.05f, 5f); 

            // 3. Render sóng
            DrawWave();
        }

        private void DrawWave()
        {
            float halfWidth = width / 2f;

            for (int i = 0; i < pointCount; i++)
            {
                float xProgress = (float)i / (pointCount - 1); // Normalize X (0 đến 1)
                float xPos = Mathf.Lerp(-halfWidth, halfWidth, xProgress); // Position X trong màn hình

                // --- TOÁN HỌC TẠO DẢI LỤA XOẮN Y NHƯ ẢNH GỐC ---
                
                // Trục thời gian làm sóng trôi
                float timeOffset = Time.time * waveSpeed;

                // Hàm Sine 1: Sóng chủ đạo to (Thân Rồng)
                float y1 = Mathf.Sin((xProgress * waveLength) + timeOffset);
                
                // Hàm Sine 2: Sóng phụ (vặn xoắn ngược chiều để tạo cảm giác 3D)
                float y2 = Mathf.Sin((xProgress * (waveLength * 1.5f)) - (timeOffset * 0.8f)) * 0.6f;

                // Trộn 2 sóng lại và nhân với âm lượng nhạc
                float combinedY = (y1 + y2) * (amplitudeConfig * smoothedLoudness); // amplitudeConfig bây giờ tính bằng Pixel

                // --- KỸ THUẬT FADE 2 ĐẦU ---
                // Dùng hàm Parabola/Sin dẹp 2 đầu sóng X=0 và X=1 về số 0. 
                // Ở giữa sóng sẽ bóp to nhất (Giống ảnh)
                float edgeFade = Mathf.Sin(xProgress * Mathf.PI); 
                combinedY *= edgeFade;

                // Gán toạ độ điểm mới cho Line (Toạ độ Local so với Object dán script)
                lineRenderer.SetPosition(i, new Vector3(xPos, combinedY, 0));
            }
        }
    }
}

using UnityEngine;

namespace VoiceAI
{
    /// <summary>
    /// Debug UI tập trung cho hệ thống Voice AI.
    /// Hiển thị trạng thái, nút điều khiển, điểm nhận diện user, và thông tin debug.
    /// </summary>
    public class VoiceAIDebugUI : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Kéo VoiceAIManager vào đây, hoặc để trống sẽ tự tìm")]
        public VoiceAIManager voiceManager;
        
        [Header("UI Settings")]
        [SerializeField] private bool showGUI = true;
        [SerializeField] private int fontSize = 18;
        [SerializeField] private float panelWidth = 350f;
        [SerializeField] private float panelX = 10f;
        [SerializeField] private float panelY = 10f;
        
        private bool _showAdvanced = false;
        
        // ═══ Speaker Verification State ═══
        private SpeakerRole _lastRole = SpeakerRole.UNKNOWN;
        private float _lastScore = 0f;
        private float _lastRawScore = 0f;
        private VerificationConfidence _lastConfidence = VerificationConfidence.Unknown;
        private float _lastVerificationTime = -1f;
        private int _totalVerifications = 0;
        private int _userCount = 0;
        private int _strangerCount = 0;
        private bool _subscribedEvents = false;

        private void Start()
        {
            if (voiceManager == null)
            {
                voiceManager = FindObjectOfType<VoiceAIManager>();
            }
            
            SubscribeToEvents();
        }
        
        private void OnEnable()
        {
            SubscribeToEvents();
        }
        
        private void OnDisable()
        {
            UnsubscribeFromEvents();
        }
        
        private void OnDestroy()
        {
            UnsubscribeFromEvents();
        }
        
        /// <summary>
        /// Subscribe vào events của VoiceAIManager để nhận kết quả verification
        /// </summary>
        private void SubscribeToEvents()
        {
            if (_subscribedEvents || voiceManager == null) return;
            
            voiceManager.OnAudioPacketReady += HandleAudioPacket;
            _subscribedEvents = true;
        }
        
        private void UnsubscribeFromEvents()
        {
            if (!_subscribedEvents || voiceManager == null) return;
            
            voiceManager.OnAudioPacketReady -= HandleAudioPacket;
            _subscribedEvents = false;
        }
        
        /// <summary>
        /// Xử lý khi nhận AudioPacket từ pipeline - lấy kết quả verification
        /// </summary>
        private void HandleAudioPacket(AudioPacket packet)
        {
            _lastRole = packet.Role;
            _lastScore = packet.VerificationScore;
            _lastVerificationTime = Time.time;
            _totalVerifications++;
            
            if (packet.Role == SpeakerRole.USER)
                _userCount++;
            else if (packet.Role == SpeakerRole.STRANGER)
                _strangerCount++;
            
            // Lấy thêm thông tin chi tiết từ verifier nếu có
            if (voiceManager.Pipeline?.Verifier != null)
            {
                _lastConfidence = GetCurrentConfidence(packet.VerificationScore);
            }
        }
        
        /// <summary>
        /// Xác định confidence dựa trên score và threshold
        /// </summary>
        private VerificationConfidence GetCurrentConfidence(float score)
        {
            if (voiceManager.Pipeline?.Verifier == null)
                return VerificationConfidence.Unknown;
                
            float threshold = voiceManager.Pipeline.Verifier.Threshold;
            float margin = voiceManager.Pipeline.Verifier.ConfidenceMargin;
            
            if (score >= threshold + margin || score <= threshold - margin)
                return VerificationConfidence.High;
            else
                return VerificationConfidence.Low;
        }

        private void OnGUI()
        {
            if (!showGUI) return;

            // Setup style
            GUI.skin.box.fontSize = fontSize + 2;
            GUI.skin.button.fontSize = fontSize;
            GUI.skin.label.fontSize = fontSize;
            GUI.skin.toggle.fontSize = fontSize;

            GUILayout.BeginArea(new Rect(panelX, panelY, panelWidth, Screen.height - 20));
            
            GUILayout.Box("🎙 Voice AI Debug Panel");

            if (voiceManager == null)
            {
                GUILayout.Label("⚠ VoiceAIManager không tìm thấy!");
                if (GUILayout.Button("🔍 Tìm VoiceAIManager"))
                {
                    voiceManager = FindObjectOfType<VoiceAIManager>();
                    SubscribeToEvents();
                }
                GUILayout.EndArea();
                return;
            }
            
            // Đảm bảo subscribe events
            if (!_subscribedEvents)
            {
                SubscribeToEvents();
            }

            // ═══ STATUS ═══
            GUILayout.Space(5);
            DrawStatus();
            
            // ═══ SPEAKER VERIFICATION ═══
            GUILayout.Space(10);
            DrawVerificationScore();
            
            // ═══ CONTROLS ═══
            GUILayout.Space(10);
            DrawRecordingControls();
            
            GUILayout.Space(5);
            DrawEnrollmentControls();
            
            // ═══ ADVANCED ═══
            GUILayout.Space(10);
            _showAdvanced = GUILayout.Toggle(_showAdvanced, "📋 Hiện tùy chọn nâng cao");
            
            if (_showAdvanced)
            {
                DrawAdvancedControls();
            }

            GUILayout.EndArea();
        }

        private void DrawStatus()
        {
            GUILayout.Label($"Pipeline: {(voiceManager.IsInitialized ? "✅ Sẵn sàng" : "❌ Chưa khởi tạo")}");
            GUILayout.Label($"Profile: {(voiceManager.HasOwnerProfile ? $"✅ ({voiceManager.EnrollmentSampleCount} samples)" : "❌ Chưa đăng ký")}");
            GUILayout.Label($"Recording: {(voiceManager.IsRecording ? "🔴 Đang thu" : "⏹ Dừng")}");
            GUILayout.Label($"Model: {voiceManager.ActiveModelName}");
        }
        
        /// <summary>
        /// Vẽ section hiển thị điểm đánh giá nhận diện người dùng
        /// </summary>
        private void DrawVerificationScore()
        {
            // Header box
            GUILayout.Box("🔐 Nhận diện người dùng");
            
            if (!voiceManager.HasOwnerProfile)
            {
                GUI.color = Color.yellow;
                GUILayout.Label("⚠ Chưa đăng ký giọng → không thể nhận diện");
                GUI.color = Color.white;
                return;
            }
            
            // Vai trò hiện tại với màu và emoji
            string roleEmoji;
            string roleText;
            Color roleColor;
            
            switch (_lastRole)
            {
                case SpeakerRole.USER:
                    roleEmoji = "✅";
                    roleText = "CHỦ NHÂN (USER)";
                    roleColor = new Color(0.2f, 0.9f, 0.3f); // Xanh lá
                    break;
                case SpeakerRole.STRANGER:
                    roleEmoji = "🚫";
                    roleText = "NGƯỜI LẠ (STRANGER)";
                    roleColor = new Color(1f, 0.3f, 0.3f); // Đỏ
                    break;
                default:
                    roleEmoji = "❓";
                    roleText = "CHƯA XÁC ĐỊNH";
                    roleColor = new Color(0.8f, 0.8f, 0.3f); // Vàng
                    break;
            }
            
            GUI.color = roleColor;
            GUILayout.Label($"  {roleEmoji} Kết quả: {roleText}");
            GUI.color = Color.white;
            
            // Điểm similarity
            GUILayout.Label($"  📊 Điểm: {_lastScore:F3}");
            
            // Thanh progress bar cho score
            DrawScoreBar(_lastScore);
            
            // Confidence
            string confidenceText;
            Color confidenceColor;
            switch (_lastConfidence)
            {
                case VerificationConfidence.High:
                    confidenceText = "🟢 CAO";
                    confidenceColor = new Color(0.2f, 0.9f, 0.3f);
                    break;
                case VerificationConfidence.Low:
                    confidenceText = "🟡 THẤP (gần ngưỡng)";
                    confidenceColor = new Color(1f, 0.8f, 0.2f);
                    break;
                default:
                    confidenceText = "⚪ Chưa có";
                    confidenceColor = Color.gray;
                    break;
            }
            
            GUI.color = confidenceColor;
            GUILayout.Label($"  Độ tin cậy: {confidenceText}");
            GUI.color = Color.white;
            
            // Threshold info
            if (voiceManager.Pipeline?.Verifier != null)
            {
                float threshold = voiceManager.Pipeline.Verifier.Threshold;
                float margin = voiceManager.Pipeline.Verifier.ConfidenceMargin;
                GUILayout.Label($"  Ngưỡng: {threshold:F3} (±{margin:F3})");
            }
            
            // Thời gian verification gần nhất
            if (_lastVerificationTime >= 0)
            {
                float elapsed = Time.time - _lastVerificationTime;
                string timeText = elapsed < 1f ? "vừa xong" : $"{elapsed:F0}s trước";
                GUILayout.Label($"  ⏱ Lần cuối: {timeText}");
            }
            else
            {
                GUILayout.Label("  ⏱ Chưa có lần nhận diện nào");
            }
            
            // Thống kê
            if (_totalVerifications > 0)
            {
                float userRate = _totalVerifications > 0 ? (float)_userCount / _totalVerifications * 100f : 0f;
                GUILayout.Label($"  📈 Thống kê: {_userCount}👤/{_strangerCount}🚫/{_totalVerifications} tổng ({userRate:F0}% user)");
            }
        }
        
        /// <summary>
        /// Vẽ thanh progress bar hiển thị score
        /// Thanh sẽ đổi màu: Đỏ (thấp) → Vàng (gần threshold) → Xanh (cao)
        /// </summary>
        private void DrawScoreBar(float score)
        {
            float barWidth = panelWidth - 30f;
            float barHeight = 22f;
            
            Rect barRect = GUILayoutUtility.GetRect(barWidth, barHeight);
            barRect.x += 10f;
            barRect.width = barWidth;
            
            // Nền thanh bar (xám tối)
            GUI.color = new Color(0.2f, 0.2f, 0.2f, 0.8f);
            GUI.DrawTexture(barRect, Texture2D.whiteTexture);
            
            // Fill thanh bar
            if (score > 0)
            {
                Rect fillRect = new Rect(barRect.x, barRect.y, barRect.width * Mathf.Clamp01(score), barRect.height);
                
                // Gradient màu dựa theo threshold
                float threshold = 0.5f;
                if (voiceManager.Pipeline?.Verifier != null)
                {
                    threshold = voiceManager.Pipeline.Verifier.Threshold;
                }
                
                Color barColor;
                if (score >= threshold + 0.08f)
                    barColor = new Color(0.2f, 0.85f, 0.3f, 0.9f); // Xanh lá
                else if (score >= threshold - 0.08f)
                    barColor = new Color(1f, 0.8f, 0.2f, 0.9f);    // Vàng
                else
                    barColor = new Color(1f, 0.3f, 0.3f, 0.9f);    // Đỏ
                
                GUI.color = barColor;
                GUI.DrawTexture(fillRect, Texture2D.whiteTexture);
            }
            
            // Vẽ vạch threshold trên thanh bar
            if (voiceManager.Pipeline?.Verifier != null)
            {
                float threshold = voiceManager.Pipeline.Verifier.Threshold;
                float thresholdX = barRect.x + barRect.width * Mathf.Clamp01(threshold);
                
                GUI.color = Color.white;
                Rect lineRect = new Rect(thresholdX - 1f, barRect.y, 2f, barRect.height);
                GUI.DrawTexture(lineRect, Texture2D.whiteTexture);
            }
            
            // Text trên thanh bar
            GUI.color = Color.white;
            GUIStyle barStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = fontSize - 2,
                fontStyle = FontStyle.Bold
            };
            barStyle.normal.textColor = Color.white;
            
            string barText = score > 0 ? $"{score * 100:F1}%" : "Đang chờ...";
            GUI.Label(barRect, barText, barStyle);
            
            GUI.color = Color.white;
        }

        private void DrawRecordingControls()
        {
            if (!voiceManager.IsRecording)
            {
                if (GUILayout.Button("▶ Bắt đầu thu âm (VAD Test)", GUILayout.Height(45)))
                {
                    voiceManager.StartRecording();
                }
            }
            else
            {
                GUI.color = Color.red;
                if (GUILayout.Button("⏹ Dừng thu âm", GUILayout.Height(45)))
                {
                    voiceManager.StopRecording();
                }
                GUI.color = Color.white;
            }
        }

        private void DrawEnrollmentControls()
        {
            float duration = voiceManager.EnrollmentDuration;
            
            if (GUILayout.Button($"🎤 Đăng ký giọng ({duration:F0}s)", GUILayout.Height(40)))
            {
                voiceManager.StartEnrollmentRecording(duration, (samples) => 
                {
                    if (samples != null)
                        voiceManager.EnrollOwnerVoice(samples);
                });
            }
            
            if (voiceManager.HasOwnerProfile)
            {
                if (GUILayout.Button($"➕ Thêm mẫu giọng ({duration:F0}s)", GUILayout.Height(35)))
                {
                    voiceManager.StartEnrollmentRecording(duration, (samples) => 
                    {
                        if (samples != null)
                            voiceManager.AddOwnerVoiceSample(samples);
                    });
                }
            }
        }

        private void DrawAdvancedControls()
        {
            GUILayout.Space(5);
            
            // Profile management
            if (GUILayout.Button("🗑 Xóa Profile", GUILayout.Height(30)))
            {
                voiceManager.DeleteOwnerProfile();
            }
            
            // Reset verification stats
            if (GUILayout.Button("🔄 Reset thống kê nhận diện", GUILayout.Height(30)))
            {
                ResetVerificationStats();
            }
            

            
            // Debug audio
            GUILayout.Space(5);
            if (GUILayout.Button("📂 Mở thư mục audio debug", GUILayout.Height(30)))
            {
                string folder = AudioDebugSaver.GetSaveFolder();
                Debug.Log($"Audio save folder: {folder}");
                #if UNITY_EDITOR
                UnityEditor.EditorUtility.RevealInFinder(folder);
                #else
                Application.OpenURL("file://" + folder);
                #endif
            }
            
            if (GUILayout.Button("🧹 Xóa audio đã lưu", GUILayout.Height(30)))
            {
                AudioDebugSaver.ClearAllSavedAudio();
            }
            
            // Model info
            GUILayout.Space(5);
            if (GUILayout.Button("ℹ Hiện thông tin Model", GUILayout.Height(30)))
            {
                ShowModelInfo();
            }
        }
        
        /// <summary>
        /// Reset thống kê verification
        /// </summary>
        private void ResetVerificationStats()
        {
            _lastRole = SpeakerRole.UNKNOWN;
            _lastScore = 0f;
            _lastRawScore = 0f;
            _lastConfidence = VerificationConfidence.Unknown;
            _lastVerificationTime = -1f;
            _totalVerifications = 0;
            _userCount = 0;
            _strangerCount = 0;
            Debug.Log("[DebugUI] Verification stats reset");
        }

        private void ShowModelInfo()
        {
            if (voiceManager.Pipeline != null)
            {
                Debug.Log($"=== Current Model Info ===");
                Debug.Log($"  Model: Sentis");
                Debug.Log($"  Embedder Initialized: {voiceManager.Pipeline.Embedder?.IsInitialized ?? false}");
                Debug.Log($"  Embedding Dimension: {voiceManager.Pipeline.Embedder?.EmbeddingDimension ?? 0}");
                Debug.Log($"  Has Owner Profile: {voiceManager.HasOwnerProfile}");
            }
            else
            {
                Debug.Log("Pipeline not initialized");
            }
        }

        /// <summary>
        /// Bật/tắt debug panel
        /// </summary>
        public void ToggleVisibility()
        {
            showGUI = !showGUI;
        }
    }
}

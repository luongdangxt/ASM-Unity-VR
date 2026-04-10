using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace VoiceAI
{
    /// <summary>
    /// Main MonoBehaviour để quản lý hệ thống Voice AI.
    /// Cấu hình tập trung qua VoiceAIConfig ScriptableObject.
    /// Sử dụng Unity Sentis cho speaker embedding.
    /// </summary>
    public class VoiceAIManager : MonoBehaviour
    {
        [Header("═══ Configuration ═══")]
        [Tooltip("Kéo thả VoiceAIConfig asset vào đây. Tạo qua menu: Create > VoiceAI > Config")]
        [SerializeField] private VoiceAIConfig config;
        
        [Header("═══ Sentis Model ═══")]
        [Tooltip("ONNX model asset cho Sentis (kéo thả file .onnx vào đây)")]
        [SerializeField] private Unity.InferenceEngine.ModelAsset sentisModelAsset;
        
        private VoicePipeline _pipeline;
        private VoiceProfileManager _profileManager;
        
        private AudioClip _micClip;
        private string _micDevice;
        private int _lastSamplePosition;
        private bool _isRecording;
        
        private float[] _sampleBuffer;
        private int _chunkSamples;

        // ═══════════════════════════════════════
        //  EVENTS
        // ═══════════════════════════════════════
        public event Action OnRecordingStarted;
        public event Action OnRecordingStopped;
        public event Action<bool> OnSpeechStateChanged;
        public event Action<SpeakerRole, float> OnSpeakerIdentified;
        public event Action<AudioPacket> OnAudioPacketReady;
        public event Action OnOwnerEnrolled;

        // ═══════════════════════════════════════
        //  PROPERTIES  
        // ═══════════════════════════════════════
        
        /// <summary>True nếu đang thu âm</summary>
        public bool IsRecording => _isRecording;
        
        /// <summary>True nếu đã có owner profile</summary>
        public bool HasOwnerProfile => _profileManager?.HasProfile() ?? false;
        
        /// <summary>True nếu pipeline sẵn sàng</summary>
        public bool IsInitialized => _pipeline != null;
        
        /// <summary>Tên model đang active trong pipeline (luôn là Sentis)</summary>
        public string ActiveModelName => "Sentis";
        
        /// <summary>Truy cập pipeline</summary>
        public VoicePipeline Pipeline => _pipeline;
        
        /// <summary>Thời gian ghi âm enrollment (giây)</summary>
        public float EnrollmentDuration => config != null ? config.enrollmentDurationSec : 10f;
        
        /// <summary>Config hiện tại (read-only access)</summary>
        public VoiceAIConfig Config => config;

        // ═══════════════════════════════════════
        //  LIFECYCLE
        // ═══════════════════════════════════════
        
        private void Awake()
        {
            Initialize();
        }

        private void OnDestroy()
        {
            StopRecording();
            _pipeline?.Dispose();
        }

        /// <summary>
        /// Khởi tạo hệ thống. Tự động gọi trong Awake.
        /// </summary>
        public void Initialize()
        {
            if (config == null)
            {
                Debug.LogError("[VoiceAI] VoiceAIConfig chưa được gán! Tạo qua menu Create > VoiceAI > Config rồi kéo thả vào đây.");
                return;
            }
            
            Log("Initializing VoiceAI...");
            
            // Init profile manager
            _profileManager = new VoiceProfileManager();
            
            // Init pipeline với settings từ config
            _pipeline = new VoicePipeline(
                sampleRate: config.sampleRate, 
                verificationThreshold: config.verificationThreshold, 
                minSpeechDuration: config.minSpeechDurationSec,
                vadSpeechThreshold: config.vadSpeechThreshold,
                minSilenceDurationMs: config.minSilenceDurationMs,
                minSpeechStartDurationMs: config.minSpeechStartDurationMs,
                preSpeechBufferDurationMs: config.preSpeechBufferDurationMs
            );
            
            // Áp dụng confidence margin
            _pipeline.Verifier.ConfidenceMargin = config.confidenceMargin;
            
            // Subscribe to events
            _pipeline.OnSpeechStateChanged += (isSpeaking) => 
            {
                OnSpeechStateChanged?.Invoke(isSpeaking);
                Log($"Speech state: {(isSpeaking ? "SPEAKING" : "SILENCE")}");
            };
            
            _pipeline.OnSpeakerIdentified += (role, score) => 
            {
                OnSpeakerIdentified?.Invoke(role, score);
                Log($"Speaker identified: {role} (score: {score:F3})");
            };
            
            _pipeline.OnAudioPacketReady += (packet) => 
            {
                OnAudioPacketReady?.Invoke(packet);
                Log($"Packet ready: Role={packet.Role}, Duration={packet.DurationSeconds:F2}s, Score={packet.VerificationScore:F2}");
                
                // Lưu audio segment nếu bật debug
                if (config.saveAudioSegments)
                {
                    string savedPath = AudioDebugSaver.SavePacket(packet);
                    if (savedPath != null)
                    {
                        Log($"Audio saved: {Path.GetFileName(savedPath)}");
                    }
                }
            };
            
            // Khởi tạo VAD và Sentis model
            InitializeModels();
            
            // Load existing profile
            LoadOwnerProfile();
            
            // Calculate chunk size
            _chunkSamples = Mathf.RoundToInt(config.sampleRate * config.chunkDurationMs / 1000f);
            _sampleBuffer = new float[_chunkSamples];
            
            Log("VoiceAI initialized successfully");
        }

        // ═══════════════════════════════════════
        //  RECORDING
        // ═══════════════════════════════════════

        /// <summary>
        /// Bắt đầu thu âm từ microphone
        /// </summary>
        public void StartRecording()
        {
            if (_isRecording)
            {
                Log("Already recording");
                return;
            }

            if (Microphone.devices.Length == 0)
            {
                Debug.LogError("[VoiceAI] No microphone found!");
                return;
            }

            _micDevice = Microphone.devices[0];
            Log($"Using microphone: {_micDevice}");

            _micClip = Microphone.Start(_micDevice, true, config.recordingLengthSec, config.sampleRate);
            
            // Chờ mic sẵn sàng bằng coroutine thay vì busy-wait loop (tránh freeze UI)
            StartCoroutine(WaitForMicAndStartRecording());
        }
        
        private IEnumerator WaitForMicAndStartRecording()
        {
            // Chờ microphone sẵn sàng - yield thay vì busy-wait
            while (Microphone.GetPosition(_micDevice) <= 0)
            {
                yield return null;
            }
            
            _lastSamplePosition = 0;
            _isRecording = true;
            
            _pipeline.StartRecording();
            
            StartCoroutine(RecordingLoop());
            
            OnRecordingStarted?.Invoke();
            Log("Recording started");
        }

        /// <summary>
        /// Dừng thu âm
        /// </summary>
        public void StopRecording()
        {
            if (!_isRecording)
                return;

            _isRecording = false;
            
            StopAllCoroutines();
            
            if (_micDevice != null)
            {
                Microphone.End(_micDevice);
            }
            
            _pipeline.StopRecording();
            
            OnRecordingStopped?.Invoke();
            Log("Recording stopped");
        }

        // ═══════════════════════════════════════
        //  ENROLLMENT
        // ═══════════════════════════════════════

        /// <summary>
        /// Đăng ký giọng chủ nhân (enrollment)
        /// </summary>
        /// <param name="audioClip">AudioClip chứa giọng mẫu (2-5 giây)</param>
        /// <param name="addToExisting">True để thêm vào samples hiện có, False để thay thế</param>
        public bool EnrollOwnerVoice(AudioClip audioClip, bool addToExisting = false)
        {
            if (audioClip == null)
            {
                Debug.LogError("[VoiceAI] AudioClip is null");
                return false;
            }

            float[] samples = new float[audioClip.samples * audioClip.channels];
            audioClip.GetData(samples, 0);

            return EnrollOwnerVoice(samples, addToExisting);
        }

        /// <summary>
        /// Đăng ký giọng chủ nhân từ samples
        /// </summary>
        /// <param name="samples">Audio samples</param>
        /// <param name="addToExisting">True để thêm vào samples hiện có, False để thay thế</param>
        public bool EnrollOwnerVoice(float[] samples, bool addToExisting = false)
        {
            if (!_pipeline.EnrollOwner(samples, addToExisting))
            {
                return false;
            }

            // Save ALL embedding samples to storage
            var allEmbeddings = _pipeline.Verifier.GetAllOwnerEmbeddings();
            int sampleCount = _pipeline.Verifier.EnrollmentSampleCount;
            _profileManager.SaveAllSamples(allEmbeddings, $"Enrolled at {DateTime.Now}, Samples: {sampleCount}");
            
            OnOwnerEnrolled?.Invoke();
            Log($"Owner voice enrolled and saved (total samples: {sampleCount})");
            
            return true;
        }
        
        /// <summary>
        /// Thêm một mẫu giọng nói mới vào profile hiện có
        /// </summary>
        /// <param name="samples">Audio samples (2-5 giây)</param>
        public bool AddOwnerVoiceSample(float[] samples)
        {
            return EnrollOwnerVoice(samples, addToExisting: true);
        }
        
        /// <summary>
        /// Số lượng samples đã đăng ký
        /// </summary>
        public int EnrollmentSampleCount => _pipeline?.Verifier?.EnrollmentSampleCount ?? 0;

        /// <summary>
        /// Bắt đầu enrollment recording
        /// </summary>
        public void StartEnrollmentRecording(float durationSec, Action<float[]> onComplete)
        {
            StartCoroutine(EnrollmentRecordingCoroutine(durationSec, onComplete));
        }

        private IEnumerator EnrollmentRecordingCoroutine(float durationSec, Action<float[]> onComplete)
        {
            if (Microphone.devices.Length == 0)
            {
                Debug.LogError("[VoiceAI] No microphone found!");
                onComplete?.Invoke(null);
                yield break;
            }

            string device = Microphone.devices[0];
            int samples = Mathf.RoundToInt(config.sampleRate * durationSec);
            
            AudioClip clip = Microphone.Start(device, false, Mathf.CeilToInt(durationSec) + 1, config.sampleRate);
            
            Log($"Enrollment recording started ({durationSec}s)...");
            
            yield return new WaitForSeconds(durationSec);
            
            Microphone.End(device);
            
            float[] audioData = new float[samples];
            clip.GetData(audioData, 0);
            
            Log("Enrollment recording finished");
            
            onComplete?.Invoke(audioData);
        }

        // ═══════════════════════════════════════
        //  PROFILE MANAGEMENT
        // ═══════════════════════════════════════

        /// <summary>
        /// Load owner profile từ storage
        /// </summary>
        public void LoadOwnerProfile()
        {
            if (_profileManager.HasProfile())
            {
                var allEmbeddings = _profileManager.LoadAllSamples();
                if (allEmbeddings != null && allEmbeddings.Count > 0)
                {
                    _pipeline.Verifier.LoadOwnerEmbeddings(allEmbeddings);
                    Log($"Owner profile loaded: {_profileManager.GetProfileInfo()}");
                    Log($"Loaded {allEmbeddings.Count} embedding samples");
                }
            }
            else
            {
                Log("No owner profile found");
            }
        }

        /// <summary>
        /// Xóa owner profile
        /// </summary>
        public void DeleteOwnerProfile()
        {
            _profileManager.DeleteProfile();
            _pipeline.Verifier.ClearOwnerProfile();
            Log("Owner profile deleted");
        }

        // ═══════════════════════════════════════
        //  INTERNAL
        // ═══════════════════════════════════════

        // ═══ DEBUG TIMING ═══
        private float _lastHeartbeatTime = 0f;
        private int _loopIterationCount = 0;
        private float _maxFrameTimeMs = 0f;
        
        private IEnumerator RecordingLoop()
        {
            _lastHeartbeatTime = Time.realtimeSinceStartup;
            _loopIterationCount = 0;
            _maxFrameTimeMs = 0f;
            
            Debug.Log("[⏱ DEBUG] RecordingLoop STARTED (async mode)");
            
            while (_isRecording)
            {
                try
                {
                    float frameStart = Time.realtimeSinceStartup;
                    int chunksThisFrame = 0;
                    _loopIterationCount++;
                    
                    int currentPos = Microphone.GetPosition(_micDevice);
                    
                    // ⚠️ Mic có thể trả về -1 khi chưa sẵn sàng → skip frame này
                    if (currentPos < 0)
                    {
                        Debug.LogWarning($"[MIC] GetPosition returned {currentPos}! Mic may have stopped.");
                        currentPos = _lastSamplePosition; // Giả lập không có sample mới
                    }

                    // ═══ CIRCULAR BUFFER: Tính samplesAvailable đúng chuẩn ═══
                    // _lastSamplePosition và currentPos đều trong [0, _micClip.samples)
                    int samplesAvailable;
                    if (currentPos >= _lastSamplePosition)
                        samplesAvailable = currentPos - _lastSamplePosition;
                    else
                        samplesAvailable = (_micClip.samples - _lastSamplePosition) + currentPos;
                    
                    while (samplesAvailable >= _chunkSamples)
                    {
                        // readPosition luôn trong [0, _micClip.samples)
                        int readPosition = _lastSamplePosition;
                        
                        if (readPosition + _chunkSamples <= _micClip.samples)
                        {
                            _micClip.GetData(_sampleBuffer, readPosition);
                        }
                        else
                        {
                            int firstPart = _micClip.samples - readPosition;
                            float[] temp = new float[firstPart];
                            _micClip.GetData(temp, readPosition);
                            Array.Copy(temp, _sampleBuffer, firstPart);
                            
                            int secondPart = _chunkSamples - firstPart;
                            temp = new float[secondPart];
                            _micClip.GetData(temp, 0);
                            Array.Copy(temp, 0, _sampleBuffer, firstPart, secondPart);
                        }
                        
                        float chunkStart = Time.realtimeSinceStartup;
                        _pipeline.ProcessAudioChunk(_sampleBuffer);
                        float chunkMs = (Time.realtimeSinceStartup - chunkStart) * 1000f;
                        
                        if (chunkMs > 10f)
                        {
                            Debug.LogWarning($"[⏱ DEBUG] ProcessAudioChunk took {chunkMs:F1}ms (SLOW!) - iteration #{_loopIterationCount}");
                        }
                        
                        chunksThisFrame++;
                        // ═══ WRAP AROUND: Giữ _lastSamplePosition trong [0, _micClip.samples) ═══
                        _lastSamplePosition = (_lastSamplePosition + _chunkSamples) % _micClip.samples;
                        samplesAvailable -= _chunkSamples;
                    }
                    
                    // ═══ XỬ LÝ KẾT QUẢ TỪ BACKGROUND THREAD ═══
                    _pipeline.Update();

                    float frameTotalMs = (Time.realtimeSinceStartup - frameStart) * 1000f;
                    
                    if (frameTotalMs > _maxFrameTimeMs) _maxFrameTimeMs = frameTotalMs;
                    
                    if (frameTotalMs > 50f)
                    {
                        Debug.LogError($"[⏱ DEBUG] ⚠️ FRAME BLOCK: {frameTotalMs:F1}ms! chunks={chunksThisFrame}, iteration #{_loopIterationCount}");
                    }
                    
                    // 💓 Heartbeat
                    float now = Time.realtimeSinceStartup;
                    if (now - _lastHeartbeatTime >= 5f)
                    {
                        int micPos = Microphone.GetPosition(_micDevice);
                        Debug.Log($"[💓 HEARTBEAT] iter#{_loopIterationCount}, maxFrame={_maxFrameTimeMs:F1}ms, speaking={_pipeline.IsSpeaking}, speechBuf={_pipeline.SpeechBufferSampleCount}, pendingQ={_pipeline.PendingQueueCount}, bgBusy={_pipeline.IsBackgroundProcessing}, inferPoll={_pipeline.IsInferencePolling}, micPos={micPos}, lastPos={_lastSamplePosition}");
                        _lastHeartbeatTime = now;
                        _maxFrameTimeMs = 0f;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[❌ RECORDING LOOP] Exception caught (coroutine continues): {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
                }

                yield return null;
            }
            
            // Khi dừng recording, vẫn cần xử lý kết quả còn lại từ background thread
            _pipeline.Update();
            
            Debug.Log($"[⏱ DEBUG] RecordingLoop ENDED after {_loopIterationCount} iterations");
        }

        /// <summary>
        /// Khởi tạo VAD và Sentis embedding model
        /// </summary>
        private void InitializeModels()
        {
            // 1. Khởi tạo VAD (vẫn dùng Sherpa-ONNX cho VAD)
            string vadPath = Path.Combine(Application.streamingAssetsPath, config.vadModelName);
            _pipeline.InitializeVAD(vadPath);
            
            // 2. Khởi tạo Sentis embedding model
            if (sentisModelAsset == null)
            {
                Debug.LogError("[VoiceAI] Sentis Model Asset chưa được gán! Kéo thả file .onnx vào trường 'Sentis Model Asset' trong Inspector.");
                return;
            }
            
            var sentisExtractor = new SentisEmbeddingExtractor();
            bool success = sentisExtractor.Initialize(sentisModelAsset, config.sentisBackendType);
            
            if (success)
            {
                _pipeline.SetEmbedder(sentisExtractor);
                Log($"Sentis model initialized (backend: {config.sentisBackendType})");
            }
            else
            {
                Debug.LogError("[VoiceAI] Failed to initialize Sentis model!");
                sentisExtractor.Dispose();
            }
        }

        private void Log(string message)
        {
            if (config != null && config.logDebugInfo)
            {
                Debug.Log($"[VoiceAI] {message}");
            }
        }
    }
}

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace VoiceAI
{
    /// <summary>
    /// Pipeline xử lý audio chính
    /// Kết hợp VAD → Speaker Embedding (Sentis) → Verification → Tagging
    /// 
    /// Xử lý đa luồng:
    /// - Main thread: VAD detection, đọc mic, fire events
    /// - Background thread: Mel Filterbank + Sentis inference + Verification
    /// </summary>
    public class VoicePipeline : IDisposable
    {
        private readonly VoiceActivityDetector _vad;
        private IEmbeddingExtractor _embedder;
        private readonly SpeakerVerifier _verifier;
        
        private readonly Queue<float> _preSpeechBuffer;
        private readonly int _preSpeechSamples;
        private readonly List<float> _speechBuffer;
        private readonly int _sampleRate;
        private readonly float _minSpeechDurationForVerification;
        
        // Auto-flush: tự động xử lý speech buffer khi vượt quá max duration
        // Tránh tình trạng nói liên tục 30+ giây mà không có kết quả
        private const float MAX_SPEECH_BUFFER_SECONDS = 5f;
        private readonly int _maxSpeechBufferSamples;
        
        private bool _isRecording;

        // ═══════════════════════════════════════
        //  ASYNC PROCESSING (đa luồng)
        // ═══════════════════════════════════════
        
        /// <summary>Hàng đợi speech samples chờ xử lý trên background thread</summary>
        private readonly ConcurrentQueue<float[]> _pendingSpeechQueue = new ConcurrentQueue<float[]>();
        
        /// <summary>Hàng đợi mel data đã chuẩn bị xong, chờ inference trên main thread</summary>
        private readonly ConcurrentQueue<PendingInferenceItem> _pendingInference = new ConcurrentQueue<PendingInferenceItem>();
        
        /// <summary>Hàng đợi kết quả đã xử lý xong (sau inference), chờ fire events trên main thread</summary>
        private readonly ConcurrentQueue<ProcessedResult> _completedResults = new ConcurrentQueue<ProcessedResult>();
        
        /// <summary>True khi background thread đang xử lý</summary>
        private volatile bool _isBackgroundProcessing = false;
        
        /// <summary>Đếm số lần gọi ProcessSpeechBuffer (debug)</summary>
        private int _processBufferCallCount = 0;
        
        /// <summary>Item đang chờ inference async hoàn thành (poll mỗi frame)</summary>
        private PendingInferenceItem? _currentInferenceItem = null;
        
        /// <summary>Stopwatch đo thời gian poll (debug)</summary>
        private Stopwatch _inferenceStartSw;
        
        /// <summary>Đếm số frame đã poll (debug)</summary>
        private int _pollFrameCount = 0;
        
        /// <summary>Số items trong pending queue (debug)</summary>
        public int PendingQueueCount => _pendingSpeechQueue.Count;
        
        /// <summary>True nếu đang có background task chạy</summary>
        public bool IsBackgroundProcessing => _isBackgroundProcessing;
        
        /// <summary>True nếu đang có async inference đang poll</summary>
        public bool IsInferencePolling => _currentInferenceItem.HasValue;
        
        /// <summary>
        /// Cấu trúc lưu kết quả từ background thread
        /// Chỉ chứa MelFeaturesData (thread-safe) — inference sẽ chạy trên main thread
        /// </summary>
        private struct PendingInferenceItem
        {
            public AudioPacket Packet;
            public MelFeaturesData MelData;
            public float BackgroundProcessingMs;
            public float DurationSec;
            public int CallCount;
        }
        
        /// <summary>Cấu trúc kết quả cuối cùng (sau inference trên main thread)</summary>
        private struct ProcessedResult
        {
            public AudioPacket Packet;
            public SpeakerRole Role;
            public float Score;
            public bool HasVerification;
            public float ProcessingTimeMs;
        }

        // ═══════════════════════════════════════
        //  EVENTS
        // ═══════════════════════════════════════

        /// <summary>Sự kiện khi có audio packet mới được xử lý</summary>
        public event Action<AudioPacket> OnAudioPacketReady;
        
        /// <summary>Sự kiện khi phát hiện người nói (USER hoặc STRANGER)</summary>
        public event Action<SpeakerRole, float> OnSpeakerIdentified;
        
        /// <summary>Sự kiện khi VAD phát hiện speech start/end</summary>
        public event Action<bool> OnSpeechStateChanged;

        // ═══════════════════════════════════════
        //  PROPERTIES
        // ═══════════════════════════════════════

        /// <summary>True nếu đang thu âm</summary>
        public bool IsRecording => _isRecording;
        
        /// <summary>True nếu đang có speech</summary>
        public bool IsSpeaking => _vad.IsSpeaking;
        
        /// <summary>Truy cập VAD</summary>
        public VoiceActivityDetector VAD => _vad;
        
        /// <summary>Truy cập Speaker Verifier</summary>
        public SpeakerVerifier Verifier => _verifier;
        
        /// <summary>Truy cập embedder hiện tại</summary>
        public IEmbeddingExtractor Embedder => _embedder;
        
        /// <summary>Số samples hiện tại trong speech buffer (debug)</summary>
        public int SpeechBufferSampleCount => _speechBuffer.Count;

        // ═══════════════════════════════════════
        //  CONSTRUCTOR
        // ═══════════════════════════════════════

        public VoicePipeline(
            int sampleRate = 16000, 
            float verificationThreshold = 0.5f,
            float minSpeechDuration = 1.0f,
            float vadSpeechThreshold = 0.5f,
            int minSilenceDurationMs = 500,
            int minSpeechStartDurationMs = 250,
            int preSpeechBufferDurationMs = 500)
        {
            _sampleRate = sampleRate;
            _minSpeechDurationForVerification = minSpeechDuration;
            _maxSpeechBufferSamples = (int)(sampleRate * MAX_SPEECH_BUFFER_SECONDS);
            
            // Pre-speech buffer setup - lưu audio trước khi phát hiện speech để tránh mất đoạn đầu
            _preSpeechSamples = (int)(sampleRate * (preSpeechBufferDurationMs / 1000f));
            _preSpeechBuffer = new Queue<float>(_preSpeechSamples);

            // Khởi tạo VAD với các thông số cấu hình
            _vad = new VoiceActivityDetector(
                speechThreshold: vadSpeechThreshold,
                silenceThreshold: vadSpeechThreshold - 0.15f,
                minSpeechDurationMs: minSpeechStartDurationMs,
                minSilenceDurationMs: minSilenceDurationMs
            );
            _verifier = new SpeakerVerifier(verificationThreshold);
            
            _speechBuffer = new List<float>();
            
            // Subscribe to VAD events
            _vad.OnSpeechStart += HandleSpeechStart;
            _vad.OnSpeechEnd += HandleSpeechEnd;
            
            Debug.Log($"[Pipeline] VAD configured: minSilence={minSilenceDurationMs}ms, minSpeechStart={minSpeechStartDurationMs}ms, threshold={vadSpeechThreshold}, PreSpeechBuffer={preSpeechBufferDurationMs}ms ({_preSpeechSamples} samples)");
            Debug.Log($"[Pipeline] ✅ Async processing enabled | Auto-flush: max {MAX_SPEECH_BUFFER_SECONDS}s ({_maxSpeechBufferSamples} samples)");
        }

        // ═══════════════════════════════════════
        //  INITIALIZATION
        // ═══════════════════════════════════════

        /// <summary>
        /// Khởi tạo VAD model (Sherpa-ONNX)
        /// </summary>
        /// <param name="vadModelPath">Đường dẫn VAD model</param>
        /// <returns>True nếu khởi tạo thành công</returns>
        public bool InitializeVAD(string vadModelPath)
        {
            bool vadOk = _vad.Initialize(vadModelPath);
            Debug.Log($"[Pipeline] VAD initialized: {vadOk}");
            return vadOk;
        }

        /// <summary>
        /// Gán embedder (Sentis) cho pipeline
        /// </summary>
        /// <param name="embedder">Sentis embedder đã khởi tạo</param>
        public void SetEmbedder(IEmbeddingExtractor embedder)
        {
            if (embedder == null)
            {
                Debug.LogError("[Pipeline] Cannot set null embedder!");
                return;
            }
            
            // Dispose embedder cũ nếu có
            _embedder?.Dispose();
            
            _embedder = embedder;
            
            // Reset verifier khi đổi embedder vì embedding dimension có thể khác
            _verifier.ClearOwnerProfile();
            
            Debug.Log($"[Pipeline] Embedder set: Sentis (dim: {embedder.EmbeddingDimension}, initialized: {embedder.IsInitialized})");
        }

        // ═══════════════════════════════════════
        //  RECORDING CONTROL
        // ═══════════════════════════════════════

        /// <summary>
        /// Bắt đầu recording
        /// </summary>
        public void StartRecording()
        {
            _isRecording = true;
            _speechBuffer.Clear();
            _preSpeechBuffer.Clear();
            _vad.Reset();
            _verifier.ResetScoreHistory(); 
            Debug.Log("[Pipeline] Recording started");
        }

        /// <summary>
        /// Dừng recording
        /// </summary>
        public void StopRecording()
        {
            _isRecording = false;
            
            // Queue remaining buffer (non-blocking)
            if (_speechBuffer.Count > 0)
            {
                ProcessSpeechBuffer();
            }
            
            Debug.Log($"[Pipeline] Recording stopped (pending queue: {_pendingSpeechQueue.Count}, background busy: {_isBackgroundProcessing})");
        }

        // ═══════════════════════════════════════
        //  MAIN THREAD: Audio Processing + VAD
        // ═══════════════════════════════════════

        /// <summary>
        /// Xử lý một chunk audio từ microphone (chạy trên MAIN THREAD)
        /// Chỉ làm VAD detection + buffer management, KHÔNG chạy embedding
        /// </summary>
        /// <param name="samples">Audio samples (float, -1 to 1)</param>
        public void ProcessAudioChunk(float[] samples)
        {
            if (!_isRecording || samples == null || samples.Length == 0)
                return;

            // VAD detection (nhanh, ~1ms)
            bool isSpeech = _vad.IsSpeech(samples);

            if (isSpeech || _vad.IsSpeaking)
            {
                // Nếu vừa bắt đầu nói (buffer trống), chèn pre-speech buffer vào trước
                if (_speechBuffer.Count == 0 && _preSpeechBuffer.Count > 0)
                {
                    _speechBuffer.AddRange(_preSpeechBuffer);
                    _preSpeechBuffer.Clear();
                    Debug.Log($"[Pipeline] Prepended {_speechBuffer.Count} pre-speech samples");
                }

                // Buffer speech samples
                _speechBuffer.AddRange(samples);
                
                // ═══ AUTO-FLUSH: Tự động xử lý khi buffer vượt max duration ═══
                // Đảm bảo kết quả được tạo mỗi ~5 giây khi nói liên tục
                if (_speechBuffer.Count >= _maxSpeechBufferSamples)
                {
                    float bufferDuration = (float)_speechBuffer.Count / _sampleRate;
                    Debug.Log($"[Pipeline] 🔄 Auto-flush: speech buffer reached {bufferDuration:F1}s ({_speechBuffer.Count} samples), processing now...");
                    ProcessSpeechBuffer();
                }
            }
            else
            {
                // Không phải speech -> lưu vào ring buffer (để dành cho tương lai)
                foreach (float sample in samples)
                {
                    if (_preSpeechBuffer.Count >= _preSpeechSamples)
                        _preSpeechBuffer.Dequeue();
                    _preSpeechBuffer.Enqueue(sample);
                }

                if (_speechBuffer.Count > 0 && !_vad.IsSpeaking)
                {
                    ProcessSpeechBuffer();
                }
            }
        }

        // ═══════════════════════════════════════
        //  NON-BLOCKING: Queue Speech for Background Processing
        // ═══════════════════════════════════════

        /// <summary>
        /// Đẩy speech buffer vào queue — NON-BLOCKING (~0ms)
        /// Background thread sẽ xử lý embedding + verification
        /// </summary>
        private void ProcessSpeechBuffer()
        {
            if (_speechBuffer.Count == 0)
                return;

            _processBufferCallCount++;

            float[] samples = _speechBuffer.ToArray();
            _speechBuffer.Clear();

            float durationSec = (float)samples.Length / _sampleRate;
            Debug.Log($"[Pipeline] Queued speech buffer: {durationSec:F2}s ({samples.Length} samples) - call #{_processBufferCallCount}");

            // Đẩy vào queue — KHÔNG BLOCK main thread
            _pendingSpeechQueue.Enqueue(samples);
            
            // Thử khởi động background thread nếu chưa chạy
            TryStartBackgroundProcessing();
        }

        /// <summary>
        /// Khởi động background thread để xử lý speech queue
        /// Chỉ chạy 1 task tại 1 thời điểm để tránh race condition
        /// </summary>
        private void TryStartBackgroundProcessing()
        {
            // Đã có task đang chạy → đợi nó xong
            if (_isBackgroundProcessing)
                return;
            
            // Không có gì trong queue
            if (!_pendingSpeechQueue.TryDequeue(out var samples))
                return;

            _isBackgroundProcessing = true;
            
            // Capture references cho background thread (tránh closure trên 'this')
            var embedder = _embedder;
            var verifier = _verifier;
            var sampleRate = _sampleRate;
            var minDuration = _minSpeechDurationForVerification;
            var callCount = _processBufferCallCount;

            Task.Run(() =>
            {
                try
                {
                    ProcessOnBackground(samples, embedder, sampleRate, minDuration, callCount);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[Pipeline] ❌ Background processing error: {ex.Message}\n{ex.StackTrace}");
                    
                    // Vẫn tạo packet dù lỗi, để hệ thống không bị mất data
                    var fallbackPacket = AudioPacket.FromFloatSamples(samples, sampleRate);
                    fallbackPacket.Role = SpeakerRole.UNKNOWN;
                    _completedResults.Enqueue(new ProcessedResult 
                    { 
                        Packet = fallbackPacket, 
                        HasVerification = false,
                        ProcessingTimeMs = 0
                    });
                }
                finally
                {
                    _isBackgroundProcessing = false;
                }
            });
        }

        // ═══════════════════════════════════════
        //  BACKGROUND THREAD: Heavy Processing
        // ═══════════════════════════════════════

        /// <summary>
        /// Xử lý trên BACKGROUND THREAD:
        /// - Tạo AudioPacket
        /// - PrepareMelFeatures (Mel FFT) ← phần nặng ~30-60ms, thread-safe
        /// 
        /// KHÔNG gọi Sentis inference ở đây! (cần main thread)
        /// </summary>
        private void ProcessOnBackground(
            float[] speechSamples, 
            IEmbeddingExtractor embedder, 
            int sampleRate, 
            float minDuration,
            int callCount)
        {
            var sw = Stopwatch.StartNew();
            
            float durationSec = (float)speechSamples.Length / sampleRate;
            
            // Tạo audio packet (thread-safe)
            var packet = AudioPacket.FromFloatSamples(speechSamples, sampleRate);
            
            MelFeaturesData melData = null;

            // Chỉ tính Mel features nếu đủ điều kiện verify
            if (durationSec >= minDuration && embedder != null)
            {
                // ═══ PHẦN NẶNG (thread-safe): Mel Filterbank + FFT ═══
                melData = embedder.PrepareMelFeatures(speechSamples);
                
                if (melData == null)
                {
                    Debug.LogWarning("[Pipeline] PrepareMelFeatures returned null on background thread");
                }
            }

            sw.Stop();
            
            Debug.Log($"[⏱ ASYNC] Background mel prep done: {sw.Elapsed.TotalMilliseconds:F1}ms - call #{callCount}");
            
            // Đẩy mel data vào queue — main thread sẽ chạy inference + verify
            _pendingInference.Enqueue(new PendingInferenceItem
            {
                Packet = packet,
                MelData = melData,
                BackgroundProcessingMs = (float)sw.Elapsed.TotalMilliseconds,
                DurationSec = durationSec,
                CallCount = callCount
            });
        }

        // ═══════════════════════════════════════
        //  MAIN THREAD: Update (gọi mỗi frame)
        //  ZERO BLOCKING — mỗi frame chỉ mất ~0-2ms
        // ═══════════════════════════════════════

        /// <summary>
        /// GỌI MỖI FRAME từ VoiceAIManager.
        /// Polling pattern: Start inference → poll → complete → fire events.
        /// Main thread KHÔNG BAO GIỜ bị block quá 2-3ms.
        /// </summary>
        public void Update()
        {
            // ═══ BƯỚC 1: Poll async inference đang chạy ═══
            if (_currentInferenceItem.HasValue && _embedder != null)
            {
                if (_embedder.IsInferenceReady())
                {
                    // Inference xong! Lấy kết quả (~1-2ms)
                    CompleteCurrentInference();
                }
                else
                {
                    _pollFrameCount++;
                    // Chưa xong → đợi frame tiếp theo (~0ms, không block)
                }
            }
            
            // ═══ BƯỚC 2: Khởi động inference mới nếu có item chờ ═══
            // Chỉ start inference mới khi KHÔNG có inference nào đang chạy
            if (!_currentInferenceItem.HasValue && _pendingInference.TryDequeue(out var item))
            {
                StartAsyncInference(item);
            }
            
            // ═══ BƯỚC 3: Xử lý kết quả đã hoàn thành → fire events ═══
            while (_completedResults.TryDequeue(out var result))
            {
                try
                {
                    if (result.HasVerification)
                    {
                        OnSpeakerIdentified?.Invoke(result.Role, result.Score);
                    }
                    OnAudioPacketReady?.Invoke(result.Packet);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[Pipeline] ❌ Exception in event handler: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
                }
            }
            
            // ═══ BƯỚC 4: Khởi động background task tiếp theo ═══
            if (!_isBackgroundProcessing && _pendingSpeechQueue.Count > 0)
            {
                TryStartBackgroundProcessing();
            }
        }

        // ═══════════════════════════════════════
        //  ASYNC INFERENCE (NON-BLOCKING)
        // ═══════════════════════════════════════

        /// <summary>
        /// Bắt đầu async inference — CHỈ schedule + request (~1ms), KHÔNG chờ kết quả
        /// </summary>
        private void StartAsyncInference(PendingInferenceItem item)
        {
            var packet = item.Packet;
            
            // Trường hợp không cần inference
            if (item.MelData == null || !_verifier.HasOwnerProfile || _embedder == null)
            {
                // Xử lý ngay, không cần inference
                var result = new ProcessedResult
                {
                    Packet = packet,
                    HasVerification = false,
                    ProcessingTimeMs = item.BackgroundProcessingMs
                };
                
                if (!_verifier.HasOwnerProfile)
                    packet.Role = SpeakerRole.STRANGER;
                else if (_embedder == null)
                    packet.Role = SpeakerRole.UNKNOWN;
                else if (item.MelData == null && item.DurationSec >= _minSpeechDurationForVerification)
                    packet.Role = SpeakerRole.UNKNOWN; // Mel prep failed
                else
                    packet.Role = SpeakerRole.UNKNOWN; // Too short
                    
                _completedResults.Enqueue(result);
                return;
            }
            
            // Bắt đầu async inference (~1ms)
            bool started = _embedder.StartInferenceAsync(item.MelData);
            
            if (started)
            {
                _currentInferenceItem = item;
                _inferenceStartSw = Stopwatch.StartNew();
                _pollFrameCount = 0;
                Debug.Log($"[⏱ PIPELINE] Async inference STARTED for call #{item.CallCount} (mel bg={item.BackgroundProcessingMs:F1}ms)");
            }
            else
            {
                // Start thất bại → fallback
                Debug.LogWarning($"[Pipeline] StartInferenceAsync failed, marking as UNKNOWN");
                packet.Role = SpeakerRole.UNKNOWN;
                _completedResults.Enqueue(new ProcessedResult
                {
                    Packet = packet,
                    HasVerification = false,
                    ProcessingTimeMs = item.BackgroundProcessingMs
                });
            }
        }

        /// <summary>
        /// Hoàn tất inference khi IsInferenceReady() == true (~1-2ms)
        /// Lấy embedding, verify, enqueue kết quả.
        /// </summary>
        private void CompleteCurrentInference()
        {
            if (!_currentInferenceItem.HasValue) return;
            
            var item = _currentInferenceItem.Value;
            var packet = item.Packet;
            var completeSw = Stopwatch.StartNew();
            
            var result = new ProcessedResult
            {
                Packet = packet,
                HasVerification = false
            };

            // Lấy embedding (gần instant vì data đã sẵn sàng)
            float[] embedding = _embedder.CompleteInference();
            
            if (embedding != null)
            {
                var vResult = _verifier.Verify(embedding);
                packet.Role = vResult.Role;
                packet.VerificationScore = vResult.Score;
                result.Role = vResult.Role;
                result.Score = vResult.Score;
                result.HasVerification = true;
            }
            else
            {
                packet.Role = SpeakerRole.UNKNOWN;
                Debug.LogWarning("[Pipeline] CompleteInference returned null");
            }

            completeSw.Stop();
            _inferenceStartSw.Stop();
            
            float completeMs = (float)completeSw.Elapsed.TotalMilliseconds;
            float totalWallMs = (float)_inferenceStartSw.Elapsed.TotalMilliseconds;
            result.ProcessingTimeMs = item.BackgroundProcessingMs + totalWallMs;
            
            Debug.Log($"[⏱ PIPELINE] Mel(bg)={item.BackgroundProcessingMs:F1}ms + Inference(async, {_pollFrameCount} frames)={totalWallMs:F1}ms + Complete={completeMs:F1}ms | role={packet.Role}, score={packet.VerificationScore:F3} - call #{item.CallCount}");
            
            // Reset state
            _currentInferenceItem = null;
            _inferenceStartSw = null;
            _pollFrameCount = 0;
            
            _completedResults.Enqueue(result);
        }

        // ═══════════════════════════════════════
        //  ENROLLMENT (vẫn chạy trên main thread — hiếm khi gọi)
        // ═══════════════════════════════════════

        /// <summary>
        /// Đăng ký giọng chủ nhân từ audio samples
        /// </summary>
        /// <param name="samples">Audio samples (nên từ 2-5 giây)</param>
        /// <param name="addToExisting">True để thêm vào samples hiện có, False để thay thế</param>
        /// <returns>True nếu đăng ký thành công</returns>
        public bool EnrollOwner(float[] samples, bool addToExisting = false)
        {
            if (samples == null || samples.Length < _sampleRate)
            {
                Debug.LogError("[Pipeline] Enrollment sample too short (min 1 second)");
                return false;
            }

            if (_embedder == null)
            {
                Debug.LogError("[Pipeline] Embedder chưa được gán! Hãy khởi tạo Sentis model trước.");
                return false;
            }

            // Filter speech only
            float[] speechSamples = _vad.FilterSpeechOnly(samples);
            
            if (speechSamples.Length < _sampleRate)
            {
                Debug.LogError("[Pipeline] Not enough speech in enrollment sample");
                return false;
            }

            // Extract embedding (enrollment chạy trên main thread — chỉ gọi 1 lần khi đăng ký)
            float[] embedding = _embedder.ExtractEmbedding(speechSamples);
            
            if (embedding == null)
            {
                Debug.LogError("[Pipeline] Failed to extract embedding for enrollment");
                return false;
            }

            // Register with verifier
            if (addToExisting)
            {
                _verifier.AddOwnerSample(embedding);
                Debug.Log($"[Pipeline] Owner sample added (total: {_verifier.EnrollmentSampleCount})");
            }
            else
            {
                _verifier.RegisterOwner(embedding, replaceExisting: true);
                Debug.Log("[Pipeline] Owner enrolled successfully");
            }
            
            return true;
        }

        // ═══════════════════════════════════════
        //  VAD EVENT HANDLERS
        // ═══════════════════════════════════════

        private void HandleSpeechStart()
        {
            OnSpeechStateChanged?.Invoke(true);
        }

        private void HandleSpeechEnd()
        {
            OnSpeechStateChanged?.Invoke(false);
            
            // Queue accumulated speech for background processing
            if (_speechBuffer.Count > 0)
            {
                ProcessSpeechBuffer();
            }
        }

        // ═══════════════════════════════════════
        //  CLEANUP
        // ═══════════════════════════════════════

        public void Dispose()
        {
            _vad.OnSpeechStart -= HandleSpeechStart;
            _vad.OnSpeechEnd -= HandleSpeechEnd;
            
            _vad?.Dispose();
            _embedder?.Dispose();
        }
    }
}

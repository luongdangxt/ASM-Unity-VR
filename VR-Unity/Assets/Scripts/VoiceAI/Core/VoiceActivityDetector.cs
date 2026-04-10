using System;
using System.Collections.Generic;
using UnityEngine;

namespace VoiceAI
{
    /// <summary>
    /// Voice Activity Detection (VAD) sử dụng Silero VAD model
    /// Phát hiện các đoạn có giọng nói và cắt bỏ khoảng lặng
    /// 
    /// Model: Silero VAD (silero_vad.onnx)
    /// Input: Audio samples 16kHz mono
    /// Output: Probability of speech [0-1]
    /// </summary>
    public class VoiceActivityDetector : IDisposable
    {
        private const int SAMPLE_RATE = 16000;
        private const int WINDOW_SIZE_SAMPLES = 512; // 32ms at 16kHz
        
        private readonly float _speechThreshold;
        private readonly float _silenceThreshold;
        private readonly int _minSpeechDurationMs;
        private readonly int _minSilenceDurationMs;
        
        private bool _isInitialized;
        private bool _isSpeaking;
        private int _speechSamplesCount;
        private int _silenceSamplesCount;
        
        private SherpaOnnx.VoiceActivityDetector _vadModel;
        
        /// <summary>Sự kiện khi bắt đầu phát hiện giọng nói</summary>
        public event Action OnSpeechStart;
        
        /// <summary>Sự kiện khi kết thúc giọng nói (bắt đầu im lặng)</summary>
        public event Action OnSpeechEnd;
        
        /// <summary>True nếu đang trong trạng thái có giọng nói</summary>
        public bool IsSpeaking => _isSpeaking;
        
        /// <summary>True nếu VAD đã được khởi tạo với model</summary>
        public bool IsInitialized => _isInitialized;

        /// <summary>
        /// Khởi tạo VAD với các thông số cấu hình
        /// </summary>
        /// <param name="speechThreshold">Ngưỡng để coi là có speech (0-1, mặc định 0.5)</param>
        /// <param name="silenceThreshold">Ngưỡng để coi là silence (0-1, mặc định 0.35)</param>
        /// <param name="minSpeechDurationMs">Thời gian speech tối thiểu để trigger (ms)</param>
        /// <param name="minSilenceDurationMs">Thời gian silence tối thiểu để kết thúc (ms)</param>
        public VoiceActivityDetector(
            float speechThreshold = 0.5f,
            float silenceThreshold = 0.35f,
            int minSpeechDurationMs = 250,
            int minSilenceDurationMs = 300)
        {
            _speechThreshold = speechThreshold;
            _silenceThreshold = silenceThreshold;
            _minSpeechDurationMs = minSpeechDurationMs;
            _minSilenceDurationMs = minSilenceDurationMs;
            
            Reset();
        }

        /// <summary>
        /// Khởi tạo VAD model từ file ONNX
        /// </summary>
        /// <param name="modelPath">Đường dẫn tới silero_vad.onnx hoặc ten-vad.onnx</param>
        public bool Initialize(string modelPath)
        {
            try
            {
                if (!System.IO.File.Exists(modelPath))
                {
                    Debug.LogError($"[VAD] Model file not found: {modelPath}");
                    return false;
                }

                // Initialize Sherpa-Onnx VAD model với VadModelConfig
                try
                {
                    var vadModelConfig = new SherpaOnnx.VadModelConfig();
                    
                    // Detect model type by filename
                    bool isSileroVad = modelPath.ToLower().Contains("silero");
                    
                    if (isSileroVad)
                    {
                        vadModelConfig.SileroVad.Model = modelPath;
                        vadModelConfig.SileroVad.Threshold = _speechThreshold;
                        vadModelConfig.SileroVad.MinSilenceDuration = _minSilenceDurationMs / 1000f;
                        vadModelConfig.SileroVad.MinSpeechDuration = _minSpeechDurationMs / 1000f;
                        vadModelConfig.SileroVad.WindowSize = WINDOW_SIZE_SAMPLES;
                    }
                    else
                    {
                        // Assume Ten-VAD
                        vadModelConfig.TenVad.Model = modelPath;
                        vadModelConfig.TenVad.Threshold = _speechThreshold;
                        vadModelConfig.TenVad.MinSilenceDuration = _minSilenceDurationMs / 1000f;
                        vadModelConfig.TenVad.MinSpeechDuration = _minSpeechDurationMs / 1000f;
                        vadModelConfig.TenVad.WindowSize = 256; // Ten-VAD uses 256
                    }
                    
                    vadModelConfig.SampleRate = SAMPLE_RATE;
                    vadModelConfig.NumThreads = 1;
                    vadModelConfig.Provider = "cpu";
                    vadModelConfig.Debug = 0;
                    
                    _vadModel = new SherpaOnnx.VoiceActivityDetector(vadModelConfig, 60);
                    Debug.Log($"[VAD] Model loaded from: {modelPath}");
                    _isInitialized = true;
                    return true;
                }
                catch (DllNotFoundException)
                {
                    Debug.LogWarning("[VAD] sherpa-onnx.dll not found! Using fallback energy-based VAD.");
                    _isInitialized = false;
                    return false;
                }
                catch (EntryPointNotFoundException ex)
                {
                    Debug.LogWarning($"[VAD] DLL function not found: {ex.Message}. Using fallback energy-based VAD.");
                    _isInitialized = false;
                    return false;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[VAD] Failed to initialize ({ex.GetType().Name}): {ex.Message}. Using fallback energy-based VAD.");
                _isInitialized = false;
                return false;
            }
        }

        /// <summary>
        /// Xử lý một chunk audio và trả về xác suất có speech
        /// </summary>
        /// <param name="samples">Audio samples (16kHz, mono, float [-1,1])</param>
        /// <returns>Speech probability [0-1]</returns>
        public float ProcessChunk(float[] samples)
        {
            if (samples == null || samples.Length == 0)
                return 0f;

            float probability = 0f;
            
            if (_isInitialized && _vadModel != null)
            {
                try
                {
                    _vadModel.AcceptWaveform(samples);
                    probability = _vadModel.IsSpeechDetected() ? 1.0f : 0.0f;
                    // Sherpa VAD trả về bool, ta map sang 1.0 (speech) hoặc 0.0 (silence)
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[VAD] Error during processing: {ex.Message}. Switch to fallback.");
                    _isInitialized = false; // Disable to use fallback next time
                    probability = FallbackVAD(samples);
                }
            }
            else
            {
                // Fallback: Simple energy-based VAD
                probability = FallbackVAD(samples);
            }

            // Update state machine
            UpdateSpeechState(probability, samples.Length);

            return probability;
        }

        /// <summary>
        /// Kiểm tra một chunk có phải là speech hay không
        /// </summary>
        public bool IsSpeech(float[] samples)
        {
            float probability = ProcessChunk(samples);
            return probability >= _speechThreshold;
        }

        /// <summary>
        /// Lọc và chỉ giữ lại các phần có speech từ audio stream
        /// </summary>
        /// <param name="samples">Audio samples đầu vào</param>
        /// <returns>Chỉ các samples có speech</returns>
        public float[] FilterSpeechOnly(float[] samples)
        {
            if (samples == null || samples.Length == 0)
                return Array.Empty<float>();

            List<float> speechSamples = new List<float>();
            
            // Process in windows
            for (int i = 0; i < samples.Length; i += WINDOW_SIZE_SAMPLES)
            {
                int windowEnd = Math.Min(i + WINDOW_SIZE_SAMPLES, samples.Length);
                int windowLength = windowEnd - i;
                
                float[] window = new float[windowLength];
                Array.Copy(samples, i, window, 0, windowLength);
                
                if (IsSpeech(window))
                {
                    speechSamples.AddRange(window);
                }
            }

            return speechSamples.ToArray();
        }

        /// <summary>
        /// Reset trạng thái VAD
        /// </summary>
        public void Reset()
        {
            _isSpeaking = false;
            _speechSamplesCount = 0;
            _silenceSamplesCount = 0;
        }

        private void UpdateSpeechState(float probability, int sampleCount)
        {
            int minSpeechSamples = (SAMPLE_RATE * _minSpeechDurationMs) / 1000;
            
            // Khi Sherpa VAD model active: nó đã xử lý MinSilenceDuration bên trong rồi
            // (IsSpeechDetected() chỉ flip sang false SAU KHI đã im lặng đủ thời gian)
            // → State machine bên ngoài KHÔNG cần đếm thêm, chuyển trạng thái ngay
            // Khi dùng fallback energy-based VAD: cần đếm silence bên ngoài vì fallback không có logic timing
            int minSilenceSamples = _isInitialized ? 0 : (SAMPLE_RATE * _minSilenceDurationMs) / 1000;

            if (probability >= _speechThreshold)
            {
                _speechSamplesCount += sampleCount;
                _silenceSamplesCount = 0;

                if (!_isSpeaking && _speechSamplesCount >= minSpeechSamples)
                {
                    _isSpeaking = true;
                    OnSpeechStart?.Invoke();
                    Debug.Log("[VAD] Speech started");
                }
            }
            else if (probability < _silenceThreshold)
            {
                _silenceSamplesCount += sampleCount;
                _speechSamplesCount = 0;

                if (_isSpeaking && _silenceSamplesCount >= minSilenceSamples)
                {
                    _isSpeaking = false;
                    OnSpeechEnd?.Invoke();
                    Debug.Log("[VAD] Speech ended");
                }
            }
        }

        /// <summary>
        /// Fallback VAD đơn giản dựa trên energy (RMS)
        /// Dùng khi chưa load được Sherpa-Onnx model
        /// </summary>
        private float FallbackVAD(float[] samples)
        {
            if (samples.Length == 0) return 0f;

            // Calculate RMS energy
            float sumSquares = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                sumSquares += samples[i] * samples[i];
            }
            float rms = Mathf.Sqrt(sumSquares / samples.Length);

            // Map RMS to probability (tune these values)
            // Typical speech RMS: 0.02 - 0.3
            // Silence RMS: < 0.01
            float probability = Mathf.Clamp01(rms / 0.1f);
            
            return probability;
        }

        public void Dispose()
        {
            _vadModel?.Dispose();
            _isInitialized = false;
        }
    }
}

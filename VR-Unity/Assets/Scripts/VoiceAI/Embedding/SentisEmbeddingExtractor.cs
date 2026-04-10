using System;
using UnityEngine;


namespace VoiceAI
{
    /// <summary>
    /// Trích xuất speaker embedding (voice vector) sử dụng Unity Sentis
    /// 
    /// Model: VoxCeleb ResNet34 (voxceleb_resnet34_LM.onnx) từ SpeechBrain
    /// Input: Mel Filterbank features shape (batch, num_frames, 80)
    /// Output: Embedding vector 
    /// 
    /// Pipeline: Raw Audio → Mel Filterbank (80 bins) → Model → Embedding
    /// </summary>
    public class SentisEmbeddingExtractor : IEmbeddingExtractor
    {
        private const int SAMPLE_RATE = 16000;
        private const int MIN_SAMPLES = SAMPLE_RATE * 1;  // Minimum 1 second
        private const int MAX_SAMPLES = SAMPLE_RATE * 10; // Maximum 10 seconds
        
        // Mel Filterbank parameters (SpeechBrain defaults)
        private const int N_FFT = 400;           // FFT window size (25ms @ 16kHz)
        private const int HOP_LENGTH = 160;       // Hop length (10ms @ 16kHz)
        private const int N_MELS = 80;            // Số Mel filterbank bins
        private const float F_MIN = 0f;           // Tần số tối thiểu
        private const float F_MAX = 8000f;        // Tần số tối đa (Nyquist = SR/2)
        private const float PREEMPHASIS = 0.97f;  // Pre-emphasis coefficient
        private const float LOG_OFFSET = 1e-6f;   // Offset để tránh log(0)
        
        private Unity.InferenceEngine.Model _runtimeModel;
        private Unity.InferenceEngine.Worker _worker;
        private bool _isInitialized;
        private int _embeddingDimension;

        // Giá trị cố định cho VoxCeleb model
        private const int EXPECTED_INPUT_LENGTH = 48000; // 3 giây @ 16kHz
        private const int FFT_SIZE = 512; // Next power of 2 >= N_FFT, cho Cooley-Tukey FFT
        
        // Pre-computed Mel filterbank matrix
        private float[,] _melFilterbank;
        
        // Reusable FFT buffers (tránh GC allocation mỗi frame)
        private float[] _fftReal;
        private float[] _fftImag;
        
        // ═══ ASYNC INFERENCE STATE ═══
        // Lưu trạng thái giữa các frame khi dùng polling pattern
        private Unity.InferenceEngine.Tensor<float> _asyncInputTensor;
        private Unity.InferenceEngine.Tensor<float> _asyncOutputTensor;
        private MelFeaturesData _asyncMelData; // Giữ reference để fallback
        private bool _isInferenceRunning;
        private System.Diagnostics.Stopwatch _asyncStopwatch;
        
        /// <summary>True nếu model đã được load</summary>
        public bool IsInitialized => _isInitialized;
        
        /// <summary>Số chiều của embedding vector</summary>
        public int EmbeddingDimension => _embeddingDimension;
        
        /// <summary>True nếu đang có async inference chạy</summary>
        public bool IsInferenceRunning => _isInferenceRunning;

        public SentisEmbeddingExtractor()
        {
            _embeddingDimension = 256; // VoxCeleb ResNet34 thường output 256 dims
            _melFilterbank = CreateMelFilterbank(FFT_SIZE, SAMPLE_RATE, N_MELS, F_MIN, F_MAX);
            _fftReal = new float[FFT_SIZE];
            _fftImag = new float[FFT_SIZE];
        }

        /// <summary>
        /// Khởi tạo model từ file ONNX sử dụng Unity Sentis
        /// </summary>
        /// <param name="modelAsset">Model asset (.onnx hoặc .sentis)</param>
        /// <param name="backendType">Backend type (GPU, CPU, etc.)</param>
        public bool Initialize(Unity.InferenceEngine.ModelAsset modelAsset, Unity.InferenceEngine.BackendType backendType = Unity.InferenceEngine.BackendType.CPU)
        {
            try
            {
                if (modelAsset == null)
                {
                    Debug.LogError("[SentisEmbed] Model asset is null!");
                    return false;
                }

                // Load model với Sentis
                _runtimeModel = Unity.InferenceEngine.ModelLoader.Load(modelAsset);
                
                if (_runtimeModel == null)
                {
                    Debug.LogError("[SentisEmbed] Failed to load model!");
                    return false;
                }

                // Tạo worker để thực hiện inference
                _worker = new Unity.InferenceEngine.Worker(_runtimeModel, backendType);

                if (_worker == null)
                {
                    Debug.LogError("[SentisEmbed] Failed to create worker!");
                    return false;
                }

                // Log thông tin model
                Debug.Log($"[SentisEmbed] Model loaded successfully!");
                Debug.Log($"[SentisEmbed] Model inputs: {_runtimeModel.inputs.Count}");
                Debug.Log($"[SentisEmbed] Model outputs: {_runtimeModel.outputs.Count}");
                
                if (_runtimeModel.inputs.Count > 0)
                {
                    var input = _runtimeModel.inputs[0];
                    Debug.Log($"[SentisEmbed] Input name: {input.name}, shape: {input.shape}");
                }
                
                if (_runtimeModel.outputs.Count > 0)
                {
                    var output = _runtimeModel.outputs[0];
                    Debug.Log($"[SentisEmbed] Output name: {output.name}");
                }
                
                Debug.Log($"[SentisEmbed] Mel Filterbank: {N_MELS} bins, FFT={N_FFT}, Hop={HOP_LENGTH}");

                _isInitialized = true;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SentisEmbed] Failed to initialize: {ex.Message}\n{ex.StackTrace}");
                _isInitialized = false;
                return false;
            }
        }

        /// <summary>
        /// Trích xuất embedding vector từ audio samples
        /// </summary>
        /// <param name="samples">Audio samples (16kHz, mono, 1-10 giây)</param>
        /// <returns>Embedding vector hoặc null nếu lỗi</returns>
        /// <summary>
        /// Trích xuất embedding đầy đủ (PHẢI GỌI TRÊN MAIN THREAD)
        /// Dùng cho enrollment flow
        /// </summary>
        public float[] ExtractEmbedding(float[] samples)
        {
            // Bước 1: Prepare mel features (thread-safe)
            var melData = PrepareMelFeatures(samples);
            if (melData == null)
                return null;
            
            // Bước 2: Run inference (MAIN THREAD ONLY)
            return RunInference(melData);
        }

        /// <summary>
        /// Phase 1: Tiền xử lý audio → Mel features (THREAD-SAFE)
        /// Chạy được trên background thread - chỉ dùng C# thuần, KHÔNG gọi Unity API
        /// Đây là phần nặng nhất (~30-60ms tính Mel filterbank + FFT)
        /// </summary>
        public MelFeaturesData PrepareMelFeatures(float[] samples)
        {
            if (samples == null || samples.Length < MIN_SAMPLES)
            {
                Debug.LogWarning($"[SentisEmbed] Audio too short: {samples?.Length ?? 0} samples (min: {MIN_SAMPLES})");
                return null;
            }

            if (!_isInitialized || _worker == null)
            {
                Debug.LogWarning("[SentisEmbed] Model not initialized!");
                return null;
            }

            try
            {
                var sw = new System.Diagnostics.Stopwatch();
                
                // Bước 1: Chuẩn bị audio (pad/truncate + normalize) — thread-safe
                sw.Restart();
                float[] processedSamples = PreprocessAudio(samples);
                float preprocessMs = (float)sw.Elapsed.TotalMilliseconds;
                
                // Bước 2: Tính Mel Filterbank features — thread-safe (C# thuần)
                sw.Restart();
                float[,] melFeatures = ComputeMelFilterbankFeatures(processedSamples);
                float melMs = (float)sw.Elapsed.TotalMilliseconds;
                
                int numFrames = melFeatures.GetLength(0);
                int numMels = melFeatures.GetLength(1); // = 80
                
                // Bước 3: Flatten 2D mel features → 1D array — thread-safe
                sw.Restart();
                float[] flatFeatures = new float[numFrames * numMels];
                for (int i = 0; i < numFrames; i++)
                {
                    for (int j = 0; j < numMels; j++)
                    {
                        flatFeatures[i * numMels + j] = melFeatures[i, j];
                    }
                }
                float tensorPrepMs = (float)sw.Elapsed.TotalMilliseconds;
                
                float totalMs = preprocessMs + melMs + tensorPrepMs;
                Debug.Log($"[⏱ MEL PREP] Preprocess={preprocessMs:F1}ms | Mel={melMs:F1}ms | Flatten={tensorPrepMs:F1}ms | TOTAL={totalMs:F1}ms (thread-safe)");
                
                return new MelFeaturesData
                {
                    FlatFeatures = flatFeatures,
                    NumFrames = numFrames,
                    NumMels = numMels,
                    OriginalSamples = samples
                };
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SentisEmbed] Error preparing mel features: {ex.Message}\n{ex.StackTrace}");
                return null;
            }
        }

        // ═══════════════════════════════════════════════════════════════
        //  ASYNC INFERENCE — NON-BLOCKING (Polling Pattern)
        //  Dựa trên official Sentis sample: PollingReadback.cs
        //
        //  Flow: StartInferenceAsync (~1ms)
        //        → poll IsInferenceReady() mỗi frame (~0ms)
        //        → CompleteInference() khi xong (~1-2ms)
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// Phase 2a: Bắt đầu inference KHÔNG BLOCKING (MAIN THREAD ONLY)
        /// Gọi Schedule() + ReadbackRequest() rồi return ngay (~1ms).
        /// Computation chạy song song trên Burst job worker threads.
        /// </summary>
        public bool StartInferenceAsync(MelFeaturesData melData)
        {
            if (melData == null)
            {
                Debug.LogError("[SentisEmbed] MelFeaturesData is null!");
                return false;
            }

            if (_isInferenceRunning)
            {
                Debug.LogWarning("[SentisEmbed] Inference already running! Skipping.");
                return false;
            }

            if (!_isInitialized || _worker == null)
            {
                Debug.LogWarning("[SentisEmbed] Model not initialized!");
                return false;
            }

            try
            {
                _asyncStopwatch = System.Diagnostics.Stopwatch.StartNew();
                _asyncMelData = melData;
                
                Unity.InferenceEngine.TensorShape inputShape = new Unity.InferenceEngine.TensorShape(
                    1, melData.NumFrames, melData.NumMels);
                
                // Tạo input tensor (KHÔNG dùng using — cần giữ sống qua nhiều frame)
                _asyncInputTensor = new Unity.InferenceEngine.Tensor<float>(inputShape, melData.FlatFeatures);
                
                // Schedule inference → dispatch Burst jobs lên worker threads (~1ms)
                _worker.Schedule(_asyncInputTensor);
                
                // Lấy reference output tensor
                _asyncOutputTensor = _worker.PeekOutput() as Unity.InferenceEngine.Tensor<float>;
                
                if (_asyncOutputTensor == null)
                {
                    Debug.LogError("[SentisEmbed] Output tensor is null after Schedule!");
                    CleanupAsyncState();
                    return false;
                }
                
                // Yêu cầu readback — NON-BLOCKING, chỉ đánh dấu "khi xong thì sẵn sàng"
                _asyncOutputTensor.ReadbackRequest();
                
                _isInferenceRunning = true;
                
                float startMs = (float)_asyncStopwatch.Elapsed.TotalMilliseconds;
                Debug.Log($"[⏱ SENTIS ASYNC] StartInferenceAsync done in {startMs:F1}ms (non-blocking, jobs dispatched)");
                
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SentisEmbed] Error starting async inference: {ex.Message}\n{ex.StackTrace}");
                CleanupAsyncState();
                return false;
            }
        }

        /// <summary>
        /// Phase 2b: Kiểm tra inference đã xong chưa (MAIN THREAD, ~0ms)
        /// Gọi mỗi frame trong Update().
        /// Bên trong check fence.IsCompleted — KHÔNG block, chỉ kiểm tra boolean.
        /// </summary>
        public bool IsInferenceReady()
        {
            if (!_isInferenceRunning || _asyncOutputTensor == null)
                return false;
            
            return _asyncOutputTensor.IsReadbackRequestDone();
        }

        /// <summary>
        /// Phase 2c: Lấy embedding khi inference xong (MAIN THREAD, ~1-2ms)
        /// CHỈ gọi sau khi IsInferenceReady() return true.
        /// Lúc này ReadbackAndClone() gần như instant vì data đã sẵn sàng — chỉ copy.
        /// </summary>
        public float[] CompleteInference()
        {
            if (!_isInferenceRunning || _asyncOutputTensor == null)
            {
                Debug.LogError("[SentisEmbed] CompleteInference called but no inference running!");
                return null;
            }

            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                
                // ReadbackAndClone lúc này gần INSTANT vì jobs đã complete
                // (IsReadbackRequestDone đã return true → fence.IsCompleted == true)
                using (var cpuTensor = _asyncOutputTensor.ReadbackAndClone())
                {
                    _embeddingDimension = cpuTensor.shape.length;
                    float[] embedding = cpuTensor.DownloadToArray();
                    
                    sw.Stop();
                    float totalAsyncMs = (float)_asyncStopwatch.Elapsed.TotalMilliseconds;
                    
                    Debug.Log($"[⏱ SENTIS ASYNC] CompleteInference: readback={sw.Elapsed.TotalMilliseconds:F1}ms | total async wall time={totalAsyncMs:F1}ms");
                    
                    // Cleanup async state
                    CleanupAsyncState();
                    
                    return NormalizeEmbedding(embedding);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SentisEmbed] Error completing inference: {ex.Message}\n{ex.StackTrace}");
                var fallbackSamples = _asyncMelData?.OriginalSamples;
                CleanupAsyncState();
                return fallbackSamples != null ? FallbackEmbedding(fallbackSamples) : null;
            }
        }

        /// <summary>
        /// Dọn dẹp async state sau khi inference hoàn tất hoặc lỗi
        /// </summary>
        private void CleanupAsyncState()
        {
            _asyncInputTensor?.Dispose();
            _asyncInputTensor = null;
            // Output tensor thuộc worker — KHÔNG dispose (xem Sentis docs)
            _asyncOutputTensor = null;
            _asyncMelData = null;
            _isInferenceRunning = false;
            _asyncStopwatch = null;
        }

        // ═══════════════════════════════════════════════════════════════
        //  SYNC INFERENCE — BLOCKING (chỉ dùng cho enrollment)
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// [SYNC/BLOCKING] Chạy Sentis inference đồng bộ (MAIN THREAD ONLY)
        /// Chỉ dùng cho enrollment flow — chấp nhận block vì hiếm khi gọi.
        /// </summary>
        public float[] RunInference(MelFeaturesData melData)
        {
            if (melData == null)
            {
                Debug.LogError("[SentisEmbed] MelFeaturesData is null!");
                return null;
            }

            if (!_isInitialized || _worker == null)
            {
                Debug.LogWarning("[SentisEmbed] Model not initialized!");
                return melData.OriginalSamples != null ? FallbackEmbedding(melData.OriginalSamples) : null;
            }

            try
            {
                var sw = new System.Diagnostics.Stopwatch();
                
                Unity.InferenceEngine.TensorShape inputShape = new Unity.InferenceEngine.TensorShape(
                    1, melData.NumFrames, melData.NumMels);
                
                using (var inputTensor = new Unity.InferenceEngine.Tensor<float>(inputShape, melData.FlatFeatures))
                {
                    sw.Restart();
                    _worker.Schedule(inputTensor);
                    float scheduleMs = (float)sw.Elapsed.TotalMilliseconds;
                    
                    var outputTensor = _worker.PeekOutput() as Unity.InferenceEngine.Tensor<float>;
                    
                    if (outputTensor == null)
                    {
                        Debug.LogError("[SentisEmbed] Output tensor is null!");
                        return melData.OriginalSamples != null ? FallbackEmbedding(melData.OriginalSamples) : null;
                    }

                    sw.Restart();
                    using (var cpuTensor = outputTensor.ReadbackAndClone())
                    {
                        _embeddingDimension = cpuTensor.shape.length;
                        float[] embedding = cpuTensor.DownloadToArray();
                        float downloadMs = (float)sw.Elapsed.TotalMilliseconds;
                        
                        Debug.Log($"[⏱ SENTIS SYNC] Schedule={scheduleMs:F1}ms | Download={downloadMs:F1}ms | TOTAL={scheduleMs + downloadMs:F1}ms (blocking, enrollment only)");
                        
                        return NormalizeEmbedding(embedding);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SentisEmbed] Error during sync inference: {ex.Message}\n{ex.StackTrace}");
                return melData.OriginalSamples != null ? FallbackEmbedding(melData.OriginalSamples) : null;
            }
        }

        #region Audio Preprocessing

        /// <summary>
        /// Tiền xử lý audio để phù hợp với input của model
        /// </summary>
        private float[] PreprocessAudio(float[] samples)
        {
            // Truncate hoặc pad audio về độ dài chuẩn
            float[] processed = new float[EXPECTED_INPUT_LENGTH];
            
            if (samples.Length >= EXPECTED_INPUT_LENGTH)
            {
                // Truncate nếu quá dài
                Array.Copy(samples, processed, EXPECTED_INPUT_LENGTH);
            }
            else
            {
                // Pad với zeros nếu quá ngắn
                Array.Copy(samples, processed, samples.Length);
            }

            // Normalize audio [-1, 1]
            float maxAbs = 0f;
            for (int i = 0; i < processed.Length; i++)
            {
                float abs = Mathf.Abs(processed[i]);
                if (abs > maxAbs) maxAbs = abs;
            }

            if (maxAbs > 0)
            {
                for (int i = 0; i < processed.Length; i++)
                {
                    processed[i] /= maxAbs;
                }
            }

            return processed;
        }

        #endregion

        #region Mel Filterbank Feature Extraction

        /// <summary>
        /// Tính Mel Filterbank features từ raw audio
        /// Pipeline: Pre-emphasis → Framing → Windowing → FFT → Power Spectrum → Mel Filter → Log
        /// </summary>
        /// <param name="samples">Audio samples đã được preprocess</param>
        /// <returns>Mel features [numFrames, N_MELS]</returns>
        private float[,] ComputeMelFilterbankFeatures(float[] samples)
        {
            // 1. Pre-emphasis filter
            float[] emphasized = ApplyPreemphasis(samples, PREEMPHASIS);
            
            // 2. Tính số frames
            int numFrames = 1 + (emphasized.Length - N_FFT) / HOP_LENGTH;
            if (numFrames <= 0) numFrames = 1;
            
            // 3. Tạo Hamming window
            float[] window = CreateHammingWindow(N_FFT);
            
            // 4. Tính mel features cho từng frame
            int fftBins = FFT_SIZE / 2 + 1; // 257 bins (FFT padded to power of 2)
            float[,] melFeatures = new float[numFrames, N_MELS];
            
            for (int frame = 0; frame < numFrames; frame++)
            {
                int start = frame * HOP_LENGTH;
                
                // Extract và apply window
                float[] windowedFrame = new float[N_FFT];
                for (int i = 0; i < N_FFT; i++)
                {
                    int idx = start + i;
                    if (idx < emphasized.Length)
                        windowedFrame[i] = emphasized[idx] * window[i];
                    else
                        windowedFrame[i] = 0f;
                }
                
                // FFT → Power spectrum
                float[] powerSpectrum = ComputePowerSpectrum(windowedFrame, fftBins);
                
                // Apply Mel filterbank
                for (int mel = 0; mel < N_MELS; mel++)
                {
                    float energy = 0f;
                    for (int k = 0; k < fftBins; k++)
                    {
                        energy += _melFilterbank[mel, k] * powerSpectrum[k];
                    }
                    
                    // Log energy (với offset để tránh log(0))
                    melFeatures[frame, mel] = Mathf.Log(energy + LOG_OFFSET);
                }
            }
            
            // 5. Chuẩn hóa mel features (mean normalization per feature)
            NormalizeMelFeatures(melFeatures, numFrames, N_MELS);
            
            return melFeatures;
        }

        /// <summary>
        /// Pre-emphasis filter để tăng cường tần số cao
        /// y[n] = x[n] - coeff * x[n-1]
        /// </summary>
        private float[] ApplyPreemphasis(float[] samples, float coeff)
        {
            float[] result = new float[samples.Length];
            result[0] = samples[0];
            
            for (int i = 1; i < samples.Length; i++)
            {
                result[i] = samples[i] - coeff * samples[i - 1];
            }
            
            return result;
        }

        /// <summary>
        /// Tạo Hamming window
        /// w[n] = 0.54 - 0.46 * cos(2π * n / (N-1))
        /// </summary>
        private float[] CreateHammingWindow(int size)
        {
            float[] window = new float[size];
            for (int i = 0; i < size; i++)
            {
                window[i] = 0.54f - 0.46f * Mathf.Cos(2f * Mathf.PI * i / (size - 1));
            }
            return window;
        }

        /// <summary>
        /// Tính Power Spectrum sử dụng Cooley-Tukey FFT (radix-2)
        /// Nhanh hơn DFT naïve ~20-35x: O(N log N) thay vì O(N²)
        /// Frame được zero-pad tới FFT_SIZE (512) trước khi tính
        /// </summary>
        private float[] ComputePowerSpectrum(float[] frame, int numBins)
        {
            // Zero-pad frame tới FFT_SIZE và copy vào reusable buffer
            Array.Clear(_fftReal, 0, FFT_SIZE);
            Array.Clear(_fftImag, 0, FFT_SIZE);
            
            int copyLen = Math.Min(frame.Length, FFT_SIZE);
            Array.Copy(frame, _fftReal, copyLen);
            
            // Thực hiện FFT in-place
            CooleyTukeyFFT(_fftReal, _fftImag, FFT_SIZE);
            
            // Tính power spectrum: P[k] = |X[k]|² / N
            float[] power = new float[numBins];
            for (int k = 0; k < numBins; k++)
            {
                power[k] = (_fftReal[k] * _fftReal[k] + _fftImag[k] * _fftImag[k]) / FFT_SIZE;
            }
            
            return power;
        }

        /// <summary>
        /// Cooley-Tukey radix-2 FFT in-place
        /// Yêu cầu: n phải là lũy thừa của 2
        /// Độ phức tạp: O(N log N) — với N=512: ~4608 phép nhân
        /// So với DFT naïve O(N²): ~80000 phép Cos/Sin mỗi frame
        /// </summary>
        private static void CooleyTukeyFFT(float[] real, float[] imag, int n)
        {
            // Bước 1: Bit-reversal permutation
            int j = 0;
            for (int i = 0; i < n - 1; i++)
            {
                if (i < j)
                {
                    float tempR = real[j]; real[j] = real[i]; real[i] = tempR;
                    float tempI = imag[j]; imag[j] = imag[i]; imag[i] = tempI;
                }
                int k = n >> 1;
                while (k <= j)
                {
                    j -= k;
                    k >>= 1;
                }
                j += k;
            }

            // Bước 2: Butterfly computation
            for (int size = 2; size <= n; size <<= 1)
            {
                int halfSize = size >> 1;
                float angleStep = -2f * Mathf.PI / size;
                float wReal = Mathf.Cos(angleStep);
                float wImag = Mathf.Sin(angleStep);

                for (int i = 0; i < n; i += size)
                {
                    float curReal = 1f;
                    float curImag = 0f;

                    for (int m = 0; m < halfSize; m++)
                    {
                        int evenIdx = i + m;
                        int oddIdx = evenIdx + halfSize;

                        // t = W^m * X[odd]
                        float tR = curReal * real[oddIdx] - curImag * imag[oddIdx];
                        float tI = curReal * imag[oddIdx] + curImag * real[oddIdx];

                        // Butterfly: X[even] ± t
                        real[oddIdx] = real[evenIdx] - tR;
                        imag[oddIdx] = imag[evenIdx] - tI;
                        real[evenIdx] += tR;
                        imag[evenIdx] += tI;

                        // Cập nhật twiddle factor: W^(m+1) = W^m × W
                        float newR = curReal * wReal - curImag * wImag;
                        curImag = curReal * wImag + curImag * wReal;
                        curReal = newR;
                    }
                }
            }
        }

        /// <summary>
        /// Tạo Mel filterbank matrix
        /// Ánh xạ tần số linear sang Mel scale với các filter tam giác
        /// </summary>
        private static float[,] CreateMelFilterbank(int nfft, int sampleRate, int nMels, float fMin, float fMax)
        {
            int numBins = nfft / 2 + 1;
            float[,] filterbank = new float[nMels, numBins];
            
            // Convert Hz to Mel
            float melMin = HzToMel(fMin);
            float melMax = HzToMel(fMax);
            
            // Tạo nMels + 2 điểm Mel phân bố đều
            float[] melPoints = new float[nMels + 2];
            for (int i = 0; i < nMels + 2; i++)
            {
                melPoints[i] = melMin + (melMax - melMin) * i / (nMels + 1);
            }
            
            // Convert Mel points về Hz và rồi về FFT bin indices
            float[] hzPoints = new float[nMels + 2];
            int[] binPoints = new int[nMels + 2];
            
            for (int i = 0; i < nMels + 2; i++)
            {
                hzPoints[i] = MelToHz(melPoints[i]);
                binPoints[i] = (int)Mathf.Floor((nfft + 1) * hzPoints[i] / sampleRate);
            }
            
            // Tạo triangular filters
            for (int m = 0; m < nMels; m++)
            {
                int startBin = binPoints[m];
                int centerBin = binPoints[m + 1];
                int endBin = binPoints[m + 2];
                
                // Rising slope
                for (int k = startBin; k < centerBin; k++)
                {
                    if (k >= 0 && k < numBins && centerBin != startBin)
                    {
                        filterbank[m, k] = (float)(k - startBin) / (centerBin - startBin);
                    }
                }
                
                // Falling slope
                for (int k = centerBin; k <= endBin; k++)
                {
                    if (k >= 0 && k < numBins && endBin != centerBin)
                    {
                        filterbank[m, k] = (float)(endBin - k) / (endBin - centerBin);
                    }
                }
            }
            
            return filterbank;
        }

        /// <summary>
        /// Convert frequency Hz sang Mel scale
        /// mel = 2595 * log10(1 + hz / 700)
        /// </summary>
        private static float HzToMel(float hz)
        {
            return 2595f * Mathf.Log10(1f + hz / 700f);
        }

        /// <summary>
        /// Convert Mel scale sang Hz
        /// hz = 700 * (10^(mel / 2595) - 1)
        /// </summary>
        private static float MelToHz(float mel)
        {
            return 700f * (Mathf.Pow(10f, mel / 2595f) - 1f);
        }

        /// <summary>
        /// Chuẩn hóa mel features - mean and variance normalization per feature dimension
        /// Giúp model hoạt động ổn định hơn
        /// </summary>
        private void NormalizeMelFeatures(float[,] features, int numFrames, int numMels)
        {
            for (int j = 0; j < numMels; j++)
            {
                // Tính mean
                float mean = 0f;
                for (int i = 0; i < numFrames; i++)
                {
                    mean += features[i, j];
                }
                mean /= numFrames;
                
                // Tính std
                float variance = 0f;
                for (int i = 0; i < numFrames; i++)
                {
                    float diff = features[i, j] - mean;
                    variance += diff * diff;
                }
                float std = Mathf.Sqrt(variance / numFrames);
                
                // Normalize
                if (std > 1e-8f)
                {
                    for (int i = 0; i < numFrames; i++)
                    {
                        features[i, j] = (features[i, j] - mean) / std;
                    }
                }
                else
                {
                    for (int i = 0; i < numFrames; i++)
                    {
                        features[i, j] = features[i, j] - mean;
                    }
                }
            }
        }

        #endregion

        #region Embedding Processing

        /// <summary>
        /// Normalize embedding vector (L2 normalization)
        /// </summary>
        private float[] NormalizeEmbedding(float[] embedding)
        {
            float norm = 0f;
            for (int i = 0; i < embedding.Length; i++)
            {
                norm += embedding[i] * embedding[i];
            }
            norm = Mathf.Sqrt(norm);
            
            if (norm > 0)
            {
                for (int i = 0; i < embedding.Length; i++)
                {
                    embedding[i] /= norm;
                }
            }

            return embedding;
        }

        /// <summary>
        /// Tính cosine similarity giữa hai embedding vectors
        /// </summary>
        /// <returns>Similarity score [-1, 1], 1 = identical</returns>
        public static float CosineSimilarity(float[] embedding1, float[] embedding2)
        {
            if (embedding1 == null || embedding2 == null)
                return 0f;
                
            if (embedding1.Length != embedding2.Length)
            {
                Debug.LogError($"[SentisEmbed] Dimension mismatch: {embedding1.Length} vs {embedding2.Length}");
                return 0f;
            }

            float dotProduct = 0f;
            float norm1 = 0f;
            float norm2 = 0f;

            for (int i = 0; i < embedding1.Length; i++)
            {
                dotProduct += embedding1[i] * embedding2[i];
                norm1 += embedding1[i] * embedding1[i];
                norm2 += embedding2[i] * embedding2[i];
            }

            if (norm1 == 0 || norm2 == 0)
                return 0f;

            return dotProduct / (Mathf.Sqrt(norm1) * Mathf.Sqrt(norm2));
        }

        #endregion

        #region Fallback

        /// <summary>
        /// Fallback: Tạo pseudo-embedding dựa trên audio features
        /// CHỈ DÙNG ĐỂ TEST - Không có khả năng phân biệt người thực
        /// </summary>
        private float[] FallbackEmbedding(float[] samples)
        {
            Debug.LogWarning("[SentisEmbed] Using FALLBACK embedding - for testing only!");
            
            float[] embedding = new float[_embeddingDimension];
            
            // Extract basic audio features
            int windowSize = samples.Length / _embeddingDimension;
            
            for (int i = 0; i < _embeddingDimension; i++)
            {
                int start = i * windowSize;
                int end = Math.Min(start + windowSize, samples.Length);
                
                float sum = 0f;
                float sumSquares = 0f;
                
                for (int j = start; j < end; j++)
                {
                    sum += samples[j];
                    sumSquares += samples[j] * samples[j];
                }
                
                int count = end - start;
                float mean = sum / count;
                float variance = (sumSquares / count) - (mean * mean);
                
                // Combine mean and variance as feature
                embedding[i] = mean + Mathf.Sqrt(Math.Abs(variance));
            }

            return NormalizeEmbedding(embedding);
        }

        #endregion

        public void Dispose()
        {
            // Cleanup async state trước khi dispose worker
            CleanupAsyncState();
            
            _worker?.Dispose();
            _worker = null;
            _isInitialized = false;
        }
    }
}

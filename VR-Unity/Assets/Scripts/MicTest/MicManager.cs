using System;
using System.Collections.Generic;
using UnityEngine;
using WifiComm;

namespace MicTest
{
    /// <summary>
    /// Quản lý mic tập trung cho toàn bộ app.
    /// 
    /// - LUÔN bật mic → cung cấp loudness cho HUDWaveVisualizer
    /// - Khi Android gửi command START_QUEST_MIC → stream PCM về Android
    /// - Khi STOP → dừng stream nhưng mic VẪN bật (wavesound vẫn chạy)
    /// 
    /// Cách dùng:
    ///   1. Attach vào GameObject
    ///   2. HUDWaveVisualizer đọc MicManager.Instance.Loudness
    ///   3. Android gửi JSON commands để bật/tắt streaming
    /// </summary>
    public class MicManager : MonoBehaviour
    {
        public static MicManager Instance { get; private set; }

        // ───────────── Cấu hình ─────────────
        [Header("=== Mic Config ===")]
        [Tooltip("Thời gian ghi mic tối đa (giây) — AudioClip loop")]
        public int micClipLength = 2;

        // ───────────── Public State ─────────────

        /// <summary>Loudness hiện tại (0..1+), HUDWaveVisualizer dùng giá trị này</summary>
        public float Loudness { get; private set; }

        /// <summary>Mic đang hoạt động?</summary>
        public bool IsMicActive { get; private set; }

        /// <summary>Đang stream PCM về Android?</summary>
        public bool IsStreaming { get; private set; }

        /// <summary>Số bytes đã gửi</summary>
        public long TotalBytesSent { get; private set; }

        /// <summary>Tốc độ gửi (bytes/s)</summary>
        public float SendRate { get; private set; }

        // ───────────── Events ─────────────
        public event Action<string> OnLog;
        public event Action<string> OnError;

        // ───────────── Private ─────────────
        private AudioClip micClip;
        private string micDevice;
        private int actualSampleRate;

        // Loudness reading
        private float[] loudnessSamples = new float[512];

        // Streaming
        private int lastStreamPos;
        private int chunkSamples;
        private float[] streamBuffer;

        // Send rate tracking
        private float rateBytesAccum;
        private float rateTimer;

        // ═══════════════════════════════════════
        //  Unity Lifecycle
        // ═══════════════════════════════════════

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void Start()
        {
            // Đăng ký lắng nghe commands từ Android
            var client = WifiCommClient.Instance;
            if (client != null)
            {
                client.OnDataReceived += HandleDataReceived;
                // Reset IsStreaming khi TCP mất kết nối để START_QUEST_MIC
                // từ Android sau khi reconnect hoạt động bình thường.
                client.OnDisconnected += OnClientDisconnected;
            }

            // ★ LUÔN bật mic ngay từ đầu
            StartMic();
        }

        void Update()
        {
            // ★ Luôn cập nhật loudness (cho wavesound)
            UpdateLoudness();

            // Stream PCM nếu đang streaming
            if (IsStreaming && micClip != null)
            {
                StreamMicData();
            }

            // Tính send rate
            rateTimer += Time.deltaTime;
            if (rateTimer >= 1f)
            {
                SendRate = rateBytesAccum / rateTimer;
                rateBytesAccum = 0;
                rateTimer = 0;
            }
        }

        void OnDestroy()
        {
            StopStreaming();
            StopMic();

            var client = WifiCommClient.Instance;
            if (client != null)
            {
                client.OnDataReceived -= HandleDataReceived;
                client.OnDisconnected -= OnClientDisconnected;
            }

            if (Instance == this) Instance = null;
        }

        void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus) return;

            // App vừa resume (màn hình bật lại).
            // Reset lastStreamPos về vị trí hiện tại của mic để tránh đọc
            // dữ liệu stale tích lũy trong lúc màn hình tắt.
            if (IsStreaming && micClip != null && IsMicActive)
            {
                lastStreamPos = Microphone.GetPosition(micDevice);
                Log("App resumed — stream position reset.");
            }
        }

        // ═══════════════════════════════════════
        //  MIC — Luôn bật
        // ═══════════════════════════════════════

        private void StartMic()
        {
            if (Microphone.devices.Length == 0)
            {
                LogError("Không tìm thấy Microphone!");
                return;
            }

            micDevice = Microphone.devices[0];

            // Lấy sample rate phù hợp
            int minFreq, maxFreq;
            Microphone.GetDeviceCaps(micDevice, out minFreq, out maxFreq);

            if (minFreq == 0 && maxFreq == 0)
                actualSampleRate = 16000;
            else if (16000 >= minFreq && 16000 <= maxFreq)
                actualSampleRate = 16000;
            else
                actualSampleRate = maxFreq > 0 ? maxFreq : 44100;

            // Dừng nếu đang recording
            if (Microphone.IsRecording(micDevice))
                Microphone.End(micDevice);

            micClip = Microphone.Start(micDevice, true, micClipLength, actualSampleRate);
            IsMicActive = micClip != null;

            if (IsMicActive)
                Log($"Mic bắt đầu: {micDevice} @ {actualSampleRate}Hz");
            else
                LogError("Microphone.Start() trả về null!");
        }

        private void StopMic()
        {
            if (!string.IsNullOrEmpty(micDevice) && Microphone.IsRecording(micDevice))
                Microphone.End(micDevice);

            micClip = null;
            IsMicActive = false;
            Loudness = 0;
        }

        // ═══════════════════════════════════════
        //  LOUDNESS — Luôn cập nhật mỗi frame
        // ═══════════════════════════════════════

        private void UpdateLoudness()
        {
            Loudness = 0f;

            if (micClip == null || !IsMicActive) return;

            // Guard: mic bị tắt bất ngờ → restart
            if (!Microphone.IsRecording(micDevice))
            {
                Log("Mic bị tắt bất ngờ, đang restart...");
                StartMic();
                return;
            }

            int micPos = Microphone.GetPosition(micDevice);
            if (micPos <= 0) return;

            int offset = Mathf.Max(0, micPos - loudnessSamples.Length);
            micClip.GetData(loudnessSamples, offset);
            Loudness = CalculateRMS(loudnessSamples) * 15f; // sensitivity
        }

        // ═══════════════════════════════════════
        //  COMMAND HANDLER — Nhận JSON từ Android
        // ═══════════════════════════════════════

        private void HandleDataReceived(CommMessage message)
        {
            if (message.Type != MessageType.JSON) return;

            string action = message.GetMeta("action");
            if (string.IsNullOrEmpty(action)) return;

            switch (action)
            {
                case "START_QUEST_MIC":
                    StartStreaming();
                    break;
                case "STOP_QUEST_MIC":
                    StopStreaming();
                    break;
            }
        }

        // ═══════════════════════════════════════
        //  STREAMING — Chỉ khi Android yêu cầu
        // ═══════════════════════════════════════

        private void StartStreaming()
        {
            if (IsStreaming)
            {
                Log("Đang streaming rồi.");
                return;
            }

            if (!IsMicActive || micClip == null)
            {
                LogError("Mic chưa sẵn sàng!");
                SendResponse("QUEST_MIC_ERROR", "Mic chưa sẵn sàng");
                return;
            }

            if (!IsConnected())
            {
                LogError("Chưa kết nối Android!");
                return;
            }

            // Tính chunk size (~20ms)
            chunkSamples = actualSampleRate / 50;
            streamBuffer = new float[chunkSamples];
            lastStreamPos = Microphone.GetPosition(micDevice);
            IsStreaming = true;

            // Phản hồi Android
            SendResponse("QUEST_MIC_STARTED", null, new Dictionary<string, string>
            {
                { "sampleRate", actualSampleRate.ToString() },
                { "channels", "1" },
                { "bitsPerSample", "16" }
            });

            Log($"Bắt đầu streaming: {actualSampleRate}Hz, chunk={chunkSamples}");
        }

        private void StopStreaming()
        {
            if (!IsStreaming) return;

            IsStreaming = false;

            if (IsConnected())
                SendResponse("QUEST_MIC_STOPPED", null, null);

            Log("Đã dừng streaming.");
        }

        private void OnClientDisconnected(string reason)
        {
            // TCP bị mất (bao gồm cả lúc màn hình tắt lâu).
            // Phải reset IsStreaming về false để khi Android gửi lại
            // START_QUEST_MIC sau khi reconnect, StartStreaming() chạy bình thường.
            if (IsStreaming)
            {
                IsStreaming = false;
                Log($"Streaming reset do mất kết nối: {reason}");
            }
        }

        // ═══════════════════════════════════════
        //  PRIVATE — Stream PCM tới Android
        // ═══════════════════════════════════════

        private void StreamMicData()
        {
            if (micClip == null) return;

            int micPos = Microphone.GetPosition(micDevice);
            if (micPos <= 0) return;

            int diff = micPos - lastStreamPos;
            if (diff < 0) diff += micClip.samples;
            if (diff <= 0) return;

            int maxChunksPerFrame = 10;
            int sent = 0;

            while (diff >= chunkSamples && sent < maxChunksPerFrame)
            {
                micClip.GetData(streamBuffer, lastStreamPos);

                byte[] pcmBytes = FloatToPCM16(streamBuffer);
                SendMicStream(pcmBytes);

                lastStreamPos = (lastStreamPos + chunkSamples) % micClip.samples;
                diff -= chunkSamples;
                sent++;
            }

            // Skip nếu buffer quá lớn
            if (diff >= chunkSamples * 5)
                lastStreamPos = micPos;
        }

        private void SendMicStream(byte[] pcmData)
        {
            if (!IsConnected()) return;

            try
            {
                var meta = new Dictionary<string, string>
                {
                    { "sampleRate", actualSampleRate.ToString() },
                    { "channels", "1" },
                    { "bitsPerSample", "16" }
                };

                var msg = new CommMessage(MessageType.MIC_STREAM, pcmData, meta);
                WifiCommClient.Instance.Send(msg);

                TotalBytesSent += pcmData.Length;
                rateBytesAccum += pcmData.Length;
            }
            catch (Exception e)
            {
                LogError($"Lỗi gửi: {e.Message}");
            }
        }

        // ═══════════════════════════════════════
        //  Helpers
        // ═══════════════════════════════════════

        public bool IsConnected()
        {
            var client = WifiCommClient.Instance;
            return client != null && client.IsConnected;
        }

        private void SendResponse(string action, string data, Dictionary<string, string> extraMeta = null)
        {
            try
            {
                string json = data ?? "{}";
                var meta = extraMeta ?? new Dictionary<string, string>();
                meta["action"] = action;

                var msg = new CommMessage(MessageType.JSON,
                    System.Text.Encoding.UTF8.GetBytes(json), meta);
                WifiCommClient.Instance.Send(msg);
            }
            catch (Exception e)
            {
                LogError($"Lỗi gửi response: {e.Message}");
            }
        }

        private static byte[] FloatToPCM16(float[] samples)
        {
            byte[] bytes = new byte[samples.Length * 2];
            for (int i = 0; i < samples.Length; i++)
            {
                float clamped = Mathf.Clamp(samples[i], -1f, 1f);
                short val = (short)(clamped * 32767f);
                bytes[i * 2] = (byte)(val & 0xFF);
                bytes[i * 2 + 1] = (byte)((val >> 8) & 0xFF);
            }
            return bytes;
        }

        private static float CalculateRMS(float[] samples)
        {
            float sum = 0f;
            for (int i = 0; i < samples.Length; i++)
                sum += samples[i] * samples[i];
            return Mathf.Sqrt(sum / samples.Length);
        }

        private void Log(string msg)
        {
            Debug.Log($"[MicManager] {msg}");
            OnLog?.Invoke(msg);
        }

        private void LogError(string msg)
        {
            Debug.LogError($"[MicManager] {msg}");
            OnError?.Invoke(msg);
        }
    }
}

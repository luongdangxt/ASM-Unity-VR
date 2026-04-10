using System;

namespace VoiceAI
{
    /// <summary>
    /// Gói tin audio đã được xử lý và gắn nhãn
    /// Chứa dữ liệu audio kèm theo Role (USER/STRANGER)
    /// </summary>
    [Serializable]
    public class AudioPacket
    {
        /// <summary>Vai trò: USER (chủ nhân) hoặc STRANGER (người lạ)</summary>
        public SpeakerRole Role;
        
        /// <summary>Timestamp khi thu âm (Unix milliseconds)</summary>
        public long Timestamp;
        
        /// <summary>Dữ liệu audio PCM 16-bit signed, little-endian</summary>
        public byte[] AudioData;
        
        /// <summary>Sample rate (mặc định 16000 Hz)</summary>
        public int SampleRate;
        
        /// <summary>Số channels (mặc định 1 = mono)</summary>
        public int Channels;
        
        /// <summary>Confidence score của việc verification (0-1)</summary>
        public float VerificationScore;

        public AudioPacket()
        {
            Role = SpeakerRole.UNKNOWN;
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            SampleRate = 16000;
            Channels = 1;
            VerificationScore = 0f;
        }

        /// <summary>
        /// Tạo AudioPacket từ float samples
        /// </summary>
        public static AudioPacket FromFloatSamples(float[] samples, int sampleRate = 16000)
        {
            var packet = new AudioPacket
            {
                SampleRate = sampleRate,
                AudioData = FloatToPCM16(samples)
            };
            return packet;
        }

        /// <summary>
        /// Chuyển float samples [-1, 1] thành PCM 16-bit
        /// </summary>
        private static byte[] FloatToPCM16(float[] samples)
        {
            byte[] pcm = new byte[samples.Length * 2];
            for (int i = 0; i < samples.Length; i++)
            {
                // Clamp để tránh overflow
                float sample = Math.Max(-1f, Math.Min(1f, samples[i]));
                short pcmValue = (short)(sample * 32767);
                
                // Little-endian
                pcm[i * 2] = (byte)(pcmValue & 0xFF);
                pcm[i * 2 + 1] = (byte)((pcmValue >> 8) & 0xFF);
            }
            return pcm;
        }

        /// <summary>
        /// Lấy lại float samples từ PCM data 
        /// </summary>
        public float[] ToFloatSamples()
        {
            if (AudioData == null) return Array.Empty<float>();
            
            float[] samples = new float[AudioData.Length / 2];
            for (int i = 0; i < samples.Length; i++)
            {
                short pcmValue = (short)(AudioData[i * 2] | (AudioData[i * 2 + 1] << 8));
                samples[i] = pcmValue / 32768f;
            }
            return samples;
        }

        /// <summary>
        /// Thời lượng audio tính bằng giây
        /// </summary>
        public float DurationSeconds => AudioData != null 
            ? (AudioData.Length / 2f) / SampleRate 
            : 0f;
    }
}

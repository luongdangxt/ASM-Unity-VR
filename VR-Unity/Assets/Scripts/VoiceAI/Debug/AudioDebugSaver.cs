using System;
using System.IO;
using UnityEngine;

namespace VoiceAI
{
    /// <summary>
    /// Utility class để lưu audio segments ra file WAV để debug/test
    /// </summary>
    public static class AudioDebugSaver
    {
        private static string _saveFolder;
        private static int _segmentCounter = 0;

        /// <summary>
        /// Khởi tạo thư mục lưu audio
        /// </summary>
        public static void Initialize()
        {
            _saveFolder = Path.Combine(Application.persistentDataPath, "VoiceAI_Debug");
            
            if (!Directory.Exists(_saveFolder))
            {
                Directory.CreateDirectory(_saveFolder);
            }
            
            // Reset counter mỗi session
            _segmentCounter = 0;
            
            Debug.Log($"[AudioDebugSaver] Save folder: {_saveFolder}");
        }

        /// <summary>
        /// Lưu AudioPacket ra file WAV
        /// </summary>
        /// <param name="packet">Audio packet đã được gắn nhãn</param>
        /// <returns>Đường dẫn file đã lưu</returns>
        public static string SavePacket(AudioPacket packet)
        {
            if (packet == null || packet.AudioData == null || packet.AudioData.Length == 0)
            {
                Debug.LogWarning("[AudioDebugSaver] Empty packet, skipping");
                return null;
            }

            if (_saveFolder == null)
            {
                Initialize();
            }

            _segmentCounter++;
            
            // Format: 001_USER_0.85_2.5s.wav
            string roleStr = packet.Role.ToString();
            string scoreStr = packet.VerificationScore.ToString("F2").Replace(".", "");
            string durationStr = packet.DurationSeconds.ToString("F1").Replace(".", "_");
            string timestamp = DateTime.Now.ToString("HHmmss");
            
            string fileName = $"{_segmentCounter:D3}_{roleStr}_{scoreStr}_{durationStr}s_{timestamp}.wav";
            string filePath = Path.Combine(_saveFolder, fileName);

            try
            {
                SaveWav(filePath, packet.AudioData, packet.SampleRate, packet.Channels);
                Debug.Log($"[AudioDebugSaver] Saved: {fileName} ({packet.DurationSeconds:F2}s)");
                return filePath;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[AudioDebugSaver] Failed to save: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Lưu float samples ra file WAV
        /// </summary>
        public static string SaveFloatSamples(float[] samples, int sampleRate, SpeakerRole role, float score)
        {
            var packet = AudioPacket.FromFloatSamples(samples, sampleRate);
            packet.Role = role;
            packet.VerificationScore = score;
            return SavePacket(packet);
        }

        /// <summary>
        /// Ghi PCM data ra file WAV
        /// </summary>
        private static void SaveWav(string filePath, byte[] pcmData, int sampleRate, int channels)
        {
            using (var fileStream = new FileStream(filePath, FileMode.Create))
            using (var writer = new BinaryWriter(fileStream))
            {
                int bitsPerSample = 16;
                int byteRate = sampleRate * channels * bitsPerSample / 8;
                int blockAlign = channels * bitsPerSample / 8;
                int dataSize = pcmData.Length;
                int fileSize = 36 + dataSize;

                // RIFF header
                writer.Write("RIFF".ToCharArray());
                writer.Write(fileSize);
                writer.Write("WAVE".ToCharArray());

                // fmt chunk
                writer.Write("fmt ".ToCharArray());
                writer.Write(16); // Subchunk1Size (16 for PCM)
                writer.Write((short)1); // AudioFormat (1 = PCM)
                writer.Write((short)channels);
                writer.Write(sampleRate);
                writer.Write(byteRate);
                writer.Write((short)blockAlign);
                writer.Write((short)bitsPerSample);

                // data chunk
                writer.Write("data".ToCharArray());
                writer.Write(dataSize);
                writer.Write(pcmData);
            }
        }

        /// <summary>
        /// Xóa tất cả audio files đã lưu
        /// </summary>
        public static void ClearAllSavedAudio()
        {
            if (_saveFolder == null || !Directory.Exists(_saveFolder))
                return;

            foreach (var file in Directory.GetFiles(_saveFolder, "*.wav"))
            {
                try
                {
                    File.Delete(file);
                }
                catch { }
            }
            
            _segmentCounter = 0;
            Debug.Log("[AudioDebugSaver] All saved audio files cleared");
        }

        /// <summary>
        /// Lấy đường dẫn thư mục lưu audio
        /// </summary>
        public static string GetSaveFolder()
        {
            if (_saveFolder == null)
            {
                Initialize();
            }
            return _saveFolder;
        }

        /// <summary>
        /// Lấy danh sách các file đã lưu
        /// </summary>
        public static string[] GetSavedFiles()
        {
            if (_saveFolder == null || !Directory.Exists(_saveFolder))
                return Array.Empty<string>();

            return Directory.GetFiles(_saveFolder, "*.wav");
        }
    }
}

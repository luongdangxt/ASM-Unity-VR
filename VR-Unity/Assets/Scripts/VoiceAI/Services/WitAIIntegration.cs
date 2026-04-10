using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace VoiceAI
{
    /// <summary>
    /// Handles integration with Wit.ai HTTP Speech API.
    /// Sends raw audio data and receives transcribed text/intents.
    /// </summary>
    public class WitAIIntegration : MonoBehaviour
    {
        [Header("Wit.ai Configuration")]
        [SerializeField] private string serverToken = "W37LOUBLBDNKZSP2AOZEULJKNES62TDC"; // User's token from STT-VN.asset
        [SerializeField] private string witApiUrl = "https://api.wit.ai/speech";

        [Header("Debug")]
        [SerializeField] private bool verboseLogging = true;

        /// <summary>
        /// Sends raw PCM 16-bit audio to Wit.ai for transcription.
        /// </summary>
        /// <param name="audioData">Raw PCM data (16-bit, 16kHz, Mono, Little Endian)</param>
        /// <param name="onTextRecognized">Callback with recognized text</param>
        /// <param name="onError">Callback with error message</param>
        public void SendAudio(byte[] audioData, Action<string> onTextRecognized, Action<string> onError)
        {
            if (audioData == null || audioData.Length == 0)
            {
                onError?.Invoke("Audio data is empty");
                return;
            }

            StartCoroutine(SendAudioCoroutine(audioData, onTextRecognized, onError));
        }

        private IEnumerator SendAudioCoroutine(byte[] audioData, Action<string> onTextRecognized, Action<string> onError)
        {
            // Convert Raw PCM to WAV (add header)
            byte[] wavData = AddWavHeader(audioData);
            
            if (verboseLogging) Debug.Log($"[WitAI] Sending {wavData.Length} bytes (WAV) to Wit.ai...");

            using (UnityWebRequest www = new UnityWebRequest(witApiUrl, "POST"))
            {
                www.uploadHandler = new UploadHandlerRaw(wavData);
                www.downloadHandler = new DownloadHandlerBuffer();

                www.SetRequestHeader("Authorization", "Bearer " + serverToken);
                // content-type set to audio/wav recommended
                www.SetRequestHeader("Content-Type", "audio/wav");
                www.SetRequestHeader("Accept", "application/vnd.wit.20230215+json");

                yield return www.SendWebRequest();

                if (www.result != UnityWebRequest.Result.Success)
                {
                    string errorMsg = $"Error: {www.error}";
                    if (www.downloadHandler != null)
                    {
                        errorMsg += $" Response: {www.downloadHandler.text}";
                    }
                    if (verboseLogging) Debug.LogError($"[WitAI] {errorMsg}");
                    onError?.Invoke(errorMsg);
                }
                // ... rest of correct logic
                else
                {
                    string jsonResponse = www.downloadHandler.text;
                    if (verboseLogging) Debug.Log($"[WitAI] Response: {jsonResponse}");
                    
                    string text = ParseWitResponse(jsonResponse);
                    if (!string.IsNullOrEmpty(text))
                    {
                        onTextRecognized?.Invoke(text);
                    }
                    else
                    {
                        onTextRecognized?.Invoke("");
                    }
                }
            }
        }

        private byte[] AddWavHeader(byte[] pcmData)
        {
            int sampleRate = 16000;
            int channels = 1;
            int bitDepth = 16;
            
            int headerSize = 44;
            int dataLength = pcmData.Length;
            int fileSize = dataLength + headerSize - 8;
            int byteRate = sampleRate * channels * (bitDepth / 8);
            short blockAlign = (short)(channels * (bitDepth / 8));

            byte[] wavIndex = new byte[headerSize + dataLength];
            
            // RIFF
            wavIndex[0] = (byte)'R'; wavIndex[1] = (byte)'I'; wavIndex[2] = (byte)'F'; wavIndex[3] = (byte)'F';
            // File Size
            BitConverter.GetBytes(fileSize).CopyTo(wavIndex, 4);
            // WAVE
            wavIndex[8] = (byte)'W'; wavIndex[9] = (byte)'A'; wavIndex[10] = (byte)'V'; wavIndex[11] = (byte)'E';
            // fmt 
            wavIndex[12] = (byte)'f'; wavIndex[13] = (byte)'m'; wavIndex[14] = (byte)'t'; wavIndex[15] = (byte)' ';
            // Chunk size (16 for PCM)
            BitConverter.GetBytes(16).CopyTo(wavIndex, 16);
            // AudioFormat (1 for PCM)
            wavIndex[20] = 1; wavIndex[21] = 0;
            // Channels
            BitConverter.GetBytes((short)channels).CopyTo(wavIndex, 22);
            // Sample Rate
            BitConverter.GetBytes(sampleRate).CopyTo(wavIndex, 24);
            // Byte Rate
            BitConverter.GetBytes(byteRate).CopyTo(wavIndex, 28);
            // Block Align
            BitConverter.GetBytes(blockAlign).CopyTo(wavIndex, 32);
            // Bit Depth
            BitConverter.GetBytes((short)bitDepth).CopyTo(wavIndex, 34);
            // data
            wavIndex[36] = (byte)'d'; wavIndex[37] = (byte)'a'; wavIndex[38] = (byte)'t'; wavIndex[39] = (byte)'a';
            // Data Length
            BitConverter.GetBytes(dataLength).CopyTo(wavIndex, 40);

            // Copy Data
            Array.Copy(pcmData, 0, wavIndex, 44, dataLength);

            return wavIndex;
        }



        /// <summary>
        /// Manually parses JSON to extract "text" field to avoid external dependencies.
        /// </summary>
        private string ParseWitResponse(string json)
        {
            try
            {
                // Format typically: { "text": "hello", ... } or { ..., "text": "hello" }
                // We'll search for "text":
                // We'll search for the LAST occurrence of "text" to get the final transcription
                // (Wit.ai streams multiple intermediate results, the last one is the full text)
                string key = "\"text\"";
                int keyIdx = json.LastIndexOf(key);
                if (keyIdx == -1) return "";

                int startQuote = json.IndexOf("\"", keyIdx + key.Length);
                // Skip spaces/colons if any
                while (startQuote != -1 && (json[startQuote - 1] == ':' || char.IsWhiteSpace(json[startQuote - 1])))
                {
                    // Found the starting quote of the value
                    break;
                }

                // Finds the opening quote of the value (after colon)
                // A simpler search: Find colon after key, then find first quote
                int colonIdx = json.IndexOf(":", keyIdx + key.Length);
                if (colonIdx == -1) return "";

                startQuote = json.IndexOf("\"", colonIdx);
                if (startQuote == -1) return "";

                // Find closing quote, handling escaped quotes is complex but usually Wit text is simple
                int endQuote = startQuote + 1;
                bool isEscaped = false;
                while (endQuote < json.Length)
                {
                    if (json[endQuote] == '\\')
                    {
                        isEscaped = !isEscaped;
                    }
                    else if (json[endQuote] == '"' && !isEscaped)
                    {
                        break;
                    }
                    else
                    {
                        isEscaped = false;
                    }
                    endQuote++;
                }

                if (endQuote >= json.Length) return "";

                string content = json.Substring(startQuote + 1, endQuote - startQuote - 1);
                // Unescape unicode if needed, usually Unity handles some
                return content;
            }
            catch (Exception)
            {
                return "";
            }
        }

        #region Testing
        [Header("Testing")]
        [SerializeField] private AudioClip testClip;
        [SerializeField] private bool testOnStart = false;

        private void Start()
        {
            if (testOnStart)
            {
                TestWithClip();
            }
        }

        /// <summary>
        /// Test method to send the assigned testClip to Wit.ai
        /// </summary>
        [ContextMenu("Test with Audio Clip")]
        public void TestWithClip()
        {
            if (testClip == null)
            {
                Debug.LogError("[WitAI] Please assign a Test Clip in the inspector first.");
                return;
            }

            Debug.Log($"[WitAI] Testing with clip: {testClip.name} ({testClip.length}s)");

            // Resample/Convert to required format (16kHz, Mono, PCM16) if needed
            // For simplicity in this test, we assume the clip is somewhat compatible or we take the raw data
            // But Wit.ai requires raw PCM 16-bit 16kHz

            byte[] rawData = ConvertClipToBytes(testClip);

            SendAudio(rawData,
                (text) => Debug.Log($"[WitAI Test Result] SUCCESS: '{text}'"),
                (err) => Debug.LogError($"[WitAI Test Result] FAILED: {err}")
            );
        }

        private byte[] ConvertClipToBytes(AudioClip clip)
        {
            // 1. Get samples
            float[] samples = new float[clip.samples * clip.channels];
            clip.GetData(samples, 0);

            // 2. Resample if needed (Simple naive resampling if > 16kHz)
            // Wit.ai strongly prefers 16000Hz. If clip is 44100 or 48000, we should downsample.
            int targetFreq = 16000;
            if (clip.frequency != targetFreq)
            {
                Debug.Log($"[WitAI] Resampling from {clip.frequency}Hz to {targetFreq}Hz...");
                samples = Resample(samples, clip.frequency, targetFreq);
            }

            // 3. To PCM-16
            // We reuse the logic similar to AudioPacket but inline here or make it robust
            byte[] pcm = new byte[samples.Length * 2];
            for (int i = 0; i < samples.Length; i++)
            {
                float sample = Math.Max(-1f, Math.Min(1f, samples[i]));
                short val = (short)(sample * 32767);
                pcm[i * 2] = (byte)(val & 0xFF);
                pcm[i * 2 + 1] = (byte)((val >> 8) & 0xFF);
            }

            return pcm;
        }

        private float[] Resample(float[] source, int sourceRate, int targetRate)
        {
            if (sourceRate == targetRate) return source;
            
            // Simple validation
            if (targetRate > sourceRate) 
            {
                Debug.LogWarning("[WitAI] Upsampling is not fully supported, using naive approach.");
                // Naive upsample
                float ratio = (float)sourceRate / targetRate;
                int len = (int)(source.Length / ratio);
                float[] res = new float[len];
                for(int i=0; i<len; i++) res[i] = source[Math.Min((int)(i*ratio), source.Length-1)];
                return res;
            }

            // Downsampling with Box Averaging (Low-pass filter effect)
            float step = (float)sourceRate / targetRate;
            int newLength = (int)(source.Length / step);
            float[] result = new float[newLength];

            for (int i = 0; i < newLength; i++)
            {
                int startIdx = (int)(i * step);
                int endIdx = (int)((i + 1) * step);
                if (endIdx > source.Length) endIdx = source.Length;
                
                float sum = 0f;
                int count = 0;
                
                for (int j = startIdx; j < endIdx; j++)
                {
                    sum += source[j];
                    count++;
                }

                if (count > 0)
                    result[i] = sum / count;
                else 
                    result[i] = source[Math.Min(startIdx, source.Length - 1)];
            }
            return result;
        }


        #endregion
    }
}

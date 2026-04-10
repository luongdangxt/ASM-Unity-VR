using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ScamDetection
{
    /// <summary>
    /// Đọc cấu hình từ file .env
    /// </summary>
    public static class EnvConfig
    {
        private static Dictionary<string, string> envVars = null;

        /// <summary>
        /// Load file .env và cache kết quả
        /// </summary>
        /// <param name="envFilePath">Đường dẫn file .env (mặc định: Assets/Scripts/.env)</param>
        public static void Load(string envFilePath = null)
        {
            if (envFilePath == null)
            {
                envFilePath = Path.Combine(Application.dataPath, "Scripts", ".env");
            }

            envVars = new Dictionary<string, string>();

            if (!File.Exists(envFilePath))
            {
                Debug.LogWarning($"[EnvConfig] File .env không tồn tại: {envFilePath}");
                return;
            }

            string[] lines = File.ReadAllLines(envFilePath);
            foreach (string line in lines)
            {
                string trimmed = line.Trim();

                // Bỏ qua dòng trống và comment
                if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith("#")) continue;

                int eqIdx = trimmed.IndexOf('=');
                if (eqIdx <= 0) continue;

                string key = trimmed.Substring(0, eqIdx).Trim();
                string value = trimmed.Substring(eqIdx + 1).Trim();

                // Bỏ dấu ngoặc kép bao quanh nếu có
                if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
                {
                    value = value.Substring(1, value.Length - 2);
                }

                envVars[key] = value;
            }

            Debug.Log($"[EnvConfig] Đã load {envVars.Count} biến từ .env");
        }

        /// <summary>
        /// Lấy giá trị biến môi trường
        /// </summary>
        public static string Get(string key, string defaultValue = "")
        {
            if (envVars == null) Load();
            return envVars.ContainsKey(key) ? envVars[key] : defaultValue;
        }

        /// <summary>
        /// Lấy giá trị int
        /// </summary>
        public static int GetInt(string key, int defaultValue = 0)
        {
            string val = Get(key);
            return int.TryParse(val, out int result) ? result : defaultValue;
        }

        /// <summary>
        /// Lấy giá trị float
        /// </summary>
        public static float GetFloat(string key, float defaultValue = 0f)
        {
            string val = Get(key);
            return float.TryParse(val, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float result) ? result : defaultValue;
        }
    }
}

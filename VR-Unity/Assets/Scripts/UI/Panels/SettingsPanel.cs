using UnityEngine;
using UnityEngine.UI;
using TMPro;
using VoiceAI;

namespace AppUI
{
    /// <summary>
    /// Panel Tab 4: Cài đặt
    /// 
    /// Quản lý các cài đặt của ứng dụng.
    /// 
    /// Cấu trúc UI:
    /// Panel_Settings
    /// ├── Header (TextMeshProUGUI) — "Cài đặt"
    /// ├── GeneralSection
    /// │   ├── Toggle_AutoMode — Bật/tắt auto-context detection
    /// │   ├── Toggle_Haptic — Bật/tắt rung tay
    /// │   └── Toggle_Sound — Bật/tắt âm thanh
    /// ├── VoiceSection
    /// │   ├── Slider_MicSensitivity — Độ nhạy mic
    /// │   └── Slider_SilenceThreshold — Ngưỡng im lặng
    /// ├── AISection
    /// │   └── Dropdown_AIModel — Chọn model AI
    /// └── InfoSection
    ///     ├── VersionText — Phiên bản app
    ///     └── Btn_ResetSettings — Reset về mặc định
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        [Header("General Settings")]
        [Tooltip("Toggle bật/tắt auto-context detection")]
        [SerializeField] private Toggle toggleAutoMode;

        [Tooltip("Toggle bật/tắt haptic feedback")]
        [SerializeField] private Toggle toggleHaptic;

        [Tooltip("Toggle bật/tắt âm thanh")]
        [SerializeField] private Toggle toggleSound;

        [Header("Voice Settings")]
        [Tooltip("Slider điều chỉnh độ nhạy mic")]
        [SerializeField] private Slider sliderMicSensitivity;

        [Tooltip("Text hiển thị giá trị mic sensitivity")]
        [SerializeField] private TextMeshProUGUI micSensitivityValueText;

        [Tooltip("Slider điều chỉnh ngưỡng im lặng")]
        [SerializeField] private Slider sliderSilenceThreshold;

        [Tooltip("Text hiển thị giá trị silence threshold")]
        [SerializeField] private TextMeshProUGUI silenceThresholdValueText;

        [Header("AI Settings")]
        [Tooltip("Dropdown chọn model AI")]
        [SerializeField] private TMP_Dropdown dropdownAIModel;

        [Header("Info")]
        [Tooltip("Text hiển thị phiên bản app")]
        [SerializeField] private TextMeshProUGUI versionText;

        [Tooltip("Nút reset settings")]
        [SerializeField] private Button btnResetSettings;

        [Header("Voice AI")]
        [Tooltip("Tham chiếu tới VoiceAIManager để đọc/ghi config thật")]
        [SerializeField] private VoiceAIManager voiceManager;

        // Default values
        private const float DEFAULT_MIC_SENSITIVITY = 0.5f;
        private const float DEFAULT_SILENCE_THRESHOLD = 0.3f;
        private const bool DEFAULT_AUTO_MODE = true;
        private const bool DEFAULT_HAPTIC = true;
        private const bool DEFAULT_SOUND = true;

        private void Start()
        {
            // Load saved settings
            LoadSettings();

            // Đăng ký events
            if (toggleAutoMode != null)
                toggleAutoMode.onValueChanged.AddListener(OnAutoModeChanged);

            if (toggleHaptic != null)
                toggleHaptic.onValueChanged.AddListener(OnHapticChanged);

            if (toggleSound != null)
                toggleSound.onValueChanged.AddListener(OnSoundChanged);

            if (sliderMicSensitivity != null)
                sliderMicSensitivity.onValueChanged.AddListener(OnMicSensitivityChanged);

            if (sliderSilenceThreshold != null)
                sliderSilenceThreshold.onValueChanged.AddListener(OnSilenceThresholdChanged);

            if (dropdownAIModel != null)
            {
                SetupAIModelDropdown();
                dropdownAIModel.onValueChanged.AddListener(OnAIModelChanged);
            }

            if (btnResetSettings != null)
                btnResetSettings.onClick.AddListener(ResetToDefaults);

            // Version info
            if (versionText != null)
                versionText.text = $"Phiên bản: {Application.version}";
        }

        #region Settings Load/Save

        private void LoadSettings()
        {
            // Load from PlayerPrefs
            if (toggleAutoMode != null)
                toggleAutoMode.isOn = PlayerPrefs.GetInt("Setting_AutoMode", DEFAULT_AUTO_MODE ? 1 : 0) == 1;

            if (toggleHaptic != null)
                toggleHaptic.isOn = PlayerPrefs.GetInt("Setting_Haptic", DEFAULT_HAPTIC ? 1 : 0) == 1;

            if (toggleSound != null)
                toggleSound.isOn = PlayerPrefs.GetInt("Setting_Sound", DEFAULT_SOUND ? 1 : 0) == 1;

            // Load từ VoiceAI config thật nếu có
            float micDefault = DEFAULT_MIC_SENSITIVITY;
            float silenceDefault = DEFAULT_SILENCE_THRESHOLD;

            if (voiceManager != null && voiceManager.Config != null)
            {
                micDefault = voiceManager.Config.vadSpeechThreshold;
                silenceDefault = voiceManager.Config.minSilenceDurationMs / 1000f; // Convert ms to 0-1 range
            }

            if (sliderMicSensitivity != null)
            {
                sliderMicSensitivity.value = PlayerPrefs.GetFloat("Setting_MicSensitivity", micDefault);
                UpdateMicSensitivityDisplay(sliderMicSensitivity.value);
            }

            if (sliderSilenceThreshold != null)
            {
                sliderSilenceThreshold.value = PlayerPrefs.GetFloat("Setting_SilenceThreshold", silenceDefault);
                UpdateSilenceThresholdDisplay(sliderSilenceThreshold.value);
            }
        }

        private void SaveSettings()
        {
            PlayerPrefs.Save();
            Debug.Log("[SettingsPanel] Đã lưu cài đặt");
        }

        #endregion

        #region Event Handlers

        private void OnAutoModeChanged(bool isOn)
        {
            PlayerPrefs.SetInt("Setting_AutoMode", isOn ? 1 : 0);
            SaveSettings();
            Debug.Log($"[SettingsPanel] Auto-context: {(isOn ? "BẬT" : "TẮT")}");
        }

        private void OnHapticChanged(bool isOn)
        {
            PlayerPrefs.SetInt("Setting_Haptic", isOn ? 1 : 0);
            SaveSettings();
            Debug.Log($"[SettingsPanel] Haptic: {(isOn ? "BẬT" : "TẮT")}");
        }

        private void OnSoundChanged(bool isOn)
        {
            PlayerPrefs.SetInt("Setting_Sound", isOn ? 1 : 0);
            SaveSettings();
            Debug.Log($"[SettingsPanel] Âm thanh: {(isOn ? "BẬT" : "TẮT")}");
        }

        private void OnMicSensitivityChanged(float value)
        {
            PlayerPrefs.SetFloat("Setting_MicSensitivity", value);
            UpdateMicSensitivityDisplay(value);

            // Áp dụng vào VoiceAI config thật
            if (voiceManager != null && voiceManager.Config != null)
            {
                voiceManager.Config.vadSpeechThreshold = value;
            }

            SaveSettings();
        }

        private void OnSilenceThresholdChanged(float value)
        {
            PlayerPrefs.SetFloat("Setting_SilenceThreshold", value);
            UpdateSilenceThresholdDisplay(value);

            // Áp dụng vào VoiceAI config thật (convert 0-1 to ms)
            if (voiceManager != null && voiceManager.Config != null)
            {
                voiceManager.Config.minSilenceDurationMs = (int)(value * 1000f);
            }

            SaveSettings();
        }

        private void OnAIModelChanged(int index)
        {
            PlayerPrefs.SetInt("Setting_AIModel", index);
            SaveSettings();
            Debug.Log($"[SettingsPanel] AI Model changed to index: {index}");
        }

        #endregion

        #region Display Updates

        private void UpdateMicSensitivityDisplay(float value)
        {
            if (micSensitivityValueText != null)
                micSensitivityValueText.text = $"{value * 100:F0}%";
        }

        private void UpdateSilenceThresholdDisplay(float value)
        {
            if (silenceThresholdValueText != null)
                silenceThresholdValueText.text = $"{value * 1000:F0}ms";
        }

        private void SetupAIModelDropdown()
        {
            if (dropdownAIModel == null) return;

            dropdownAIModel.ClearOptions();
            dropdownAIModel.AddOptions(new System.Collections.Generic.List<string>
            {
                "Gemini (Mặc định)",
                "GPT-4",
                "Local Model"
            });

            int savedModel = PlayerPrefs.GetInt("Setting_AIModel", 0);
            dropdownAIModel.value = savedModel;
        }

        #endregion

        #region Reset

        public void ResetToDefaults()
        {
            if (toggleAutoMode != null) toggleAutoMode.isOn = DEFAULT_AUTO_MODE;
            if (toggleHaptic != null) toggleHaptic.isOn = DEFAULT_HAPTIC;
            if (toggleSound != null) toggleSound.isOn = DEFAULT_SOUND;
            if (sliderMicSensitivity != null) sliderMicSensitivity.value = DEFAULT_MIC_SENSITIVITY;
            if (sliderSilenceThreshold != null) sliderSilenceThreshold.value = DEFAULT_SILENCE_THRESHOLD;
            if (dropdownAIModel != null) dropdownAIModel.value = 0;

            SaveSettings();
            Debug.Log("[SettingsPanel] Đã reset về cài đặt mặc định");
        }

        #endregion
    }
}

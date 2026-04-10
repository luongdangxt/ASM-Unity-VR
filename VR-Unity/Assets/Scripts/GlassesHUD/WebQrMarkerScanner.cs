using System;
using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;
using WifiComm;

namespace GlassesHUD
{
    /// <summary>
    /// Scans MRUK/OpenXR QR trackables and sends WEB_ANALYSIS_REQUEST to Android.
    /// </summary>
    [DisallowMultipleComponent]
    public class WebQrMarkerScanner : MonoBehaviour
    {
        [Header("=== Scan Config ===")]
        [SerializeField] private bool scanningEnabled = false;
        [SerializeField] private float scanIntervalSeconds = 0.5f;
        [SerializeField] private float duplicateCooldownSeconds = 3f;
        [SerializeField] private float supportCheckGraceSeconds = 8f;
        [SerializeField] private bool enableDebugLog = true;

        private readonly Dictionary<string, float> _lastSentByPayload = new Dictionary<string, float>();
        private readonly List<MRUKTrackable> _trackables = new List<MRUKTrackable>();

        private float _nextScanAt;
        private float _supportCheckAfter;
        private bool _didReportSupportUnavailable;
        private bool _didLogMrukNull;
        private bool _didCreateMruk;
        private bool _hasMrukError;
        private GlassesHUDUI _hud;

        [Serializable]
        private class WebAnalysisRequestPayload
        {
            public string requestId;
            public string source;
            public string url;
            public string domain;
            public string rawValue;
            public long timestampMs;
        }

        [Serializable]
        private class WebInvalidPayload
        {
            public string requestId;
            public string source;
            public string rawValue;
            public string code;
            public string message;
            public long timestampMs;
        }

        public bool IsScanningEnabled => scanningEnabled;

        private void Awake()
        {
            _hud = GetComponent<GlassesHUDUI>();
        }

        private void OnEnable()
        {
            Application.logMessageReceived += OnUnityLog;
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= OnUnityLog;
        }

        private void OnUnityLog(string condition, string stackTrace, LogType type)
        {
            if (scanningEnabled && condition != null && condition.Contains("-1000710000"))
            {
                // Defer changing MRUK configuration to the main Update loop to avoid
                // interrupting MRUK's native async methods and causing NullReferenceException.
                _hasMrukError = true;
            }
        }

        private void Update()
        {
            if (_hasMrukError && scanningEnabled)
            {
                _hasMrukError = false;
                
                if (!_didReportSupportUnavailable)
                {
                    _didReportSupportUnavailable = true;
                    Debug.LogWarning("[WebQrMarkerScanner] MRUK failed to start QR tracking (Feature not supported or missing permissions). Auto-disabling to prevent log spam.");
                    
                    if (_hud != null)
                    {
                        _hud.SetStatus(HUDStatus.Warning);
                        _hud.SetAIMessage("<color=#FF4444>ERROR:</color>\nQR tracking is not available. Please check Headset Permissions/Setup.", true);
                    }
                }
                
                SetScanningEnabled(false);
                return;
            }

            if (!scanningEnabled)
            {
                return;
            }

            if (Time.unscaledTime < _nextScanAt)
            {
                return;
            }

            _nextScanAt = Time.unscaledTime + Mathf.Max(0.1f, scanIntervalSeconds);
            TryScanTrackables();
        }

        public void SetScanningEnabled(bool enabled)
        {
            if (scanningEnabled == enabled)
            {
                return;
            }

            if (enabled)
            {
                SetTrackerConfig(true);
                _supportCheckAfter = Time.unscaledTime + Mathf.Max(0.5f, supportCheckGraceSeconds);
                _didReportSupportUnavailable = false;
                Log("QR scanner enabled.");
            }
            else
            {
                SetTrackerConfig(false);
                _didReportSupportUnavailable = false;
                Log("QR scanner disabled.");
            }

            scanningEnabled = enabled;
        }

        private bool IsQrTrackingSupported()
        {
            var mruk = MRUK.Instance;
            if (mruk == null) return false;
            
            try
            {
                return mruk.QRCodeTrackingSupported;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WebQrMarkerScanner] Exception in QRCodeTrackingSupported: " + ex.Message);
                return false;
            }
        }

        private void SetTrackerConfig(bool enable)
        {
            var mruk = MRUK.Instance;
            if (mruk == null || mruk.SceneSettings == null)
            {
                return;
            }

            var config = mruk.SceneSettings.TrackerConfiguration;
            if (config.QRCodeTrackingEnabled != enable)
            {
                config.QRCodeTrackingEnabled = enable;
                mruk.SceneSettings.TrackerConfiguration = config;
                Log($"Set QRCodeTrackingEnabled = {enable}");
            }
        }

        /// <summary>
        /// Lazily creates MRUK if it doesn't exist and XR is ready.
        /// Returns true if MRUK is available for use.
        /// </summary>
        private bool EnsureMRUKExists()
        {
            if (MRUK.Instance != null)
            {
                if (_didLogMrukNull)
                {
                    Log("MRUK is now available. QR scanning can proceed.");
                    _didLogMrukNull = false;
                }
                return true;
            }

            // Already tried creating and it exists elsewhere or we already created one
            if (_didCreateMruk) return false;

            // Check if XR runtime is ready
            if (OVRManager.instance == null || !OVRPlugin.initialized)
            {
                if (!_didLogMrukNull)
                {
                    Log("Waiting for OpenXR/OVRManager to initialize before creating MRUK...");
                    _didLogMrukNull = true;
                }
                return false;
            }

            // XR is ready — create MRUK for QR tracking
            Log("OpenXR session ready. Creating MRUK for QR code tracking...");

            var mrukObj = new GameObject("MRUK_QRTracker");
            DontDestroyOnLoad(mrukObj);

            var mruk = mrukObj.AddComponent<MRUK>();
            if (mruk.SceneSettings == null)
            {
                mruk.SceneSettings = new MRUK.MRUKSettings();
            }
            mruk.SceneSettings.LoadSceneOnStartup = false;
            mruk.SceneSettings.DataSource = MRUK.SceneDataSource.Device;
            mruk.EnableWorldLock = false;

            // Enable QR tracking
            var config = mruk.SceneSettings.TrackerConfiguration;
            config.QRCodeTrackingEnabled = true;
            mruk.SceneSettings.TrackerConfiguration = config;

            _didCreateMruk = true;
            Log("MRUK created successfully with QR tracking enabled.");
            return true;
        }

        private void TryScanTrackables()
        {
            if (!EnsureMRUKExists())
            {
                return;
            }

            var mruk = MRUK.Instance;

            SetTrackerConfig(true);

            if (!IsQrTrackingSupported())
            {
                if (!_didReportSupportUnavailable && Time.unscaledTime >= _supportCheckAfter)
                {
                    ShowHudWarning("QR marker tracking is not ready. Please grant Scene permission in Quest Settings.");
                    Log("QR marker tracking is unavailable. Check Scene permission and OpenXR Meta XR setup.");
                    _didReportSupportUnavailable = true;
                }
                return;
            }

            _didReportSupportUnavailable = false;

            _trackables.Clear();
            mruk.GetTrackables(_trackables);

            if (_trackables.Count > 0)
            {
                Log($"Found {_trackables.Count} trackable(s). Scanning for QR codes...");
            }

            foreach (var trackable in _trackables)
            {
                if (trackable == null || !trackable.IsTracked)
                {
                    continue;
                }

                if (trackable.TrackableType != OVRAnchor.TrackableType.QRCode)
                {
                    continue;
                }

                var payload = trackable.MarkerPayloadString;
                if (string.IsNullOrWhiteSpace(payload))
                {
                    continue;
                }

                HandlePayload(payload.Trim());
            }
        }

        private void HandlePayload(string payload)
        {
            if (IsPayloadCoolingDown(payload))
            {
                return;
            }

            MarkPayloadSent(payload);

            if (!TryNormalizeHttpUrl(payload, out var normalizedUrl, out var domain, out var errorMessage))
            {
                PublishInvalid(payload, errorMessage);
                return;
            }

            var client = WifiCommClient.Instance;
            if (client == null || !client.IsConnected)
            {
                ShowHudWarning("Not connected to Android. Cannot send web analysis.");
                return;
            }

            var request = new WebAnalysisRequestPayload
            {
                requestId = Guid.NewGuid().ToString(),
                source = "UNITY_QR",
                url = normalizedUrl,
                domain = domain,
                rawValue = payload,
                timestampMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };

            string json = JsonUtility.ToJson(request);
            client.Send(CommMessage.CreateJsonWithAction("WEB_ANALYSIS_REQUEST", json));

            if (_hud != null)
            {
                _hud.SetMode("Web Scam");
                _hud.SetStatus(HUDStatus.Processing);
                _hud.SetAIMessage($"<color=#4ADE80>✓ QR Code Detected!</color>\nAnalyzing: {domain}", true);
            }

            Log($"Sent WEB_ANALYSIS_REQUEST for domain={domain}");
        }

        private void PublishInvalid(string rawValue, string message)
        {
            ShowHudWarning(message);

            var client = WifiCommClient.Instance;
            if (client == null || !client.IsConnected)
            {
                return;
            }

            var invalid = new WebInvalidPayload
            {
                requestId = Guid.NewGuid().ToString(),
                source = "UNITY_QR",
                rawValue = rawValue ?? string.Empty,
                code = "INVALID_URL",
                message = message,
                timestampMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };

            client.Send(CommMessage.CreateJsonWithAction("WEB_QR_INVALID", JsonUtility.ToJson(invalid)));
        }

        private void ShowHudWarning(string message)
        {
            if (_hud == null)
            {
                Debug.LogWarning("[WebQrMarkerScanner] " + message);
                return;
            }

            _hud.SetStatus(HUDStatus.Warning);
            _hud.SetAIMessage($"<color=#FF4444>WARNING:</color> {message}", true);
        }

        private bool IsPayloadCoolingDown(string payload)
        {
            if (_lastSentByPayload.TryGetValue(payload, out var lastSentAt))
            {
                return Time.unscaledTime - lastSentAt < duplicateCooldownSeconds;
            }
            return false;
        }

        private void MarkPayloadSent(string payload)
        {
            _lastSentByPayload[payload] = Time.unscaledTime;
        }

        private bool TryNormalizeHttpUrl(string raw, out string normalizedUrl, out string domain, out string errorMessage)
        {
            normalizedUrl = null;
            domain = null;
            errorMessage = null;

            if (string.IsNullOrWhiteSpace(raw))
            {
                errorMessage = "Empty or invalid QR code.";
                return false;
            }

            if (!Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var uri))
            {
                errorMessage = "QR code is not a valid URL.";
                return false;
            }

            string scheme = uri.Scheme?.ToLowerInvariant();
            if (scheme != Uri.UriSchemeHttp && scheme != Uri.UriSchemeHttps)
            {
                errorMessage = "Only http:// or https:// links are supported.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(uri.Host))
            {
                errorMessage = "URL does not have a valid domain.";
                return false;
            }

            domain = uri.Host.ToLowerInvariant();
            var builder = new UriBuilder(uri)
            {
                Scheme = scheme,
                Host = domain,
                Fragment = string.Empty
            };

            if ((scheme == Uri.UriSchemeHttp && builder.Port == 80)
                || (scheme == Uri.UriSchemeHttps && builder.Port == 443))
            {
                builder.Port = -1;
            }

            normalizedUrl = builder.Uri.AbsoluteUri;
            return true;
        }

        private void Log(string message)
        {
            if (enableDebugLog)
            {
                Debug.Log("[WebQrMarkerScanner] " + message);
            }
        }
    }
}

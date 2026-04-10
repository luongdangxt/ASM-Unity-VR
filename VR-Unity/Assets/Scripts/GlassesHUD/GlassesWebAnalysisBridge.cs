using System;
using AppUI;
using UnityEngine;
using WifiComm;

namespace GlassesHUD
{
    /// <summary>
    /// Bridges WEB_* actions from Android to HUD presentation and scanner state.
    /// </summary>
    [DisallowMultipleComponent]
    public class GlassesWebAnalysisBridge : MonoBehaviour
    {
        [SerializeField] private bool enableDebugLog = true;

        private GlassesHUDUI _hud;
        private MainUIController _mainUi;
        private WebQrMarkerScanner _qrScanner;
        private WifiCommClient _subscribedClient;

        [Serializable]
        private class WebProcessingPayload
        {
            public string requestId;
            public string source;
            public string url;
            public string domain;
            public string rawValue;
            public long timestampMs;
        }

        [Serializable]
        private class WebResultPayload
        {
            public string requestId;
            public string source;
            public string url;
            public string domain;
            public string verdict;
            public string rawStatus;
        }

        [Serializable]
        private class WebErrorPayload
        {
            public string requestId;
            public string source;
            public string code;
            public string message;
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

        private void Awake()
        {
            _hud = GetComponent<GlassesHUDUI>();
            _mainUi = GetComponent<MainUIController>();
            if (_mainUi == null)
            {
                _mainUi = FindObjectOfType<MainUIController>();
            }

            _qrScanner = GetComponent<WebQrMarkerScanner>();
            if (_qrScanner == null)
            {
                _qrScanner = gameObject.AddComponent<WebQrMarkerScanner>();
            }
        }

        private void OnEnable()
        {
            EnsureWifiSubscription();
        }

        private void OnDisable()
        {
            ReleaseWifiSubscription();

            if (_qrScanner != null)
            {
                _qrScanner.SetScanningEnabled(false);
            }
        }

        private void Update()
        {
            if (_qrScanner == null)
            {
                return;
            }

            EnsureWifiSubscription();
            if (_mainUi == null)
            {
                _mainUi = FindObjectOfType<MainUIController>();
            }

            bool shouldScan = IsWebModeActive();
            if (_qrScanner.IsScanningEnabled != shouldScan)
            {
                _qrScanner.SetScanningEnabled(shouldScan);
                if (shouldScan)
                {
                    if (_hud != null)
                    {
                        _hud.ShowProcessing("Waiting for website QR scan...");
                    }
                    else if (_mainUi != null)
                    {
                        _mainUi.SetStatus("[WEB] Waiting for QR scan...");
                    }
                }
                Log("Web QR scanning state = " + shouldScan);
            }
        }

        private bool IsWebModeActive()
        {
            if (_hud != null && _hud.isSelectionMenuActive)
            {
                return false;
            }

            if (_mainUi != null && _mainUi.CurrentMode == MainUIController.DetectionMode.WebAnalysis)
            {
                return true;
            }

            if (_hud == null || _hud.modeText == null)
            {
                return false;
            }

            string mode = _hud.modeText.text ?? string.Empty;
            return mode.IndexOf("web", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void HandleDataReceived(CommMessage message)
        {
            if (message == null || message.Type != MessageType.JSON)
            {
                return;
            }

            string action = message.GetMeta("action");
            if (string.IsNullOrEmpty(action))
            {
                return;
            }

            switch (action)
            {
                case "WEB_ANALYSIS_PROCESSING":
                    HandleProcessing(message.DataAsString);
                    break;

                case "WEB_ANALYSIS_RESULT":
                    HandleResult(message.DataAsString);
                    break;

                case "WEB_ANALYSIS_ERROR":
                    HandleError(message.DataAsString);
                    break;

                case "WEB_QR_INVALID":
                    HandleInvalid(message.DataAsString);
                    break;
            }
        }

        private void HandleProcessing(string json)
        {
            var payload = JsonUtility.FromJson<WebProcessingPayload>(json);
            string domain = !string.IsNullOrEmpty(payload?.domain) ? payload.domain : "website";

            if (_hud != null)
            {
                _hud.SetMode("Web Scam");
                _hud.ShowProcessing($"Analyzing: {domain}");
            }
            else if (_mainUi != null)
            {
                _mainUi.SetStatus($"[WEB] Analyzing: {domain}");
            }

            Log("WEB_ANALYSIS_PROCESSING " + domain);
        }

        private void HandleResult(string json)
        {
            var payload = JsonUtility.FromJson<WebResultPayload>(json);
            if (payload == null)
            {
                return;
            }

            string domain = !string.IsNullOrEmpty(payload.domain) ? payload.domain : "website";
            string verdict = (payload.verdict ?? string.Empty).ToUpperInvariant();

            switch (verdict)
            {
                case "DANGER":
                    if (_hud != null)
                    {
                        _hud.ShowScamWarning($"Dangerous website: {domain}");
                    }
                    else if (_mainUi != null)
                    {
                        _mainUi.SetStatus($"[WEB] WARNING: {domain}");
                    }
                    break;

                case "UNKNOWN":
                    if (_hud != null)
                    {
                        _hud.SetStatus(HUDStatus.Warning);
                        _hud.SetAIMessage($"<color=#F59E0B>CAUTION:</color> {domain} does not have enough information to conclude.", true);
                    }
                    else if (_mainUi != null)
                    {
                        _mainUi.SetStatus($"[WEB] CAUTION: {domain}");
                    }
                    break;

                default:
                    if (_hud != null)
                    {
                        _hud.ShowSafeResult($"Safe website: {domain}");
                    }
                    else if (_mainUi != null)
                    {
                        _mainUi.SetStatus($"[WEB] SAFE: {domain}");
                    }
                    break;
            }

            Log("WEB_ANALYSIS_RESULT " + verdict + " " + domain);
        }

        private void HandleError(string json)
        {
            var payload = JsonUtility.FromJson<WebErrorPayload>(json);
            string msg = !string.IsNullOrEmpty(payload?.message)
                ? payload.message
                : "Cannot analyze web at this time.";

            if (_hud != null)
            {
                _hud.SetStatus(HUDStatus.Warning);
                _hud.SetAIMessage($"<color=#FF4444>ERROR:</color> {msg}", true);
            }
            else if (_mainUi != null)
            {
                _mainUi.SetStatus($"[WEB] ERROR: {msg}");
            }

            Log("WEB_ANALYSIS_ERROR " + msg);
        }

        private void HandleInvalid(string json)
        {
            var payload = JsonUtility.FromJson<WebInvalidPayload>(json);
            string msg = !string.IsNullOrEmpty(payload?.message)
                ? payload.message
                : "QR is not a valid URL.";

            if (_hud != null)
            {
                _hud.SetStatus(HUDStatus.Warning);
                _hud.SetAIMessage($"<color=#FF4444>INVALID QR:</color> {msg}", true);
            }
            else if (_mainUi != null)
            {
                _mainUi.SetStatus($"[WEB] INVALID QR: {msg}");
            }

            Log("WEB_QR_INVALID " + msg);
        }

        private void EnsureWifiSubscription()
        {
            var client = WifiCommClient.Instance;
            if (client == null || ReferenceEquals(client, _subscribedClient))
            {
                return;
            }

            ReleaseWifiSubscription();
            client.OnDataReceived += HandleDataReceived;
            _subscribedClient = client;
            Log("Subscribed to WifiCommClient.OnDataReceived");
        }

        private void ReleaseWifiSubscription()
        {
            if (_subscribedClient == null)
            {
                return;
            }

            _subscribedClient.OnDataReceived -= HandleDataReceived;
            _subscribedClient = null;
        }

        private void Log(string message)
        {
            if (enableDebugLog)
            {
                Debug.Log("[GlassesWebAnalysisBridge] " + message);
            }
        }
    }
}

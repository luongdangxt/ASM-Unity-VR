using UnityEngine;
using UnityEngine.UI;
using TMPro;
using WifiComm;
using System.IO;

/// <summary>
/// Controller UI cho scene WiFi Connection — hoàn toàn độc lập.
///
/// Cấu trúc UI:
/// WifiCanvas (World Space)
/// ├── Background
/// ├── TitleBar
/// │   └── TitleText — "WiFi Connection"
/// ├── ConnectionPanel
/// │   ├── IpLabel + IpInput
/// │   ├── PortLabel + PortInput
/// │   ├── ConnectButton
/// │   └── StatusText
/// ├── SendPanel (ẩn khi chưa kết nối)
/// │   ├── MessageInput
/// │   ├── SendTextBtn + SendJsonBtn
/// │   └── LastSentText
/// └── LogPanel
///     └── LogText (ScrollView)
/// </summary>
public class WifiCommUI : MonoBehaviour
{
    [Header("Connection")]
    [SerializeField] private TMP_InputField ipInput;
    [SerializeField] private TMP_InputField portInput;
    [SerializeField] private Button connectButton;
    [SerializeField] private TextMeshProUGUI connectButtonText;
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private Image statusDot;

    [Header("Send")]
    [SerializeField] private GameObject sendPanel;
    [SerializeField] private TMP_InputField messageInput;
    [SerializeField] private Button sendTextButton;
    [SerializeField] private Button sendJsonButton;
    [SerializeField] private Button sendImageButton;
    [SerializeField] private Button sendVideoButton;
    [SerializeField] private Button sendAudioButton;

    [Header("Log")]
    [SerializeField] private TextMeshProUGUI logText;
    [SerializeField] private ScrollRect logScrollRect;
    [SerializeField] private Button clearLogButton;

    // ───────────── Colors ─────────────
    private readonly Color connectedColor = new Color(0.3f, 0.81f, 0.31f, 1f);   // Green
    private readonly Color disconnectedColor = new Color(1f, 0.34f, 0.13f, 1f);   // Orange-Red
    private readonly Color connectingColor = new Color(1f, 0.76f, 0.03f, 1f);     // Yellow

    private WifiCommClient client;
    private ServerDiscoveryListener discovery;

    // ───────────── Unity Lifecycle ─────────────

    private void Start()
    {
        client = WifiCommClient.Instance;

        // Đăng ký events
        client.OnConnected += HandleConnected;
        client.OnDisconnected += HandleDisconnected;
        client.OnDataReceived += HandleDataReceived;
        client.OnDataSent += HandleDataSent;
        client.OnError += HandleError;

        // Đăng ký buttons
        connectButton.onClick.AddListener(OnConnectClicked);
        sendTextButton.onClick.AddListener(OnSendTextClicked);
        sendJsonButton.onClick.AddListener(OnSendJsonClicked);
        if (sendImageButton != null) sendImageButton.onClick.AddListener(OnSendImageClicked);
        if (sendVideoButton != null) sendVideoButton.onClick.AddListener(OnSendVideoClicked);
        if (sendAudioButton != null) sendAudioButton.onClick.AddListener(OnSendAudioClicked);
        clearLogButton.onClick.AddListener(OnClearLogClicked);

        // Default values
        if (string.IsNullOrEmpty(ipInput.text))
            ipInput.text = "192.168.43.1";
        if (string.IsNullOrEmpty(portInput.text))
            portInput.text = CommConstants.DEFAULT_PORT.ToString();

        // Initial state
        UpdateUI(false);
        AppendLog("Đang tự động tìm server trên mạng LAN...");

        // Bắt đầu auto-discovery
        discovery = ServerDiscoveryListener.Instance;
        discovery.OnServerFound += HandleServerFound;
        discovery.StartListening();
    }

    private void OnDestroy()
    {
        if (client != null)
        {
            client.OnConnected -= HandleConnected;
            client.OnDisconnected -= HandleDisconnected;
            client.OnDataReceived -= HandleDataReceived;
            client.OnDataSent -= HandleDataSent;
            client.OnError -= HandleError;
        }

        if (discovery != null)
        {
            discovery.OnServerFound -= HandleServerFound;
        }
    }

    // ───────────── Button Handlers ─────────────

    private void OnConnectClicked()
    {
        if (client.IsConnected)
        {
            client.Disconnect();
        }
        else
        {
            string ip = ipInput.text.Trim();
            if (string.IsNullOrEmpty(ip))
            {
                AppendLog("⚠️ Vui lòng nhập IP server.");
                return;
            }

            if (!int.TryParse(portInput.text.Trim(), out int port))
            {
                AppendLog("⚠️ Port không hợp lệ.");
                return;
            }

            SetStatus("Đang kết nối...", connectingColor);
            connectButton.interactable = false;
            AppendLog($"🔄 Đang kết nối tới {ip}:{port}...");

            client.Connect(ip, port);
        }
    }

    private void OnSendTextClicked()
    {
        string text = messageInput.text.Trim();
        if (string.IsNullOrEmpty(text))
        {
            AppendLog("⚠️ Nhập nội dung cần gửi.");
            return;
        }

        var msg = CommMessage.CreateText(text);
        client.Send(msg);
        messageInput.text = "";
        AppendLog($"📤 [TEXT] {text}");
    }

    private void OnSendJsonClicked()
    {
        string text = messageInput.text.Trim();
        if (string.IsNullOrEmpty(text))
        {
            AppendLog("⚠️ Nhập nội dung JSON cần gửi.");
            return;
        }

        var msg = CommMessage.CreateJson(text);
        client.Send(msg);
        messageInput.text = "";
        AppendLog($"📤 [JSON] {text}");
    }

    private void OnClearLogClicked()
    {
        logText.text = "Log đã xoá.\n";
    }

    // ───────────── Media Send Handlers ─────────────

    private void OnSendImageClicked()
    {
        if (!client.IsConnected)
        {
            AppendLog("⚠️ Chưa kết nối.");
            return;
        }

        FilePicker.PickImage(path =>
        {
            if (string.IsNullOrEmpty(path))
            {
                AppendLog("📷 Đã huỷ chọn ảnh.");
                return;
            }
            SendFileFromPath(path, MessageType.IMAGE);
        });
    }

    private void OnSendVideoClicked()
    {
        if (!client.IsConnected)
        {
            AppendLog("⚠️ Chưa kết nối.");
            return;
        }

        FilePicker.PickVideo(path =>
        {
            if (string.IsNullOrEmpty(path))
            {
                AppendLog("🎬 Đã huỷ chọn video.");
                return;
            }
            SendFileFromPath(path, MessageType.VIDEO);
        });
    }

    private void OnSendAudioClicked()
    {
        if (!client.IsConnected)
        {
            AppendLog("⚠️ Chưa kết nối.");
            return;
        }

        FilePicker.PickAudio(path =>
        {
            if (string.IsNullOrEmpty(path))
            {
                AppendLog("🎵 Đã huỷ chọn audio.");
                return;
            }
            SendFileFromPath(path, MessageType.AUDIO);
        });
    }

    /// <summary>
    /// Đọc file từ path và gửi qua TCP.
    /// </summary>
    private void SendFileFromPath(string filePath, MessageType type)
    {
        try
        {
            if (!File.Exists(filePath))
            {
                AppendLog($"⚠️ File không tồn tại: {filePath}");
                return;
            }

            byte[] data = File.ReadAllBytes(filePath);
            string fileName = Path.GetFileName(filePath);
            string ext = Path.GetExtension(filePath).ToLower();

            // Xác định MIME type
            string mimeType = ext switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".bmp" => "image/bmp",
                ".gif" => "image/gif",
                ".webp" => "image/webp",
                ".mp4" => "video/mp4",
                ".avi" => "video/x-msvideo",
                ".mkv" => "video/x-matroska",
                ".mov" => "video/quicktime",
                ".mp3" => "audio/mpeg",
                ".wav" => "audio/wav",
                ".aac" => "audio/aac",
                ".ogg" => "audio/ogg",
                ".flac" => "audio/flac",
                ".m4a" => "audio/mp4",
                _ => "application/octet-stream"
            };

            CommMessage msg = type switch
            {
                MessageType.IMAGE => CommMessage.CreateImage(data, fileName, mimeType),
                MessageType.VIDEO => CommMessage.CreateVideo(data, fileName, mimeType),
                MessageType.AUDIO => CommMessage.CreateAudio(data, fileName, mimeType),
                _ => CommMessage.CreateFile(data, fileName, mimeType)
            };

            client.Send(msg);

            string emoji = type switch
            {
                MessageType.IMAGE => "📷",
                MessageType.VIDEO => "🎬",
                MessageType.AUDIO => "🎵",
                _ => "📁"
            };

            AppendLog($"📤 {emoji} [{type}] {fileName} ({FormatSize(data.Length)})");
        }
        catch (System.Exception e)
        {
            AppendLog($"⚠️ Lỗi gửi file: {e.Message}");
            Debug.LogError($"[WifiComm] Lỗi gửi file: {e}");
        }
    }

    // ───────────── Event Handlers ─────────────

    private void HandleConnected()
    {
        // Dừng discovery khi đã kết nối thành công
        if (discovery != null && discovery.IsListening)
            discovery.StopListening();

        UpdateUI(true);
        AppendLog($"✅ Đã kết nối tới {client.ServerIp}:{client.ServerPort}");
    }

    private void HandleDisconnected(string reason)
    {
        UpdateUI(false);
        AppendLog($"❌ Ngắt kết nối: {reason}");

        // Bật lại auto-discovery để tự tìm server
        if (discovery != null && !discovery.IsListening)
        {
            discovery.StartListening();
            AppendLog("🔄 Đang tự động tìm lại server...");
        }
    }

    /// <summary>Callback khi UDP discovery tìm thấy server.</summary>
    private void HandleServerFound(string ip, int port)
    {
        // Nếu đã kết nối rồi thì bỏ qua
        if (client.IsConnected) return;

        AppendLog($"📡 Phát hiện server: {ip}:{port} — Đang tự động kết nối...");

        // Điền IP/Port lên UI
        ipInput.text = ip;
        portInput.text = port.ToString();

        // Tự động kết nối
        SetStatus("Đang kết nối...", connectingColor);
        connectButton.interactable = false;
        client.Connect(ip, port);
    }

    private void HandleDataReceived(CommMessage message)
    {
        string preview;
        switch (message.Type)
        {
            case MessageType.JSON:
            case MessageType.TEXT:
                preview = message.DataAsString;
                if (preview.Length > 200)
                    preview = preview.Substring(0, 200) + "...";
                break;
            case MessageType.IMAGE:
                {
                    string imgName = message.GetMeta("fileName") ?? $"image_{System.DateTime.Now:yyyyMMdd_HHmmss}.jpg";
                    string imgPath = SaveReceivedFile(imgName, message.Data);
                    preview = $"Ảnh: {imgName} ({FormatSize(message.DataSize)})";
                    if (imgPath != null)
                        preview += $"\n    → Đã lưu: {imgPath}";
                }
                break;
            case MessageType.VIDEO:
                {
                    string vidName = message.GetMeta("fileName") ?? $"video_{System.DateTime.Now:yyyyMMdd_HHmmss}.mp4";
                    string vidPath = SaveReceivedFile(vidName, message.Data);
                    preview = $"Video: {vidName} ({FormatSize(message.DataSize)})";
                    if (vidPath != null)
                        preview += $"\n    → Đã lưu: {vidPath}";
                }
                break;
            case MessageType.FILE:
                {
                    string fileName = message.GetMeta("fileName") ?? "unknown";
                    string filePath = SaveReceivedFile(fileName, message.Data);
                    preview = $"File: {fileName} ({FormatSize(message.DataSize)})";
                    if (filePath != null)
                        preview += $"\n    → Đã lưu: {filePath}";
                }
                break;
            case MessageType.AUDIO:
                {
                    string audName = message.GetMeta("fileName") ?? $"audio_{System.DateTime.Now:yyyyMMdd_HHmmss}.mp3";
                    string audPath = SaveReceivedFile(audName, message.Data);
                    preview = $"Audio: {audName} ({FormatSize(message.DataSize)})";
                    if (audPath != null)
                        preview += $"\n    → Đã lưu: {audPath}";
                }
                break;
            case MessageType.ACK:
                preview = $"ACK for: {message.GetMeta("ackFor")}";
                break;
            default:
                preview = $"{message.DataSize} bytes";
                break;
        }

        AppendLog($"📥 [{message.Type}] {preview}");
    }

    /// <summary>
    /// Lưu file nhận được vào thư mục WifiComm_Received.
    /// </summary>
    private string SaveReceivedFile(string fileName, byte[] data)
    {
        if (data == null || data.Length == 0) return null;

        try
        {
            string dir = System.IO.Path.Combine(Application.persistentDataPath, "WifiComm_Received");
            if (!System.IO.Directory.Exists(dir))
                System.IO.Directory.CreateDirectory(dir);

            string filePath = System.IO.Path.Combine(dir, fileName);

            // Tránh ghi đè file cùng tên
            if (System.IO.File.Exists(filePath))
            {
                string nameNoExt = System.IO.Path.GetFileNameWithoutExtension(fileName);
                string ext = System.IO.Path.GetExtension(fileName);
                string timestamp = System.DateTime.Now.ToString("HHmmss");
                filePath = System.IO.Path.Combine(dir, $"{nameNoExt}_{timestamp}{ext}");
            }

            System.IO.File.WriteAllBytes(filePath, data);
            Debug.Log($"[WifiComm] Đã lưu file: {filePath} ({data.Length} bytes)");
            return filePath;
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[WifiComm] Lỗi lưu file: {e.Message}");
            return null;
        }
    }

    private void HandleDataSent(CommMessage message)
    {
        // Log đã ghi khi nhấn gửi
    }

    private void HandleError(string error)
    {
        connectButton.interactable = true;
        AppendLog($"⚠️ Lỗi: {error}");
    }

    // ───────────── UI Helpers ─────────────

    private void UpdateUI(bool connected)
    {
        connectButton.interactable = true;

        if (connected)
        {
            SetStatus("Đã kết nối", connectedColor);
            connectButtonText.text = "Ngắt kết nối";
            sendPanel.SetActive(true);
            ipInput.interactable = false;
            portInput.interactable = false;
        }
        else
        {
            SetStatus("Chưa kết nối", disconnectedColor);
            connectButtonText.text = "Kết nối";
            sendPanel.SetActive(false);
            ipInput.interactable = true;
            portInput.interactable = true;
        }
    }

    private void SetStatus(string text, Color dotColor)
    {
        statusText.text = text;
        if (statusDot != null)
            statusDot.color = dotColor;
    }

    private void AppendLog(string message)
    {
        string time = System.DateTime.Now.ToString("HH:mm:ss");
        logText.text += $"[{time}] {message}\n";

        // Auto-scroll xuống dưới
        Canvas.ForceUpdateCanvases();
        logScrollRect.verticalNormalizedPosition = 0f;
    }

    private string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024):F1} MB";
        return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
    }
}

using UnityEngine;
using WifiComm;
using System.IO;
using System.Collections.Generic;

/// <summary>
/// Test GUI cho WiFi Communication — dùng IMGUI (OnGUI).
/// Không cần Canvas, không cần Scene Setup.
/// 
/// Cách dùng:
///   1. Tạo Empty GameObject
///   2. Attach script này
///   3. Play → GUI tự hiện
/// </summary>
public class WifiCommTestGUI : MonoBehaviour
{
    // ───────────── State ─────────────
    private WifiCommClient client;
    private ServerDiscoveryListener discovery;

    private string ipAddress = "192.168.43.1";
    private string port = "9876";
    private string messageText = "";
    private string statusMessage = "Chưa kết nối";
    private Color statusColor = Color.red;

    // Log
    private List<string> logLines = new List<string>();
    private Vector2 logScroll = Vector2.zero;
    private const int MAX_LOG_LINES = 200;

    // GUI layout
    private bool showSendPanel = false;
    private GUIStyle headerStyle;
    private GUIStyle logStyle;
    private GUIStyle statusStyle;
    private GUIStyle buttonStyle;
    private bool stylesInited = false;

    // ───────────── Lifecycle ─────────────

    private void Start()
    {
        client = WifiCommClient.Instance;

        client.OnConnected += () =>
        {
            showSendPanel = true;
            statusMessage = "✅ Đã kết nối: " + client.ServerIp + ":" + client.ServerPort;
            statusColor = Color.green;
            AppendLog("✅ Đã kết nối tới " + client.ServerIp + ":" + client.ServerPort);

            // Dừng discovery
            if (discovery != null && discovery.IsListening)
                discovery.StopListening();
        };

        client.OnDisconnected += (reason) =>
        {
            showSendPanel = false;
            statusMessage = "❌ Ngắt kết nối";
            statusColor = Color.red;
            AppendLog("❌ Ngắt kết nối: " + reason);

            // Bật lại discovery
            if (discovery != null && !discovery.IsListening)
            {
                discovery.StartListening();
                AppendLog("🔄 Đang tự động tìm lại server...");
            }
        };

        client.OnDataReceived += HandleDataReceived;

        client.OnDataSent += (msg) =>
        {
            // đã log khi gửi
        };

        client.OnError += (error) =>
        {
            AppendLog("⚠️ Lỗi: " + error);
        };

        // Discovery
        discovery = ServerDiscoveryListener.Instance;
        if (discovery != null)
        {
            discovery.OnServerFound += HandleServerFound;

            if (!discovery.IsListening)
                discovery.StartListening();

            AppendLog("📡 Discovery đang chạy...");
        }

        AppendLog("🚀 WiFi Comm Test GUI sẵn sàng.");
    }

    private void OnDestroy()
    {
        if (client != null)
        {
            client.OnConnected -= null;
            client.OnDisconnected -= null;
            client.OnDataReceived -= HandleDataReceived;
            client.OnDataSent -= null;
            client.OnError -= null;
        }

        if (discovery != null)
        {
            discovery.OnServerFound -= HandleServerFound;
        }
    }

    // ───────────── IMGUI ─────────────

    private void InitStyles()
    {
        if (stylesInited) return;
        stylesInited = true;

        headerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        headerStyle.normal.textColor = Color.white;

        logStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            wordWrap = true,
            richText = true
        };
        logStyle.normal.textColor = new Color(0.85f, 0.85f, 0.85f);

        statusStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };

        buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold
        };
    }

    private void OnGUI()
    {
        InitStyles();

        float panelWidth = Mathf.Min(460, Screen.width - 40);
        float panelX = (Screen.width - panelWidth) / 2f;
        float y = 20;

        // Background overlay
        GUI.Box(new Rect(panelX - 10, 10, panelWidth + 20, Screen.height - 20), "");

        // ═══ Header ═══
        GUI.Label(new Rect(panelX, y, panelWidth, 30), "📡 WiFi Comm Test", headerStyle);
        y += 35;

        // ═══ Connection Panel ═══
        GUI.Box(new Rect(panelX, y, panelWidth, 130), "");
        y += 8;

        GUI.Label(new Rect(panelX + 10, y, 60, 25), "IP:");
        ipAddress = GUI.TextField(new Rect(panelX + 55, y, panelWidth - 65, 25), ipAddress);
        y += 30;

        GUI.Label(new Rect(panelX + 10, y, 60, 25), "Port:");
        port = GUI.TextField(new Rect(panelX + 55, y, 100, 25), port);
        y += 30;

        // Status
        statusStyle.normal.textColor = statusColor;
        GUI.Label(new Rect(panelX + 10, y, panelWidth - 20, 25), statusMessage, statusStyle);
        y += 28;

        // Connect / Disconnect button
        string btnText = client != null && client.IsConnected ? "🔌 Ngắt kết nối" : "🔗 Kết nối";
        if (GUI.Button(new Rect(panelX + 10, y, panelWidth - 20, 30), btnText, buttonStyle))
        {
            OnConnectClicked();
        }
        y += 40;

        // ═══ Send Panel ═══
        if (showSendPanel)
        {
            GUI.Box(new Rect(panelX, y, panelWidth, 220), "");
            y += 8;

            GUI.Label(new Rect(panelX + 10, y, panelWidth - 20, 20), "📝 Gửi tin nhắn:");
            y += 22;

            messageText = GUI.TextField(new Rect(panelX + 10, y, panelWidth - 20, 25), messageText);
            y += 30;

            // Text + JSON buttons
            float halfW = (panelWidth - 30) / 2f;
            if (GUI.Button(new Rect(panelX + 10, y, halfW, 30), "📤 Gửi Text"))
                OnSendTextClicked();
            if (GUI.Button(new Rect(panelX + 15 + halfW, y, halfW, 30), "📤 Gửi JSON"))
                OnSendJsonClicked();
            y += 35;

            // Media buttons
            float thirdW = (panelWidth - 40) / 3f;
            if (GUI.Button(new Rect(panelX + 10, y, thirdW, 30), "📷 Gửi Ảnh"))
                OnSendImageClicked();
            if (GUI.Button(new Rect(panelX + 15 + thirdW, y, thirdW, 30), "🎬 Gửi Video"))
                OnSendVideoClicked();
            if (GUI.Button(new Rect(panelX + 20 + thirdW * 2, y, thirdW, 30), "🎵 Gửi Audio"))
                OnSendAudioClicked();
            y += 35;

            // Separator
            GUI.Label(new Rect(panelX + 10, y, panelWidth - 20, 20), "── hoặc nhập path thủ công ──");
            y += 22;

            // Manual path send
            float sendBtnW = 80;
            if (GUI.Button(new Rect(panelX + panelWidth - sendBtnW - 10, y, sendBtnW, 25), "Gửi File"))
                OnSendManualPath();
            y += 35;
        }

        // ═══ Log Panel ═══
        float logHeight = Screen.height - y - 50;
        if (logHeight < 100) logHeight = 100;

        GUI.Box(new Rect(panelX, y, panelWidth, logHeight + 30), "");
        y += 5;

        // Log header
        GUI.Label(new Rect(panelX + 10, y, panelWidth / 2f, 22), "📋 Log:");
        if (GUI.Button(new Rect(panelX + panelWidth - 70, y, 60, 22), "Xoá"))
        {
            logLines.Clear();
        }
        y += 25;

        // Log content (scrollable)
        Rect logArea = new Rect(panelX + 5, y, panelWidth - 10, logHeight);
        string logContent = string.Join("\n", logLines);
        float contentHeight = logStyle.CalcHeight(new GUIContent(logContent), panelWidth - 30);
        if (contentHeight < logHeight) contentHeight = logHeight;

        logScroll = GUI.BeginScrollView(logArea, logScroll, new Rect(0, 0, panelWidth - 30, contentHeight));
        GUI.Label(new Rect(0, 0, panelWidth - 30, contentHeight), logContent, logStyle);
        GUI.EndScrollView();
    }

    // ───────────── Actions ─────────────

    private void OnConnectClicked()
    {
        if (client == null) return;

        if (client.IsConnected)
        {
            client.Disconnect();
        }
        else
        {
            string ip = ipAddress.Trim();
            if (string.IsNullOrEmpty(ip))
            {
                AppendLog("⚠️ Nhập IP server.");
                return;
            }

            if (!int.TryParse(port.Trim(), out int p))
            {
                AppendLog("⚠️ Port không hợp lệ.");
                return;
            }

            statusMessage = "Đang kết nối...";
            statusColor = Color.yellow;
            AppendLog($"🔄 Đang kết nối tới {ip}:{p}...");
            client.Connect(ip, p);
        }
    }

    private void OnSendTextClicked()
    {
        string text = messageText.Trim();
        if (string.IsNullOrEmpty(text))
        {
            AppendLog("⚠️ Nhập nội dung.");
            return;
        }

        client.Send(CommMessage.CreateText(text));
        AppendLog($"📤 [TEXT] {text}");
        messageText = "";
    }

    private void OnSendJsonClicked()
    {
        string text = messageText.Trim();
        if (string.IsNullOrEmpty(text))
        {
            AppendLog("⚠️ Nhập JSON.");
            return;
        }

        client.Send(CommMessage.CreateJson(text));
        AppendLog($"📤 [JSON] {text}");
        messageText = "";
    }

    private void OnSendImageClicked()
    {
        if (!client.IsConnected) { AppendLog("⚠️ Chưa kết nối."); return; }

        FilePicker.PickImage(path =>
        {
            if (string.IsNullOrEmpty(path)) { AppendLog("📷 Đã huỷ."); return; }
            SendFileFromPath(path, MessageType.IMAGE);
        });
    }

    private void OnSendVideoClicked()
    {
        if (!client.IsConnected) { AppendLog("⚠️ Chưa kết nối."); return; }

        FilePicker.PickVideo(path =>
        {
            if (string.IsNullOrEmpty(path)) { AppendLog("🎬 Đã huỷ."); return; }
            SendFileFromPath(path, MessageType.VIDEO);
        });
    }

    private void OnSendAudioClicked()
    {
        if (!client.IsConnected) { AppendLog("⚠️ Chưa kết nối."); return; }

        FilePicker.PickAudio(path =>
        {
            if (string.IsNullOrEmpty(path)) { AppendLog("🎵 Đã huỷ."); return; }
            SendFileFromPath(path, MessageType.AUDIO);
        });
    }

    private void OnSendManualPath()
    {
        string path = messageText.Trim();
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            AppendLog("⚠️ Nhập path hợp lệ vào ô nhập liệu.");
            return;
        }

        // Auto detect type từ extension
        string ext = Path.GetExtension(path).ToLower();
        MessageType type;
        if (ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".bmp" || ext == ".gif" || ext == ".webp")
            type = MessageType.IMAGE;
        else if (ext == ".mp4" || ext == ".avi" || ext == ".mkv" || ext == ".mov")
            type = MessageType.VIDEO;
        else if (ext == ".mp3" || ext == ".wav" || ext == ".aac" || ext == ".ogg" || ext == ".flac" || ext == ".m4a")
            type = MessageType.AUDIO;
        else
            type = MessageType.FILE;

        SendFileFromPath(path, type);
        messageText = "";
    }

    // ───────────── File Send ─────────────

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
            AppendLog($"⚠️ Lỗi gửi: {e.Message}");
            Debug.LogError($"[WifiComm] Lỗi gửi file: {e}");
        }
    }

    // ───────────── Event Handlers ─────────────

    private void HandleServerFound(string ip, int serverPort)
    {
        if (client.IsConnected) return;

        AppendLog($"📡 Phát hiện server: {ip}:{serverPort} — Tự kết nối...");

        ipAddress = ip;
        port = serverPort.ToString();
        statusMessage = "Đang kết nối...";
        statusColor = Color.yellow;
        client.Connect(ip, serverPort);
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
                        preview += $"\n    → Lưu: {imgPath}";
                }
                break;
            case MessageType.VIDEO:
                {
                    string vidName = message.GetMeta("fileName") ?? $"video_{System.DateTime.Now:yyyyMMdd_HHmmss}.mp4";
                    string vidPath = SaveReceivedFile(vidName, message.Data);
                    preview = $"Video: {vidName} ({FormatSize(message.DataSize)})";
                    if (vidPath != null)
                        preview += $"\n    → Lưu: {vidPath}";
                }
                break;
            case MessageType.AUDIO:
                {
                    string audName = message.GetMeta("fileName") ?? $"audio_{System.DateTime.Now:yyyyMMdd_HHmmss}.mp3";
                    string audPath = SaveReceivedFile(audName, message.Data);
                    preview = $"Audio: {audName} ({FormatSize(message.DataSize)})";
                    if (audPath != null)
                        preview += $"\n    → Lưu: {audPath}";
                }
                break;
            case MessageType.FILE:
                {
                    string fn = message.GetMeta("fileName") ?? "unknown";
                    string fPath = SaveReceivedFile(fn, message.Data);
                    preview = $"File: {fn} ({FormatSize(message.DataSize)})";
                    if (fPath != null)
                        preview += $"\n    → Lưu: {fPath}";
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

    // ───────────── Helpers ─────────────

    private string SaveReceivedFile(string fileName, byte[] data)
    {
        if (data == null || data.Length == 0) return null;

        try
        {
            string dir = Path.Combine(Application.persistentDataPath, "WifiComm_Received");
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            string filePath = Path.Combine(dir, fileName);

            if (File.Exists(filePath))
            {
                string nameNoExt = Path.GetFileNameWithoutExtension(fileName);
                string ext = Path.GetExtension(fileName);
                string timestamp = System.DateTime.Now.ToString("HHmmss");
                filePath = Path.Combine(dir, $"{nameNoExt}_{timestamp}{ext}");
            }

            File.WriteAllBytes(filePath, data);
            Debug.Log($"[WifiComm] Đã lưu: {filePath} ({data.Length} bytes)");
            return filePath;
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[WifiComm] Lỗi lưu file: {e.Message}");
            return null;
        }
    }

    private void AppendLog(string msg)
    {
        string time = System.DateTime.Now.ToString("HH:mm:ss");
        logLines.Add($"[{time}] {msg}");

        if (logLines.Count > MAX_LOG_LINES)
            logLines.RemoveAt(0);

        // Auto scroll to bottom
        logScroll.y = float.MaxValue;
    }

    private string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024):F1} MB";
        return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
    }
}

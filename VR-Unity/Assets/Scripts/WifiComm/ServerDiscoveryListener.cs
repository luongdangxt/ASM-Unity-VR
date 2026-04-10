using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace WifiComm
{
    /// <summary>
    /// Lắng nghe UDP beacon từ Android Server để tự động phát hiện.
    /// 
    /// Cơ chế: Dùng 1 UDP socket DUY NHẤT (port 9877) để:
    /// 1. GỬI search request "WIFICOMM_CLIENT_SEARCH" → broadcast:9877 mỗi 2 giây
    /// 2. NHẬN response "WIFICOMM_SERVER|<port>" từ Android trên cùng socket
    /// 
    /// Vì gửi và nhận trên CÙNG 1 socket, Windows Firewall sẽ tự tạo "pinhole"
    /// cho phép response quay lại → giải quyết vấn đề firewall chặn incoming UDP.
    /// 
    /// Android side lắng nghe trên port 9877, nhận search request,
    /// và unicast trả lời về IP + port nguồn của Unity.
    /// </summary>
    public class ServerDiscoveryListener : MonoBehaviour
    {
        // ───────────── Singleton ─────────────
        private static ServerDiscoveryListener _instance;
        public static ServerDiscoveryListener Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("[ServerDiscoveryListener]");
                    _instance = go.AddComponent<ServerDiscoveryListener>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }

        // ───────────── Constants ─────────────
        /// <summary>Port UDP duy nhất — dùng để cả gửi search lẫn nhận response</summary>
        public const int DISCOVERY_PORT = 9877;
        
        public const string BEACON_PREFIX = "WIFICOMM_SERVER";
        public const string SEARCH_PREFIX = "WIFICOMM_CLIENT_SEARCH";

        /// <summary>Khoảng cách giữa mỗi lần gửi search request (ms)</summary>
        private const int SEARCH_INTERVAL = 2000;

        // ───────────── Events ─────────────
        /// <summary>Gọi trên Main Thread khi phát hiện server. (ip, tcpPort)</summary>
        public event Action<string, int> OnServerFound;

        // ───────────── State ─────────────
        public bool IsListening { get; private set; }
        public string LastFoundIp { get; private set; }
        public int LastFoundPort { get; private set; }

        private UdpClient _udpClient;
        private Thread _listenThread;
        private Thread _searchThread;
        private volatile bool _shouldListen;

        private readonly System.Collections.Concurrent.ConcurrentQueue<Action> _mainThreadQueue
            = new System.Collections.Concurrent.ConcurrentQueue<Action>();

        // ───────────── Unity Lifecycle ─────────────

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            while (_mainThreadQueue.TryDequeue(out Action action))
            {
                try { action?.Invoke(); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        private void OnDestroy()
        {
            StopListening();
            if (_instance == this) _instance = null;
        }

        // ───────────── Public API ─────────────

        /// <summary>Bắt đầu discovery: lắng nghe beacon + gửi search request.</summary>
        public void StartListening()
        {
            if (IsListening) return;

            _shouldListen = true;
            IsListening = true;

            // Reset last found để cho phép tìm lại
            LastFoundIp = null;
            LastFoundPort = 0;

            // Thread 1: Lắng nghe response trên port 9877 (cùng socket sẽ dùng để gửi)
            _listenThread = new Thread(ListenLoop)
            {
                IsBackground = true,
                Name = "ServerDiscovery-Listen"
            };
            _listenThread.Start();

            // Thread 2: Gửi search request qua broadcast trên cùng socket
            // (delay 500ms để listenThread kịp tạo socket)
            _searchThread = new Thread(SearchLoop)
            {
                IsBackground = true,
                Name = "ServerDiscovery-Search"
            };
            _searchThread.Start();

            Debug.Log($"[Discovery] Bắt đầu discovery trên port {DISCOVERY_PORT} (gửi search + nhận response trên cùng socket)");
        }

        /// <summary>Dừng lắng nghe.</summary>
        public void StopListening()
        {
            _shouldListen = false;
            IsListening = false;

            try { _udpClient?.Close(); } catch { /* ignore */ }
            _udpClient = null;

            Debug.Log("[Discovery] Đã dừng discovery.");
        }

        // ───────────── Listen Loop ─────────────
        // Tạo socket trên port 9877 và lắng nghe mọi UDP packet đến

        private void ListenLoop()
        {
            try
            {
                // Tạo socket trên port 9877 — dùng chung cho cả gửi và nhận
                _udpClient = new UdpClient();
                _udpClient.Client.SetSocketOption(
                    SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _udpClient.Client.Bind(new IPEndPoint(IPAddress.Any, DISCOVERY_PORT));
                _udpClient.EnableBroadcast = true;

                IPEndPoint remoteEP = new IPEndPoint(IPAddress.Any, 0);

                Debug.Log($"[Discovery] Socket bound to port {DISCOVERY_PORT}, đang lắng nghe...");

                while (_shouldListen)
                {
                    try
                    {
                        byte[] data = _udpClient.Receive(ref remoteEP);
                        string message = Encoding.UTF8.GetString(data);

                        // Bỏ qua packet từ chính mình (search request)
                        if (message.Trim() == SEARCH_PREFIX) continue;

                        Debug.Log($"[Discovery] Nhận UDP từ {remoteEP}: \"{message}\"");

                        // Parse beacon: "WIFICOMM_SERVER|9876"
                        if (message.StartsWith(BEACON_PREFIX + "|"))
                        {
                            string[] parts = message.Split('|');
                            if (parts.Length >= 2 && int.TryParse(parts[1], out int tcpPort))
                            {
                                string serverIp = remoteEP.Address.ToString();
                                HandleServerFound(serverIp, tcpPort);
                            }
                        }
                    }
                    catch (SocketException)
                    {
                        if (_shouldListen)
                            Thread.Sleep(500);
                    }
                }
            }
            catch (Exception e)
            {
                if (_shouldListen)
                    Debug.LogError("[Discovery] Lỗi listen: " + e.Message);
            }

            Debug.Log("[Discovery] Listen loop đã kết thúc.");
        }

        // ───────────── Search Loop ─────────────
        // Gửi "WIFICOMM_CLIENT_SEARCH" broadcast qua CÙNG socket (port 9877)
        // → Android nhận trên port 9877, trả lời unicast về IP:9877 của Unity
        // → Windows Firewall cho phép vì response đi qua cùng "conversation"

        private void SearchLoop()
        {
            // Đợi listenThread tạo xong socket
            Thread.Sleep(500);

            byte[] searchData = Encoding.UTF8.GetBytes(SEARCH_PREFIX);

            while (_shouldListen)
            {
                try
                {
                    if (_udpClient != null)
                    {
                        // Gửi broadcast search request TỪ port 9877
                        _udpClient.Send(searchData, searchData.Length,
                            new IPEndPoint(IPAddress.Broadcast, DISCOVERY_PORT));

                        Debug.Log($"[Discovery] Gửi search request → broadcast:{DISCOVERY_PORT}");
                    }
                }
                catch (Exception ex)
                {
                    if (_shouldListen)
                        Debug.LogWarning("[Discovery] Lỗi gửi search: " + ex.Message);
                }

                Thread.Sleep(SEARCH_INTERVAL);
            }

            Debug.Log("[Discovery] Search loop đã kết thúc.");
        }

        // ───────────── Helper ─────────────

        private void HandleServerFound(string serverIp, int tcpPort)
        {
            if (serverIp != LastFoundIp || tcpPort != LastFoundPort)
            {
                LastFoundIp = serverIp;
                LastFoundPort = tcpPort;

                Debug.Log($"[Discovery] ✅ Phát hiện server: {serverIp}:{tcpPort}");

                _mainThreadQueue.Enqueue(() =>
                {
                    OnServerFound?.Invoke(serverIp, tcpPort);
                });
            }
        }
    }
}

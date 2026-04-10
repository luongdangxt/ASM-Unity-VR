using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;

namespace WifiComm
{
    /// <summary>
    /// TCP Client cho Unity — kết nối tới Android Server.
    ///
    /// Sử dụng:
    ///   var client = WifiCommClient.Instance;
    ///   client.OnConnected    += () => Debug.Log("Connected!");
    ///   client.OnDisconnected += reason => Debug.Log("Disconnected: " + reason);
    ///   client.OnDataReceived += msg  => Debug.Log("Received: " + msg.DataAsString);
    ///   client.OnError        += err  => Debug.LogError(err);
    ///   client.Connect("192.168.43.1", 9876);
    ///   client.Send(CommMessage.CreateText("Hello from Unity!"));
    /// </summary>
    public class WifiCommClient : MonoBehaviour
    {
        // ───────────── Singleton ─────────────
        private static WifiCommClient _instance;
        public static WifiCommClient Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("[WifiCommClient]");
                    _instance = go.AddComponent<WifiCommClient>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }

        // ───────────── Events (Main Thread) ─────────────
        public event Action OnConnected;
        public event Action<string> OnDisconnected;
        public event Action<CommMessage> OnDataReceived;
        public event Action<CommMessage> OnDataSent;
        public event Action<string> OnError;

        // ───────────── State ─────────────
        public bool IsConnected { get; private set; }
        public string ServerIp { get; private set; }
        public int ServerPort { get; private set; }

        private TcpClient _tcpClient;
        private NetworkStream _stream;
        private Thread _readThread;
        private volatile bool _isReading;

        // Queue để dispatch event sang main thread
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
            // Dispatch queued actions trên main thread
            while (_mainThreadQueue.TryDequeue(out Action action))
            {
                try { action?.Invoke(); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        private void OnDestroy()
        {
            Disconnect();
            if (_instance == this) _instance = null;
        }

        private void OnApplicationQuit()
        {
            Disconnect();
        }

        // ───────────── Public API ─────────────

        /// <summary>
        /// Kết nối tới Android Server theo IP và Port.
        /// Chạy trên background thread, callbacks trả về main thread.
        /// </summary>
        public void Connect(string ip, int port)
        {
            if (IsConnected)
            {
                Debug.LogWarning("[WifiCommClient] Đã kết nối rồi. Ngắt trước khi kết nối mới.");
                return;
            }

            ServerIp = ip;
            ServerPort = port;

            Debug.Log($"[WifiCommClient] Đang kết nối tới {ip}:{port}...");

            // Kết nối trên background thread
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    _tcpClient = new TcpClient();
                    var result = _tcpClient.BeginConnect(ip, port, null, null);
                    bool success = result.AsyncWaitHandle.WaitOne(CommConstants.CONNECTION_TIMEOUT);

                    if (!success || !_tcpClient.Connected)
                    {
                        _tcpClient?.Close();
                        _tcpClient = null;
                        EnqueueMainThread(() =>
                        {
                            Debug.LogError("[WifiCommClient] Kết nối timeout.");
                            OnError?.Invoke("Kết nối timeout tới " + ip + ":" + port);
                        });
                        return;
                    }

                    _tcpClient.EndConnect(result);
                    _tcpClient.NoDelay = true;
                    _stream = _tcpClient.GetStream();

                    IsConnected = true;

                    EnqueueMainThread(() =>
                    {
                        Debug.Log($"[WifiCommClient] Đã kết nối tới {ip}:{port}");
                        OnConnected?.Invoke();
                    });

                    // Bắt đầu đọc dữ liệu liên tục
                    StartReading();
                }
                catch (Exception e)
                {
                    Cleanup();
                    EnqueueMainThread(() =>
                    {
                        Debug.LogError("[WifiCommClient] Kết nối thất bại: " + e.Message);
                        OnError?.Invoke("Kết nối thất bại: " + e.Message);
                    });
                }
            });
        }

        /// <summary>Ngắt kết nối.</summary>
        public void Disconnect()
        {
            if (!IsConnected) return;

            Debug.Log("[WifiCommClient] Đang ngắt kết nối...");
            _isReading = false;
            IsConnected = false;
            Cleanup();

            EnqueueMainThread(() => OnDisconnected?.Invoke("Ngắt kết nối bởi người dùng"));
        }

        /// <summary>
        /// Gửi tin nhắn tới server. Chạy trên background thread.
        /// </summary>
        public void Send(CommMessage message)
        {
            if (!IsConnected || _stream == null)
            {
                EnqueueMainThread(() => OnError?.Invoke("Chưa kết nối. Không thể gửi dữ liệu."));
                return;
            }

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    lock (_stream)
                    {
                        MessageProtocol.WriteMessage(_stream, message);
                    }

                    EnqueueMainThread(() =>
                    {
                        Debug.Log($"[WifiCommClient] Đã gửi: {message.Type} ({message.DataSize} bytes)");
                        OnDataSent?.Invoke(message);
                    });
                }
                catch (Exception e)
                {
                    EnqueueMainThread(() =>
                    {
                        Debug.LogError("[WifiCommClient] Lỗi gửi: " + e.Message);
                        OnError?.Invoke("Lỗi gửi: " + e.Message);
                    });
                    HandleConnectionLost("Lỗi gửi dữ liệu");
                }
            });
        }

        // ───────────── Reading Loop ─────────────

        private void StartReading()
        {
            _isReading = true;

            _readThread = new Thread(() =>
            {
                Debug.Log("[WifiCommClient] Bắt đầu đọc dữ liệu...");

                while (_isReading && IsConnected)
                {
                    try
                    {
                        CommMessage message = MessageProtocol.ReadMessage(_stream);

                        if (message == null)
                        {
                            HandleConnectionLost("Server đã ngắt kết nối");
                            break;
                        }

                        EnqueueMainThread(() =>
                        {
                            Debug.Log($"[WifiCommClient] Nhận: {message.Type} ({message.DataSize} bytes)");
                            OnDataReceived?.Invoke(message);
                        });
                    }
                    catch (Exception e)
                    {
                        if (_isReading)
                        {
                            Debug.LogError("[WifiCommClient] Lỗi đọc: " + e.Message);
                            HandleConnectionLost("Lỗi đọc: " + e.Message);
                        }
                        break;
                    }
                }

                Debug.Log("[WifiCommClient] Dừng đọc dữ liệu.");
            })
            {
                IsBackground = true,
                Name = "WifiCommClient-Reader"
            };

            _readThread.Start();
        }

        private void HandleConnectionLost(string reason)
        {
            if (!IsConnected) return;

            _isReading = false;
            IsConnected = false;
            Cleanup();

            EnqueueMainThread(() =>
            {
                Debug.LogWarning("[WifiCommClient] Mất kết nối: " + reason);
                OnDisconnected?.Invoke(reason);
            });
        }

        // ───────────── Cleanup ─────────────

        private void Cleanup()
        {
            try { _stream?.Close(); }   catch { /* ignore */ }
            try { _tcpClient?.Close(); } catch { /* ignore */ }

            _stream = null;
            _tcpClient = null;
        }

        // ───────────── Main Thread Dispatch ─────────────

        private void EnqueueMainThread(Action action)
        {
            _mainThreadQueue.Enqueue(action);
        }
    }
}

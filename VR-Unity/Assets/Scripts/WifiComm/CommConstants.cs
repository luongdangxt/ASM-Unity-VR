namespace WifiComm
{
    /// <summary>
    /// Hằng số cho module WiFi Communication — đồng bộ với Java CommConstants.
    /// </summary>
    public static class CommConstants
    {
        /// <summary>Port mặc định cho TCP Server</summary>
        public const int DEFAULT_PORT = 9876;

        /// <summary>Kích thước buffer đọc (64 KB)</summary>
        public const int BUFFER_SIZE = 64 * 1024;

        /// <summary>Kích thước tối đa 1 message (500 MB)</summary>
        public const long MAX_MESSAGE_SIZE = 500L * 1024 * 1024;

        /// <summary>Timeout kết nối (ms)</summary>
        public const int CONNECTION_TIMEOUT = 10_000;

        /// <summary>Timeout đọc dữ liệu (ms)</summary>
        public const int READ_TIMEOUT = 30_000;

        /// <summary>Header size: type(1) + dataLen(4) + metaLen(4) = 9 bytes</summary>
        public const int HEADER_SIZE = 9;
    }
}

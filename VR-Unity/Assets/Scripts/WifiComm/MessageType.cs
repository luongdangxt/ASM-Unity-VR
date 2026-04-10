namespace WifiComm
{
    /// <summary>
    /// Loại tin nhắn truyền qua TCP Socket.
    /// Mỗi loại có 1 byte code duy nhất — đồng bộ với Java MessageType.
    /// </summary>
    public enum MessageType : byte
    {
        /// <summary>Dữ liệu JSON (lệnh, trạng thái, metadata)</summary>
        JSON  = 0x01,

        /// <summary>Chuỗi text thuần</summary>
        TEXT  = 0x02,

        /// <summary>Ảnh (JPEG, PNG, …)</summary>
        IMAGE = 0x03,

        /// <summary>Video (MP4, …)</summary>
        VIDEO = 0x04,

        /// <summary>File binary bất kỳ</summary>
        FILE  = 0x05,

        /// <summary>Xác nhận đã nhận</summary>
        ACK   = 0x06,

        /// <summary>Audio (MP3, WAV, AAC, …)</summary>
        AUDIO = 0x07,

        /// <summary>Real-time microphone stream (PCM raw)</summary>
        MIC_STREAM = 0x08
    }
}

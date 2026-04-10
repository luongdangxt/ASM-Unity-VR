using System;
using System.Collections.Generic;
using System.Text;

namespace WifiComm
{
    /// <summary>
    /// Model đại diện cho 1 tin nhắn giao tiếp qua TCP Socket.
    /// Đồng bộ cấu trúc với Java CommMessage.
    /// </summary>
    public class CommMessage
    {
        public MessageType Type { get; }
        public byte[] Data { get; }
        public Dictionary<string, string> Metadata { get; }
        public long Timestamp { get; }

        public CommMessage(MessageType type, byte[] data, Dictionary<string, string> metadata = null)
        {
            Type = type;
            Data = data ?? Array.Empty<byte>();
            Metadata = metadata ?? new Dictionary<string, string>();
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        // ───────────── Factory methods ─────────────

        public static CommMessage CreateText(string text)
        {
            return new CommMessage(MessageType.TEXT, Encoding.UTF8.GetBytes(text));
        }

        public static CommMessage CreateJson(string json)
        {
            return new CommMessage(MessageType.JSON, Encoding.UTF8.GetBytes(json));
        }

        public static CommMessage CreateJsonWithAction(string action, string jsonData)
        {
            var meta = new Dictionary<string, string> { { "action", action } };
            return new CommMessage(MessageType.JSON, Encoding.UTF8.GetBytes(jsonData), meta);
        }

        public static CommMessage CreateImage(byte[] imageBytes, string fileName, string mimeType)
        {
            var meta = new Dictionary<string, string>
            {
                { "fileName", fileName },
                { "mimeType", mimeType }
            };
            return new CommMessage(MessageType.IMAGE, imageBytes, meta);
        }

        public static CommMessage CreateVideo(byte[] videoBytes, string fileName, string mimeType)
        {
            var meta = new Dictionary<string, string>
            {
                { "fileName", fileName },
                { "mimeType", mimeType }
            };
            return new CommMessage(MessageType.VIDEO, videoBytes, meta);
        }

        public static CommMessage CreateFile(byte[] fileBytes, string fileName, string mimeType)
        {
            var meta = new Dictionary<string, string>
            {
                { "fileName", fileName },
                { "mimeType", mimeType }
            };
            return new CommMessage(MessageType.FILE, fileBytes, meta);
        }

        public static CommMessage CreateAudio(byte[] audioBytes, string fileName, string mimeType)
        {
            var meta = new Dictionary<string, string>
            {
                { "fileName", fileName },
                { "mimeType", mimeType }
            };
            return new CommMessage(MessageType.AUDIO, audioBytes, meta);
        }

        public static CommMessage CreateAck(string messageId)
        {
            var meta = new Dictionary<string, string> { { "ackFor", messageId } };
            return new CommMessage(MessageType.ACK, Array.Empty<byte>(), meta);
        }

        // ───────────── Helpers ─────────────

        /// <summary>Lấy data dưới dạng string (cho JSON/TEXT).</summary>
        public string DataAsString =>
            Data == null || Data.Length == 0 ? "" : Encoding.UTF8.GetString(Data);

        /// <summary>Lấy giá trị metadata theo key.</summary>
        public string GetMeta(string key) =>
            Metadata.TryGetValue(key, out var value) ? value : null;

        /// <summary>Kích thước data (bytes).</summary>
        public int DataSize => Data?.Length ?? 0;

        public override string ToString() =>
            $"CommMessage{{type={Type}, dataSize={DataSize}, meta={Metadata.Count} keys, ts={Timestamp}}}";
    }
}

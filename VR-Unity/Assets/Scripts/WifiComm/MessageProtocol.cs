using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace WifiComm
{
    /// <summary>
    /// Xử lý encode/decode tin nhắn theo giao thức binary frame.
    /// Đồng bộ với Java MessageProtocol — sử dụng Big-Endian cho int.
    ///
    /// Frame format:
    /// ┌──────────┬──────────┬───────────┬─────────┬──────────────┐
    /// │ Type     │ DataLen  │ MetaLen   │ Meta    │ Data         │
    /// │ 1 byte   │ 4 bytes  │ 4 bytes   │ N bytes │ M bytes      │
    /// └──────────┴──────────┴───────────┴─────────┴──────────────┘
    /// </summary>
    public static class MessageProtocol
    {
        // ───────────── Write ─────────────

        /// <summary>
        /// Ghi (encode) CommMessage vào Stream — Big-Endian.
        /// </summary>
        public static void WriteMessage(Stream stream, CommMessage message)
        {
            // 1. Type (1 byte)
            stream.WriteByte((byte)message.Type);

            // 2. Data length (4 bytes BE)
            byte[] data = message.Data ?? Array.Empty<byte>();
            WriteInt32BE(stream, data.Length);

            // 3. Metadata → JSON → bytes
            string metaJson = DictToJson(message.Metadata);
            byte[] metaBytes = Encoding.UTF8.GetBytes(metaJson);
            WriteInt32BE(stream, metaBytes.Length);

            // 4. Write meta
            stream.Write(metaBytes, 0, metaBytes.Length);

            // 5. Write data (theo chunks nếu lớn)
            if (data.Length > 0)
            {
                int offset = 0;
                while (offset < data.Length)
                {
                    int chunkSize = Math.Min(CommConstants.BUFFER_SIZE, data.Length - offset);
                    stream.Write(data, offset, chunkSize);
                    offset += chunkSize;
                }
            }

            stream.Flush();
        }

        // ───────────── Read ─────────────

        /// <summary>
        /// Đọc (decode) CommMessage từ Stream — Big-Endian.
        /// Trả về null nếu stream kết thúc (ngắt kết nối bình thường).
        /// </summary>
        public static CommMessage ReadMessage(Stream stream)
        {
            // 1. Type (1 byte)
            int typeByte = stream.ReadByte();
            if (typeByte == -1)
                return null; // EOF — ngắt kết nối bình thường

            if (!Enum.IsDefined(typeof(MessageType), (byte)typeByte))
                throw new IOException($"MessageType không hợp lệ: 0x{typeByte:X2}");

            MessageType type = (MessageType)(byte)typeByte;

            // 2. Data length (4 bytes BE)
            int dataLen = ReadInt32BE(stream);
            if (dataLen < 0 || dataLen > CommConstants.MAX_MESSAGE_SIZE)
                throw new IOException($"Kích thước data không hợp lệ: {dataLen}");

            // 3. Meta length (4 bytes BE)
            int metaLen = ReadInt32BE(stream);
            if (metaLen < 0 || metaLen > CommConstants.BUFFER_SIZE)
                throw new IOException($"Kích thước meta không hợp lệ: {metaLen}");

            // 4. Read meta
            Dictionary<string, string> metadata = new Dictionary<string, string>();
            if (metaLen > 0)
            {
                byte[] metaBytes = ReadFully(stream, metaLen);
                string metaJson = Encoding.UTF8.GetString(metaBytes);
                try
                {
                    metadata = JsonToDictWrapper(metaJson);
                }
                catch (Exception)
                {
                    // Parse meta thất bại — vẫn tiếp tục đọc data
                }
            }

            // 5. Read data
            byte[] data = dataLen > 0 ? ReadFully(stream, dataLen) : Array.Empty<byte>();

            return new CommMessage(type, data, metadata);
        }

        // ───────────── Big-Endian Helpers ─────────────

        private static void WriteInt32BE(Stream stream, int value)
        {
            byte[] bytes = new byte[4];
            bytes[0] = (byte)((value >> 24) & 0xFF);
            bytes[1] = (byte)((value >> 16) & 0xFF);
            bytes[2] = (byte)((value >> 8) & 0xFF);
            bytes[3] = (byte)(value & 0xFF);
            stream.Write(bytes, 0, 4);
        }

        private static int ReadInt32BE(Stream stream)
        {
            byte[] bytes = ReadFully(stream, 4);
            return (bytes[0] << 24) | (bytes[1] << 16) | (bytes[2] << 8) | bytes[3];
        }

        /// <summary>
        /// Đọc chính xác count bytes từ stream (block cho đến khi đủ).
        /// </summary>
        private static byte[] ReadFully(Stream stream, int count)
        {
            byte[] buffer = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int read = stream.Read(buffer, offset, count - offset);
                if (read <= 0)
                    throw new IOException("Stream kết thúc bất ngờ khi đang đọc dữ liệu.");
                offset += read;
            }
            return buffer;
        }

        // ───────────── Minimal JSON Helpers ─────────────
        // Tránh phụ thuộc JSON library bên ngoài (Unity có thể dùng JsonUtility
        // nhưng nó không hỗ trợ Dictionary), nên dùng cách thủ công đơn giản.

        private static string DictToJson(Dictionary<string, string> dict)
        {
            if (dict == null || dict.Count == 0) return "{}";

            var sb = new StringBuilder("{");
            bool first = true;
            foreach (var kvp in dict)
            {
                if (!first) sb.Append(",");
                sb.Append($"\"{EscapeJson(kvp.Key)}\":\"{EscapeJson(kvp.Value)}\"");
                first = false;
            }
            sb.Append("}");
            return sb.ToString();
        }

        private static Dictionary<string, string> JsonToDictWrapper(string json)
        {
            // Sử dụng phương thức parse thủ công đơn giản
            return SimpleJsonToDict(json);
        }

        /// <summary>
        /// Parse JSON object đơn giản {"key":"value", ...} thành Dictionary.
        /// Chỉ hỗ trợ string values — đủ cho metadata.
        /// </summary>
        private static Dictionary<string, string> SimpleJsonToDict(string json)
        {
            var result = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(json)) return result;

            json = json.Trim();
            if (json.Length < 2 || json[0] != '{' || json[json.Length - 1] != '}')
                return result;

            // Bỏ { }
            string inner = json.Substring(1, json.Length - 2).Trim();
            if (string.IsNullOrEmpty(inner)) return result;

            int i = 0;
            while (i < inner.Length)
            {
                // Tìm key
                string key = ReadJsonString(inner, ref i);
                if (key == null) break;

                // Bỏ qua ':'
                SkipWhitespace(inner, ref i);
                if (i >= inner.Length || inner[i] != ':') break;
                i++; // bỏ ':'
                SkipWhitespace(inner, ref i);

                // Tìm value
                string value = ReadJsonString(inner, ref i);
                if (value == null) break;

                result[key] = value;

                // Bỏ qua ','
                SkipWhitespace(inner, ref i);
                if (i < inner.Length && inner[i] == ',') i++;
                SkipWhitespace(inner, ref i);
            }

            return result;
        }

        private static string ReadJsonString(string s, ref int i)
        {
            SkipWhitespace(s, ref i);
            if (i >= s.Length || s[i] != '"') return null;
            i++; // bỏ '"'

            var sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    i++;
                    sb.Append(s[i]);
                }
                else if (c == '"')
                {
                    i++; // bỏ '"' đóng
                    return sb.ToString();
                }
                else
                {
                    sb.Append(c);
                }
                i++;
            }
            return sb.ToString();
        }

        private static void SkipWhitespace(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        private static string EscapeJson(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}

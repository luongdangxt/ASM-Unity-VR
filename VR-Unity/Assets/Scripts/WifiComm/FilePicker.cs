using System;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace WifiComm
{
    /// <summary>
    /// Helper để chọn file.
    /// - Trong Editor: dùng EditorUtility.OpenFilePanel
    /// - Ngoài Editor: trả null (dùng nhập path thủ công)
    /// </summary>
    public static class FilePicker
    {
        /// <summary>
        /// Mở hộp thoại chọn file.
        /// Callback trả về null nếu user huỷ hoặc không hỗ trợ.
        /// </summary>
        public static void PickFile(string title, string extension, Action<string> onFilePicked)
        {
#if UNITY_EDITOR
            // EditorUtility phải chạy trên main thread — đã OK vì OnGUI chạy trên main thread
            string path = EditorUtility.OpenFilePanel(title, "", extension);
            if (string.IsNullOrEmpty(path))
            {
                onFilePicked?.Invoke(null);
            }
            else
            {
                onFilePicked?.Invoke(path);
            }
#else
            Debug.LogWarning("[FilePicker] File picker chỉ hỗ trợ trong Unity Editor. Hãy nhập path thủ công.");
            onFilePicked?.Invoke(null);
#endif
        }

        /// <summary>
        /// Mở hộp thoại chọn ảnh.
        /// </summary>
        public static void PickImage(Action<string> onPicked)
        {
            PickFile("Chọn ảnh để gửi", "jpg,jpeg,png,bmp,gif,webp", onPicked);
        }

        /// <summary>
        /// Mở hộp thoại chọn video.
        /// </summary>
        public static void PickVideo(Action<string> onPicked)
        {
            PickFile("Chọn video để gửi", "mp4,avi,mkv,mov,wmv", onPicked);
        }

        /// <summary>
        /// Mở hộp thoại chọn audio.
        /// </summary>
        public static void PickAudio(Action<string> onPicked)
        {
            PickFile("Chọn audio để gửi", "mp3,wav,aac,ogg,flac,m4a", onPicked);
        }
    }
}

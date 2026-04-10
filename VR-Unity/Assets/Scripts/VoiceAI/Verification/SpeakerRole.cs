namespace VoiceAI
{
    /// <summary>
    /// Vai trò của người nói được xác định bởi hệ thống Speaker Verification
    /// </summary>
    public enum SpeakerRole
    {
        /// <summary>Chủ nhân - giọng match với profile đã đăng ký</summary>
        USER,
        
        /// <summary>Người lạ - giọng không match với profile</summary>
        STRANGER,
        
        /// <summary>Chưa xác định - đang trong quá trình verification</summary>
        UNKNOWN
    }
}

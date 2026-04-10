using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace VoiceAI
{
    /// <summary>
    /// Quản lý lưu trữ voice profile (embedding) của chủ nhân
    /// Lưu local trên thiết bị
    /// 
    /// V2: Lưu TẤT CẢ embedding samples, không chỉ average
    /// V1 (backward compatible): Đọc được file v1 cũ (chỉ 1 embedding)
    /// </summary>
    public class VoiceProfileManager
    {
        private const string PROFILE_FILENAME = "owner_voice_profile.dat";
        private const int MAGIC_NUMBER = 0x564F4943; // "VOIC" in hex
        private const int VERSION_1 = 1;  // Legacy: chỉ lưu 1 embedding
        private const int VERSION_2 = 2;  // Mới: lưu tất cả samples
        private const int CURRENT_VERSION = VERSION_2;
        
        private readonly string _profilePath;

        public VoiceProfileManager()
        {
            _profilePath = Path.Combine(Application.persistentDataPath, PROFILE_FILENAME);
        }

        /// <summary>
        /// Custom path cho profile file
        /// </summary>
        public VoiceProfileManager(string profilePath)
        {
            _profilePath = profilePath;
        }

        /// <summary>
        /// Kiểm tra đã có profile chưa
        /// </summary>
        public bool HasProfile()
        {
            return File.Exists(_profilePath);
        }

        /// <summary>
        /// Lưu tất cả embedding samples của chủ nhân (V2)
        /// </summary>
        /// <param name="allEmbeddings">Tất cả embedding samples</param>
        /// <param name="metadata">Metadata bổ sung (optional)</param>
        public bool SaveAllSamples(List<float[]> allEmbeddings, string metadata = null)
        {
            if (allEmbeddings == null || allEmbeddings.Count == 0)
            {
                Debug.LogError("[ProfileManager] Cannot save null or empty embeddings");
                return false;
            }

            try
            {
                using (var stream = new FileStream(_profilePath, FileMode.Create))
                using (var writer = new BinaryWriter(stream))
                {
                    // Header
                    writer.Write(MAGIC_NUMBER);
                    writer.Write(CURRENT_VERSION);  // V2
                    writer.Write(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                    
                    // Metadata
                    writer.Write(metadata ?? "");
                    
                    // Số lượng samples
                    writer.Write(allEmbeddings.Count);
                    
                    // Lưu từng embedding sample
                    foreach (var embedding in allEmbeddings)
                    {
                        writer.Write(embedding.Length);
                        foreach (float value in embedding)
                        {
                            writer.Write(value);
                        }
                    }
                }

                Debug.Log($"[ProfileManager] Profile saved (V2): {allEmbeddings.Count} samples, dim: {allEmbeddings[0].Length}");
                Debug.Log($"[ProfileManager] Path: {_profilePath}");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ProfileManager] Failed to save profile: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Lưu 1 embedding (backward compatible, nhưng dùng V2 format)
        /// </summary>
        /// <param name="embedding">Embedding vector</param>
        /// <param name="metadata">Metadata bổ sung (optional)</param>
        public bool SaveProfile(float[] embedding, string metadata = null)
        {
            if (embedding == null || embedding.Length == 0)
            {
                Debug.LogError("[ProfileManager] Cannot save null or empty embedding");
                return false;
            }

            var list = new List<float[]> { embedding };
            return SaveAllSamples(list, metadata);
        }

        /// <summary>
        /// Load tất cả embedding samples (hỗ trợ cả V1 và V2)
        /// </summary>
        /// <returns>Danh sách embedding samples, hoặc null nếu lỗi</returns>
        public List<float[]> LoadAllSamples()
        {
            if (!HasProfile())
            {
                Debug.LogWarning("[ProfileManager] No profile found");
                return null;
            }

            try
            {
                using (var stream = new FileStream(_profilePath, FileMode.Open))
                using (var reader = new BinaryReader(stream))
                {
                    // Verify header
                    int magic = reader.ReadInt32();
                    if (magic != MAGIC_NUMBER)
                    {
                        Debug.LogError("[ProfileManager] Invalid profile file format");
                        return null;
                    }

                    int version = reader.ReadInt32();
                    long timestamp = reader.ReadInt64();
                    string metadata = reader.ReadString();

                    var embeddings = new List<float[]>();

                    if (version == VERSION_1)
                    {
                        // Legacy V1: chỉ có 1 embedding
                        int dimension = reader.ReadInt32();
                        float[] embedding = new float[dimension];
                        for (int i = 0; i < dimension; i++)
                        {
                            embedding[i] = reader.ReadSingle();
                        }
                        embeddings.Add(embedding);

                        Debug.Log($"[ProfileManager] Profile loaded (V1 legacy). 1 sample, dim: {dimension}");
                    }
                    else if (version == VERSION_2)
                    {
                        // V2: nhiều samples
                        int sampleCount = reader.ReadInt32();
                        
                        for (int s = 0; s < sampleCount; s++)
                        {
                            int dimension = reader.ReadInt32();
                            float[] embedding = new float[dimension];
                            for (int i = 0; i < dimension; i++)
                            {
                                embedding[i] = reader.ReadSingle();
                            }
                            embeddings.Add(embedding);
                        }

                        Debug.Log($"[ProfileManager] Profile loaded (V2). {sampleCount} samples, dim: {embeddings[0].Length}");
                    }
                    else
                    {
                        Debug.LogError($"[ProfileManager] Unsupported profile version: {version}");
                        return null;
                    }

                    Debug.Log($"[ProfileManager] Created: {DateTimeOffset.FromUnixTimeSeconds(timestamp)}, Metadata: {metadata}");
                    return embeddings;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ProfileManager] Failed to load profile: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Load embedding đầu tiên (backward compatible)
        /// </summary>
        /// <returns>Embedding vector hoặc null nếu không tìm thấy</returns>
        public float[] LoadProfile()
        {
            var all = LoadAllSamples();
            if (all != null && all.Count > 0)
            {
                return all[0];
            }
            return null;
        }

        /// <summary>
        /// Lấy thông tin profile
        /// </summary>
        public ProfileInfo GetProfileInfo()
        {
            if (!HasProfile())
                return null;

            try
            {
                using (var stream = new FileStream(_profilePath, FileMode.Open))
                using (var reader = new BinaryReader(stream))
                {
                    int magic = reader.ReadInt32();
                    if (magic != MAGIC_NUMBER) return null;

                    int version = reader.ReadInt32();
                    long timestamp = reader.ReadInt64();
                    string metadata = reader.ReadString();
                    
                    int sampleCount = 1;
                    int dimension = 0;
                    
                    if (version == VERSION_1)
                    {
                        dimension = reader.ReadInt32();
                        sampleCount = 1;
                    }
                    else if (version == VERSION_2)
                    {
                        sampleCount = reader.ReadInt32();
                        if (sampleCount > 0)
                        {
                            dimension = reader.ReadInt32();
                        }
                    }

                    return new ProfileInfo
                    {
                        Version = version,
                        CreatedAt = DateTimeOffset.FromUnixTimeSeconds(timestamp).DateTime,
                        Metadata = metadata,
                        EmbeddingDimension = dimension,
                        SampleCount = sampleCount,
                        FilePath = _profilePath,
                        FileSize = new FileInfo(_profilePath).Length
                    };
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Xóa profile
        /// </summary>
        public bool DeleteProfile()
        {
            if (!HasProfile())
            {
                Debug.LogWarning("[ProfileManager] No profile to delete");
                return false;
            }

            try
            {
                File.Delete(_profilePath);
                Debug.Log("[ProfileManager] Profile deleted");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ProfileManager] Failed to delete profile: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Lấy đường dẫn profile file
        /// </summary>
        public string GetProfilePath() => _profilePath;
    }

    /// <summary>
    /// Thông tin về profile đã lưu
    /// </summary>
    public class ProfileInfo
    {
        public int Version;
        public DateTime CreatedAt;
        public string Metadata;
        public int EmbeddingDimension;
        public int SampleCount;
        public string FilePath;
        public long FileSize;

        public override string ToString()
        {
            return $"Profile v{Version}: Dim={EmbeddingDimension}, Samples={SampleCount}, Created={CreatedAt:g}, Size={FileSize} bytes";
        }
    }
}

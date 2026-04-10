using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DanielLuong.StorySystem.Core
{
    /// <summary>
    /// Quản lý toàn bộ audio trong Story System.
    /// Hỗ trợ 3 kênh: BGM (crossfade), SFX (pooled), Voice.
    /// Không còn là singleton — được Controller tạo như component con.
    /// </summary>
    public class MediaManager : MonoBehaviour
    {
        [Header("Audio Sources")]
        [SerializeField] private AudioSource bgmSourceA;
        [SerializeField] private AudioSource bgmSourceB;
        [SerializeField] private AudioSource voiceSource;

        [Header("SFX Pool")]
        [SerializeField] private int sfxPoolSize = 5;

        [Header("Volume Settings")]
        [Range(0f, 1f)] public float masterVolume = 1f;
        [Range(0f, 1f)] public float bgmVolume = 0.8f;
        [Range(0f, 1f)] public float sfxVolume = 1f;
        [Range(0f, 1f)] public float voiceVolume = 1f;

        private AudioSource[] _sfxPool;
        private int _sfxPoolIndex = 0;
        private bool _usingSourceA = true;
        private Coroutine _bgmFadeCoroutine;

        // Clip registry: key → AudioClip (cached)
        private Dictionary<string, AudioClip> _clipCache = new Dictionary<string, AudioClip>();

        public void Initialize()
        {
            InitializeAudioSources();
            InitializeSfxPool();
        }

        private void InitializeAudioSources()
        {
            if (bgmSourceA == null)
            {
                bgmSourceA = gameObject.AddComponent<AudioSource>();
                bgmSourceA.loop = true;
                bgmSourceA.playOnAwake = false;
            }
            if (bgmSourceB == null)
            {
                bgmSourceB = gameObject.AddComponent<AudioSource>();
                bgmSourceB.loop = true;
                bgmSourceB.playOnAwake = false;
            }
            if (voiceSource == null)
            {
                voiceSource = gameObject.AddComponent<AudioSource>();
                voiceSource.loop = false;
                voiceSource.playOnAwake = false;
            }
        }

        private void InitializeSfxPool()
        {
            _sfxPool = new AudioSource[sfxPoolSize];
            for (int i = 0; i < sfxPoolSize; i++)
            {
                _sfxPool[i] = gameObject.AddComponent<AudioSource>();
                _sfxPool[i].loop = false;
                _sfxPool[i].playOnAwake = false;
            }
        }

        #region Clip Loading

        /// <summary>
        /// Đường dẫn Story hiện tại đang chạy (dùng để load Audio đúng folder)
        /// </summary>
        public string CurrentStoryId { get; set; }

        /// <summary>
        /// Load AudioClip từ Resources theo đường dẫn. Có cache.
        /// </summary>
        public AudioClip GetClip(string key, string subFolder = "")
        {
            if (string.IsNullOrEmpty(key)) return null;

            if (_clipCache.TryGetValue(key, out AudioClip cachedClip))
                return cachedClip;

            List<string> searchPaths = new List<string>();

            if (!string.IsNullOrEmpty(CurrentStoryId))
            {
                searchPaths.Add($"Story/{CurrentStoryId}/Audio/{key}");
                if (!string.IsNullOrEmpty(subFolder))
                {
                    searchPaths.Add($"Story/{CurrentStoryId}/Audio/{subFolder}/{key}");
                }
            }

            if (!string.IsNullOrEmpty(subFolder))
            {
                searchPaths.Add($"Audio/{subFolder}/{key}");
            }
            searchPaths.Add($"Audio/BGM/{key}");
            searchPaths.Add($"Audio/SFX/{key}");
            searchPaths.Add($"Audio/Voice/{key}");
            searchPaths.Add($"Audio/{key}");

            foreach (var path in searchPaths)
            {
                var clip = Resources.Load<AudioClip>(path);
                if (clip != null)
                {
                    _clipCache[key] = clip;
                    return clip;
                }
            }

            Debug.LogWarning($"[MediaManager] AudioClip not found: {key}");
            return null;
        }

        /// <summary>
        /// Đăng ký clip trực tiếp vào cache (dùng khi load từ Addressable hoặc AssetBundle)
        /// </summary>
        public void RegisterClip(string key, AudioClip clip)
        {
            _clipCache[key] = clip;
        }

        #endregion

        #region BGM

        /// <summary>
        /// Phát nhạc nền mới với crossfade. Nếu đã phát cùng bài thì bỏ qua.
        /// </summary>
        public Coroutine PlayBGM(string clipKey, float volume = -1f, float fadeIn = 1f, float fadeOut = 1f)
        {
            var clip = GetClip(clipKey, "BGM");
            if (clip == null) return null;

            var currentSource = _usingSourceA ? bgmSourceA : bgmSourceB;
            if (currentSource.clip == clip && currentSource.isPlaying) return null;

            if (_bgmFadeCoroutine != null) StopCoroutine(_bgmFadeCoroutine);
            _bgmFadeCoroutine = StartCoroutine(CrossfadeBGM(clip, volume < 0 ? bgmVolume : volume, fadeIn, fadeOut));
            return _bgmFadeCoroutine;
        }

        private IEnumerator CrossfadeBGM(AudioClip newClip, float targetVolume, float fadeIn, float fadeOut)
        {
            var oldSource = _usingSourceA ? bgmSourceA : bgmSourceB;
            var newSource = _usingSourceA ? bgmSourceB : bgmSourceA;
            _usingSourceA = !_usingSourceA;

            newSource.clip = newClip;
            newSource.volume = 0f;
            newSource.Play();

            float timer = 0f;
            float maxFade = Mathf.Max(fadeIn, fadeOut);
            float oldStartVolume = oldSource.volume;

            while (timer < maxFade)
            {
                timer += Time.unscaledDeltaTime;

                if (fadeOut > 0f && oldSource.isPlaying)
                    oldSource.volume = Mathf.Lerp(oldStartVolume, 0f, Mathf.Clamp01(timer / fadeOut));

                if (fadeIn > 0f)
                    newSource.volume = Mathf.Lerp(0f, targetVolume * masterVolume, Mathf.Clamp01(timer / fadeIn));

                yield return null;
            }

            oldSource.Stop();
            oldSource.clip = null;
            newSource.volume = targetVolume * masterVolume;
            _bgmFadeCoroutine = null;
        }

        /// <summary>
        /// Dừng BGM với fade out.
        /// </summary>
        public Coroutine StopBGM(float fadeOut = 1f)
        {
            if (_bgmFadeCoroutine != null) StopCoroutine(_bgmFadeCoroutine);
            return StartCoroutine(FadeOutBGM(fadeOut));
        }

        private IEnumerator FadeOutBGM(float fadeOut)
        {
            var source = _usingSourceA ? bgmSourceA : bgmSourceB;
            if (!source.isPlaying) yield break;

            float startVol = source.volume;
            float timer = 0f;
            while (timer < fadeOut)
            {
                timer += Time.unscaledDeltaTime;
                source.volume = Mathf.Lerp(startVol, 0f, timer / fadeOut);
                yield return null;
            }
            source.Stop();
            source.clip = null;
        }

        #endregion

        #region SFX

        /// <summary>
        /// Phát hiệu ứng âm thanh one-shot từ pool.
        /// </summary>
        public void PlaySFX(string clipKey, float volume = 1f, float pitch = 1f, float delay = 0f)
        {
            var clip = GetClip(clipKey, "SFX");
            if (clip == null) return;

            var source = GetNextSfxSource();
            source.pitch = pitch;
            source.volume = volume * sfxVolume * masterVolume;

            if (delay > 0f)
                source.PlayDelayed(delay);
            else
                source.PlayOneShot(clip, volume * sfxVolume * masterVolume);
        }

        private AudioSource GetNextSfxSource()
        {
            var source = _sfxPool[_sfxPoolIndex];
            _sfxPoolIndex = (_sfxPoolIndex + 1) % _sfxPool.Length;
            return source;
        }

        #endregion

        #region Voice

        /// <summary>
        /// Phát voice-over. Tự dừng voice cũ nếu đang phát.
        /// </summary>
        public void PlayVoice(string clipKey, float volume = 1f)
        {
            var clip = GetClip(clipKey, "Voice");
            if (clip == null) return;

            voiceSource.Stop();
            voiceSource.clip = clip;
            voiceSource.volume = volume * voiceVolume * masterVolume;
            voiceSource.Play();
        }

        /// <summary>
        /// Dừng voice-over.
        /// </summary>
        public void StopVoice()
        {
            voiceSource.Stop();
        }

        /// <summary>
        /// Kiểm tra voice còn đang phát không (dùng để đồng bộ với typewriter)
        /// </summary>
        public bool IsVoicePlaying => voiceSource != null && voiceSource.isPlaying;

        /// <summary>
        /// Lấy độ dài voice clip hiện tại (giây)
        /// </summary>
        public float CurrentVoiceDuration => voiceSource?.clip != null ? voiceSource.clip.length : 0f;

        #endregion

        #region Channel Control

        /// <summary>
        /// Dừng một kênh cụ thể.
        /// </summary>
        public Coroutine StopChannel(string channel, float fadeOut = 0.5f)
        {
            switch (channel.ToLower())
            {
                case "bgm":
                    return StopBGM(fadeOut);
                case "voice":
                    StopVoice();
                    return null;
                case "sfx":
                    StopAllSFX();
                    return null;
                case "all":
                    StopVoice();
                    StopAllSFX();
                    return StopBGM(fadeOut);
                default:
                    Debug.LogWarning($"[MediaManager] Unknown audio channel: {channel}");
                    return null;
            }
        }

        private void StopAllSFX()
        {
            foreach (var source in _sfxPool)
            {
                source.Stop();
            }
        }

        /// <summary>
        /// Cập nhật volume master (áp dụng ngay cho BGM đang phát)
        /// </summary>
        public void SetMasterVolume(float volume)
        {
            masterVolume = Mathf.Clamp01(volume);
            RefreshVolumes();
        }

        private void RefreshVolumes()
        {
            var activeBgm = _usingSourceA ? bgmSourceA : bgmSourceB;
            if (activeBgm.isPlaying)
                activeBgm.volume = bgmVolume * masterVolume;
            if (voiceSource.isPlaying)
                voiceSource.volume = voiceVolume * masterVolume;
        }

        #endregion
    }
}

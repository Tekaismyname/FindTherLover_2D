using System;
using UnityEngine;
using FindTheLover.Audio.Data;
using FindTheLover.Core;

namespace FindTheLover.Audio
{
    public enum BgmTrack
    {
        None = 0,
        DayIsland = 1,
        NightSurvival = 2
    }

    /// <summary>
    /// Logic & Presentation Layer: Zero-Allocation Audio Manager featuring a 12-channel pooled SFX engine
    /// and a Dual-Track Seamless BGM Crossfader (2.5s unscaled crossfade between Day & Night).
    /// Automatically synchronizes Master, BGM, and SFX volumes with GameSettingsManager.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        public const int SfxPoolSize = 12;

        [Header("Audio Data Catalog")]
        [SerializeField] private AudioCatalogSO _catalog;

        private AudioSource[] _sfxPool;
        private int _nextSfxCursor;

        private AudioSource _bgmSourceA;
        private AudioSource _bgmSourceB;
        private bool _usingSourceA = true;
        private BgmTrack _activeTrack = BgmTrack.None;

        private bool _isCrossfading;
        private float _crossfadeElapsed;
        private float _crossfadeDuration = 2.5f;

        public BgmTrack ActiveTrack => _activeTrack;
        public AudioCatalogSO Catalog => _catalog;
        public int PoolChannelCount => _sfxPool != null ? _sfxPool.Length : 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap() => EnsureBootstrapped();

        public static void EnsureBootstrapped()
        {
            if (Instance != null) return;
            GameObject host = new GameObject("AudioManager_Runtime");
            DontDestroyOnLoad(host);
            Instance = host.AddComponent<AudioManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (_catalog == null)
            {
                _catalog = Resources.Load<AudioCatalogSO>("Audio_Master_Catalog");
            }
            if (_catalog != null)
            {
                _catalog.RebuildLookup();
                _crossfadeDuration = Mathf.Max(0.2f, _catalog.bgmCrossfadeDuration);
            }

            InitializeAudioSources();
            GameSettingsManager.EnsureInitialized();
            GameSettingsManager.OnSettingsChanged += RefreshVolumesLive;
            RefreshVolumesLive();
        }

        private void OnDestroy()
        {
            GameSettingsManager.OnSettingsChanged -= RefreshVolumesLive;
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!_isCrossfading) return;

            _crossfadeElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_crossfadeElapsed / Mathf.Max(0.05f, _crossfadeDuration));
            float targetBgmVol = GetTargetBgmVolume();

            AudioSource incoming = _usingSourceA ? _bgmSourceA : _bgmSourceB;
            AudioSource outgoing = _usingSourceA ? _bgmSourceB : _bgmSourceA;

            if (incoming != null) incoming.volume = Mathf.Lerp(0f, targetBgmVol, t);
            if (outgoing != null) outgoing.volume = Mathf.Lerp(targetBgmVol, 0f, t);

            if (t >= 1f)
            {
                _isCrossfading = false;
                if (outgoing != null)
                {
                    outgoing.volume = 0f;
                    outgoing.Stop();
                }
                if (incoming != null) incoming.volume = targetBgmVol;
            }
        }

        /// <summary>
        /// Injects an AudioCatalogSO dynamically (used by automated Unit Tests or scene overrides).
        /// </summary>
        public void SetCatalog(AudioCatalogSO catalog)
        {
            _catalog = catalog;
            if (_catalog != null)
            {
                _catalog.RebuildLookup();
                _crossfadeDuration = Mathf.Max(0.2f, _catalog.bgmCrossfadeDuration);
            }
            RefreshVolumesLive();
        }

        /// <summary>
        /// Pure deterministic volume calculator combining Master, Channel (BGM/SFX), and Clip Gain.
        /// </summary>
        public static float ComputeEffectiveVolume(float masterVolume, float channelVolume, float clipScale = 1f)
        {
            return Mathf.Clamp01(masterVolume) * Mathf.Clamp01(channelVolume) * Mathf.Clamp(clipScale, 0f, 1.5f);
        }

        /// <summary>
        /// Plays a strongly-typed SFX clip through the Zero-GC 12-channel pool with subtle pitch variance.
        /// </summary>
        public bool PlaySfx(SoundEffectId sfxId, float extraVolumeScale = 1f)
        {
            if (_catalog == null || _sfxPool == null || _sfxPool.Length == 0) return false;
            if (!_catalog.TryGetSfx(sfxId, out SfxEntry entry)) return false;

            float finalVol = ComputeEffectiveVolume(1f, GameSettingsManager.SfxVolume, entry.volumeScale * extraVolumeScale);
            if (finalVol <= 0.001f) return false;

            AudioSource src = AcquireNextPoolChannel();
            if (src == null) return false;

            float variance = Mathf.Clamp(entry.pitchVariance, 0f, 0.25f);
            src.pitch = variance > 0f ? UnityEngine.Random.Range(1f - variance, 1f + variance) : 1f;
            src.volume = finalVol;
            src.clip = entry.clip;
            src.Play();
            return true;
        }

        /// <summary>
        /// Smoothly crossfades to Day or Night BGM using unscaled time over the catalog crossfade duration.
        /// </summary>
        public void CrossfadeToBgm(BgmTrack targetTrack, float customFadeDuration = -1f)
        {
            if (_catalog == null || targetTrack == BgmTrack.None) return;
            if (targetTrack == _activeTrack && GetActiveBgmSource() != null && GetActiveBgmSource().isPlaying) return;

            AudioClip nextClip = targetTrack == BgmTrack.NightSurvival
                ? _catalog.bgmNightSurvival
                : _catalog.bgmDayIsland;
            if (nextClip == null) return;

            _activeTrack = targetTrack;
            _usingSourceA = !_usingSourceA;

            AudioSource incoming = _usingSourceA ? _bgmSourceA : _bgmSourceB;
            AudioSource outgoing = _usingSourceA ? _bgmSourceB : _bgmSourceA;

            _crossfadeDuration = customFadeDuration > 0f
                ? customFadeDuration
                : Mathf.Max(0.2f, _catalog.bgmCrossfadeDuration);

            if (incoming != null)
            {
                incoming.clip = nextClip;
                incoming.loop = true;

                // Instant start if no outgoing track is currently playing
                if (outgoing == null || !outgoing.isPlaying)
                {
                    incoming.volume = GetTargetBgmVolume();
                    incoming.Play();
                    _isCrossfading = false;
                }
                else
                {
                    incoming.volume = 0f;
                    incoming.Play();
                    _crossfadeElapsed = 0f;
                    _isCrossfading = true;
                }
            }
        }

        /// <summary>
        /// Immediately updates active BGM volume whenever Master or BGM sliders move in SettingsModalUI.
        /// </summary>
        public void RefreshVolumesLive()
        {
            AudioListener.volume = GameSettingsManager.MasterVolume;

            if (!_isCrossfading)
            {
                AudioSource active = GetActiveBgmSource();
                if (active != null && active.isPlaying)
                {
                    active.volume = GetTargetBgmVolume();
                }
            }
        }

        private float GetTargetBgmVolume()
        {
            float baseGain = _catalog != null ? _catalog.bgmBaseGain : 0.55f;
            // AudioListener.volume already applies MasterVolume globally, so BGM source scales by BgmVolume * baseGain
            return ComputeEffectiveVolume(1f, GameSettingsManager.BgmVolume, baseGain);
        }

        private AudioSource GetActiveBgmSource()
        {
            return _usingSourceA ? _bgmSourceA : _bgmSourceB;
        }

        private AudioSource AcquireNextPoolChannel()
        {
            // Prefer an idle channel first; fall back to round-robin voice stealing if all 12 are busy
            for (int i = 0; i < _sfxPool.Length; i++)
            {
                int idx = (_nextSfxCursor + i) % _sfxPool.Length;
                if (_sfxPool[idx] != null && !_sfxPool[idx].isPlaying)
                {
                    _nextSfxCursor = (idx + 1) % _sfxPool.Length;
                    return _sfxPool[idx];
                }
            }

            AudioSource stolen = _sfxPool[_nextSfxCursor];
            _nextSfxCursor = (_nextSfxCursor + 1) % _sfxPool.Length;
            return stolen;
        }

        private void InitializeAudioSources()
        {
            _bgmSourceA = CreateChildAudioSource("BGM_Channel_A", loop: true);
            _bgmSourceB = CreateChildAudioSource("BGM_Channel_B", loop: true);

            _sfxPool = new AudioSource[SfxPoolSize];
            for (int i = 0; i < SfxPoolSize; i++)
            {
                _sfxPool[i] = CreateChildAudioSource($"SFX_Pool_{i:00}", loop: false);
            }
        }

        private AudioSource CreateChildAudioSource(string childName, bool loop)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f; // Crisp consistent 2D survival mix
            return src;
        }
    }
}

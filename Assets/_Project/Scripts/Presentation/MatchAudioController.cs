using Lanefront.Core;
using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>
    /// Zero-allocation match combat SFX + adaptive two-layer music controller.
    /// Pre-allocates 8 spatial-free SFX voices and 2 phase-locked music layers blended smoothly during Surge.
    /// </summary>
    public sealed class MatchAudioController : MonoBehaviour
    {
        const int VoicePoolSize = 8;
        const int CategoryCount = 13;

        [SerializeField] MatchAudioPack _pack;

        readonly AudioSource[] _voices = new AudioSource[VoicePoolSize];
        readonly int[] _lastVariantByCategory = new int[CategoryCount];
        readonly float[] _lastPlayedTimeByCategory = new float[CategoryCount];

        AudioSource _musicNormalSource;
        AudioSource _musicSurgeSource;
        ISettingsService _settings;

        int _nextVoice;
        uint _rngState = 0x6D2B79F5u;
        float _surgeBlend;
        bool _musicStarted;
        bool _surgeTarget;
        bool _matchEnded;

        public int TotalSfxPlayed { get; private set; }
        public int SuppressedByCooldown { get; private set; }
        public float SurgeMusicBlend => _surgeBlend;
        public bool IsMusicActive => _musicStarted;

        void Awake()
        {
            for (int i = 0; i < CategoryCount; i++)
            {
                _lastVariantByCategory[i] = -1;
                _lastPlayedTimeByCategory[i] = -10f;
            }

            for (int i = 0; i < VoicePoolSize; i++)
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                src.priority = 96;
                _voices[i] = src;
            }

            _musicNormalSource = gameObject.AddComponent<AudioSource>();
            _musicNormalSource.playOnAwake = false;
            _musicNormalSource.loop = true;
            _musicNormalSource.spatialBlend = 0f;
            _musicNormalSource.priority = 160;
            _musicNormalSource.volume = 0f;

            _musicSurgeSource = gameObject.AddComponent<AudioSource>();
            _musicSurgeSource.playOnAwake = false;
            _musicSurgeSource.loop = true;
            _musicSurgeSource.spatialBlend = 0f;
            _musicSurgeSource.priority = 160;
            _musicSurgeSource.volume = 0f;
        }

        /// <summary>Binds serialized audio pack and persistent settings cleanly during match initialization.</summary>
        public void Configure(MatchAudioPack pack, ISettingsService settings)
        {
            if (pack != null)
            {
                _pack = pack;
            }

            if (settings != null)
            {
                _settings = settings;
            }

            StartOrSyncMusic();
        }

        /// <summary>Resets Surge & end-music dampening cleanly when a rematch starts.</summary>
        public void ResetForRematch()
        {
            _surgeTarget = false;
            _matchEnded = false;
            _surgeBlend = 0f;
            UpdateMusicVolumes();
        }

        /// <summary>Updates adaptive music crossfade and respects mute/pause cleanly each frame.</summary>
        public void StepAudio(bool surgeActive, bool isPaused, bool matchEnded, float deltaTime)
        {
            _surgeTarget = surgeActive;
            _matchEnded = matchEnded;

            float targetBlend = surgeActive ? 1f : 0f;
            _surgeBlend = Mathf.MoveTowards(_surgeBlend, targetBlend, deltaTime * 1.4f);

            if (!_musicStarted)
            {
                StartOrSyncMusic();
            }

            UpdateMusicVolumes(isPaused ? 0.35f : 1f);
        }

        /// <summary>Plays a combat or match-state cue with anti-repeat variation and cooldown protection.</summary>
        public bool PlaySfx(MatchSfxType type)
        {
            float volSetting = _settings != null ? _settings.SfxVolume : 0.85f;
            if (volSetting <= 0.005f || _pack == null)
            {
                return false;
            }

            int cat = (int)type;
            float now = Time.unscaledTime;
            float cooldown = GetCooldown(type);
            if (now - _lastPlayedTimeByCategory[cat] < cooldown)
            {
                SuppressedByCooldown++;
                return false;
            }

            AudioClip clip = SelectClip(type);
            if (clip == null)
            {
                return false;
            }

            float gain = GetGain(type);
            float pitchSpread = GetPitchSpread(type);
            float pitch = 1f + (NextRandom01() * 2f - 1f) * pitchSpread;
            float finalVol = Mathf.Clamp01(volSetting * gain * Mathf.Lerp(0.92f, 1.0f, NextRandom01()));

            AudioSource src = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % VoicePoolSize;
            if (src != null)
            {
                src.pitch = pitch;
                src.PlayOneShot(clip, finalVol);
            }

            _lastPlayedTimeByCategory[cat] = now;
            TotalSfxPlayed++;
            return true;
        }

        void StartOrSyncMusic()
        {
            if (_pack == null || _musicStarted)
            {
                return;
            }

            if (_pack.MusicNormalLoop != null)
            {
                _musicNormalSource.clip = _pack.MusicNormalLoop;
                _musicNormalSource.Play();
            }

            if (_pack.MusicSurgeLoop != null)
            {
                _musicSurgeSource.clip = _pack.MusicSurgeLoop;
                _musicSurgeSource.Play();
            }

            _musicStarted = _pack.MusicNormalLoop != null || _pack.MusicSurgeLoop != null;
            UpdateMusicVolumes();
        }

        void UpdateMusicVolumes(float duckFactor = 1f)
        {
            float baseVol = (_settings != null ? _settings.SfxVolume : 0.85f) * 0.24f * duckFactor;
            if (_matchEnded)
            {
                baseVol *= 0.25f;
            }

            if (_musicNormalSource != null)
            {
                _musicNormalSource.volume = baseVol * (1f - _surgeBlend * 0.55f);
            }

            if (_musicSurgeSource != null)
            {
                _musicSurgeSource.volume = baseVol * _surgeBlend;
            }
        }

        AudioClip SelectClip(MatchSfxType type)
        {
            switch (type)
            {
                case MatchSfxType.SpawnPop: return PickVariant(_pack.SpawnPops, (int)type);
                case MatchSfxType.MeleeHit: return PickVariant(_pack.MeleeHits, (int)type);
                case MatchSfxType.ArrowShot: return PickVariant(_pack.ArrowShots, (int)type);
                case MatchSfxType.MortarLaunch: return _pack.MortarLaunch;
                case MatchSfxType.MortarExplosion: return PickVariant(_pack.MortarExplosions, (int)type);
                case MatchSfxType.HealChime: return _pack.HealChime;
                case MatchSfxType.UnitDeath: return PickVariant(_pack.UnitDeaths, (int)type);
                case MatchSfxType.BaseImpact: return _pack.BaseImpact;
                case MatchSfxType.CountdownPip: return _pack.CountdownPip;
                case MatchSfxType.CountdownGo: return _pack.CountdownGo;
                case MatchSfxType.SurgeHorn: return _pack.SurgeHorn;
                case MatchSfxType.VictoryFanfare: return _pack.VictoryFanfare;
                case MatchSfxType.DefeatStinger: return _pack.DefeatStinger;
                default: return null;
            }
        }

        AudioClip PickVariant(AudioClip[] clips, int cat)
        {
            if (clips == null || clips.Length == 0)
            {
                return null;
            }

            if (clips.Length == 1)
            {
                _lastVariantByCategory[cat] = 0;
                return clips[0];
            }

            int prev = _lastVariantByCategory[cat];
            int idx = (int)(NextRandom01() * clips.Length);
            if (idx >= clips.Length)
            {
                idx = clips.Length - 1;
            }

            if (idx == prev)
            {
                idx = (idx + 1) % clips.Length;
            }

            _lastVariantByCategory[cat] = idx;
            return clips[idx];
        }

        float NextRandom01()
        {
            uint x = _rngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _rngState = x;
            return (x & 0x00FFFFFFu) / 16777216f;
        }

        static float GetCooldown(MatchSfxType type)
        {
            return type switch
            {
                MatchSfxType.SpawnPop => 0.06f,
                MatchSfxType.MeleeHit => 0.08f,
                MatchSfxType.ArrowShot => 0.08f,
                MatchSfxType.MortarLaunch => 0.14f,
                MatchSfxType.MortarExplosion => 0.12f,
                MatchSfxType.HealChime => 0.14f,
                MatchSfxType.UnitDeath => 0.07f,
                MatchSfxType.BaseImpact => 0.14f,
                MatchSfxType.CountdownPip => 0.25f,
                MatchSfxType.CountdownGo => 0.25f,
                MatchSfxType.SurgeHorn => 0.50f,
                _ => 0.40f,
            };
        }

        static float GetGain(MatchSfxType type)
        {
            return type switch
            {
                MatchSfxType.MeleeHit => 0.52f,
                MatchSfxType.ArrowShot => 0.48f,
                MatchSfxType.SpawnPop => 0.62f,
                MatchSfxType.UnitDeath => 0.50f,
                MatchSfxType.HealChime => 0.56f,
                MatchSfxType.MortarLaunch => 0.70f,
                MatchSfxType.MortarExplosion => 0.85f,
                MatchSfxType.BaseImpact => 0.80f,
                MatchSfxType.SurgeHorn => 0.90f,
                MatchSfxType.VictoryFanfare => 0.92f,
                MatchSfxType.DefeatStinger => 0.88f,
                _ => 0.72f,
            };
        }

        static float GetPitchSpread(MatchSfxType type)
        {
            return type switch
            {
                MatchSfxType.MeleeHit => 0.09f,
                MatchSfxType.ArrowShot => 0.08f,
                MatchSfxType.SpawnPop => 0.07f,
                MatchSfxType.UnitDeath => 0.08f,
                MatchSfxType.MortarExplosion => 0.06f,
                MatchSfxType.BaseImpact => 0.04f,
                _ => 0f,
            };
        }
    }
}

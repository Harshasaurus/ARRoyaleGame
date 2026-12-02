using Lanefront.Core;
using UnityEngine;

namespace Lanefront.UI
{
    /// <summary>
    /// Allocation-free UI SFX player featuring multi-variant anti-repeat selection, micro-pitch jitter,
    /// per-cue cooldown gating, and persistent SfxVolume binding so interactions never sound repetitive or fatiguing.
    /// </summary>
    public sealed class UiSfxPlayer : MonoBehaviour
    {
        const int VoicePoolSize = 4;
        const float GlobalMinInterval = 0.035f;

        static UiSfxPlayer s_active;

        [SerializeField] UiAudioPack _pack;

        readonly AudioSource[] _voices = new AudioSource[VoicePoolSize];
        readonly int[] _lastVariantByCategory = new int[13];
        readonly float[] _lastPlayedTimeByCategory = new float[13];

        ISettingsService _settings;
        int _nextVoice;
        float _lastGlobalPlayTime = -10f;
        uint _rngState = 0x9E3779B9u;

        public UiSfxType LastPlayedType { get; private set; }
        public int LastPlayedVariation { get; private set; }
        public int TotalPlayCount { get; private set; }
        public int SuppressedByCooldownCount { get; private set; }

        /// <summary>Gets or spawns a persistent UI audio player bound to the provided audio pack and settings.</summary>
        public static UiSfxPlayer Resolve(UiAudioPack pack, ISettingsService settings)
        {
            if (s_active == null)
            {
                s_active = FindFirstObjectByType<UiSfxPlayer>();
            }

            if (s_active == null)
            {
                var go = new GameObject("UiSfxPlayer");
                s_active = go.AddComponent<UiSfxPlayer>();
            }

            s_active.Configure(pack, settings);
            return s_active;
        }

        void Awake()
        {
            if (s_active != null && s_active != this)
            {
                if (_pack != null)
                {
                    s_active.Configure(_pack, _settings ?? s_active._settings);
                }
                Destroy(gameObject);
                return;
            }

            s_active = this;
            if (transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }

            for (int i = 0; i < _lastVariantByCategory.Length; i++)
            {
                _lastVariantByCategory[i] = -1;
                _lastPlayedTimeByCategory[i] = -10f;
            }

            for (int i = 0; i < VoicePoolSize; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                src.priority = 64;
                _voices[i] = src;
            }
        }

        void OnDestroy()
        {
            if (s_active == this)
            {
                s_active = null;
            }
        }

        /// <summary>Updates active audio pack and settings reference cleanly without reallocations.</summary>
        public void Configure(UiAudioPack pack, ISettingsService settings)
        {
            if (pack != null)
            {
                _pack = pack;
            }

            if (settings != null)
            {
                _settings = settings;
            }
        }

        /// <summary>Plays the matching UI sound with anti-repeat variant cycling, pitch variation, and cooldown gating.</summary>
        public bool Play(UiSfxType type)
        {
            float volSetting = _settings != null ? _settings.SfxVolume : 0.85f;
            if (volSetting <= 0.005f || _pack == null)
            {
                return false;
            }

            float now = Time.unscaledTime;
            int cat = (int)type;
            float cooldown = GetCategoryCooldown(type);

            if (now - _lastPlayedTimeByCategory[cat] < cooldown ||
                (type != UiSfxType.BattleStart && type != UiSfxType.ArScanStart && type != UiSfxType.CardDeploy && now - _lastGlobalPlayTime < GlobalMinInterval))
            {
                SuppressedByCooldownCount++;
                return false;
            }

            AudioClip clip = SelectClip(type, out int variantIndex);
            if (clip == null)
            {
                return false;
            }

            float baseGain = GetCategoryGain(type);
            float gainJitter = Mathf.Lerp(0.92f, 1.00f, NextRandom01());
            float finalVol = Mathf.Clamp01(volSetting * baseGain * gainJitter);

            float pitchSpread = GetPitchSpread(type);
            float pitch = 1f + (NextRandom01() * 2f - 1f) * pitchSpread;

            AudioSource src = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % VoicePoolSize;
            if (src != null)
            {
                src.pitch = pitch;
                src.PlayOneShot(clip, finalVol);
            }

            _lastPlayedTimeByCategory[cat] = now;
            _lastGlobalPlayTime = now;
            LastPlayedType = type;
            LastPlayedVariation = variantIndex;
            TotalPlayCount++;
            return true;
        }

        AudioClip SelectClip(UiSfxType type, out int variantIndex)
        {
            variantIndex = 0;
            switch (type)
            {
                case UiSfxType.SoftClick:
                    return PickNonRepeating(_pack.SoftClicks, (int)type, out variantIndex);
                case UiSfxType.DockNav:
                    return _pack.DockNav;
                case UiSfxType.CardSelect:
                    return PickNonRepeating(_pack.CardFlicks, (int)type, out variantIndex);
                case UiSfxType.CardDeselect:
                    return _pack.CardDeselect;
                case UiSfxType.CardDeploy:
                    return PickNonRepeating(_pack.CardDeploys, (int)type, out variantIndex);
                case UiSfxType.CardReject:
                    return _pack.CardReject;
                case UiSfxType.ModalOpen:
                    return _pack.ModalOpen;
                case UiSfxType.ModalClose:
                    return _pack.ModalClose;
                case UiSfxType.ToggleOn:
                    return _pack.ToggleOn;
                case UiSfxType.ToggleOff:
                    return _pack.ToggleOff;
                case UiSfxType.SliderTick:
                    return _pack.SliderTick;
                case UiSfxType.BattleStart:
                    return _pack.BattleStart;
                case UiSfxType.ArScanStart:
                    return _pack.ArScanStart;
                default:
                    return null;
            }
        }

        AudioClip PickNonRepeating(AudioClip[] pool, int categoryIdx, out int pickedIdx)
        {
            pickedIdx = 0;
            if (pool == null || pool.Length == 0)
            {
                return null;
            }

            if (pool.Length == 1)
            {
                _lastVariantByCategory[categoryIdx] = 0;
                return pool[0];
            }

            int last = _lastVariantByCategory[categoryIdx];
            int candidate = (int)(NextRandom01() * pool.Length) % pool.Length;
            if (candidate == last)
            {
                // Advance deterministically/randomly among remaining indices so back-to-back clips never repeat.
                candidate = (candidate + 1) % pool.Length;
            }

            _lastVariantByCategory[categoryIdx] = candidate;
            pickedIdx = candidate;
            return pool[candidate];
        }

        static float GetCategoryCooldown(UiSfxType type)
        {
            switch (type)
            {
                case UiSfxType.SliderTick: return 0.080f;
                case UiSfxType.CardReject: return 0.220f;
                case UiSfxType.BattleStart: return 0.350f;
                case UiSfxType.ArScanStart: return 0.350f;
                case UiSfxType.ModalOpen:
                case UiSfxType.ModalClose: return 0.090f;
                default: return 0.055f;
            }
        }

        static float GetCategoryGain(UiSfxType type)
        {
            switch (type)
            {
                case UiSfxType.SliderTick: return 0.22f;
                case UiSfxType.SoftClick: return 0.42f;
                case UiSfxType.DockNav: return 0.44f;
                case UiSfxType.CardSelect: return 0.50f;
                case UiSfxType.CardDeselect: return 0.34f;
                case UiSfxType.ToggleOn:
                case UiSfxType.ToggleOff: return 0.45f;
                case UiSfxType.ModalOpen:
                case UiSfxType.ModalClose: return 0.44f;
                case UiSfxType.CardReject: return 0.48f;
                case UiSfxType.CardDeploy: return 0.62f;
                case UiSfxType.BattleStart:
                case UiSfxType.ArScanStart: return 0.68f;
                default: return 0.45f;
            }
        }

        static float GetPitchSpread(UiSfxType type)
        {
            switch (type)
            {
                case UiSfxType.SoftClick:
                case UiSfxType.CardSelect:
                case UiSfxType.CardDeploy: return 0.045f;
                case UiSfxType.DockNav:
                case UiSfxType.SliderTick: return 0.030f;
                case UiSfxType.BattleStart:
                case UiSfxType.ArScanStart: return 0.015f;
                default: return 0.025f;
            }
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
    }
}

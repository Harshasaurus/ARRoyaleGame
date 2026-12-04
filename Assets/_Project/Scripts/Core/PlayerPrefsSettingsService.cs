using UnityEngine;

namespace Lanefront.Core
{
    /// <summary>PlayerPrefs-backed settings implementation enforcing GDD ranges.</summary>
    public sealed class PlayerPrefsSettingsService : ISettingsService
    {
        const string KeyRenderScale = "arroyale.renderScale";
        const string KeyLeftHanded = "arroyale.leftHanded";
        const string KeyShadows = "arroyale.shadows";
        const string KeyOcclusion = "arroyale.occlusion";
        const string KeyHaptics = "arroyale.haptics";
        const string KeyDebugOverlay = "arroyale.debugOverlay";
        const string KeyMusic = "arroyale.musicVol";
        const string KeySfx = "arroyale.sfxVol";
        const string KeyAiDifficulty = "arroyale.aiDifficulty";
        const string KeyDeckMask = "arroyale.deckMask";
        const uint DefaultDeckMask = 0x76543210u;

        float _renderScale;
        bool _leftHandedLayout;
        bool _shadowsEnabled;
        bool _occlusionEnabled;
        bool _hapticsEnabled;
        bool _debugOverlayEnabled;
        float _musicVolume;
        float _sfxVolume;
        int _aiDifficultyIndex;
        uint _deckMask;

        /// <summary>Loads persisted settings or falls back to canonical GDD defaults.</summary>
        public PlayerPrefsSettingsService()
        {
            _renderScale = Mathf.Clamp(PlayerPrefs.GetFloat(KeyRenderScale, 0.05f), 0.03f, 0.08f);
            _leftHandedLayout = PlayerPrefs.GetInt(KeyLeftHanded, 0) != 0;
            _shadowsEnabled = PlayerPrefs.GetInt(KeyShadows, 1) != 0;
            _occlusionEnabled = PlayerPrefs.GetInt(KeyOcclusion, 0) != 0;
            _hapticsEnabled = PlayerPrefs.GetInt(KeyHaptics, 1) != 0;
            _debugOverlayEnabled = PlayerPrefs.GetInt(KeyDebugOverlay, 0) != 0;
            _musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusic, 0.7f));
            _sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfx, 0.85f));
            _aiDifficultyIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyAiDifficulty, 1), 0, 2);
            int savedDeck = PlayerPrefs.GetInt(KeyDeckMask, unchecked((int)DefaultDeckMask));
            _deckMask = savedDeck == 0 ? DefaultDeckMask : unchecked((uint)savedDeck);
        }

        public float RenderScale
        {
            get => _renderScale;
            set => _renderScale = Mathf.Clamp(value, 0.03f, 0.08f);
        }

        public bool LeftHandedLayout
        {
            get => _leftHandedLayout;
            set => _leftHandedLayout = value;
        }

        public bool ShadowsEnabled
        {
            get => _shadowsEnabled;
            set => _shadowsEnabled = value;
        }

        public bool OcclusionEnabled
        {
            get => _occlusionEnabled;
            set => _occlusionEnabled = value;
        }

        public bool HapticsEnabled
        {
            get => _hapticsEnabled;
            set => _hapticsEnabled = value;
        }

        public bool DebugOverlayEnabled
        {
            get => _debugOverlayEnabled;
            set => _debugOverlayEnabled = value;
        }

        public float MusicVolume
        {
            get => _musicVolume;
            set => _musicVolume = Mathf.Clamp01(value);
        }

        public float SfxVolume
        {
            get => _sfxVolume;
            set => _sfxVolume = Mathf.Clamp01(value);
        }

        public int AiDifficultyIndex
        {
            get => _aiDifficultyIndex;
            set => _aiDifficultyIndex = Mathf.Clamp(value, 0, 2);
        }

        public uint DeckMask
        {
            get => _deckMask;
            set => _deckMask = value == 0u ? DefaultDeckMask : value;
        }

        /// <summary>Commits all settings to PlayerPrefs.</summary>
        public void Save()
        {
            PlayerPrefs.SetFloat(KeyRenderScale, _renderScale);
            PlayerPrefs.SetInt(KeyLeftHanded, _leftHandedLayout ? 1 : 0);
            PlayerPrefs.SetInt(KeyShadows, _shadowsEnabled ? 1 : 0);
            PlayerPrefs.SetInt(KeyOcclusion, _occlusionEnabled ? 1 : 0);
            PlayerPrefs.SetInt(KeyHaptics, _hapticsEnabled ? 1 : 0);
            PlayerPrefs.SetInt(KeyDebugOverlay, _debugOverlayEnabled ? 1 : 0);
            PlayerPrefs.SetFloat(KeyMusic, _musicVolume);
            PlayerPrefs.SetFloat(KeySfx, _sfxVolume);
            PlayerPrefs.SetInt(KeyAiDifficulty, _aiDifficultyIndex);
            PlayerPrefs.SetInt(KeyDeckMask, unchecked((int)_deckMask));
            PlayerPrefs.Save();
        }
    }
}

using System;
using Lanefront.Core;
using Lanefront.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.UI
{
    /// <summary>
    /// Standalone "Chibi Toybox Kingdom" Game Settings Modal controller.
    /// Strict 4-row layout: Left-Handed Battle Dock, Tabletop Drop Shadows, Render Quality Scale, Toy SFX Volume.
    /// Persists via PlayerPrefs (ISettingsService) and emits live update events for active BattleDocks & renderers.
    /// </summary>
    public sealed class ChibiGameSettingsModal : MonoBehaviour
    {
        [Header("Core Controls")]
        [SerializeField] ToyToggleSwitch _leftHandedSwitch;
        [SerializeField] ToyToggleSwitch _shadowsSwitch;
        [SerializeField] ToySlider _renderScaleSlider;
        [SerializeField] ToySlider _sfxVolumeSlider;
        [SerializeField] Button _closeButton;

        [Header("Behavior")]
        [SerializeField] bool _handleEventsInternally = true;
        [SerializeField] UiAudioPack _audioPack;

        ISettingsService _settings;
        UiSfxPlayer _sfx;
        bool _wired;

        public Toggle LeftHandedToggle => _leftHandedSwitch != null ? _leftHandedSwitch.Toggle : null;
        public Toggle ShadowsToggle => _shadowsSwitch != null ? _shadowsSwitch.Toggle : null;
        public Slider RenderScaleSlider => _renderScaleSlider != null ? _renderScaleSlider.Slider : null;
        public Slider SfxVolumeSlider => _sfxVolumeSlider != null ? _sfxVolumeSlider.Slider : null;
        public Button CloseButton => _closeButton;
        public bool IsOpen => gameObject.activeSelf;

        public event Action<bool> LeftHandedChanged;
        public event Action<bool> ShadowsChanged;
        public event Action<float> RenderScaleChanged;
        public event Action<float> SfxVolumeChanged;
        public event Action Closed;

        /// <summary>Binds child widget references created by ARRoyaleGameplayScreensBuilder / modal prefab builder.</summary>
        public void BindReferences(
            ToyToggleSwitch leftHandedSwitch,
            ToyToggleSwitch shadowsSwitch,
            ToySlider renderScaleSlider,
            ToySlider sfxVolumeSlider,
            Button closeButton,
            bool handleEventsInternally = true)
        {
            _leftHandedSwitch = leftHandedSwitch;
            _shadowsSwitch = shadowsSwitch;
            _renderScaleSlider = renderScaleSlider;
            _sfxVolumeSlider = sfxVolumeSlider;
            _closeButton = closeButton;
            _handleEventsInternally = handleEventsInternally;
        }

        /// <summary>Assigns persistent ISettingsService (falls back to PlayerPrefsSettingsService if omitted).</summary>
        public void BindSettings(ISettingsService settings, UiAudioPack audioPack = null)
        {
            _settings = settings ?? new PlayerPrefsSettingsService();
            if (audioPack != null)
            {
                _audioPack = audioPack;
            }
            _sfx = UiSfxPlayer.Resolve(_audioPack, _settings);
            SyncControlsFromSettings();
        }

        /// <summary>Shows the modal, refreshes controls from saved PlayerPrefs, and plays ModalOpen SFX.</summary>
        public void Open()
        {
            EnsureSettings();
            SyncControlsFromSettings();
            gameObject.SetActive(true);
            if (_handleEventsInternally)
            {
                PlaySfx(UiSfxType.ModalOpen);
            }
        }

        /// <summary>Hides the modal, saves PlayerPrefs, plays ModalClose SFX, and raises Closed.</summary>
        public void Close()
        {
            EnsureSettings();
            _settings?.Save();
            gameObject.SetActive(false);
            if (_handleEventsInternally)
            {
                PlaySfx(UiSfxType.ModalClose);
            }
            Closed?.Invoke();
        }

        void OnEnable()
        {
            if (!_handleEventsInternally || _wired)
            {
                return;
            }

            EnsureSettings();
            SyncControlsFromSettings();

            if (_leftHandedSwitch != null) _leftHandedSwitch.ValueChanged += HandleLeftHandedChanged;
            if (_shadowsSwitch != null) _shadowsSwitch.ValueChanged += HandleShadowsChanged;
            if (_renderScaleSlider != null) _renderScaleSlider.ValueChanged += HandleRenderScaleChanged;
            if (_sfxVolumeSlider != null) _sfxVolumeSlider.ValueChanged += HandleSfxVolumeChanged;
            if (_closeButton != null) _closeButton.onClick.AddListener(Close);
            _wired = true;
        }

        void OnDisable()
        {
            if (!_wired)
            {
                return;
            }

            if (_leftHandedSwitch != null) _leftHandedSwitch.ValueChanged -= HandleLeftHandedChanged;
            if (_shadowsSwitch != null) _shadowsSwitch.ValueChanged -= HandleShadowsChanged;
            if (_renderScaleSlider != null) _renderScaleSlider.ValueChanged -= HandleRenderScaleChanged;
            if (_sfxVolumeSlider != null) _sfxVolumeSlider.ValueChanged -= HandleSfxVolumeChanged;
            if (_closeButton != null) _closeButton.onClick.RemoveListener(Close);
            _wired = false;
        }

        void EnsureSettings()
        {
            if (_settings == null)
            {
                _settings = new PlayerPrefsSettingsService();
            }
            if (_sfx == null)
            {
                _sfx = UiSfxPlayer.Resolve(_audioPack, _settings);
            }
        }

        void SyncControlsFromSettings()
        {
            if (_settings == null)
            {
                return;
            }

            if (_leftHandedSwitch != null) _leftHandedSwitch.SetIsOnWithoutNotify(_settings.LeftHandedLayout);
            if (_shadowsSwitch != null) _shadowsSwitch.SetIsOnWithoutNotify(_settings.ShadowsEnabled);
            if (_renderScaleSlider != null) _renderScaleSlider.SetRangeAndValue(0.03f, 0.08f, _settings.RenderScale);
            if (_sfxVolumeSlider != null) _sfxVolumeSlider.SetRangeAndValue(0f, 1f, _settings.SfxVolume);
        }

        void HandleLeftHandedChanged(bool isOn)
        {
            EnsureSettings();
            _settings.LeftHandedLayout = isOn;
            _settings.Save();
            PlaySfx(isOn ? UiSfxType.ToggleOn : UiSfxType.ToggleOff);
            LeftHandedChanged?.Invoke(isOn);
        }

        void HandleShadowsChanged(bool isOn)
        {
            EnsureSettings();
            _settings.ShadowsEnabled = isOn;
            _settings.Save();
            PlaySfx(isOn ? UiSfxType.ToggleOn : UiSfxType.ToggleOff);
            ShadowsChanged?.Invoke(isOn);
        }

        void HandleRenderScaleChanged(float value)
        {
            EnsureSettings();
            _settings.RenderScale = value;
            _settings.Save();
            PlaySfx(UiSfxType.SliderTick);
            RenderScaleChanged?.Invoke(value);
        }

        void HandleSfxVolumeChanged(float value)
        {
            EnsureSettings();
            _settings.SfxVolume = value;
            _settings.Save();
            _sfx?.Configure(_audioPack, _settings);
            PlaySfx(UiSfxType.SliderTick);
            SfxVolumeChanged?.Invoke(value);
        }

        void PlaySfx(UiSfxType type)
        {
            EnsureSettings();
            _sfx?.Play(type);
        }
    }
}

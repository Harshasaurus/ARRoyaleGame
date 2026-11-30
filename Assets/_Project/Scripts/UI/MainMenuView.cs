using System;
using Lanefront.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.UI
{
    /// <summary>Clash Royale-styled home screen view supporting Play vs AI (Flat), Difficulty select, Settings, and Match AR.</summary>
    public sealed class MainMenuView : MonoBehaviour
    {
        [Header("Header")]
        [SerializeField] TMP_Text _titleLabel;
        [SerializeField] TMP_Text _subtitleLabel;

        [Header("Primary Actions")]
        [SerializeField] Button _playVsAiButton;
        [SerializeField] Button _openMatchArButton;
        [SerializeField] Button _difficultyButton;
        [SerializeField] TMP_Text _difficultyLabel;
        [SerializeField] Button _settingsButton;
        [SerializeField] Button _howToPlayButton;

        [Header("Modals")]
        [SerializeField] GameObject _settingsModal;
        [SerializeField] Slider _renderScaleSlider;
        [SerializeField] TMP_Text _renderScaleLabel;
        [SerializeField] Toggle _leftHandedToggle;
        [SerializeField] Toggle _shadowsToggle;
        [SerializeField] Button _settingsCloseButton;

        [SerializeField] GameObject _howToPlayModal;
        [SerializeField] Button _howToPlayCloseButton;

        ISettingsService _settings;

        public event Action PlayVsAiRequested;
        public event Action MatchArRequested;

        /// <summary>Assigns all serialized UI references from scene/editor setup tools.</summary>
        public void AssignGeneratedReferences(
            TMP_Text titleLabel,
            TMP_Text subtitleLabel,
            Button playVsAiButton,
            Button openMatchArButton,
            Button difficultyButton,
            TMP_Text difficultyLabel,
            Button settingsButton,
            Button howToPlayButton,
            GameObject settingsModal,
            Slider renderScaleSlider,
            TMP_Text renderScaleLabel,
            Toggle leftHandedToggle,
            Toggle shadowsToggle,
            Button settingsCloseButton,
            GameObject howToPlayModal,
            Button howToPlayCloseButton)
        {
            _titleLabel = titleLabel;
            _subtitleLabel = subtitleLabel;
            _playVsAiButton = playVsAiButton;
            _openMatchArButton = openMatchArButton;
            _difficultyButton = difficultyButton;
            _difficultyLabel = difficultyLabel;
            _settingsButton = settingsButton;
            _howToPlayButton = howToPlayButton;
            _settingsModal = settingsModal;
            _renderScaleSlider = renderScaleSlider;
            _renderScaleLabel = renderScaleLabel;
            _leftHandedToggle = leftHandedToggle;
            _shadowsToggle = shadowsToggle;
            _settingsCloseButton = settingsCloseButton;
            _howToPlayModal = howToPlayModal;
            _howToPlayCloseButton = howToPlayCloseButton;
        }

        /// <summary>Binds persistent user settings onto the menu widgets cleanly.</summary>
        public void BindSettings(ISettingsService settings)
        {
            _settings = settings;
            RefreshDifficultyLabel();

            if (_renderScaleSlider != null && _settings != null)
            {
                _renderScaleSlider.minValue = 0.03f;
                _renderScaleSlider.maxValue = 0.08f;
                _renderScaleSlider.SetValueWithoutNotify(_settings.RenderScale);
                UpdateRenderScaleLabel(_settings.RenderScale);
            }

            if (_leftHandedToggle != null && _settings != null)
            {
                _leftHandedToggle.SetIsOnWithoutNotify(_settings.LeftHandedLayout);
            }

            if (_shadowsToggle != null && _settings != null)
            {
                _shadowsToggle.SetIsOnWithoutNotify(_settings.ShadowsEnabled);
            }
        }

        void OnEnable()
        {
            if (_playVsAiButton != null) _playVsAiButton.onClick.AddListener(HandlePlayVsAiClicked);
            if (_openMatchArButton != null) _openMatchArButton.onClick.AddListener(HandleMatchArClicked);
            if (_difficultyButton != null) _difficultyButton.onClick.AddListener(HandleDifficultyCycled);
            if (_settingsButton != null) _settingsButton.onClick.AddListener(HandleOpenSettings);
            if (_settingsCloseButton != null) _settingsCloseButton.onClick.AddListener(HandleCloseSettings);
            if (_howToPlayButton != null) _howToPlayButton.onClick.AddListener(HandleOpenHowToPlay);
            if (_howToPlayCloseButton != null) _howToPlayCloseButton.onClick.AddListener(HandleCloseHowToPlay);
            if (_renderScaleSlider != null) _renderScaleSlider.onValueChanged.AddListener(HandleRenderScaleChanged);
            if (_leftHandedToggle != null) _leftHandedToggle.onValueChanged.AddListener(HandleLeftHandedChanged);
            if (_shadowsToggle != null) _shadowsToggle.onValueChanged.AddListener(HandleShadowsChanged);
        }

        void OnDisable()
        {
            if (_playVsAiButton != null) _playVsAiButton.onClick.RemoveListener(HandlePlayVsAiClicked);
            if (_openMatchArButton != null) _openMatchArButton.onClick.RemoveListener(HandleMatchArClicked);
            if (_difficultyButton != null) _difficultyButton.onClick.RemoveListener(HandleDifficultyCycled);
            if (_settingsButton != null) _settingsButton.onClick.RemoveListener(HandleOpenSettings);
            if (_settingsCloseButton != null) _settingsCloseButton.onClick.RemoveListener(HandleCloseSettings);
            if (_howToPlayButton != null) _howToPlayButton.onClick.RemoveListener(HandleOpenHowToPlay);
            if (_howToPlayCloseButton != null) _howToPlayCloseButton.onClick.RemoveListener(HandleCloseHowToPlay);
            if (_renderScaleSlider != null) _renderScaleSlider.onValueChanged.RemoveListener(HandleRenderScaleChanged);
            if (_leftHandedToggle != null) _leftHandedToggle.onValueChanged.RemoveListener(HandleLeftHandedChanged);
            if (_shadowsToggle != null) _shadowsToggle.onValueChanged.RemoveListener(HandleShadowsChanged);
        }

        /// <summary>Updates header labels cleanly on screen load.</summary>
        public void SetHeader(string title, string subtitle)
        {
            if (_titleLabel != null) _titleLabel.text = title;
            if (_subtitleLabel != null) _subtitleLabel.text = subtitle;
        }

        void RefreshDifficultyLabel()
        {
            if (_difficultyLabel == null)
            {
                return;
            }

            int idx = _settings != null ? _settings.AiDifficultyIndex : 1;
            _difficultyLabel.text = idx switch
            {
                0 => "AI: EASY (1.0s)",
                2 => "AI: HARD (0.2s)",
                _ => "AI: NORMAL (0.5s)"
            };
        }

        void HandleDifficultyCycled()
        {
            if (_settings == null)
            {
                return;
            }

            _settings.AiDifficultyIndex = (_settings.AiDifficultyIndex + 1) % 3;
            _settings.Save();
            RefreshDifficultyLabel();
        }

        void HandleOpenSettings()
        {
            if (_settingsModal != null) _settingsModal.SetActive(true);
        }

        void HandleCloseSettings()
        {
            if (_settingsModal != null) _settingsModal.SetActive(false);
        }

        void HandleOpenHowToPlay()
        {
            if (_howToPlayModal != null) _howToPlayModal.SetActive(true);
        }

        void HandleCloseHowToPlay()
        {
            if (_howToPlayModal != null) _howToPlayModal.SetActive(false);
        }

        void HandleRenderScaleChanged(float val)
        {
            if (_settings == null)
            {
                return;
            }

            _settings.RenderScale = val;
            _settings.Save();
            UpdateRenderScaleLabel(_settings.RenderScale);
        }

        void UpdateRenderScaleLabel(float val)
        {
            if (_renderScaleLabel != null)
            {
                _renderScaleLabel.SetText("Board Scale: {0:0.00} m/sim ({1:0.00} m)", val, val * 16f);
            }
        }

        void HandleLeftHandedChanged(bool on)
        {
            if (_settings == null)
            {
                return;
            }

            _settings.LeftHandedLayout = on;
            _settings.Save();
        }

        void HandleShadowsChanged(bool on)
        {
            if (_settings == null)
            {
                return;
            }

            _settings.ShadowsEnabled = on;
            _settings.Save();
        }

        void HandlePlayVsAiClicked() => PlayVsAiRequested?.Invoke();
        void HandleMatchArClicked() => MatchArRequested?.Invoke();
    }
}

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

        [Header("Clash Dock & Deck Shortcuts")]
        [SerializeField] Button _matRibbonButton;
        [SerializeField] Button _matCardButton;
        [SerializeField] Button _matDockButton;
        [SerializeField] Button _deckCardButton;
        [SerializeField] Button _cardsDockButton;
        [SerializeField] Button _battleDockButton;
        [SerializeField] Button _partyTopButton;
        [SerializeField] Button _partyDockButton;
        [SerializeField] Button _settingsDockButton;
        [SerializeField] GameObject _deckModal;
        [SerializeField] Button _deckCloseButton;
        [SerializeField] GameObject _partyModal;
        [SerializeField] Button _partyCloseButton;

        [Header("Audio")]
        [SerializeField] UiAudioPack _audioPack;
        [SerializeField] Slider _sfxVolumeSlider;
        [SerializeField] TMP_Text _sfxVolumeLabel;

        ISettingsService _settings;
        UiSfxPlayer _sfx;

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

        /// <summary>Assigns Clash-styled dock tabs, mat banner, deck showcase modal, and party modal shortcuts.</summary>
        public void AssignDockAndModalReferences(
            Button matRibbonButton,
            Button matCardButton,
            Button matDockButton,
            Button deckCardButton,
            Button cardsDockButton,
            Button battleDockButton,
            Button partyTopButton,
            Button partyDockButton,
            Button settingsDockButton,
            GameObject deckModal,
            Button deckCloseButton,
            GameObject partyModal,
            Button partyCloseButton)
        {
            _matRibbonButton = matRibbonButton;
            _matCardButton = matCardButton;
            _matDockButton = matDockButton;
            _deckCardButton = deckCardButton;
            _cardsDockButton = cardsDockButton;
            _battleDockButton = battleDockButton;
            _partyTopButton = partyTopButton;
            _partyDockButton = partyDockButton;
            _settingsDockButton = settingsDockButton;
            _deckModal = deckModal;
            _deckCloseButton = deckCloseButton;
            _partyModal = partyModal;
            _partyCloseButton = partyCloseButton;
        }

        /// <summary>Assigns optional audio clip bank and SFX volume slider inside Settings modal.</summary>
        public void AssignAudioReferences(UiAudioPack audioPack, Slider sfxVolumeSlider, TMP_Text sfxVolumeLabel)
        {
            _audioPack = audioPack;
            _sfxVolumeSlider = sfxVolumeSlider;
            _sfxVolumeLabel = sfxVolumeLabel;
        }

        /// <summary>Binds persistent user settings onto the menu widgets cleanly.</summary>
        public void BindSettings(ISettingsService settings)
        {
            _settings = settings;
            _sfx = UiSfxPlayer.Resolve(_audioPack, _settings);
            RefreshDifficultyLabel();

            if (_sfxVolumeSlider != null && _settings != null)
            {
                _sfxVolumeSlider.minValue = 0f;
                _sfxVolumeSlider.maxValue = 1f;
                _sfxVolumeSlider.SetValueWithoutNotify(_settings.SfxVolume);
                UpdateSfxVolumeLabel(_settings.SfxVolume);
            }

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
            if (_sfxVolumeSlider != null) _sfxVolumeSlider.onValueChanged.AddListener(HandleSfxVolumeChanged);
            if (_leftHandedToggle != null) _leftHandedToggle.onValueChanged.AddListener(HandleLeftHandedChanged);
            if (_shadowsToggle != null) _shadowsToggle.onValueChanged.AddListener(HandleShadowsChanged);
            if (_matRibbonButton != null) _matRibbonButton.onClick.AddListener(HandleMatchArClicked);
            if (_matCardButton != null) _matCardButton.onClick.AddListener(HandleMatchArClicked);
            if (_matDockButton != null) _matDockButton.onClick.AddListener(HandleMatDockClicked);
            if (_deckCardButton != null) _deckCardButton.onClick.AddListener(HandleOpenDeck);
            if (_cardsDockButton != null) _cardsDockButton.onClick.AddListener(HandleOpenDeck);
            if (_deckCloseButton != null) _deckCloseButton.onClick.AddListener(HandleCloseDeck);
            if (_battleDockButton != null) _battleDockButton.onClick.AddListener(HandlePlayVsAiClicked);
            if (_partyTopButton != null) _partyTopButton.onClick.AddListener(HandleOpenParty);
            if (_partyDockButton != null) _partyDockButton.onClick.AddListener(HandleOpenParty);
            if (_partyCloseButton != null) _partyCloseButton.onClick.AddListener(HandleCloseParty);
            if (_settingsDockButton != null) _settingsDockButton.onClick.AddListener(HandleOpenSettings);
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
            if (_sfxVolumeSlider != null) _sfxVolumeSlider.onValueChanged.RemoveListener(HandleSfxVolumeChanged);
            if (_leftHandedToggle != null) _leftHandedToggle.onValueChanged.RemoveListener(HandleLeftHandedChanged);
            if (_shadowsToggle != null) _shadowsToggle.onValueChanged.RemoveListener(HandleShadowsChanged);
            if (_matRibbonButton != null) _matRibbonButton.onClick.RemoveListener(HandleMatchArClicked);
            if (_matCardButton != null) _matCardButton.onClick.RemoveListener(HandleMatchArClicked);
            if (_matDockButton != null) _matDockButton.onClick.RemoveListener(HandleMatDockClicked);
            if (_deckCardButton != null) _deckCardButton.onClick.RemoveListener(HandleOpenDeck);
            if (_cardsDockButton != null) _cardsDockButton.onClick.RemoveListener(HandleOpenDeck);
            if (_deckCloseButton != null) _deckCloseButton.onClick.RemoveListener(HandleCloseDeck);
            if (_battleDockButton != null) _battleDockButton.onClick.RemoveListener(HandlePlayVsAiClicked);
            if (_partyTopButton != null) _partyTopButton.onClick.RemoveListener(HandleOpenParty);
            if (_partyDockButton != null) _partyDockButton.onClick.RemoveListener(HandleOpenParty);
            if (_partyCloseButton != null) _partyCloseButton.onClick.RemoveListener(HandleCloseParty);
            if (_settingsDockButton != null) _settingsDockButton.onClick.RemoveListener(HandleOpenSettings);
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
            PlaySfx(UiSfxType.SoftClick);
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
            PlaySfx(UiSfxType.ModalOpen);
            if (_settingsModal != null) _settingsModal.SetActive(true);
        }

        void HandleCloseSettings()
        {
            PlaySfx(UiSfxType.ModalClose);
            if (_settingsModal != null) _settingsModal.SetActive(false);
        }

        void HandleOpenHowToPlay()
        {
            PlaySfx(UiSfxType.ModalOpen);
            if (_howToPlayModal != null) _howToPlayModal.SetActive(true);
        }

        void HandleCloseHowToPlay()
        {
            PlaySfx(UiSfxType.ModalClose);
            if (_howToPlayModal != null) _howToPlayModal.SetActive(false);
        }

        void HandleOpenDeck()
        {
            PlaySfx(UiSfxType.CardSelect);
            if (_deckModal != null) _deckModal.SetActive(true);
        }

        void HandleCloseDeck()
        {
            PlaySfx(UiSfxType.ModalClose);
            if (_deckModal != null) _deckModal.SetActive(false);
        }

        void HandleOpenParty()
        {
            PlaySfx(UiSfxType.ModalOpen);
            if (_partyModal != null) _partyModal.SetActive(true);
        }

        void HandleCloseParty()
        {
            PlaySfx(UiSfxType.ModalClose);
            if (_partyModal != null) _partyModal.SetActive(false);
        }

        void HandleRenderScaleChanged(float val)
        {
            PlaySfx(UiSfxType.SliderTick);
            if (_settings == null)
            {
                return;
            }

            _settings.RenderScale = val;
            _settings.Save();
            UpdateRenderScaleLabel(_settings.RenderScale);
        }

        void HandleSfxVolumeChanged(float val)
        {
            if (_settings != null)
            {
                _settings.SfxVolume = val;
                _settings.Save();
            }

            UpdateSfxVolumeLabel(val);
            if (_sfx != null)
            {
                _sfx.Configure(_audioPack, _settings);
            }
            PlaySfx(UiSfxType.SliderTick);
        }

        void UpdateRenderScaleLabel(float val)
        {
            if (_renderScaleLabel != null)
            {
                _renderScaleLabel.SetText("Board Scale: {0:0.00} m/sim ({1:0.00} m)", val, val * 16f);
            }
        }

        void UpdateSfxVolumeLabel(float val)
        {
            if (_sfxVolumeLabel != null)
            {
                _sfxVolumeLabel.SetText("UI Sound Effects: {0}%", Mathf.RoundToInt(val * 100f));
            }
        }

        void HandleLeftHandedChanged(bool on)
        {
            PlaySfx(on ? UiSfxType.ToggleOn : UiSfxType.ToggleOff);
            if (_settings == null)
            {
                return;
            }

            _settings.LeftHandedLayout = on;
            _settings.Save();
        }

        void HandleShadowsChanged(bool on)
        {
            PlaySfx(on ? UiSfxType.ToggleOn : UiSfxType.ToggleOff);
            if (_settings == null)
            {
                return;
            }

            _settings.ShadowsEnabled = on;
            _settings.Save();
        }

        void HandlePlayVsAiClicked()
        {
            PlaySfx(UiSfxType.BattleStart);
            PlayVsAiRequested?.Invoke();
        }

        void HandleMatchArClicked()
        {
            PlaySfx(UiSfxType.ArScanStart);
            MatchArRequested?.Invoke();
        }

        void HandleMatDockClicked()
        {
            PlaySfx(UiSfxType.DockNav);
            MatchArRequested?.Invoke();
        }

        void PlaySfx(UiSfxType type)
        {
            if (_sfx == null)
            {
                _sfx = UiSfxPlayer.Resolve(_audioPack, _settings);
            }

            _sfx?.Play(type);
        }
    }
}

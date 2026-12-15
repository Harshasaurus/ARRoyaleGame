using System;
using System.Collections.Generic;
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
        [SerializeField] Button _replayButton;
        [SerializeField] GameObject _deckModal;
        [SerializeField] Button _deckCloseButton;
        [SerializeField] TMP_Text _deckHeaderLabel;
        [SerializeField] TMP_Text _deckFeatureSubLabel;
        [SerializeField] Button[] _deckCardButtons;
        [SerializeField] Image[] _deckCardFrames;
        [SerializeField] GameObject[] _deckCardBadges;
        [SerializeField] GameObject _partyModal;
        [SerializeField] Button _partyCloseButton;
        [SerializeField] TMP_Text _partyStatusLabel;
        [SerializeField] TMP_Text _partyRoomCodeLabel;
        [SerializeField] Button _partyArenaToggleButton;
        [SerializeField] TMP_Text _partyArenaToggleLabel;
        [SerializeField] Button _partyHostButton;
        [SerializeField] Button _partyStartDuelButton;
        [SerializeField] TMP_InputField _partyJoinInput;
        [SerializeField] Button _partyJoinButton;
        [SerializeField] Button _partyLeaveButton;
        [SerializeField] Button _partyRefreshButton;
        [SerializeField] GameObject _partyRoomsSection;
        [SerializeField] TMP_Text _partyRoomsEmptyLabel;
        [SerializeField] Button[] _partyRoomButtons;
        [SerializeField] TMP_Text[] _partyRoomLabels;

        [Header("Audio")]
        [SerializeField] UiAudioPack _audioPack;
        [SerializeField] Slider _sfxVolumeSlider;
        [SerializeField] TMP_Text _sfxVolumeLabel;

        [Header("Chibi Home Upgrade (Phase 3)")]
        [SerializeField] BottomNavDock _chibiBottomDock;
        [SerializeField] Button[] _difficultyPresetButtons;
        [SerializeField] Image[] _difficultyPresetBgs;
        [SerializeField] TMP_Text[] _difficultyPresetLabels;
        [SerializeField] Sprite _diffActiveSprite;
        [SerializeField] Sprite _diffInactiveSprite;
        [SerializeField] Image[] _homeMiniDeckIcons;
        [SerializeField] TMP_Text[] _homeMiniDeckCosts;
        [SerializeField] Sprite[] _cardArtSprites;
        [SerializeField] TMP_Text _homeAvgPillLabel;

        [Header("Chibi Meta Screens (Phase 4)")]
        [SerializeField] ChibiDeckBuilderScreen _chibiDeckScreen;
        [SerializeField] ChibiWifiPartyScreen _chibiWifiScreen;
        [SerializeField] BottomNavDock _guideBottomDock;
        [SerializeField] Button _guideBackToBattleButton;
        [SerializeField] TMP_Text _trophyValueLabel;
        [SerializeField] TMP_Text _levelValueLabel;

        static readonly byte[] CardCosts = { 2, 3, 3, 5, 4, 3, 4, 6, 4, 3, 2, 3 };
        static readonly string[] DiffNames = { "Easy", "Normal", "Hard" };

        readonly List<DiscoveredRoomInfo> _cachedRooms = new List<DiscoveredRoomInfo>(4);
        readonly byte[] _decodedDeckScratch = new byte[8];
        UnityEngine.Events.UnityAction[] _deckButtonActions;
        UnityEngine.Events.UnityAction[] _diffButtonActions;
        ISettingsService _settings;
        UiSfxPlayer _sfx;
        bool _partyUseArArena;

        public event Action PlayVsAiRequested;
        public event Action MatchArRequested;
        public event Action WatchReplayRequested;
        public event Action<uint> DeckMaskChanged;
        public event Action PartyOpened;
        public event Action PartyClosed;
        public event Action PartyRefreshRequested;
        public event Action<bool> HostPartyRequested;
        public event Action<string> JoinPartyRequested;
        public event Action<DiscoveredRoomInfo> JoinDiscoveredRoomRequested;
        public event Action StartPartyDuelRequested;
        public event Action<bool> PartyArenaModeChanged;
        public event Action LeavePartyRequested;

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

        /// <summary>Assigns interactive 12-card Deck Builder widgets and TopBar Replay button cleanly.</summary>
        public void AssignDeckBuilderReferences(
            Button replayButton,
            TMP_Text deckHeaderLabel,
            TMP_Text deckFeatureSubLabel,
            Button[] deckCardButtons,
            Image[] deckCardFrames,
            GameObject[] deckCardBadges)
        {
            _replayButton = replayButton;
            _deckHeaderLabel = deckHeaderLabel;
            _deckFeatureSubLabel = deckFeatureSubLabel;
            _deckCardButtons = deckCardButtons;
            _deckCardFrames = deckCardFrames;
            _deckCardBadges = deckCardBadges;
        }

        /// <summary>Assigns Chibi Toybox Home Page widgets (dock, 3-way difficulty pills, and 8 mini deck thumbnails).</summary>
        public void AssignChibiHomeReferences(
            BottomNavDock chibiBottomDock,
            Button[] difficultyPresetButtons,
            Image[] difficultyPresetBgs,
            TMP_Text[] difficultyPresetLabels,
            Sprite diffActiveSprite,
            Sprite diffInactiveSprite,
            Image[] homeMiniDeckIcons,
            TMP_Text[] homeMiniDeckCosts,
            Sprite[] cardArtSprites,
            TMP_Text homeAvgPillLabel)
        {
            _chibiBottomDock = chibiBottomDock;
            _difficultyPresetButtons = difficultyPresetButtons;
            _difficultyPresetBgs = difficultyPresetBgs;
            _difficultyPresetLabels = difficultyPresetLabels;
            _diffActiveSprite = diffActiveSprite;
            _diffInactiveSprite = diffInactiveSprite;
            _homeMiniDeckIcons = homeMiniDeckIcons;
            _homeMiniDeckCosts = homeMiniDeckCosts;
            _cardArtSprites = cardArtSprites;
            _homeAvgPillLabel = homeAvgPillLabel;
        }

        /// <summary>Wires Phase 4 Chibi Deck Builder and 2P Wi-Fi Party full screens cleanly.</summary>
        public void AssignChibiMetaScreens(ChibiDeckBuilderScreen deckScreen, ChibiWifiPartyScreen wifiScreen)
        {
            _chibiDeckScreen = deckScreen;
            _chibiWifiScreen = wifiScreen;
        }

        /// <summary>Wires full-screen Guide tab BottomNavDock and back button cleanly.</summary>
        public void AssignChibiGuideReferences(BottomNavDock guideDock, Button guideBackButton)
        {
            _guideBottomDock = guideDock;
            _guideBackToBattleButton = guideBackButton;
        }

        /// <summary>Assigns Home Profile Trophy & King Level labels updated from ARRoyalePlayerProgress.</summary>
        public void AssignChibiPlayerStats(TMP_Text trophyValueLabel, TMP_Text levelValueLabel)
        {
            _trophyValueLabel = trophyValueLabel;
            _levelValueLabel = levelValueLabel;
        }

        /// <summary>Refreshes Home Profile Trophy count and King Level from PlayerPrefs progress.</summary>
        public void RefreshPlayerProgress()
        {
            if (_trophyValueLabel != null)
            {
                _trophyValueLabel.text = ARRoyalePlayerProgress.Trophies.ToString("N0");
            }
            if (_levelValueLabel != null)
            {
                _levelValueLabel.text = $"LVL {ARRoyalePlayerProgress.Level}";
            }
        }

        /// <summary>Shows or hides the quick TopBar Watch Replay button based on whether a saved match exists.</summary>
        public void SetReplayAvailable(bool available)
        {
            if (_replayButton != null)
            {
                _replayButton.gameObject.SetActive(available);
            }
        }

        /// <summary>Assigns optional audio clip bank and SFX volume slider inside Settings modal.</summary>
        public void AssignAudioReferences(UiAudioPack audioPack, Slider sfxVolumeSlider, TMP_Text sfxVolumeLabel)
        {
            _audioPack = audioPack;
            _sfxVolumeSlider = sfxVolumeSlider;
            _sfxVolumeLabel = sfxVolumeLabel;
        }

        /// <summary>Assigns 2-player M4 Party Lobby modal controls generated by M2ProjectSetup.</summary>
        public void AssignPartyLobbyReferences(
            TMP_Text statusLabel,
            TMP_Text roomCodeLabel,
            Button arenaToggleButton,
            TMP_Text arenaToggleLabel,
            Button hostButton,
            Button startDuelButton,
            TMP_InputField joinInput,
            Button joinButton,
            Button leaveButton)
        {
            _partyStatusLabel = statusLabel;
            _partyRoomCodeLabel = roomCodeLabel;
            _partyArenaToggleButton = arenaToggleButton;
            _partyArenaToggleLabel = arenaToggleLabel;
            _partyHostButton = hostButton;
            _partyStartDuelButton = startDuelButton;
            _partyJoinInput = joinInput;
            _partyJoinButton = joinButton;
            _partyLeaveButton = leaveButton;
        }

        /// <summary>Assigns Wi-Fi / Hotspot auto-discovery list rows and Refresh button inside Party modal.</summary>
        public void AssignPartyRoomListReferences(
            Button refreshButton,
            GameObject roomsSection,
            TMP_Text roomsEmptyLabel,
            Button[] roomButtons,
            TMP_Text[] roomLabels)
        {
            _partyRefreshButton = refreshButton;
            _partyRoomsSection = roomsSection;
            _partyRoomsEmptyLabel = roomsEmptyLabel;
            _partyRoomButtons = roomButtons;
            _partyRoomLabels = roomLabels;
        }

        /// <summary>Populates available Wi-Fi / Hotspot host rooms in the Multiplayer modal cleanly.</summary>
        public void UpdateDiscoveredRooms(IReadOnlyList<DiscoveredRoomInfo> rooms)
        {
            _cachedRooms.Clear();
            if (rooms != null)
            {
                for (int i = 0; i < rooms.Count; i++)
                {
                    _cachedRooms.Add(rooms[i]);
                }
            }

            if (_chibiWifiScreen != null)
            {
                _chibiWifiScreen.ApplyDiscoveredRooms(_cachedRooms);
            }

            int btnCount = _partyRoomButtons != null ? _partyRoomButtons.Length : 0;
            int visibleCount = Mathf.Min(_cachedRooms.Count, btnCount);

            if (_partyRoomsEmptyLabel != null)
            {
                _partyRoomsEmptyLabel.gameObject.SetActive(visibleCount == 0);
            }

            for (int i = 0; i < btnCount; i++)
            {
                Button btn = _partyRoomButtons[i];
                if (btn == null)
                {
                    continue;
                }

                bool show = i < visibleCount;
                btn.gameObject.SetActive(show);
                if (show && _partyRoomLabels != null && i < _partyRoomLabels.Length && _partyRoomLabels[i] != null)
                {
                    DiscoveredRoomInfo r = _cachedRooms[i];
                    string arenaTag = r.UseArArena ? "AR Table" : "Flat 3D";
                    _partyRoomLabels[i].text = $"{r.RoomCode}  ·  {r.HostIp}  ·  {arenaTag}";
                }
            }
        }

        /// <summary>Updates Party Lobby controls cleanly from MultiplayerSessionController state.</summary>
        public void UpdatePartyLobbyState(
            string statusText,
            string roomCodeText,
            bool isHosting,
            bool isInLobby,
            bool canStartDuel,
            bool useArArena,
            bool isBusy)
        {
            _partyUseArArena = useArArena;

            if (_chibiWifiScreen != null)
            {
                _chibiWifiScreen.ApplyLobbyState(statusText, roomCodeText, isHosting, isInLobby, canStartDuel, useArArena, isBusy);
            }

            if (_partyStatusLabel != null)
            {
                _partyStatusLabel.text = statusText;
            }

            if (_partyRoomCodeLabel != null)
            {
                _partyRoomCodeLabel.gameObject.SetActive(true);
                _partyRoomCodeLabel.text = string.IsNullOrEmpty(roomCodeText) ? "ROOM CODE: -------" : roomCodeText;
            }

            if (_partyArenaToggleLabel != null && _chibiWifiScreen == null)
            {
                _partyArenaToggleLabel.text = useArArena ? "Arena: AR Table (BattleMat)" : "Arena: Flat 3D Tabletop";
            }

            if (_partyArenaToggleButton != null)
            {
                _partyArenaToggleButton.interactable = !isInLobby || isHosting;
            }

            if (_partyHostButton != null)
            {
                _partyHostButton.gameObject.SetActive(!isInLobby);
                _partyHostButton.interactable = !isBusy;
            }

            if (_partyJoinInput != null)
            {
                _partyJoinInput.gameObject.SetActive(!isInLobby);
                _partyJoinInput.interactable = !isBusy;
            }

            if (_partyJoinButton != null)
            {
                _partyJoinButton.gameObject.SetActive(!isInLobby);
                _partyJoinButton.interactable = !isBusy;
            }

            if (_partyStartDuelButton != null)
            {
                _partyStartDuelButton.gameObject.SetActive(isHosting && isInLobby);
                _partyStartDuelButton.interactable = canStartDuel;
            }

            if (_partyLeaveButton != null)
            {
                _partyLeaveButton.gameObject.SetActive(isInLobby);
            }

            if (_partyRoomsSection != null)
            {
                _partyRoomsSection.SetActive(!isInLobby);
            }

            if (_partyRefreshButton != null)
            {
                _partyRefreshButton.interactable = !isBusy && !isInLobby;
            }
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

            RefreshDeckBuilderUi();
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
            if (_guideBackToBattleButton != null) _guideBackToBattleButton.onClick.AddListener(HandleCloseHowToPlay);
            if (_guideBottomDock != null) _guideBottomDock.TabSelected += HandleChibiDockTabSelected;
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
            if (_partyArenaToggleButton != null) _partyArenaToggleButton.onClick.AddListener(HandlePartyArenaToggled);
            if (_partyHostButton != null) _partyHostButton.onClick.AddListener(HandlePartyHostClicked);
            if (_partyStartDuelButton != null) _partyStartDuelButton.onClick.AddListener(HandlePartyStartDuelClicked);
            if (_partyJoinButton != null) _partyJoinButton.onClick.AddListener(HandlePartyJoinClicked);
            if (_partyLeaveButton != null) _partyLeaveButton.onClick.AddListener(HandlePartyLeaveClicked);
            if (_partyRefreshButton != null) _partyRefreshButton.onClick.AddListener(HandlePartyRefreshClicked);
            WireRoomRowButtons(true);
            WireDeckBuilderButtons(true);
            if (_settingsDockButton != null) _settingsDockButton.onClick.AddListener(HandleOpenSettings);
            if (_replayButton != null) _replayButton.onClick.AddListener(HandleReplayClicked);
            if (_chibiBottomDock != null) _chibiBottomDock.TabSelected += HandleChibiDockTabSelected;
            if (_chibiDeckScreen != null)
            {
                _chibiDeckScreen.DeckMaskChanged += HandleChibiDeckMaskChanged;
                _chibiDeckScreen.TestDeckRequested += HandlePlayVsAiClicked;
                _chibiDeckScreen.BackToBattleRequested += HandleCloseDeck;
                _chibiDeckScreen.DockTabRequested += HandleChibiDockTabSelected;
            }
            if (_chibiWifiScreen != null)
            {
                _chibiWifiScreen.BackToBattleRequested += HandleCloseParty;
                _chibiWifiScreen.DockTabRequested += HandleChibiDockTabSelected;
            }
            WireDifficultyPresetButtons(true);
            RefreshPlayerProgress();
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
            if (_guideBackToBattleButton != null) _guideBackToBattleButton.onClick.RemoveListener(HandleCloseHowToPlay);
            if (_guideBottomDock != null) _guideBottomDock.TabSelected -= HandleChibiDockTabSelected;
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
            if (_partyArenaToggleButton != null) _partyArenaToggleButton.onClick.RemoveListener(HandlePartyArenaToggled);
            if (_partyHostButton != null) _partyHostButton.onClick.RemoveListener(HandlePartyHostClicked);
            if (_partyStartDuelButton != null) _partyStartDuelButton.onClick.RemoveListener(HandlePartyStartDuelClicked);
            if (_partyJoinButton != null) _partyJoinButton.onClick.RemoveListener(HandlePartyJoinClicked);
            if (_partyLeaveButton != null) _partyLeaveButton.onClick.RemoveListener(HandlePartyLeaveClicked);
            if (_partyRefreshButton != null) _partyRefreshButton.onClick.RemoveListener(HandlePartyRefreshClicked);
            WireRoomRowButtons(false);
            WireDeckBuilderButtons(false);
            if (_settingsDockButton != null) _settingsDockButton.onClick.RemoveListener(HandleOpenSettings);
            if (_replayButton != null) _replayButton.onClick.RemoveListener(HandleReplayClicked);
            if (_chibiBottomDock != null) _chibiBottomDock.TabSelected -= HandleChibiDockTabSelected;
            if (_chibiDeckScreen != null)
            {
                _chibiDeckScreen.DeckMaskChanged -= HandleChibiDeckMaskChanged;
                _chibiDeckScreen.TestDeckRequested -= HandlePlayVsAiClicked;
                _chibiDeckScreen.BackToBattleRequested -= HandleCloseDeck;
                _chibiDeckScreen.DockTabRequested -= HandleChibiDockTabSelected;
            }
            if (_chibiWifiScreen != null)
            {
                _chibiWifiScreen.BackToBattleRequested -= HandleCloseParty;
                _chibiWifiScreen.DockTabRequested -= HandleChibiDockTabSelected;
            }
            WireDifficultyPresetButtons(false);
        }

        /// <summary>Updates header labels cleanly on screen load.</summary>
        public void SetHeader(string title, string subtitle)
        {
            if (_titleLabel != null) _titleLabel.text = title;
            if (_subtitleLabel != null) _subtitleLabel.text = subtitle;
        }

        void RefreshDifficultyLabel()
        {
            int idx = _settings != null ? _settings.AiDifficultyIndex : 1;
            if (_difficultyLabel != null)
            {
                _difficultyLabel.text = idx switch
                {
                    0 => "AI: EASY (1.0s)",
                    2 => "AI: HARD (0.2s)",
                    _ => "AI: NORMAL (0.5s)"
                };
            }

            if (_difficultyPresetButtons != null)
            {
                for (int i = 0; i < _difficultyPresetButtons.Length; i++)
                {
                    bool active = i == idx;
                    if (_difficultyPresetBgs != null && i < _difficultyPresetBgs.Length && _difficultyPresetBgs[i] != null)
                    {
                        if (_diffActiveSprite != null && _diffInactiveSprite != null)
                        {
                            _difficultyPresetBgs[i].sprite = active ? _diffActiveSprite : _diffInactiveSprite;
                        }
                        _difficultyPresetBgs[i].color = Color.white;
                    }

                    if (_difficultyPresetLabels != null && i < _difficultyPresetLabels.Length && _difficultyPresetLabels[i] != null)
                    {
                        string baseName = i < DiffNames.Length ? DiffNames[i] : string.Empty;
                        _difficultyPresetLabels[i].text = baseName;
                        _difficultyPresetLabels[i].color = active
                            ? Color.white
                            : new Color32(0x6B, 0x5F, 0x7A, 0xFF);
                    }
                }
            }
        }

        void WireDifficultyPresetButtons(bool add)
        {
            if (_difficultyPresetButtons == null || _difficultyPresetButtons.Length == 0)
            {
                return;
            }

            if (_diffButtonActions == null || _diffButtonActions.Length != _difficultyPresetButtons.Length)
            {
                _diffButtonActions = new UnityEngine.Events.UnityAction[_difficultyPresetButtons.Length];
                for (int i = 0; i < _difficultyPresetButtons.Length; i++)
                {
                    int captured = i;
                    _diffButtonActions[i] = () => HandleDifficultySelected(captured);
                }
            }

            for (int i = 0; i < _difficultyPresetButtons.Length; i++)
            {
                Button btn = _difficultyPresetButtons[i];
                if (btn == null) continue;
                if (add) btn.onClick.AddListener(_diffButtonActions[i]);
                else btn.onClick.RemoveListener(_diffButtonActions[i]);
            }
        }

        void HandleDifficultySelected(int index)
        {
            PlaySfx(UiSfxType.SoftClick);
            if (_settings != null)
            {
                _settings.AiDifficultyIndex = Mathf.Clamp(index, 0, 2);
                _settings.Save();
            }
            RefreshDifficultyLabel();
        }

        void HandleChibiDockTabSelected(int tabIndex)
        {
            if (_deckModal != null && tabIndex != 1) _deckModal.SetActive(false);
            if (_partyModal != null && tabIndex != 2) _partyModal.SetActive(false);
            if (_howToPlayModal != null && tabIndex != 3) _howToPlayModal.SetActive(false);

            if (_chibiBottomDock != null) _chibiBottomDock.SetActiveTab(tabIndex, notify: false);
            if (_guideBottomDock != null) _guideBottomDock.SetActiveTab(tabIndex, notify: false);

            switch (tabIndex)
            {
                case 0:
                    PlaySfx(UiSfxType.DockNav);
                    break;
                case 1:
                    HandleOpenDeck();
                    break;
                case 2:
                    HandleOpenParty();
                    break;
                case 3:
                    HandleOpenHowToPlay();
                    break;
            }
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
            if (_deckModal != null) _deckModal.SetActive(false);
            if (_partyModal != null) _partyModal.SetActive(false);
            if (_howToPlayModal != null) _howToPlayModal.SetActive(true);
            if (_chibiBottomDock != null) _chibiBottomDock.SetActiveTab(3, false);
            if (_guideBottomDock != null) _guideBottomDock.SetActiveTab(3, false);
        }

        void HandleCloseHowToPlay()
        {
            PlaySfx(UiSfxType.ModalClose);
            if (_howToPlayModal != null) _howToPlayModal.SetActive(false);
            if (_chibiBottomDock != null) _chibiBottomDock.SetActiveTab(0, false);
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
            if (_chibiBottomDock != null) _chibiBottomDock.SetActiveTab(0, false);
        }

        /// <summary>Opens the 2-Player Multiplayer Lobby modal cleanly (e.g. when returning from a match into the same room).</summary>
        public void OpenPartyModal()
        {
            if (_partyModal != null)
            {
                _partyModal.SetActive(true);
            }
            PartyOpened?.Invoke();
        }

        void HandleOpenParty()
        {
            PlaySfx(UiSfxType.ModalOpen);
            if (_partyModal != null) _partyModal.SetActive(true);
            PartyOpened?.Invoke();
        }

        void HandlePartyRefreshClicked()
        {
            PlaySfx(UiSfxType.SoftClick);
            if (_partyRoomsEmptyLabel != null)
            {
                _partyRoomsEmptyLabel.text = "Scanning Wi-Fi / Hotspot for rooms...";
            }
            PartyRefreshRequested?.Invoke();
        }

        void WireRoomRowButtons(bool add)
        {
            if (_partyRoomButtons == null)
            {
                return;
            }

            if (_partyRoomButtons.Length > 0 && _partyRoomButtons[0] != null)
            {
                if (add) _partyRoomButtons[0].onClick.AddListener(HandleRoomRow0Clicked);
                else _partyRoomButtons[0].onClick.RemoveListener(HandleRoomRow0Clicked);
            }
            if (_partyRoomButtons.Length > 1 && _partyRoomButtons[1] != null)
            {
                if (add) _partyRoomButtons[1].onClick.AddListener(HandleRoomRow1Clicked);
                else _partyRoomButtons[1].onClick.RemoveListener(HandleRoomRow1Clicked);
            }
            if (_partyRoomButtons.Length > 2 && _partyRoomButtons[2] != null)
            {
                if (add) _partyRoomButtons[2].onClick.AddListener(HandleRoomRow2Clicked);
                else _partyRoomButtons[2].onClick.RemoveListener(HandleRoomRow2Clicked);
            }
        }

        void HandleRoomRow0Clicked() => HandleDiscoveredRoomClicked(0);
        void HandleRoomRow1Clicked() => HandleDiscoveredRoomClicked(1);
        void HandleRoomRow2Clicked() => HandleDiscoveredRoomClicked(2);

        void HandleDiscoveredRoomClicked(int index)
        {
            if (index < 0 || index >= _cachedRooms.Count)
            {
                return;
            }

            PlaySfx(UiSfxType.SoftClick);
            JoinDiscoveredRoomRequested?.Invoke(_cachedRooms[index]);
        }

        void HandleCloseParty()
        {
            PlaySfx(UiSfxType.ModalClose);
            if (_partyModal != null) _partyModal.SetActive(false);
            if (_chibiBottomDock != null) _chibiBottomDock.SetActiveTab(0, false);
            // Closing/minimizing the modal does not disband an active room; only LEAVE ROOM leaves cleanly.
            PartyClosed?.Invoke();
        }

        void HandlePartyArenaToggled()
        {
            _partyUseArArena = !_partyUseArArena;
            PlaySfx(_partyUseArArena ? UiSfxType.ToggleOn : UiSfxType.ToggleOff);
            PartyArenaModeChanged?.Invoke(_partyUseArArena);
        }

        void HandlePartyHostClicked()
        {
            PlaySfx(UiSfxType.SoftClick);
            HostPartyRequested?.Invoke(_partyUseArArena);
        }

        void HandlePartyStartDuelClicked()
        {
            PlaySfx(UiSfxType.BattleStart);
            StartPartyDuelRequested?.Invoke();
        }

        void HandlePartyJoinClicked()
        {
            string code = _partyJoinInput != null ? _partyJoinInput.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(code))
            {
                PlaySfx(UiSfxType.CardReject);
                if (_partyStatusLabel != null)
                {
                    _partyStatusLabel.text = "Enter your friend's Room Code or Wi-Fi IP first!";
                }
                return;
            }

            PlaySfx(UiSfxType.SoftClick);
            JoinPartyRequested?.Invoke(code);
        }

        void HandlePartyLeaveClicked()
        {
            PlaySfx(UiSfxType.SoftClick);
            LeavePartyRequested?.Invoke();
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

        void HandleReplayClicked()
        {
            PlaySfx(UiSfxType.BattleStart);
            WatchReplayRequested?.Invoke();
        }

        void WireDeckBuilderButtons(bool add)
        {
            if (_deckCardButtons == null || _deckCardButtons.Length == 0)
            {
                return;
            }

            if (_deckButtonActions == null || _deckButtonActions.Length != _deckCardButtons.Length)
            {
                _deckButtonActions = new UnityEngine.Events.UnityAction[_deckCardButtons.Length];
                for (int i = 0; i < _deckCardButtons.Length; i++)
                {
                    int captured = i;
                    _deckButtonActions[i] = () => HandleDeckCardClicked(captured);
                }
            }

            for (int i = 0; i < _deckCardButtons.Length; i++)
            {
                Button btn = _deckCardButtons[i];
                if (btn == null) continue;
                if (add) btn.onClick.AddListener(_deckButtonActions[i]);
                else btn.onClick.RemoveListener(_deckButtonActions[i]);
            }
        }

        void DecodeDeckMask(uint mask)
        {
            if (mask == 0u) mask = 0x76543210u;
            for (int i = 0; i < 8; i++)
            {
                byte id = (byte)((mask >> (i * 4)) & 0xFu);
                if (id >= CardCosts.Length) id = (byte)i;
                _decodedDeckScratch[i] = id;
            }
        }

        void HandleDeckCardClicked(int cardIndex)
        {
            if (_settings == null || cardIndex < 0 || cardIndex >= CardCosts.Length)
            {
                return;
            }

            DecodeDeckMask(_settings.DeckMask);
            byte clicked = (byte)cardIndex;
            for (int i = 0; i < 8; i++)
            {
                if (_decodedDeckScratch[i] == clicked)
                {
                    // Already active in deck: keep 8/8 valid cleanly with gentle click feedback.
                    PlaySfx(UiSfxType.SoftClick);
                    return;
                }
            }

            // FIFO swap: slide slots left and place newly chosen card into active 8-card roster.
            for (int i = 0; i < 7; i++)
            {
                _decodedDeckScratch[i] = _decodedDeckScratch[i + 1];
            }
            _decodedDeckScratch[7] = clicked;

            uint packed = 0u;
            for (int i = 0; i < 8; i++)
            {
                packed |= ((uint)(_decodedDeckScratch[i] & 0xFu)) << (i * 4);
            }

            _settings.DeckMask = packed;
            _settings.Save();
            PlaySfx(UiSfxType.CardSelect);
            RefreshDeckBuilderUi();
            DeckMaskChanged?.Invoke(packed);
        }

        void HandleChibiDeckMaskChanged(uint packed)
        {
            if (_settings != null)
            {
                _settings.DeckMask = packed;
                _settings.Save();
            }
            PlaySfx(UiSfxType.CardSelect);
            RefreshDeckBuilderUi();
            DeckMaskChanged?.Invoke(packed);
        }

        void RefreshDeckBuilderUi()
        {
            uint mask = _settings != null ? _settings.DeckMask : 0x76543210u;
            DecodeDeckMask(mask);

            float sumCost = 0f;
            for (int i = 0; i < 8; i++)
            {
                sumCost += CardCosts[_decodedDeckScratch[i]];
            }
            float avgCost = sumCost / 8f;

            if (_deckHeaderLabel != null)
            {
                _deckHeaderLabel.text = $"ACTIVE 8-CARD DECK  ·  {avgCost:0.00} AVG  (TAP CARD TO SWAP)";
            }

            if (_deckFeatureSubLabel != null)
            {
                _deckFeatureSubLabel.text = $"{avgCost:0.00}\nAvg";
            }

            if (_homeAvgPillLabel != null)
            {
                _homeAvgPillLabel.text = $"{avgCost:0.00} Avg · Edit Deck >";
            }

            if (_chibiDeckScreen != null)
            {
                _chibiDeckScreen.ApplyDeckMask(mask);
            }

            if (_chibiBottomDock != null)
            {
                _chibiBottomDock.SetTabLabel(1, $"Deck ({avgCost:0.00})");
            }

            if (_homeMiniDeckIcons != null)
            {
                for (int s = 0; s < 8 && s < _homeMiniDeckIcons.Length; s++)
                {
                    byte cid = _decodedDeckScratch[s];
                    if (_homeMiniDeckIcons[s] != null && _cardArtSprites != null && cid < _cardArtSprites.Length && _cardArtSprites[cid] != null)
                    {
                        _homeMiniDeckIcons[s].sprite = _cardArtSprites[cid];
                    }

                    if (_homeMiniDeckCosts != null && s < _homeMiniDeckCosts.Length && _homeMiniDeckCosts[s] != null)
                    {
                        _homeMiniDeckCosts[s].text = CardCosts[cid].ToString();
                    }
                }
            }

            if (_deckCardButtons == null)
            {
                return;
            }

            for (int c = 0; c < _deckCardButtons.Length; c++)
            {
                bool inDeck = false;
                for (int s = 0; s < 8; s++)
                {
                    if (_decodedDeckScratch[s] == c)
                    {
                        inDeck = true;
                        break;
                    }
                }

                if (_deckCardFrames != null && c < _deckCardFrames.Length && _deckCardFrames[c] != null)
                {
                    _deckCardFrames[c].color = inDeck
                        ? Color.white
                        : new Color(0.55f, 0.62f, 0.72f, 0.72f);
                }

                if (_deckCardBadges != null && c < _deckCardBadges.Length && _deckCardBadges[c] != null)
                {
                    _deckCardBadges[c].SetActive(inDeck);
                }
            }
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

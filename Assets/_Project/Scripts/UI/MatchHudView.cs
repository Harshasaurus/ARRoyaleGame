using System;
using Lanefront.Core;
using Lanefront.Data;
using Lanefront.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.UI
{
    /// <summary>Clash Royale-inspired landscape edge-anchored HUD, Pause, Help, Result, and Debug views.</summary>
    public sealed class MatchHudView : MonoBehaviour
    {
        [Header("Top Bar")]
        [SerializeField] GameObject _topBarContainer;
        [SerializeField] Button _pauseButton;
        [SerializeField] Image _enemyBaseFill;
        [SerializeField] TMP_Text _enemyBaseHpLabel;
        [SerializeField] Image _enemyLeftTowerFill;
        [SerializeField] TMP_Text _enemyLeftTowerLabel;
        [SerializeField] Image _enemyRightTowerFill;
        [SerializeField] TMP_Text _enemyRightTowerLabel;
        [SerializeField] TMP_Text _timerLabel;
        [SerializeField] TMP_Text _crownsLabel;
        [SerializeField] GameObject _surgeBadge;
        [SerializeField] Button _helpButton;
        [SerializeField] Button _debugToggleButton;
        [SerializeField] Button _resetCameraButton;

        [Header("Bottom Bar")]
        [SerializeField] RectTransform _bottomBarContainer;
        [SerializeField] RectTransform _handDockRect;
        [SerializeField] RectTransform _energySectionRect;
        [SerializeField] Image _ownBaseFill;
        [SerializeField] TMP_Text _ownBaseHpLabel;
        [SerializeField] Image _ownLeftTowerFill;
        [SerializeField] TMP_Text _ownLeftTowerLabel;
        [SerializeField] Image _ownRightTowerFill;
        [SerializeField] TMP_Text _ownRightTowerLabel;
        [SerializeField] Image[] _energySegments = new Image[10];
        [SerializeField] TMP_Text _energyNumberLabel;
        [SerializeField] CardSlotView[] _cardSlots = new CardSlotView[4];
        [SerializeField] Image _nextCardBg;
        [SerializeField] Image _nextCardIcon;
        [SerializeField] TMP_Text _nextCardLabel;

        [Header("Transient Banners")]
        [SerializeField] GameObject _countdownBanner;
        [SerializeField] TMP_Text _countdownLabel;
        [SerializeField] GameObject _toastBanner;
        [SerializeField] TMP_Text _toastLabel;

        [Header("Modals")]
        [SerializeField] GameObject _pauseOverlay;
        [SerializeField] Button _resumeButton;
        [SerializeField] Button _leftHandedToggleButton;
        [SerializeField] TMP_Text _leftHandedButtonLabel;
        [SerializeField] Button _pauseQuitButton;

        [SerializeField] GameObject _helpOverlay;
        [SerializeField] Button _helpCloseButton;

        [SerializeField] GameObject _resultOverlay;
        [SerializeField] TMP_Text _resultTitleLabel;
        [SerializeField] TMP_Text _resultSubtitleLabel;
        [SerializeField] TMP_Text _resultStatsLabel;
        [SerializeField] Button _rematchButton;
        [SerializeField] TMP_Text _rematchButtonLabel;
        [SerializeField] Button _watchReplayButton;
        [SerializeField] Button _resultMenuButton;
        [SerializeField] Button _emoteToggleButton;
        [SerializeField] GameObject _emoteMenuPanel;
        [SerializeField] Button[] _emoteOptionButtons;
        [SerializeField] GameObject _emotePopupBanner;
        [SerializeField] TMP_Text _emotePopupLabel;
        [SerializeField] GameObject _rematchOfferOverlay;
        [SerializeField] TMP_Text _rematchOfferLabel;
        [SerializeField] Button _rematchAcceptButton;
        [SerializeField] Button _rematchDeclineButton;
        [SerializeField] GameObject _rematchNoticeOverlay;
        [SerializeField] TMP_Text _rematchNoticeLabel;
        [SerializeField] Button _rematchNoticeOkButton;

        [Header("Debug Overlay")]
        [SerializeField] GameObject _debugPanel;
        [SerializeField] TMP_Text _debugMetricsLabel;

        [Header("Chibi Toybox Additions")]
        [SerializeField] BattleDock _battleDock;
        [SerializeField] GameObject _arToolRail;
        [SerializeField] TMP_Text _enemyCrownsCountLabel;
        [SerializeField] TMP_Text _ownCrownsCountLabel;
        [SerializeField] bool _useCompactCrownScore;
        [SerializeField] bool _useIconOnlyArRail;
        [SerializeField] Button _pauseSettingsButton;
        [SerializeField] ChibiGameSettingsModal _pauseSettingsModal;
        [SerializeField] ChibiEndMatchPopup _chibiEndPopup;

        [Header("AR Controls")]
        [SerializeField] Button _flashlightButton;
        [SerializeField] Image _flashlightBg;
        [SerializeField] TMP_Text _flashlightLabel;
        [SerializeField] Button _reanchorButton;
        [SerializeField] GameObject _arScanOverlay;
        [SerializeField] TMP_Text _arScanStatusLabel;
        [SerializeField] Button _arPlaceTableButton;
        [SerializeField] Button _arScanFlashlightButton;
        [SerializeField] Image _arScanFlashlightBg;
        [SerializeField] Button _arScanMenuButton;
        [SerializeField] Button _occlusionToggleButton;
        [SerializeField] TMP_Text _occlusionButtonLabel;
        [SerializeField] Button _scaleDownButton;
        [SerializeField] Button _scaleUpButton;
        [SerializeField] TMP_Text _scaleValueLabel;
        [SerializeField] GameObject _arGuideContainer;
        [SerializeField] RectTransform _arGuideRect;
        [SerializeField] RectTransform _arGuideArrow;
        [SerializeField] TMP_Text _arGuideLabel;

        [Header("Audio")]
        [SerializeField] UiAudioPack _audioPack;

        MatchPresentationFeed _feed;
        HudPresenter _presenter;
        ISettingsService _settings;
        ITorchController _torchController;
        IArSurfacePlacer _surfacePlacer;
        IArEnvironmentController _arEnvController;
        Camera _arGuideCamera;
        Transform _arGuideTarget;
        UiSfxPlayer _sfx;
        bool _isArMode;

        int _lastHandledSelection = -1;
        bool _suppressNextDeselectSfx;
        bool _pendingTorchSfx;

        float _toastTimer;
        int _lastEnemyHp = -1;
        int _lastOwnHp = -1;
        int _lastEnemyLeftHp = -1;
        int _lastEnemyRightHp = -1;
        int _lastOwnLeftHp = -1;
        int _lastOwnRightHp = -1;
        int _lastCrownsA = -1;
        int _lastCrownsB = -1;
        float _emotePopupTimer;
        UnityEngine.Events.UnityAction[] _emoteOptionActions;
        int _lastSecDisplay = -1;
        bool _lastSuddenDeath;
        int _lastEnergyInt = -1;
        int _lastCountdownInt = -1;
        byte _lastNextCardId = 255;
        PresentationPhase _lastPhase = (PresentationPhase)255;
        float _debugSampleTimer;
        float _fpsSmoothed = 60f;
        float _frameMsSmoothed = 16.67f;
        int _tripleTapCount;
        float _tripleTapTimer;
        float _countdownPunchTimer;
        float _energyPunchTimer;
        float _resultPunchTimer;
        bool _rewardsGrantedForCurrentEnd;
        readonly char[] _debugBuffer = new char[256];
        readonly char[] _guideBuffer = new char[48];

        public HudPresenter Presenter => _presenter;
        public bool IsResultVisible => _resultOverlay != null && _resultOverlay.activeSelf;
        public bool IsPauseVisible => _pauseOverlay != null && _pauseOverlay.activeSelf;
        public bool IsToastVisible => _toastBanner != null && _toastBanner.activeSelf;
        public bool IsDebugVisible => _debugPanel != null && _debugPanel.activeSelf;
        public string ResultTitleText => _resultTitleLabel != null ? _resultTitleLabel.text : string.Empty;
        public string ToastText => _toastLabel != null ? _toastLabel.text : string.Empty;
        public string TimerText => _timerLabel != null ? _timerLabel.text : string.Empty;
        public bool IsArScanVisible => _arScanOverlay != null && _arScanOverlay.activeSelf;
        public bool IsArGuideVisible => _arGuideContainer != null && _arGuideContainer.activeSelf;
        public string ArGuideText => _arGuideLabel != null ? _arGuideLabel.text : string.Empty;
        public ChibiEndMatchPopup EndMatchPopup => _chibiEndPopup;
        public string ArStatusText => _arScanStatusLabel != null ? _arScanStatusLabel.text : string.Empty;
        public bool IsFlashlightOn => _torchController != null && _torchController.IsTorchOn;
        public bool HasFlashlightButton => _flashlightButton != null && _flashlightButton.gameObject.activeSelf;
        public bool IsPlaceTableVisible => _arPlaceTableButton != null && _arPlaceTableButton.gameObject.activeSelf;
        public bool IsRematchOfferVisible => _rematchOfferOverlay != null && _rematchOfferOverlay.activeSelf;
        public bool IsRematchNoticeVisible => _rematchNoticeOverlay != null && _rematchNoticeOverlay.activeSelf;
        public string RematchOfferText => _rematchOfferLabel != null ? _rematchOfferLabel.text : string.Empty;
        public string RematchNoticeText => _rematchNoticeLabel != null ? _rematchNoticeLabel.text : string.Empty;
        public string RematchButtonText => _rematchButtonLabel != null ? _rematchButtonLabel.text : string.Empty;
        public bool IsRematchButtonInteractable => _rematchButton != null && _rematchButton.interactable;
        public event Action BackToMenuRequested;
        public event Action ResetCameraRequested;
        public event Action ReanchorRequested;
        public event Action<float> RenderScaleChanged;
        public event Action<int, Vector2> CardDragMoved;
        public event Action<int, Vector2> CardDragReleased;
        public event Action<bool> RematchOfferResponded;
        public event Action RematchNoticeDismissed;
        public event Action WatchReplayRequested;

        /// <summary>Initializes serialized UI references built cleanly by scene setup tools.</summary>
        public void AssignGeneratedReferences(
            Button pauseButton,
            Image enemyBaseFill,
            TMP_Text enemyBaseHpLabel,
            TMP_Text timerLabel,
            GameObject surgeBadge,
            Button helpButton,
            Button debugToggleButton,
            Button resetCameraButton,
            RectTransform bottomBarContainer,
            RectTransform handDockRect,
            RectTransform energySectionRect,
            Image ownBaseFill,
            TMP_Text ownBaseHpLabel,
            Image[] energySegments,
            TMP_Text energyNumberLabel,
            CardSlotView[] cardSlots,
            Image nextCardBg,
            TMP_Text nextCardLabel,
            GameObject countdownBanner,
            TMP_Text countdownLabel,
            GameObject toastBanner,
            TMP_Text toastLabel,
            GameObject pauseOverlay,
            Button resumeButton,
            Button leftHandedToggleButton,
            TMP_Text leftHandedButtonLabel,
            Button pauseQuitButton,
            GameObject helpOverlay,
            Button helpCloseButton,
            GameObject resultOverlay,
            TMP_Text resultTitleLabel,
            TMP_Text resultSubtitleLabel,
            TMP_Text resultStatsLabel,
            Button rematchButton,
            Button resultMenuButton,
            GameObject debugPanel,
            TMP_Text debugMetricsLabel)
        {
            _pauseButton = pauseButton;
            _enemyBaseFill = enemyBaseFill;
            _enemyBaseHpLabel = enemyBaseHpLabel;
            _timerLabel = timerLabel;
            _surgeBadge = surgeBadge;
            _helpButton = helpButton;
            _debugToggleButton = debugToggleButton;
            _resetCameraButton = resetCameraButton;
            _bottomBarContainer = bottomBarContainer;
            _handDockRect = handDockRect;
            _energySectionRect = energySectionRect;
            _ownBaseFill = ownBaseFill;
            _ownBaseHpLabel = ownBaseHpLabel;
            _energySegments = energySegments;
            _energyNumberLabel = energyNumberLabel;
            _cardSlots = cardSlots;
            _nextCardBg = nextCardBg;
            _nextCardLabel = nextCardLabel;
            _countdownBanner = countdownBanner;
            _countdownLabel = countdownLabel;
            _toastBanner = toastBanner;
            _toastLabel = toastLabel;
            _pauseOverlay = pauseOverlay;
            _resumeButton = resumeButton;
            _leftHandedToggleButton = leftHandedToggleButton;
            _leftHandedButtonLabel = leftHandedButtonLabel;
            _pauseQuitButton = pauseQuitButton;
            _helpOverlay = helpOverlay;
            _helpCloseButton = helpCloseButton;
            _resultOverlay = resultOverlay;
            _resultTitleLabel = resultTitleLabel;
            _resultSubtitleLabel = resultSubtitleLabel;
            _resultStatsLabel = resultStatsLabel;
            _rematchButton = rematchButton;
            _rematchButtonLabel = rematchButton != null ? rematchButton.GetComponentInChildren<TMP_Text>() : null;
            _resultMenuButton = resultMenuButton;
            _debugPanel = debugPanel;
            _debugMetricsLabel = debugMetricsLabel;
        }

        /// <summary>Assigns optional left/right 1500 HP side-tower bar UI widgets cleanly.</summary>
        public void AssignSideTowerHudReferences(
            Image enemyLeftFill,
            TMP_Text enemyLeftLabel,
            Image enemyRightFill,
            TMP_Text enemyRightLabel,
            Image ownLeftFill,
            TMP_Text ownLeftLabel,
            Image ownRightFill,
            TMP_Text ownRightLabel)
        {
            _enemyLeftTowerFill = enemyLeftFill;
            _enemyLeftTowerLabel = enemyLeftLabel;
            _enemyRightTowerFill = enemyRightFill;
            _enemyRightTowerLabel = enemyRightLabel;
            _ownLeftTowerFill = ownLeftFill;
            _ownLeftTowerLabel = ownLeftLabel;
            _ownRightTowerFill = ownRightFill;
            _ownRightTowerLabel = ownRightLabel;
        }

        /// <summary>Assigns Crowns badge, Watch Replay result button, and Quick Emotes bar cleanly.</summary>
        public void AssignM6FeatureReferences(
            TMP_Text crownsLabel,
            Button watchReplayButton,
            Button emoteToggleButton,
            GameObject emoteMenuPanel,
            Button[] emoteOptionButtons,
            GameObject emotePopupBanner,
            TMP_Text emotePopupLabel)
        {
            _crownsLabel = crownsLabel;
            _watchReplayButton = watchReplayButton;
            _emoteToggleButton = emoteToggleButton;
            _emoteMenuPanel = emoteMenuPanel;
            _emoteOptionButtons = emoteOptionButtons;
            _emotePopupBanner = emotePopupBanner;
            _emotePopupLabel = emotePopupLabel;
        }

        /// <summary>Assigns multiplayer Rematch Offer (Accept/Decline) and Declined notice modal references cleanly.</summary>
        public void AssignRematchModalReferences(
            GameObject rematchOfferOverlay,
            TMP_Text rematchOfferLabel,
            Button rematchAcceptButton,
            Button rematchDeclineButton,
            GameObject rematchNoticeOverlay,
            TMP_Text rematchNoticeLabel,
            Button rematchNoticeOkButton)
        {
            _rematchOfferOverlay = rematchOfferOverlay;
            _rematchOfferLabel = rematchOfferLabel;
            _rematchAcceptButton = rematchAcceptButton;
            _rematchDeclineButton = rematchDeclineButton;
            _rematchNoticeOverlay = rematchNoticeOverlay;
            _rematchNoticeLabel = rematchNoticeLabel;
            _rematchNoticeOkButton = rematchNoticeOkButton;
        }

        /// <summary>Updates rematch waiting button, incoming Accept/Decline popup, and declined notice state.</summary>
        public void SetRematchUiState(bool waitingForOpponent, bool showOffer, bool showNotice, string message, bool rematchAllowed = true)
        {
            if (_rematchButton != null)
            {
                _rematchButton.interactable = rematchAllowed && !waitingForOpponent;
            }

            if (_rematchButtonLabel != null)
            {
                _rematchButtonLabel.text = waitingForOpponent ? "WAITING..." : "REMATCH";
            }

            if (_rematchOfferOverlay != null)
            {
                _rematchOfferOverlay.SetActive(showOffer);
            }

            if (_rematchOfferLabel != null && showOffer && !string.IsNullOrEmpty(message))
            {
                _rematchOfferLabel.text = message;
            }

            if (_rematchNoticeOverlay != null)
            {
                _rematchNoticeOverlay.SetActive(showNotice);
            }

            if (_rematchNoticeLabel != null && showNotice && !string.IsNullOrEmpty(message))
            {
                _rematchNoticeLabel.text = message;
            }
        }

        /// <summary>Assigns Chibi Toybox BattleDock, AR rail, crown badges, and compact display flags.</summary>
        public void AssignChibiHudReferences(
            BattleDock battleDock,
            GameObject arToolRail,
            TMP_Text enemyCrownsCountLabel,
            TMP_Text ownCrownsCountLabel,
            bool useCompactCrownScore = true,
            bool useIconOnlyArRail = true)
        {
            _battleDock = battleDock;
            _arToolRail = arToolRail;
            _enemyCrownsCountLabel = enemyCrownsCountLabel;
            _ownCrownsCountLabel = ownCrownsCountLabel;
            _useCompactCrownScore = useCompactCrownScore;
            _useIconOnlyArRail = useIconOnlyArRail;
        }

        /// <summary>Assigns optional Pause-menu Game Settings button and standalone ChibiGameSettingsModal.</summary>
        public void AssignPauseSettingsReferences(Button pauseSettingsButton, ChibiGameSettingsModal settingsModal)
        {
            _pauseSettingsButton = pauseSettingsButton;
            _pauseSettingsModal = settingsModal;
        }

        /// <summary>Assigns Phase 7 ChibiEndMatchPopup controller inside ResultOverlay.</summary>
        public void AssignChibiEndMatchPopup(ChibiEndMatchPopup endPopup)
        {
            _chibiEndPopup = endPopup;
        }

        /// <summary>Refreshes live HUD layout & labels after settings changes from ChibiGameSettingsModal or ARRoyaleUIManager.</summary>
        public void RefreshSettingsFromModal()
        {
            ApplyLayoutPreference();
            RefreshArSettingsLabels();
            if (_sfx != null)
            {
                _sfx.Configure(_audioPack, _settings);
            }
        }

        /// <summary>Registers TopEdgeBar container so AR scan overlay can toggle battle HUD bars cleanly.</summary>
        public void SetTopBarContainer(GameObject topBarContainer)
        {
            _topBarContainer = topBarContainer;
        }

        /// <summary>Registers optional next-card icon portrait Image cleanly without changing scene setup signature.</summary>
        public void SetNextCardIcon(Image nextIcon)
        {
            _nextCardIcon = nextIcon;
            if (_nextCardIcon != null)
            {
                _nextCardIcon.preserveAspect = true;
            }
        }

        /// <summary>Assigns optional AR camera controls built by M3ProjectSetup for Match_AR.</summary>
        public void AssignArReferences(
            Button flashlightButton,
            Image flashlightBg,
            TMP_Text flashlightLabel,
            Button reanchorButton,
            GameObject arScanOverlay,
            TMP_Text arScanStatusLabel,
            Button arPlaceTableButton,
            Button arScanFlashlightButton,
            Image arScanFlashlightBg,
            Button arScanMenuButton,
            Button occlusionToggleButton,
            TMP_Text occlusionButtonLabel,
            Button scaleDownButton,
            Button scaleUpButton,
            TMP_Text scaleValueLabel,
            GameObject arGuideContainer = null,
            RectTransform arGuideRect = null,
            RectTransform arGuideArrow = null,
            TMP_Text arGuideLabel = null)
        {
            _flashlightButton = flashlightButton;
            _flashlightBg = flashlightBg;
            _flashlightLabel = flashlightLabel;
            _reanchorButton = reanchorButton;
            _arScanOverlay = arScanOverlay;
            _arScanStatusLabel = arScanStatusLabel;
            _arPlaceTableButton = arPlaceTableButton;
            _arScanFlashlightButton = arScanFlashlightButton;
            _arScanFlashlightBg = arScanFlashlightBg;
            _arScanMenuButton = arScanMenuButton;
            _occlusionToggleButton = occlusionToggleButton;
            _occlusionButtonLabel = occlusionButtonLabel;
            _scaleDownButton = scaleDownButton;
            _scaleUpButton = scaleUpButton;
            _scaleValueLabel = scaleValueLabel;
            _arGuideContainer = arGuideContainer;
            _arGuideRect = arGuideRect;
            _arGuideArrow = arGuideArrow;
            _arGuideLabel = arGuideLabel;
        }

        /// <summary>Binds camera and anchored arena transform so AR off-screen guide points toward the table cleanly.</summary>
        public void BindArWayfinder(Camera arCamera, Transform battlefieldRoot)
        {
            _arGuideCamera = arCamera;
            _arGuideTarget = battlefieldRoot;
        }

        /// <summary>Wires AR hardware torch, surface placement, and occlusion controls cleanly.</summary>
        public void BindArControls(
            bool isArMode,
            ITorchController torchController,
            IArSurfacePlacer surfacePlacer,
            IArEnvironmentController arEnvController)
        {
            if (_torchController != null)
            {
                _torchController.TorchStateChanged -= HandleTorchStateChanged;
            }

            _isArMode = isArMode;
            _torchController = torchController;
            _surfacePlacer = surfacePlacer;
            _arEnvController = arEnvController;

            if (_torchController != null)
            {
                _torchController.TorchStateChanged += HandleTorchStateChanged;
            }

            if (_resetCameraButton != null) _resetCameraButton.gameObject.SetActive(!_isArMode);
            if (_flashlightButton != null) _flashlightButton.gameObject.SetActive(_isArMode);
            if (_reanchorButton != null) _reanchorButton.gameObject.SetActive(_isArMode);
            if (_occlusionToggleButton != null) _occlusionToggleButton.gameObject.SetActive(_isArMode);
            if (_scaleDownButton != null) _scaleDownButton.gameObject.SetActive(_isArMode);
            if (_scaleUpButton != null) _scaleUpButton.gameObject.SetActive(_isArMode);
            if (_scaleValueLabel != null) _scaleValueLabel.gameObject.SetActive(_isArMode);
            if (_arToolRail != null) _arToolRail.SetActive(_isArMode);

            RefreshTorchVisual(_torchController != null && _torchController.IsTorchOn);
            RefreshArSettingsLabels();

            if (_arScanStatusLabel != null)
            {
                _arScanStatusLabel.raycastTarget = false;
                Image cardBg = _arScanStatusLabel.transform.parent != null ? _arScanStatusLabel.transform.parent.GetComponent<Image>() : null;
                if (cardBg != null) cardBg.raycastTarget = false;
            }
        }

        /// <summary>Updates AR placement scan overlay, prompt, and fallback button visibility cleanly.</summary>
        public void SetArOriginOverlay(bool showScanOverlay, string statusMessage, bool showPlaceOnTableButton)
        {
            bool showScan = _isArMode && showScanOverlay;
            if (_arScanOverlay != null)
            {
                _arScanOverlay.SetActive(showScan);
            }

            if (showScan && _countdownBanner != null)
            {
                _countdownBanner.SetActive(false);
            }

            if (_topBarContainer != null)
            {
                _topBarContainer.SetActive(!showScan);
            }

            if (_bottomBarContainer != null)
            {
                _bottomBarContainer.gameObject.SetActive(!showScan);
            }

            if (_arToolRail != null)
            {
                _arToolRail.SetActive(_isArMode && !showScan);
            }

            if (_arScanStatusLabel != null && !string.IsNullOrEmpty(statusMessage))
            {
                _arScanStatusLabel.text = statusMessage;
            }

            if (_arPlaceTableButton != null)
            {
                _arPlaceTableButton.gameObject.SetActive(showScan && showPlaceOnTableButton);
                TMP_Text btnText = _arPlaceTableButton.GetComponentInChildren<TMP_Text>(true);
                if (btnText != null && !_useIconOnlyArRail)
                {
                    btnText.text = "PLACE ARENA HERE";
                }
            }
        }

        /// <summary>Assigns top-edge bar container reference so scanning overlay hides it cleanly.</summary>
        public void SetAudioPack(UiAudioPack audioPack)
        {
            _audioPack = audioPack;
        }

        /// <summary>Wires presenter, presentation feed, and settings from MatchInstaller.</summary>
        public void Bind(MatchPresentationFeed feed, HudPresenter presenter, ISettingsService settings)
        {
            Unwire();
            _feed = feed;
            _presenter = presenter;
            _settings = settings;
            _sfx = UiSfxPlayer.Resolve(_audioPack, _settings);
            _lastHandledSelection = -1;
            _suppressNextDeselectSfx = false;
            _pendingTorchSfx = false;

            if (_feed != null)
            {
                _feed.CardAccepted += HandleFeedCardAccepted;
                _feed.EmoteReceived += HandleFeedEmoteReceived;
            }

            if (_presenter != null)
            {
                _presenter.ViewDirty += RefreshAll;
                _presenter.SelectionChanged += HandlePresenterSelectionChanged;
                _presenter.CardDeploySubmitted += HandleCardDeploySubmitted;
                _presenter.RejectionFeedback += HandleRejectionFeedback;
                _presenter.BannerToast += ShowToast;
            }

            for (int i = 0; i < _cardSlots.Length; i++)
            {
                if (_cardSlots[i] == null)
                {
                    continue;
                }

                _cardSlots[i].SetSlotIndex(i);
                _cardSlots[i].Tapped += HandleSlotTapped;
                _cardSlots[i].DragMoved += HandleSlotDragMoved;
                _cardSlots[i].DragReleased += HandleSlotDragReleased;
            }

            if (_pauseButton != null) _pauseButton.onClick.AddListener(HandlePauseClicked);
            if (_helpButton != null) _helpButton.onClick.AddListener(HandleHelpClicked);
            if (_debugToggleButton != null) _debugToggleButton.onClick.AddListener(HandleDebugToggleClicked);
            if (_resetCameraButton != null) _resetCameraButton.onClick.AddListener(HandleResetCamClicked);
            if (_resumeButton != null) _resumeButton.onClick.AddListener(HandleResumeClicked);
            if (_leftHandedToggleButton != null) _leftHandedToggleButton.onClick.AddListener(HandleLeftHandedToggle);
            if (_pauseQuitButton != null) _pauseQuitButton.onClick.AddListener(HandlePauseForfeitClicked);
            if (_helpCloseButton != null) _helpCloseButton.onClick.AddListener(HandleHelpClicked);
            if (_rematchButton != null) _rematchButton.onClick.AddListener(HandleRematchClicked);
            if (_resultMenuButton != null) _resultMenuButton.onClick.AddListener(HandleQuitToMenuClicked);
            if (_rematchAcceptButton != null) _rematchAcceptButton.onClick.AddListener(HandleRematchAcceptClicked);
            if (_rematchDeclineButton != null) _rematchDeclineButton.onClick.AddListener(HandleRematchDeclineClicked);
            if (_rematchNoticeOkButton != null) _rematchNoticeOkButton.onClick.AddListener(HandleRematchNoticeOkClicked);
            if (_watchReplayButton != null) _watchReplayButton.onClick.AddListener(HandleWatchReplayClicked);
            if (_emoteToggleButton != null) _emoteToggleButton.onClick.AddListener(HandleEmoteToggleClicked);
            WireEmoteOptionButtons(true);
            if (_flashlightButton != null) _flashlightButton.onClick.AddListener(HandleFlashlightClicked);
            if (_arScanFlashlightButton != null) _arScanFlashlightButton.onClick.AddListener(HandleFlashlightClicked);
            if (_reanchorButton != null) _reanchorButton.onClick.AddListener(HandleReanchorClicked);
            if (_arPlaceTableButton != null) _arPlaceTableButton.onClick.AddListener(HandlePlaceOnTableClicked);
            if (_arScanMenuButton != null) _arScanMenuButton.onClick.AddListener(HandleScanMenuClicked);
            if (_occlusionToggleButton != null) _occlusionToggleButton.onClick.AddListener(HandleOcclusionToggleClicked);
            if (_scaleDownButton != null) _scaleDownButton.onClick.AddListener(HandleScaleDownClicked);
            if (_scaleUpButton != null) _scaleUpButton.onClick.AddListener(HandleScaleUpClicked);
            if (_pauseSettingsButton != null) _pauseSettingsButton.onClick.AddListener(HandleOpenPauseSettingsClicked);
            if (_pauseSettingsModal != null)
            {
                _pauseSettingsModal.BindSettings(_settings, _audioPack);
                _pauseSettingsModal.LeftHandedChanged += HandleModalLeftHandedChanged;
                _pauseSettingsModal.ShadowsChanged += HandleModalShadowsChanged;
                _pauseSettingsModal.RenderScaleChanged += HandleModalRenderScaleChanged;
                _pauseSettingsModal.SfxVolumeChanged += HandleModalSfxVolumeChanged;
            }
            if (_chibiEndPopup != null)
            {
                _chibiEndPopup.ClaimOrContinueClicked += HandleQuitToMenuClicked;
                _chibiEndPopup.TryAgainClicked += HandleRematchClicked;
                _chibiEndPopup.ShareClicked += HandleEndMatchShareClicked;
            }

            ApplyLayoutPreference();
            ApplyDebugVisibility();
            RefreshArSettingsLabels();
            ForceResetDisplayCache();
            RefreshAll();
        }

        void OnDestroy()
        {
            Unwire();
            if (_torchController != null)
            {
                _torchController.TorchStateChanged -= HandleTorchStateChanged;
            }
        }

        void Unwire()
        {
            if (_feed != null)
            {
                _feed.CardAccepted -= HandleFeedCardAccepted;
                _feed.EmoteReceived -= HandleFeedEmoteReceived;
            }

            if (_presenter != null)
            {
                _presenter.ViewDirty -= RefreshAll;
                _presenter.SelectionChanged -= HandlePresenterSelectionChanged;
                _presenter.CardDeploySubmitted -= HandleCardDeploySubmitted;
                _presenter.RejectionFeedback -= HandleRejectionFeedback;
                _presenter.BannerToast -= ShowToast;
            }

            for (int i = 0; i < _cardSlots.Length; i++)
            {
                if (_cardSlots[i] == null)
                {
                    continue;
                }

                _cardSlots[i].Tapped -= HandleSlotTapped;
                _cardSlots[i].DragMoved -= HandleSlotDragMoved;
                _cardSlots[i].DragReleased -= HandleSlotDragReleased;
            }

            if (_pauseButton != null) _pauseButton.onClick.RemoveListener(HandlePauseClicked);
            if (_helpButton != null) _helpButton.onClick.RemoveListener(HandleHelpClicked);
            if (_debugToggleButton != null) _debugToggleButton.onClick.RemoveListener(HandleDebugToggleClicked);
            if (_resetCameraButton != null) _resetCameraButton.onClick.RemoveListener(HandleResetCamClicked);
            if (_resumeButton != null) _resumeButton.onClick.RemoveListener(HandleResumeClicked);
            if (_leftHandedToggleButton != null) _leftHandedToggleButton.onClick.RemoveListener(HandleLeftHandedToggle);
            if (_pauseQuitButton != null) _pauseQuitButton.onClick.RemoveListener(HandlePauseForfeitClicked);
            if (_helpCloseButton != null) _helpCloseButton.onClick.RemoveListener(HandleHelpClicked);
            if (_rematchButton != null) _rematchButton.onClick.RemoveListener(HandleRematchClicked);
            if (_resultMenuButton != null) _resultMenuButton.onClick.RemoveListener(HandleQuitToMenuClicked);
            if (_rematchAcceptButton != null) _rematchAcceptButton.onClick.RemoveListener(HandleRematchAcceptClicked);
            if (_rematchDeclineButton != null) _rematchDeclineButton.onClick.RemoveListener(HandleRematchDeclineClicked);
            if (_rematchNoticeOkButton != null) _rematchNoticeOkButton.onClick.RemoveListener(HandleRematchNoticeOkClicked);
            if (_watchReplayButton != null) _watchReplayButton.onClick.RemoveListener(HandleWatchReplayClicked);
            if (_emoteToggleButton != null) _emoteToggleButton.onClick.RemoveListener(HandleEmoteToggleClicked);
            WireEmoteOptionButtons(false);
            if (_flashlightButton != null) _flashlightButton.onClick.RemoveListener(HandleFlashlightClicked);
            if (_arScanFlashlightButton != null) _arScanFlashlightButton.onClick.RemoveListener(HandleFlashlightClicked);
            if (_reanchorButton != null) _reanchorButton.onClick.RemoveListener(HandleReanchorClicked);
            if (_arPlaceTableButton != null) _arPlaceTableButton.onClick.RemoveListener(HandlePlaceOnTableClicked);
            if (_arScanMenuButton != null) _arScanMenuButton.onClick.RemoveListener(HandleScanMenuClicked);
            if (_occlusionToggleButton != null) _occlusionToggleButton.onClick.RemoveListener(HandleOcclusionToggleClicked);
            if (_scaleDownButton != null) _scaleDownButton.onClick.RemoveListener(HandleScaleDownClicked);
            if (_scaleUpButton != null) _scaleUpButton.onClick.RemoveListener(HandleScaleUpClicked);
            if (_pauseSettingsButton != null) _pauseSettingsButton.onClick.RemoveListener(HandleOpenPauseSettingsClicked);
            if (_pauseSettingsModal != null)
            {
                _pauseSettingsModal.LeftHandedChanged -= HandleModalLeftHandedChanged;
                _pauseSettingsModal.ShadowsChanged -= HandleModalShadowsChanged;
                _pauseSettingsModal.RenderScaleChanged -= HandleModalRenderScaleChanged;
                _pauseSettingsModal.SfxVolumeChanged -= HandleModalSfxVolumeChanged;
            }
            if (_chibiEndPopup != null)
            {
                _chibiEndPopup.ClaimOrContinueClicked -= HandleQuitToMenuClicked;
                _chibiEndPopup.TryAgainClicked -= HandleRematchClicked;
                _chibiEndPopup.ShareClicked -= HandleEndMatchShareClicked;
            }
        }

        void Update()
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f && _toastBanner != null)
                {
                    _toastBanner.SetActive(false);
                }
            }

            if (_emotePopupTimer > 0f)
            {
                _emotePopupTimer -= Time.unscaledDeltaTime;
                if (_emotePopupTimer <= 0f && _emotePopupBanner != null)
                {
                    _emotePopupBanner.SetActive(false);
                }
            }

            if (_tripleTapTimer > 0f)
            {
                _tripleTapTimer -= Time.unscaledDeltaTime;
                if (_tripleTapTimer <= 0f)
                {
                    _tripleTapCount = 0;
                }
            }

            if (Time.unscaledDeltaTime > 0.0001f)
            {
                float instantFps = 1f / Time.unscaledDeltaTime;
                float instantMs = Time.unscaledDeltaTime * 1000f;
                _fpsSmoothed = _fpsSmoothed * 0.9f + instantFps * 0.1f;
                _frameMsSmoothed = _frameMsSmoothed * 0.9f + instantMs * 0.1f;
            }

            RefreshEnergyBarSmooth();
            UpdateGameFeelAnimations(Time.unscaledDeltaTime);
            UpdateDebugOverlay(Time.unscaledDeltaTime);
            UpdateArWayfinder();
        }

        void UpdateGameFeelAnimations(float dt)
        {
            if (_countdownPunchTimer > 0f)
            {
                _countdownPunchTimer = Mathf.Max(0f, _countdownPunchTimer - dt);
                if (_countdownBanner != null)
                {
                    float s = 1f + (_countdownPunchTimer / 0.24f) * 0.30f;
                    _countdownBanner.transform.localScale = new Vector3(s, s, 1f);
                }
            }

            if (_energyPunchTimer > 0f)
            {
                _energyPunchTimer = Mathf.Max(0f, _energyPunchTimer - dt);
                if (_energyNumberLabel != null)
                {
                    float s = 1f + (_energyPunchTimer / 0.16f) * 0.24f;
                    _energyNumberLabel.transform.localScale = new Vector3(s, s, 1f);
                }
            }

            if (_resultPunchTimer > 0f)
            {
                _resultPunchTimer = Mathf.Max(0f, _resultPunchTimer - dt);
                if (_resultTitleLabel != null)
                {
                    float s = 1f + (_resultPunchTimer / 0.30f) * 0.28f;
                    _resultTitleLabel.transform.localScale = new Vector3(s, s, 1f);
                }
            }

            if (_surgeBadge != null && _surgeBadge.activeSelf)
            {
                float s = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 6.5f);
                _surgeBadge.transform.localScale = new Vector3(s, s, 1f);
            }
        }

        /// <summary>Registers triple-tap gesture on corner or debug pill to toggle diagnostic overlay.</summary>
        public void RegisterTripleTapCorner()
        {
            _tripleTapCount++;
            _tripleTapTimer = 0.7f;
            if (_tripleTapCount >= 3)
            {
                _tripleTapCount = 0;
                HandleDebugToggleClicked();
            }
        }

        /// <summary>Shows a temporary top-center toast notification (e.g., rejection reason, Surge).</summary>
        public void ShowToast(string message)
        {
            if (_toastBanner == null || _toastLabel == null)
            {
                return;
            }

            _toastLabel.text = message;
            _toastBanner.SetActive(true);
            _toastTimer = 1.6f;
        }

        void RefreshAll()
        {
            if (_feed == null || _presenter == null)
            {
                return;
            }

            if (_pauseButton != null)
            {
                _pauseButton.gameObject.SetActive(_feed.Phase != PresentationPhase.Ended);
            }

            RefreshBaseBars();
            RefreshTimerAndCountdown();
            RefreshCardsAndNext();
            RefreshOverlays();
        }

        void RefreshBaseBars()
        {
            float enemyHp = _feed.LocalPlayerSlot == 0 ? _feed.BaseHpB : _feed.BaseHpA;
            float enemyMax = _feed.LocalPlayerSlot == 0 ? _feed.BaseMaxHpB : _feed.BaseMaxHpA;
            float ownHp = _feed.LocalPlayerSlot == 0 ? _feed.BaseHpA : _feed.BaseHpB;
            float ownMax = _feed.LocalPlayerSlot == 0 ? _feed.BaseMaxHpA : _feed.BaseMaxHpB;

            if (_enemyBaseFill != null && enemyMax > 0f)
            {
                _enemyBaseFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(enemyHp / enemyMax), 1f);
            }

            int enemyInt = Mathf.Max(0, Mathf.CeilToInt(enemyHp));
            if (enemyInt != _lastEnemyHp && _enemyBaseHpLabel != null)
            {
                _lastEnemyHp = enemyInt;
                _enemyBaseHpLabel.SetText("{0}", enemyInt);
            }

            if (_ownBaseFill != null && ownMax > 0f)
            {
                _ownBaseFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(ownHp / ownMax), 1f);
            }

            int ownInt = Mathf.Max(0, Mathf.CeilToInt(ownHp));
            if (ownInt != _lastOwnHp && _ownBaseHpLabel != null)
            {
                _lastOwnHp = ownInt;
                _ownBaseHpLabel.SetText("{0}", ownInt);
            }

            float sideMax = _feed.SideTowerMaxHp > 0f ? _feed.SideTowerMaxHp : 1500f;
            float enemyLeft = _feed.LocalPlayerSlot == 0 ? _feed.LeftTowerHpB : _feed.LeftTowerHpA;
            float enemyRight = _feed.LocalPlayerSlot == 0 ? _feed.RightTowerHpB : _feed.RightTowerHpA;
            float ownLeft = _feed.LocalPlayerSlot == 0 ? _feed.LeftTowerHpA : _feed.LeftTowerHpB;
            float ownRight = _feed.LocalPlayerSlot == 0 ? _feed.RightTowerHpA : _feed.RightTowerHpB;

            UpdateMiniTowerBar(_enemyLeftTowerFill, _enemyLeftTowerLabel, enemyLeft, sideMax, ref _lastEnemyLeftHp, isLeft: true);
            UpdateMiniTowerBar(_enemyRightTowerFill, _enemyRightTowerLabel, enemyRight, sideMax, ref _lastEnemyRightHp, isLeft: false);
            UpdateMiniTowerBar(_ownLeftTowerFill, _ownLeftTowerLabel, ownLeft, sideMax, ref _lastOwnLeftHp, isLeft: true);
            UpdateMiniTowerBar(_ownRightTowerFill, _ownRightTowerLabel, ownRight, sideMax, ref _lastOwnRightHp, isLeft: false);

            int myCrowns = _feed.LocalPlayerSlot == 0 ? _feed.CrownsA : _feed.CrownsB;
            int oppCrowns = _feed.LocalPlayerSlot == 0 ? _feed.CrownsB : _feed.CrownsA;
            if (myCrowns != _lastCrownsA || oppCrowns != _lastCrownsB)
            {
                _lastCrownsA = myCrowns;
                _lastCrownsB = oppCrowns;
                if (_crownsLabel != null)
                {
                    if (_useCompactCrownScore)
                    {
                        _crownsLabel.SetText("{0} - {1}", myCrowns, oppCrowns);
                    }
                    else
                    {
                        _crownsLabel.SetText("YOU {0}  -  {1} FOE", myCrowns, oppCrowns);
                    }
                }
                if (_enemyCrownsCountLabel != null)
                {
                    _enemyCrownsCountLabel.SetText("{0}", oppCrowns);
                }
                if (_ownCrownsCountLabel != null)
                {
                    _ownCrownsCountLabel.SetText("{0}", myCrowns);
                }
            }
        }

        static void UpdateMiniTowerBar(Image fill, TMP_Text lbl, float hp, float maxHp, ref int cachedHp, bool isLeft)
        {
            if (fill != null && maxHp > 0f)
            {
                fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(hp / maxHp), 1f);
            }

            int intHp = Mathf.Max(0, Mathf.CeilToInt(hp));
            if (intHp != cachedHp && lbl != null)
            {
                cachedHp = intHp;
                if (isLeft)
                {
                    lbl.SetText("L {0}", intHp);
                }
                else
                {
                    lbl.SetText("R {0}", intHp);
                }
            }
        }

        void RefreshTimerAndCountdown()
        {
            if (_surgeBadge != null)
            {
                _surgeBadge.SetActive(_feed.SurgeActive && _feed.Phase != PresentationPhase.Ended);
            }

            bool scanBlocking = _arScanOverlay != null && _arScanOverlay.activeSelf;
            bool isCountdown = _feed.Phase == PresentationPhase.Countdown && !scanBlocking;
            if (_countdownBanner != null)
            {
                _countdownBanner.SetActive(isCountdown);
            }

            if (isCountdown && _countdownLabel != null)
            {
                int secUp = Mathf.Max(1, Mathf.CeilToInt(_feed.CountdownRemaining));
                if (secUp != _lastCountdownInt)
                {
                    _lastCountdownInt = secUp;
                    _countdownLabel.SetText("{0}", secUp);
                    _countdownPunchTimer = 0.24f;
                }
            }

            bool isSd = _feed.Phase == PresentationPhase.SuddenDeath;
            float remaining = isSd
                ? Mathf.Max(0f, _feed.SuddenDeathDurationSeconds - _feed.SuddenDeathElapsedSeconds)
                : Mathf.Max(0f, _feed.RegulationDurationSeconds - _feed.ElapsedSeconds);

            int totalSec = Mathf.CeilToInt(remaining);
            if (totalSec != _lastSecDisplay || isSd != _lastSuddenDeath)
            {
                _lastSecDisplay = totalSec;
                _lastSuddenDeath = isSd;
                int min = totalSec / 60;
                int sec = totalSec % 60;
                if (_timerLabel != null)
                {
                    if (isSd)
                    {
                        _timerLabel.SetText("SD {0}:{1:00}", min, sec);
                    }
                    else
                    {
                        _timerLabel.SetText("{0:00}:{1:00}", min, sec);
                    }
                }
            }
        }

        void RefreshEnergyBarSmooth()
        {
            if (_feed == null)
            {
                return;
            }

            float e = _feed.Energy;
            int floorEnergy = Mathf.Clamp(Mathf.FloorToInt(e + 1e-4f), 0, 10);

            if (floorEnergy != _lastEnergyInt)
            {
                if (floorEnergy > _lastEnergyInt && _lastEnergyInt >= 0)
                {
                    _energyPunchTimer = 0.16f;
                }
                _lastEnergyInt = floorEnergy;
                if (_energyNumberLabel != null)
                {
                    _energyNumberLabel.SetText("{0}", floorEnergy);
                }
                if (_battleDock != null)
                {
                    _battleDock.SetElixirInt(floorEnergy);
                }
            }

            for (int i = 0; i < _energySegments.Length; i++)
            {
                Image seg = _energySegments[i];
                if (seg == null)
                {
                    continue;
                }

                float segFrac = Mathf.Clamp01(e - i);
                if (_battleDock != null)
                {
                    if (segFrac >= 0.999f)
                    {
                        seg.color = _feed.SurgeActive ? new Color(1.00f, 0.88f, 1.00f, 1f) : Color.white;
                    }
                    else if (segFrac > 0.02f)
                    {
                        seg.color = Color.Lerp(new Color(0.28f, 0.16f, 0.38f, 0.92f), Color.white, segFrac);
                    }
                    else
                    {
                        seg.color = new Color(0.26f, 0.14f, 0.35f, 0.90f);
                    }
                }
                else
                {
                    if (segFrac >= 0.999f)
                    {
                        seg.color = _feed.SurgeActive
                            ? new Color(1.00f, 0.45f, 0.96f, 1f)
                            : new Color(0.86f, 0.18f, 0.90f, 1f);
                    }
                    else if (segFrac > 0.02f)
                    {
                        seg.color = Color.Lerp(new Color(0.16f, 0.11f, 0.24f, 0.94f), new Color(0.68f, 0.14f, 0.72f, 1f), segFrac);
                    }
                    else
                    {
                        seg.color = new Color(0.11f, 0.09f, 0.18f, 0.92f);
                    }
                }
            }
        }

        void RefreshCardsAndNext()
        {
            float energy = _feed.Energy;
            for (int i = 0; i < _cardSlots.Length; i++)
            {
                CardSlotView slot = _cardSlots[i];
                if (slot == null)
                {
                    continue;
                }

                CardDefinition def = _feed.GetCardDefinition(_feed.GetHandCardId(i));
                slot.Bind(def, energy, _presenter.SelectedSlot == i);
            }

            if (_feed.NextCardId != _lastNextCardId)
            {
                _lastNextCardId = _feed.NextCardId;
                CardDefinition nextDef = _feed.GetCardDefinition(_feed.NextCardId);
                if (nextDef != null)
                {
                    if (_nextCardBg != null) _nextCardBg.color = _nextCardIcon != null ? Color.white : nextDef.AccentColor;
                    if (_nextCardIcon != null && nextDef.Icon != null)
                    {
                        _nextCardIcon.sprite = nextDef.Icon;
                        _nextCardIcon.color = Color.white;
                    }
                    if (_nextCardLabel != null)
                    {
                        _nextCardLabel.text = _nextCardIcon != null
                            ? nextDef.DisplayName
                            : $"{nextDef.Cost}  {nextDef.DisplayName}";
                    }
                    if (_battleDock != null && _battleDock.NextCostLabel != null)
                    {
                        _battleDock.NextCostLabel.SetText("{0}", nextDef.Cost);
                    }
                }
            }
        }

        void RefreshOverlays()
        {
            if (_pauseOverlay != null)
            {
                _pauseOverlay.SetActive(_presenter.PauseMenuOpen && _feed.Phase != PresentationPhase.Ended);
            }

            if (_helpOverlay != null)
            {
                _helpOverlay.SetActive(_presenter.HelpOpen && _feed.Phase != PresentationPhase.Ended);
            }

            bool ended = _feed.Phase == PresentationPhase.Ended;
            if (!ended)
            {
                _rewardsGrantedForCurrentEnd = false;
            }
            if (_resultOverlay != null && (_resultOverlay.activeSelf != ended || _lastPhase != _feed.Phase))
            {
                _resultOverlay.SetActive(ended);
                if (ended)
                {
                    PopulateResultModal();
                }
            }

            _lastPhase = _feed.Phase;
        }

        void PopulateResultModal()
        {
            bool isDraw = _feed.WinnerSlot == 255;
            bool isVictory = !isDraw && _feed.WinnerSlot == _feed.LocalPlayerSlot;

            int myCrowns = _feed.LocalPlayerSlot == 0 ? _feed.CrownsA : _feed.CrownsB;
            int oppCrowns = _feed.LocalPlayerSlot == 0 ? _feed.CrownsB : _feed.CrownsA;
            if (isVictory && myCrowns == 0)
            {
                myCrowns = 3;
            }

            if (_resultTitleLabel != null)
            {
                _resultPunchTimer = 0.30f;
                _resultTitleLabel.text = isDraw ? "DRAW" : (isVictory ? "VICTORY!" : "DEFEAT");
                _resultTitleLabel.color = isDraw
                    ? new Color(0.85f, 0.90f, 0.96f)
                    : (isVictory ? new Color(1.0f, 0.86f, 0.25f) : new Color(0.95f, 0.35f, 0.32f));
            }

            if (_resultSubtitleLabel != null)
            {
                _resultSubtitleLabel.text = _feed.EndReason switch
                {
                    PresentationEndReason.BaseDestroyed => isDraw ? "Both bases fell together!" : (isVictory ? "Enemy base destroyed!" : "Your base was destroyed."),
                    PresentationEndReason.TimeExpired => isVictory ? "More Base HP at time expiration!" : "Enemy held higher Base HP.",
                    PresentationEndReason.SuddenDeathDamage => isVictory ? "Sudden Death strike won the match!" : "Enemy landed Sudden Death strike.",
                    PresentationEndReason.SuddenDeathTimeoutDraw => "Sudden Death time expired with tied Base HP.",
                    PresentationEndReason.ForfeitDisconnect => isVictory ? "Opponent disconnected — Victory!" : "Disconnected from match.",
                    PresentationEndReason.HostLeft => "Host ended the match.",
                    PresentationEndReason.Quit => isVictory ? "Opponent forfeited — Victory!" : "Match forfeited.",
                    _ => "Match complete."
                };
            }

            if (_resultStatsLabel != null)
            {
                int myHp = Mathf.Max(0, Mathf.CeilToInt(_feed.LocalPlayerSlot == 0 ? _feed.BaseHpA : _feed.BaseHpB));
                int oppHp = Mathf.Max(0, Mathf.CeilToInt(_feed.LocalPlayerSlot == 0 ? _feed.BaseHpB : _feed.BaseHpA));
                _resultStatsLabel.SetText(
                    "Crowns: YOU {0}*  -  *{1} FOE\nYour King: {2} HP  |  Enemy King: {3} HP\nCards: {4}  |  Lost: {5}  |  Defeated: {6}",
                    myCrowns, oppCrowns, myHp, oppHp, _feed.PlayerUnitsPlayed, _feed.PlayerUnitsLost, _feed.EnemyUnitsDestroyed);
            }

            if (_chibiEndPopup != null)
            {
                MatchRewardDelta delta = !_rewardsGrantedForCurrentEnd
                    ? ARRoyalePlayerProgress.ApplyMatchResult(isVictory, isDraw)
                    : (isDraw
                        ? new MatchRewardDelta(0, 100, 10, 10, 0)
                        : (isVictory
                            ? new MatchRewardDelta(30, 250, 25, 25, 1)
                            : new MatchRewardDelta(-15, 50, 0, 15, 0)));
                _rewardsGrantedForCurrentEnd = true;
                _chibiEndPopup.ShowResult(isVictory, isDraw, myCrowns, oppCrowns, delta, animateRollup: true);
            }

            if (_rematchButton != null)
            {
                bool allowRematch = _feed.EndReason != PresentationEndReason.ForfeitDisconnect &&
                                    _feed.EndReason != PresentationEndReason.HostLeft;
                _rematchButton.interactable = allowRematch;
            }
            if (_rematchButtonLabel != null)
            {
                _rematchButtonLabel.text = "REMATCH";
            }

            if (_resultMenuButton != null)
            {
                TMP_Text menuBtnLbl = _resultMenuButton.GetComponentInChildren<TMP_Text>();
                if (menuBtnLbl != null)
                {
                    menuBtnLbl.text = _feed.CanPauseLocally ? "MAIN MENU" : "BACK TO ROOM";
                }
            }
        }

        void UpdateDebugOverlay(float dt)
        {
            if (_debugPanel == null || !_debugPanel.activeSelf || _feed == null || _debugMetricsLabel == null)
            {
                return;
            }

            _debugSampleTimer += dt;
            if (_debugSampleTimer < 0.15f)
            {
                return;
            }

            _debugSampleTimer = 0f;
            int gcKb = Mathf.RoundToInt(UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1024f);
            Vector3 wp = _feed.DebugUnitWorldPos;

            int len = 0;
            AppendAscii(_debugBuffer, ref len, "FPS: ");
            AppendInt(_debugBuffer, ref len, Mathf.RoundToInt(_fpsSmoothed));
            AppendAscii(_debugBuffer, ref len, " (");
            AppendFixed(_debugBuffer, ref len, _frameMsSmoothed, 2);
            AppendAscii(_debugBuffer, ref len, "ms)  Tick: ");
            AppendInt(_debugBuffer, ref len, (int)_feed.LatestTick);
            AppendAscii(_debugBuffer, ref len, "  Units: ");
            AppendInt(_debugBuffer, ref len, _feed.ActiveUnitCount);
            AppendAscii(_debugBuffer, ref len, "  Heap: ");
            AppendInt(_debugBuffer, ref len, gcKb);
            AppendAscii(_debugBuffer, ref len, " KB\nSample Unit#");
            AppendInt(_debugBuffer, ref len, _feed.DebugUnitId);
            AppendAscii(_debugBuffer, ref len, "  s(auth/interp): ");
            AppendFixed(_debugBuffer, ref len, _feed.DebugUnitAuthS, 2);
            AppendAscii(_debugBuffer, ref len, " / ");
            AppendFixed(_debugBuffer, ref len, _feed.DebugUnitInterpS, 2);
            AppendAscii(_debugBuffer, ref len, "\nWorld: (");
            AppendFixed(_debugBuffer, ref len, wp.x, 3);
            AppendAscii(_debugBuffer, ref len, ", ");
            AppendFixed(_debugBuffer, ref len, wp.y, 3);
            AppendAscii(_debugBuffer, ref len, ", ");
            AppendFixed(_debugBuffer, ref len, wp.z, 3);
            AppendAscii(_debugBuffer, ref len, ")");
            _debugMetricsLabel.SetCharArray(_debugBuffer, 0, len);
        }

        static void AppendAscii(char[] buf, ref int len, string text)
        {
            for (int i = 0; i < text.Length && len < buf.Length; i++)
            {
                buf[len++] = text[i];
            }
        }

        static void AppendInt(char[] buf, ref int len, int value)
        {
            if (value < 0)
            {
                if (len < buf.Length)
                {
                    buf[len++] = '-';
                }
                value = value == int.MinValue ? int.MaxValue : -value;
            }

            if (value == 0)
            {
                if (len < buf.Length)
                {
                    buf[len++] = '0';
                }
                return;
            }

            int start = len;
            while (value > 0 && len < buf.Length)
            {
                buf[len++] = (char)('0' + (value % 10));
                value /= 10;
            }

            int end = len - 1;
            while (start < end)
            {
                char tmp = buf[start];
                buf[start++] = buf[end];
                buf[end--] = tmp;
            }
        }

        static void AppendFixed(char[] buf, ref int len, float value, int decimals)
        {
            if (value < 0f)
            {
                if (len < buf.Length)
                {
                    buf[len++] = '-';
                }
                value = -value;
            }

            int scale = decimals == 3 ? 1000 : 100;
            int scaled = Mathf.RoundToInt(value * scale);
            int whole = scaled / scale;
            int frac = scaled % scale;
            AppendInt(buf, ref len, whole);
            if (len < buf.Length)
            {
                buf[len++] = '.';
            }

            for (int div = scale / 10; div >= 1 && len < buf.Length; div /= 10)
            {
                buf[len++] = (char)('0' + ((frac / div) % 10));
            }
        }

        void ApplyLayoutPreference()
        {
            if (_settings == null)
            {
                return;
            }

            bool leftHanded = _settings.LeftHandedLayout;
            if (_battleDock != null)
            {
                _battleDock.SetLeftHanded(leftHanded);
            }
            else if (_handDockRect != null && _energySectionRect != null)
            {
                _handDockRect.anchorMin = leftHanded ? new Vector2(0f, 0f) : new Vector2(0.32f, 0f);
                _handDockRect.anchorMax = leftHanded ? new Vector2(0.68f, 1f) : new Vector2(1f, 1f);
                _energySectionRect.anchorMin = leftHanded ? new Vector2(0.68f, 0f) : new Vector2(0f, 0f);
                _energySectionRect.anchorMax = leftHanded ? new Vector2(1f, 1f) : new Vector2(0.32f, 1f);
            }

            if (_leftHandedButtonLabel != null)
            {
                _leftHandedButtonLabel.text = leftHanded ? "Left-Handed: ON" : "Left-Handed: OFF";
            }
        }

        void ApplyDebugVisibility()
        {
            if (_debugPanel != null)
            {
                bool show = _settings != null && _settings.DebugOverlayEnabled;
                _debugPanel.SetActive(show);
            }
        }

        /// <summary>Resets cached HP/timer/card HUD values cleanly at the start of a new or rematched duel.</summary>
        public void ForceResetDisplayCache()
        {
            _lastEnemyHp = -1;
            _lastOwnHp = -1;
            _lastEnemyLeftHp = -1;
            _lastEnemyRightHp = -1;
            _lastOwnLeftHp = -1;
            _lastOwnRightHp = -1;
            _lastSecDisplay = -1;
            _lastEnergyInt = -1;
            _lastCountdownInt = -1;
            _lastNextCardId = 255;
            _lastPhase = (PresentationPhase)255;
            _lastCrownsA = -1;
            _lastCrownsB = -1;
            _rewardsGrantedForCurrentEnd = false;
        }

        void HandlePresenterSelectionChanged(int newSlot)
        {
            if (newSlot >= 0 && newSlot != _lastHandledSelection)
            {
                PlaySfx(UiSfxType.CardSelect);
            }
            else if (newSlot < 0 && _lastHandledSelection >= 0 && !_suppressNextDeselectSfx)
            {
                PlaySfx(UiSfxType.CardDeselect);
            }

            _suppressNextDeselectSfx = false;
            _lastHandledSelection = newSlot;
        }

        void HandleCardDeploySubmitted(int slotIndex)
        {
            _suppressNextDeselectSfx = true;
        }

        void HandleFeedCardAccepted(byte slotIndex)
        {
            _suppressNextDeselectSfx = true;
            PlaySfx(UiSfxType.CardDeploy);
        }

        void HandleSlotTapped(int slotIndex) => _presenter?.SelectSlot(slotIndex);
        void HandleSlotDragMoved(int slotIndex, Vector2 screenPos)
        {
            if (_presenter != null && _presenter.SelectedSlot != slotIndex)
            {
                _presenter.SelectSlot(slotIndex);
            }
            CardDragMoved?.Invoke(slotIndex, screenPos);
        }
        void HandleSlotDragReleased(int slotIndex, Vector2 screenPos) => CardDragReleased?.Invoke(slotIndex, screenPos);

        void HandleRejectionFeedback(int slotIndex, PresentationRejectReason reason, string msg)
        {
            PlaySfx(UiSfxType.CardReject);
            if (slotIndex >= 0 && slotIndex < _cardSlots.Length && _cardSlots[slotIndex] != null)
            {
                _cardSlots[slotIndex].TriggerRejectShake();
            }
        }

        void HandlePauseClicked()
        {
            _presenter?.TogglePause();
            PlaySfx(_presenter != null && _presenter.PauseMenuOpen ? UiSfxType.ModalOpen : UiSfxType.ModalClose);
        }

        void HandleResumeClicked()
        {
            _presenter?.ResumeGame();
            PlaySfx(UiSfxType.ModalClose);
        }

        void HandleHelpClicked()
        {
            _presenter?.ToggleHelp();
            PlaySfx(_presenter != null && _presenter.HelpOpen ? UiSfxType.ModalOpen : UiSfxType.ModalClose);
        }

        void HandleResetCamClicked()
        {
            PlaySfx(UiSfxType.SoftClick);
            ResetCameraRequested?.Invoke();
        }

        void HandleDebugToggleClicked()
        {
            PlaySfx(UiSfxType.SoftClick);
            if (_settings != null)
            {
                _settings.DebugOverlayEnabled = !_settings.DebugOverlayEnabled;
                _settings.Save();
                ApplyDebugVisibility();
            }
            else if (_debugPanel != null)
            {
                _debugPanel.SetActive(!_debugPanel.activeSelf);
            }
        }

        void HandleLeftHandedToggle()
        {
            if (_settings == null)
            {
                return;
            }

            _settings.LeftHandedLayout = !_settings.LeftHandedLayout;
            _settings.Save();
            ApplyLayoutPreference();
            PlaySfx(_settings.LeftHandedLayout ? UiSfxType.ToggleOn : UiSfxType.ToggleOff);
        }

        void HandleOpenPauseSettingsClicked()
        {
            if (_pauseSettingsModal == null)
            {
                return;
            }

            _pauseSettingsModal.BindSettings(_settings, _audioPack);
            _pauseSettingsModal.Open();
        }

        void HandleModalLeftHandedChanged(bool _) => ApplyLayoutPreference();

        void HandleModalShadowsChanged(bool on)
        {
            Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional)
                {
                    lights[i].shadows = on ? LightShadows.Hard : LightShadows.None;
                }
            }
        }

        void HandleModalRenderScaleChanged(float scale)
        {
            RenderScaleChanged?.Invoke(scale);
            RefreshArSettingsLabels();
        }

        void HandleModalSfxVolumeChanged(float _) => _sfx?.Configure(_audioPack, _settings);

        void HandleRematchClicked()
        {
            _lastHandledSelection = -1;
            _suppressNextDeselectSfx = false;
            _rewardsGrantedForCurrentEnd = false;
            PlaySfx(UiSfxType.BattleStart);
            if (_feed != null && _feed.CanPauseLocally)
            {
                ForceResetDisplayCache();
            }
            _presenter?.RequestRematch();
        }

        void HandleEndMatchShareClicked()
        {
            PlaySfx(UiSfxType.SoftClick);
            int myCrowns = _feed != null ? (_feed.LocalPlayerSlot == 0 ? _feed.CrownsA : _feed.CrownsB) : 3;
            int oppCrowns = _feed != null ? (_feed.LocalPlayerSlot == 0 ? _feed.CrownsB : _feed.CrownsA) : 1;
            GUIUtility.systemCopyBuffer = $"ARRoyale Victory! Crowns {myCrowns}-{oppCrowns} (+30 Trophies)";
            ShowToast("Victory card copied for sharing!");
        }

        void HandleRematchAcceptClicked()
        {
            _lastHandledSelection = -1;
            _suppressNextDeselectSfx = false;
            PlaySfx(UiSfxType.BattleStart);
            RematchOfferResponded?.Invoke(true);
        }

        void HandleRematchDeclineClicked()
        {
            PlaySfx(UiSfxType.SoftClick);
            if (_rematchOfferOverlay != null) _rematchOfferOverlay.SetActive(false);
            RematchOfferResponded?.Invoke(false);
        }

        void HandleRematchNoticeOkClicked()
        {
            PlaySfx(UiSfxType.SoftClick);
            if (_rematchNoticeOverlay != null) _rematchNoticeOverlay.SetActive(false);
            RematchNoticeDismissed?.Invoke();
        }

        void HandleWatchReplayClicked()
        {
            PlaySfx(UiSfxType.BattleStart);
            WatchReplayRequested?.Invoke();
        }

        void HandleEmoteToggleClicked()
        {
            PlaySfx(UiSfxType.SoftClick);
            if (_emoteMenuPanel != null)
            {
                _emoteMenuPanel.SetActive(!_emoteMenuPanel.activeSelf);
            }
        }

        void WireEmoteOptionButtons(bool add)
        {
            if (_emoteOptionButtons == null || _emoteOptionButtons.Length == 0)
            {
                return;
            }

            if (_emoteOptionActions == null || _emoteOptionActions.Length != _emoteOptionButtons.Length)
            {
                _emoteOptionActions = new UnityEngine.Events.UnityAction[_emoteOptionButtons.Length];
                for (int i = 0; i < _emoteOptionButtons.Length; i++)
                {
                    int captured = i;
                    _emoteOptionActions[i] = () => HandleEmoteOptionClicked((byte)captured);
                }
            }

            for (int i = 0; i < _emoteOptionButtons.Length; i++)
            {
                Button btn = _emoteOptionButtons[i];
                if (btn == null) continue;
                if (add) btn.onClick.AddListener(_emoteOptionActions[i]);
                else btn.onClick.RemoveListener(_emoteOptionActions[i]);
            }
        }

        void HandleEmoteOptionClicked(byte emoteId)
        {
            if (_emoteMenuPanel != null)
            {
                _emoteMenuPanel.SetActive(false);
            }
            _presenter?.SendEmote(emoteId);
        }

        static readonly string[] LocalEmoteLabels = { "YOU: GG!", "YOU: NICE!", "YOU: OOPS!", "YOU: WOW!" };
        static readonly string[] FoeEmoteLabels = { "FOE: GG!", "FOE: NICE!", "FOE: OOPS!", "FOE: WOW!" };

        void HandleFeedEmoteReceived(byte senderSlot, byte emoteId)
        {
            bool isLocal = _feed != null && senderSlot == _feed.LocalPlayerSlot;
            int idx = emoteId < 4 ? emoteId : 3;

            if (_emotePopupBanner != null && _emotePopupLabel != null)
            {
                _emotePopupLabel.text = isLocal ? LocalEmoteLabels[idx] : FoeEmoteLabels[idx];
                _emotePopupBanner.SetActive(true);
                _emotePopupTimer = 2.2f;
            }
            PlaySfx(UiSfxType.SoftClick);
        }

        void HandlePauseForfeitClicked()
        {
            PlaySfx(UiSfxType.SoftClick);
            _presenter?.RequestQuitMatch();
            if (_feed == null || _feed.CanPauseLocally)
            {
                BackToMenuRequested?.Invoke();
            }
            else
            {
                // Keep multiplayer peer on the Result overlay so they can Accept/Decline a Rematch or return to Menu cleanly.
                _presenter?.ResumeGame();
            }
        }

        void HandleQuitToMenuClicked()
        {
            PlaySfx(UiSfxType.SoftClick);
            _presenter?.RequestQuitMatch();
            BackToMenuRequested?.Invoke();
        }

        void HandleScanMenuClicked()
        {
            PlaySfx(UiSfxType.SoftClick);
            BackToMenuRequested?.Invoke();
        }

        void HandleReanchorClicked()
        {
            PlaySfx(UiSfxType.SoftClick);
            ReanchorRequested?.Invoke();
        }

        void HandlePlaceOnTableClicked()
        {
            if (_surfacePlacer != null && !_surfacePlacer.TryConfirmSelectedArea())
            {
                PlaySfx(UiSfxType.CardReject);
                ShowToast("Move phone slowly to detect a flat table or floor");
            }
            else
            {
                PlaySfx(UiSfxType.ArScanStart);
            }
        }

        void HandleFlashlightClicked()
        {
            if (_torchController == null)
            {
                PlaySfx(UiSfxType.CardReject);
                ShowToast("Flashlight only available in AR mode");
                return;
            }

            if (!_torchController.IsSupported)
            {
                PlaySfx(UiSfxType.CardReject);
                ShowToast("Flashlight unavailable on this camera");
                RefreshTorchVisual(false);
                return;
            }

            _pendingTorchSfx = true;
            _torchController.ToggleTorch();
        }

        void HandleTorchStateChanged(bool isOn)
        {
            RefreshTorchVisual(isOn);
            if (_pendingTorchSfx)
            {
                _pendingTorchSfx = false;
                PlaySfx(isOn ? UiSfxType.ToggleOn : UiSfxType.ToggleOff);
            }
        }

        void RefreshTorchVisual(bool isOn)
        {
            Color bg = isOn ? new Color(1.0f, 0.82f, 0.18f, 1f) : Color.white;
            Color fg = isOn ? new Color(0.18f, 0.10f, 0.02f, 1f) : Color.white;
            if (_flashlightBg != null) _flashlightBg.color = bg;
            if (_arScanFlashlightBg != null) _arScanFlashlightBg.color = bg;
            if (_flashlightLabel != null)
            {
                _flashlightLabel.color = fg;
                _flashlightLabel.text = isOn ? "TORCH ON" : "TORCH";
            }
        }

        void HandleOcclusionToggleClicked()
        {
            if (_settings == null)
            {
                return;
            }

            _settings.OcclusionEnabled = !_settings.OcclusionEnabled;
            _settings.Save();
            _arEnvController?.SetOcclusionEnabled(_settings.OcclusionEnabled);
            RefreshArSettingsLabels();
            PlaySfx(_settings.OcclusionEnabled ? UiSfxType.ToggleOn : UiSfxType.ToggleOff);
        }

        void HandleScaleDownClicked()
        {
            PlaySfx(UiSfxType.SoftClick);
            AdjustRenderScale(-0.01f);
        }

        void HandleScaleUpClicked()
        {
            PlaySfx(UiSfxType.SoftClick);
            AdjustRenderScale(0.01f);
        }

        void PlaySfx(UiSfxType type)
        {
            if (_sfx == null)
            {
                _sfx = UiSfxPlayer.Resolve(_audioPack, _settings);
            }

            _sfx?.Play(type);
        }

        void AdjustRenderScale(float delta)
        {
            if (_settings == null)
            {
                return;
            }

            _settings.RenderScale = Mathf.Clamp(_settings.RenderScale + delta, 0.025f, 0.12f);
            _settings.Save();
            RenderScaleChanged?.Invoke(_settings.RenderScale);
            RefreshArSettingsLabels();
        }

        void RefreshArSettingsLabels()
        {
            if (_settings == null)
            {
                return;
            }

            if (_occlusionButtonLabel != null && !_useIconOnlyArRail)
            {
                _occlusionButtonLabel.text = _settings.OcclusionEnabled ? "AR Depth Occlusion: ON" : "AR Depth Occlusion: OFF";
            }

            if (_scaleValueLabel != null)
            {
                if (_useIconOnlyArRail)
                {
                    float mult = Mathf.Max(0.2f, _settings.RenderScale / 0.05f);
                    _scaleValueLabel.SetText("{0:0.0}x", mult);
                }
                else
                {
                    _scaleValueLabel.SetText("Scale: {0:0.00} ({1:0.00}m)", _settings.RenderScale, _settings.RenderScale * 16f);
                }
            }
        }

        void UpdateArWayfinder()
        {
            if (_arGuideContainer == null)
            {
                return;
            }

            if (!_isArMode || _arGuideCamera == null || _arGuideTarget == null || !_arGuideTarget.gameObject.activeInHierarchy ||
                (_arScanOverlay != null && _arScanOverlay.activeSelf) || IsPauseVisible || IsResultVisible)
            {
                if (_arGuideContainer.activeSelf)
                {
                    _arGuideContainer.SetActive(false);
                }
                return;
            }

            Vector3 arenaPos = _arGuideTarget.position;
            Vector3 vp = _arGuideCamera.WorldToViewportPoint(arenaPos);
            bool inFront = vp.z > 0.12f;
            bool inView = inFront && vp.x >= 0.10f && vp.x <= 0.90f && vp.y >= 0.14f && vp.y <= 0.86f;

            if (inView)
            {
                if (_arGuideContainer.activeSelf)
                {
                    _arGuideContainer.SetActive(false);
                }
                return;
            }

            if (!_arGuideContainer.activeSelf)
            {
                _arGuideContainer.SetActive(true);
            }

            Vector2 dir = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
            if (!inFront)
            {
                dir = -dir;
            }

            if (dir.sqrMagnitude < 1e-5f)
            {
                dir = Vector2.down;
            }
            dir.Normalize();

            if (_arGuideArrow != null)
            {
                float angleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                _arGuideArrow.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            }

            if (_arGuideRect != null)
            {
                RectTransform parentRt = _arGuideRect.parent as RectTransform;
                float halfW = (parentRt != null ? parentRt.rect.width : 1920f) * 0.36f;
                float halfH = (parentRt != null ? parentRt.rect.height : 1080f) * 0.28f;
                float scaleX = Mathf.Abs(dir.x) > 0.001f ? halfW / Mathf.Abs(dir.x) : float.MaxValue;
                float scaleY = Mathf.Abs(dir.y) > 0.001f ? halfH / Mathf.Abs(dir.y) : float.MaxValue;
                float t = Mathf.Min(scaleX, scaleY);
                _arGuideRect.anchoredPosition = dir * t;
            }

            if (_arGuideLabel != null)
            {
                float distMeters = Vector3.Distance(_arGuideCamera.transform.position, arenaPos);
                int len = 0;
                AppendAscii(_guideBuffer, ref len, !inFront ? "TURN TO ARENA  " : "ARENA  ");
                AppendFixed(_guideBuffer, ref len, distMeters, 1);
                AppendAscii(_guideBuffer, ref len, "m");
                _arGuideLabel.SetCharArray(_guideBuffer, 0, len);
            }
        }
    }
}

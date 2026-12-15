using System;
using Lanefront.AR;
using Lanefront.Core;
using Lanefront.Data;
using Lanefront.Net;
using Lanefront.Presentation;
using Lanefront.Sim;
using Lanefront.Sim.Ai;
using Lanefront.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lanefront.App
{
    /// <summary>Composition root wiring simulation, AI link, ClientReplica, Presentation views, Input, and HUD.</summary>
    public sealed class MatchInstaller : MonoBehaviour, IServiceRegistryConsumer
    {
        [Header("Data & Scene Wiring")]
        [SerializeField] MatchConfig _matchConfig;
        [SerializeField] MatchHudView _hudView;
        [SerializeField] MatchInputController _inputController;
        [SerializeField] MonoBehaviour _sharedOriginComponent;
        [SerializeField] OrbitCameraController _orbitCamera;
        [SerializeField] Camera _matchCamera;
        [SerializeField] Light _directionalLight;
        [SerializeField] Transform _battlefieldRoot;
        [SerializeField] Transform _poolRoot;
        [SerializeField] TMP_FontAsset _worldFont;

        [Header("AR Layer Wiring (Match_AR Only)")]
        [SerializeField] bool _isArMode;
        [SerializeField] MonoBehaviour _torchControllerComponent;
        [SerializeField] MonoBehaviour _arEnvironmentComponent;

        [Header("Audio & VFX")]
        [SerializeField] MatchAudioPack _matchAudioPack;
        [SerializeField] ToyVfxCatalog _vfxCatalog;

        ISettingsService _settings;
        MatchLaunchOptions _launchOptions;
        ISharedOrigin _sharedOrigin;
        IOriginSpikeStatus _originStatus;
        ITorchController _torchController;
        IArSurfacePlacer _surfacePlacer;
        IArEnvironmentController _arEnvController;

        bool _waitingForInitialLock;
        bool _pausedByTrackingLoss;
        bool _lastPlaneCandidate;
        bool _lastAreaSelected;
        bool _lastAreaPinned;
        bool _isReplayMode;
        bool _aiSentEndEmote;
        ReplayRecord _activeRecording;
        SimRunner _recordedRunner;

        MatchRules _rules;
        IMatchLink _matchLink;
        NgoMatchLink _netMatchLink;
        ClientReplica _replica;
        BattlefieldMapper _mapper;
        ArenaBoardView _boardView;
        GhostPreviewView _ghostPreview;
        ArPlacementPreviewView _arPlacementPreview;
        BaseView _baseA;
        BaseView _baseB;
        BaseView _leftTowerA;
        BaseView _rightTowerA;
        BaseView _leftTowerB;
        BaseView _rightTowerB;
        UnitViewManager _viewManager;
        MatchPresentationFeed _feed;
        HudPresenter _presenter;
        MatchAudioController _matchAudio;

        Func<int, InterpolatedUnitState> _cachedUnitGetter;
        bool _initialized;
        int _lastAudioCountdownSec = -1;
        bool _lastAudioSurge;
        bool _playedGoAudio;
        bool _playedEndAudio;

        public MatchPresentationFeed Feed => _feed;
        public HudPresenter Presenter => _presenter;
        public IMatchLink MatchLink => _matchLink;
        public ClientReplica Replica => _replica;
        public BattlefieldMapper Mapper => _mapper;
        public UnitViewManager ViewManager => _viewManager;
        public ToyVfxCatalog VfxCatalog => _vfxCatalog;
        public MatchHudView HudView => _hudView;
        public ArenaBoardView BoardView => _boardView;
        public ArPlacementPreviewView ArPlacementPreview => _arPlacementPreview;
        public MatchAudioController AudioController => _matchAudio;
        public bool IsArMode => _isArMode;
        public bool IsWaitingForInitialLock => _waitingForInitialLock;

        /// <summary>Receives application services cleanly when loaded from Boot -> MainMenu.</summary>
        public void InjectServices(ServiceRegistry services)
        {
            if (services == null)
            {
                return;
            }

            services.TryGet(out _settings);
            services.TryGet(out _launchOptions);
        }

        /// <summary>Assigns all serialized references during programmatic Editor/PlayMode setup.</summary>
        public void ConfigureReferences(
            MatchConfig config,
            MatchHudView hudView,
            MatchInputController inputController,
            MonoBehaviour sharedOriginComponent,
            OrbitCameraController orbitCamera,
            Camera matchCamera,
            Light directionalLight,
            Transform battlefieldRoot,
            Transform poolRoot,
            TMP_FontAsset worldFont)
        {
            _matchConfig = config;
            _hudView = hudView;
            _inputController = inputController;
            _sharedOriginComponent = sharedOriginComponent;
            _orbitCamera = orbitCamera;
            _matchCamera = matchCamera;
            _directionalLight = directionalLight;
            _battlefieldRoot = battlefieldRoot;
            _poolRoot = poolRoot;
            _worldFont = worldFont;
        }

        /// <summary>Assigns optional AR hardware references cleanly for Match_AR setup.</summary>
        public void ConfigureArReferences(
            bool isArMode,
            MonoBehaviour torchControllerComponent,
            MonoBehaviour arEnvironmentComponent)
        {
            _isArMode = isArMode;
            _torchControllerComponent = torchControllerComponent;
            _arEnvironmentComponent = arEnvironmentComponent;
        }

        /// <summary>Assigns the serialized M5 combat SFX and adaptive music pack cleanly.</summary>
        public void ConfigureMatchAudio(MatchAudioPack pack)
        {
            _matchAudioPack = pack;
        }

        /// <summary>Assigns the serialized ToyVfxCatalog cleanly.</summary>
        public void ConfigureVfxCatalog(ToyVfxCatalog catalog)
        {
            _vfxCatalog = catalog;
        }

        void Start()
        {
            if (!_initialized)
            {
                InitializeMatch();
            }
        }

        void OnDestroy()
        {
            if (_hudView != null)
            {
                _hudView.BackToMenuRequested -= HandleBackToMenuRequested;
                _hudView.ResetCameraRequested -= HandleResetCameraRequested;
                _hudView.ReanchorRequested -= HandleReanchorRequested;
                _hudView.RenderScaleChanged -= HandleRenderScaleChanged;
                _hudView.RematchOfferResponded -= HandleRematchOfferResponded;
                _hudView.RematchNoticeDismissed -= HandleRematchNoticeDismissed;
                _hudView.WatchReplayRequested -= HandleWatchReplayRequested;
            }

            if (_feed != null)
            {
                _feed.EmoteRequested -= HandleLocalEmoteRequested;
            }

            if (_recordedRunner != null)
            {
                _recordedRunner.CommandRecorded -= HandleRecordedCommand;
                _recordedRunner = null;
            }

            if (_sharedOrigin != null)
            {
                _sharedOrigin.StateChanged -= HandleOriginStateChanged;
            }

            if (_originStatus != null)
            {
                _originStatus.StatusMessageChanged -= HandleOriginStatusChanged;
            }

            if (_matchLink != null)
            {
                _matchLink.EventReceived -= HandleLinkEvent;
                _matchLink.PlayerStateReceived -= HandlePlayerState;
                _replica?.Detach(_matchLink);
            }

            if (_netMatchLink != null)
            {
                MultiplayerSessionController activeSession = MultiplayerSessionController.ResolveOrCreate();
                if (activeSession != null)
                {
                    activeSession.RemoteMatchStarted -= HandleSessionRemoteMatchStarted;
                    activeSession.PeerReturnedToLobby -= HandlePeerReturnedToLobby;
                }
                _netMatchLink.OpponentPresenceChanged -= HandleOpponentPresenceChanged;
                _netMatchLink.RemoteArenaStatusChanged -= HandleRemoteArenaStatusChanged;
                _netMatchLink.RematchFlowChanged -= HandleRematchFlowChanged;
                _netMatchLink.MatchRestarted -= HandleMutualMatchRestarted;
                _netMatchLink.EmoteReceived -= HandleRemoteEmoteReceived;
                _netMatchLink = null;
            }

            _presenter?.Dispose();
            if (_isArMode)
            {
                Application.targetFrameRate = 60;
            }
        }

        /// <summary>Constructs and wires every M2 match subsystem cleanly with zero singletons or runtime search.</summary>
        public void InitializeMatch()
        {
            if (_initialized)
            {
                return;
            }

            if (_settings == null)
            {
                _settings = new PlayerPrefsSettingsService();
            }

            if (_launchOptions == null)
            {
                _launchOptions = new MatchLaunchOptions { AiDifficultyIndex = _settings.AiDifficultyIndex };
            }

            _sharedOrigin = _sharedOriginComponent as ISharedOrigin;
            _originStatus = _sharedOriginComponent as IOriginSpikeStatus;
            _surfacePlacer = _sharedOriginComponent as IArSurfacePlacer;
            _torchController = _torchControllerComponent as ITorchController;
            _arEnvController = _arEnvironmentComponent as IArEnvironmentController;
            _rules = MatchConfigBaker.Bake(_matchConfig);

            if (_isArMode)
            {
                // Option 3: Disable all realtime shadow map passes in AR mode (including secondary FillLight) for mobile GPU speed.
                Light[] sceneLights = FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < sceneLights.Length; i++)
                {
                    if (sceneLights[i] != null)
                    {
                        sceneLights[i].shadows = LightShadows.None;
                    }
                }
            }
            else if (_directionalLight != null)
            {
                _directionalLight.shadows = _settings.ShadowsEnabled ? LightShadows.Hard : LightShadows.None;
            }

            // Option 4: Start every AR match with heavy environment depth occlusion OFF (user can opt-in via the rail Eye button).
            if (_isArMode && _settings.OcclusionEnabled)
            {
                _settings.OcclusionEnabled = false;
                _settings.Save();
            }
            _arEnvController?.SetOcclusionEnabled(false);

            // Option 5: Cap AR GPU cadence to 30 FPS (matching ARCore camera feed) to prevent thermal throttling; keep Flat 3D at 60 FPS.
            Application.targetFrameRate = _isArMode ? 30 : 60;

            _mapper = new BattlefieldMapper(_battlefieldRoot, in _rules, _settings.RenderScale);
            if (_sharedOrigin != null)
            {
                _mapper.ApplyOriginPose(_sharedOrigin.BattlefieldPose);
            }

            MultiplayerSessionController session = MultiplayerSessionController.ResolveOrCreate();
            bool useMultiplayer = !_launchOptions.IsReplayMode &&
                (_launchOptions.IsMultiplayer || (session != null && session.ActiveMatchLink != null)) &&
                session != null && session.ActiveMatchLink != null;

            uint customDeckMask = _launchOptions.CustomDeckMask != 0u
                ? _launchOptions.CustomDeckMask
                : (_settings != null ? _settings.DeckMask : SimConstants.DefaultDeckMask);

            if (!useMultiplayer && _launchOptions.IsReplayMode &&
                LastMatchReplayStore.TryFromBytes(_launchOptions.ReplayBlob, out ReplayRecord replayRecord))
            {
                _isReplayMode = true;
                _matchLink = new ReplayMatchLink(
                    in _rules,
                    replayRecord.Entries,
                    replayRecord.SeedA,
                    replayRecord.SeedB,
                    SimConstants.OwnerA,
                    skipCountdown: true,
                    deckMaskA: replayRecord.DeckMaskA,
                    deckMaskB: replayRecord.DeckMaskB);
            }
            else if (useMultiplayer)
            {
                _netMatchLink = session.ActiveMatchLink;
                _matchLink = _netMatchLink;
                session.RemoteMatchStarted += HandleSessionRemoteMatchStarted;
                session.PeerReturnedToLobby += HandlePeerReturnedToLobby;
                _netMatchLink.OpponentPresenceChanged += HandleOpponentPresenceChanged;
                _netMatchLink.RemoteArenaStatusChanged += HandleRemoteArenaStatusChanged;
                _netMatchLink.RematchFlowChanged += HandleRematchFlowChanged;
                _netMatchLink.MatchRestarted += HandleMutualMatchRestarted;
                _netMatchLink.EmoteReceived += HandleRemoteEmoteReceived;
                _recordedRunner = _netMatchLink.HostRunner;
            }
            else
            {
                AiDifficulty diff = (AiDifficulty)Mathf.Clamp(_launchOptions.AiDifficultyIndex, 0, 2);
                var localLink = new LocalMatchLink(in _rules, diff, _launchOptions.SeedA, _launchOptions.SeedB, _launchOptions.SkipCountdown, customDeckMask);
                _matchLink = localLink;
                _recordedRunner = localLink.Runner;
            }

            if (_recordedRunner != null)
            {
                _recordedRunner.CommandRecorded += HandleRecordedCommand;
                ResetReplayRecorder(_launchOptions.SeedA, _launchOptions.SeedB, customDeckMask, SimConstants.DefaultDeckMask);
            }

            byte localSlot = _matchLink.LocalPlayerSlot;
            if (_sharedOrigin is Lanefront.AR.SharedOriginAnchor arAnchor)
            {
                arAnchor.ConfigureLocalPlayerSlot(localSlot);
            }

            if (_orbitCamera != null)
            {
                _orbitCamera.SetTarget(_battlefieldRoot);
                _orbitCamera.SetDefaultYaw(localSlot == SimConstants.OwnerB ? 180f : 0f);
                _orbitCamera.ResetView();
            }

            _boardView = ArenaBoardView.Create(_battlefieldRoot, in _rules, localSlot);
            _baseA = BaseView.Create(_battlefieldRoot, SimConstants.OwnerA, _mapper.SimToLocalKing(0f), _rules.BaseRadius, _worldFont, lane: SimConstants.KingLaneSentinel, isKingTower: true);
            _baseB = BaseView.Create(_battlefieldRoot, SimConstants.OwnerB, _mapper.SimToLocalKing(_rules.LaneLength), _rules.BaseRadius, _worldFont, lane: SimConstants.KingLaneSentinel, isKingTower: true);
            float sideOffset = Mathf.Min(SimConstants.SideTowerOffsetS, _rules.LaneLength * 0.25f);
            float sideRadius = _rules.BaseRadius * SimConstants.SideTowerRadiusScale;
            byte rightLane = (byte)Mathf.Max(1, _rules.LaneCount - 1);
            _leftTowerA = BaseView.Create(_battlefieldRoot, SimConstants.OwnerA, _mapper.SimToLocal(0, sideOffset), sideRadius, _worldFont, lane: 0, isKingTower: false);
            _rightTowerA = BaseView.Create(_battlefieldRoot, SimConstants.OwnerA, _mapper.SimToLocal(rightLane, sideOffset), sideRadius, _worldFont, lane: rightLane, isKingTower: false);
            _leftTowerB = BaseView.Create(_battlefieldRoot, SimConstants.OwnerB, _mapper.SimToLocal(0, _rules.LaneLength - sideOffset), sideRadius, _worldFont, lane: 0, isKingTower: false);
            _rightTowerB = BaseView.Create(_battlefieldRoot, SimConstants.OwnerB, _mapper.SimToLocal(rightLane, _rules.LaneLength - sideOffset), sideRadius, _worldFont, lane: rightLane, isKingTower: false);
            _ghostPreview = GhostPreviewView.Create(_battlefieldRoot);
            if (_isArMode)
            {
                _arPlacementPreview = ArPlacementPreviewView.Create(in _rules);
            }

            _replica = new ClientReplica(in _rules);
            _replica.Attach(_matchLink);

            _viewManager = new UnitViewManager(_poolRoot, _mapper, _matchConfig, in _rules, _baseA, _baseB, _vfxCatalog);
            _viewManager.BindSideTowers(_leftTowerA, _rightTowerA, _leftTowerB, _rightTowerB);
            if (_poolRoot != null)
            {
                _matchAudio = _poolRoot.GetComponent<MatchAudioController>() ?? _poolRoot.gameObject.AddComponent<MatchAudioController>();
                _matchAudio.Configure(_matchAudioPack, _settings);
            }
            _viewManager.BindGameFeelDrivers(_matchAudio, _orbitCamera);
            _cachedUnitGetter = _replica.GetUnit;

            _feed = new MatchPresentationFeed();
            _feed.Initialize(
                _matchConfig,
                in _rules,
                _matchLink.LocalPlayerSlot,
                _matchLink.CanPauseLocally,
                sendPlayCard: HandleSendPlayCard,
                requestPause: HandleRequestPause,
                requestForfeit: HandleRequestForfeit,
                requestRematch: HandleRequestRematch);
            _feed.EmoteRequested += HandleLocalEmoteRequested;

            _matchLink.EventReceived += HandleLinkEvent;
            _matchLink.PlayerStateReceived += HandlePlayerState;
            _matchLink.RequestInitialSync();

            if (_replica.HasPlayerState)
            {
                _feed.ApplyPlayerState(_replica.LatestPlayerState);
            }

            _presenter = new HudPresenter(_feed);
            if (_hudView != null)
            {
                _hudView.Bind(_feed, _presenter, _settings);
                _hudView.BindArControls(_isArMode, _torchController, _surfacePlacer, _arEnvController);
                _hudView.BindArWayfinder(_matchCamera, _battlefieldRoot);
                _hudView.BackToMenuRequested += HandleBackToMenuRequested;
                _hudView.ResetCameraRequested += HandleResetCameraRequested;
                _hudView.ReanchorRequested += HandleReanchorRequested;
                _hudView.RenderScaleChanged += HandleRenderScaleChanged;
                _hudView.RematchOfferResponded += HandleRematchOfferResponded;
                _hudView.RematchNoticeDismissed += HandleRematchNoticeDismissed;
                _hudView.WatchReplayRequested += HandleWatchReplayRequested;
                if (_isReplayMode)
                {
                    _hudView.ShowToast("REPLAY MODE · Last Match");
                }
            }

            if (_inputController != null)
            {
                _inputController.Initialize(
                    _matchCamera,
                    _mapper,
                    _boardView,
                    _ghostPreview,
                    _feed,
                    _presenter,
                    _hudView,
                    _orbitCamera,
                    rotateArenaYaw: null,
                    scaleArenaDelta: HandleArPinchScale);
            }

            if (_sharedOrigin != null)
            {
                _sharedOrigin.StateChanged += HandleOriginStateChanged;
            }

            if (_originStatus != null)
            {
                _originStatus.StatusMessageChanged += HandleOriginStatusChanged;
            }

            bool originLocked = _sharedOrigin == null || _sharedOrigin.State == OriginState.Locked;
            _waitingForInitialLock = _isArMode && !originLocked;
            if (_battlefieldRoot != null)
            {
                _battlefieldRoot.gameObject.SetActive(originLocked);
            }

            _boardView?.SetArMatPassthrough(_isArMode && (_surfacePlacer?.LockedViaMarker ?? false));
            _inputController?.SetArSurfacePlacement(_surfacePlacer, _isArMode && !originLocked);
            RefreshArOriginOverlay();

            _initialized = true;
            if (originLocked)
            {
                StepVisualFrame(0f);
            }
        }

        void Update()
        {
            if (!_initialized)
            {
                return;
            }

            if (_isArMode && _sharedOrigin != null)
            {
                if (_sharedOrigin.State != OriginState.Locked)
                {
                    bool hasPlane = _surfacePlacer != null && _surfacePlacer.HasSurfaceCandidate;
                    bool hasArea = _surfacePlacer != null && _surfacePlacer.HasSelectedArea;
                    bool isPinned = _surfacePlacer != null && _surfacePlacer.IsSelectedAreaPinned;
                    if (_arPlacementPreview != null && _mapper != null)
                    {
                        _arPlacementPreview.SetAreaPreview(
                            hasArea,
                            hasArea ? _surfacePlacer.SelectedAreaPose : default,
                            _mapper.RenderScale,
                            isPinned,
                            Time.unscaledTime);
                    }

                    if (hasPlane != _lastPlaneCandidate || hasArea != _lastAreaSelected || isPinned != _lastAreaPinned)
                    {
                        _lastPlaneCandidate = hasPlane;
                        _lastAreaSelected = hasArea;
                        _lastAreaPinned = isPinned;
                        RefreshArOriginOverlay();
                    }

                    // Keep multiplayer netcode + replica synchronized while scanning or relocalizing AR locally.
                    if (_matchLink != null && !_matchLink.CanPauseLocally)
                    {
                        _matchLink.Tick(Time.deltaTime);
                        _replica?.AdvanceFrame(Time.deltaTime);
                    }

                    return;
                }

                _mapper.ApplyOriginPose(_sharedOrigin.BattlefieldPose);
            }

            StepVisualFrame(Time.deltaTime);
        }

        /// <summary>Advances the simulation, replica interpolation, pooled views, and HUD feed for dt seconds.</summary>
        public void StepVisualFrame(float deltaTime)
        {
            _matchLink.Tick(deltaTime);
            _replica.AdvanceFrame(deltaTime);
            _feed.AdvancePredictedEnergy(deltaTime, _rules.EnergyRegenNormal, _rules.EnergyRegenSurge);

            Transform camT = _matchCamera != null ? _matchCamera.transform : null;

            _viewManager.SyncAndRender(
                _replica.UnitCount,
                _cachedUnitGetter,
                deltaTime,
                camT,
                out ushort debugId,
                out float debugAuthS,
                out float debugInterpS,
                out Vector3 debugWorldPos);

            _baseA?.SetKingAwake(_replica.KingAwakeA);
            _baseB?.SetKingAwake(_replica.KingAwakeB);
            if (_baseA != null && _baseA.UpdateBase(_replica.BaseHpA, _replica.BaseMaxHpA, deltaTime, camT)) _viewManager.NotifyTowerCollapsed(_baseA);
            if (_baseB != null && _baseB.UpdateBase(_replica.BaseHpB, _replica.BaseMaxHpB, deltaTime, camT)) _viewManager.NotifyTowerCollapsed(_baseB);
            if (_leftTowerA != null && _leftTowerA.UpdateBase(_replica.LeftTowerHpA, _replica.SideTowerMaxHp, deltaTime, camT)) _viewManager.NotifyTowerCollapsed(_leftTowerA);
            if (_rightTowerA != null && _rightTowerA.UpdateBase(_replica.RightTowerHpA, _replica.SideTowerMaxHp, deltaTime, camT)) _viewManager.NotifyTowerCollapsed(_rightTowerA);
            if (_leftTowerB != null && _leftTowerB.UpdateBase(_replica.LeftTowerHpB, _replica.SideTowerMaxHp, deltaTime, camT)) _viewManager.NotifyTowerCollapsed(_leftTowerB);
            if (_rightTowerB != null && _rightTowerB.UpdateBase(_replica.RightTowerHpB, _replica.SideTowerMaxHp, deltaTime, camT)) _viewManager.NotifyTowerCollapsed(_rightTowerB);
            bool openLeft = _matchLink.LocalPlayerSlot == SimConstants.OwnerA ? _replica.LeftTowerHpB <= 0f : _replica.LeftTowerHpA <= 0f;
            bool openRight = _matchLink.LocalPlayerSlot == SimConstants.OwnerA ? _replica.RightTowerHpB <= 0f : _replica.RightTowerHpA <= 0f;
            _boardView?.UpdatePocketDeployState(openLeft, openRight);
            _boardView?.UpdateSurgeEffect(_replica.SurgeActive, Time.time);

            UpdateMatchAudioCues(deltaTime);

            _feed.ApplyWorldState(
                _replica.Phase,
                _replica.WinnerSlot,
                _replica.EndReason,
                _replica.SurgeActive,
                _replica.LatestTick,
                _replica.ElapsedSeconds,
                _replica.SuddenDeathElapsedSeconds,
                _replica.CountdownRemaining,
                _replica.BaseHpA,
                _replica.BaseMaxHpA,
                _replica.BaseHpB,
                _replica.BaseMaxHpB,
                _replica.UnitCount,
                debugId,
                debugAuthS,
                debugInterpS,
                debugWorldPos,
                _replica.SideTowerMaxHp,
                _replica.LeftTowerHpA,
                _replica.RightTowerHpA,
                _replica.LeftTowerHpB,
                _replica.RightTowerHpB,
                _replica.KingAwakeA,
                _replica.KingAwakeB);
        }

        void UpdateMatchAudioCues(float deltaTime)
        {
            if (_matchAudio == null || _replica == null)
            {
                return;
            }

            if (_replica.Phase == MatchPhase.Countdown)
            {
                int sec = Mathf.Max(1, Mathf.CeilToInt(_replica.CountdownRemaining));
                if (sec != _lastAudioCountdownSec)
                {
                    _lastAudioCountdownSec = sec;
                    _matchAudio.PlaySfx(MatchSfxType.CountdownPip);
                }
            }
            else if (!_playedGoAudio && (_replica.Phase == MatchPhase.Regulation || _replica.Phase == MatchPhase.SuddenDeath))
            {
                _playedGoAudio = true;
                if (_lastAudioCountdownSec > 0)
                {
                    _matchAudio.PlaySfx(MatchSfxType.CountdownGo);
                }
            }

            if (_replica.SurgeActive && !_lastAudioSurge)
            {
                _lastAudioSurge = true;
                _matchAudio.PlaySfx(MatchSfxType.SurgeHorn);
            }

            if (_replica.Phase == MatchPhase.Ended && !_playedEndAudio)
            {
                _playedEndAudio = true;
                bool isVictory = _replica.WinnerSlot == _matchLink.LocalPlayerSlot;
                _matchAudio.PlaySfx(isVictory ? MatchSfxType.VictoryFanfare : MatchSfxType.DefeatStinger);
            }

            bool isPaused = _presenter != null && _presenter.PauseMenuOpen;
            _matchAudio.StepAudio(_replica.SurgeActive, isPaused, _replica.Phase == MatchPhase.Ended, deltaTime);
        }

        void HandleSendPlayCard(byte slotIndex, byte lane, float deployS)
        {
            _matchLink.Send(new PlayCardCommand(_matchLink.LocalPlayerSlot, slotIndex, lane, deployS));
        }

        void HandleRequestPause(bool pause) => _matchLink.RequestPause(pause);
        void HandleRequestForfeit() => _matchLink.RequestForfeit();

        void HandleRequestRematch()
        {
            uint salt = (uint)System.Environment.TickCount;
            uint seedA = 0x5A170001u ^ salt;
            uint seedB = 0x5A170002u ^ (salt * 31u);

            if (_netMatchLink != null)
            {
                // Multiplayer mutual rematch: wait for opponent Accept before resetting views or restarting simulation.
                _netMatchLink.RequestRematch(seedA, seedB, _launchOptions.SkipCountdown);
                return;
            }

            _viewManager.ResetAll();
            _replica.Reset();
            _feed.ResetMatchCounters();
            ResetAudioCues();
            _aiSentEndEmote = false;
            uint customMask = _settings != null ? _settings.DeckMask : SimConstants.DefaultDeckMask;
            ResetReplayRecorder(seedA, seedB, customMask, SimConstants.DefaultDeckMask);
            _matchLink.RequestRematch(seedA, seedB, _launchOptions.SkipCountdown);
        }

        void ResetAudioCues()
        {
            _lastAudioCountdownSec = -1;
            _lastAudioSurge = false;
            _playedGoAudio = false;
            _playedEndAudio = false;
            _matchAudio?.ResetForRematch();
        }

        void HandleRematchOfferResponded(bool accept) => _netMatchLink?.RespondToRematch(accept);
        void HandleRematchNoticeDismissed() => _netMatchLink?.DismissRematchNotice();

        void HandleRematchFlowChanged(RematchFlowState state, string detail)
        {
            if (_hudView == null)
            {
                return;
            }

            bool rematchAllowed = _netMatchLink == null || _netMatchLink.IsOpponentConnected;
            _hudView.SetRematchUiState(
                waitingForOpponent: state == RematchFlowState.WaitingForOpponent,
                showOffer: state == RematchFlowState.IncomingOffer,
                showNotice: state == RematchFlowState.Declined,
                message: detail,
                rematchAllowed: rematchAllowed);
        }

        void HandleMutualMatchRestarted()
        {
            _hudView?.SetRematchUiState(false, false, false, string.Empty);
            _hudView?.ForceResetDisplayCache();
            _viewManager?.ResetAll();
            _replica?.Reset();
            _feed?.ResetMatchCounters();
            ResetAudioCues();
            _aiSentEndEmote = false;
            ResetReplayRecorder(_launchOptions.SeedA, _launchOptions.SeedB, _launchOptions.CustomDeckMask, SimConstants.DefaultDeckMask);
        }

        void HandleRecordedCommand(PlayCardCommand cmd, int tick)
        {
            if (_activeRecording != null && _activeRecording.Entries.Count < LastMatchReplayStore.MaxRecordedCommands)
            {
                _activeRecording.Entries.Add(new ReplayCommandEntry(tick, in cmd));
            }
        }

        void ResetReplayRecorder(uint seedA, uint seedB, uint maskA, uint maskB)
        {
            if (_isReplayMode || _recordedRunner == null)
            {
                return;
            }

            _activeRecording = new ReplayRecord
            {
                SeedA = seedA,
                SeedB = seedB,
                DeckMaskA = maskA != 0u ? maskA : SimConstants.DefaultDeckMask,
                DeckMaskB = maskB != 0u ? maskB : SimConstants.DefaultDeckMask
            };
        }

        void HandleLocalEmoteRequested(byte emoteId)
        {
            if (_netMatchLink != null)
            {
                _netMatchLink.SendEmote(emoteId);
                return;
            }

            _feed?.NotifyEmoteReceived(_matchLink.LocalPlayerSlot, emoteId);
        }

        void HandleRemoteEmoteReceived(byte senderSlot, byte emoteId)
        {
            _feed?.NotifyEmoteReceived(senderSlot, emoteId);
        }

        void HandleWatchReplayRequested()
        {
            if (!LastMatchReplayStore.TryLoadLatestBytes(out byte[] blob))
            {
                _hudView?.ShowToast("No recorded replay available yet.");
                return;
            }

            if (_launchOptions != null)
            {
                _launchOptions.ClearMultiplayer();
                _launchOptions.IsReplayMode = true;
                _launchOptions.ReplayBlob = blob;
                _launchOptions.SkipCountdown = true;
            }

            SceneManager.LoadScene(AppScenes.MatchFlat);
        }

        void HandlePlayerState(PlayerSnapshotState ps)
        {
            if (ps.PlayerSlot == _matchLink.LocalPlayerSlot)
            {
                _feed.ApplyPlayerState(in ps);
            }
        }

        void HandleLinkEvent(MatchEvent ev)
        {
            _viewManager?.HandleSimEvent(in ev);
            _feed?.HandleSimEvent(in ev);
            if (ev.Type == MatchEventType.MatchEnded)
            {
                if (!_isReplayMode && _activeRecording != null)
                {
                    LastMatchReplayStore.SaveLatest(_activeRecording);
                }

                if (_netMatchLink == null && !_isReplayMode && !_aiSentEndEmote)
                {
                    _aiSentEndEmote = true;
                    _feed?.NotifyEmoteReceived(SimConstants.OwnerB, 0);
                }
            }
        }

        void HandleResetCameraRequested() => _orbitCamera?.ResetView();

        void HandleBackToMenuRequested()
        {
            MultiplayerSessionController session = MultiplayerSessionController.ResolveOrCreate();
            if (session != null && (_launchOptions.IsMultiplayer || session.ActiveMatchLink != null || session.State != LobbyState.Idle))
            {
                // Keep the room open so both players return cleanly to the same Multiplayer Room until they explicitly Leave Room.
                session.ReturnToLobby(notifyPeer: true);
            }

            _launchOptions?.ClearMultiplayer();
            SceneManager.LoadScene(AppScenes.MainMenu);
        }

        void HandleSessionRemoteMatchStarted(uint seedA, uint seedB, bool useArArena)
        {
            MultiplayerSessionController session = MultiplayerSessionController.ResolveOrCreate();
            if (session == null)
            {
                return;
            }

            uint clientMask = _settings != null ? _settings.DeckMask : SimConstants.DefaultDeckMask;
            session.CreateClientMatchLink(in _rules, seedA, seedB, clientMask);
            if (_launchOptions != null)
            {
                _launchOptions.IsMultiplayer = true;
                _launchOptions.IsHost = false;
                _launchOptions.LocalPlayerSlot = SimConstants.OwnerB;
                _launchOptions.UseArArena = useArArena;
                _launchOptions.RoomCode = session.RoomCode;
                _launchOptions.SeedA = seedA;
                _launchOptions.SeedB = seedB;
                _launchOptions.CustomDeckMask = clientMask;
                _launchOptions.SkipCountdown = false;
            }

            SceneManager.LoadScene(useArArena ? AppScenes.MatchAr : AppScenes.MatchFlat);
        }

        void HandlePeerReturnedToLobby()
        {
            _hudView?.ShowToast("Opponent returned to the Room!");
        }

        void HandleOpponentPresenceChanged(bool connected, float graceRemainingSeconds)
        {
            if (_hudView == null)
            {
                return;
            }

            _hudView.ShowToast(
                connected
                    ? "Opponent reconnected!"
                    : $"Opponent disconnected — Forfeit in {Mathf.CeilToInt(graceRemainingSeconds)}s");
        }

        void HandleRemoteArenaStatusChanged(bool locked, bool viaMarker)
        {
            if (_isArMode && locked && _sharedOrigin != null && _sharedOrigin.State != OriginState.Locked && _hudView != null)
            {
                _hudView.ShowToast(viaMarker
                    ? "Opponent locked Battle Mat! Scan Mat or tap PLACE ARENA"
                    : "Opponent placed Arena! Aim at table & tap PLACE ARENA");
            }

            RefreshArOriginOverlay();
        }

        void HandleRenderScaleChanged(float scale) => _mapper?.SetRenderScale(scale);

        void HandleArPinchScale(float scaleDelta)
        {
            if (!_isArMode || _mapper == null)
            {
                return;
            }

            float nextScale = Mathf.Clamp(_mapper.RenderScale + scaleDelta, 0.020f, 0.15f);
            _mapper.SetRenderScale(nextScale);
            if (_settings != null)
            {
                _settings.RenderScale = nextScale;
            }
        }

        void HandleReanchorRequested()
        {
            if (!_isArMode || _sharedOrigin == null)
            {
                return;
            }

            if (_feed != null && _feed.Phase != PresentationPhase.Ended && !_waitingForInitialLock
                && _matchLink != null && _matchLink.CanPauseLocally)
            {
                _pausedByTrackingLoss = true;
                _matchLink.RequestPause(true);
            }

            if (_battlefieldRoot != null)
            {
                _battlefieldRoot.gameObject.SetActive(false);
            }

            _sharedOrigin.Reset();
        }

        void HandleOriginStateChanged(OriginState state)
        {
            if (!_isArMode)
            {
                return;
            }

            bool locked = state == OriginState.Locked;
            if (locked)
            {
                _arPlacementPreview?.SetAreaPreview(false, default, _mapper != null ? _mapper.RenderScale : 0.05f, false, Time.unscaledTime);
                _mapper.ApplyOriginPose(_sharedOrigin.BattlefieldPose);
                if (_battlefieldRoot != null)
                {
                    _battlefieldRoot.gameObject.SetActive(true);
                }

                bool viaMarker = _surfacePlacer?.LockedViaMarker ?? false;
                _boardView?.SetArMatPassthrough(viaMarker);
                _netMatchLink?.NotifyLocalArenaStatus(true, viaMarker);

                if (_waitingForInitialLock)
                {
                    _waitingForInitialLock = false;
                    StepVisualFrame(0f);
                }
                else if (_pausedByTrackingLoss)
                {
                    _pausedByTrackingLoss = false;
                    if ((_presenter == null || !_presenter.PauseMenuOpen) && _matchLink != null && _matchLink.CanPauseLocally)
                    {
                        _matchLink.RequestPause(false);
                    }
                }
            }
            else if (!_waitingForInitialLock && state == OriginState.Lost)
            {
                // ASSUMPTION #27: Local AR relocalization pauses solo matches only; multiplayer continues cleanly without freezing the opponent.
                if (_feed != null && _feed.Phase != PresentationPhase.Ended && _matchLink != null && _matchLink.CanPauseLocally)
                {
                    _pausedByTrackingLoss = true;
                    _matchLink.RequestPause(true);
                }
            }
            else if (_waitingForInitialLock && _battlefieldRoot != null)
            {
                _battlefieldRoot.gameObject.SetActive(false);
            }

            _inputController?.SetArSurfacePlacement(_surfacePlacer, _isArMode && !locked);
            RefreshArOriginOverlay();
        }

        void HandleOriginStatusChanged(string message) => RefreshArOriginOverlay();

        void RefreshArOriginOverlay()
        {
            if (_hudView == null)
            {
                return;
            }

            if (!_isArMode || _sharedOrigin == null)
            {
                _hudView.SetArOriginOverlay(false, string.Empty, false);
                return;
            }

            bool locked = _sharedOrigin.State == OriginState.Locked;
            string status = _originStatus != null ? _originStatus.StatusMessage : "Point at Battle Mat or flat table";
            if (!locked && _netMatchLink != null && _netMatchLink.RemoteArenaLocked)
            {
                status = _netMatchLink.RemoteArenaViaMarker
                    ? "Opponent locked Battle Mat! Point at Mat or tap PLACE ARENA"
                    : "Opponent placed Arena! Aim at your side of the table & tap PLACE ARENA";
            }

            bool hasArea = _surfacePlacer != null && _surfacePlacer.HasSelectedArea;
            bool hasPlane = hasArea || (_surfacePlacer != null && _surfacePlacer.HasSurfaceCandidate);
            _lastPlaneCandidate = hasPlane;
            _lastAreaSelected = hasArea;
            _lastAreaPinned = _surfacePlacer != null && _surfacePlacer.IsSelectedAreaPinned;
            _hudView.SetArOriginOverlay(!locked, status, hasPlane);
        }
    }
}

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

        MatchRules _rules;
        LocalMatchLink _matchLink;
        ClientReplica _replica;
        BattlefieldMapper _mapper;
        ArenaBoardView _boardView;
        GhostPreviewView _ghostPreview;
        BaseView _baseA;
        BaseView _baseB;
        UnitViewManager _viewManager;
        MatchPresentationFeed _feed;
        HudPresenter _presenter;

        Func<int, InterpolatedUnitState> _cachedUnitGetter;
        bool _initialized;

        public MatchPresentationFeed Feed => _feed;
        public HudPresenter Presenter => _presenter;
        public LocalMatchLink MatchLink => _matchLink;
        public ClientReplica Replica => _replica;
        public BattlefieldMapper Mapper => _mapper;
        public UnitViewManager ViewManager => _viewManager;
        public MatchHudView HudView => _hudView;
        public ArenaBoardView BoardView => _boardView;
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

            _presenter?.Dispose();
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

            if (_directionalLight != null)
            {
                _directionalLight.shadows = _settings.ShadowsEnabled ? LightShadows.Hard : LightShadows.None;
            }

            _arEnvController?.SetOcclusionEnabled(_settings.OcclusionEnabled);

            _mapper = new BattlefieldMapper(_battlefieldRoot, in _rules, _settings.RenderScale);
            if (_sharedOrigin != null)
            {
                _mapper.ApplyOriginPose(_sharedOrigin.BattlefieldPose);
            }

            if (_orbitCamera != null)
            {
                _orbitCamera.SetTarget(_battlefieldRoot);
                _orbitCamera.ResetView();
            }

            _boardView = ArenaBoardView.Create(_battlefieldRoot, in _rules, SimConstants.OwnerA);
            _baseA = BaseView.Create(_battlefieldRoot, SimConstants.OwnerA, _mapper.SimToLocal(1, 0f), _rules.BaseRadius, _worldFont);
            _baseB = BaseView.Create(_battlefieldRoot, SimConstants.OwnerB, _mapper.SimToLocal(1, _rules.LaneLength), _rules.BaseRadius, _worldFont);
            _ghostPreview = GhostPreviewView.Create(_battlefieldRoot);

            AiDifficulty diff = (AiDifficulty)Mathf.Clamp(_launchOptions.AiDifficultyIndex, 0, 2);
            _matchLink = new LocalMatchLink(in _rules, diff, _launchOptions.SeedA, _launchOptions.SeedB, _launchOptions.SkipCountdown);
            _replica = new ClientReplica(in _rules);
            _replica.Attach(_matchLink);

            _viewManager = new UnitViewManager(_poolRoot, _mapper, _matchConfig, in _rules, _baseA, _baseB);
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
                _hudView.BackToMenuRequested += HandleBackToMenuRequested;
                _hudView.ResetCameraRequested += HandleResetCameraRequested;
                _hudView.ReanchorRequested += HandleReanchorRequested;
                _hudView.RenderScaleChanged += HandleRenderScaleChanged;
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
                    _orbitCamera);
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
                    if (hasPlane != _lastPlaneCandidate)
                    {
                        _lastPlaneCandidate = hasPlane;
                        RefreshArOriginOverlay();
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

            _baseA?.UpdateBase(_replica.BaseHpA, _replica.BaseMaxHpA, deltaTime, camT);
            _baseB?.UpdateBase(_replica.BaseHpB, _replica.BaseMaxHpB, deltaTime, camT);
            _boardView?.UpdateSurgeEffect(_replica.SurgeActive, Time.time);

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
                debugWorldPos);
        }

        void HandleSendPlayCard(byte slotIndex, byte lane, float deployS)
        {
            _matchLink.Send(new PlayCardCommand(_matchLink.LocalPlayerSlot, slotIndex, lane, deployS));
        }

        void HandleRequestPause(bool pause) => _matchLink.RequestPause(pause);
        void HandleRequestForfeit() => _matchLink.RequestForfeit();

        void HandleRequestRematch()
        {
            _viewManager.ResetAll();
            _replica.Reset();
            _feed.ResetMatchCounters();
            uint salt = (uint)System.Environment.TickCount;
            _matchLink.RequestRematch(0x5A170001u ^ salt, 0x5A170002u ^ (salt * 31u), _launchOptions.SkipCountdown);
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
        }

        void HandleResetCameraRequested() => _orbitCamera?.ResetView();
        void HandleBackToMenuRequested() => SceneManager.LoadScene(AppScenes.MainMenu);
        void HandleRenderScaleChanged(float scale) => _mapper?.SetRenderScale(scale);

        void HandleReanchorRequested()
        {
            if (!_isArMode || _sharedOrigin == null)
            {
                return;
            }

            if (_feed != null && _feed.Phase != PresentationPhase.Ended && !_waitingForInitialLock)
            {
                _pausedByTrackingLoss = true;
                _matchLink?.RequestPause(true);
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
                _mapper.ApplyOriginPose(_sharedOrigin.BattlefieldPose);
                if (_battlefieldRoot != null)
                {
                    _battlefieldRoot.gameObject.SetActive(true);
                }

                _boardView?.SetArMatPassthrough(_surfacePlacer?.LockedViaMarker ?? false);

                if (_waitingForInitialLock)
                {
                    _waitingForInitialLock = false;
                    StepVisualFrame(0f);
                }
                else if (_pausedByTrackingLoss)
                {
                    _pausedByTrackingLoss = false;
                    if (_presenter == null || !_presenter.PauseMenuOpen)
                    {
                        _matchLink?.RequestPause(false);
                    }
                }
            }
            else if (!_waitingForInitialLock && state == OriginState.Lost)
            {
                if (_feed != null && _feed.Phase != PresentationPhase.Ended)
                {
                    _pausedByTrackingLoss = true;
                    _matchLink?.RequestPause(true);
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
            bool hasPlane = _surfacePlacer != null && _surfacePlacer.HasSurfaceCandidate;
            _lastPlaneCandidate = hasPlane;
            _hudView.SetArOriginOverlay(!locked, status, hasPlane);
        }
    }
}

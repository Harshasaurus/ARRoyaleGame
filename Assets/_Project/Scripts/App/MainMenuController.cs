using Lanefront.Core;
using Lanefront.Data;
using Lanefront.Net;
using Lanefront.Sim;
using Lanefront.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lanefront.App
{
    /// <summary>Wires MainMenuView actions, persistent preferences, and M4 2-player Party Lobby cleanly without singletons.</summary>
    public sealed class MainMenuController : MonoBehaviour, IServiceRegistryConsumer
    {
        [SerializeField] MainMenuView _view;
        [SerializeField] MatchConfig _matchConfig;

        ServiceRegistry _services;
        ISettingsService _settings;
        MatchLaunchOptions _launchOptions;
        MultiplayerSessionController _session;
        MatchRules _cachedRules;

        /// <summary>Receives Boot ServiceRegistry prior to menu interaction.</summary>
        public void InjectServices(ServiceRegistry services)
        {
            _services = services;
            _settings = services != null && services.TryGet(out ISettingsService s) ? s : new PlayerPrefsSettingsService();
            if (services != null && services.TryGet(out MatchLaunchOptions opts))
            {
                _launchOptions = opts;
            }

            if (_view != null)
            {
                _view.BindSettings(_settings);
            }
        }

        void Awake()
        {
            // Fallback when launched directly from MainMenu scene in Editor without Boot.
            if (_settings == null)
            {
                _settings = new PlayerPrefsSettingsService();
            }

            if (_launchOptions == null)
            {
                _launchOptions = new MatchLaunchOptions();
            }

            _cachedRules = _matchConfig != null
                ? MatchConfigBaker.Bake(_matchConfig)
                : CreateFallbackRules();
        }

        void OnEnable()
        {
            _session = MultiplayerSessionController.ResolveOrCreate();
            if (_session != null)
            {
                _session.StateChanged += RefreshPartyLobbyView;
                _session.DiscoveredRoomsChanged += RefreshDiscoveredRoomsView;
                _session.RemoteMatchStarted += HandleRemoteMatchStarted;
            }

            if (_view != null)
            {
                _view.SetHeader("ARRoyale", "Tabletop AR Arena · 2 Lanes");
                _view.BindSettings(_settings);
                _view.PlayVsAiRequested += HandlePlayVsAiRequested;
                _view.MatchArRequested += HandleMatchArRequested;
                _view.WatchReplayRequested += HandleWatchReplayRequested;
                _view.DeckMaskChanged += HandleDeckMaskChanged;
                _view.PartyOpened += HandlePartyOpened;
                _view.PartyClosed += HandlePartyClosed;
                _view.PartyRefreshRequested += HandlePartyRefreshRequested;
                _view.HostPartyRequested += HandleHostPartyRequested;
                _view.JoinPartyRequested += HandleJoinPartyRequested;
                _view.JoinDiscoveredRoomRequested += HandleJoinDiscoveredRoomRequested;
                _view.StartPartyDuelRequested += HandleStartPartyDuelRequested;
                _view.PartyArenaModeChanged += HandlePartyArenaModeChanged;
                _view.LeavePartyRequested += HandleLeavePartyRequested;
            }

            RefreshPartyLobbyView();
            RefreshDiscoveredRoomsView();
            _view?.SetReplayAvailable(LastMatchReplayStore.HasSavedReplay());

            if (_session != null && (_session.PendingOpenRoomModal ||
                                     _session.State == LobbyState.WaitingForGuest ||
                                     _session.State == LobbyState.ReadyToStart))
            {
                _session.ConsumePendingOpenRoomModal();
                _view?.OpenPartyModal();
            }
        }

        void OnDisable()
        {
            if (_session != null)
            {
                _session.StateChanged -= RefreshPartyLobbyView;
                _session.DiscoveredRoomsChanged -= RefreshDiscoveredRoomsView;
                _session.RemoteMatchStarted -= HandleRemoteMatchStarted;
            }

            if (_view != null)
            {
                _view.PlayVsAiRequested -= HandlePlayVsAiRequested;
                _view.MatchArRequested -= HandleMatchArRequested;
                _view.WatchReplayRequested -= HandleWatchReplayRequested;
                _view.DeckMaskChanged -= HandleDeckMaskChanged;
                _view.PartyOpened -= HandlePartyOpened;
                _view.PartyClosed -= HandlePartyClosed;
                _view.PartyRefreshRequested -= HandlePartyRefreshRequested;
                _view.HostPartyRequested -= HandleHostPartyRequested;
                _view.JoinPartyRequested -= HandleJoinPartyRequested;
                _view.JoinDiscoveredRoomRequested -= HandleJoinDiscoveredRoomRequested;
                _view.StartPartyDuelRequested -= HandleStartPartyDuelRequested;
                _view.PartyArenaModeChanged -= HandlePartyArenaModeChanged;
                _view.LeavePartyRequested -= HandleLeavePartyRequested;
            }
        }

        void HandlePlayVsAiRequested()
        {
            _session?.LeaveSession();
            MatchLaunchOptions opts = ResolveLaunchOptions();
            opts.ClearMultiplayer();
            opts.CustomDeckMask = _settings != null ? _settings.DeckMask : SimConstants.DefaultDeckMask;
            opts.AiDifficultyIndex = _settings != null ? _settings.AiDifficultyIndex : 1;
            uint salt = (uint)System.Environment.TickCount;
            opts.SeedA = 0x1A2B3C4Du ^ (salt * 7919u);
            opts.SeedB = 0x9E8D7C6Bu ^ (salt * 104729u);
            opts.SkipCountdown = false;

            SceneManager.LoadScene(AppScenes.MatchFlat);
        }

        void HandleMatchArRequested()
        {
            _session?.LeaveSession();
            MatchLaunchOptions opts = ResolveLaunchOptions();
            opts.ClearMultiplayer();
            opts.CustomDeckMask = _settings != null ? _settings.DeckMask : SimConstants.DefaultDeckMask;
            opts.AiDifficultyIndex = _settings != null ? _settings.AiDifficultyIndex : 1;
            uint salt = (uint)System.Environment.TickCount;
            opts.SeedA = 0x1A2B3C4Du ^ (salt * 7919u);
            opts.SeedB = 0x9E8D7C6Bu ^ (salt * 104729u);
            opts.SkipCountdown = false;

            SceneManager.LoadScene(AppScenes.MatchAr);
        }

        void HandleWatchReplayRequested()
        {
            if (!LastMatchReplayStore.TryLoadLatestBytes(out byte[] blob))
            {
                _view?.SetReplayAvailable(false);
                return;
            }

            _session?.LeaveSession();
            MatchLaunchOptions opts = ResolveLaunchOptions();
            opts.ClearMultiplayer();
            opts.IsReplayMode = true;
            opts.ReplayBlob = blob;
            opts.SkipCountdown = true;
            SceneManager.LoadScene(AppScenes.MatchFlat);
        }

        void HandleDeckMaskChanged(uint newMask)
        {
            ResolveLaunchOptions().CustomDeckMask = newMask;
        }

        void HandlePartyOpened()
        {
            _session = MultiplayerSessionController.ResolveOrCreate();
            if (_session != null && _session.State == LobbyState.Idle)
            {
                _session.StartRoomDiscovery();
            }
            RefreshDiscoveredRoomsView();
        }

        void HandlePartyClosed()
        {
            if (_session != null && _session.State == LobbyState.Idle)
            {
                _session.StopRoomDiscovery();
            }
        }

        void HandlePartyRefreshRequested()
        {
            _session = MultiplayerSessionController.ResolveOrCreate();
            _session?.RefreshRoomDiscovery();
            RefreshDiscoveredRoomsView();
        }

        void HandleHostPartyRequested(bool useArArena)
        {
            _session = MultiplayerSessionController.ResolveOrCreate();
            _session?.HostRoomAsync(useArArena, preferRelayIfAvailable: true);
        }

        void HandleJoinPartyRequested(string codeOrIp)
        {
            _session = MultiplayerSessionController.ResolveOrCreate();
            _session?.JoinRoomAsync(codeOrIp);
        }

        void HandleJoinDiscoveredRoomRequested(DiscoveredRoomInfo room)
        {
            _session = MultiplayerSessionController.ResolveOrCreate();
            _session?.JoinDiscoveredRoom(room);
        }

        void HandlePartyArenaModeChanged(bool useArArena)
        {
            _session?.SetUseArArena(useArArena);
        }

        void HandleLeavePartyRequested()
        {
            _session?.LeaveSession();
            ResolveLaunchOptions().ClearMultiplayer();
            RefreshDiscoveredRoomsView();
        }

        void RefreshDiscoveredRoomsView()
        {
            if (_view != null && _session != null)
            {
                _view.UpdateDiscoveredRooms(_session.DiscoveredRooms);
            }
        }

        void HandleStartPartyDuelRequested()
        {
            if (_session == null)
            {
                return;
            }

            uint salt = (uint)System.Environment.TickCount;
            uint seedA = 0x2468ACE1u ^ (salt * 7919u);
            uint seedB = 0x13579BDFu ^ (salt * 104729u);
            MatchLaunchOptions opts = ResolveLaunchOptions();
            opts.CustomDeckMask = _settings != null ? _settings.DeckMask : SimConstants.DefaultDeckMask;

            if (_session.StartHostedMatch(in _cachedRules, seedA, seedB, opts))
            {
                SceneManager.LoadScene(_session.UseArArena ? AppScenes.MatchAr : AppScenes.MatchFlat);
            }
        }

        void HandleRemoteMatchStarted(uint seedA, uint seedB, bool useArArena)
        {
            if (_session == null)
            {
                return;
            }

            uint clientMask = _settings != null ? _settings.DeckMask : SimConstants.DefaultDeckMask;
            _session.CreateClientMatchLink(in _cachedRules, seedA, seedB, clientMask);
            MatchLaunchOptions opts = ResolveLaunchOptions();
            opts.IsMultiplayer = true;
            opts.IsHost = false;
            opts.LocalPlayerSlot = SimConstants.OwnerB;
            opts.UseArArena = useArArena;
            opts.RoomCode = _session.RoomCode;
            opts.SeedA = seedA;
            opts.SeedB = seedB;
            opts.CustomDeckMask = clientMask;
            opts.SkipCountdown = false;

            SceneManager.LoadScene(useArArena ? AppScenes.MatchAr : AppScenes.MatchFlat);
        }

        void RefreshPartyLobbyView()
        {
            if (_view == null || _session == null)
            {
                return;
            }

            LobbyState st = _session.State;
            bool isBusy = st == LobbyState.Creating || st == LobbyState.Joining;
            bool isInLobby = st == LobbyState.WaitingForGuest || st == LobbyState.ReadyToStart || st == LobbyState.InMatch;
            bool canStart = _session.IsHost && _session.IsGuestConnected;
            string codeDisplay = string.IsNullOrEmpty(_session.RoomCode)
                ? "ROOM CODE: -------"
                : $"ROOM CODE: {_session.RoomCode}";

            _view.UpdatePartyLobbyState(
                _session.StatusMessage,
                codeDisplay,
                _session.IsHost,
                isInLobby,
                canStart,
                _session.UseArArena,
                isBusy);
        }

        MatchLaunchOptions ResolveLaunchOptions()
        {
            if (_launchOptions == null)
            {
                _launchOptions = _services != null && _services.TryGet(out MatchLaunchOptions opts)
                    ? opts
                    : new MatchLaunchOptions();
            }

            return _launchOptions;
        }

        static MatchRules CreateFallbackRules()
        {
            UnitStats[] units =
            {
                new UnitStats(0, UnitLayer.Ground, TargetMask.Ground, 200f, 24f, 1.0f, 0.8f, 0f, 1.3f, 0f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(1, UnitLayer.Ground, TargetMask.Both,   150f, 26f, 0.9f, 4.5f, 0f, 1.2f, 0f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(2, UnitLayer.Ground, TargetMask.Ground,  60f, 14f, 0.8f, 0.6f, 0f, 1.8f, 0f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(3, UnitLayer.Ground, TargetMask.Ground, 900f, 55f, 1.5f, 0.9f, 0f, 0.8f, 0f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(4, UnitLayer.Air,    TargetMask.Both,   220f, 40f, 1.2f, 1.0f, 0f, 1.5f, 0f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(5, UnitLayer.Ground, TargetMask.None,   140f,  0f, 0.0f, 0.0f, 0f, 1.1f, 0f, 25f, 1.5f, 3.0f, 1f, 3.5f, 1.0f),
                new UnitStats(6, UnitLayer.Ground, TargetMask.Ground, 160f, 70f, 2.5f, 4.2f, 1.5f, 0.9f, 1.2f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(7, UnitLayer.Ground, TargetMask.Ground, 700f, 90f, 1.2f, 1.0f, 0f, 1.1f, 0f, 0f, 0f, 0f, 2.0f, 0f, 1.0f)
            };
            CardStats[] cards =
            {
                new CardStats(0, 2, 0, 1, 0f),
                new CardStats(1, 3, 1, 1, 0f),
                new CardStats(2, 3, 2, 3, 0.4f),
                new CardStats(3, 5, 3, 1, 0f),
                new CardStats(4, 4, 4, 1, 0f),
                new CardStats(5, 3, 5, 1, 0f),
                new CardStats(6, 4, 6, 1, 0f),
                new CardStats(7, 6, 7, 1, 0f)
            };
            return new MatchRules(20, 3f, 180f, 120f, 60f, 10f, 5f, 0.5f, 1.0f, 2, 16f, 5f, 1f, 6f, 10f, 15f, 3000f, 1f, 30f, 1f, 4f, 40, 14, 5, 0.5f, 0.2f, 0.6f, 0.5f, units, cards);
        }
    }
}

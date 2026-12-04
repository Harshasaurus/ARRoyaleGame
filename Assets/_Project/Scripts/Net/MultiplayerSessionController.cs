using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Lanefront.Core;
using Lanefront.Sim;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace Lanefront.Net
{
    public enum LobbyState : byte
    {
        Idle = 0,
        Creating = 1,
        WaitingForGuest = 2,
        Joining = 3,
        ReadyToStart = 4,
        InMatch = 5,
        Error = 6,
    }

    /// <summary>
    /// Persistent session coordinator managing NGO host/client setup, Wi-Fi Direct 7-char Room Codes,
    /// optional Unity Relay 6-char sessions (when Cloud Project ID is linked), and synchronized match start.
    /// </summary>
    public sealed class MultiplayerSessionController : MonoBehaviour
    {
        static MultiplayerSessionController s_active;

        readonly LanRoomDiscovery _discovery = new LanRoomDiscovery();

        NetworkManager _networkManager;
        UnityTransport _transport;
        ISession _ugsSession;
        NgoMatchLink _activeLink;

        ulong _guestClientId;
        bool _guestConnected;
        bool _startHandlerRegistered;
        bool _callbacksHooked;

        public LobbyState State { get; private set; } = LobbyState.Idle;
        public string RoomCode { get; private set; } = string.Empty;
        public string LocalIpAddress { get; private set; } = string.Empty;
        public string StatusMessage { get; private set; } = "Host on Wi-Fi / Hotspot or enter a friend's Room Code.";
        public bool IsHost { get; private set; }
        public bool UseArArena { get; private set; }
        public bool IsGuestConnected => _guestConnected;
        public bool UsingRelay { get; private set; }
        public NgoMatchLink ActiveMatchLink => _activeLink;
        public IReadOnlyList<DiscoveredRoomInfo> DiscoveredRooms => _discovery.DiscoveredRooms;
        public bool PendingOpenRoomModal { get; private set; }

        public event Action StateChanged;
        public event Action DiscoveredRoomsChanged;
        public event Action<uint, uint, bool> RemoteMatchStarted;
        public event Action PeerReturnedToLobby;

        /// <summary>Returns existing persistent session controller or spawns one bound cleanly to DontDestroyOnLoad.</summary>
        public static MultiplayerSessionController ResolveOrCreate()
        {
            if (s_active == null)
            {
                s_active = FindFirstObjectByType<MultiplayerSessionController>();
            }

            if (s_active == null)
            {
                var go = new GameObject("MultiplayerSessionController");
                s_active = go.AddComponent<MultiplayerSessionController>();
            }

            return s_active;
        }

        void Awake()
        {
            if (s_active != null && s_active != this)
            {
                Destroy(gameObject);
                return;
            }

            s_active = this;
            _discovery.RoomsChanged += HandleDiscoveredRoomsChanged;
            if (transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        void OnDestroy()
        {
            _discovery.RoomsChanged -= HandleDiscoveredRoomsChanged;
            _discovery.Dispose();
            LeaveSession();
            if (s_active == this)
            {
                s_active = null;
            }
        }

        void Update()
        {
            _discovery.Tick();

            if (State == LobbyState.Joining && _networkManager != null && !_networkManager.IsListening)
            {
                SetError("Could not reach host — check Wi-Fi / Hotspot and Room Code.");
            }
        }

        /// <summary>Starts passive + active Wi-Fi / Hotspot room discovery cleanly.</summary>
        public void StartRoomDiscovery() => _discovery.StartScanning();

        /// <summary>Clears stale rooms and triggers an immediate Wi-Fi / Hotspot LAN broadcast probe.</summary>
        public void RefreshRoomDiscovery() => _discovery.RefreshScan(clearExisting: true);

        /// <summary>Stops Wi-Fi / Hotspot LAN room scanning cleanly.</summary>
        public void StopRoomDiscovery() => _discovery.StopScanning();

        /// <summary>Clears the one-shot flag used to reopen the multiplayer Room modal on MainMenu return.</summary>
        public void ConsumePendingOpenRoomModal() => PendingOpenRoomModal = false;

        /// <summary>Connects directly to an auto-discovered room on Wi-Fi or Mobile Hotspot.</summary>
        public void JoinDiscoveredRoom(DiscoveredRoomInfo room)
        {
            UseArArena = room.UseArArena;
            StartLanClient(room.HostIp, room.Port > 0 ? room.Port : RoomCodeCodec.DefaultLanPort, room.RoomCode);
        }

        /// <summary>Updates host arena mode selection (Flat 3D vs Physical AR Tabletop) cleanly.</summary>
        public void SetUseArArena(bool useAr)
        {
            UseArArena = useAr;
            if (IsHost && !UsingRelay && State == LobbyState.WaitingForGuest)
            {
                _discovery.SetAdvertising(true, RoomCode, RoomCodeCodec.DefaultLanPort, UseArArena);
            }
            StateChanged?.Invoke();
        }

        /// <summary>Hosts a 2-player session via UGS Relay (if Cloud Project linked) or direct Wi-Fi/Hotspot LAN Room Code.</summary>
        public async void HostRoomAsync(bool useArArena, bool preferRelayIfAvailable = true)
        {
            LeaveSession();
            UseArArena = useArArena;
            IsHost = true;
            SetState(LobbyState.Creating, "Starting host session...");

            if (preferRelayIfAvailable && !string.IsNullOrEmpty(Application.cloudProjectId))
            {
                bool relayOk = await TryStartUgsRelayHostAsync();
                if (relayOk)
                {
                    UsingRelay = true;
                    SetState(LobbyState.WaitingForGuest, "Relay room live! Share code with Player 2.");
                    return;
                }
            }

            StartLanHost(RoomCodeCodec.DefaultLanPort);
        }

        /// <summary>Starts a direct Wi-Fi / LAN NGO host immediately on the requested UDP port.</summary>
        public bool StartLanHost(ushort port = RoomCodeCodec.DefaultLanPort, string overrideAdvertiseIp = null)
        {
            LeaveSession();
            EnsureNetworkInfrastructure();
            IsHost = true;
            UsingRelay = false;

            string ip = string.IsNullOrEmpty(overrideAdvertiseIp)
                ? RoomCodeCodec.GetBestLocalLanIpv4()
                : overrideAdvertiseIp;
            LocalIpAddress = ip;
            RoomCode = RoomCodeCodec.EncodeIpv4(ip);

            _transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            if (!_networkManager.StartHost())
            {
                SetError($"Failed to bind UDP port {port}. Close any other room and retry.");
                return false;
            }

            RegisterStartHandler(asHost: true);
            _discovery.SetAdvertising(true, RoomCode, port, UseArArena);
            SetState(LobbyState.WaitingForGuest, $"Room live on Wi-Fi ({ip}) — Waiting for Player 2...");
            return true;
        }

        /// <summary>Joins a hosted room by 7-char Wi-Fi code, raw IPv4[:port], or 6-char UGS Relay code.</summary>
        public async void JoinRoomAsync(string rawCodeOrIp)
        {
            RoomCodeKind kind = RoomCodeCodec.ParseJoinInput(rawCodeOrIp, out string target, out ushort port);
            if (kind == RoomCodeKind.Invalid)
            {
                SetError("Enter a valid 7-char Room Code or Host IP (e.g. 192.168.43.1).");
                return;
            }

            if (kind == RoomCodeKind.RelayCode)
            {
                if (string.IsNullOrEmpty(Application.cloudProjectId))
                {
                    SetError("UGS Cloud Project not linked — enter the 7-char Wi-Fi Room Code or Host IP.");
                    return;
                }

                LeaveSession();
                IsHost = false;
                UsingRelay = true;
                RoomCode = target;
                SetState(LobbyState.Joining, $"Joining Relay room {target}...");
                bool relayJoined = await TryJoinUgsRelayAsync(target);
                if (!relayJoined)
                {
                    SetError($"Could not join Relay room {target}.");
                }
                return;
            }

            StartLanClient(target, port, rawCodeOrIp.Trim().ToUpperInvariant());
        }

        /// <summary>Starts a direct NGO client connecting to the host IP and UDP port.</summary>
        public bool StartLanClient(string hostIpv4, ushort port = RoomCodeCodec.DefaultLanPort, string displayCode = "")
        {
            LeaveSession();
            EnsureNetworkInfrastructure();
            IsHost = false;
            UsingRelay = false;
            LocalIpAddress = hostIpv4;
            RoomCode = string.IsNullOrEmpty(displayCode) ? RoomCodeCodec.EncodeIpv4(hostIpv4) : displayCode;

            _transport.SetConnectionData(hostIpv4, port);
            if (!_networkManager.StartClient())
            {
                SetError($"Could not start client to {hostIpv4}:{port}.");
                return false;
            }

            RegisterStartHandler(asHost: false);
            SetState(LobbyState.Joining, $"Connecting to {hostIpv4}...");
            return true;
        }

        /// <summary>Launches an authoritative Host duel over NGO and signals the connected guest to enter the arena.</summary>
        public bool StartHostedMatch(in MatchRules rules, uint seedA, uint seedB, MatchLaunchOptions launchOptions)
        {
            if (!IsHost || !_guestConnected || _networkManager == null || !_networkManager.IsHost)
            {
                SetError("Wait until Player 2 connects before starting.");
                return false;
            }

            uint hostDeckMask = launchOptions != null && launchOptions.CustomDeckMask != 0u
                ? launchOptions.CustomDeckMask
                : SimConstants.DefaultDeckMask;

            _activeLink?.Dispose();
            _activeLink = new NgoMatchLink(
                _networkManager,
                isHost: true,
                in rules,
                seedA,
                seedB,
                skipCountdown: false,
                remoteClientId: _guestClientId,
                deckMaskA: hostDeckMask,
                localDeckMask: hostDeckMask);

            if (launchOptions != null)
            {
                launchOptions.IsMultiplayer = true;
                launchOptions.IsHost = true;
                launchOptions.LocalPlayerSlot = SimConstants.OwnerA;
                launchOptions.UseArArena = UseArArena;
                launchOptions.RoomCode = RoomCode;
                launchOptions.SeedA = seedA;
                launchOptions.SeedB = seedB;
                launchOptions.SkipCountdown = false;
            }

            if (_networkManager.CustomMessagingManager != null)
            {
                var writer = new FastBufferWriter(16, Allocator.Temp);
                try
                {
                    NetworkPacketCodec.WriteControl(ref writer, NetControlType.StartMatch, seedA, seedB, UseArArena);
                    _networkManager.CustomMessagingManager.SendNamedMessage(
                        NetworkPacketCodec.MsgMatchStart,
                        _guestClientId,
                        writer,
                        NetworkDelivery.ReliableSequenced);
                }
                finally
                {
                    writer.Dispose();
                }
            }

            SetState(LobbyState.InMatch, "Duel started!");
            _discovery.SetAdvertising(false);
            _discovery.StopScanning();
            return true;
        }

        /// <summary>Creates the Client NgoMatchLink upon receiving Host's StartMatch handshake.</summary>
        public NgoMatchLink CreateClientMatchLink(in MatchRules rules, uint seedA, uint seedB, uint clientDeckMask = 0u)
        {
            _discovery.SetAdvertising(false);
            _discovery.StopScanning();
            _activeLink?.Dispose();
            _activeLink = new NgoMatchLink(
                _networkManager,
                isHost: false,
                in rules,
                seedA,
                seedB,
                skipCountdown: false,
                remoteClientId: NetworkManager.ServerClientId,
                deckMaskA: 0u,
                localDeckMask: clientDeckMask);
            SetState(LobbyState.InMatch, "Connected to Host duel!");
            return _activeLink;
        }

        /// <summary>Ends the active match instance and returns the player into the same persistent Room without disbanding NGO.</summary>
        public void ReturnToLobby(bool notifyPeer = true)
        {
            _activeLink?.Dispose();
            _activeLink = null;

            if (notifyPeer && _networkManager != null && _networkManager.IsListening && _networkManager.CustomMessagingManager != null)
            {
                ulong targetId = IsHost ? _guestClientId : NetworkManager.ServerClientId;
                if (!IsHost || (_guestConnected && targetId != 0ul))
                {
                    var writer = new FastBufferWriter(16, Allocator.Temp);
                    try
                    {
                        NetworkPacketCodec.WriteControl(ref writer, NetControlType.ReturnToLobby);
                        _networkManager.CustomMessagingManager.SendNamedMessage(
                            NetworkPacketCodec.MsgMatchStart,
                            targetId,
                            writer,
                            NetworkDelivery.ReliableSequenced);
                    }
                    finally
                    {
                        writer.Dispose();
                    }
                }
            }

            if (IsHost && _networkManager != null && _networkManager.IsHost)
            {
                PendingOpenRoomModal = true;
                if (_guestConnected)
                {
                    _discovery.SetAdvertising(false);
                    SetState(LobbyState.ReadyToStart, $"Back in Room ({RoomCode})! Ready to start next duel.");
                }
                else
                {
                    if (!UsingRelay && !string.IsNullOrEmpty(RoomCode))
                    {
                        _discovery.SetAdvertising(true, RoomCode, RoomCodeCodec.DefaultLanPort, UseArArena);
                    }
                    SetState(LobbyState.WaitingForGuest, $"Room open ({RoomCode}) — Waiting for Player 2...");
                }
                return;
            }

            if (!IsHost && _networkManager != null && _networkManager.IsConnectedClient)
            {
                PendingOpenRoomModal = true;
                SetState(LobbyState.ReadyToStart, $"Back in Room ({RoomCode})! Waiting for Host...");
                return;
            }

            PendingOpenRoomModal = false;
            LeaveSession();
        }

        /// <summary>Leaves any active Relay or LAN session and stops NGO cleanly.</summary>
        public void LeaveSession()
        {
            PendingOpenRoomModal = false;
            _discovery.SetAdvertising(false);
            _activeLink?.Dispose();
            _activeLink = null;

            UnregisterStartHandler();

            if (_ugsSession != null)
            {
                try { _ = _ugsSession.LeaveAsync(); }
                catch { /* Ignore async cleanup failures on teardown */ }
                _ugsSession = null;
            }

            if (_networkManager != null && _networkManager.IsListening)
            {
                _networkManager.Shutdown();
            }

            _guestConnected = false;
            _guestClientId = 0ul;
            RoomCode = string.Empty;
            LocalIpAddress = string.Empty;
            UsingRelay = false;
            SetState(LobbyState.Idle, "Host on Wi-Fi / Hotspot or enter a friend's Room Code.");
        }

        void HandleDiscoveredRoomsChanged() => DiscoveredRoomsChanged?.Invoke();

        void EnsureNetworkInfrastructure()
        {
            if (_networkManager == null)
            {
                _networkManager = GetComponent<NetworkManager>();
                if (_networkManager == null)
                {
                    _networkManager = gameObject.AddComponent<NetworkManager>();
                }
            }

            if (_transport == null)
            {
                _transport = GetComponent<UnityTransport>();
                if (_transport == null)
                {
                    _transport = gameObject.AddComponent<UnityTransport>();
                }
            }

            if (_networkManager.NetworkConfig == null)
            {
                _networkManager.NetworkConfig = new NetworkConfig();
            }

            _networkManager.NetworkConfig.NetworkTransport = _transport;
            _networkManager.NetworkConfig.EnableSceneManagement = false;

            if (!_callbacksHooked)
            {
                _networkManager.OnClientConnectedCallback += HandleClientConnected;
                _networkManager.OnClientDisconnectCallback += HandleClientDisconnected;
                _callbacksHooked = true;
            }
        }

        void RegisterStartHandler(bool asHost)
        {
            if (_startHandlerRegistered || _networkManager == null || _networkManager.CustomMessagingManager == null)
            {
                return;
            }

            _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(NetworkPacketCodec.MsgMatchStart, OnMatchControlMessage);
            _startHandlerRegistered = true;
        }

        void UnregisterStartHandler()
        {
            if (!_startHandlerRegistered || _networkManager == null || _networkManager.CustomMessagingManager == null)
            {
                _startHandlerRegistered = false;
                return;
            }

            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(NetworkPacketCodec.MsgMatchStart);
            _startHandlerRegistered = false;
        }

        void HandleClientConnected(ulong clientId)
        {
            if (IsHost)
            {
                if (clientId == NetworkManager.ServerClientId)
                {
                    return;
                }

                _guestClientId = clientId;
                _guestConnected = true;
                if (State == LobbyState.InMatch && _activeLink != null)
                {
                    _activeLink.SetRemoteClientConnected(clientId);
                }
                else
                {
                    _discovery.SetAdvertising(false);
                    SetState(LobbyState.ReadyToStart, "Player 2 joined! Ready to start duel.");
                }
            }
            else if (clientId == _networkManager.LocalClientId)
            {
                RegisterStartHandler(asHost: false);
                SetState(LobbyState.ReadyToStart, "Connected to Host! Waiting for Host to start...");
            }
        }

        void HandleClientDisconnected(ulong clientId)
        {
            if (IsHost)
            {
                if (clientId == _guestClientId)
                {
                    _guestConnected = false;
                    if (State == LobbyState.InMatch && _activeLink != null)
                    {
                        _activeLink.NotifyRemoteDisconnected();
                    }
                    else if (State == LobbyState.ReadyToStart || State == LobbyState.WaitingForGuest)
                    {
                        if (!UsingRelay && !string.IsNullOrEmpty(RoomCode))
                        {
                            _discovery.SetAdvertising(true, RoomCode, RoomCodeCodec.DefaultLanPort, UseArArena);
                        }
                        SetState(LobbyState.WaitingForGuest, $"Player 2 left. Room still open ({RoomCode})...");
                    }
                }
            }
            else if (clientId == NetworkManager.ServerClientId || clientId == _networkManager.LocalClientId)
            {
                if (State == LobbyState.Joining)
                {
                    SetError("Could not connect to Host.");
                }
                else if (State == LobbyState.ReadyToStart)
                {
                    SetError("Host closed the room.");
                }
            }
        }

        void OnMatchControlMessage(ulong senderClientId, FastBufferReader reader)
        {
            NetworkPacketCodec.ReadControl(ref reader, out NetControlType action, out uint seedA, out uint seedB, out bool useAr);
            if (action == NetControlType.ReturnToLobby)
            {
                PeerReturnedToLobby?.Invoke();
                return;
            }

            if (action != NetControlType.StartMatch || IsHost)
            {
                return;
            }

            UseArArena = useAr;
            PendingOpenRoomModal = false;
            RemoteMatchStarted?.Invoke(seedA, seedB, useAr);
        }

        async Task<bool> TryStartUgsRelayHostAsync()
        {
            try
            {
                await EnsureUgsSignedInAsync();
                EnsureNetworkInfrastructure();
                SessionOptions opts = new SessionOptions { MaxPlayers = 2 }.WithRelayNetwork();
                _ugsSession = await MultiplayerService.Instance.CreateSessionAsync(opts);
                RoomCode = _ugsSession.Code ?? string.Empty;
                RegisterStartHandler(asHost: true);
                return !string.IsNullOrEmpty(RoomCode);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MultiplayerSessionController] UGS Relay unavailable, falling back to Wi-Fi Direct LAN: {ex.Message}");
                return false;
            }
        }

        async Task<bool> TryJoinUgsRelayAsync(string code)
        {
            try
            {
                await EnsureUgsSignedInAsync();
                EnsureNetworkInfrastructure();
                _ugsSession = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
                RegisterStartHandler(asHost: false);
                return _ugsSession != null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MultiplayerSessionController] UGS Relay join failed: {ex.Message}");
                return false;
            }
        }

        static async Task EnsureUgsSignedInAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                await UnityServices.InitializeAsync();
            }

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
        }

        void SetState(LobbyState next, string message)
        {
            State = next;
            StatusMessage = message;
            StateChanged?.Invoke();
        }

        void SetError(string message)
        {
            State = LobbyState.Error;
            StatusMessage = message;
            StateChanged?.Invoke();
        }
    }
}

using System;
using Lanefront.Sim;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Lanefront.Net
{
    public enum RematchFlowState : byte
    {
        None = 0,
        WaitingForOpponent = 1,
        IncomingOffer = 2,
        Declined = 3,
    }

    /// <summary>
    /// Authoritative Host/Client IMatchLink built atop Unity NGO CustomMessagingManager.
    /// Runs 20 Hz SimRunner exclusively on Host while streaming 10 Hz snapshots and reliable events to Client.
    /// </summary>
    public sealed class NgoMatchLink : IMatchLink, IDisposable
    {
        public const float DisconnectGraceSeconds = 10.0f;

        readonly NetworkManager _networkManager;
        readonly bool _isHost;
        readonly SimRunner _hostRunner;
        readonly SnapshotFrame _clientSnapshotScratch = new SnapshotFrame();

        ulong _remoteClientId;
        bool _handlersRegistered;
        bool _disposed;
        bool _opponentConnected;
        float _disconnectGraceRemaining;
        bool _localArenaLocked;
        bool _localArenaViaMarker;
        uint _pendingRematchSeedA;
        uint _pendingRematchSeedB;
        bool _pendingRematchSkipCountdown;
        uint _seedA;
        uint _seedB;
        uint _deckMaskA;
        uint _deckMaskB;
        uint _localDeckMask;

        public byte LocalPlayerSlot { get; }
        public bool CanPauseLocally => false;
        public bool IsHost => _isHost;
        public bool IsOpponentConnected => _opponentConnected;
        public float DisconnectGraceRemaining => _disconnectGraceRemaining;
        public SimRunner HostRunner => _hostRunner;
        public bool RemoteArenaLocked { get; private set; }
        public bool RemoteArenaViaMarker { get; private set; }
        public RematchFlowState RematchState { get; private set; }
        public string RematchStatusDetail { get; private set; } = string.Empty;

        public event Action<MatchEvent> EventReceived;
        public event Action<SnapshotFrame> SnapshotReceived;
        public event Action<PlayerSnapshotState> PlayerStateReceived;
        public event Action<bool, float> OpponentPresenceChanged;
        public event Action<bool, bool> RemoteArenaStatusChanged;
        public event Action<RematchFlowState, string> RematchFlowChanged;
        public event Action MatchRestarted;
        public event Action<byte, byte> EmoteReceived;

        /// <summary>Constructs a networked Host or Client IMatchLink bound to an active NGO NetworkManager.</summary>
        public NgoMatchLink(
            NetworkManager networkManager,
            bool isHost,
            in MatchRules rules,
            uint seedA,
            uint seedB,
            bool skipCountdown = false,
            ulong remoteClientId = 0ul,
            uint deckMaskA = 0u,
            uint localDeckMask = 0u)
        {
            _networkManager = networkManager ?? throw new ArgumentNullException(nameof(networkManager));
            _isHost = isHost;
            LocalPlayerSlot = isHost ? SimConstants.OwnerA : SimConstants.OwnerB;
            _remoteClientId = remoteClientId;
            _opponentConnected = remoteClientId != 0ul || !isHost;
            _seedA = seedA;
            _seedB = seedB;
            _localDeckMask = localDeckMask != 0u ? localDeckMask : SimConstants.DefaultDeckMask;
            _deckMaskA = isHost
                ? (deckMaskA != 0u ? deckMaskA : _localDeckMask)
                : (deckMaskA != 0u ? deckMaskA : SimConstants.DefaultDeckMask);
            _deckMaskB = !isHost ? _localDeckMask : SimConstants.DefaultDeckMask;

            if (_isHost)
            {
                _hostRunner = new SimRunner(in rules, SimConstants.OwnerA);
                _hostRunner.EventEmitted += HandleHostEvent;
                _hostRunner.SnapshotEmitted += HandleHostSnapshot;
                _hostRunner.PlayerStateEmitted += HandleHostPlayerStateA;
                _hostRunner.OpponentPlayerStateEmitted += HandleHostPlayerStateB;
                _hostRunner.StartMatch(seedA, seedB, skipCountdown, opponentSource: null, _deckMaskA, _deckMaskB);
            }

            RegisterMessageHandlers();
        }

        /// <summary>Updates the connected remote client ID on host reconnects and re-syncs initial state.</summary>
        public void SetRemoteClientConnected(ulong clientId)
        {
            if (_opponentConnected && _remoteClientId == clientId)
            {
                return;
            }

            _remoteClientId = clientId;
            _opponentConnected = true;
            _disconnectGraceRemaining = 0f;
            OpponentPresenceChanged?.Invoke(true, 0f);
            RequestInitialSync();
        }

        /// <summary>Marks the remote client disconnected and begins the 10-second reconnect grace timer.</summary>
        public void NotifyRemoteDisconnected()
        {
            if (!_opponentConnected)
            {
                return;
            }

            _opponentConnected = false;

            if (RematchState == RematchFlowState.WaitingForOpponent || RematchState == RematchFlowState.IncomingOffer)
            {
                SetRematchState(RematchFlowState.Declined, "Opponent left the match.");
            }

            if (_isHost && _hostRunner != null && _hostRunner.World.Phase == MatchPhase.Ended)
            {
                return;
            }

            _disconnectGraceRemaining = DisconnectGraceSeconds;
            OpponentPresenceChanged?.Invoke(false, _disconnectGraceRemaining);
        }

        /// <summary>Submits a card command locally on Host or sends PlayCardCommand to Host over NGO.</summary>
        public void Send(in PlayCardCommand cmd)
        {
            if (_isHost)
            {
                PlayCardCommand localCmd = new PlayCardCommand(SimConstants.OwnerA, cmd.SlotIndex, cmd.Lane, cmd.DeployS);
                _hostRunner.EnqueueCommand(in localCmd);
                return;
            }

            if (_networkManager == null || !_networkManager.IsClient || _networkManager.CustomMessagingManager == null)
            {
                return;
            }

            var writer = new FastBufferWriter(16, Allocator.Temp);
            try
            {
                NetworkPacketCodec.WritePlayCard(ref writer, in cmd);
                _networkManager.CustomMessagingManager.SendNamedMessage(
                    NetworkPacketCodec.MsgCommand,
                    NetworkManager.ServerClientId,
                    writer,
                    NetworkDelivery.ReliableSequenced);
            }
            finally
            {
                writer.Dispose();
            }
        }

        /// <summary>Local pause is disabled in competitive multiplayer matches.</summary>
        public void RequestPause(bool pause)
        {
        }

        /// <summary>Forfeits locally on Host or transmits clean forfeit request to Host from Client.</summary>
        public void RequestForfeit()
        {
            if (_isHost)
            {
                _hostRunner.Forfeit(SimConstants.OwnerA, MatchEndReason.Quit);
                return;
            }

            SendControlToHost(NetControlType.Forfeit);
        }

        /// <summary>Sends a rematch invitation to the opponent and waits for Accept/Decline before restarting.</summary>
        public void RequestRematch(uint seedA, uint seedB, bool skipCountdown = false)
        {
            if (!_opponentConnected || _networkManager == null || !_networkManager.IsListening)
            {
                SetRematchState(RematchFlowState.Declined, "Opponent is no longer connected.");
                return;
            }

            _pendingRematchSeedA = seedA != 0u ? seedA : (uint)Environment.TickCount ^ 0x1A2B3C4Du;
            _pendingRematchSeedB = seedB != 0u ? seedB : ((uint)Environment.TickCount * 7919u) ^ 0x9E8D7C6Bu;
            _pendingRematchSkipCountdown = skipCountdown;

            SetRematchState(RematchFlowState.WaitingForOpponent, "Waiting for opponent to accept rematch...");
            SendControlToPeer(NetControlType.RequestRematch, _pendingRematchSeedA, _pendingRematchSeedB, skipCountdown);
        }

        /// <summary>Responds Accept or Decline to an incoming rematch offer from the opponent.</summary>
        public void RespondToRematch(bool accept)
        {
            if (RematchState != RematchFlowState.IncomingOffer)
            {
                return;
            }

            if (!accept)
            {
                SetRematchState(RematchFlowState.None, string.Empty);
                SendControlToPeer(NetControlType.DeclineRematch);
                return;
            }

            if (!_opponentConnected || _networkManager == null || !_networkManager.IsListening)
            {
                SetRematchState(RematchFlowState.Declined, "Opponent disconnected.");
                return;
            }

            if (_isHost)
            {
                ExecuteMutualHostRematch();
            }
            else
            {
                SetRematchState(RematchFlowState.WaitingForOpponent, "Starting rematch...");
                SendControlToPeer(NetControlType.AcceptRematch, _pendingRematchSeedA, _pendingRematchSeedB, _pendingRematchSkipCountdown);
            }
        }

        /// <summary>Clears any rematch declined notification cleanly.</summary>
        public void DismissRematchNotice()
        {
            if (RematchState == RematchFlowState.Declined)
            {
                SetRematchState(RematchFlowState.None, string.Empty);
            }
        }

        /// <summary>Broadcasts a quick battle emote to the peer and triggers local HUD display.</summary>
        public void SendEmote(byte emoteId)
        {
            EmoteReceived?.Invoke(LocalPlayerSlot, emoteId);
            SendControlToPeer(NetControlType.Emote, emoteId, LocalPlayerSlot, false);
        }

        /// <summary>Broadcasts full world and player hand state cleanly after scene attachment.</summary>
        public void RequestInitialSync()
        {
            if (_isHost)
            {
                _hostRunner.BroadcastCurrentState();
                return;
            }

            SendControlToHost(NetControlType.ClientDeckMask, _localDeckMask, 0u, false);
            SendControlToHost(NetControlType.RequestInitialSync);
        }

        /// <summary>Advances authoritative simulation and disconnect grace timer on Host.</summary>
        public void Tick(float deltaTime)
        {
            if (!_isHost || _hostRunner == null)
            {
                return;
            }

            if (!_opponentConnected && _hostRunner.World.Phase != MatchPhase.Ended)
            {
                _disconnectGraceRemaining -= deltaTime;
                OpponentPresenceChanged?.Invoke(false, Mathf.Max(0f, _disconnectGraceRemaining));
                if (_disconnectGraceRemaining <= 0f)
                {
                    _disconnectGraceRemaining = 0f;
                    _hostRunner.Forfeit(SimConstants.OwnerB, MatchEndReason.ForfeitDisconnect);
                }
            }

            _hostRunner.Tick(deltaTime);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            UnregisterMessageHandlers();

            if (_hostRunner != null)
            {
                _hostRunner.EventEmitted -= HandleHostEvent;
                _hostRunner.SnapshotEmitted -= HandleHostSnapshot;
                _hostRunner.PlayerStateEmitted -= HandleHostPlayerStateA;
                _hostRunner.OpponentPlayerStateEmitted -= HandleHostPlayerStateB;
            }
        }

        void RegisterMessageHandlers()
        {
            if (_handlersRegistered || _networkManager == null || _networkManager.CustomMessagingManager == null)
            {
                return;
            }

            CustomMessagingManager msg = _networkManager.CustomMessagingManager;
            if (_isHost)
            {
                msg.RegisterNamedMessageHandler(NetworkPacketCodec.MsgCommand, OnHostCommandReceived);
                msg.RegisterNamedMessageHandler(NetworkPacketCodec.MsgControl, OnHostControlReceived);
                _networkManager.OnClientConnectedCallback += HandleNetworkClientConnected;
            }
            else
            {
                msg.RegisterNamedMessageHandler(NetworkPacketCodec.MsgSnapshot, OnClientSnapshotReceived);
                msg.RegisterNamedMessageHandler(NetworkPacketCodec.MsgPlayerState, OnClientPlayerStateReceived);
                msg.RegisterNamedMessageHandler(NetworkPacketCodec.MsgMatchEvent, OnClientEventReceived);
                msg.RegisterNamedMessageHandler(NetworkPacketCodec.MsgControl, OnClientControlReceived);
            }

            _networkManager.OnClientDisconnectCallback += HandleNetworkClientDisconnected;
            _handlersRegistered = true;
        }

        void UnregisterMessageHandlers()
        {
            if (!_handlersRegistered || _networkManager == null)
            {
                return;
            }

            if (_isHost)
            {
                _networkManager.OnClientConnectedCallback -= HandleNetworkClientConnected;
            }
            _networkManager.OnClientDisconnectCallback -= HandleNetworkClientDisconnected;

            CustomMessagingManager msg = _networkManager.CustomMessagingManager;
            if (msg != null)
            {
                if (_isHost)
                {
                    msg.UnregisterNamedMessageHandler(NetworkPacketCodec.MsgCommand);
                    msg.UnregisterNamedMessageHandler(NetworkPacketCodec.MsgControl);
                }
                else
                {
                    msg.UnregisterNamedMessageHandler(NetworkPacketCodec.MsgSnapshot);
                    msg.UnregisterNamedMessageHandler(NetworkPacketCodec.MsgPlayerState);
                    msg.UnregisterNamedMessageHandler(NetworkPacketCodec.MsgMatchEvent);
                    msg.UnregisterNamedMessageHandler(NetworkPacketCodec.MsgControl);
                }
            }

            _handlersRegistered = false;
        }

        /// <summary>Broadcasts whether the local player's AR arena is anchored (e.g., BattleMat vs table) to the peer.</summary>
        public void NotifyLocalArenaStatus(bool locked, bool viaMarker)
        {
            _localArenaLocked = locked;
            _localArenaViaMarker = viaMarker;

            if (_isHost)
            {
                SendControlToClient(NetControlType.ArenaAnchored, locked ? 1u : 0u, 0u, viaMarker);
            }
            else
            {
                SendControlToHost(NetControlType.ArenaAnchored, locked ? 1u : 0u, 0u, viaMarker);
            }
        }

        void HandleNetworkClientConnected(ulong clientId)
        {
            if (_isHost && clientId != NetworkManager.ServerClientId)
            {
                SetRemoteClientConnected(clientId);
            }
        }

        void HandleNetworkClientDisconnected(ulong clientId)
        {
            if (_isHost && clientId == _remoteClientId)
            {
                NotifyRemoteDisconnected();
            }
        }

        void OnHostCommandReceived(ulong senderClientId, FastBufferReader reader)
        {
            if (!_isHost || _hostRunner == null || senderClientId == NetworkManager.ServerClientId)
            {
                return;
            }

            // Host overrides PlayerSlot strictly to OwnerB so clients cannot spoof OwnerA commands.
            PlayCardCommand cmd = NetworkPacketCodec.ReadPlayCard(ref reader, SimConstants.OwnerB);
            _hostRunner.EnqueueCommand(in cmd);
        }

        void OnHostControlReceived(ulong senderClientId, FastBufferReader reader)
        {
            if (!_isHost || _hostRunner == null || senderClientId == NetworkManager.ServerClientId)
            {
                return;
            }

            NetworkPacketCodec.ReadControl(ref reader, out NetControlType action, out uint seedA, out uint seedB, out bool flag);
            switch (action)
            {
                case NetControlType.Forfeit:
                    _hostRunner.Forfeit(SimConstants.OwnerB, MatchEndReason.Quit);
                    break;
                case NetControlType.RequestRematch:
                    _pendingRematchSeedA = seedA != 0u ? seedA : (uint)Environment.TickCount ^ 0x1A2B3C4Du;
                    _pendingRematchSeedB = seedB != 0u ? seedB : ((uint)Environment.TickCount * 7919u) ^ 0x9E8D7C6Bu;
                    _pendingRematchSkipCountdown = flag;
                    SetRematchState(RematchFlowState.IncomingOffer, "Opponent from previous match wants a rematch!");
                    break;
                case NetControlType.AcceptRematch:
                    if (RematchState == RematchFlowState.WaitingForOpponent)
                    {
                        ExecuteMutualHostRematch();
                    }
                    break;
                case NetControlType.DeclineRematch:
                    SetRematchState(RematchFlowState.Declined, "Opponent declined your rematch request.");
                    break;
                case NetControlType.RequestInitialSync:
                    _remoteClientId = senderClientId;
                    _opponentConnected = true;
                    _disconnectGraceRemaining = 0f;
                    _hostRunner.BroadcastCurrentState();
                    if (_localArenaLocked)
                    {
                        SendControlToClient(NetControlType.ArenaAnchored, 1u, 0u, _localArenaViaMarker);
                    }
                    break;
                case NetControlType.ArenaAnchored:
                    RemoteArenaLocked = seedA != 0u;
                    RemoteArenaViaMarker = flag;
                    RemoteArenaStatusChanged?.Invoke(RemoteArenaLocked, RemoteArenaViaMarker);
                    break;
                case NetControlType.Emote:
                    EmoteReceived?.Invoke(SimConstants.OwnerB, (byte)(seedA & 0xFFu));
                    break;
                case NetControlType.ClientDeckMask:
                    if (seedA != 0u)
                    {
                        _deckMaskB = seedA;
                        if (_hostRunner.World.Tick <= 60)
                        {
                            _hostRunner.World.GetPlayer(SimConstants.OwnerB).Reset(in _hostRunner.World.Rules, _seedB, _deckMaskB);
                            _hostRunner.BroadcastCurrentState();
                        }
                    }
                    break;
            }
        }

        void OnClientControlReceived(ulong senderClientId, FastBufferReader reader)
        {
            if (_isHost)
            {
                return;
            }

            NetworkPacketCodec.ReadControl(ref reader, out NetControlType action, out uint seedA, out uint seedB, out bool flag);
            switch (action)
            {
                case NetControlType.RequestRematch:
                    _pendingRematchSeedA = seedA != 0u ? seedA : (uint)Environment.TickCount ^ 0x1A2B3C4Du;
                    _pendingRematchSeedB = seedB != 0u ? seedB : ((uint)Environment.TickCount * 7919u) ^ 0x9E8D7C6Bu;
                    _pendingRematchSkipCountdown = flag;
                    SetRematchState(RematchFlowState.IncomingOffer, "Opponent from previous match wants a rematch!");
                    break;
                case NetControlType.AcceptRematch:
                    SetRematchState(RematchFlowState.None, string.Empty);
                    MatchRestarted?.Invoke();
                    RequestInitialSync();
                    break;
                case NetControlType.DeclineRematch:
                    SetRematchState(RematchFlowState.Declined, "Opponent declined your rematch request.");
                    break;
                case NetControlType.ArenaAnchored:
                    RemoteArenaLocked = seedA != 0u;
                    RemoteArenaViaMarker = flag;
                    RemoteArenaStatusChanged?.Invoke(RemoteArenaLocked, RemoteArenaViaMarker);
                    break;
                case NetControlType.Emote:
                    EmoteReceived?.Invoke(SimConstants.OwnerB, (byte)(seedA & 0xFFu));
                    break;
                case NetControlType.ClientDeckMask:
                    if (seedA != 0u)
                    {
                        _deckMaskB = seedA;
                        if (_hostRunner.World.Tick <= 60)
                        {
                            _hostRunner.World.GetPlayer(SimConstants.OwnerB).Reset(in _hostRunner.World.Rules, _seedB, _deckMaskB);
                            _hostRunner.BroadcastCurrentState();
                        }
                    }
                    break;
            }
        }

        void OnClientSnapshotReceived(ulong senderClientId, FastBufferReader reader)
        {
            if (_isHost)
            {
                return;
            }

            NetworkPacketCodec.ReadSnapshot(ref reader, _clientSnapshotScratch);
            SnapshotReceived?.Invoke(_clientSnapshotScratch);
        }

        void OnClientPlayerStateReceived(ulong senderClientId, FastBufferReader reader)
        {
            if (_isHost)
            {
                return;
            }

            PlayerSnapshotState ps = NetworkPacketCodec.ReadPlayerState(ref reader);
            if (ps.PlayerSlot == LocalPlayerSlot)
            {
                PlayerStateReceived?.Invoke(ps);
            }
        }

        void OnClientEventReceived(ulong senderClientId, FastBufferReader reader)
        {
            if (_isHost)
            {
                return;
            }

            MatchEvent ev = NetworkPacketCodec.ReadMatchEvent(ref reader);
            EventReceived?.Invoke(ev);
        }

        void HandleHostEvent(MatchEvent ev)
        {
            EventReceived?.Invoke(ev);
            if (!CanSendToRemoteClient())
            {
                return;
            }

            var writer = new FastBufferWriter(32, Allocator.Temp);
            try
            {
                NetworkPacketCodec.WriteMatchEvent(ref writer, in ev);
                _networkManager.CustomMessagingManager.SendNamedMessage(
                    NetworkPacketCodec.MsgMatchEvent,
                    _remoteClientId,
                    writer,
                    NetworkDelivery.ReliableSequenced);
            }
            finally
            {
                writer.Dispose();
            }
        }

        void HandleHostSnapshot(SnapshotFrame frame)
        {
            SnapshotReceived?.Invoke(frame);
            if (!CanSendToRemoteClient())
            {
                return;
            }

            int capacity = 64 + Mathf.Max(0, frame.Count) * 12;
            var writer = new FastBufferWriter(capacity, Allocator.Temp);
            try
            {
                NetworkPacketCodec.WriteSnapshot(ref writer, frame);
                _networkManager.CustomMessagingManager.SendNamedMessage(
                    NetworkPacketCodec.MsgSnapshot,
                    _remoteClientId,
                    writer,
                    NetworkDelivery.ReliableSequenced);
            }
            finally
            {
                writer.Dispose();
            }
        }

        void HandleHostPlayerStateA(PlayerSnapshotState ps)
        {
            PlayerStateReceived?.Invoke(ps);
        }

        void HandleHostPlayerStateB(PlayerSnapshotState ps)
        {
            if (!CanSendToRemoteClient())
            {
                return;
            }

            var writer = new FastBufferWriter(24, Allocator.Temp);
            try
            {
                NetworkPacketCodec.WritePlayerState(ref writer, in ps);
                _networkManager.CustomMessagingManager.SendNamedMessage(
                    NetworkPacketCodec.MsgPlayerState,
                    _remoteClientId,
                    writer,
                    NetworkDelivery.ReliableSequenced);
            }
            finally
            {
                writer.Dispose();
            }
        }

        void ExecuteMutualHostRematch()
        {
            uint sa = _pendingRematchSeedA != 0u ? _pendingRematchSeedA : (uint)Environment.TickCount ^ 0x1A2B3C4Du;
            uint sb = _pendingRematchSeedB != 0u ? _pendingRematchSeedB : ((uint)Environment.TickCount * 7919u) ^ 0x9E8D7C6Bu;
            _seedA = sa;
            _seedB = sb;
            _disconnectGraceRemaining = 0f;

            SetRematchState(RematchFlowState.None, string.Empty);
            MatchRestarted?.Invoke();
            SendControlToClient(NetControlType.AcceptRematch, sa, sb, _pendingRematchSkipCountdown);
            _hostRunner.StartMatch(sa, sb, _pendingRematchSkipCountdown, opponentSource: null, _deckMaskA, _deckMaskB);
        }

        void SetRematchState(RematchFlowState next, string detail)
        {
            RematchState = next;
            RematchStatusDetail = detail ?? string.Empty;
            RematchFlowChanged?.Invoke(next, RematchStatusDetail);
        }

        void SendControlToPeer(NetControlType action, uint seedA = 0u, uint seedB = 0u, bool flag = false)
        {
            if (_isHost)
            {
                SendControlToClient(action, seedA, seedB, flag);
            }
            else
            {
                SendControlToHost(action, seedA, seedB, flag);
            }
        }

        void SendControlToClient(NetControlType action, uint seedA = 0u, uint seedB = 0u, bool flag = false)
        {
            if (!CanSendToRemoteClient())
            {
                return;
            }

            var writer = new FastBufferWriter(16, Allocator.Temp);
            try
            {
                NetworkPacketCodec.WriteControl(ref writer, action, seedA, seedB, flag);
                _networkManager.CustomMessagingManager.SendNamedMessage(
                    NetworkPacketCodec.MsgControl,
                    _remoteClientId,
                    writer,
                    NetworkDelivery.ReliableSequenced);
            }
            finally
            {
                writer.Dispose();
            }
        }

        void SendControlToHost(NetControlType action, uint seedA = 0u, uint seedB = 0u, bool flag = false)
        {
            if (_networkManager == null || !_networkManager.IsClient || _networkManager.CustomMessagingManager == null)
            {
                return;
            }

            var writer = new FastBufferWriter(16, Allocator.Temp);
            try
            {
                NetworkPacketCodec.WriteControl(ref writer, action, seedA, seedB, flag);
                _networkManager.CustomMessagingManager.SendNamedMessage(
                    NetworkPacketCodec.MsgControl,
                    NetworkManager.ServerClientId,
                    writer,
                    NetworkDelivery.ReliableSequenced);
            }
            finally
            {
                writer.Dispose();
            }
        }

        bool CanSendToRemoteClient()
        {
            return _opponentConnected &&
                   _networkManager != null &&
                   _networkManager.IsListening &&
                   _networkManager.CustomMessagingManager != null &&
                   _remoteClientId != NetworkManager.ServerClientId;
        }
    }
}

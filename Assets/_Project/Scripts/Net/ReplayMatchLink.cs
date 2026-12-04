using System;
using System.Collections.Generic;
using Lanefront.Sim;

namespace Lanefront.Net
{
    /// <summary>Deterministic IMatchLink feeding pre-recorded ReplayCommandEntries into SimRunner.</summary>
    public sealed class ReplayMatchLink : IMatchLink
    {
        public readonly SimRunner Runner;

        readonly IReadOnlyList<ReplayCommandEntry> _commands;
        int _cursor;

        public byte LocalPlayerSlot { get; }
        public bool CanPauseLocally => true;

        public event Action<MatchEvent> EventReceived;
        public event Action<SnapshotFrame> SnapshotReceived;
        public event Action<PlayerSnapshotState> PlayerStateReceived;

        /// <summary>Creates a deterministic replay link for debugging or verification scenes.</summary>
        readonly uint _deckMaskA;
        readonly uint _deckMaskB;

        public ReplayMatchLink(
            in MatchRules rules,
            IReadOnlyList<ReplayCommandEntry> commands,
            uint seedA,
            uint seedB,
            byte localPlayerSlot = SimConstants.OwnerA,
            bool skipCountdown = true,
            uint deckMaskA = 0u,
            uint deckMaskB = 0u)
        {
            _commands = commands;
            _deckMaskA = deckMaskA;
            _deckMaskB = deckMaskB;
            LocalPlayerSlot = localPlayerSlot;
            Runner = new SimRunner(in rules, localPlayerSlot);
            Runner.EventEmitted += ev => EventReceived?.Invoke(ev);
            Runner.SnapshotEmitted += snap => SnapshotReceived?.Invoke(snap);
            Runner.PlayerStateEmitted += ps => PlayerStateReceived?.Invoke(ps);
            Runner.StartMatch(seedA, seedB, skipCountdown, opponentSource: null, deckMaskA, deckMaskB);
        }

        /// <summary>Manual commands are ignored during replay playback.</summary>
        public void Send(in PlayCardCommand cmd)
        {
        }

        public void RequestPause(bool pause) => Runner.SetPaused(pause, PauseReason.TrackingLost);
        public void RequestForfeit() => Runner.Forfeit(LocalPlayerSlot, MatchEndReason.Quit);

        public void RequestRematch(uint seedA, uint seedB, bool skipCountdown = false)
        {
            _cursor = 0;
            Runner.StartMatch(seedA, seedB, skipCountdown, opponentSource: null, _deckMaskA, _deckMaskB);
        }

        /// <summary>Re-emits initial world snapshot and player hand state cleanly after attachment.</summary>
        public void RequestInitialSync() => Runner.BroadcastCurrentState();

        /// <summary>Feeds any recorded commands due at or before World.Tick, then steps SimRunner.</summary>
        public void Tick(float deltaTime)
        {
            if (_commands != null)
            {
                while (_cursor < _commands.Count && _commands[_cursor].Tick <= Runner.World.Tick)
                {
                    Runner.EnqueueCommand(_commands[_cursor].Command);
                    _cursor++;
                }
            }

            Runner.Tick(deltaTime);
        }
    }
}

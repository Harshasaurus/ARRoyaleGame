using System;
using Lanefront.Sim;
using Lanefront.Sim.Ai;

namespace Lanefront.Net
{
    /// <summary>In-process IMatchLink running authoritative simulation and local AI without networking.</summary>
    public sealed class LocalMatchLink : IMatchLink
    {
        public readonly SimRunner Runner;

        AiDifficulty _difficulty;
        AiPlayer _aiOpponent;
        readonly uint _customDeckMaskA;

        public byte LocalPlayerSlot => SimConstants.OwnerA;
        public bool CanPauseLocally => true;

        public event Action<MatchEvent> EventReceived;
        public event Action<SnapshotFrame> SnapshotReceived;
        public event Action<PlayerSnapshotState> PlayerStateReceived;

        /// <summary>Creates an in-process match link against AI of the requested difficulty and optional custom 8-card deck.</summary>
        public LocalMatchLink(in MatchRules rules, AiDifficulty difficulty, uint seedA, uint seedB, bool skipCountdown = false, uint customDeckMaskA = 0u)
        {
            _difficulty = difficulty;
            _customDeckMaskA = customDeckMaskA;
            Runner = new SimRunner(in rules, LocalPlayerSlot);
            Runner.EventEmitted += HandleEvent;
            Runner.SnapshotEmitted += HandleSnapshot;
            Runner.PlayerStateEmitted += HandlePlayerState;

            _aiOpponent = new AiPlayer(SimConstants.OwnerB, difficulty, rules.TickRateHz, rules.LaneCount);
            Runner.StartMatch(seedA, seedB, skipCountdown, _aiOpponent, customDeckMaskA, 0u);
        }

        /// <summary>Submits a human play-card command cleanly for Player A.</summary>
        public void Send(in PlayCardCommand cmd)
        {
            PlayCardCommand localCmd = new PlayCardCommand(LocalPlayerSlot, cmd.SlotIndex, cmd.Lane, cmd.DeployS);
            Runner.EnqueueCommand(in localCmd);
        }

        /// <summary>Pauses or resumes the single-player AI match immediately.</summary>
        public void RequestPause(bool pause)
        {
            Runner.SetPaused(pause, PauseReason.TrackingLost);
        }

        /// <summary>Ends the current AI match via player quit forfeit.</summary>
        public void RequestForfeit()
        {
            Runner.Forfeit(LocalPlayerSlot, MatchEndReason.Quit);
        }

        /// <summary>Restarts a fresh AI match with updated deck seeds.</summary>
        public void RequestRematch(uint seedA, uint seedB, bool skipCountdown = false)
        {
            _aiOpponent.Reset();
            Runner.StartMatch(seedA, seedB, skipCountdown, _aiOpponent, _customDeckMaskA, 0u);
        }

        /// <summary>Re-emits initial world snapshot and player hand state cleanly after attachment.</summary>
        public void RequestInitialSync() => Runner.BroadcastCurrentState();

        /// <summary>Advances the simulation loop cleanly for the current frame deltaTime.</summary>
        public void Tick(float deltaTime)
        {
            Runner.Tick(deltaTime);
        }

        /// <summary>Changes AI difficulty for subsequent rematches.</summary>
        public void SetDifficulty(AiDifficulty difficulty)
        {
            _difficulty = difficulty;
            _aiOpponent = new AiPlayer(
                SimConstants.OwnerB,
                _difficulty,
                Runner.World.Rules.TickRateHz,
                Runner.World.Rules.LaneCount);
        }

        void HandleEvent(MatchEvent ev) => EventReceived?.Invoke(ev);
        void HandleSnapshot(SnapshotFrame snap) => SnapshotReceived?.Invoke(snap);
        void HandlePlayerState(PlayerSnapshotState ps) => PlayerStateReceived?.Invoke(ps);
    }
}

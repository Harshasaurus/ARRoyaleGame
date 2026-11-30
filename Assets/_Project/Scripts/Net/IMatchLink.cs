using System;
using Lanefront.Sim;

namespace Lanefront.Net
{
    /// <summary>Unified match transport contract shared across offline AI, Replay, and Networked play.</summary>
    public interface IMatchLink
    {
        byte LocalPlayerSlot { get; }
        bool CanPauseLocally { get; }

        /// <summary>Submits a card play command for the local player.</summary>
        void Send(in PlayCardCommand cmd);

        /// <summary>Requests match pause or resume where permitted (single-player AI mode).</summary>
        void RequestPause(bool pause);

        /// <summary>Requests clean forfeit / match exit.</summary>
        void RequestForfeit();

        /// <summary>Restarts a fresh match over the current link.</summary>
        void RequestRematch(uint seedA, uint seedB, bool skipCountdown = false);

        /// <summary>Re-emits current initial world and player state to newly attached subscribers.</summary>
        void RequestInitialSync();

        /// <summary>Steps local simulation or drains transport updates once per frame.</summary>
        void Tick(float deltaTime);

        event Action<MatchEvent> EventReceived;
        event Action<SnapshotFrame> SnapshotReceived;
        event Action<PlayerSnapshotState> PlayerStateReceived;
    }
}

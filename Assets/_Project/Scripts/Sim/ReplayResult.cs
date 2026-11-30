namespace Lanefront.Sim
{
    /// <summary>Deterministic outcome and state hash summary returned by ReplayRunner.</summary>
    public readonly struct ReplayResult
    {
        public readonly MatchPhase FinalPhase;
        public readonly byte WinnerSlot;
        public readonly MatchEndReason EndReason;
        public readonly int FinalTick;
        public readonly float FinalBaseHpA;
        public readonly float FinalBaseHpB;
        public readonly ulong StateHash;

        /// <summary>Constructs an immutable summary of a completed or bounded replay run.</summary>
        public ReplayResult(
            MatchPhase finalPhase,
            byte winnerSlot,
            MatchEndReason endReason,
            int finalTick,
            float finalBaseHpA,
            float finalBaseHpB,
            ulong stateHash)
        {
            FinalPhase = finalPhase;
            WinnerSlot = winnerSlot;
            EndReason = endReason;
            FinalTick = finalTick;
            FinalBaseHpA = finalBaseHpA;
            FinalBaseHpB = finalBaseHpB;
            StateHash = stateHash;
        }
    }
}

namespace Lanefront.Sim.Ai
{
    /// <summary>Aggregated balance telemetry for one card across seeded AI-vs-AI lead-card matches.</summary>
    public readonly struct CardBalanceResult
    {
        public readonly byte CardId;
        public readonly byte Cost;
        public readonly float EfficiencyIndex;
        public readonly int MatchesPlayed;
        public readonly int Wins;
        public readonly int Losses;
        public readonly int Draws;
        public readonly float WinRate;

        /// <summary>Constructs one card's balance report row.</summary>
        public CardBalanceResult(
            byte cardId,
            byte cost,
            float efficiencyIndex,
            int matchesPlayed,
            int wins,
            int losses,
            int draws,
            float winRate)
        {
            CardId = cardId;
            Cost = cost;
            EfficiencyIndex = efficiencyIndex;
            MatchesPlayed = matchesPlayed;
            Wins = wins;
            Losses = losses;
            Draws = draws;
            WinRate = winRate;
        }
    }
}

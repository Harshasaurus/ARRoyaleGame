namespace Lanefront.Sim
{
    /// <summary>Simulation event categories consumed by presentation, audio, networking, and tests.</summary>
    public enum MatchEventType : byte
    {
        None = 0,
        CardPlayed = 1,
        CommandRejected = 2,
        UnitSpawned = 3,
        UnitAttacked = 4,
        UnitHealed = 5,
        Damaged = 6,
        UnitDied = 7,
        PhaseChanged = 8,
        SurgeStarted = 9,
        MatchEnded = 10,
        SpellCast = 11,
        KingWokeUp = 12
    }
}

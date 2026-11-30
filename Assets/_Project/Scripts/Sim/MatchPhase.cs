namespace Lanefront.Sim
{
    /// <summary>High-level phase of a match state machine.</summary>
    public enum MatchPhase : byte
    {
        Lobby = 0,
        Scanning = 1,
        Syncing = 2,
        Countdown = 3,
        Regulation = 4,
        SuddenDeath = 5,
        Ended = 6,
        Paused = 7,
    }
}

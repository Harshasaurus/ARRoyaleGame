namespace Lanefront.Presentation
{
    /// <summary>UI-facing match phase mirror keeping Lanefront.UI independent of Lanefront.Sim.</summary>
    public enum PresentationPhase : byte
    {
        Lobby = 0,
        Scanning = 1,
        Syncing = 2,
        Countdown = 3,
        Regulation = 4,
        SuddenDeath = 5,
        Ended = 6,
        Paused = 7
    }
}

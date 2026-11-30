namespace Lanefront.Sim
{
    /// <summary>Reason a match transitioned to Ended.</summary>
    public enum MatchEndReason : byte
    {
        None = 0,
        BaseDestroyed = 1,
        TimeExpired = 2,
        SuddenDeathDamage = 3,
        SuddenDeathTimeoutDraw = 4,
        ForfeitDisconnect = 5,
        ForfeitTracking = 6,
        HostLeft = 7,
        Quit = 8,
    }
}

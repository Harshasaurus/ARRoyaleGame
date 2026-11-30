namespace Lanefront.Sim
{
    /// <summary>Reason a match entered the Paused phase.</summary>
    public enum PauseReason : byte
    {
        None = 0,
        TrackingLost = 1,
        PlayerDisconnected = 2,
    }
}

namespace Lanefront.AR
{
    /// <summary>Lifecycle state of shared marker origin detection and anchoring.</summary>
    public enum OriginState : byte
    {
        Searching = 0,
        Candidate = 1,
        Locked = 2,
        Lost = 3,
    }
}

namespace Lanefront.Presentation
{
    /// <summary>UI-facing command rejection reason mirror for shake and toast feedback.</summary>
    public enum PresentationRejectReason : byte
    {
        None = 0,
        NotEnoughEnergy = 1,
        InvalidLane = 2,
        OutsideDeployZone = 3,
        LaneCrowded = 4,
        UnitCap = 5,
        WrongPhase = 6,
        RateLimited = 7,
        InvalidSlot = 8
    }
}

namespace Lanefront.Sim
{
    /// <summary>Canonical rejection codes returned when validating PlayCard commands.</summary>
    public enum CommandRejectReason : byte
    {
        None = 0,
        NotEnoughEnergy = 1,
        InvalidLane = 2,
        OutsideDeployZone = 3,
        LaneCrowded = 4,
        UnitCap = 5,
        WrongPhase = 6,
        RateLimited = 7,
        InvalidSlot = 8,
    }
}

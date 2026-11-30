namespace Lanefront.Sim
{
    /// <summary>Simulation lifecycle state for an active unit.</summary>
    public enum UnitState : byte
    {
        Deploying = 0,
        Moving = 1,
        Attacking = 2,
    }
}

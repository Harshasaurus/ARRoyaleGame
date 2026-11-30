namespace Lanefront.Sim
{
    /// <summary>Contract for each ordered deterministic simulation system inside SimWorld.</summary>
    public interface ISimSystem
    {
        /// <summary>Advances this system by one fixed tick.</summary>
        void Execute(SimWorld world, IEventSink events);
    }
}

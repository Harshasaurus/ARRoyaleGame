namespace Lanefront.Sim
{
    /// <summary>Receiver for allocation-free simulation events during a tick.</summary>
    public interface IEventSink
    {
        /// <summary>Handles one emitted simulation event.</summary>
        void OnEvent(in MatchEvent ev);
    }
}

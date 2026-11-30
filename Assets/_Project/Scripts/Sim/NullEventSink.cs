namespace Lanefront.Sim
{
    /// <summary>No-op event sink used when only world state or hashes are needed.</summary>
    public sealed class NullEventSink : IEventSink
    {
        public static readonly NullEventSink Instance = new NullEventSink();

        NullEventSink()
        {
        }

        /// <summary>Discards the emitted event with zero work or allocations.</summary>
        public void OnEvent(in MatchEvent ev)
        {
        }
    }
}

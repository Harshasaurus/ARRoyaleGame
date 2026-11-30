using System.Collections.Generic;

namespace Lanefront.Sim
{
    /// <summary>Reusable preallocated list sink for tests, replays, and UI dispatching.</summary>
    public sealed class BufferedEventSink : IEventSink
    {
        public readonly List<MatchEvent> Events;

        /// <summary>Creates a buffered sink with initial capacity.</summary>
        public BufferedEventSink(int capacity = 64)
        {
            Events = new List<MatchEvent>(capacity);
        }

        /// <summary>Clears buffered events without shrinking capacity.</summary>
        public void Clear()
        {
            Events.Clear();
        }

        /// <summary>Appends the emitted event into the reusable buffer.</summary>
        public void OnEvent(in MatchEvent ev)
        {
            Events.Add(ev);
        }
    }
}

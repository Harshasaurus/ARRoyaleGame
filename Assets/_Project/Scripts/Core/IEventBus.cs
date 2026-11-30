using System;

namespace Lanefront.Core
{
    /// <summary>Typed publish/subscribe bus contract with zero allocation per publish.</summary>
    public interface IEventBus
    {
        /// <summary>Registers a listener for events of type T.</summary>
        void Subscribe<T>(Action<T> handler);

        /// <summary>Removes a previously registered listener for events of type T.</summary>
        void Unsubscribe<T>(Action<T> handler);

        /// <summary>Dispatches an event value to all current subscribers.</summary>
        void Publish<T>(T evt);
    }
}

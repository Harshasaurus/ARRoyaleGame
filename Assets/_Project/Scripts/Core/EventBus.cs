using System;
using System.Collections.Generic;

namespace Lanefront.Core
{
    // ASSUMPTION: Publish iterates by index over cached List<Action<T>> per event type for 0 B steady-state allocation.
    /// <summary>Allocation-free typed in-process event bus.</summary>
    public sealed class EventBus : IEventBus
    {
        readonly Dictionary<Type, object> _channels = new Dictionary<Type, object>(16);

        /// <summary>Subscribes a handler to event type T.</summary>
        public void Subscribe<T>(Action<T> handler)
        {
            if (handler == null)
            {
                return;
            }

            List<Action<T>> list = GetOrCreateChannel<T>();
            if (!list.Contains(handler))
            {
                list.Add(handler);
            }
        }

        /// <summary>Unsubscribes a handler from event type T.</summary>
        public void Unsubscribe<T>(Action<T> handler)
        {
            if (handler == null)
            {
                return;
            }

            if (_channels.TryGetValue(typeof(T), out object raw))
            {
                List<Action<T>> list = (List<Action<T>>)raw;
                list.Remove(handler);
            }
        }

        /// <summary>Publishes event value to all listeners without allocating.</summary>
        public void Publish<T>(T evt)
        {
            if (!_channels.TryGetValue(typeof(T), out object raw))
            {
                return;
            }

            List<Action<T>> list = (List<Action<T>>)raw;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (i < list.Count)
                {
                    list[i]?.Invoke(evt);
                }
            }
        }

        List<Action<T>> GetOrCreateChannel<T>()
        {
            Type key = typeof(T);
            if (_channels.TryGetValue(key, out object raw))
            {
                return (List<Action<T>>)raw;
            }

            List<Action<T>> created = new List<Action<T>>(8);
            _channels[key] = created;
            return created;
        }
    }
}

using System;
using System.Collections.Generic;

namespace Lanefront.Core
{
    /// <summary>Explicit per-app service container replacing static singletons.</summary>
    public sealed class ServiceRegistry
    {
        readonly Dictionary<Type, object> _services = new Dictionary<Type, object>(16);

        /// <summary>Registers or replaces a service instance by contract type T.</summary>
        public void Register<T>(T service) where T : class
        {
            _services[typeof(T)] = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <summary>Attempts to resolve a registered service of type T.</summary>
        public bool TryGet<T>(out T service) where T : class
        {
            if (_services.TryGetValue(typeof(T), out object raw) && raw is T typed)
            {
                service = typed;
                return true;
            }

            service = null;
            return false;
        }

        /// <summary>Resolves a registered service of type T or throws if missing.</summary>
        public T Get<T>() where T : class
        {
            if (TryGet(out T service))
            {
                return service;
            }

            throw new InvalidOperationException($"Service '{typeof(T).Name}' is not registered in ServiceRegistry.");
        }
    }
}

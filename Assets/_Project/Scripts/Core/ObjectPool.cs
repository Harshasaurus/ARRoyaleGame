using System;
using System.Collections.Generic;

namespace Lanefront.Core
{
    /// <summary>Zero-allocation steady-state object pool backed by a preallocated stack.</summary>
    public sealed class ObjectPool<T> where T : class
    {
        readonly Stack<T> _pool;
        readonly Func<T> _factory;
        readonly Action<T> _onRent;
        readonly Action<T> _onReturn;

        /// <summary>Constructs an object pool with optional rent/return callbacks and initial prewarm count.</summary>
        public ObjectPool(Func<T> factory, int initialCapacity = 32, Action<T> onRent = null, Action<T> onReturn = null)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _onRent = onRent;
            _onReturn = onReturn;
            _pool = new Stack<T>(initialCapacity);
        }

        /// <summary>Pre-instantiates count objects into the free stack ahead of gameplay.</summary>
        public void Prewarm(int count)
        {
            for (int i = 0; i < count; i++)
            {
                T item = _factory();
                _onReturn?.Invoke(item);
                _pool.Push(item);
            }
        }

        /// <summary>Rents an instance from the pool or creates one if empty.</summary>
        public T Rent()
        {
            T item = _pool.Count > 0 ? _pool.Pop() : _factory();
            _onRent?.Invoke(item);
            return item;
        }

        /// <summary>Returns an instance to the pool for reuse.</summary>
        public void Return(T item)
        {
            if (item == null)
            {
                return;
            }

            _onReturn?.Invoke(item);
            _pool.Push(item);
        }

        /// <summary>Number of idle objects currently available in the pool.</summary>
        public int AvailableCount => _pool.Count;
    }
}

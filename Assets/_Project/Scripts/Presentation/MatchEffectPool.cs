using System.Collections.Generic;
using Lanefront.Core;
using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Zero-allocation pool manager for 3D tabletop combat, spawn, heal, and victory VFX bursts.</summary>
    public sealed class MatchEffectPool
    {
        readonly ObjectPool<EffectBurstView> _pool;
        readonly List<EffectBurstView> _active = new List<EffectBurstView>(48);

        public int ActiveCount => _active.Count;
        public int TotalSpawnedCount { get; private set; }

        /// <summary>Pre-allocates pooled burst templates cleanly under poolRoot.</summary>
        public MatchEffectPool(Transform poolRoot, int initialCapacity = 48)
        {
            _pool = new ObjectPool<EffectBurstView>(
                () => EffectBurstView.CreatePoolTemplate(poolRoot),
                initialCapacity: initialCapacity,
                onReturn: v => v.gameObject.SetActive(false));
            _pool.Prewarm(initialCapacity);
        }

        /// <summary>Spawns a pooled VFX burst at worldPos without runtime heap allocations.</summary>
        public void Spawn(EffectBurstKind kind, Vector3 worldPos, Color color, float renderScale, float radiusSim = 1.0f)
        {
            EffectBurstView fx = _pool.Rent();
            fx.Trigger(kind, worldPos, color, renderScale, radiusSim);
            _active.Add(fx);
            TotalSpawnedCount++;
        }

        /// <summary>Steps all active bursts and returns finished bursts cleanly to the pool.</summary>
        public void Step(float deltaTime)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                EffectBurstView fx = _active[i];
                fx.StepVisual(deltaTime);
                if (fx.IsFinished)
                {
                    _pool.Return(fx);
                    _active.RemoveAt(i);
                }
            }
        }

        /// <summary>Returns every active burst cleanly on match reset/rematch.</summary>
        public void ResetAll()
        {
            for (int i = 0; i < _active.Count; i++)
            {
                _pool.Return(_active[i]);
            }
            _active.Clear();
        }
    }
}

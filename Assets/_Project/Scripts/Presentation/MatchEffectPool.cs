using System.Collections.Generic;
using Lanefront.Core;
using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Zero-allocation pool manager for 3D tabletop combat, spawn, heal, and victory VFX bursts.</summary>
    public sealed class MatchEffectPool
    {
        const int KindCount = 7;

        readonly ObjectPool<EffectBurstView>[] _pools = new ObjectPool<EffectBurstView>[KindCount];
        readonly List<EffectBurstView> _active = new List<EffectBurstView>(48);

        public int ActiveCount => _active.Count;
        public int TotalSpawnedCount { get; private set; }

        /// <summary>Pre-allocates per-archetype pooled CFXR burst templates cleanly under poolRoot.</summary>
        public MatchEffectPool(Transform poolRoot, int initialCapacity = 48)
        {
            for (int k = 0; k < KindCount; k++)
            {
                EffectBurstKind kind = (EffectBurstKind)k;
                int cap = kind == EffectBurstKind.HitSpark
                    ? Mathf.Max(6, initialCapacity / 2)
                    : Mathf.Max(3, initialCapacity / 6);
                _pools[k] = new ObjectPool<EffectBurstView>(
                    () => EffectBurstView.CreatePoolTemplate(poolRoot, kind),
                    initialCapacity: cap,
                    onReturn: v =>
                    {
                        v.StopAndClear();
                        v.gameObject.SetActive(false);
                    });
                _pools[k].Prewarm(cap);
            }
        }

        /// <summary>Spawns a pooled VFX burst at worldPos without runtime heap allocations.</summary>
        public void Spawn(EffectBurstKind kind, Vector3 worldPos, Color color, float renderScale, float radiusSim = 1.0f)
        {
            int idx = Mathf.Clamp((int)kind, 0, KindCount - 1);
            EffectBurstView fx = _pools[idx].Rent();
            fx.Trigger(kind, worldPos, color, renderScale, radiusSim);
            _active.Add(fx);
            TotalSpawnedCount++;
        }

        /// <summary>Steps all active bursts and returns finished bursts cleanly to their typed pool.</summary>
        public void Step(float deltaTime)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                EffectBurstView fx = _active[i];
                fx.StepVisual(deltaTime);
                if (fx.IsFinished)
                {
                    _pools[(int)fx.Kind].Return(fx);
                    _active.RemoveAt(i);
                }
            }
        }

        /// <summary>Returns every active burst cleanly on match reset/rematch.</summary>
        public void ResetAll()
        {
            for (int i = 0; i < _active.Count; i++)
            {
                EffectBurstView fx = _active[i];
                _pools[(int)fx.Kind].Return(fx);
            }
            _active.Clear();
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>
    /// Zero-GC Arena-scaled VFX pool spawning all world effects under the Arena Root so Flat 3D and AR Tabletop
    /// scale identically across [0.020, 0.15] render scales.
    /// </summary>
    public sealed class ToyVfxPool
    {
        const int EventTypeCount = 12;
        const float MinActiveCheckSeconds = 0.10f;
        const float SpellCircleFadeInSeconds = 0.28f;
        const float SpellCircleFadeOutSeconds = 0.45f;

        sealed class PooledInstance
        {
            public VfxEventType EventType;
            public GameObject Root;
            public Transform Transform;
            public ParticleSystem[] ParticleSystems;
            public Quaternion DefaultLocalRotation;
            public float BaseScale;
            public float Elapsed;
            public float MaxLifetime;
            public bool IsLoop;
            public bool SmoothScaleLifecycle;
            public bool StoppingParticles;
            public bool Active;
        }

        readonly ToyVfxCatalog _catalog;
        readonly Transform _arenaRoot;
        readonly Stack<PooledInstance>[] _pools = new Stack<PooledInstance>[EventTypeCount];
        readonly List<PooledInstance> _active = new List<PooledInstance>(64);
        readonly Dictionary<GameObject, PooledInstance> _byRoot = new Dictionary<GameObject, PooledInstance>(64);

        public ToyVfxCatalog Catalog => _catalog;
        public Transform ArenaRoot => _arenaRoot;
        public int ActiveCount => _active.Count;
        public int TotalSpawnedCount { get; private set; }

        /// <summary>Constructs and prewarms per-event pools parented under arenaRoot.</summary>
        public ToyVfxPool(ToyVfxCatalog catalog, Transform arenaRoot)
        {
            _catalog = catalog;
            _arenaRoot = arenaRoot;

            for (int i = 0; i < EventTypeCount; i++)
            {
                _pools[i] = new Stack<PooledInstance>(8);
            }

            if (_catalog != null)
            {
                IReadOnlyList<VfxEntry> entries = _catalog.Entries;
                for (int i = 0; i < entries.Count; i++)
                {
                    VfxEntry entry = entries[i];
                    if (entry.Prefab == null)
                    {
                        continue;
                    }

                    int idx = (int)entry.EventType;
                    if (idx < 0 || idx >= EventTypeCount)
                    {
                        continue;
                    }

                    int prewarm = Mathf.Max(1, entry.PrewarmCount);
                    for (int k = 0; k < prewarm; k++)
                    {
                        PooledInstance inst = CreateInstance(in entry);
                        if (inst != null)
                        {
                            _pools[idx].Push(inst);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Spawns a one-shot pooled VFX converted into Arena Root local space with catalog ScaleMultiplier and YOffset.
        /// Returns the spawned GameObject (or null if unmapped).
        /// </summary>
        public GameObject PlayAtWorldPos(VfxEventType type, Vector3 worldPos, float extraScale = 1f)
        {
            if (_catalog == null || !_catalog.TryGetEntry(type, out VfxEntry entry) || entry.Prefab == null)
            {
                return null;
            }

            PooledInstance inst = RentOrCreate(in entry);
            if (inst == null)
            {
                return null;
            }

            Vector3 localPos = _arenaRoot != null ? _arenaRoot.InverseTransformPoint(worldPos) : worldPos;
            localPos.y += entry.YOffset;

            if (inst.Transform.parent != _arenaRoot)
            {
                inst.Transform.SetParent(_arenaRoot, false);
            }

            float scale = Mathf.Max(0.001f, entry.ScaleMultiplier * extraScale);
            inst.Transform.localPosition = localPos;
            inst.Transform.localRotation = inst.DefaultLocalRotation;
            inst.Transform.localScale = new Vector3(scale, scale, scale);

            inst.BaseScale = scale;
            inst.IsLoop = false;
            inst.SmoothScaleLifecycle = false;
            inst.StoppingParticles = false;
            inst.Elapsed = 0f;
            inst.MaxLifetime = entry.FallbackLifetime > 0f ? entry.FallbackLifetime : ComputeMaxLifetime(inst.ParticleSystems);
            inst.Active = true;

            inst.Root.SetActive(true);
            RestartParticles(inst.ParticleSystems);

            _active.Add(inst);
            TotalSpawnedCount++;
            return inst.Root;
        }

        /// <summary>
        /// Spawns a looping pooled VFX at worldPos (parented under Arena Root in local space) lasting durationSeconds.
        /// Used for persistent spell circles (Frost / Rage) at the drop point.
        /// </summary>
        public GameObject PlayLoopAtWorldPos(VfxEventType type, Vector3 worldPos, float durationSeconds, float extraScale = 1f)
        {
            if (_catalog == null || !_catalog.TryGetEntry(type, out VfxEntry entry) || entry.Prefab == null)
            {
                return null;
            }

            PooledInstance inst = RentOrCreate(in entry);
            if (inst == null)
            {
                return null;
            }

            Vector3 localPos = _arenaRoot != null ? _arenaRoot.InverseTransformPoint(worldPos) : worldPos;
            localPos.y += entry.YOffset;

            if (inst.Transform.parent != _arenaRoot)
            {
                inst.Transform.SetParent(_arenaRoot, false);
            }

            float scale = Mathf.Max(0.001f, entry.ScaleMultiplier * extraScale);
            inst.Transform.localPosition = localPos;
            inst.Transform.localRotation = inst.DefaultLocalRotation;
            float startScale = scale * 0.15f;
            inst.Transform.localScale = new Vector3(startScale, startScale, startScale);

            inst.BaseScale = scale;
            inst.IsLoop = true;
            inst.SmoothScaleLifecycle = true;
            inst.StoppingParticles = false;
            inst.Elapsed = 0f;
            inst.MaxLifetime = durationSeconds > 0f
                ? durationSeconds
                : (entry.FallbackLifetime > 0f ? entry.FallbackLifetime : 4.0f);
            inst.Active = true;

            inst.Root.SetActive(true);
            RestartParticles(inst.ParticleSystems);

            _active.Add(inst);
            TotalSpawnedCount++;
            return inst.Root;
        }

        /// <summary>
        /// Attaches a looping pooled VFX (e.g., FrostStatusLoop or RageAuraLoop) directly to targetParent in local space.
        /// Pass durationSeconds <= 0 to use the catalog entry's FallbackLifetime (or keep active until Release/ResetAll).
        /// </summary>
        public GameObject AttachLoop(VfxEventType type, Transform targetParent, float durationSeconds)
        {
            if (_catalog == null || !_catalog.TryGetEntry(type, out VfxEntry entry) || entry.Prefab == null)
            {
                return null;
            }

            PooledInstance inst = RentOrCreate(in entry);
            if (inst == null)
            {
                return null;
            }

            Transform parent = targetParent != null ? targetParent : _arenaRoot;
            if (inst.Transform.parent != parent)
            {
                inst.Transform.SetParent(parent, false);
            }

            float scale = Mathf.Max(0.001f, entry.ScaleMultiplier);
            inst.Transform.localPosition = new Vector3(0f, entry.YOffset, 0f);
            inst.Transform.localRotation = inst.DefaultLocalRotation;
            inst.Transform.localScale = new Vector3(scale, scale, scale);

            inst.BaseScale = scale;
            inst.IsLoop = true;
            inst.SmoothScaleLifecycle = false;
            inst.StoppingParticles = false;
            inst.Elapsed = 0f;
            inst.MaxLifetime = durationSeconds > 0f
                ? durationSeconds
                : (entry.FallbackLifetime > 0f ? entry.FallbackLifetime : 5.0f);
            inst.Active = true;

            inst.Root.SetActive(true);
            RestartParticles(inst.ParticleSystems);

            _active.Add(inst);
            TotalSpawnedCount++;
            return inst.Root;
        }

        /// <summary>Extends an active attached loop's remaining lifetime without reallocating or restarting particles.</summary>
        public void RefreshLoop(GameObject instanceRoot, float durationSeconds)
        {
            if (instanceRoot == null || !_byRoot.TryGetValue(instanceRoot, out PooledInstance inst) || !inst.Active)
            {
                return;
            }

            inst.Elapsed = 0f;
            if (durationSeconds > 0f)
            {
                inst.MaxLifetime = durationSeconds;
            }
        }

        /// <summary>Immediately stops an active pooled VFX and returns it cleanly to its typed pool.</summary>
        public void Release(GameObject instanceRoot)
        {
            if (instanceRoot == null || !_byRoot.TryGetValue(instanceRoot, out PooledInstance inst) || !inst.Active)
            {
                return;
            }

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i] == inst)
                {
                    _active.RemoveAt(i);
                    break;
                }
            }

            ReturnInstance(inst);
        }

        /// <summary>Steps active VFX timers and recycles finished or externally disabled instances with zero GC.</summary>
        public void Step(float deltaTime)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                PooledInstance inst = _active[i];
                if (inst.Root == null)
                {
                    _active.RemoveAt(i);
                    continue;
                }

                inst.Elapsed += deltaTime;
                if (inst.SmoothScaleLifecycle && inst.Transform != null)
                {
                    float remaining = inst.MaxLifetime - inst.Elapsed;
                    float scaleFactor = 1f;
                    if (inst.Elapsed < SpellCircleFadeInSeconds)
                    {
                        scaleFactor = Mathf.SmoothStep(0.15f, 1f, Mathf.Clamp01(inst.Elapsed / SpellCircleFadeInSeconds));
                    }
                    else if (remaining < SpellCircleFadeOutSeconds)
                    {
                        if (!inst.StoppingParticles)
                        {
                            inst.StoppingParticles = true;
                            StopEmittingParticles(inst.ParticleSystems);
                        }
                        float outT = Mathf.Clamp01(remaining / SpellCircleFadeOutSeconds);
                        scaleFactor = Mathf.SmoothStep(0.05f, 1f, outT);
                    }

                    float s = Mathf.Max(0.0005f, inst.BaseScale * scaleFactor);
                    inst.Transform.localScale = new Vector3(s, s, s);
                }

                bool deactivatedBySelf = !inst.Root.activeSelf;
                bool expired = inst.Elapsed >= inst.MaxLifetime;
                bool finishedOneShot = !inst.IsLoop && inst.Elapsed >= MinActiveCheckSeconds && !IsAnyParticleAlive(inst.ParticleSystems);

                if (deactivatedBySelf || expired || finishedOneShot)
                {
                    _active.RemoveAt(i);
                    ReturnInstance(inst);
                }
            }
        }

        /// <summary>Returns all active VFX cleanly to their pools on match reset or rematch.</summary>
        public void ResetAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                PooledInstance inst = _active[i];
                if (inst.Root != null)
                {
                    ReturnInstance(inst);
                }
            }

            _active.Clear();
        }

        PooledInstance RentOrCreate(in VfxEntry entry)
        {
            int idx = (int)entry.EventType;
            if (idx < 0 || idx >= EventTypeCount)
            {
                return null;
            }

            Stack<PooledInstance> stack = _pools[idx];
            while (stack.Count > 0)
            {
                PooledInstance candidate = stack.Pop();
                if (candidate != null && candidate.Root != null)
                {
                    return candidate;
                }
            }

            return CreateInstance(in entry);
        }

        PooledInstance CreateInstance(in VfxEntry entry)
        {
            GameObject go = Object.Instantiate(entry.Prefab, _arenaRoot, false);
            if (go == null)
            {
                return null;
            }

            go.name = $"PooledVfx_{entry.EventType}";
            go.SetActive(false);

            // Disable dynamic lights on pooled instances for mobile ARCore fill-rate safety.
            Light[] lights = go.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                lights[i].enabled = false;
            }

            ParticleSystem[] systems = go.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem.MainModule main = systems[i].main;
                main.playOnAwake = false;
                main.stopAction = ParticleSystemStopAction.None;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }

            var inst = new PooledInstance
            {
                EventType = entry.EventType,
                Root = go,
                Transform = go.transform,
                ParticleSystems = systems,
                DefaultLocalRotation = go.transform.localRotation,
                Active = false,
            };

            _byRoot[go] = inst;
            return inst;
        }

        void ReturnInstance(PooledInstance inst)
        {
            inst.Active = false;
            StopAndClearParticles(inst.ParticleSystems);

            if (inst.Root != null)
            {
                if (inst.Root.activeSelf)
                {
                    inst.Root.SetActive(false);
                }

                if (_arenaRoot != null && inst.Transform.parent != _arenaRoot)
                {
                    inst.Transform.SetParent(_arenaRoot, false);
                }
            }

            int idx = (int)inst.EventType;
            if (idx >= 0 && idx < EventTypeCount)
            {
                _pools[idx].Push(inst);
            }
        }

        static void RestartParticles(ParticleSystem[] systems)
        {
            if (systems == null)
            {
                return;
            }

            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps != null)
                {
                    ps.Clear(false);
                    ps.Play(false);
                }
            }
        }

        static void StopAndClearParticles(ParticleSystem[] systems)
        {
            if (systems == null)
            {
                return;
            }

            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps != null)
                {
                    ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
        }

        static void StopEmittingParticles(ParticleSystem[] systems)
        {
            if (systems == null)
            {
                return;
            }

            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps != null)
                {
                    ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }

        static bool IsAnyParticleAlive(ParticleSystem[] systems)
        {
            if (systems == null)
            {
                return false;
            }

            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps != null && ps.IsAlive(false))
                {
                    return true;
                }
            }

            return false;
        }

        static float ComputeMaxLifetime(ParticleSystem[] systems)
        {
            float max = 1.5f;
            if (systems == null)
            {
                return max;
            }

            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps == null)
                {
                    continue;
                }

                ParticleSystem.MainModule main = ps.main;
                float dur = main.duration + main.startLifetime.constantMax;
                if (dur > max)
                {
                    max = dur;
                }
            }

            return max;
        }
    }
}

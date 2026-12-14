using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Single Inspector-editable mapping from a gameplay VfxEventType to its pooled prefab and Arena-local transform defaults.</summary>
    [Serializable]
    public struct VfxEntry
    {
        public VfxEventType EventType;
        public GameObject Prefab;
        [Min(0.001f)] public float ScaleMultiplier;
        public float YOffset;
        [Min(0f)] public float FallbackLifetime;
        [Min(1)] public int PrewarmCount;

        public static VfxEntry CreateDefault(
            VfxEventType eventType,
            GameObject prefab,
            float scaleMultiplier = 1.0f,
            float yOffset = 0f,
            float fallbackLifetime = 1.5f,
            int prewarmCount = 4)
        {
            return new VfxEntry
            {
                EventType = eventType,
                Prefab = prefab,
                ScaleMultiplier = scaleMultiplier > 0f ? scaleMultiplier : 1.0f,
                YOffset = yOffset,
                FallbackLifetime = Mathf.Max(0f, fallbackLifetime),
                PrewarmCount = Mathf.Max(1, prewarmCount),
            };
        }
    }

    /// <summary>Single ScriptableObject catalog mapping all ARRoyale gameplay VFX events to URP/AR-safe prefabs.</summary>
    [CreateAssetMenu(fileName = "ToyVfxCatalog", menuName = "ARRoyale/VFX/ToyVfxCatalog")]
    public sealed class ToyVfxCatalog : ScriptableObject
    {
        [SerializeField] List<VfxEntry> _entries = new List<VfxEntry>();

        Dictionary<VfxEventType, VfxEntry> _lookup;

        public IReadOnlyList<VfxEntry> Entries => _entries;

        void OnEnable()
        {
            _lookup = null;
        }

        void OnValidate()
        {
            _lookup = null;
        }

        /// <summary>Replaces catalog entries from Editor auto-mapping and invalidates the runtime lookup cache.</summary>
        public void SetEntries(List<VfxEntry> entries)
        {
            _entries = entries ?? new List<VfxEntry>();
            _lookup = null;
        }

        /// <summary>Fast dictionary lookup built lazily on first query with zero per-call heap allocations.</summary>
        public bool TryGetEntry(VfxEventType eventType, out VfxEntry entry)
        {
            if (_lookup == null)
            {
                RebuildLookup();
            }

            return _lookup.TryGetValue(eventType, out entry);
        }

        void RebuildLookup()
        {
            int count = _entries != null ? _entries.Count : 0;
            _lookup = new Dictionary<VfxEventType, VfxEntry>(count);
            for (int i = 0; i < count; i++)
            {
                VfxEntry item = _entries[i];
                _lookup[item.EventType] = item;
            }
        }
    }
}

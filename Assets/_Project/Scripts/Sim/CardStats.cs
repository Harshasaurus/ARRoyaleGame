namespace Lanefront.Sim
{
    public enum CardKind : byte
    {
        Unit = 0,
        SpellFireball = 1,
        SpellFrost = 2,
        SpellRage = 3,
    }

    /// <summary>Baked immutable simulation stats for one playable troop or spell card.</summary>
    public readonly struct CardStats
    {
        public readonly byte Id;
        public readonly byte Cost;
        public readonly byte UnitDefId;
        public readonly byte SpawnCount;
        public readonly float SpawnSpacing;
        public readonly CardKind Kind;
        public readonly float SpellRadius;
        public readonly float SpellPower;
        public readonly float SpellDuration;

        /// <summary>Constructs immutable unit card stats baked from CardDefinition.</summary>
        public CardStats(byte id, byte cost, byte unitDefId, byte spawnCount, float spawnSpacing)
            : this(id, cost, unitDefId, spawnCount, spawnSpacing, CardKind.Unit, 0f, 0f, 0f)
        {
        }

        /// <summary>Constructs immutable unit or spell card stats baked from CardDefinition.</summary>
        public CardStats(
            byte id,
            byte cost,
            byte unitDefId,
            byte spawnCount,
            float spawnSpacing,
            CardKind kind,
            float spellRadius,
            float spellPower,
            float spellDuration)
        {
            Id = id;
            Cost = cost;
            UnitDefId = unitDefId;
            SpawnCount = spawnCount;
            SpawnSpacing = spawnSpacing;
            Kind = kind;
            SpellRadius = spellRadius;
            SpellPower = spellPower;
            SpellDuration = spellDuration;
        }
    }
}

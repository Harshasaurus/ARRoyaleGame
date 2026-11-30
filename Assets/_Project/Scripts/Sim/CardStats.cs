namespace Lanefront.Sim
{
    /// <summary>Baked immutable simulation stats for one playable card.</summary>
    public readonly struct CardStats
    {
        public readonly byte Id;
        public readonly byte Cost;
        public readonly byte UnitDefId;
        public readonly byte SpawnCount;
        public readonly float SpawnSpacing;

        /// <summary>Constructs immutable card stats baked from CardDefinition.</summary>
        public CardStats(byte id, byte cost, byte unitDefId, byte spawnCount, float spawnSpacing)
        {
            Id = id;
            Cost = cost;
            UnitDefId = unitDefId;
            SpawnCount = spawnCount;
            SpawnSpacing = spawnSpacing;
        }
    }
}

namespace Lanefront.Sim
{
    /// <summary>Compact per-unit snapshot state emitted at 10 Hz by host simulation.</summary>
    public struct SnapshotUnit
    {
        public ushort UnitId;
        public byte DefId;
        public byte Owner;
        public byte Lane;
        public UnitLayer Layer;
        public UnitState State;
        public ushort QuantizedS;
        public byte HpRatio;
    }
}

namespace Lanefront.Sim
{
    /// <summary>Client-interpolated unit render data produced by ClientReplica every frame.</summary>
    public struct InterpolatedUnitState
    {
        public ushort UnitId;
        public byte DefId;
        public byte Owner;
        public byte Lane;
        public UnitLayer Layer;
        public UnitState State;
        public float InterpolatedS;
        public float AuthoritativeS;
        public float HpRatio;
    }
}

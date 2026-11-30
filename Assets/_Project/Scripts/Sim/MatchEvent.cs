namespace Lanefront.Sim
{
    /// <summary>Allocation-free immutable event emitted by SimWorld during a tick.</summary>
    public readonly struct MatchEvent
    {
        public readonly MatchEventType Type;
        public readonly int Tick;
        public readonly byte PlayerSlot;
        public readonly byte CardOrDefId;
        public readonly byte Lane;
        public readonly byte SubReason;
        public readonly ushort UnitId;
        public readonly ushort TargetId;
        public readonly float PosS;
        public readonly float Value;

        /// <summary>Constructs a simulation event record.</summary>
        public MatchEvent(
            MatchEventType type,
            int tick,
            byte playerSlot,
            byte cardOrDefId,
            byte lane,
            byte subReason,
            ushort unitId,
            ushort targetId,
            float posS,
            float value)
        {
            Type = type;
            Tick = tick;
            PlayerSlot = playerSlot;
            CardOrDefId = cardOrDefId;
            Lane = lane;
            SubReason = subReason;
            UnitId = unitId;
            TargetId = targetId;
            PosS = posS;
            Value = value;
        }
    }
}

namespace Lanefront.Sim
{
    /// <summary>Protocol-level capacities and network sentinels used across Lanefront.Sim.</summary>
    public static class SimConstants
    {
        public const int MaxUnits = 128;
        public const int PlayerCount = 2;
        public const int HandSize = 4;
        public const int DeckSize = 8;
        public const int WaitQueueSize = DeckSize - HandSize;
        public const int CommandQueueCapacity = 64;

        public const byte OwnerA = 0;
        public const byte OwnerB = 1;
        public const byte NoPlayer = 255;
        public const byte KingLaneSentinel = 255;

        public const ushort NoTarget = 0;
        public const ushort BaseAttackerSentinel = 0xFFFE;
        public const ushort BaseTargetSentinel = 0xFFFF;

        public const float SideTowerHpRatio = 0.5f;
        public const float SideTowerOffsetS = 1.6f;
        public const float SideTowerRadiusScale = 0.75f;
        public const float PocketDeployExtensionS = 9.75f;
        public const int MaxSpellZones = 16;
        public const uint DefaultDeckMask = 0x76543210u;
    }
}

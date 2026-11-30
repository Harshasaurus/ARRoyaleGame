using UnityEngine;

namespace Lanefront.Data
{
    /// <summary>Top-level match rule configuration asset holding all arena, base, energy, and deck stats.</summary>
    [CreateAssetMenu(fileName = "MatchConfig", menuName = "Lanefront/Data/Match Config")]
    public sealed class MatchConfig : ScriptableObject
    {
        [Header("Simulation Timing")]
        public int TickRateHz = 20;
        public float CountdownSeconds = 3.0f;
        public float RegulationSeconds = 180.0f;
        public float SurgeStartSeconds = 120.0f;
        public float SuddenDeathSeconds = 60.0f;

        [Header("Energy")]
        public float EnergyMax = 10.0f;
        public float EnergyStart = 5.0f;
        public float EnergyRegenNormal = 0.5f;
        public float EnergyRegenSurge = 1.0f;

        [Header("Arena & Deploy Zones")]
        public int LaneCount = 3;
        public float LaneLength = 16.0f;
        public float LaneSpacing = 3.0f;
        public float DeployZoneMinA = 1.0f;
        public float DeployZoneMaxA = 6.0f;
        public float DeployZoneMinB = 10.0f;
        public float DeployZoneMaxB = 15.0f;

        [Header("Bases & Turrets")]
        public float BaseHp = 3000.0f;
        public float BaseRadius = 1.0f;
        public float TurretDamage = 30.0f;
        public float TurretInterval = 1.0f;
        public float TurretRange = 4.0f;

        [Header("Caps, Hysteresis & Blocking")]
        public int MaxUnitsPerPlayer = 40;
        public int MaxUnitsPerPlayerPerLane = 14;
        public int CommandRateLimitPerSecond = 5;
        public float TargetHysteresis = 0.5f;
        public float AttackWindUpSeconds = 0.2f;
        public float EnemyBlockDistance = 0.6f;
        public float FriendlyQueueSpacing = 0.5f;

        [Header("Shared 8-Card Deck")]
        public CardDefinition[] Cards = new CardDefinition[8];
    }
}

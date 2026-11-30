using UnityEngine;
using Lanefront.Sim;

namespace Lanefront.Data
{
    /// <summary>ScriptableObject authoring archetype parameters for one Lanefront unit.</summary>
    [CreateAssetMenu(fileName = "Unit_", menuName = "Lanefront/Data/Unit Definition")]
    public sealed class UnitDefinition : ScriptableObject
    {
        [Header("Identity")]
        public byte Id;
        public string DisplayName;

        [Header("Classification")]
        public UnitLayer Layer = UnitLayer.Ground;
        public TargetMask Targets = TargetMask.Ground;

        [Header("Combat & Movement")]
        public float MaxHp = 200f;
        public float Damage = 24f;
        public float AttackInterval = 1.0f;
        public float Range = 0.8f;
        public float MinRange = 0f;
        public float Speed = 1.3f;
        public float SplashRadius = 0f;

        [Header("Special Mechanics")]
        public float HealAmount = 0f;
        public float HealInterval = 0f;
        public float HealRange = 0f;
        public float FirstHitMultiplier = 1.0f;
        public float HaltWhenEnemyWithin = 0f;
        public float DeploySeconds = 1.0f;

        [Header("Presentation")]
        public Color TintColor = Color.white;

        // ASSUMPTION: Stored as GameObject to avoid circular asmdef dependency between Lanefront.Data and Lanefront.Presentation.
        public GameObject ViewPrefab;

        /// <summary>Bakes this authoring asset into an immutable pure-C# UnitStats struct.</summary>
        public UnitStats ToSimStats()
        {
            return new UnitStats(
                Id,
                Layer,
                Targets,
                MaxHp,
                Damage,
                AttackInterval,
                Range,
                MinRange,
                Speed,
                SplashRadius,
                HealAmount,
                HealInterval,
                HealRange,
                FirstHitMultiplier,
                HaltWhenEnemyWithin,
                DeploySeconds);
        }
    }
}

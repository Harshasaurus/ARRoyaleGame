namespace Lanefront.Sim
{
    /// <summary>Baked immutable simulation stats for one unit archetype.</summary>
    public readonly struct UnitStats
    {
        public readonly byte Id;
        public readonly UnitLayer Layer;
        public readonly TargetMask Targets;
        public readonly float MaxHp;
        public readonly float Damage;
        public readonly float AttackInterval;
        public readonly float Range;
        public readonly float MinRange;
        public readonly float Speed;
        public readonly float SplashRadius;
        public readonly float HealAmount;
        public readonly float HealInterval;
        public readonly float HealRange;
        public readonly float FirstHitMultiplier;
        public readonly float HaltWhenEnemyWithin;
        public readonly float DeploySeconds;

        /// <summary>Constructs immutable unit stats baked from UnitDefinition.</summary>
        public UnitStats(
            byte id,
            UnitLayer layer,
            TargetMask targets,
            float maxHp,
            float damage,
            float attackInterval,
            float range,
            float minRange,
            float speed,
            float splashRadius,
            float healAmount,
            float healInterval,
            float healRange,
            float firstHitMultiplier,
            float haltWhenEnemyWithin,
            float deploySeconds)
        {
            Id = id;
            Layer = layer;
            Targets = targets;
            MaxHp = maxHp;
            Damage = damage;
            AttackInterval = attackInterval;
            Range = range;
            MinRange = minRange;
            Speed = speed;
            SplashRadius = splashRadius;
            HealAmount = healAmount;
            HealInterval = healInterval;
            HealRange = healRange;
            FirstHitMultiplier = firstHitMultiplier;
            HaltWhenEnemyWithin = haltWhenEnemyWithin;
            DeploySeconds = deploySeconds;
        }
    }
}

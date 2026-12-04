using System;

namespace Lanefront.Sim
{
    /// <summary>Immutable baked simulation configuration consumed by SimWorld.</summary>
    public readonly struct MatchRules
    {
        public readonly int TickRateHz;
        public readonly float FixedDt;
        public readonly float CountdownSeconds;
        public readonly float RegulationSeconds;
        public readonly float SurgeStartSeconds;
        public readonly float SuddenDeathSeconds;
        public readonly float EnergyMax;
        public readonly float EnergyStart;
        public readonly float EnergyRegenNormal;
        public readonly float EnergyRegenSurge;
        public readonly int LaneCount;
        public readonly float LaneLength;
        public readonly float LaneSpacing;
        public float CenterLaneCoord => LaneCount > 1 ? (LaneCount - 1) * 0.5f : 0f;
        public readonly float DeployZoneMinA;
        public readonly float DeployZoneMaxA;
        public readonly float DeployZoneMinB;
        public readonly float DeployZoneMaxB;
        public readonly float BaseHp;
        public readonly float BaseRadius;
        public readonly float TurretDamage;
        public readonly float TurretInterval;
        public readonly float TurretRange;
        public readonly int MaxUnitsPerPlayer;
        public readonly int MaxUnitsPerPlayerPerLane;
        public readonly int CommandRateLimitPerSecond;
        public readonly float TargetHysteresis;
        public readonly float AttackWindUpSeconds;
        public readonly float EnemyBlockDistance;
        public readonly float FriendlyQueueSpacing;
        public readonly UnitStats[] Units;
        public readonly CardStats[] Cards;
        public readonly uint RulesHash;

        readonly sbyte[] _unitIndexById;
        readonly sbyte[] _cardIndexById;

        /// <summary>Constructs immutable match rules and builds O(1) ID lookup tables.</summary>
        public MatchRules(
            int tickRateHz,
            float countdownSeconds,
            float regulationSeconds,
            float surgeStartSeconds,
            float suddenDeathSeconds,
            float energyMax,
            float energyStart,
            float energyRegenNormal,
            float energyRegenSurge,
            int laneCount,
            float laneLength,
            float laneSpacing,
            float deployZoneMinA,
            float deployZoneMaxA,
            float deployZoneMinB,
            float deployZoneMaxB,
            float baseHp,
            float baseRadius,
            float turretDamage,
            float turretInterval,
            float turretRange,
            int maxUnitsPerPlayer,
            int maxUnitsPerPlayerPerLane,
            int commandRateLimitPerSecond,
            float targetHysteresis,
            float attackWindUpSeconds,
            float enemyBlockDistance,
            float friendlyQueueSpacing,
            UnitStats[] units,
            CardStats[] cards)
        {
            TickRateHz = tickRateHz;
            FixedDt = tickRateHz > 0 ? 1f / tickRateHz : 0f;
            CountdownSeconds = countdownSeconds;
            RegulationSeconds = regulationSeconds;
            SurgeStartSeconds = surgeStartSeconds;
            SuddenDeathSeconds = suddenDeathSeconds;
            EnergyMax = energyMax;
            EnergyStart = energyStart;
            EnergyRegenNormal = energyRegenNormal;
            EnergyRegenSurge = energyRegenSurge;
            LaneCount = laneCount;
            LaneLength = laneLength;
            LaneSpacing = laneSpacing;
            DeployZoneMinA = deployZoneMinA;
            DeployZoneMaxA = deployZoneMaxA;
            DeployZoneMinB = deployZoneMinB;
            DeployZoneMaxB = deployZoneMaxB;
            BaseHp = baseHp;
            BaseRadius = baseRadius;
            TurretDamage = turretDamage;
            TurretInterval = turretInterval;
            TurretRange = turretRange;
            MaxUnitsPerPlayer = maxUnitsPerPlayer;
            MaxUnitsPerPlayerPerLane = maxUnitsPerPlayerPerLane;
            CommandRateLimitPerSecond = commandRateLimitPerSecond;
            TargetHysteresis = targetHysteresis;
            AttackWindUpSeconds = attackWindUpSeconds;
            EnemyBlockDistance = enemyBlockDistance;
            FriendlyQueueSpacing = friendlyQueueSpacing;
            Units = units ?? Array.Empty<UnitStats>();
            Cards = cards ?? Array.Empty<CardStats>();

            _unitIndexById = new sbyte[256];
            for (int i = 0; i < 256; i++)
            {
                _unitIndexById[i] = -1;
            }
            for (int i = 0; i < Units.Length; i++)
            {
                _unitIndexById[Units[i].Id] = (sbyte)i;
            }

            _cardIndexById = new sbyte[256];
            for (int i = 0; i < 256; i++)
            {
                _cardIndexById[i] = -1;
            }
            for (int i = 0; i < Cards.Length; i++)
            {
                _cardIndexById[Cards[i].Id] = (sbyte)i;
            }

            RulesHash = ComputeHash(
                tickRateHz, countdownSeconds, regulationSeconds, surgeStartSeconds, suddenDeathSeconds,
                energyMax, energyStart, energyRegenNormal, energyRegenSurge,
                laneCount, laneLength, laneSpacing,
                deployZoneMinA, deployZoneMaxA, deployZoneMinB, deployZoneMaxB,
                baseHp, baseRadius, turretDamage, turretInterval, turretRange,
                maxUnitsPerPlayer, maxUnitsPerPlayerPerLane, commandRateLimitPerSecond,
                targetHysteresis, attackWindUpSeconds, enemyBlockDistance, friendlyQueueSpacing,
                Units, Cards);
        }

        /// <summary>Looks up baked UnitStats by unit definition ID in O(1).</summary>
        public bool TryGetUnit(byte defId, out UnitStats stats)
        {
            int idx = _unitIndexById != null ? _unitIndexById[defId] : -1;
            if (idx >= 0)
            {
                stats = Units[idx];
                return true;
            }

            stats = default;
            return false;
        }

        /// <summary>Looks up baked CardStats by card definition ID in O(1).</summary>
        public bool TryGetCard(byte cardId, out CardStats card)
        {
            int idx = _cardIndexById != null ? _cardIndexById[cardId] : -1;
            if (idx >= 0)
            {
                card = Cards[idx];
                return true;
            }

            card = default;
            return false;
        }

        static uint ComputeHash(
            int tickRateHz, float countdownSeconds, float regulationSeconds, float surgeStartSeconds, float suddenDeathSeconds,
            float energyMax, float energyStart, float energyRegenNormal, float energyRegenSurge,
            int laneCount, float laneLength, float laneSpacing,
            float deployMinA, float deployMaxA, float deployMinB, float deployMaxB,
            float baseHp, float baseRadius, float turretDamage, float turretInterval, float turretRange,
            int maxUnits, int maxPerLane, int rateLimit,
            float hysteresis, float windUp, float enemyBlock, float friendlySpace,
            UnitStats[] units, CardStats[] cards)
        {
            uint h = 2166136261u;
            Mix(ref h, (uint)tickRateHz);
            MixFloat(ref h, countdownSeconds);
            MixFloat(ref h, regulationSeconds);
            MixFloat(ref h, surgeStartSeconds);
            MixFloat(ref h, suddenDeathSeconds);
            MixFloat(ref h, energyMax);
            MixFloat(ref h, energyStart);
            MixFloat(ref h, energyRegenNormal);
            MixFloat(ref h, energyRegenSurge);
            Mix(ref h, (uint)laneCount);
            MixFloat(ref h, laneLength);
            MixFloat(ref h, laneSpacing);
            MixFloat(ref h, deployMinA);
            MixFloat(ref h, deployMaxA);
            MixFloat(ref h, deployMinB);
            MixFloat(ref h, deployMaxB);
            MixFloat(ref h, baseHp);
            MixFloat(ref h, baseRadius);
            MixFloat(ref h, turretDamage);
            MixFloat(ref h, turretInterval);
            MixFloat(ref h, turretRange);
            Mix(ref h, (uint)maxUnits);
            Mix(ref h, (uint)maxPerLane);
            Mix(ref h, (uint)rateLimit);
            MixFloat(ref h, hysteresis);
            MixFloat(ref h, windUp);
            MixFloat(ref h, enemyBlock);
            MixFloat(ref h, friendlySpace);

            for (int i = 0; i < units.Length; i++)
            {
                UnitStats u = units[i];
                Mix(ref h, u.Id);
                Mix(ref h, (uint)u.Layer);
                Mix(ref h, (uint)u.Targets);
                MixFloat(ref h, u.MaxHp);
                MixFloat(ref h, u.Damage);
                MixFloat(ref h, u.AttackInterval);
                MixFloat(ref h, u.Range);
                MixFloat(ref h, u.MinRange);
                MixFloat(ref h, u.Speed);
                MixFloat(ref h, u.SplashRadius);
                MixFloat(ref h, u.HealAmount);
                MixFloat(ref h, u.HealInterval);
                MixFloat(ref h, u.HealRange);
                MixFloat(ref h, u.FirstHitMultiplier);
                MixFloat(ref h, u.HaltWhenEnemyWithin);
                MixFloat(ref h, u.DeploySeconds);
            }

            for (int i = 0; i < cards.Length; i++)
            {
                CardStats c = cards[i];
                Mix(ref h, c.Id);
                Mix(ref h, c.Cost);
                Mix(ref h, c.UnitDefId);
                Mix(ref h, c.SpawnCount);
                MixFloat(ref h, c.SpawnSpacing);
            }

            return h;
        }

        static void MixFloat(ref uint hash, float value)
        {
            Mix(ref hash, (uint)BitConverter.SingleToInt32Bits(value));
        }

        static void Mix(ref uint hash, uint value)
        {
            hash ^= value;
            hash *= 16777619u;
        }
    }
}

using System.Collections.Generic;
using Lanefront.Sim;

namespace Lanefront.Data
{
    /// <summary>Converts Unity MatchConfig ScriptableObjects into immutable pure-C# MatchRules.</summary>
    public static class MatchConfigBaker
    {
        /// <summary>Bakes a validated MatchConfig and its referenced cards/units into MatchRules.</summary>
        public static MatchRules Bake(MatchConfig config)
        {
            List<CardStats> cards = new List<CardStats>(8);
            List<UnitStats> units = new List<UnitStats>(8);
            HashSet<byte> seenUnitIds = new HashSet<byte>();

            if (config.Cards != null)
            {
                for (int i = 0; i < config.Cards.Length; i++)
                {
                    CardDefinition cardDef = config.Cards[i];
                    if (cardDef == null)
                    {
                        continue;
                    }

                    cards.Add(cardDef.ToSimStats());

                    if (cardDef.Unit != null && seenUnitIds.Add(cardDef.Unit.Id))
                    {
                        units.Add(cardDef.Unit.ToSimStats());
                    }
                }
            }

            return new MatchRules(
                config.TickRateHz,
                config.CountdownSeconds,
                config.RegulationSeconds,
                config.SurgeStartSeconds,
                config.SuddenDeathSeconds,
                config.EnergyMax,
                config.EnergyStart,
                config.EnergyRegenNormal,
                config.EnergyRegenSurge,
                config.LaneCount,
                config.LaneLength,
                config.LaneSpacing,
                config.DeployZoneMinA,
                config.DeployZoneMaxA,
                config.DeployZoneMinB,
                config.DeployZoneMaxB,
                config.BaseHp,
                config.BaseRadius,
                config.TurretDamage,
                config.TurretInterval,
                config.TurretRange,
                config.MaxUnitsPerPlayer,
                config.MaxUnitsPerPlayerPerLane,
                config.CommandRateLimitPerSecond,
                config.TargetHysteresis,
                config.AttackWindUpSeconds,
                config.EnemyBlockDistance,
                config.FriendlyQueueSpacing,
                units.ToArray(),
                cards.ToArray());
        }
    }
}

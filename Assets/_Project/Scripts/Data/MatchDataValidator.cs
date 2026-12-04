using System.Collections.Generic;
using Lanefront.Sim;

namespace Lanefront.Data
{
    /// <summary>Validates MatchConfig, CardDefinition, and UnitDefinition data integrity prior to play or build.</summary>
    public static class MatchDataValidator
    {
        /// <summary>Populates errors with any invalid configuration values and returns true iff zero errors exist.</summary>
        public static bool Validate(MatchConfig config, List<string> errors)
        {
            errors.Clear();

            if (config == null)
            {
                errors.Add("MatchConfig reference is null.");
                return false;
            }

            ValidateTimingAndEnergy(config, errors);
            ValidateArenaAndCaps(config, errors);
            ValidateDeckAndUnits(config, errors);

            return errors.Count == 0;
        }

        static void ValidateTimingAndEnergy(MatchConfig config, List<string> errors)
        {
            if (config.TickRateHz <= 0)
            {
                errors.Add("TickRateHz must be > 0.");
            }

            if (config.CountdownSeconds < 0f)
            {
                errors.Add("CountdownSeconds must be >= 0.");
            }

            if (config.RegulationSeconds <= 0f)
            {
                errors.Add("RegulationSeconds must be > 0.");
            }

            if (config.SurgeStartSeconds < 0f || config.SurgeStartSeconds > config.RegulationSeconds)
            {
                errors.Add("SurgeStartSeconds must lie within [0, RegulationSeconds].");
            }

            if (config.SuddenDeathSeconds <= 0f)
            {
                errors.Add("SuddenDeathSeconds must be > 0.");
            }

            if (config.EnergyMax <= 0f)
            {
                errors.Add("EnergyMax must be > 0.");
            }

            if (config.EnergyStart < 0f || config.EnergyStart > config.EnergyMax)
            {
                errors.Add("EnergyStart must lie within [0, EnergyMax].");
            }

            if (config.EnergyRegenNormal <= 0f)
            {
                errors.Add("EnergyRegenNormal must be > 0.");
            }

            if (config.EnergyRegenSurge < config.EnergyRegenNormal)
            {
                errors.Add("EnergyRegenSurge must be >= EnergyRegenNormal.");
            }
        }

        static void ValidateArenaAndCaps(MatchConfig config, List<string> errors)
        {
            if (config.LaneCount <= 0 || config.LaneCount > 8)
            {
                errors.Add("LaneCount must be between 1 and 8.");
            }

            if (config.LaneLength <= 0f || config.LaneSpacing <= 0f)
            {
                errors.Add("LaneLength and LaneSpacing must be > 0.");
            }

            if (config.DeployZoneMinA < 0f || config.DeployZoneMaxA <= config.DeployZoneMinA)
            {
                errors.Add("Player A deploy zone bounds are invalid.");
            }

            if (config.DeployZoneMinB <= config.DeployZoneMaxA || config.DeployZoneMaxB <= config.DeployZoneMinB || config.DeployZoneMaxB > config.LaneLength)
            {
                errors.Add("Player B deploy zone bounds overlap A or exceed LaneLength.");
            }

            if (config.BaseHp <= 0f || config.BaseRadius <= 0f)
            {
                errors.Add("BaseHp and BaseRadius must be > 0.");
            }

            if (config.TurretDamage < 0f || config.TurretInterval <= 0f || config.TurretRange <= 0f)
            {
                errors.Add("Base turret parameters are invalid.");
            }

            if (config.MaxUnitsPerPlayer <= 0 || config.MaxUnitsPerPlayerPerLane <= 0)
            {
                errors.Add("Unit caps must be > 0.");
            }

            if (config.MaxUnitsPerPlayer * SimConstants.PlayerCount > SimConstants.MaxUnits)
            {
                errors.Add("2 * MaxUnitsPerPlayer exceeds SimConstants.MaxUnits (128).");
            }

            if (config.CommandRateLimitPerSecond <= 0)
            {
                errors.Add("CommandRateLimitPerSecond must be > 0.");
            }
        }

        static void ValidateDeckAndUnits(MatchConfig config, List<string> errors)
        {
            if (config.Cards == null || config.Cards.Length < SimConstants.DeckSize || config.Cards.Length > 16)
            {
                errors.Add($"MatchConfig must define between {SimConstants.DeckSize} and 16 cards.");
                return;
            }

            HashSet<byte> cardIds = new HashSet<byte>();
            HashSet<byte> unitIds = new HashSet<byte>();

            for (int i = 0; i < config.Cards.Length; i++)
            {
                CardDefinition card = config.Cards[i];
                if (card == null)
                {
                    errors.Add($"Card slot {i} is null.");
                    continue;
                }

                if (!cardIds.Add(card.Id))
                {
                    errors.Add($"Duplicate CardDefinition Id {card.Id}.");
                }

                if (card.Cost == 0 || card.Cost > config.EnergyMax)
                {
                    errors.Add($"Card '{card.name}' Cost ({card.Cost}) must be within [1, {config.EnergyMax}].");
                }

                if (card.Kind != CardKind.Unit)
                {
                    if (card.SpellRadius <= 0f)
                    {
                        errors.Add($"Spell card '{card.name}' SpellRadius must be > 0.");
                    }
                    continue;
                }

                if (card.SpawnCount == 0)
                {
                    errors.Add($"Card '{card.name}' SpawnCount must be >= 1.");
                }

                if (card.SpawnCount > 1 && card.SpawnSpacing <= 0f)
                {
                    errors.Add($"Card '{card.name}' spawns multiple units so SpawnSpacing must be > 0.");
                }

                if (card.Unit == null)
                {
                    errors.Add($"Card '{card.name}' has null UnitDefinition.");
                    continue;
                }

                if (unitIds.Add(card.Unit.Id))
                {
                    ValidateUnit(card.Unit, errors);
                }
            }
        }

        static void ValidateUnit(UnitDefinition unit, List<string> errors)
        {
            if (unit.MaxHp <= 0f)
            {
                errors.Add($"Unit '{unit.name}' MaxHp must be > 0.");
            }

            if (unit.Speed <= 0f)
            {
                errors.Add($"Unit '{unit.name}' Speed must be > 0.");
            }

            if (unit.DeploySeconds < 0f)
            {
                errors.Add($"Unit '{unit.name}' DeploySeconds must be >= 0.");
            }

            if (unit.MinRange < 0f)
            {
                errors.Add($"Unit '{unit.name}' MinRange must be >= 0.");
            }

            if (unit.SplashRadius < 0f)
            {
                errors.Add($"Unit '{unit.name}' SplashRadius must be >= 0.");
            }

            if (unit.FirstHitMultiplier < 1f)
            {
                errors.Add($"Unit '{unit.name}' FirstHitMultiplier must be >= 1.");
            }

            bool isHealer = unit.Targets == TargetMask.None && unit.HealAmount > 0f;
            if (isHealer)
            {
                if (unit.HealInterval <= 0f || unit.HealRange <= 0f)
                {
                    errors.Add($"Healer unit '{unit.name}' requires HealInterval > 0 and HealRange > 0.");
                }
            }
            else
            {
                if (unit.Targets == TargetMask.None)
                {
                    errors.Add($"Combat unit '{unit.name}' has TargetMask.None without HealAmount > 0.");
                }

                if (unit.Damage <= 0f || unit.AttackInterval <= 0f)
                {
                    errors.Add($"Combat unit '{unit.name}' requires Damage > 0 and AttackInterval > 0.");
                }

                if (unit.Range < unit.MinRange || unit.Range <= 0f)
                {
                    errors.Add($"Combat unit '{unit.name}' Range ({unit.Range}) must be >= MinRange ({unit.MinRange}) and > 0.");
                }
            }
        }
    }
}

using System;

namespace Lanefront.Sim.Systems
{
    /// <summary>Executes ready unit attacks, splashes, Mender heals, Warlord multipliers, and base turret shots into delta buffers.</summary>
    public sealed class CombatSystem : ISimSystem
    {
        /// <summary>Collects simultaneous damage and heal deltas for the current tick.</summary>
        public void Execute(SimWorld world, IEventSink events)
        {
            if (world.Phase != MatchPhase.Regulation && world.Phase != MatchPhase.SuddenDeath)
            {
                return;
            }

            MatchRules rules = world.Rules;
            UnitStore units = world.Units;

            for (int i = 0; i < units.ActiveCount; i++)
            {
                int slot = units.ActiveSlots[i];
                if (units.State[slot] == UnitState.Deploying || units.TargetId[slot] == SimConstants.NoTarget)
                {
                    continue;
                }

                if (!rules.TryGetUnit(units.DefId[slot], out UnitStats stats))
                {
                    continue;
                }

                if (stats.Targets == TargetMask.None && stats.HealAmount > 0f)
                {
                    TryHealAlly(world, units, slot, in stats, events);
                }
                else
                {
                    TryAttackTarget(world, units, slot, in stats, events);
                }
            }

            TryFireTowerTurret(world, in rules, ref world.Bases[0], events);
            TryFireTowerTurret(world, in rules, ref world.Bases[1], events);
            for (int t = 0; t < world.SideTowers.Length; t++)
            {
                if (world.SideTowers[t].Hp > 0f)
                {
                    TryFireTowerTurret(world, in rules, ref world.SideTowers[t], events);
                }
            }
        }

        static void TryHealAlly(SimWorld world, UnitStore units, int menderSlot, in UnitStats stats, IEventSink events)
        {
            if (units.HealCooldown[menderSlot] > 1e-5f)
            {
                return;
            }

            ushort targetId = units.TargetId[menderSlot];
            int targetSlot = units.FindSlotById(targetId);
            if (targetSlot < 0)
            {
                return;
            }

            units.HealDelta[targetSlot] += stats.HealAmount;
            units.HealCooldown[menderSlot] += stats.HealInterval;

            events.OnEvent(new MatchEvent(
                MatchEventType.UnitHealed,
                world.Tick,
                units.Owner[menderSlot],
                stats.Id,
                units.Lane[menderSlot],
                0,
                units.UnitId[menderSlot],
                targetId,
                units.PosS[targetSlot],
                stats.HealAmount));
        }

        static void TryAttackTarget(SimWorld world, UnitStore units, int slot, in UnitStats stats, IEventSink events)
        {
            if (units.Cooldown[slot] > 1e-5f)
            {
                return;
            }

            ushort targetId = units.TargetId[slot];
            float dmg = stats.Damage;
            if (stats.FirstHitMultiplier != 1f && units.LastHitTargetId[slot] != targetId)
            {
                dmg *= stats.FirstHitMultiplier;
            }

            units.LastHitTargetId[slot] = targetId;
            units.Cooldown[slot] += stats.AttackInterval;

            if (targetId == SimConstants.BaseTargetSentinel)
            {
                world.TryGetActiveLaneTarget(units.Owner[slot], units.Lane[slot], out float targetS, out _, out int sideIdx);
                if (sideIdx >= 0)
                {
                    world.SideTowers[sideIdx].DamageDelta += dmg;
                }
                else
                {
                    int enemyBaseIdx = units.Owner[slot] == SimConstants.OwnerA ? SimConstants.OwnerB : SimConstants.OwnerA;
                    world.Bases[enemyBaseIdx].DamageDelta += dmg;
                }

                events.OnEvent(new MatchEvent(
                    MatchEventType.UnitAttacked,
                    world.Tick,
                    units.Owner[slot],
                    stats.Id,
                    units.Lane[slot],
                    (byte)(sideIdx < 0 ? 1 : 0),
                    units.UnitId[slot],
                    SimConstants.BaseTargetSentinel,
                    targetS,
                    dmg));
                return;
            }

            int targetSlot = units.FindSlotById(targetId);
            if (targetSlot < 0)
            {
                return;
            }

            float centerS = units.PosS[targetSlot];
            events.OnEvent(new MatchEvent(
                MatchEventType.UnitAttacked,
                world.Tick,
                units.Owner[slot],
                stats.Id,
                units.Lane[slot],
                0,
                units.UnitId[slot],
                targetId,
                centerS,
                dmg));

            if (stats.SplashRadius > 0f)
            {
                byte enemyOwner = units.Owner[targetSlot];
                byte targetLane = units.Lane[targetSlot];
                float splashRange = stats.SplashRadius + 1e-5f;

                for (int j = 0; j < units.ActiveCount; j++)
                {
                    int other = units.ActiveSlots[j];
                    if (units.Owner[other] != enemyOwner || units.Lane[other] != targetLane)
                    {
                        continue;
                    }

                    if (!TargetingSystem.MatchesTargetMask(stats.Targets, units.Layer[other]))
                    {
                        continue;
                    }

                    if (MathF.Abs(units.PosS[other] - centerS) <= splashRange)
                    {
                        units.DamageDelta[other] += dmg;
                    }
                }
            }
            else
            {
                units.DamageDelta[targetSlot] += dmg;
            }
        }

        static void TryFireTowerTurret(SimWorld world, in MatchRules rules, ref BaseData baseData, IEventSink events)
        {
            if (baseData.TargetId == SimConstants.NoTarget || baseData.TurretCooldown > 1e-5f)
            {
                return;
            }

            int targetSlot = world.Units.FindSlotById(baseData.TargetId);
            if (targetSlot < 0)
            {
                return;
            }

            world.Units.DamageDelta[targetSlot] += rules.TurretDamage;
            baseData.TurretCooldown += rules.TurretInterval;

            events.OnEvent(new MatchEvent(
                MatchEventType.UnitAttacked,
                world.Tick,
                baseData.Owner,
                baseData.Lane,
                world.Units.Lane[targetSlot],
                0,
                SimConstants.BaseAttackerSentinel,
                baseData.TargetId,
                world.Units.PosS[targetSlot],
                rules.TurretDamage));
        }
    }
}

using System;

namespace Lanefront.Sim.Systems
{
    /// <summary>Assigns targets for combat units (with hysteresis), Mender heals, and 2D base turrets.</summary>
    public sealed class TargetingSystem : ISimSystem
    {
        /// <summary>Updates unit and base turret targets using canonical nearest distance and hysteresis rules.</summary>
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
                if (units.State[slot] == UnitState.Deploying)
                {
                    units.TargetId[slot] = SimConstants.NoTarget;
                    continue;
                }

                if (!rules.TryGetUnit(units.DefId[slot], out UnitStats stats))
                {
                    continue;
                }

                if (stats.Targets == TargetMask.None && stats.HealAmount > 0f)
                {
                    UpdateMenderTarget(units, slot, in stats);
                }
                else
                {
                    UpdateCombatTarget(world, in rules, units, slot, in stats);
                }
            }

            UpdateBaseTurretTarget(world, in rules, 0);
            UpdateBaseTurretTarget(world, in rules, 1);
        }

        static void UpdateMenderTarget(UnitStore units, int menderSlot, in UnitStats stats)
        {
            byte myOwner = units.Owner[menderSlot];
            byte myLane = units.Lane[menderSlot];
            float myPos = units.PosS[menderSlot];
            float rangeLimit = stats.HealRange + 1e-5f;

            ushort bestId = SimConstants.NoTarget;
            float bestRatio = 1f;
            float bestDist = float.MaxValue;

            for (int i = 0; i < units.ActiveCount; i++)
            {
                int candidate = units.ActiveSlots[i];
                if (candidate == menderSlot ||
                    units.Owner[candidate] != myOwner ||
                    units.Lane[candidate] != myLane)
                {
                    continue;
                }

                float maxHp = units.MaxHp[candidate];
                float hp = units.Hp[candidate];
                if (maxHp <= 0f || hp >= maxHp - 1e-4f)
                {
                    continue;
                }

                float dist = MathF.Abs(units.PosS[candidate] - myPos);
                if (dist > rangeLimit)
                {
                    continue;
                }

                float ratio = hp / maxHp;
                ushort candidateId = units.UnitId[candidate];

                bool isBetter = ratio < bestRatio - 1e-5f ||
                    (MathF.Abs(ratio - bestRatio) <= 1e-5f &&
                     (dist < bestDist - 1e-5f || (MathF.Abs(dist - bestDist) <= 1e-5f && candidateId < bestId)));

                if (isBetter)
                {
                    bestRatio = ratio;
                    bestDist = dist;
                    bestId = candidateId;
                }
            }

            units.TargetId[menderSlot] = bestId;
            units.State[menderSlot] = UnitState.Moving;
        }

        static void UpdateCombatTarget(SimWorld world, in MatchRules rules, UnitStore units, int slot, in UnitStats stats)
        {
            byte myOwner = units.Owner[slot];
            byte myLane = units.Lane[slot];
            float myPos = units.PosS[slot];
            TargetMask mask = stats.Targets;

            float minRange = stats.MinRange - 1e-5f;
            float maxRange = stats.Range + 1e-5f;

            ushort prevTargetId = units.TargetId[slot];
            int currentTargetSlot = -1;
            float currentTargetDist = float.MaxValue;

            int bestSlot = -1;
            ushort bestId = ushort.MaxValue;
            float bestDist = float.MaxValue;

            for (int i = 0; i < units.ActiveCount; i++)
            {
                int candidate = units.ActiveSlots[i];
                if (units.Owner[candidate] == myOwner || units.Lane[candidate] != myLane)
                {
                    continue;
                }

                if (!MatchesTargetMask(mask, units.Layer[candidate]))
                {
                    continue;
                }

                float dist = MathF.Abs(units.PosS[candidate] - myPos);
                if (dist > maxRange || dist < minRange)
                {
                    continue;
                }

                ushort candId = units.UnitId[candidate];
                if (candId == prevTargetId)
                {
                    currentTargetSlot = candidate;
                    currentTargetDist = dist;
                }

                if (dist < bestDist - 1e-5f || (MathF.Abs(dist - bestDist) <= 1e-5f && candId < bestId))
                {
                    bestSlot = candidate;
                    bestId = candId;
                    bestDist = dist;
                }
            }

            ushort chosenTargetId = SimConstants.NoTarget;

            if (currentTargetSlot >= 0)
            {
                if (bestSlot >= 0 && bestId != prevTargetId && (bestDist + rules.TargetHysteresis) < currentTargetDist)
                {
                    chosenTargetId = bestId;
                }
                else
                {
                    chosenTargetId = prevTargetId;
                }
            }
            else if (bestSlot >= 0)
            {
                chosenTargetId = bestId;
            }
            else
            {
                int enemyBaseIdx = myOwner == SimConstants.OwnerA ? SimConstants.OwnerB : SimConstants.OwnerA;
                float enemyBaseS = world.Bases[enemyBaseIdx].PosS;
                float distToEdge = MathF.Abs(enemyBaseS - myPos) - rules.BaseRadius;
                if (distToEdge < 0f)
                {
                    distToEdge = 0f;
                }

                if (distToEdge <= maxRange && distToEdge >= minRange)
                {
                    chosenTargetId = SimConstants.BaseTargetSentinel;
                }
            }

            if (chosenTargetId != SimConstants.NoTarget && chosenTargetId != prevTargetId)
            {
                if (units.Cooldown[slot] < rules.AttackWindUpSeconds)
                {
                    units.Cooldown[slot] = rules.AttackWindUpSeconds;
                }
            }

            units.TargetId[slot] = chosenTargetId;
            units.State[slot] = chosenTargetId != SimConstants.NoTarget ? UnitState.Attacking : UnitState.Moving;
        }

        static void UpdateBaseTurretTarget(SimWorld world, in MatchRules rules, int baseIdx)
        {
            ref BaseData baseData = ref world.Bases[baseIdx];
            byte baseOwner = baseData.Owner;
            float baseS = baseData.PosS;
            float maxRangeSq = rules.TurretRange * rules.TurretRange + 1e-5f;
            float centerLane = (rules.LaneCount - 1) * 0.5f;

            UnitStore units = world.Units;
            ushort bestId = SimConstants.NoTarget;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < units.ActiveCount; i++)
            {
                int candidate = units.ActiveSlots[i];
                if (units.Owner[candidate] == baseOwner)
                {
                    continue;
                }

                float ds = units.PosS[candidate] - baseS;
                float dy = (units.Lane[candidate] - centerLane) * rules.LaneSpacing;
                float distSq = ds * ds + dy * dy;

                if (distSq > maxRangeSq)
                {
                    continue;
                }

                ushort candId = units.UnitId[candidate];
                if (distSq < bestDistSq - 1e-5f || (MathF.Abs(distSq - bestDistSq) <= 1e-5f && (bestId == SimConstants.NoTarget || candId < bestId)))
                {
                    bestDistSq = distSq;
                    bestId = candId;
                }
            }

            baseData.TargetId = bestId;
        }

        internal static bool MatchesTargetMask(TargetMask mask, UnitLayer layer)
        {
            return layer == UnitLayer.Ground
                ? (mask & TargetMask.Ground) != 0
                : (mask & TargetMask.Air) != 0;
        }
    }
}

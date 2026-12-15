using System;

namespace Lanefront.Sim.Systems
{
    /// <summary>Assigns targets for combat units (with hysteresis), Mender heals, and 2D base turrets.</summary>
    public sealed class TargetingSystem : ISimSystem
    {
        const float SameLaneAggroRange = 3.5f;
        const float HomeHalfDefenseAggroRange = 5.5f;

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
                    UpdateMenderTarget(world, units, slot, in stats);
                }
                else
                {
                    UpdateCombatTarget(world, in rules, units, slot, in stats);
                }
            }

            for (int b = 0; b < 2; b++)
            {
                if (world.Bases[b].IsAwake && world.Bases[b].Hp > 0f)
                {
                    UpdateTowerTurretTarget(world, in rules, ref world.Bases[b]);
                }
                else
                {
                    world.Bases[b].TargetId = SimConstants.NoTarget;
                }
            }
            for (int t = 0; t < world.SideTowers.Length; t++)
            {
                if (world.SideTowers[t].Hp > 0f)
                {
                    UpdateTowerTurretTarget(world, in rules, ref world.SideTowers[t]);
                }
                else
                {
                    world.SideTowers[t].TargetId = SimConstants.NoTarget;
                }
            }
        }

        static void UpdateMenderTarget(SimWorld world, UnitStore units, int menderSlot, in UnitStats stats)
        {
            byte myOwner = units.Owner[menderSlot];
            byte myLane = units.Lane[menderSlot];
            float myPos = units.PosS[menderSlot];
            float rangeLimit = stats.HealRange + 1e-5f;
            world.TryGetActiveLaneTarget(myOwner, myLane, out _, out _, out int activeSideIdx);
            bool inKingEndgame = activeSideIdx < 0;
            world.GetUnit2DPos(myLane, myOwner, myPos, out float myX, out float myS);

            ushort bestId = SimConstants.NoTarget;
            int bestSlot = -1;
            float bestRatio = 1f;
            float bestDist = float.MaxValue;

            for (int i = 0; i < units.ActiveCount; i++)
            {
                int candidate = units.ActiveSlots[i];
                if (candidate == menderSlot || units.Owner[candidate] != myOwner)
                {
                    continue;
                }

                byte candLane = units.Lane[candidate];
                if (candLane != myLane && !inKingEndgame)
                {
                    continue;
                }

                float maxHp = units.MaxHp[candidate];
                float hp = units.Hp[candidate];
                if (maxHp <= 0f || hp >= maxHp - 1e-4f)
                {
                    continue;
                }

                float dist;
                if (candLane == myLane)
                {
                    dist = MathF.Abs(units.PosS[candidate] - myPos);
                }
                else
                {
                    world.GetUnit2DPos(candLane, myOwner, units.PosS[candidate], out float cx, out float cs);
                    float dx = cx - myX;
                    float ds = cs - myS;
                    dist = MathF.Sqrt(dx * dx + ds * ds);
                }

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
                    bestSlot = candidate;
                }
            }

            units.TargetId[menderSlot] = bestId;
            units.State[menderSlot] = bestId != SimConstants.NoTarget && bestSlot >= 0 && units.State[bestSlot] != UnitState.Moving
                ? UnitState.Attacking
                : UnitState.Moving;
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
                world.TryGetActiveLaneTarget(myOwner, myLane, out float targetPosS, out float targetRadius, out int sideIdx);
                float distToEdge;
                if (sideIdx < 0)
                {
                    // Measure true 2D distance to Middle King Castle (x = 0) so troops physically walk inward along the diagonal path before attacking.
                    world.GetUnit2DPos(myLane, myOwner, myPos, out float ux, out float us);
                    float ds = targetPosS - us;
                    distToEdge = MathF.Sqrt(ux * ux + ds * ds) - targetRadius;
                }
                else
                {
                    distToEdge = MathF.Abs(targetPosS - myPos) - targetRadius;
                }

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

            if (chosenTargetId == SimConstants.NoTarget && stats.Layer != UnitLayer.Air)
            {
                // Aggro onto nearby lane defenders/invaders (including enemies behind/attacking own tower) instead of blindly marching past them.
                float halfS = rules.LaneLength * 0.5f;
                int aggroSlot = -1;
                float aggroBestDist = float.MaxValue;
                for (int i = 0; i < units.ActiveCount; i++)
                {
                    int candidate = units.ActiveSlots[i];
                    if (units.Owner[candidate] == myOwner || !MatchesTargetMask(mask, units.Layer[candidate]))
                    {
                        continue;
                    }

                    float candPos = units.PosS[candidate];
                    bool sameLane = units.Lane[candidate] == myLane;
                    bool nearOwnKing = myOwner == SimConstants.OwnerA ? candPos <= 2.8f : candPos >= rules.LaneLength - 2.8f;
                    if (!sameLane && !nearOwnKing)
                    {
                        continue;
                    }

                    float dist = MathF.Abs(candPos - myPos);
                    if (dist < minRange)
                    {
                        continue;
                    }

                    bool onOwnHalf = myOwner == SimConstants.OwnerA ? candPos <= halfS + 0.5f : candPos >= halfS - 0.5f;
                    float effectiveAggro = onOwnHalf ? HomeHalfDefenseAggroRange : SameLaneAggroRange;
                    if (dist > MathF.Max(maxRange, effectiveAggro))
                    {
                        continue;
                    }

                    if (dist < aggroBestDist - 1e-5f)
                    {
                        aggroBestDist = dist;
                        aggroSlot = candidate;
                    }
                }

                if (aggroSlot >= 0)
                {
                    units.MoveDir[slot] = units.PosS[aggroSlot] >= myPos ? (sbyte)1 : (sbyte)-1;
                }
                else
                {
                    units.MoveDir[slot] = (sbyte)(myOwner == SimConstants.OwnerA ? 1 : -1);
                }
            }
            else
            {
                units.MoveDir[slot] = (sbyte)(myOwner == SimConstants.OwnerA ? 1 : -1);
            }
        }

        static void UpdateTowerTurretTarget(SimWorld world, in MatchRules rules, ref BaseData baseData)
        {
            byte baseOwner = baseData.Owner;
            float baseS = baseData.PosS;
            float maxRangeSq = rules.TurretRange * rules.TurretRange + 1e-5f;
            float turretLane = baseData.Lane == SimConstants.KingLaneSentinel ? rules.CenterLaneCoord : baseData.Lane;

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
                float dy = (units.Lane[candidate] - turretLane) * rules.LaneSpacing;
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

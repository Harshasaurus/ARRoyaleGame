using System;

namespace Lanefront.Sim.Systems
{
    /// <summary>Computes next lane positions from previous tick positions with ground blocking/queuing, then commits.</summary>
    public sealed class MovementSystem : ISimSystem
    {
        /// <summary>Advances moving units while enforcing enemy blocks, friendly queue spacing, Mender halts, and base bounds.</summary>
        public void Execute(SimWorld world, IEventSink events)
        {
            if (world.Phase != MatchPhase.Regulation && world.Phase != MatchPhase.SuddenDeath)
            {
                return;
            }

            MatchRules rules = world.Rules;
            UnitStore units = world.Units;
            float dt = rules.FixedDt;

            for (int i = 0; i < units.ActiveCount; i++)
            {
                int slot = units.ActiveSlots[i];
                float curPos = units.PosS[slot];

                if (units.State[slot] != UnitState.Moving)
                {
                    units.NextS[slot] = curPos;
                    continue;
                }

                if (!rules.TryGetUnit(units.DefId[slot], out UnitStats stats) || stats.Speed <= 0f)
                {
                    units.NextS[slot] = curPos;
                    continue;
                }

                byte myOwner = units.Owner[slot];
                byte myLane = units.Lane[slot];

                if (stats.HaltWhenEnemyWithin > 0f && HasEnemyInLaneWithin(units, myOwner, myLane, curPos, stats.HaltWhenEnemyWithin))
                {
                    units.NextS[slot] = curPos;
                    continue;
                }

                float dir = myOwner == SimConstants.OwnerA ? 1f : -1f;
                float speedMult = (units.SlowRemaining[slot] > 0f ? 0.5f : 1f) * (units.RageRemaining[slot] > 0f ? 1.4f : 1f);
                float proposedS = curPos + dir * stats.Speed * speedMult * dt;

                world.TryGetActiveLaneTarget(myOwner, myLane, out float targetPosS, out float targetRadius, out _);
                if (myOwner == SimConstants.OwnerA)
                {
                    float maxBaseEdge = targetPosS - targetRadius;
                    if (proposedS > maxBaseEdge)
                    {
                        proposedS = maxBaseEdge;
                    }
                }
                else
                {
                    float minBaseEdge = targetPosS + targetRadius;
                    if (proposedS < minBaseEdge)
                    {
                        proposedS = minBaseEdge;
                    }
                }

                if (units.Layer[slot] == UnitLayer.Ground)
                {
                    proposedS = ClampForGroundBlockers(units, in rules, slot, myOwner, myLane, curPos, dir, proposedS);
                }

                units.NextS[slot] = proposedS;
            }

            for (int i = 0; i < units.ActiveCount; i++)
            {
                int slot = units.ActiveSlots[i];
                units.PosS[slot] = units.NextS[slot];
            }
        }

        static bool HasEnemyInLaneWithin(UnitStore units, byte myOwner, byte myLane, float myPos, float radius)
        {
            float limit = radius + 1e-5f;
            for (int i = 0; i < units.ActiveCount; i++)
            {
                int other = units.ActiveSlots[i];
                if (units.Owner[other] != myOwner &&
                    units.Lane[other] == myLane &&
                    MathF.Abs(units.PosS[other] - myPos) <= limit)
                {
                    return true;
                }
            }

            return false;
        }

        static float ClampForGroundBlockers(
            UnitStore units,
            in MatchRules rules,
            int slot,
            byte myOwner,
            byte myLane,
            float curPos,
            float dir,
            float proposedS)
        {
            ushort myId = units.UnitId[slot];

            for (int i = 0; i < units.ActiveCount; i++)
            {
                int other = units.ActiveSlots[i];
                if (other == slot || units.Lane[other] != myLane || units.Layer[other] != UnitLayer.Ground)
                {
                    continue;
                }

                float otherPos = units.PosS[other];
                float signedAhead = (otherPos - curPos) * dir;
                bool sameOwner = units.Owner[other] == myOwner;

                if (!sameOwner)
                {
                    // Enemy ground unit ahead or overlapping prevents advancing inside EnemyBlockDistance.
                    if (signedAhead < -1e-4f)
                    {
                        continue;
                    }

                    float allowed = dir > 0f
                        ? MathF.Max(curPos, otherPos - rules.EnemyBlockDistance)
                        : MathF.Min(curPos, otherPos + rules.EnemyBlockDistance);

                    proposedS = dir > 0f ? MathF.Min(proposedS, allowed) : MathF.Max(proposedS, allowed);
                }
                else
                {
                    // Friendly ground unit strictly ahead, or tied on s with lower UnitId, queues at FriendlyQueueSpacing.
                    bool isAhead = signedAhead > 1e-4f || (MathF.Abs(signedAhead) <= 1e-4f && units.UnitId[other] < myId);
                    if (!isAhead)
                    {
                        continue;
                    }

                    float allowed = dir > 0f
                        ? MathF.Max(curPos, otherPos - rules.FriendlyQueueSpacing)
                        : MathF.Min(curPos, otherPos + rules.FriendlyQueueSpacing);

                    proposedS = dir > 0f ? MathF.Min(proposedS, allowed) : MathF.Max(proposedS, allowed);
                }
            }

            return proposedS;
        }
    }
}

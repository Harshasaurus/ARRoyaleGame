using System;

namespace Lanefront.Sim.Systems
{
    /// <summary>Computes next lane positions from previous tick positions with enemy blocking, advancing-frontliner spacing, and seamless pass-through around stopped or backline allies.</summary>
    public sealed class MovementSystem : ISimSystem
    {
        readonly float[] _prelimNextS = new float[SimConstants.MaxUnits];
        readonly bool[] _canQueueBehind = new bool[SimConstants.MaxUnits];

        /// <summary>Advances moving units while enforcing enemy blocks, advancing frontliner spacing, Mender halts, and base bounds without stalling behind stopped or backline units.</summary>
        public void Execute(SimWorld world, IEventSink events)
        {
            if (world.Phase != MatchPhase.Regulation && world.Phase != MatchPhase.SuddenDeath)
            {
                return;
            }

            MatchRules rules = world.Rules;
            UnitStore units = world.Units;
            float dt = rules.FixedDt;

            // Pass 1: Compute enemy/base-clamped movement and mark which ground allies actively advance on the frontline.
            for (int i = 0; i < units.ActiveCount; i++)
            {
                int slot = units.ActiveSlots[i];
                float curPos = units.PosS[slot];

                if (units.State[slot] != UnitState.Moving)
                {
                    _prelimNextS[slot] = curPos;
                    _canQueueBehind[slot] = false;
                    continue;
                }

                if (!rules.TryGetUnit(units.DefId[slot], out UnitStats stats) || stats.Speed <= 0f)
                {
                    _prelimNextS[slot] = curPos;
                    _canQueueBehind[slot] = false;
                    continue;
                }

                byte myOwner = units.Owner[slot];
                byte myLane = units.Lane[slot];

                if (stats.HaltWhenEnemyWithin > 0f && HasEnemyInLaneWithin(units, myOwner, myLane, curPos, stats.HaltWhenEnemyWithin))
                {
                    _prelimNextS[slot] = curPos;
                    _canQueueBehind[slot] = false;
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
                    proposedS = ClampForEnemyGroundBlockers(units, slot, myOwner, myLane, curPos, dir, proposedS, rules.EnemyBlockDistance);
                }

                _prelimNextS[slot] = proposedS;

                // Stopped units (Attacking/Deploying/halted/blocked) and backline ranged/siege/healer troops
                // (Mortar, Archer, Mender) never stall friendly ground troops behind them.
                bool isBackline = stats.Range > 1.5f || stats.HealAmount > 0f || stats.HaltWhenEnemyWithin > 0f;
                bool actuallyAdvances = MathF.Abs(proposedS - curPos) > 1e-4f;
                _canQueueBehind[slot] = units.Layer[slot] == UnitLayer.Ground && actuallyAdvances && !isBackline;
            }

            // Pass 2: Enforce FriendlyQueueSpacing only behind actively advancing frontline ground allies.
            for (int i = 0; i < units.ActiveCount; i++)
            {
                int slot = units.ActiveSlots[i];
                float proposedS = _prelimNextS[slot];

                if (units.State[slot] == UnitState.Moving &&
                    units.Layer[slot] == UnitLayer.Ground &&
                    MathF.Abs(proposedS - units.PosS[slot]) > 1e-4f)
                {
                    byte myOwner = units.Owner[slot];
                    byte myLane = units.Lane[slot];
                    float dir = myOwner == SimConstants.OwnerA ? 1f : -1f;
                    proposedS = ClampForFriendlyFrontliners(units, _canQueueBehind, slot, myOwner, myLane, units.PosS[slot], dir, proposedS, rules.FriendlyQueueSpacing);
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

        static float ClampForEnemyGroundBlockers(
            UnitStore units,
            int slot,
            byte myOwner,
            byte myLane,
            float curPos,
            float dir,
            float proposedS,
            float enemyBlockDistance)
        {
            for (int i = 0; i < units.ActiveCount; i++)
            {
                int other = units.ActiveSlots[i];
                if (other == slot || units.Owner[other] == myOwner || units.Lane[other] != myLane || units.Layer[other] != UnitLayer.Ground)
                {
                    continue;
                }

                float otherPos = units.PosS[other];
                float signedAhead = (otherPos - curPos) * dir;

                // Enemy ground unit ahead or overlapping prevents advancing inside enemyBlockDistance.
                if (signedAhead < -1e-4f)
                {
                    continue;
                }

                float allowed = dir > 0f
                    ? MathF.Max(curPos, otherPos - enemyBlockDistance)
                    : MathF.Min(curPos, otherPos + enemyBlockDistance);

                proposedS = dir > 0f ? MathF.Min(proposedS, allowed) : MathF.Max(proposedS, allowed);
            }

            return proposedS;
        }

        static float ClampForFriendlyFrontliners(
            UnitStore units,
            bool[] canQueueBehind,
            int slot,
            byte myOwner,
            byte myLane,
            float curPos,
            float dir,
            float proposedS,
            float friendlyQueueSpacing)
        {
            ushort myId = units.UnitId[slot];

            for (int i = 0; i < units.ActiveCount; i++)
            {
                int other = units.ActiveSlots[i];
                if (other == slot ||
                    !canQueueBehind[other] ||
                    units.Owner[other] != myOwner ||
                    units.Lane[other] != myLane ||
                    units.Layer[other] != UnitLayer.Ground)
                {
                    continue;
                }

                float otherPos = units.PosS[other];
                float signedAhead = (otherPos - curPos) * dir;

                // Advancing friendly frontline ground unit ahead (or tied on s with lower UnitId) queues at friendlyQueueSpacing.
                bool isAhead = signedAhead > 1e-4f || (MathF.Abs(signedAhead) <= 1e-4f && units.UnitId[other] < myId);
                if (!isAhead)
                {
                    continue;
                }

                float allowed = dir > 0f
                    ? MathF.Max(curPos, otherPos - friendlyQueueSpacing)
                    : MathF.Min(curPos, otherPos + friendlyQueueSpacing);

                proposedS = dir > 0f ? MathF.Min(proposedS, allowed) : MathF.Max(proposedS, allowed);
            }

            return proposedS;
        }
    }
}

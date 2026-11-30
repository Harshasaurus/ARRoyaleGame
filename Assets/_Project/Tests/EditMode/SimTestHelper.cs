using System;
using Lanefront.Sim;

namespace Lanefront.Tests.EditMode
{
    internal static class SimTestHelper
    {
        public static MatchRules CreateCanonicalRules()
        {
            UnitStats[] units =
            {
                new UnitStats(0, UnitLayer.Ground, TargetMask.Ground, 200f, 24f, 1.0f, 0.8f, 0f, 1.3f, 0f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(1, UnitLayer.Ground, TargetMask.Both,   150f, 26f, 0.9f, 4.5f, 0f, 1.2f, 0f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(2, UnitLayer.Ground, TargetMask.Ground,  60f, 14f, 0.8f, 0.6f, 0f, 1.8f, 0f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(3, UnitLayer.Ground, TargetMask.Ground, 900f, 55f, 1.5f, 0.9f, 0f, 0.8f, 0f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(4, UnitLayer.Air,    TargetMask.Both,   220f, 40f, 1.2f, 1.0f, 0f, 1.5f, 0f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(5, UnitLayer.Ground, TargetMask.None,   140f,  0f, 0.0f, 0.0f, 0f, 1.1f, 0f, 25f, 1.5f, 3.0f, 1f, 3.5f, 1.0f),
                new UnitStats(6, UnitLayer.Ground, TargetMask.Ground, 160f, 70f, 2.5f, 6.0f, 1.5f, 0.9f, 1.2f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(7, UnitLayer.Ground, TargetMask.Ground, 700f, 90f, 1.2f, 1.0f, 0f, 1.1f, 0f, 0f, 0f, 0f, 2.0f, 0f, 1.0f)
            };

            CardStats[] cards =
            {
                new CardStats(0, 2, 0, 1, 0f),
                new CardStats(1, 3, 1, 1, 0f),
                new CardStats(2, 3, 2, 3, 0.4f),
                new CardStats(3, 5, 3, 1, 0f),
                new CardStats(4, 4, 4, 1, 0f),
                new CardStats(5, 3, 5, 1, 0f),
                new CardStats(6, 4, 6, 1, 0f),
                new CardStats(7, 6, 7, 1, 0f)
            };

            return new MatchRules(
                tickRateHz: 20,
                countdownSeconds: 3.0f,
                regulationSeconds: 180.0f,
                surgeStartSeconds: 120.0f,
                suddenDeathSeconds: 60.0f,
                energyMax: 10.0f,
                energyStart: 5.0f,
                energyRegenNormal: 0.5f,
                energyRegenSurge: 1.0f,
                laneCount: 3,
                laneLength: 16.0f,
                laneSpacing: 3.0f,
                deployZoneMinA: 1.0f,
                deployZoneMaxA: 6.0f,
                deployZoneMinB: 10.0f,
                deployZoneMaxB: 15.0f,
                baseHp: 3000.0f,
                baseRadius: 1.0f,
                turretDamage: 30.0f,
                turretInterval: 1.0f,
                turretRange: 4.0f,
                maxUnitsPerPlayer: 40,
                maxUnitsPerPlayerPerLane: 14,
                commandRateLimitPerSecond: 5,
                targetHysteresis: 0.5f,
                attackWindUpSeconds: 0.2f,
                enemyBlockDistance: 0.6f,
                friendlyQueueSpacing: 0.5f,
                units: units,
                cards: cards);
        }

        public static SimWorld CreateRegulationWorld(bool setStandardDecks = true)
        {
            SimWorld world = new SimWorld(CreateCanonicalRules());
            world.StartMatch(1001u, 2002u, skipCountdown: true);
            if (setStandardDecks)
            {
                world.GetPlayer(SimConstants.OwnerA).SetDeckOrder(0, 1, 2, 3, 4, 5, 6, 7);
                world.GetPlayer(SimConstants.OwnerB).SetDeckOrder(0, 1, 2, 3, 4, 5, 6, 7);
            }

            return world;
        }

        public static void StepTicks(SimWorld world, int ticks, BufferedEventSink sink = null)
        {
            for (int i = 0; i < ticks; i++)
            {
                world.Step(sink);
            }
        }

        public static void StepSeconds(SimWorld world, float seconds, BufferedEventSink sink = null)
        {
            int ticks = (int)MathF.Round(seconds * world.Rules.TickRateHz);
            StepTicks(world, ticks, sink);
        }

        public static int SpawnDirectUnit(SimWorld world, byte owner, byte defId, byte lane, float posS, bool skipDeploy = true)
        {
            world.Rules.TryGetUnit(defId, out UnitStats stats);
            int slot = world.Units.Spawn(owner, lane, in stats, posS, out _);
            if (skipDeploy && slot >= 0)
            {
                world.Units.DeployRemaining[slot] = 0f;
                world.Units.State[slot] = UnitState.Moving;
            }

            return slot;
        }

        public static bool HasRejection(BufferedEventSink sink, CommandRejectReason reason)
        {
            for (int i = 0; i < sink.Events.Count; i++)
            {
                MatchEvent ev = sink.Events[i];
                if (ev.Type == MatchEventType.CommandRejected && ev.SubReason == (byte)reason)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

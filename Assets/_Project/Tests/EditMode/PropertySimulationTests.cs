using System.Collections.Generic;
using NUnit.Framework;
using Lanefront.Sim;

namespace Lanefront.Tests.EditMode
{
    public sealed class PropertySimulationTests
    {
        [Test]
        public void RandomCommandStreams_NeverViolateInvariants()
        {
            MatchRules rules = SimTestHelper.CreateCanonicalRules();
            HashSet<ushort> seenIds = new HashSet<ushort>();
            BufferedEventSink sink = new BufferedEventSink(64);

            for (uint seed = 1; seed <= 20; seed++)
            {
                SimWorld world = new SimWorld(in rules);
                world.StartMatch(seed, seed * 31u, skipCountdown: false);
                DeterministicRng rng = new DeterministicRng(seed * 7919u);

                for (int step = 0; step < 4800 && world.Phase != MatchPhase.Ended; step++)
                {
                    if ((step % 4) == 0)
                    {
                        byte p = (byte)rng.NextInt(2);
                        byte slot = (byte)rng.NextInt(6); // intentionally includes invalid slots 4,5
                        byte lane = (byte)rng.NextInt(4); // intentionally includes invalid lane 3
                        float deployS = rng.NextInt(170) * 0.1f; // covers [0, 16.9] including out-of-bounds
                        world.Enqueue(new PlayCardCommand(p, slot, lane, deployS));
                    }

                    if (step == 500)
                    {
                        world.SetPaused(PauseReason.TrackingLost, sink);
                    }
                    else if (step == 505)
                    {
                        world.ResumeFromPause(sink);
                    }

                    sink.Clear();
                    world.Step(sink);
                    AssertWorldInvariants(world, seenIds);
                }
            }
        }

        static void AssertWorldInvariants(SimWorld world, HashSet<ushort> seenIds)
        {
            MatchRules rules = world.Rules;
            UnitStore units = world.Units;

            Assert.That(units.ActiveCount, Is.LessThanOrEqualTo(SimConstants.MaxUnits));
            Assert.That(units.CountForPlayer(SimConstants.OwnerA), Is.LessThanOrEqualTo(rules.MaxUnitsPerPlayer));
            Assert.That(units.CountForPlayer(SimConstants.OwnerB), Is.LessThanOrEqualTo(rules.MaxUnitsPerPlayer));

            for (byte l = 0; l < rules.LaneCount; l++)
            {
                Assert.That(units.CountForPlayerInLane(SimConstants.OwnerA, l), Is.LessThanOrEqualTo(rules.MaxUnitsPerPlayerPerLane));
                Assert.That(units.CountForPlayerInLane(SimConstants.OwnerB, l), Is.LessThanOrEqualTo(rules.MaxUnitsPerPlayerPerLane));
            }

            for (byte p = 0; p < SimConstants.PlayerCount; p++)
            {
                float e = world.GetPlayer(p).Energy;
                Assert.That(e, Is.GreaterThanOrEqualTo(0f).And.LessThanOrEqualTo(rules.EnergyMax + 1e-4f));

                float bhp = world.Bases[p].Hp;
                Assert.That(bhp, Is.GreaterThanOrEqualTo(0f).And.LessThanOrEqualTo(world.Bases[p].MaxHp + 1e-4f));
            }

            seenIds.Clear();
            for (int i = 0; i < units.ActiveCount; i++)
            {
                int slot = units.ActiveSlots[i];
                Assert.IsTrue(units.Alive[slot]);
                ushort id = units.UnitId[slot];
                Assert.That(id, Is.GreaterThan(SimConstants.NoTarget).And.LessThan(SimConstants.BaseAttackerSentinel));
                Assert.IsTrue(seenIds.Add(id), $"Duplicate UnitId {id}");
                Assert.That(units.PosS[slot], Is.GreaterThanOrEqualTo(0f).And.LessThanOrEqualTo(rules.LaneLength));
                Assert.That(units.Hp[slot], Is.GreaterThan(0f).And.LessThanOrEqualTo(units.MaxHp[slot] + 1e-4f));
            }
        }
    }
}

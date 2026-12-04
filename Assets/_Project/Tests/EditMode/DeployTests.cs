using NUnit.Framework;
using Lanefront.Sim;

namespace Lanefront.Tests.EditMode
{
    public sealed class DeployTests
    {
        [Test]
        public void HandRotation_ReplacesSlotWithNextAndCyclesPlayedToBack()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            PlayerData playerA = world.GetPlayer(SimConstants.OwnerA);
            playerA.SetDeckOrder(0, 1, 2, 3, 4, 5, 6, 7);
            playerA.Energy = 10f;

            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 1, 0, 3.0f)); // play Archer (1)
            world.Step();

            Assert.That(playerA.Hand[1], Is.EqualTo(4)); // Next was 4
            Assert.That(playerA.NextCardId, Is.EqualTo(5));
            Assert.That(playerA.GetWaitQueueCard(3), Is.EqualTo(1)); // Played moved to back
        }

        [Test]
        public void DeployZone_RejectsOutOfBoundsAndInvalidLaneOrSlot()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            BufferedEventSink sink = new BufferedEventSink(16);
            world.GetPlayer(SimConstants.OwnerA).Energy = 10f;
            world.GetPlayer(SimConstants.OwnerB).Energy = 10f;

            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 0, 0.99f));
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 0, 6.01f));
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerB, 0, 0, 9.99f));
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerB, 0, 0, 15.01f));
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 3, 3.0f));
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 4, 0, 3.0f));
            world.Step(sink);

            int zoneRejects = 0;
            for (int i = 0; i < sink.Events.Count; i++)
            {
                if (sink.Events[i].Type == MatchEventType.CommandRejected &&
                    sink.Events[i].SubReason == (byte)CommandRejectReason.OutsideDeployZone)
                {
                    zoneRejects++;
                }
            }

            Assert.That(zoneRejects, Is.EqualTo(4));
            Assert.IsTrue(SimTestHelper.HasRejection(sink, CommandRejectReason.InvalidLane));
            Assert.IsTrue(SimTestHelper.HasRejection(sink, CommandRejectReason.InvalidSlot));
            Assert.That(world.Units.ActiveCount, Is.EqualTo(0));
        }

        [Test]
        public void Swarm_SpawnsThreeUnitsTrailingTowardOwnerBase()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 2, 1, 5.0f)); // Swarm in slot 2
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerB, 2, 1, 11.0f));
            world.Step();

            Assert.That(world.Units.ActiveCount, Is.EqualTo(6));
            Assert.That(world.Units.PosS[0], Is.EqualTo(5.0f).Within(1e-4f));
            Assert.That(world.Units.PosS[1], Is.EqualTo(4.6f).Within(1e-4f));
            Assert.That(world.Units.PosS[2], Is.EqualTo(4.2f).Within(1e-4f));

            Assert.That(world.Units.PosS[3], Is.EqualTo(11.0f).Within(1e-4f));
            Assert.That(world.Units.PosS[4], Is.EqualTo(11.4f).Within(1e-4f));
            Assert.That(world.Units.PosS[5], Is.EqualTo(11.8f).Within(1e-4f));
        }

        [Test]
        public void DeployDelay_HoldsUnitOneSecondBeforeMovingOrAttacking()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 1, 5.0f)); // Footman deploy = 1.0s
            world.Step(); // tick 0 completes Command..MatchRule, deployRemaining becomes 0.95s

            int unitSlot = world.Units.ActiveSlots[0];
            Assert.That(world.Units.State[unitSlot], Is.EqualTo(UnitState.Deploying));
            Assert.That(world.Units.PosS[unitSlot], Is.EqualTo(5.0f).Within(1e-4f));

            SimTestHelper.StepTicks(world, 18); // total 19 ticks (0.95s)
            Assert.That(world.Units.State[unitSlot], Is.EqualTo(UnitState.Deploying));
            Assert.That(world.Units.PosS[unitSlot], Is.EqualTo(5.0f).Within(1e-4f));

            world.Step(); // 20th tick (1.00s): timer hits 0 -> Moving -> steps forward once!
            Assert.That(world.Units.State[unitSlot], Is.EqualTo(UnitState.Moving));
            Assert.That(world.Units.PosS[unitSlot], Is.GreaterThan(5.0f));
        }

        [Test]
        public void RateLimit_RejectsSixthCommandWithinOneSecond()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            BufferedEventSink sink = new BufferedEventSink(32);
            PlayerData playerA = world.GetPlayer(SimConstants.OwnerA);
            playerA.SetDeckOrder(0, 0, 0, 0, 0, 0, 0, 0); // 5x Footman (cost 2) = 10 energy total
            playerA.Energy = 10f;

            // Burst 6 Footman/Archer/etc. commands across same tick -> 6th rejected RateLimited.
            for (int i = 0; i < 6; i++)
            {
                world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, (byte)(i % 2), 3.0f));
            }

            world.Step(sink);
            Assert.IsTrue(SimTestHelper.HasRejection(sink, CommandRejectReason.RateLimited));
            Assert.That(world.Units.CountForPlayer(SimConstants.OwnerA), Is.EqualTo(5));

            // Wait full 1.0 second window (20 ticks) and issue another command.
            SimTestHelper.StepSeconds(world, 1.0f, sink);
            sink.Clear();
            playerA.Energy = 10f;
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 0, 3.0f));
            world.Step(sink);
            Assert.IsFalse(SimTestHelper.HasRejection(sink, CommandRejectReason.RateLimited));
            Assert.That(world.Units.CountForPlayer(SimConstants.OwnerA), Is.EqualTo(6));
        }

        [Test]
        public void UnitCaps_EnforceLaneCap14AndPlayerCap40()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            BufferedEventSink sink = new BufferedEventSink(16);
            PlayerData playerA = world.GetPlayer(SimConstants.OwnerA);

            for (int i = 0; i < 14; i++)
            {
                SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 0, 0, 1.5f + i * 0.2f);
            }

            playerA.Energy = 10f;
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 0, 3.0f)); // 15th in lane 0
            world.Step(sink);
            Assert.IsTrue(SimTestHelper.HasRejection(sink, CommandRejectReason.LaneCrowded));

            // Lane 1 still succeeds.
            sink.Clear();
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 1, 3.0f));
            world.Step(sink);
            Assert.IsFalse(SimTestHelper.HasRejection(sink, CommandRejectReason.LaneCrowded));

            // Fill remaining to hit 40 total units for player A across lanes 0 and 1.
            while (world.Units.CountForPlayer(SimConstants.OwnerA) < 40)
            {
                byte lane = (byte)(world.Units.CountForPlayerInLane(SimConstants.OwnerA, 1) < 14 ? 1 : 0);
                SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 0, lane, 2.0f);
            }

            sink.Clear();
            playerA.Energy = 10f;
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 1, 3.0f));
            world.Step(sink);
            Assert.IsTrue(SimTestHelper.HasRejection(sink, CommandRejectReason.UnitCap));
        }
    }
}

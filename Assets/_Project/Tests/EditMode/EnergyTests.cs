using NUnit.Framework;
using Lanefront.Sim;

namespace Lanefront.Tests.EditMode
{
    public sealed class EnergyTests
    {
        [Test]
        public void Energy_StartsAt5_RegensAtNormalRate_AndCapsAt10()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            PlayerData playerA = world.GetPlayer(SimConstants.OwnerA);
            Assert.That(playerA.Energy, Is.EqualTo(5.0f).Within(1e-4f));

            SimTestHelper.StepSeconds(world, 4.0f);
            Assert.That(playerA.Energy, Is.EqualTo(7.0f).Within(1e-4f));

            SimTestHelper.StepSeconds(world, 10.0f);
            Assert.That(playerA.Energy, Is.EqualTo(10.0f).Within(1e-4f));
        }

        [Test]
        public void Energy_SurgeAt120Seconds_DoublesRegenToOnePerSecond()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            BufferedEventSink sink = new BufferedEventSink(64);
            PlayerData playerA = world.GetPlayer(SimConstants.OwnerA);

            // Step to t = 119.95 s (no surge yet).
            SimTestHelper.StepSeconds(world, 119.95f, sink);
            Assert.IsFalse(world.SurgeActive);

            // Step one tick to hit t = 120.0 s (surge starts).
            sink.Clear();
            world.Step(sink);
            Assert.IsTrue(world.SurgeActive);

            bool sawSurgeEvent = false;
            for (int i = 0; i < sink.Events.Count; i++)
            {
                if (sink.Events[i].Type == MatchEventType.SurgeStarted)
                {
                    sawSurgeEvent = true;
                    break;
                }
            }
            Assert.IsTrue(sawSurgeEvent);

            playerA.Energy = 0f;
            SimTestHelper.StepSeconds(world, 1.0f);
            Assert.That(playerA.Energy, Is.EqualTo(1.0f).Within(1e-4f));
        }

        [Test]
        public void PlayCard_InsufficientEnergy_RejectedWithoutSpendingOrRotating()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            BufferedEventSink sink = new BufferedEventSink(16);
            PlayerData playerA = world.GetPlayer(SimConstants.OwnerA);
            playerA.SetDeckOrder(7, 0, 1, 2, 3, 4, 5, 6); // Warlord (cost 6) in slot 0
            playerA.Energy = 4.5f;

            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 1, 3.0f));
            world.Step(sink);

            Assert.IsTrue(SimTestHelper.HasRejection(sink, CommandRejectReason.NotEnoughEnergy));
            Assert.That(playerA.Hand[0], Is.EqualTo(7));
            Assert.That(playerA.Energy, Is.EqualTo(4.525f).Within(1e-4f));
            Assert.That(world.Units.ActiveCount, Is.EqualTo(0));
        }
    }
}

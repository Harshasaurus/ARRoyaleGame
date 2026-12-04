using NUnit.Framework;
using Lanefront.Sim;

namespace Lanefront.Tests.EditMode
{
    public sealed class MatchRulesTests
    {
        [Test]
        public void Countdown_RejectsCommandsAndStartsRegulationAt3Seconds()
        {
            SimWorld world = new SimWorld(SimTestHelper.CreateCanonicalRules());
            world.StartMatch(1u, 2u, skipCountdown: false);
            BufferedEventSink sink = new BufferedEventSink(32);

            Assert.That(world.Phase, Is.EqualTo(MatchPhase.Countdown));
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 1, 3.0f));
            world.Step(sink);
            Assert.IsTrue(SimTestHelper.HasRejection(sink, CommandRejectReason.WrongPhase));

            SimTestHelper.StepTicks(world, 59, sink); // total 60 ticks = 3.0s
            Assert.That(world.Phase, Is.EqualTo(MatchPhase.Regulation));
        }

        [Test]
        public void SimultaneousBaseZeroHp_ResultsInDraw()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            world.SideTowers[1].Hp = 0f;
            world.SideTowers[3].Hp = 0f;
            world.Bases[SimConstants.OwnerA].Hp = 50f;
            world.Bases[SimConstants.OwnerB].Hp = 50f;

            // Footman A hits Base B (at 15.0 edge), Footman B hits Base A (at 1.0 edge).
            SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 7, 1, 14.5f); // Warlord 180 first hit
            SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 7, 1, 1.5f);

            SimTestHelper.StepSeconds(world, 0.25f);
            Assert.That(world.Phase, Is.EqualTo(MatchPhase.Ended));
            Assert.That(world.WinnerSlot, Is.EqualTo(SimConstants.NoPlayer));
            Assert.That(world.EndReason, Is.EqualTo(MatchEndReason.BaseDestroyed));
        }

        [Test]
        public void SuddenDeath_TriggersOnTieAt180sAndEndsOnFirstDamageDeltaOr60sTimeout()
        {
            // Case 1: Tie at 180s -> SuddenDeath -> 1 hit settles immediately.
            SimWorld worldWin = SimTestHelper.CreateRegulationWorld();
            SimTestHelper.StepSeconds(worldWin, 180.0f);
            Assert.That(worldWin.Phase, Is.EqualTo(MatchPhase.SuddenDeath));
            Assert.IsTrue(worldWin.SurgeActive);

            SimTestHelper.SpawnDirectUnit(worldWin, SimConstants.OwnerA, 0, 1, 14.5f);
            SimTestHelper.StepSeconds(worldWin, 0.25f);
            Assert.That(worldWin.Phase, Is.EqualTo(MatchPhase.Ended));
            Assert.That(worldWin.WinnerSlot, Is.EqualTo(SimConstants.OwnerA));
            Assert.That(worldWin.EndReason, Is.EqualTo(MatchEndReason.SuddenDeathDamage));

            // Case 2: Equal HP through entire 60s Sudden Death -> Draw.
            SimWorld worldDraw = SimTestHelper.CreateRegulationWorld();
            SimTestHelper.StepSeconds(worldDraw, 240.0f);
            Assert.That(worldDraw.Phase, Is.EqualTo(MatchPhase.Ended));
            Assert.That(worldDraw.WinnerSlot, Is.EqualTo(SimConstants.NoPlayer));
            Assert.That(worldDraw.EndReason, Is.EqualTo(MatchEndReason.SuddenDeathTimeoutDraw));
        }

        [Test]
        public void PauseAndEnded_FreezeStateAndIgnorePostEndCommands()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            BufferedEventSink sink = new BufferedEventSink(16);
            int unit = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 0, 1, 3.0f);

            SimTestHelper.StepSeconds(world, 1.0f);
            int tickBeforePause = world.Tick;
            float energyBefore = world.GetPlayer(SimConstants.OwnerA).Energy;
            float posBefore = world.Units.PosS[unit];

            world.SetPaused(PauseReason.TrackingLost, sink);
            Assert.That(world.Phase, Is.EqualTo(MatchPhase.Paused));

            sink.Clear();
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 1, 3.0f));
            SimTestHelper.StepSeconds(world, 2.0f, sink);

            Assert.IsTrue(SimTestHelper.HasRejection(sink, CommandRejectReason.WrongPhase));
            Assert.That(world.Tick, Is.EqualTo(tickBeforePause));
            Assert.That(world.GetPlayer(SimConstants.OwnerA).Energy, Is.EqualTo(energyBefore));
            Assert.That(world.Units.PosS[unit], Is.EqualTo(posBefore));

            world.ResumeFromPause(sink);
            Assert.That(world.Phase, Is.EqualTo(MatchPhase.Regulation));

            // Test Ended ignores commands completely.
            world.Forfeit(SimConstants.OwnerB, MatchEndReason.ForfeitDisconnect, sink);
            Assert.That(world.Phase, Is.EqualTo(MatchPhase.Ended));
            Assert.That(world.WinnerSlot, Is.EqualTo(SimConstants.OwnerA));

            int tickAtEnd = world.Tick;
            sink.Clear();
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 1, 3.0f));
            world.Step(sink);
            Assert.That(sink.Events.Count, Is.EqualTo(0));
            Assert.That(world.Tick, Is.EqualTo(tickAtEnd));
        }

        [Test]
        public void CommandFairness_AlternatesEvenAndOddTickProcessingOrder()
        {
            // Even tick 0 processes Player A first then Player B.
            SimWorld evenWorld = SimTestHelper.CreateRegulationWorld();
            BufferedEventSink evenSink = new BufferedEventSink(8);
            evenWorld.Enqueue(new PlayCardCommand(SimConstants.OwnerB, 0, 1, 12.0f));
            evenWorld.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 1, 4.0f));
            evenWorld.Step(evenSink);

            byte evenFirstSpawner = 255;
            for (int i = 0; i < evenSink.Events.Count; i++)
            {
                if (evenSink.Events[i].Type == MatchEventType.UnitSpawned)
                {
                    evenFirstSpawner = evenSink.Events[i].PlayerSlot;
                    break;
                }
            }
            Assert.That(evenFirstSpawner, Is.EqualTo(SimConstants.OwnerA));

            // Odd tick 1 processes Player B first then Player A.
            SimWorld oddWorld = SimTestHelper.CreateRegulationWorld();
            BufferedEventSink oddSink = new BufferedEventSink(8);
            oddWorld.Step(); // advance to Tick 1
            oddWorld.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 1, 4.0f));
            oddWorld.Enqueue(new PlayCardCommand(SimConstants.OwnerB, 0, 1, 12.0f));
            oddWorld.Step(oddSink);

            byte oddFirstSpawner = 255;
            for (int i = 0; i < oddSink.Events.Count; i++)
            {
                if (oddSink.Events[i].Type == MatchEventType.UnitSpawned)
                {
                    oddFirstSpawner = oddSink.Events[i].PlayerSlot;
                    break;
                }
            }
            Assert.That(oddFirstSpawner, Is.EqualTo(SimConstants.OwnerB));
        }
    }
}

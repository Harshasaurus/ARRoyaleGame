using System;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using Lanefront.Sim;
using Lanefront.Sim.Ai;

namespace Lanefront.Tests.EditMode
{
    public sealed class DeterminismAndAllocationTests
    {
        [Test]
        public void Replay_ScriptedAndAiMatches_ProduceBitIdenticalStateHashes()
        {
            MatchRules rules = SimTestHelper.CreateCanonicalRules();
            List<ReplayCommandEntry> recorded = new List<ReplayCommandEntry>(128);

            AiPlayer aiA = new AiPlayer(SimConstants.OwnerA, AiDifficulty.Normal, rules.TickRateHz, rules.LaneCount);
            AiPlayer aiB = new AiPlayer(SimConstants.OwnerB, AiDifficulty.Hard, rules.TickRateHz, rules.LaneCount);

            ReplayResult liveRun = ReplayRunner.RunSources(
                in rules,
                seedA: 0x51A7E001u,
                seedB: 0x51A7E002u,
                aiA,
                aiB,
                maxTicks: 2400, // 120s dense combat
                recordedCommands: recorded);

            ReplayResult replayA = ReplayRunner.RunRecorded(in rules, 0x51A7E001u, 0x51A7E002u, recorded, maxTicks: 2400);
            ReplayResult replayB = ReplayRunner.RunRecorded(in rules, 0x51A7E001u, 0x51A7E002u, recorded, maxTicks: 2400);

            Assert.That(recorded.Count, Is.GreaterThan(10));
            Assert.That(replayA.StateHash, Is.EqualTo(liveRun.StateHash));
            Assert.That(replayB.StateHash, Is.EqualTo(replayA.StateHash));
            Assert.That(replayA.FinalBaseHpA, Is.EqualTo(liveRun.FinalBaseHpA));
            Assert.That(replayA.FinalBaseHpB, Is.EqualTo(liveRun.FinalBaseHpB));
        }

        [Test]
        public void Replay_ScriptedSixtySecondMatch_ProducesIdenticalHashAcrossRuns()
        {
            MatchRules rules = SimTestHelper.CreateCanonicalRules();
            ReplayCommandEntry[] script =
            {
                new ReplayCommandEntry(10, new PlayCardCommand(SimConstants.OwnerA, 0, 0, 4.0f)),
                new ReplayCommandEntry(10, new PlayCardCommand(SimConstants.OwnerB, 1, 0, 12.0f)),
                new ReplayCommandEntry(80, new PlayCardCommand(SimConstants.OwnerA, 2, 1, 3.5f)),
                new ReplayCommandEntry(120, new PlayCardCommand(SimConstants.OwnerB, 0, 1, 13.0f)),
                new ReplayCommandEntry(240, new PlayCardCommand(SimConstants.OwnerA, 3, 1, 5.0f)),
                new ReplayCommandEntry(280, new PlayCardCommand(SimConstants.OwnerB, 2, 0, 11.5f)),
                new ReplayCommandEntry(600, new PlayCardCommand(SimConstants.OwnerA, 1, 1, 2.5f)),
                new ReplayCommandEntry(620, new PlayCardCommand(SimConstants.OwnerB, 3, 0, 14.0f))
            };

            ReplayResult run1 = ReplayRunner.RunRecorded(in rules, 42u, 84u, script, maxTicks: 1200);
            ReplayResult run2 = ReplayRunner.RunRecorded(in rules, 42u, 84u, script, maxTicks: 1200);

            Assert.That(run1.StateHash, Is.EqualTo(run2.StateHash));
            Assert.That(run1.FinalBaseHpA, Is.EqualTo(run2.FinalBaseHpA));
            Assert.That(run1.FinalBaseHpB, Is.EqualTo(run2.FinalBaseHpB));
        }

        [Test]
        public void Performance_Full180SecondMatch_CompletesUnderTwoSeconds()
        {
            MatchRules rules = SimTestHelper.CreateCanonicalRules();
            AiPlayer aiA = new AiPlayer(SimConstants.OwnerA, AiDifficulty.Normal);
            AiPlayer aiB = new AiPlayer(SimConstants.OwnerB, AiDifficulty.Normal);

            // Warmup JIT
            ReplayRunner.RunSources(in rules, 1u, 2u, aiA, aiB, maxTicks: 200);
            aiA.Reset();
            aiB.Reset();

            Stopwatch sw = Stopwatch.StartNew();
            ReplayResult res = ReplayRunner.RunSources(in rules, 0xA11CEu, 0xB0B0u, aiA, aiB, maxTicks: 3600);
            sw.Stop();

            Assert.That(res.FinalTick, Is.GreaterThan(0));
            Assert.That(sw.Elapsed.TotalMilliseconds, Is.LessThan(2000.0));
        }

        [Test]
        public void Memory_SteppingSimulationInSteadyState_AllocatesZeroBytes()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();

            // Populate both lanes (0 = Left, 1 = Right) with combat, healers, splash mortar, and flyers.
            for (byte lane = 0; lane < 2; lane++)
            {
                SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 3, lane, 4.0f);
                SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 5, lane, 3.0f);
                SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 6, lane, 2.0f);
                SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 1, lane, 9.0f);
                SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 4, lane, 9.5f);
            }

            // Warm up steady-state paths (spawn, deploy, combat, splash, heal, death, card play) so JIT is settled.
            for (int w = 0; w < 80; w++)
            {
                if (w == 0)
                {
                    world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 0, 3.0f));
                    world.Enqueue(new PlayCardCommand(SimConstants.OwnerB, 0, 1, 12.0f));
                }

                world.Step(NullEventSink.Instance);
            }

            long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
            for (int tick = 0; tick < 200; tick++)
            {
                if (tick == 40)
                {
                    world.Enqueue(new PlayCardCommand(SimConstants.OwnerB, 0, 1, 12.0f));
                }

                world.Step(NullEventSink.Instance);
            }
            long allocBytes = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
            Assert.Zero(allocBytes, "200 steady-state simulation ticks must allocate 0 GC bytes.");
        }

        [Test]
        public void Quantization_LaneCoordinateRoundTrip_ErrorLessThanOneMillimeter()
        {
            const float laneLength = 16.0f;
            float maxError = 0f;

            for (int i = 0; i <= 1600; i++)
            {
                float s = i * 0.01f;
                ushort encoded = SimQuantization.EncodeS(s, laneLength);
                float decoded = SimQuantization.DecodeS(encoded, laneLength);
                float err = MathF.Abs(decoded - s);
                if (err > maxError)
                {
                    maxError = err;
                }
            }

            Assert.That(maxError, Is.LessThan(0.001f));
        }
    }
}

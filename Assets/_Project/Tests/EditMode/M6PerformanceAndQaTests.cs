using System;
using System.Collections.Generic;
using System.Diagnostics;
using Lanefront.Data;
using Lanefront.Net;
using Lanefront.Presentation;
using Lanefront.Sim;
using Lanefront.Sim.Ai;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace Lanefront.Tests.EditMode
{
    public sealed class M6PerformanceAndQaTests
    {
        [Test]
        public void Qa_HighUnitDensityAndSpells_ZeroSteadyStateGcAndUnder2MsPerTick()
        {
            MatchConfig cfg = AssetDatabase.LoadAssetAtPath<MatchConfig>("Assets/_Project/Data/MatchConfig.asset");
            Assert.IsNotNull(cfg);
            MatchRules rules = MatchConfigBaker.Bake(cfg);
            var world = new SimWorld(in rules);
            world.StartMatch(0x1111u, 0x2222u, skipCountdown: true,
                deckMaskA: PlayerData.PackDeckMask(new byte[] { 8, 9, 10, 11, 0, 1, 2, 3 }),
                deckMaskB: SimConstants.DefaultDeckMask);

            // Spawn 32 units across both lanes (0 = Left, 1 = Right) including Lancers, Skyraiders, Menders & Mortars.
            for (byte lane = 0; lane < 2; lane++)
            {
                for (int k = 0; k < 4; k++)
                {
                    SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, (byte)(k % 4 == 0 ? 8 : k), lane, 2.0f + k * 0.7f);
                    SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, (byte)(k % 4 == 0 ? 4 : 1), lane, 13.5f - k * 0.7f);
                }
                SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 5, lane, 1.5f);
                SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 6, lane, 1.2f);
                SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 7, lane, 10.5f);
                SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 8, lane, 11.2f);
            }

            // Activate persistent Frost & Rage SpellZones concurrently.
            world.GetPlayer(SimConstants.OwnerA).Energy = 10f;
            world.GetPlayer(SimConstants.OwnerA).SetDeckOrder(8, 9, 10, 11, 0, 1, 2, 3);
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 1, 0, 8.0f)); // Frost
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 2, 1, 8.0f)); // Rage

            // Warmup JIT
            for (int w = 0; w < 20; w++)
            {
                world.Step(NullEventSink.Instance);
            }

            Stopwatch sw = Stopwatch.StartNew();
            long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
            for (int t = 0; t < 200; t++)
            {
                world.Step(NullEventSink.Instance);
            }
            long allocBytes = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
            sw.Stop();

            Assert.Zero(allocBytes, "200 high-density combat+spell sim ticks must allocate 0 GC bytes.");
            double msPerTick = sw.Elapsed.TotalMilliseconds / 200.0;
            Assert.Less(msPerTick, 2.0, $"Sim tick averaged {msPerTick:F3} ms; must stay cleanly below 2.0 ms (20 Hz budget = 50 ms).");
        }

        [Test]
        public void Qa_TwentyMatchAiSoak_DeterminismZeroNaNsAndBitExactReplay()
        {
            MatchConfig cfg = AssetDatabase.LoadAssetAtPath<MatchConfig>("Assets/_Project/Data/MatchConfig.asset");
            Assert.IsNotNull(cfg);
            MatchRules rules = MatchConfigBaker.Bake(cfg);

            int maxTicks = (int)MathF.Ceiling((rules.RegulationSeconds + rules.SuddenDeathSeconds + 1f) * rules.TickRateHz);
            var recorded = new List<ReplayCommandEntry>(128);
            var scratchA = new List<PlayCardCommand>(4);
            var scratchB = new List<PlayCardCommand>(4);

            for (int m = 0; m < 20; m++)
            {
                AiDifficulty diffA = (AiDifficulty)(m % 3);
                AiDifficulty diffB = (AiDifficulty)((m + 1) % 3);
                uint seedA = (uint)(0x10203040u + m * 997u);
                uint seedB = (uint)(0x50607080u + m * 1999u);

                var aiA = new AiPlayer(SimConstants.OwnerA, diffA, rules.TickRateHz, rules.LaneCount);
                var aiB = new AiPlayer(SimConstants.OwnerB, diffB, rules.TickRateHz, rules.LaneCount);
                recorded.Clear();

                ReplayResult sourceRes = ReplayRunner.RunSources(
                    in rules, seedA, seedB, aiA, aiB, maxTicks,
                    recordedCommands: recorded, events: NullEventSink.Instance, skipCountdown: true,
                    scratchA: scratchA, scratchB: scratchB);

                Assert.AreEqual(MatchPhase.Ended, sourceRes.FinalPhase, $"Soak match {m} did not reach Ended.");
                Assert.IsFalse(float.IsNaN(sourceRes.FinalBaseHpA) || float.IsInfinity(sourceRes.FinalBaseHpA));
                Assert.IsFalse(float.IsNaN(sourceRes.FinalBaseHpB) || float.IsInfinity(sourceRes.FinalBaseHpB));

                ReplayResult replayRes = ReplayRunner.RunRecorded(
                    in rules, seedA, seedB, recorded, maxTicks, NullEventSink.Instance, skipCountdown: true);

                Assert.AreEqual(sourceRes.StateHash, replayRes.StateHash, $"Soak match {m} replay hash diverged!");
                Assert.AreEqual(sourceRes.WinnerSlot, replayRes.WinnerSlot);
            }
        }

        [Test]
        public void Qa_NetworkSnapshotCodecAndClientReplica_ZeroSteadyStateGc()
        {
            MatchRules rules = SimTestHelper.CreateCanonicalRules();
            var replica = new ClientReplica(in rules);
            var frame = new SnapshotFrame { Count = 20, Phase = MatchPhase.Regulation, LaneLength = rules.LaneLength, BaseMaxHpA = 3000f, BaseHpA = 3000f, BaseMaxHpB = 3000f, BaseHpB = 3000f, SideTowerMaxHp = 1500f };
            for (int i = 0; i < 20; i++)
            {
                frame.Units[i] = new SnapshotUnit
                {
                    UnitId = (ushort)(i + 1),
                    DefId = (byte)(i % 9),
                    Owner = (byte)(i % 2),
                    Lane = (byte)(i % 2),
                    Layer = UnitLayer.Ground,
                    State = UnitState.Moving,
                    QuantizedS = (ushort)(200 + i * 25),
                    HpRatio = 255
                };
            }
            var decoded = new SnapshotFrame();

            // Warmup writer/reader/replica
            for (int w = 0; w < 10; w++)
            {
                frame.Tick = w * 2;
                frame.ElapsedSeconds = frame.Tick * rules.FixedDt;
                var writer = new FastBufferWriter(512, Allocator.Temp);
                NetworkPacketCodec.WriteSnapshot(ref writer, frame);
                var reader = new FastBufferReader(writer, Allocator.Temp);
                NetworkPacketCodec.ReadSnapshot(ref reader, decoded);
                replica.OnSnapshotReceived(decoded);
                replica.AdvanceFrame(0.016f);
                reader.Dispose();
                writer.Dispose();
            }

            long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
            for (int f = 10; f < 70; f++)
            {
                frame.Tick = f * 2;
                frame.ElapsedSeconds = frame.Tick * rules.FixedDt;
                var writer = new FastBufferWriter(512, Allocator.Temp);
                NetworkPacketCodec.WriteSnapshot(ref writer, frame);
                var reader = new FastBufferReader(writer, Allocator.Temp);
                NetworkPacketCodec.ReadSnapshot(ref reader, decoded);
                replica.OnSnapshotReceived(decoded);
                replica.AdvanceFrame(0.016f);
                reader.Dispose();
                writer.Dispose();
            }
            long allocBytes = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;

            Assert.Zero(allocBytes, "NetworkPacketCodec + ClientReplica with 20 units must allocate 0 GC bytes in steady state.");
        }

        [Test]
        public void Qa_AssetPipeline_All12Cards9UnitsIconsAndAudioValidatedCleanly()
        {
            MatchConfig cfg = AssetDatabase.LoadAssetAtPath<MatchConfig>("Assets/_Project/Data/MatchConfig.asset");
            Assert.IsNotNull(cfg);
            Assert.AreEqual(2, cfg.LaneCount, "MatchConfig must be configured for 2 lanes.");
            Assert.AreEqual(12, cfg.Cards.Length, "MatchConfig must contain all 12 cards.");

            var errors = new List<string>();
            Assert.IsTrue(MatchDataValidator.Validate(cfg, errors), "Validation errors: " + string.Join("; ", errors));

            for (int i = 0; i < 12; i++)
            {
                Sprite icon = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/_Project/Art/UI/CardIcon_{i}.png");
                Assert.IsNotNull(icon, $"Missing CardIcon_{i}.png Sprite asset.");
                Assert.IsNotNull(cfg.Cards[i].Icon, $"Card {i} Icon reference missing on asset.");
            }
        }
    }
}

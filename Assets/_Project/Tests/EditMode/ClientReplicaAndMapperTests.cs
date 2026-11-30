using System;
using System.Collections.Generic;
using Lanefront.Core;
using Lanefront.Data;
using Lanefront.Net;
using Lanefront.Presentation;
using Lanefront.Sim;
using Lanefront.Sim.Ai;
using Lanefront.UI;
using NUnit.Framework;
using UnityEngine;

namespace Lanefront.Tests.EditMode
{
    public sealed class ClientReplicaAndMapperTests
    {
        [Test]
        public void BattlefieldMapper_SimToLocalAndWorldToSim_RoundTripsAtCanonicalScale()
        {
            var root = new GameObject("MapperRoot");
            try
            {
                MatchRules rules = SimTestHelper.CreateCanonicalRules();
                var mapper = new BattlefieldMapper(root.transform, in rules, renderScale: 0.05f);
                mapper.ApplyOriginPose(new Pose(new Vector3(1.25f, 0.75f, -0.4f), Quaternion.Euler(0f, 35f, 0f)));

                Assert.AreEqual(Vector3.zero, mapper.SimToLocal(1, 8.0f));
                Assert.AreEqual(new Vector3(-3.0f, 0f, -8.0f), mapper.SimToLocal(0, 0f));
                Assert.AreEqual(new Vector3(3.0f, 0f, 8.0f), mapper.SimToLocal(2, 16.0f));

                float worldLength = Vector3.Distance(mapper.SimToWorld(1, 0f), mapper.SimToWorld(1, 16.0f));
                Assert.AreEqual(0.80f, worldLength, 1e-4f, "16.0 sim m at 0.05 scale must equal 0.80 m.");

                int[] sampleLanes = { 0, 1, 2 };
                float[] sampleS = { 2.25f, 8.0f, 13.4f };
                for (int i = 0; i < sampleLanes.Length; i++)
                {
                    Vector3 world = mapper.SimToWorld(sampleLanes[i], sampleS[i]);
                    mapper.WorldToSim(world, out int outLane, out float outS);
                    Assert.AreEqual(sampleLanes[i], outLane);
                    Assert.AreEqual(sampleS[i], outS, 0.01f);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ClientReplica_InterpolatesSmoothlyAt150MsDelay()
        {
            MatchRules rules = SimTestHelper.CreateCanonicalRules();
            var replica = new ClientReplica(in rules);

            // Feed snapshots at t = 0.0, 0.1, 0.2, 0.3 seconds with unit moving +2.0 sim m/sec (0.2 per snapshot)
            PushSingleUnitSnapshot(replica, in rules, tick: 0, unitId: 7, s: 2.0f);
            PushSingleUnitSnapshot(replica, in rules, tick: 2, unitId: 7, s: 2.2f);
            PushSingleUnitSnapshot(replica, in rules, tick: 4, unitId: 7, s: 2.4f);
            PushSingleUnitSnapshot(replica, in rules, tick: 6, unitId: 7, s: 2.6f);

            // Advance playback clock to 0.40s -> renderTime = 0.40 - 0.15 = 0.25s (halfway between t=0.2 and t=0.3)
            for (int i = 0; i < 4; i++)
            {
                replica.AdvanceFrame(0.10f);
            }

            Assert.AreEqual(1, replica.UnitCount);
            InterpolatedUnitState state = replica.GetUnit(0);
            Assert.AreEqual(7, state.UnitId);
            Assert.AreEqual(2.5f, state.InterpolatedS, 0.02f);
        }

        [Test]
        public void ClientReplica_ExtrapolatesUpTo250MsCap_ThenFreezes()
        {
            MatchRules rules = SimTestHelper.CreateCanonicalRules();
            var replica = new ClientReplica(in rules);

            PushSingleUnitSnapshot(replica, in rules, tick: 0, unitId: 11, s: 2.0f);
            PushSingleUnitSnapshot(replica, in rules, tick: 2, unitId: 11, s: 2.4f);

            // Advance 600 ms (past 150 ms interp delay + 250 ms extrap cap = 500 ms total since t=0.10)
            for (int i = 0; i < 12; i++)
            {
                replica.AdvanceFrame(0.05f);
            }

            float beforeFreezeS = replica.GetUnit(0).InterpolatedS;
            Assert.AreEqual(3.4f, beforeFreezeS, 0.02f, "ClientReplica should extrapolate cleanly up to 250 ms.");

            for (int i = 0; i < 10; i++)
            {
                replica.AdvanceFrame(0.05f);
            }

            float frozenS = replica.GetUnit(0).InterpolatedS;
            Assert.AreEqual(beforeFreezeS, frozenS, 0.001f, "Extrapolation must freeze after 250 ms window.");
        }

        [Test]
        public void ClientReplica_AppliesReliableSpawnAndDeathImmediatelyBetweenSnapshots()
        {
            MatchRules rules = SimTestHelper.CreateCanonicalRules();
            var replica = new ClientReplica(in rules);

            var snap = new SnapshotFrame
            {
                Tick = 2,
                Phase = MatchPhase.Regulation,
                LaneLength = rules.LaneLength,
                BaseHpA = rules.BaseHp,
                BaseMaxHpA = rules.BaseHp,
                BaseHpB = rules.BaseHp,
                BaseMaxHpB = rules.BaseHp,
                WinnerSlot = SimConstants.NoPlayer,
                Count = 0
            };
            replica.OnSnapshotReceived(snap);
            replica.AdvanceFrame(0.016f);
            Assert.AreEqual(0, replica.UnitCount);

            // Reliable UnitSpawned renders before next 10 Hz snapshot arrives
            replica.OnMatchEvent(new MatchEvent(
                MatchEventType.UnitSpawned, 3, SimConstants.OwnerA, 0, 1, 0, 42, SimConstants.NoTarget, 3.5f, 200f));
            replica.AdvanceFrame(0.016f);

            Assert.AreEqual(1, replica.UnitCount);
            Assert.AreEqual(42, replica.GetUnit(0).UnitId);
            Assert.AreEqual(3.5f, replica.GetUnit(0).InterpolatedS, 0.01f);

            // Reliable UnitDied removes unit immediately even before snapshot leaves ring
            replica.OnMatchEvent(new MatchEvent(
                MatchEventType.UnitDied, 4, SimConstants.OwnerA, 0, 1, 0, 42, SimConstants.NoTarget, 3.6f, 0f));
            replica.AdvanceFrame(0.016f);
            Assert.AreEqual(0, replica.UnitCount);
        }

        [Test]
        public void LocalMatchLinkAndClientReplica_ZeroSteadyStateGcAllocations()
        {
            MatchRules rules = SimTestHelper.CreateCanonicalRules();
            var link = new LocalMatchLink(in rules, AiDifficulty.Easy, 1001u, 2002u, skipCountdown: true);
            var replica = new ClientReplica(in rules);
            replica.Attach(link);

            try
            {
                // Play one unit and warm up buffers for 40 frames
                link.Send(new PlayCardCommand(SimConstants.OwnerA, 0, 1, 3.0f));
                for (int i = 0; i < 40; i++)
                {
                    link.Tick(0.016f);
                    replica.AdvanceFrame(0.016f);
                }

                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 60; i++)
                {
                    link.Tick(0.016f);
                    replica.AdvanceFrame(0.016f);
                }
                long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

                Assert.Zero(allocated, "60 steady-state net+replica frames must allocate 0 GC bytes.");
            }
            finally
            {
                replica.Detach(link);
            }
        }

        [Test]
        public void HudPresenter_ValidatesDeploymentRejectionsAndPauseState()
        {
            var createdObjects = new List<UnityEngine.Object>();
            try
            {
                MatchRules rules = SimTestHelper.CreateCanonicalRules();
                MatchConfig config = ScriptableObject.CreateInstance<MatchConfig>();
                createdObjects.Add(config);
                config.Cards = new CardDefinition[8];
                for (byte i = 0; i < 8; i++)
                {
                    var card = ScriptableObject.CreateInstance<CardDefinition>();
                    card.Id = i;
                    card.DisplayName = "Card" + i;
                    card.Cost = i == 3 ? (byte)6 : (byte)2;
                    config.Cards[i] = card;
                    createdObjects.Add(card);
                }

                bool? pauseState = null;
                byte sentSlot = 255;
                byte sentLane = 255;
                float sentS = -1f;

                var feed = new MatchPresentationFeed();
                feed.Initialize(
                    config,
                    in rules,
                    SimConstants.OwnerA,
                    canPauseLocally: true,
                    sendPlayCard: (slot, lane, s) =>
                    {
                        sentSlot = slot;
                        sentLane = lane;
                        sentS = s;
                    },
                    requestPause: p => pauseState = p,
                    requestForfeit: () => { },
                    requestRematch: () => { });

                var presenter = new HudPresenter(feed);
                var rejects = new List<(PresentationRejectReason reason, string message)>();
                presenter.RejectionFeedback += (_, reason, msg) => rejects.Add((reason, msg));

                // Toggle selection
                presenter.SelectSlot(0);
                Assert.AreEqual(0, presenter.SelectedSlot);
                presenter.SelectSlot(0);
                Assert.AreEqual(-1, presenter.SelectedSlot);

                // During countdown -> WrongPhase
                Assert.IsFalse(presenter.TryDeployAt(0, 1, 3.0f, insideArenaBounds: true));
                Assert.AreEqual(PresentationRejectReason.WrongPhase, rejects[rejects.Count - 1].reason);

                // Enter Regulation with hand [0, 1, 2, 3], Next=4, Energy=4
                feed.ApplyPlayerState(new PlayerSnapshotState(
                    SimConstants.OwnerA,
                    energy: 4.0f,
                    energyMax: 10f,
                    hand0: 0,
                    hand1: 1,
                    hand2: 2,
                    hand3: 3,
                    nextCardId: 4));
                feed.ApplyWorldState(
                    MatchPhase.Regulation, SimConstants.NoPlayer, MatchEndReason.None, false, 1,
                    1f, 0f, 0f, 3000f, 3000f, 3000f, 3000f, 0, 0, 0f, 0f, Vector3.zero);

                // Outside deploy zone -> OutsideDeployZone
                Assert.IsFalse(presenter.TryDeployAt(0, 1, 10.5f, insideArenaBounds: true));
                Assert.AreEqual(PresentationRejectReason.OutsideDeployZone, rejects[rejects.Count - 1].reason);

                // Slot 3 costs 6 while Energy == 4 -> NotEnoughEnergy
                Assert.IsFalse(presenter.TryDeployAt(3, 1, 3.5f, insideArenaBounds: true));
                Assert.AreEqual(PresentationRejectReason.NotEnoughEnergy, rejects[rejects.Count - 1].reason);

                // Valid deploy emits PlayCard
                Assert.IsTrue(presenter.TryDeployAt(0, 2, 4.5f, insideArenaBounds: true));
                Assert.AreEqual(0, sentSlot);
                Assert.AreEqual(2, sentLane);
                Assert.AreEqual(4.5f, sentS, 1e-4f);

                // Pause & Resume callbacks
                presenter.TogglePause();
                Assert.IsTrue(presenter.PauseMenuOpen);
                Assert.AreEqual(true, pauseState);
                presenter.ResumeGame();
                Assert.IsFalse(presenter.PauseMenuOpen);
                Assert.AreEqual(false, pauseState);

                // All documented rejection messages must map to non-empty distinct UI strings
                foreach (PresentationRejectReason r in Enum.GetValues(typeof(PresentationRejectReason)))
                {
                    if (r != PresentationRejectReason.None)
                    {
                        Assert.IsFalse(string.IsNullOrWhiteSpace(HudPresenter.GetRejectionMessage(r)));
                    }
                }

                presenter.Dispose();
            }
            finally
            {
                for (int i = 0; i < createdObjects.Count; i++)
                {
                    UnityEngine.Object.DestroyImmediate(createdObjects[i]);
                }
            }
        }

        static void PushSingleUnitSnapshot(ClientReplica replica, in MatchRules rules, int tick, ushort unitId, float s)
        {
            var snap = new SnapshotFrame
            {
                Tick = tick,
                Phase = MatchPhase.Regulation,
                LaneLength = rules.LaneLength,
                BaseHpA = rules.BaseHp,
                BaseMaxHpA = rules.BaseHp,
                BaseHpB = rules.BaseHp,
                BaseMaxHpB = rules.BaseHp,
                WinnerSlot = SimConstants.NoPlayer,
                Count = 1
            };
            snap.Units[0] = new SnapshotUnit
            {
                UnitId = unitId,
                DefId = 0,
                Owner = SimConstants.OwnerA,
                Lane = 1,
                Layer = UnitLayer.Ground,
                State = UnitState.Moving,
                QuantizedS = SimQuantization.EncodeS(s, rules.LaneLength),
                HpRatio = 255
            };
            replica.OnSnapshotReceived(snap);
        }
    }
}

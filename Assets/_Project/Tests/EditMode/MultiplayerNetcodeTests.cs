using Lanefront.Net;
using Lanefront.Sim;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Lanefront.Tests.EditMode
{
    public sealed class MultiplayerNetcodeTests
    {
        [Test]
        public void RoomCodeCodec_EncodesAndDecodesIpv4WithCrockfordNormalization()
        {
            string code = RoomCodeCodec.EncodeIpv4("192.168.43.1");
            Assert.AreEqual(7, code.Length);

            Assert.IsTrue(RoomCodeCodec.TryDecodeLanCode(code, out string decodedIp));
            Assert.AreEqual("192.168.43.1", decodedIp);

            // Hyphens, whitespace, lowercase, and visually ambiguous O/I/L map cleanly
            string noisy = " " + code.ToLowerInvariant().Insert(3, "-").Replace('0', 'o').Replace('1', 'l') + " ";
            Assert.AreEqual(RoomCodeKind.DirectLanCode, RoomCodeCodec.ParseJoinInput(noisy, out string normalizedIp, out ushort port));
            Assert.AreEqual("192.168.43.1", normalizedIp);
            Assert.AreEqual(RoomCodeCodec.DefaultLanPort, port);
        }

        [Test]
        public void RoomCodeCodec_ParsesDirectIpPortAndRelayCodesAccurately()
        {
            Assert.AreEqual(RoomCodeKind.DirectIpPort, RoomCodeCodec.ParseJoinInput("10.0.0.42:8899", out string ip, out ushort port));
            Assert.AreEqual("10.0.0.42", ip);
            Assert.AreEqual(8899, port);

            Assert.AreEqual(RoomCodeKind.DirectIpPort, RoomCodeCodec.ParseJoinInput("192.168.1.5", out ip, out port));
            Assert.AreEqual("192.168.1.5", ip);
            Assert.AreEqual(RoomCodeCodec.DefaultLanPort, port);

            Assert.AreEqual(RoomCodeKind.RelayCode, RoomCodeCodec.ParseJoinInput("ab-3k9z", out string relay, out _));
            Assert.AreEqual("AB3K9Z", relay);

            Assert.AreEqual(RoomCodeKind.Invalid, RoomCodeCodec.ParseJoinInput("999.999.1.1", out _, out _));
        }

        [Test]
        public void NetworkPacketCodec_RoundTripsAllMessagesCorrectly()
        {
            var writer = new FastBufferWriter(256, Allocator.Temp);
            try
            {
                // 1. PlayCard + Host authoritative slot override
                var cmd = new PlayCardCommand(SimConstants.OwnerA, 2, 1, 13.75f);
                NetworkPacketCodec.WritePlayCard(ref writer, in cmd);

                // 2. Control
                NetworkPacketCodec.WriteControl(ref writer, NetControlType.StartMatch, 0x11223344u, 0x55667788u, flag: true);

                // 3. PlayerState
                var ps = new PlayerSnapshotState(SimConstants.OwnerB, 6.25f, 10f, 2, 4, 5, 7, 1);
                NetworkPacketCodec.WritePlayerState(ref writer, in ps);

                // 4. MatchEvent
                var ev = new MatchEvent(MatchEventType.UnitSpawned, 42, SimConstants.OwnerB, 3, 2, 0, 14, 0, 14.5f, 150f);
                NetworkPacketCodec.WriteMatchEvent(ref writer, in ev);

                var reader = new FastBufferReader(writer, Allocator.Temp);
                try
                {
                    PlayCardCommand outCmd = NetworkPacketCodec.ReadPlayCard(ref reader, SimConstants.OwnerB);
                    Assert.AreEqual(SimConstants.OwnerB, outCmd.PlayerSlot);
                    Assert.AreEqual(2, outCmd.SlotIndex);
                    Assert.AreEqual(1, outCmd.Lane);
                    Assert.AreEqual(13.75f, outCmd.DeployS, 0.0001f);

                    NetworkPacketCodec.ReadControl(ref reader, out NetControlType action, out uint sA, out uint sB, out bool flag);
                    Assert.AreEqual(NetControlType.StartMatch, action);
                    Assert.AreEqual(0x11223344u, sA);
                    Assert.AreEqual(0x55667788u, sB);
                    Assert.IsTrue(flag);

                    PlayerSnapshotState outPs = NetworkPacketCodec.ReadPlayerState(ref reader);
                    Assert.AreEqual(SimConstants.OwnerB, outPs.PlayerSlot);
                    Assert.AreEqual(6.25f, outPs.Energy, 0.0001f);
                    Assert.AreEqual(1, outPs.NextCardId);
                    Assert.AreEqual(5, outPs.Hand2);

                    MatchEvent outEv = NetworkPacketCodec.ReadMatchEvent(ref reader);
                    Assert.AreEqual(MatchEventType.UnitSpawned, outEv.Type);
                    Assert.AreEqual(42, outEv.Tick);
                    Assert.AreEqual(SimConstants.OwnerB, outEv.PlayerSlot);
                    Assert.AreEqual(14, outEv.UnitId);
                    Assert.AreEqual(150f, outEv.Value, 0.0001f);
                }
                finally
                {
                    reader.Dispose();
                }
            }
            finally
            {
                writer.Dispose();
            }
        }

        [Test]
        public void NetworkPacketCodec_SnapshotEncodeDecode_AllocatesZeroManagedBytes()
        {
            MatchRules rules = SimTestHelper.CreateCanonicalRules();
            var src = new SnapshotFrame();
            var dst = new SnapshotFrame();

            src.Tick = 123;
            src.ElapsedSeconds = 6.15f;
            src.Phase = MatchPhase.Regulation;
            src.BaseHpA = 2850f;
            src.BaseMaxHpA = 3000f;
            src.BaseHpB = 2700f;
            src.BaseMaxHpB = 3000f;
            src.SideTowerMaxHp = 1500f;
            src.LeftTowerHpA = 1220f;
            src.RightTowerHpA = 1500f;
            src.LeftTowerHpB = 980f;
            src.RightTowerHpB = 1410f;
            src.LaneLength = rules.LaneLength;
            src.Count = 4;
            for (int i = 0; i < src.Count; i++)
            {
                src.Units[i] = new SnapshotUnit
                {
                    UnitId = (ushort)(i + 1),
                    DefId = (byte)i,
                    Owner = (byte)(i % 2),
                    Lane = (byte)(i % 2),
                    Layer = UnitLayer.Ground,
                    State = UnitState.Moving,
                    QuantizedS = (ushort)(200 + i * 50),
                    HpRatio = 220
                };
            }

            // Warm up buffer, Unity allocator slabs, and Mono JIT paths cleanly across multiple iterations
            for (int warm = 0; warm < 5; warm++)
            {
                var writer = new FastBufferWriter(256, Allocator.Temp);
                try
                {
                    NetworkPacketCodec.WriteSnapshot(ref writer, src);
                    var reader = new FastBufferReader(writer, Allocator.Temp);
                    try
                    {
                        NetworkPacketCodec.ReadSnapshot(ref reader, dst);
                    }
                    finally
                    {
                        reader.Dispose();
                    }
                }
                finally
                {
                    writer.Dispose();
                }
            }

            long beforeBytes = System.GC.GetAllocatedBytesForCurrentThread();
            for (int iter = 0; iter < 10; iter++)
            {
                var w = new FastBufferWriter(256, Allocator.Temp);
                try
                {
                    NetworkPacketCodec.WriteSnapshot(ref w, src);
                    var r = new FastBufferReader(w, Allocator.Temp);
                    try
                    {
                        NetworkPacketCodec.ReadSnapshot(ref r, dst);
                    }
                    finally
                    {
                        r.Dispose();
                    }
                }
                finally
                {
                    w.Dispose();
                }
            }
            long allocBytes = System.GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
            Assert.Zero(allocBytes, "NetworkPacketCodec snapshot encode/decode must allocate 0 managed GC bytes.");

            Assert.AreEqual(src.Tick, dst.Tick);
            Assert.AreEqual(src.Count, dst.Count);
            Assert.AreEqual(src.LeftTowerHpA, dst.LeftTowerHpA);
            Assert.AreEqual(src.RightTowerHpB, dst.RightTowerHpB);
            Assert.AreEqual(src.Units[3].UnitId, dst.Units[3].UnitId);
            Assert.AreEqual(src.Units[3].QuantizedS, dst.Units[3].QuantizedS);
        }

        [Test]
        public void LanRoomDiscovery_ParsesBeaconsAndDiscoversLoopbackHostRoom()
        {
            Assert.IsTrue(LanRoomDiscovery.TryParseBeacon("LFR1|30AG086|1|7777", "192.168.43.1", out var parsed));
            Assert.AreEqual("30AG086", parsed.RoomCode);
            Assert.AreEqual("192.168.43.1", parsed.HostIp);
            Assert.AreEqual(7777, parsed.Port);
            Assert.IsTrue(parsed.UseArArena);

            Assert.IsFalse(LanRoomDiscovery.TryParseBeacon("INVALID|123", "192.168.43.1", out _));

            using var hostDisc = new LanRoomDiscovery(17888, filterSelfCode: false);
            using var clientDisc = new LanRoomDiscovery(17888, filterSelfCode: false);

            clientDisc.StartScanning();
            hostDisc.SetAdvertising(true, "30AG086", 7777, useArArena: true);

            for (int i = 0; i < 15 && clientDisc.DiscoveredRooms.Count == 0; i++)
            {
                System.Threading.Thread.Sleep(25);
                hostDisc.Tick();
                clientDisc.Tick();
            }

            Assert.AreEqual(1, clientDisc.DiscoveredRooms.Count, "Client discovery must auto-detect advertised LAN room.");
            Assert.AreEqual("30AG086", clientDisc.DiscoveredRooms[0].RoomCode);
            Assert.IsTrue(clientDisc.DiscoveredRooms[0].UseArArena);

            clientDisc.RefreshScan(clearExisting: true);
            Assert.AreEqual(0, clientDisc.DiscoveredRooms.Count, "RefreshScan must clear stale rooms before re-probing.");

            for (int i = 0; i < 15 && clientDisc.DiscoveredRooms.Count == 0; i++)
            {
                System.Threading.Thread.Sleep(25);
                hostDisc.Tick();
                clientDisc.Tick();
            }

            Assert.AreEqual(1, clientDisc.DiscoveredRooms.Count, "Host probe/beacon must repopulate room list after refresh.");
        }

        [Test]
        public void LastMatchReplayStore_RoundTripsCommandsAndCustomDeckMasks()
        {
            uint customMask = PlayerData.PackDeckMask(new byte[] { 8, 9, 10, 11, 0, 1, 2, 3 });
            var original = new ReplayRecord
            {
                SeedA = 0xCAFEBABEu,
                SeedB = 0xDEADBEEFu,
                DeckMaskA = customMask,
                DeckMaskB = SimConstants.DefaultDeckMask
            };
            original.Entries.Add(new ReplayCommandEntry(12, new PlayCardCommand(SimConstants.OwnerA, 0, 1, 11.5f)));
            original.Entries.Add(new ReplayCommandEntry(45, new PlayCardCommand(SimConstants.OwnerB, 2, 0, 12.0f)));

            byte[] blob = LastMatchReplayStore.ToBytes(original);
            Assert.IsTrue(LastMatchReplayStore.TryFromBytes(blob, out ReplayRecord parsed));
            Assert.AreEqual(original.SeedA, parsed.SeedA);
            Assert.AreEqual(original.SeedB, parsed.SeedB);
            Assert.AreEqual(customMask, parsed.DeckMaskA);
            Assert.AreEqual(original.Entries.Count, parsed.Entries.Count);
            Assert.AreEqual(45, parsed.Entries[1].Tick);
            Assert.AreEqual(12.0f, parsed.Entries[1].Command.DeployS, 1e-4f);
        }
    }
}

using Lanefront.Sim;
using Unity.Collections;
using Unity.Netcode;

namespace Lanefront.Net
{
    public enum NetControlType : byte
    {
        None = 0,
        Forfeit = 1,
        RequestRematch = 2,
        RequestInitialSync = 3,
        StartMatch = 4,
        ArenaAnchored = 5,
        AcceptRematch = 6,
        DeclineRematch = 7,
        ReturnToLobby = 8,
        Emote = 9,
        ClientDeckMask = 10,
    }

    /// <summary>Zero-GC binary encoder/decoder over NGO FastBufferWriter/FastBufferReader for M4 match traffic.</summary>
    public static class NetworkPacketCodec
    {
        public const string MsgCommand = "LF_Cmd";
        public const string MsgControl = "LF_Ctrl";
        public const string MsgSnapshot = "LF_Snap";
        public const string MsgPlayerState = "LF_PState";
        public const string MsgMatchEvent = "LF_Event";
        public const string MsgMatchStart = "LF_Start";

        public static void WritePlayCard(ref FastBufferWriter writer, in PlayCardCommand cmd)
        {
            writer.WriteValueSafe(cmd.SlotIndex);
            writer.WriteValueSafe(cmd.Lane);
            writer.WriteValueSafe(cmd.DeployS);
        }

        public static PlayCardCommand ReadPlayCard(ref FastBufferReader reader, byte authoritativeOwnerSlot)
        {
            reader.ReadValueSafe(out byte slotIndex);
            reader.ReadValueSafe(out byte lane);
            reader.ReadValueSafe(out float deployS);
            return new PlayCardCommand(authoritativeOwnerSlot, slotIndex, lane, deployS);
        }

        public static void WriteControl(ref FastBufferWriter writer, NetControlType action, uint seedA = 0u, uint seedB = 0u, bool flag = false)
        {
            writer.WriteValueSafe((byte)action);
            writer.WriteValueSafe(seedA);
            writer.WriteValueSafe(seedB);
            writer.WriteValueSafe((byte)(flag ? 1 : 0));
        }

        public static void ReadControl(ref FastBufferReader reader, out NetControlType action, out uint seedA, out uint seedB, out bool flag)
        {
            reader.ReadValueSafe(out byte raw);
            reader.ReadValueSafe(out seedA);
            reader.ReadValueSafe(out seedB);
            reader.ReadValueSafe(out byte flagByte);
            action = (NetControlType)raw;
            flag = flagByte != 0;
        }

        public static void WriteSnapshot(ref FastBufferWriter writer, SnapshotFrame frame)
        {
            writer.WriteValueSafe(frame.Tick);
            writer.WriteValueSafe(frame.ElapsedSeconds);
            writer.WriteValueSafe(frame.SuddenDeathElapsedSeconds);
            writer.WriteValueSafe(frame.CountdownRemaining);
            writer.WriteValueSafe((byte)frame.Phase);
            writer.WriteValueSafe((byte)frame.PauseReason);
            writer.WriteValueSafe((byte)frame.EndReason);
            writer.WriteValueSafe(frame.WinnerSlot);
            writer.WriteValueSafe((byte)(frame.SurgeActive ? 1 : 0));
            writer.WriteValueSafe(frame.BaseHpA);
            writer.WriteValueSafe(frame.BaseMaxHpA);
            writer.WriteValueSafe(frame.BaseHpB);
            writer.WriteValueSafe(frame.BaseMaxHpB);
            writer.WriteValueSafe(frame.SideTowerMaxHp);
            writer.WriteValueSafe(frame.LeftTowerHpA);
            writer.WriteValueSafe(frame.RightTowerHpA);
            writer.WriteValueSafe(frame.LeftTowerHpB);
            writer.WriteValueSafe(frame.RightTowerHpB);
            byte awakeFlags = (byte)((frame.KingAwakeA ? 1 : 0) | (frame.KingAwakeB ? 2 : 0));
            writer.WriteValueSafe(awakeFlags);
            writer.WriteValueSafe(frame.LaneLength);

            byte count = (byte)UnityEngine.Mathf.Clamp(frame.Count, 0, frame.Units.Length);
            writer.WriteValueSafe(count);

            for (int i = 0; i < count; i++)
            {
                SnapshotUnit u = frame.Units[i];
                writer.WriteValueSafe(u.UnitId);
                writer.WriteValueSafe(u.DefId);
                writer.WriteValueSafe(u.Owner);
                writer.WriteValueSafe(u.Lane);
                writer.WriteValueSafe((byte)u.Layer);
                writer.WriteValueSafe((byte)u.State);
                writer.WriteValueSafe(u.QuantizedS);
                writer.WriteValueSafe(u.HpRatio);
            }
        }

        public static void ReadSnapshot(ref FastBufferReader reader, SnapshotFrame dst)
        {
            reader.ReadValueSafe(out int tick);
            reader.ReadValueSafe(out float elapsed);
            reader.ReadValueSafe(out float sdElapsed);
            reader.ReadValueSafe(out float countdown);
            reader.ReadValueSafe(out byte phase);
            reader.ReadValueSafe(out byte pauseReason);
            reader.ReadValueSafe(out byte endReason);
            reader.ReadValueSafe(out byte winnerSlot);
            reader.ReadValueSafe(out byte surgeByte);
            reader.ReadValueSafe(out float baseHpA);
            reader.ReadValueSafe(out float baseMaxHpA);
            reader.ReadValueSafe(out float baseHpB);
            reader.ReadValueSafe(out float baseMaxHpB);
            reader.ReadValueSafe(out float sideTowerMaxHp);
            reader.ReadValueSafe(out float leftHpA);
            reader.ReadValueSafe(out float rightHpA);
            reader.ReadValueSafe(out float leftHpB);
            reader.ReadValueSafe(out float rightHpB);
            reader.ReadValueSafe(out byte awakeFlags);
            reader.ReadValueSafe(out float laneLength);
            reader.ReadValueSafe(out byte count);

            dst.Tick = tick;
            dst.ElapsedSeconds = elapsed;
            dst.SuddenDeathElapsedSeconds = sdElapsed;
            dst.CountdownRemaining = countdown;
            dst.Phase = (MatchPhase)phase;
            dst.PauseReason = (PauseReason)pauseReason;
            dst.EndReason = (MatchEndReason)endReason;
            dst.WinnerSlot = winnerSlot;
            dst.SurgeActive = surgeByte != 0;
            dst.BaseHpA = baseHpA;
            dst.BaseMaxHpA = baseMaxHpA;
            dst.BaseHpB = baseHpB;
            dst.BaseMaxHpB = baseMaxHpB;
            dst.SideTowerMaxHp = sideTowerMaxHp;
            dst.LeftTowerHpA = leftHpA;
            dst.RightTowerHpA = rightHpA;
            dst.LeftTowerHpB = leftHpB;
            dst.RightTowerHpB = rightHpB;
            dst.KingAwakeA = (awakeFlags & 1) != 0;
            dst.KingAwakeB = (awakeFlags & 2) != 0;
            dst.LaneLength = laneLength;
            dst.Count = count <= dst.Units.Length ? count : dst.Units.Length;

            for (int i = 0; i < dst.Count; i++)
            {
                reader.ReadValueSafe(out ushort unitId);
                reader.ReadValueSafe(out byte defId);
                reader.ReadValueSafe(out byte owner);
                reader.ReadValueSafe(out byte lane);
                reader.ReadValueSafe(out byte layer);
                reader.ReadValueSafe(out byte state);
                reader.ReadValueSafe(out ushort qS);
                reader.ReadValueSafe(out byte hpRatio);

                dst.Units[i] = new SnapshotUnit
                {
                    UnitId = unitId,
                    DefId = defId,
                    Owner = owner,
                    Lane = lane,
                    Layer = (UnitLayer)layer,
                    State = (UnitState)state,
                    QuantizedS = qS,
                    HpRatio = hpRatio,
                };
            }
        }

        public static void WritePlayerState(ref FastBufferWriter writer, in PlayerSnapshotState ps)
        {
            writer.WriteValueSafe(ps.PlayerSlot);
            writer.WriteValueSafe(ps.Energy);
            writer.WriteValueSafe(ps.EnergyMax);
            writer.WriteValueSafe(ps.Hand0);
            writer.WriteValueSafe(ps.Hand1);
            writer.WriteValueSafe(ps.Hand2);
            writer.WriteValueSafe(ps.Hand3);
            writer.WriteValueSafe(ps.NextCardId);
        }

        public static PlayerSnapshotState ReadPlayerState(ref FastBufferReader reader)
        {
            reader.ReadValueSafe(out byte slot);
            reader.ReadValueSafe(out float energy);
            reader.ReadValueSafe(out float energyMax);
            reader.ReadValueSafe(out byte h0);
            reader.ReadValueSafe(out byte h1);
            reader.ReadValueSafe(out byte h2);
            reader.ReadValueSafe(out byte h3);
            reader.ReadValueSafe(out byte nextId);
            return new PlayerSnapshotState(slot, energy, energyMax, h0, h1, h2, h3, nextId);
        }

        public static void WriteMatchEvent(ref FastBufferWriter writer, in MatchEvent ev)
        {
            writer.WriteValueSafe((byte)ev.Type);
            writer.WriteValueSafe(ev.Tick);
            writer.WriteValueSafe(ev.PlayerSlot);
            writer.WriteValueSafe(ev.CardOrDefId);
            writer.WriteValueSafe(ev.Lane);
            writer.WriteValueSafe(ev.SubReason);
            writer.WriteValueSafe(ev.UnitId);
            writer.WriteValueSafe(ev.TargetId);
            writer.WriteValueSafe(ev.PosS);
            writer.WriteValueSafe(ev.Value);
        }

        public static MatchEvent ReadMatchEvent(ref FastBufferReader reader)
        {
            reader.ReadValueSafe(out byte type);
            reader.ReadValueSafe(out int tick);
            reader.ReadValueSafe(out byte playerSlot);
            reader.ReadValueSafe(out byte cardOrDefId);
            reader.ReadValueSafe(out byte lane);
            reader.ReadValueSafe(out byte subReason);
            reader.ReadValueSafe(out ushort unitId);
            reader.ReadValueSafe(out ushort targetId);
            reader.ReadValueSafe(out float posS);
            reader.ReadValueSafe(out float value);
            return new MatchEvent((MatchEventType)type, tick, playerSlot, cardOrDefId, lane, subReason, unitId, targetId, posS, value);
        }
    }
}

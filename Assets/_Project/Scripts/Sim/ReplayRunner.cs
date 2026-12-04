using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Lanefront.Sim
{
    /// <summary>Deterministic headless match runner and 64-bit FNV-1a world state hasher.</summary>
    public static class ReplayRunner
    {
        [StructLayout(LayoutKind.Explicit)]
        struct FloatIntUnion
        {
            [FieldOffset(0)] public float FloatValue;
            [FieldOffset(0)] public uint UIntValue;
        }

        const ulong FnvOffsetBasis = 14695981039346656037UL;
        const ulong FnvPrime = 1099511628211UL;

        /// <summary>Computes a deterministic 64-bit FNV-1a hash of the entire simulation state.</summary>
        public static ulong ComputeStateHash(SimWorld world)
        {
            ulong h = FnvOffsetBasis;

            h = HashUInt(h, world.Rules.RulesHash);
            h = HashByte(h, (byte)world.Phase);
            h = HashByte(h, (byte)world.PauseReason);
            h = HashByte(h, (byte)world.EndReason);
            h = HashByte(h, world.WinnerSlot);
            h = HashByte(h, world.SurgeActive ? (byte)1 : (byte)0);
            h = HashInt(h, world.Tick);
            h = HashFloat(h, world.CountdownRemaining);
            h = HashFloat(h, world.ElapsedMatchSeconds);
            h = HashFloat(h, world.SuddenDeathElapsedSeconds);

            for (int b = 0; b < world.Bases.Length; b++)
            {
                ref BaseData bd = ref world.Bases[b];
                h = HashByte(h, bd.Owner);
                h = HashByte(h, bd.IsAwake ? (byte)1 : (byte)0);
                h = HashFloat(h, bd.PosS);
                h = HashFloat(h, bd.Hp);
                h = HashFloat(h, bd.TurretCooldown);
                h = HashUShort(h, bd.TargetId);
            }

            for (int t = 0; t < world.SideTowers.Length; t++)
            {
                ref BaseData st = ref world.SideTowers[t];
                h = HashByte(h, st.Owner);
                h = HashByte(h, st.Lane);
                h = HashFloat(h, st.PosS);
                h = HashFloat(h, st.Hp);
                h = HashFloat(h, st.TurretCooldown);
                h = HashUShort(h, st.TargetId);
            }

            for (byte p = 0; p < SimConstants.PlayerCount; p++)
            {
                PlayerData pd = world.GetPlayer(p);
                h = HashFloat(h, pd.Energy);
                for (int s = 0; s < SimConstants.HandSize; s++)
                {
                    h = HashByte(h, pd.Hand[s]);
                }

                for (int q = 0; q < SimConstants.WaitQueueSize; q++)
                {
                    h = HashByte(h, pd.GetWaitQueueCard(q));
                }
            }

            UnitStore units = world.Units;
            h = HashInt(h, units.ActiveCount);
            for (int i = 0; i < units.ActiveCount; i++)
            {
                int slot = units.ActiveSlots[i];
                h = HashUShort(h, units.UnitId[slot]);
                h = HashByte(h, units.Owner[slot]);
                h = HashByte(h, units.DefId[slot]);
                h = HashByte(h, units.Lane[slot]);
                h = HashByte(h, (byte)units.State[slot]);
                h = HashFloat(h, units.PosS[slot]);
                h = HashFloat(h, units.Hp[slot]);
                h = HashFloat(h, units.DeployRemaining[slot]);
                h = HashFloat(h, units.Cooldown[slot]);
                h = HashFloat(h, units.HealCooldown[slot]);
                h = HashUShort(h, units.TargetId[slot]);
                h = HashUShort(h, units.LastHitTargetId[slot]);
            }

            return h;
        }

        /// <summary>Replays a pre-recorded command sequence from tick 0 and returns final state summary.</summary>
        public static ReplayResult RunRecorded(
            in MatchRules rules,
            uint seedA,
            uint seedB,
            IReadOnlyList<ReplayCommandEntry> commands,
            int maxTicks,
            IEventSink events = null,
            bool skipCountdown = true)
        {
            SimWorld world = new SimWorld(in rules);
            world.StartMatch(seedA, seedB, skipCountdown);
            return ContinueRecorded(world, commands, maxTicks, events);
        }

        /// <summary>Replays a pre-recorded command sequence on an already-initialized SimWorld.</summary>
        public static ReplayResult ContinueRecorded(
            SimWorld world,
            IReadOnlyList<ReplayCommandEntry> commands,
            int maxTicks,
            IEventSink events = null)
        {
            IEventSink sink = events ?? NullEventSink.Instance;
            int cmdCursor = 0;
            int cmdCount = commands != null ? commands.Count : 0;

            for (int step = 0; step < maxTicks && world.Phase != MatchPhase.Ended; step++)
            {
                while (cmdCursor < cmdCount && commands[cmdCursor].Tick <= world.Tick)
                {
                    world.Enqueue(commands[cmdCursor].Command);
                    cmdCursor++;
                }

                world.Step(sink);
            }

            return BuildResult(world);
        }

        /// <summary>Executes a headless match driven by two ICommandSource instances and optionally records commands.</summary>
        public static ReplayResult RunSources(
            in MatchRules rules,
            uint seedA,
            uint seedB,
            ICommandSource sourceA,
            ICommandSource sourceB,
            int maxTicks,
            List<ReplayCommandEntry> recordedCommands = null,
            IEventSink events = null,
            bool skipCountdown = true,
            List<PlayCardCommand> scratchA = null,
            List<PlayCardCommand> scratchB = null)
        {
            SimWorld world = new SimWorld(in rules);
            world.StartMatch(seedA, seedB, skipCountdown);

            IEventSink sink = events ?? NullEventSink.Instance;
            List<PlayCardCommand> bufA = scratchA ?? new List<PlayCardCommand>(4);
            List<PlayCardCommand> bufB = scratchB ?? new List<PlayCardCommand>(4);

            for (int step = 0; step < maxTicks && world.Phase != MatchPhase.Ended; step++)
            {
                int tickBefore = world.Tick;
                bufA.Clear();
                bufB.Clear();

                sourceA?.CollectCommands(world, tickBefore, bufA);
                sourceB?.CollectCommands(world, tickBefore, bufB);

                for (int i = 0; i < bufA.Count; i++)
                {
                    PlayCardCommand cmd = bufA[i];
                    world.Enqueue(in cmd);
                    recordedCommands?.Add(new ReplayCommandEntry(tickBefore, in cmd));
                }

                for (int i = 0; i < bufB.Count; i++)
                {
                    PlayCardCommand cmd = bufB[i];
                    world.Enqueue(in cmd);
                    recordedCommands?.Add(new ReplayCommandEntry(tickBefore, in cmd));
                }

                world.Step(sink);
            }

            return BuildResult(world);
        }

        static ReplayResult BuildResult(SimWorld world)
        {
            return new ReplayResult(
                world.Phase,
                world.WinnerSlot,
                world.EndReason,
                world.Tick,
                world.Bases[SimConstants.OwnerA].Hp,
                world.Bases[SimConstants.OwnerB].Hp,
                ComputeStateHash(world));
        }

        static ulong HashByte(ulong h, byte value)
        {
            h ^= value;
            h *= FnvPrime;
            return h;
        }

        static ulong HashUShort(ulong h, ushort value)
        {
            h = HashByte(h, (byte)(value & 0xFF));
            h = HashByte(h, (byte)((value >> 8) & 0xFF));
            return h;
        }

        static ulong HashInt(ulong h, int value)
        {
            return HashUInt(h, (uint)value);
        }

        static ulong HashUInt(ulong h, uint value)
        {
            h = HashByte(h, (byte)(value & 0xFF));
            h = HashByte(h, (byte)((value >> 8) & 0xFF));
            h = HashByte(h, (byte)((value >> 16) & 0xFF));
            h = HashByte(h, (byte)((value >> 24) & 0xFF));
            return h;
        }

        static ulong HashFloat(ulong h, float value)
        {
            FloatIntUnion u = default;
            // Canonicalize -0.0f to +0.0f so equivalent values never diverge hashes.
            u.FloatValue = value == 0f ? 0f : value;
            return HashUInt(h, u.UIntValue);
        }
    }
}

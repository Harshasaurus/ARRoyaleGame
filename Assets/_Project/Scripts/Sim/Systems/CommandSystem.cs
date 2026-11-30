using System;

namespace Lanefront.Sim.Systems
{
    /// <summary>Drains player command queues with alternating even/odd fairness, validates, and spawns units.</summary>
    public sealed class CommandSystem : ISimSystem
    {
        /// <summary>Executes queued commands for both players on the current tick.</summary>
        public void Execute(SimWorld world, IEventSink events)
        {
            // Even ticks process A then B; odd ticks process B then A so simultaneous actions are unbiased.
            bool aFirst = (world.Tick & 1) == 0;
            if (aFirst)
            {
                DrainPlayerQueue(world, SimConstants.OwnerA, events);
                DrainPlayerQueue(world, SimConstants.OwnerB, events);
            }
            else
            {
                DrainPlayerQueue(world, SimConstants.OwnerB, events);
                DrainPlayerQueue(world, SimConstants.OwnerA, events);
            }
        }

        static void DrainPlayerQueue(SimWorld world, byte playerSlot, IEventSink events)
        {
            int count = world.GetPendingCommandCount(playerSlot);
            for (int i = 0; i < count; i++)
            {
                PlayCardCommand cmd = world.GetPendingCommand(playerSlot, i);
                ProcessCommand(world, playerSlot, in cmd, events);
            }

            world.ClearPendingCommands(playerSlot);
        }

        static void ProcessCommand(SimWorld world, byte playerSlot, in PlayCardCommand cmd, IEventSink events)
        {
            if (world.Phase != MatchPhase.Regulation && world.Phase != MatchPhase.SuddenDeath)
            {
                events.OnEvent(new MatchEvent(
                    MatchEventType.CommandRejected,
                    world.Tick,
                    playerSlot,
                    0,
                    cmd.Lane,
                    (byte)CommandRejectReason.WrongPhase,
                    SimConstants.NoTarget,
                    SimConstants.NoTarget,
                    cmd.DeployS,
                    0f));
                return;
            }

            MatchRules rules = world.Rules;
            PlayerData player = world.GetPlayer(playerSlot);

            // ASSUMPTION: Validation checks WrongPhase -> RateLimited before resource checks, and every incoming
            // command during active combat counts toward the per-second command rate limit against spam/DoS.
            if (player.IsRateLimited(world.Tick, rules.TickRateHz, rules.CommandRateLimitPerSecond))
            {
                events.OnEvent(new MatchEvent(
                    MatchEventType.CommandRejected,
                    world.Tick,
                    playerSlot,
                    0,
                    cmd.Lane,
                    (byte)CommandRejectReason.RateLimited,
                    SimConstants.NoTarget,
                    SimConstants.NoTarget,
                    cmd.DeployS,
                    0f));
                return;
            }

            player.RecordCommandTick(world.Tick);

            if (cmd.SlotIndex >= SimConstants.HandSize)
            {
                Reject(events, world.Tick, playerSlot, 0, cmd.Lane, cmd.DeployS, CommandRejectReason.InvalidSlot);
                return;
            }

            byte cardId = player.Hand[cmd.SlotIndex];
            if (!rules.TryGetCard(cardId, out CardStats card) || !rules.TryGetUnit(card.UnitDefId, out UnitStats unitStats))
            {
                Reject(events, world.Tick, playerSlot, cardId, cmd.Lane, cmd.DeployS, CommandRejectReason.InvalidSlot);
                return;
            }

            if (cmd.Lane >= rules.LaneCount)
            {
                Reject(events, world.Tick, playerSlot, cardId, cmd.Lane, cmd.DeployS, CommandRejectReason.InvalidLane);
                return;
            }

            float zoneMin = playerSlot == SimConstants.OwnerA ? rules.DeployZoneMinA : rules.DeployZoneMinB;
            float zoneMax = playerSlot == SimConstants.OwnerA ? rules.DeployZoneMaxA : rules.DeployZoneMaxB;
            const float zoneEps = 1e-5f;
            if (cmd.DeployS < zoneMin - zoneEps || cmd.DeployS > zoneMax + zoneEps)
            {
                Reject(events, world.Tick, playerSlot, cardId, cmd.Lane, cmd.DeployS, CommandRejectReason.OutsideDeployZone);
                return;
            }

            const float energyEps = 1e-5f;
            if (player.Energy + energyEps < card.Cost)
            {
                Reject(events, world.Tick, playerSlot, cardId, cmd.Lane, cmd.DeployS, CommandRejectReason.NotEnoughEnergy);
                return;
            }

            int spawnCount = card.SpawnCount > 0 ? card.SpawnCount : 1;
            if (world.Units.CountForPlayer(playerSlot) + spawnCount > rules.MaxUnitsPerPlayer)
            {
                Reject(events, world.Tick, playerSlot, cardId, cmd.Lane, cmd.DeployS, CommandRejectReason.UnitCap);
                return;
            }

            if (world.Units.CountForPlayerInLane(playerSlot, cmd.Lane) + spawnCount > rules.MaxUnitsPerPlayerPerLane)
            {
                Reject(events, world.Tick, playerSlot, cardId, cmd.Lane, cmd.DeployS, CommandRejectReason.LaneCrowded);
                return;
            }

            player.Energy = MathF.Max(0f, player.Energy - card.Cost);
            byte playedCardId = player.CyclePlayedSlot(cmd.SlotIndex);

            events.OnEvent(new MatchEvent(
                MatchEventType.CardPlayed,
                world.Tick,
                playerSlot,
                playedCardId,
                cmd.Lane,
                cmd.SlotIndex,
                SimConstants.NoTarget,
                SimConstants.NoTarget,
                cmd.DeployS,
                card.Cost));

            // ASSUMPTION: Swarm spawn offsets trail toward owner's home base (-s for A, +s for B) and clamp inside [0.05, LaneLength - 0.05].
            float baseDir = playerSlot == SimConstants.OwnerA ? -1f : 1f;
            float clampedCenter = Math.Clamp(cmd.DeployS, zoneMin, zoneMax);
            for (int i = 0; i < spawnCount; i++)
            {
                float spawnS = Math.Clamp(clampedCenter + baseDir * (i * card.SpawnSpacing), 0.05f, rules.LaneLength - 0.05f);
                int slot = world.Units.Spawn(playerSlot, cmd.Lane, in unitStats, spawnS, out ushort unitId);
                if (slot < 0)
                {
                    break;
                }

                events.OnEvent(new MatchEvent(
                    MatchEventType.UnitSpawned,
                    world.Tick,
                    playerSlot,
                    unitStats.Id,
                    cmd.Lane,
                    0,
                    unitId,
                    SimConstants.NoTarget,
                    spawnS,
                    unitStats.MaxHp));
            }
        }

        static void Reject(
            IEventSink events,
            int tick,
            byte playerSlot,
            byte cardId,
            byte lane,
            float deployS,
            CommandRejectReason reason)
        {
            events.OnEvent(new MatchEvent(
                MatchEventType.CommandRejected,
                tick,
                playerSlot,
                cardId,
                lane,
                (byte)reason,
                SimConstants.NoTarget,
                SimConstants.NoTarget,
                deployS,
                0f));
        }
    }
}

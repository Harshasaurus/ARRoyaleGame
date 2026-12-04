using System;

namespace Lanefront.Sim.Systems
{
    /// <summary>Commits accumulated simultaneous damage and heal deltas to units and bases.</summary>
    public sealed class ApplyDamageSystem : ISimSystem
    {
        /// <summary>Applies buffered DamageDelta and HealDelta values atomically at the midpoint of the tick.</summary>
        public void Execute(SimWorld world, IEventSink events)
        {
            if (world.Phase != MatchPhase.Regulation && world.Phase != MatchPhase.SuddenDeath)
            {
                return;
            }

            UnitStore units = world.Units;
            for (int i = 0; i < units.ActiveCount; i++)
            {
                int slot = units.ActiveSlots[i];
                float dmg = units.DamageDelta[slot];
                float heal = units.HealDelta[slot];
                units.DamageDelta[slot] = 0f;
                units.HealDelta[slot] = 0f;

                if (heal > 0f)
                {
                    units.Hp[slot] = MathF.Min(units.MaxHp[slot], units.Hp[slot] + heal);
                }

                if (dmg > 0f)
                {
                    units.Hp[slot] -= dmg;
                    events.OnEvent(new MatchEvent(
                        MatchEventType.Damaged,
                        world.Tick,
                        units.Owner[slot],
                        units.DefId[slot],
                        units.Lane[slot],
                        0,
                        units.UnitId[slot],
                        SimConstants.NoTarget,
                        units.PosS[slot],
                        dmg));
                }
            }

            BaseData[] bases = world.Bases;
            for (int b = 0; b < bases.Length; b++)
            {
                float dmg = bases[b].DamageDelta;
                bases[b].DamageDelta = 0f;

                if (dmg > 0f)
                {
                    bases[b].Hp = MathF.Max(0f, bases[b].Hp - dmg);
                    if (!bases[b].IsAwake)
                    {
                        bases[b].IsAwake = true;
                        events.OnEvent(new MatchEvent(
                            MatchEventType.KingWokeUp, world.Tick, bases[b].Owner, SimConstants.KingLaneSentinel, SimConstants.KingLaneSentinel, 0,
                            SimConstants.BaseTargetSentinel, SimConstants.NoTarget, bases[b].PosS, 0f));
                    }
                    events.OnEvent(new MatchEvent(
                        MatchEventType.Damaged,
                        world.Tick,
                        bases[b].Owner,
                        SimConstants.KingLaneSentinel,
                        SimConstants.KingLaneSentinel,
                        0,
                        SimConstants.BaseTargetSentinel,
                        SimConstants.NoTarget,
                        bases[b].PosS,
                        dmg));
                }
            }

            BaseData[] sideTowers = world.SideTowers;
            for (int t = 0; t < sideTowers.Length; t++)
            {
                float dmg = sideTowers[t].DamageDelta;
                sideTowers[t].DamageDelta = 0f;

                if (dmg > 0f && sideTowers[t].Hp > 0f)
                {
                    sideTowers[t].Hp = MathF.Max(0f, sideTowers[t].Hp - dmg);
                    events.OnEvent(new MatchEvent(
                        MatchEventType.Damaged,
                        world.Tick,
                        sideTowers[t].Owner,
                        sideTowers[t].Lane,
                        sideTowers[t].Lane,
                        0,
                        SimConstants.BaseTargetSentinel,
                        SimConstants.NoTarget,
                        sideTowers[t].PosS,
                        dmg));

                    if (sideTowers[t].Hp <= 0f)
                    {
                        byte owner = sideTowers[t].Owner;
                        if (owner < bases.Length && !bases[owner].IsAwake)
                        {
                            bases[owner].IsAwake = true;
                            events.OnEvent(new MatchEvent(
                                MatchEventType.KingWokeUp, world.Tick, owner, SimConstants.KingLaneSentinel, SimConstants.KingLaneSentinel, 0,
                                SimConstants.BaseTargetSentinel, SimConstants.NoTarget, bases[owner].PosS, 0f));
                        }
                    }
                }
            }
        }
    }
}

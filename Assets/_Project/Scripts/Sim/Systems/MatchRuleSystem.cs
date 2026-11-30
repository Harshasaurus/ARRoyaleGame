using System;

namespace Lanefront.Sim.Systems
{
    /// <summary>Evaluates match phases, Surge onset, Sudden Death transitions, and win/draw conditions.</summary>
    public sealed class MatchRuleSystem : ISimSystem
    {
        /// <summary>Advances match clocks and terminates or transitions phases according to MatchRules.</summary>
        public void Execute(SimWorld world, IEventSink events)
        {
            MatchRules rules = world.Rules;
            float dt = rules.FixedDt;

            if (world.Phase == MatchPhase.Countdown)
            {
                world.StepCountdown(dt, events);
                return;
            }

            if (world.Phase == MatchPhase.Regulation)
            {
                if (CheckBaseDestruction(world, events))
                {
                    return;
                }

                world.AdvanceRegulationClock(dt, events);
                return;
            }

            if (world.Phase == MatchPhase.SuddenDeath)
            {
                if (CheckBaseDestruction(world, events))
                {
                    return;
                }

                float hpA = world.Bases[SimConstants.OwnerA].Hp;
                float hpB = world.Bases[SimConstants.OwnerB].Hp;
                if (MathF.Abs(hpA - hpB) > 1e-4f)
                {
                    byte winner = hpA > hpB ? SimConstants.OwnerA : SimConstants.OwnerB;
                    world.EndMatch(winner, MatchEndReason.SuddenDeathDamage, events);
                    return;
                }

                world.AdvanceSuddenDeathClock(dt, events);
            }
        }

        static bool CheckBaseDestruction(SimWorld world, IEventSink events)
        {
            bool aDead = world.Bases[SimConstants.OwnerA].Hp <= 0f;
            bool bDead = world.Bases[SimConstants.OwnerB].Hp <= 0f;
            if (!aDead && !bDead)
            {
                return false;
            }

            if (aDead && bDead)
            {
                world.EndMatch(SimConstants.NoPlayer, MatchEndReason.BaseDestroyed, events);
            }
            else if (aDead)
            {
                world.EndMatch(SimConstants.OwnerB, MatchEndReason.BaseDestroyed, events);
            }
            else
            {
                world.EndMatch(SimConstants.OwnerA, MatchEndReason.BaseDestroyed, events);
            }

            return true;
        }
    }
}

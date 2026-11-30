using System;

namespace Lanefront.Sim.Systems
{
    /// <summary>Advances unit deploy timers, attack/heal cooldowns, and base turret cooldowns.</summary>
    public sealed class TimerSystem : ISimSystem
    {
        /// <summary>Decrements active unit and turret timers by one fixed timestep.</summary>
        public void Execute(SimWorld world, IEventSink events)
        {
            if (world.Phase != MatchPhase.Regulation && world.Phase != MatchPhase.SuddenDeath)
            {
                return;
            }

            float dt = world.Rules.FixedDt;
            UnitStore units = world.Units;

            for (int i = 0; i < units.ActiveCount; i++)
            {
                int slot = units.ActiveSlots[i];

                if (units.State[slot] == UnitState.Deploying)
                {
                    float rem = units.DeployRemaining[slot] - dt;
                    if (rem <= 1e-5f)
                    {
                        units.DeployRemaining[slot] = 0f;
                        units.State[slot] = UnitState.Moving;
                    }
                    else
                    {
                        units.DeployRemaining[slot] = rem;
                    }
                }

                float cd = units.Cooldown[slot];
                if (cd > 0f)
                {
                    units.Cooldown[slot] = MathF.Max(0f, cd - dt);
                }

                float healCd = units.HealCooldown[slot];
                if (healCd > 0f)
                {
                    units.HealCooldown[slot] = MathF.Max(0f, healCd - dt);
                }
            }

            BaseData[] bases = world.Bases;
            for (int b = 0; b < bases.Length; b++)
            {
                if (bases[b].TurretCooldown > 0f)
                {
                    bases[b].TurretCooldown = MathF.Max(0f, bases[b].TurretCooldown - dt);
                }
            }
        }
    }
}

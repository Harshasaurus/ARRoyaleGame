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
            MatchRules rules = world.Rules;
            UnitStore units = world.Units;

            // Step active Frost / Rage SpellZones and apply tick status refresh
            SpellZoneData[] zones = world.SpellZones;
            for (int z = 0; z < zones.Length; z++)
            {
                if (!zones[z].Active) continue;
                float rSq = zones[z].Radius * zones[z].Radius + 1e-4f;
                bool isFrost = zones[z].Kind == CardKind.SpellFrost;
                for (int i = 0; i < units.ActiveCount; i++)
                {
                    int u = units.ActiveSlots[i];
                    bool wantsTarget = isFrost ? (units.Owner[u] != zones[z].Owner) : (units.Owner[u] == zones[z].Owner);
                    if (!wantsTarget) continue;
                    float ds = units.PosS[u] - zones[z].PosS;
                    float dy = (units.Lane[u] - zones[z].Lane) * rules.LaneSpacing;
                    if (ds * ds + dy * dy <= rSq)
                    {
                        if (isFrost) units.SlowRemaining[u] = MathF.Max(units.SlowRemaining[u], 0.25f);
                        else units.RageRemaining[u] = MathF.Max(units.RageRemaining[u], 0.25f);
                    }
                }

                zones[z].RemainingSeconds -= dt;
                if (zones[z].RemainingSeconds <= 0f)
                {
                    zones[z].Active = false;
                }
            }

            for (int i = 0; i < units.ActiveCount; i++)
            {
                int slot = units.ActiveSlots[i];

                if (units.SlowRemaining[slot] > 0f)
                {
                    units.SlowRemaining[slot] = MathF.Max(0f, units.SlowRemaining[slot] - dt);
                }
                if (units.RageRemaining[slot] > 0f)
                {
                    units.RageRemaining[slot] = MathF.Max(0f, units.RageRemaining[slot] - dt);
                }

                float rateMult = (units.SlowRemaining[slot] > 0f ? 0.5f : 1f) * (units.RageRemaining[slot] > 0f ? 1.4f : 1f);
                float effDt = dt * rateMult;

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
                    units.Cooldown[slot] = MathF.Max(0f, cd - effDt);
                }

                float healCd = units.HealCooldown[slot];
                if (healCd > 0f)
                {
                    units.HealCooldown[slot] = MathF.Max(0f, healCd - effDt);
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

            BaseData[] sideTowers = world.SideTowers;
            for (int t = 0; t < sideTowers.Length; t++)
            {
                if (sideTowers[t].TurretCooldown > 0f)
                {
                    sideTowers[t].TurretCooldown = MathF.Max(0f, sideTowers[t].TurretCooldown - dt);
                }
            }
        }
    }
}

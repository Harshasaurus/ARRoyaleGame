using System;

namespace Lanefront.Sim.Systems
{
    /// <summary>Regenerates each player's energy using normal or surge rate up to EnergyMax.</summary>
    public sealed class EnergySystem : ISimSystem
    {
        /// <summary>Applies per-tick energy regeneration to both players.</summary>
        public void Execute(SimWorld world, IEventSink events)
        {
            if (world.Phase != MatchPhase.Regulation && world.Phase != MatchPhase.SuddenDeath)
            {
                return;
            }

            MatchRules rules = world.Rules;
            float rate = world.SurgeActive ? rules.EnergyRegenSurge : rules.EnergyRegenNormal;
            float gain = rate * rules.FixedDt;

            PlayerData p0 = world.GetPlayer(SimConstants.OwnerA);
            p0.Energy = MathF.Min(rules.EnergyMax, p0.Energy + gain);

            PlayerData p1 = world.GetPlayer(SimConstants.OwnerB);
            p1.Energy = MathF.Min(rules.EnergyMax, p1.Energy + gain);
        }
    }
}

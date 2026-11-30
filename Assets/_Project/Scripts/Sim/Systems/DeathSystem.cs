namespace Lanefront.Sim.Systems
{
    /// <summary>Frees units at or below zero HP after simultaneous combat and emits UnitDied events.</summary>
    public sealed class DeathSystem : ISimSystem
    {
        /// <summary>Removes lethal units from UnitStore at the end of the simulation tick.</summary>
        public void Execute(SimWorld world, IEventSink events)
        {
            if (world.Phase != MatchPhase.Regulation && world.Phase != MatchPhase.SuddenDeath)
            {
                return;
            }

            UnitStore units = world.Units;
            for (int i = units.ActiveCount - 1; i >= 0; i--)
            {
                int slot = units.ActiveSlots[i];
                if (units.Hp[slot] <= 0f)
                {
                    events.OnEvent(new MatchEvent(
                        MatchEventType.UnitDied,
                        world.Tick,
                        units.Owner[slot],
                        units.DefId[slot],
                        units.Lane[slot],
                        0,
                        units.UnitId[slot],
                        SimConstants.NoTarget,
                        units.PosS[slot],
                        0f));

                    units.DestroyAtActiveIndex(i);
                }
            }
        }
    }
}

namespace Lanefront.Sim
{
    /// <summary>Timestamped command entry stored in match replays for deterministic re-simulation.</summary>
    public readonly struct ReplayCommandEntry
    {
        public readonly int Tick;
        public readonly PlayCardCommand Command;

        /// <summary>Creates a replay log entry for one command at a specific simulation tick.</summary>
        public ReplayCommandEntry(int tick, in PlayCardCommand command)
        {
            Tick = tick;
            Command = command;
        }
    }
}

namespace Lanefront.Core
{
    /// <summary>Per-match launch parameters passed from menu/lobby into MatchInstaller via ServiceRegistry.</summary>
    public sealed class MatchLaunchOptions
    {
        public int AiDifficultyIndex { get; set; } = 1;
        public uint SeedA { get; set; } = 0x1A2B3C4Du;
        public uint SeedB { get; set; } = 0x9E8D7C6Bu;
        public bool SkipCountdown { get; set; } = false;
    }
}

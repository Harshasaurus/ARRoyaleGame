namespace Lanefront.Core
{
    /// <summary>Per-match launch parameters passed from menu/lobby into MatchInstaller via ServiceRegistry.</summary>
    public sealed class MatchLaunchOptions
    {
        public int AiDifficultyIndex { get; set; } = 1;
        public uint SeedA { get; set; } = 0x1A2B3C4Du;
        public uint SeedB { get; set; } = 0x9E8D7C6Bu;
        public uint CustomDeckMask { get; set; } = 0x76543210u;
        public bool SkipCountdown { get; set; } = false;

        // Saved match replay playback state
        public bool IsReplayMode { get; set; }
        public byte[] ReplayBlob { get; set; }

        // M4 Multiplayer launch state (cleared automatically when launching solo AI modes)
        public bool IsMultiplayer { get; set; }
        public bool IsHost { get; set; }
        public byte LocalPlayerSlot { get; set; }
        public bool UseArArena { get; set; }
        public string RoomCode { get; set; } = string.Empty;

        /// <summary>Resets all multiplayer and replay fields cleanly back to solo single-player defaults.</summary>
        public void ClearMultiplayer()
        {
            IsMultiplayer = false;
            IsHost = false;
            LocalPlayerSlot = 0;
            UseArArena = false;
            RoomCode = string.Empty;
            IsReplayMode = false;
            ReplayBlob = null;
        }
    }
}

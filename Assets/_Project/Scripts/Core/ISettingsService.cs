namespace Lanefront.Core
{
    /// <summary>Persistent user preferences for board scale, audio, controls, quality, and AI difficulty.</summary>
    public interface ISettingsService
    {
        float RenderScale { get; set; }
        bool LeftHandedLayout { get; set; }
        bool ShadowsEnabled { get; set; }
        bool OcclusionEnabled { get; set; }
        bool HapticsEnabled { get; set; }
        bool DebugOverlayEnabled { get; set; }
        float MusicVolume { get; set; }
        float SfxVolume { get; set; }
        int AiDifficultyIndex { get; set; }
        uint DeckMask { get; set; }

        /// <summary>Persists changed settings immediately to storage.</summary>
        void Save();
    }
}

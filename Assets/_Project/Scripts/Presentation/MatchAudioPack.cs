using UnityEngine;

namespace Lanefront.Presentation
{
    public enum MatchSfxType : byte
    {
        SpawnPop = 0,
        MeleeHit = 1,
        ArrowShot = 2,
        MortarLaunch = 3,
        MortarExplosion = 4,
        HealChime = 5,
        UnitDeath = 6,
        BaseImpact = 7,
        CountdownPip = 8,
        CountdownGo = 9,
        SurgeHorn = 10,
        VictoryFanfare = 11,
        DefeatStinger = 12,
    }

    /// <summary>Serialized pack of combat SFX variants and adaptive dual-layer tabletop battle music.</summary>
    [CreateAssetMenu(fileName = "MatchAudioPack", menuName = "Lanefront/Match Audio Pack")]
    public sealed class MatchAudioPack : ScriptableObject
    {
        [Header("Combat & Match SFX")]
        public AudioClip[] SpawnPops;
        public AudioClip[] MeleeHits;
        public AudioClip[] ArrowShots;
        public AudioClip MortarLaunch;
        public AudioClip[] MortarExplosions;
        public AudioClip HealChime;
        public AudioClip[] UnitDeaths;
        public AudioClip BaseImpact;

        [Header("Match Flow & Stingers")]
        public AudioClip CountdownPip;
        public AudioClip CountdownGo;
        public AudioClip SurgeHorn;
        public AudioClip VictoryFanfare;
        public AudioClip DefeatStinger;

        [Header("Adaptive Battle Music Loops")]
        public AudioClip MusicNormalLoop;
        public AudioClip MusicSurgeLoop;
    }
}

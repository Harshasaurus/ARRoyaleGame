using System.IO;
using Lanefront.Presentation;
using UnityEditor;
using UnityEngine;

namespace Lanefront.App.Editor
{
    /// <summary>Synthesizes cohesive combat SFX variants and phase-locked adaptive battle loops into MatchAudioPack.asset.</summary>
    public static class ClashMatchAudioGenerator
    {
        const string SfxDir = "Assets/_Project/Audio/Sfx";
        const string MusicDir = "Assets/_Project/Audio/Music";
        const string PackPath = "Assets/_Project/Data/MatchAudioPack.asset";

        /// <summary>Generates or refreshes all M5 battle SFX + music WAVs and returns MatchAudioPack.asset.</summary>
        [MenuItem("Lanefront/Generate M5 Match Audio")]
        public static MatchAudioPack EnsureAudioPack()
        {
            Directory.CreateDirectory(Path.GetFullPath(SfxDir));
            Directory.CreateDirectory(Path.GetFullPath(MusicDir));
            Directory.CreateDirectory(Path.GetFullPath("Assets/_Project/Data"));

            MatchAudioPack pack = AssetDatabase.LoadAssetAtPath<MatchAudioPack>(PackPath);
            if (pack == null)
            {
                pack = ScriptableObject.CreateInstance<MatchAudioPack>();
                AssetDatabase.CreateAsset(pack, PackPath);
            }

            pack.SpawnPops = new[]
            {
                GenerateSpawnPop($"{SfxDir}/SfxSpawn_0.wav", 330f, 660f, 11u),
                GenerateSpawnPop($"{SfxDir}/SfxSpawn_1.wav", 370f, 740f, 29u),
            };

            pack.MeleeHits = new[]
            {
                GenerateMeleeHit($"{SfxDir}/SfxMelee_0.wav", 210f, 90f, 101u),
                GenerateMeleeHit($"{SfxDir}/SfxMelee_1.wav", 240f, 105f, 203u),
                GenerateMeleeHit($"{SfxDir}/SfxMelee_2.wav", 190f, 82f, 307u),
            };

            pack.ArrowShots = new[]
            {
                GenerateArrowShot($"{SfxDir}/SfxArrow_0.wav", 920f, 440f, 41u),
                GenerateArrowShot($"{SfxDir}/SfxArrow_1.wav", 990f, 480f, 59u),
            };

            pack.MortarLaunch = GenerateMortarLaunch($"{SfxDir}/SfxMortarLaunch.wav");
            pack.MortarExplosions = new[]
            {
                GenerateMortarBoom($"{SfxDir}/SfxMortarBoom_0.wav", 132f, 38f, 701u),
                GenerateMortarBoom($"{SfxDir}/SfxMortarBoom_1.wav", 145f, 42f, 809u),
            };

            pack.HealChime = GenerateHealChime($"{SfxDir}/SfxHealChime.wav");
            pack.UnitDeaths = new[]
            {
                GenerateUnitDeath($"{SfxDir}/SfxDeath_0.wav", 480f, 145f, 503u),
                GenerateUnitDeath($"{SfxDir}/SfxDeath_1.wav", 520f, 160f, 607u),
            };
            pack.BaseImpact = GenerateBaseImpact($"{SfxDir}/SfxBaseImpact.wav");

            pack.CountdownPip = GenerateCountdownPip($"{SfxDir}/SfxCountdownPip.wav", 587.33f, 0.14f);
            pack.CountdownGo = GenerateCountdownGo($"{SfxDir}/SfxCountdownGo.wav");
            pack.SurgeHorn = GenerateSurgeHorn($"{SfxDir}/SfxSurgeHorn.wav");
            pack.VictoryFanfare = GenerateVictoryFanfare($"{SfxDir}/SfxVictoryFanfare.wav");
            pack.DefeatStinger = GenerateDefeatStinger($"{SfxDir}/SfxDefeatStinger.wav");

            pack.MusicNormalLoop = GenerateBattleMusicLoop($"{MusicDir}/BattleLoop_Normal.wav", surgeLayer: false);
            pack.MusicSurgeLoop = GenerateBattleMusicLoop($"{MusicDir}/BattleLoop_Surge.wav", surgeLayer: true);

            EditorUtility.SetDirty(pack);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return pack;
        }

        static AudioClip GenerateSpawnPop(string path, float f0, float f1, uint seed)
        {
            const float dur = 0.13f;
            return ClashUiAudioGenerator.SynthesizeWav(path, dur, (t, norm) =>
            {
                float env = ClashUiAudioGenerator.SmoothAttack(t, 0.004f) * Mathf.Exp(-t * 28f) * ClashUiAudioGenerator.SoftEndFade(t, dur, 0.015f);
                float freq = Mathf.Lerp(f0, f1, Mathf.Sqrt(norm));
                float body = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.72f + Mathf.Sin(4f * Mathf.PI * freq * t) * 0.18f;
                float puff = ClashUiAudioGenerator.FilteredNoise(t, 0.014f, seed) * 0.25f;
                return (body * env + puff) * 0.56f;
            });
        }

        static AudioClip GenerateMeleeHit(string path, float f0, float f1, uint seed)
        {
            const float dur = 0.11f;
            return ClashUiAudioGenerator.SynthesizeWav(path, dur, (t, norm) =>
            {
                float punchEnv = ClashUiAudioGenerator.SmoothAttack(t, 0.002f) * Mathf.Exp(-t * 38f) * ClashUiAudioGenerator.SoftEndFade(t, dur, 0.012f);
                float thud = Mathf.Sin(ClashUiAudioGenerator.GlidePhase(t, f0, f1, 45f)) * 0.65f;
                float metallic = Mathf.Sin(2f * Mathf.PI * 1650f * t) * Mathf.Exp(-t * 72f) * 0.24f;
                float clash = ClashUiAudioGenerator.FilteredNoise(t, 0.016f, seed) * 0.52f;
                return (thud * punchEnv + metallic + clash) * 0.68f;
            });
        }

        static AudioClip GenerateArrowShot(string path, float f0, float f1, uint seed)
        {
            const float dur = 0.095f;
            return ClashUiAudioGenerator.SynthesizeWav(path, dur, (t, norm) =>
            {
                float env = ClashUiAudioGenerator.SmoothAttack(t, 0.002f) * Mathf.Exp(-t * 44f) * ClashUiAudioGenerator.SoftEndFade(t, dur, 0.010f);
                float twang = Mathf.Sin(ClashUiAudioGenerator.GlidePhase(t, f0, f1, 55f)) * 0.48f;
                float air = ClashUiAudioGenerator.FilteredNoise(t, 0.015f, seed) * 0.42f;
                return (twang * env + air) * 0.60f;
            });
        }

        static AudioClip GenerateMortarLaunch(string path)
        {
            const float dur = 0.22f;
            return ClashUiAudioGenerator.SynthesizeWav(path, dur, (t, norm) =>
            {
                float env = ClashUiAudioGenerator.SmoothAttack(t, 0.004f) * Mathf.Exp(-t * 16f) * ClashUiAudioGenerator.SoftEndFade(t, dur, 0.025f);
                float thump = Mathf.Sin(ClashUiAudioGenerator.GlidePhase(t, 190f, 58f, 24f)) * 0.78f;
                float whoosh = ClashUiAudioGenerator.FilteredNoise(t, 0.045f, 88u) * 0.32f;
                return (thump + whoosh) * env * 0.72f;
            });
        }

        static AudioClip GenerateMortarBoom(string path, float f0, float f1, uint seed)
        {
            const float dur = 0.38f;
            float lp = 0f;
            return ClashUiAudioGenerator.SynthesizeWav(path, dur, (t, norm) =>
            {
                float env = ClashUiAudioGenerator.SmoothAttack(t, 0.003f) * Mathf.Exp(-t * 9.5f) * ClashUiAudioGenerator.SoftEndFade(t, dur, 0.05f);
                float sub = Mathf.Sin(ClashUiAudioGenerator.GlidePhase(t, f0, f1, 18f)) * 0.85f;
                float noise = ClashUiAudioGenerator.WhiteNoise(seed, t);
                lp += (noise - lp) * 0.14f;
                return (sub * env + lp * Mathf.Exp(-t * 12f) * 0.75f) * ClashUiAudioGenerator.SoftEndFade(t, dur, 0.05f) * 0.78f;
            });
        }

        static AudioClip GenerateHealChime(string path)
        {
            const float dur = 0.30f;
            return ClashUiAudioGenerator.SynthesizeWav(path, dur, (t, norm) =>
            {
                float env = ClashUiAudioGenerator.SmoothAttack(t, 0.012f) * Mathf.Exp(-t * 9.2f) * ClashUiAudioGenerator.SoftEndFade(t, dur, 0.035f);
                float c1 = Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.42f;
                float c2 = Mathf.Sin(2f * Mathf.PI * 830.61f * t) * 0.34f;
                float c3 = Mathf.Sin(2f * Mathf.PI * 987.77f * t) * 0.30f;
                return (c1 + c2 + c3) * env * 0.54f;
            });
        }

        static AudioClip GenerateUnitDeath(string path, float f0, float f1, uint seed)
        {
            const float dur = 0.16f;
            return ClashUiAudioGenerator.SynthesizeWav(path, dur, (t, norm) =>
            {
                float env = ClashUiAudioGenerator.SmoothAttack(t, 0.003f) * Mathf.Exp(-t * 21f) * ClashUiAudioGenerator.SoftEndFade(t, dur, 0.02f);
                float pop = Mathf.Sin(ClashUiAudioGenerator.GlidePhase(t, f0, f1, 32f)) * 0.56f;
                float crumble = ClashUiAudioGenerator.FilteredNoise(t, 0.028f, seed) * 0.38f;
                return (pop + crumble) * env * 0.58f;
            });
        }

        static AudioClip GenerateBaseImpact(string path)
        {
            const float dur = 0.26f;
            return ClashUiAudioGenerator.SynthesizeWav(path, dur, (t, norm) =>
            {
                float env = ClashUiAudioGenerator.SmoothAttack(t, 0.003f) * Mathf.Exp(-t * 14f) * ClashUiAudioGenerator.SoftEndFade(t, dur, 0.03f);
                float stone = Mathf.Sin(ClashUiAudioGenerator.GlidePhase(t, 138f, 44f, 22f)) * 0.85f;
                float crunch = ClashUiAudioGenerator.FilteredNoise(t, 0.035f, 919u) * 0.48f;
                return (stone + crunch) * env * 0.74f;
            });
        }

        static AudioClip GenerateCountdownPip(string path, float freq, float dur)
        {
            return ClashUiAudioGenerator.SynthesizeWav(path, dur, (t, norm) =>
            {
                float env = ClashUiAudioGenerator.SmoothAttack(t, 0.005f) * Mathf.Exp(-t * 22f) * ClashUiAudioGenerator.SoftEndFade(t, dur, 0.02f);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.72f + Mathf.Sin(4f * Mathf.PI * freq * t) * 0.18f;
                return tone * env * 0.58f;
            });
        }

        static AudioClip GenerateCountdownGo(string path)
        {
            const float dur = 0.32f;
            return ClashUiAudioGenerator.SynthesizeWav(path, dur, (t, norm) =>
            {
                float env = ClashUiAudioGenerator.SmoothAttack(t, 0.006f) * Mathf.Exp(-t * 8.5f) * ClashUiAudioGenerator.SoftEndFade(t, dur, 0.04f);
                float root = Mathf.Sin(2f * Mathf.PI * 587.33f * t) * 0.45f;
                float fifth = Mathf.Sin(2f * Mathf.PI * 880.00f * t) * 0.40f;
                float oct = Mathf.Sin(2f * Mathf.PI * 1174.66f * t) * 0.30f;
                return (root + fifth + oct) * env * 0.64f;
            });
        }

        static AudioClip GenerateSurgeHorn(string path)
        {
            const float dur = 0.52f;
            return ClashUiAudioGenerator.SynthesizeWav(path, dur, (t, norm) =>
            {
                float env = ClashUiAudioGenerator.SmoothAttack(t, 0.018f) * Mathf.Exp(-t * 4.5f) * ClashUiAudioGenerator.SoftEndFade(t, dur, 0.08f);
                float f1 = t < 0.16f ? 293.66f : 440.00f;
                float brass = Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.55f +
                              Mathf.Sin(2f * Mathf.PI * f1 * 2f * t) * 0.28f +
                              Mathf.Sin(2f * Mathf.PI * f1 * 3f * t) * 0.14f;
                return brass * env * 0.68f;
            });
        }

        static AudioClip GenerateVictoryFanfare(string path)
        {
            const float dur = 0.78f;
            return ClashUiAudioGenerator.SynthesizeWav(path, dur, (t, norm) =>
            {
                float noteFreq = t < 0.14f ? 523.25f : (t < 0.28f ? 659.25f : (t < 0.42f ? 783.99f : 1046.50f));
                float segT = t < 0.14f ? t : (t < 0.28f ? t - 0.14f : (t < 0.42f ? t - 0.28f : t - 0.42f));
                float segEnv = ClashUiAudioGenerator.SmoothAttack(segT, 0.008f) * Mathf.Exp(-segT * 5.2f);
                float chord = Mathf.Sin(2f * Mathf.PI * noteFreq * t) * 0.52f +
                              Mathf.Sin(2f * Mathf.PI * noteFreq * 1.5f * t) * 0.24f +
                              Mathf.Sin(2f * Mathf.PI * 523.25f * t) * 0.20f;
                return chord * segEnv * ClashUiAudioGenerator.SoftEndFade(t, dur, 0.12f) * 0.68f;
            });
        }

        static AudioClip GenerateDefeatStinger(string path)
        {
            const float dur = 0.64f;
            return ClashUiAudioGenerator.SynthesizeWav(path, dur, (t, norm) =>
            {
                float f = t < 0.22f ? 329.63f : (t < 0.42f ? 293.66f : 220.00f);
                float segT = t < 0.22f ? t : (t < 0.42f ? t - 0.22f : t - 0.42f);
                float env = ClashUiAudioGenerator.SmoothAttack(segT, 0.010f) * Mathf.Exp(-segT * 4.5f);
                float tone = Mathf.Sin(2f * Mathf.PI * f * t) * 0.56f + Mathf.Sin(2f * Mathf.PI * f * 0.5f * t) * 0.34f;
                return tone * env * ClashUiAudioGenerator.SoftEndFade(t, dur, 0.10f) * 0.62f;
            });
        }

        static AudioClip GenerateBattleMusicLoop(string path, bool surgeLayer)
        {
            // Exact 8.0-second phase-locked loop (120 BPM = 2 beats/sec -> 16 beats / 4 bars of 4/4)
            const float dur = 8.0f;
            float[] bassHz = { 146.83f, 146.83f, 174.61f, 164.81f, 130.81f, 130.81f, 196.00f, 174.61f }; // D minor progression
            float[] arpHz = { 587.33f, 739.99f, 880.00f, 1046.50f };

            return ClashUiAudioGenerator.SynthesizeWav(path, dur, (t, norm) =>
            {
                float barFloat = t * 2.0f; // 2 beats per sec
                int beat = (int)barFloat;
                float beatFrac = barFloat - beat;
                int halfBeat = (int)(t * 4.0f);
                float halfFrac = (t * 4.0f) - halfBeat;

                // Seamless pad/bass using integer Hz multiples of 0.125 Hz cleanly or gentle crossfade inside beat window
                float bassF = bassHz[(beat / 2) % bassHz.Length];
                float bassEnv = ClashUiAudioGenerator.SmoothAttack(beatFrac, 0.02f) * Mathf.Exp(-beatFrac * 3.8f);
                float bass = Mathf.Sin(2f * Mathf.PI * bassF * t) * bassEnv * 0.34f;

                // Crisp tabletop drum kick on beats 0, 2 and woodblock on 1, 3
                bool isKick = (beat % 2) == 0;
                float perc = isKick
                    ? Mathf.Sin(ClashUiAudioGenerator.GlidePhase(beatFrac * 0.5f, 128f, 44f, 26f)) * Mathf.Exp(-beatFrac * 10f) * 0.32f
                    : Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-beatFrac * 24f) * 0.12f;

                float mix = bass + perc;

                if (surgeLayer)
                {
                    // High-energy Surge arpeggio + snare offbeat + warm fifth drone
                    float arpF = arpHz[halfBeat % arpHz.Length];
                    float arpEnv = ClashUiAudioGenerator.SmoothAttack(halfFrac, 0.008f) * Mathf.Exp(-halfFrac * 6.5f);
                    float arp = (Mathf.Sin(2f * Mathf.PI * arpF * t) * 0.24f + Mathf.Sin(2f * Mathf.PI * arpF * 0.5f * t) * 0.16f) * arpEnv;
                    float snare = ((halfBeat % 2) == 1) ? ClashUiAudioGenerator.FilteredNoise(halfFrac * 0.25f, 0.025f, 777u) * 0.16f : 0f;
                    mix = mix * 0.65f + arp + snare;
                }

                return mix * 0.72f;
            }, streamingMusic: true);
        }
    }
}

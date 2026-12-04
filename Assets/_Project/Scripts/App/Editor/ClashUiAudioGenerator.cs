using System;
using System.IO;
using Lanefront.UI;
using UnityEditor;
using UnityEngine;

namespace Lanefront.App.Editor
{
    /// <summary>Synthesizes warm, cohesive, non-fatiguing Clash UI WAV clips and populates UiAudioPack.asset.</summary>
    public static class ClashUiAudioGenerator
    {
        const string AudioDir = "Assets/_Project/Audio/UI";
        const string PackPath = "Assets/_Project/Data/UiAudioPack.asset";
        const int SampleRate = 44100;

        /// <summary>Generates or updates all UI WAV sound clips and returns the wired UiAudioPack ScriptableObject.</summary>
        public static UiAudioPack EnsureAudioPack()
        {
            Directory.CreateDirectory(Path.GetFullPath(AudioDir));
            Directory.CreateDirectory(Path.GetFullPath("Assets/_Project/Data"));

            UiAudioPack pack = AssetDatabase.LoadAssetAtPath<UiAudioPack>(PackPath);
            if (pack == null)
            {
                pack = ScriptableObject.CreateInstance<UiAudioPack>();
                AssetDatabase.CreateAsset(pack, PackPath);
            }

            pack.SoftClicks = new[]
            {
                GenerateSoftClick($"{AudioDir}/UiClick_0.wav", 365f, 235f, 0.048f, 0.50f),
                GenerateSoftClick($"{AudioDir}/UiClick_1.wav", 395f, 255f, 0.050f, 0.48f),
                GenerateSoftClick($"{AudioDir}/UiClick_2.wav", 425f, 275f, 0.046f, 0.47f),
            };
            pack.DockNav = GenerateDockNav($"{AudioDir}/UiDockNav.wav");
            pack.CardFlicks = new[]
            {
                GenerateCardFlick($"{AudioDir}/UiCardFlick_0.wav", 510f, 740f, 0.075f, 1u),
                GenerateCardFlick($"{AudioDir}/UiCardFlick_1.wav", 545f, 785f, 0.078f, 77u),
            };
            pack.CardDeselect = GenerateCardDeselect($"{AudioDir}/UiCardDeselect.wav");
            pack.CardDeploys = new[]
            {
                GenerateCardDeploy($"{AudioDir}/UiCardDeploy_0.wav", 784f, 1175f),
                GenerateCardDeploy($"{AudioDir}/UiCardDeploy_1.wav", 831f, 1245f),
            };
            pack.CardReject = GenerateReject($"{AudioDir}/UiReject.wav");
            pack.ModalOpen = GenerateModalOpen($"{AudioDir}/UiModalOpen.wav");
            pack.ModalClose = GenerateModalClose($"{AudioDir}/UiModalClose.wav");
            pack.ToggleOn = GenerateToggle($"{AudioDir}/UiToggleOn.wav", 523.25f, 783.99f);
            pack.ToggleOff = GenerateToggle($"{AudioDir}/UiToggleOff.wav", 622.25f, 415.30f);
            pack.SliderTick = GenerateSliderTick($"{AudioDir}/UiSliderTick.wav");
            pack.BattleStart = GenerateBattleStart($"{AudioDir}/UiBattleStart.wav");
            pack.ArScanStart = GenerateArScanStart($"{AudioDir}/UiArScanStart.wav");

            EditorUtility.SetDirty(pack);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return pack;
        }

        static AudioClip GenerateSoftClick(string assetPath, float startHz, float endHz, float dur, float peakGain)
        {
            return SynthesizeWav(assetPath, dur, (t, norm) =>
            {
                float env = SmoothAttack(t, 0.002f) * Mathf.Exp(-t * 62f) * SoftEndFade(t, dur, 0.006f);
                float phase = GlidePhase(t, startHz, endHz, 68f);
                float body = Mathf.Sin(phase) + 0.24f * Mathf.Sin(phase * 2.02f) * Mathf.Exp(-t * 95f);
                float tapNoise = FilteredNoise(t, 0.005f, 19u) * 0.22f * Mathf.Exp(-t * 240f);
                return (body + tapNoise) * env * peakGain;
            });
        }

        static AudioClip GenerateDockNav(string assetPath)
        {
            const float dur = 0.065f;
            return SynthesizeWav(assetPath, dur, (t, norm) =>
            {
                float env = SmoothAttack(t, 0.003f) * Mathf.Exp(-t * 48f) * SoftEndFade(t, dur, 0.008f);
                float phase = GlidePhase(t, 245f, 155f, 45f);
                float wood = Mathf.Sin(phase) + 0.18f * Mathf.Sin(phase * 2.4f) * Mathf.Exp(-t * 85f);
                float tap = Mathf.Sin(2f * Mathf.PI * 980f * t) * 0.12f * Mathf.Exp(-t * 170f);
                return (wood + tap) * env * 0.56f;
            });
        }

        static AudioClip GenerateCardFlick(string assetPath, float f0, float f1, float dur, uint seed)
        {
            float lpState = 0f;
            float bpPrev = 0f;
            return SynthesizeWav(assetPath, dur, (t, norm) =>
            {
                float paperEnv = SmoothAttack(t, 0.0015f) * Mathf.Exp(-t * 95f);
                float raw = WhiteNoise(seed, t);
                lpState += (raw - lpState) * 0.28f;
                float crisp = lpState - bpPrev;
                bpPrev = lpState;
                float paper = crisp * paperEnv * 0.42f;

                float popT = Mathf.Max(0f, t - 0.008f);
                float popEnv = SmoothAttack(popT, 0.003f) * Mathf.Exp(-popT * 52f) * SoftEndFade(t, dur, 0.008f);
                float freq = Mathf.Lerp(f0, f1, Mathf.Sqrt(norm));
                float pop = (Mathf.Sin(2f * Mathf.PI * freq * popT) + 0.20f * Mathf.Sin(4f * Mathf.PI * freq * popT)) * popEnv * 0.46f;
                return paper + pop;
            });
        }

        static AudioClip GenerateCardDeselect(string assetPath)
        {
            const float dur = 0.058f;
            return SynthesizeWav(assetPath, dur, (t, norm) =>
            {
                float env = SmoothAttack(t, 0.003f) * Mathf.Exp(-t * 58f) * SoftEndFade(t, dur, 0.006f);
                float freq = Mathf.Lerp(530f, 355f, norm);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.85f + Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.18f;
                return tone * env * 0.42f;
            });
        }

        static AudioClip GenerateCardDeploy(string assetPath, float chimeA, float chimeB)
        {
            const float dur = 0.175f;
            return SynthesizeWav(assetPath, dur, (t, norm) =>
            {
                float thumpEnv = SmoothAttack(t, 0.003f) * Mathf.Exp(-t * 28f);
                float thump = (Mathf.Sin(GlidePhase(t, 168f, 66f, 22f)) + 0.22f * Mathf.Sin(2f * Mathf.PI * 220f * t) * Mathf.Exp(-t * 55f)) * thumpEnv * 0.56f;

                float chimeT = Mathf.Max(0f, t - 0.010f);
                float chimeEnv = SmoothAttack(chimeT, 0.006f) * Mathf.Exp(-chimeT * 18f) * SoftEndFade(t, dur, 0.018f);
                float chime = (Mathf.Sin(2f * Mathf.PI * chimeA * chimeT) * 0.55f +
                               Mathf.Sin(2f * Mathf.PI * chimeB * chimeT) * 0.35f) * chimeEnv * 0.38f;
                return thump + chime;
            });
        }

        static AudioClip GenerateReject(string assetPath)
        {
            const float dur = 0.115f;
            return SynthesizeWav(assetPath, dur, (t, norm) =>
            {
                float env = SmoothAttack(t, 0.004f) * Mathf.Exp(-t * 28f) * SoftEndFade(t, dur, 0.012f);
                float freq = Mathf.Lerp(178f, 108f, norm);
                float thud = Mathf.Sin(2f * Mathf.PI * freq * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * (freq * 1.52f) * t) * Mathf.Exp(-t * 45f);
                return thud * env * 0.46f;
            });
        }

        static AudioClip GenerateModalOpen(string assetPath)
        {
            const float dur = 0.145f;
            return SynthesizeWav(assetPath, dur, (t, norm) =>
            {
                float env = SmoothAttack(t, 0.012f) * Mathf.Exp(-t * 20f) * SoftEndFade(t, dur, 0.018f);
                float sweep = Mathf.Lerp(330f, 495f, Mathf.SmoothStep(0f, 1f, norm));
                float fifth = Mathf.Sin(2f * Mathf.PI * sweep * t) * 0.65f +
                              Mathf.Sin(2f * Mathf.PI * (sweep * 1.498f) * t) * 0.30f;
                return fifth * env * 0.44f;
            });
        }

        static AudioClip GenerateModalClose(string assetPath)
        {
            const float dur = 0.110f;
            return SynthesizeWav(assetPath, dur, (t, norm) =>
            {
                float env = SmoothAttack(t, 0.006f) * Mathf.Exp(-t * 26f) * SoftEndFade(t, dur, 0.014f);
                float sweep = Mathf.Lerp(455f, 255f, Mathf.SmoothStep(0f, 1f, norm));
                float wave = Mathf.Sin(2f * Mathf.PI * sweep * t) * 0.72f +
                             Mathf.Sin(2f * Mathf.PI * (sweep * 0.5f) * t) * 0.22f;
                return wave * env * 0.40f;
            });
        }

        static AudioClip GenerateToggle(string assetPath, float freqA, float freqB)
        {
            const float dur = 0.088f;
            return SynthesizeWav(assetPath, dur, (t, norm) =>
            {
                float first = SmoothAttack(t, 0.002f) * Mathf.Exp(-t * 45f) * Mathf.Sin(2f * Mathf.PI * freqA * t);
                float t2 = Mathf.Max(0f, t - 0.024f);
                float second = t > 0.024f
                    ? SmoothAttack(t2, 0.003f) * Mathf.Exp(-t2 * 38f) * Mathf.Sin(2f * Mathf.PI * freqB * t2)
                    : 0f;
                return (first * 0.42f + second * 0.48f) * SoftEndFade(t, dur, 0.010f);
            });
        }

        static AudioClip GenerateSliderTick(string assetPath)
        {
            const float dur = 0.024f;
            return SynthesizeWav(assetPath, dur, (t, norm) =>
            {
                float env = SmoothAttack(t, 0.0015f) * Mathf.Exp(-t * 145f) * SoftEndFade(t, dur, 0.004f);
                float freq = Mathf.Lerp(640f, 460f, norm);
                return Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.34f;
            });
        }

        static AudioClip GenerateBattleStart(string assetPath)
        {
            const float dur = 0.42f;
            return SynthesizeWav(assetPath, dur, (t, norm) =>
            {
                float drumEnv = SmoothAttack(t, 0.003f) * Mathf.Exp(-t * 14f);
                float drum = Mathf.Sin(GlidePhase(t, 118f, 56f, 16f)) * drumEnv * 0.52f;

                float clashEnv = SmoothAttack(t, 0.004f) * Mathf.Exp(-t * 22f);
                float clash = (Mathf.Sin(2f * Mathf.PI * 1046.5f * t) * 0.30f +
                               Mathf.Sin(2f * Mathf.PI * 1568.0f * t) * 0.24f +
                               Mathf.Sin(2f * Mathf.PI * 2217.5f * t) * 0.14f) * clashEnv;

                float tChord = Mathf.Max(0f, t - 0.045f);
                float chordEnv = SmoothAttack(tChord, 0.016f) * Mathf.Exp(-tChord * 6.5f);
                float chord = (Mathf.Sin(2f * Mathf.PI * 523.25f * tChord) * 0.40f +
                               Mathf.Sin(2f * Mathf.PI * 783.99f * tChord) * 0.32f +
                               Mathf.Sin(2f * Mathf.PI * 659.25f * tChord) * 0.22f) * chordEnv;

                return (drum + clash + chord) * SoftEndFade(t, dur, 0.045f) * 0.62f;
            });
        }

        static AudioClip GenerateArScanStart(string assetPath)
        {
            const float dur = 0.36f;
            return SynthesizeWav(assetPath, dur, (t, norm) =>
            {
                float tapEnv = SmoothAttack(t, 0.003f) * Mathf.Exp(-t * 26f);
                float tap = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(150f, 88f, Mathf.Clamp01(t * 10f)) * t) * tapEnv * 0.38f;

                float bellEnv = SmoothAttack(t, 0.008f) * Mathf.Exp(-t * 9.5f);
                float bellA = Mathf.Sin(2f * Mathf.PI * 587.33f * t) * 0.42f +
                              Mathf.Sin(2f * Mathf.PI * 880.00f * t) * 0.34f;
                float tShimmer = Mathf.Max(0f, t - 0.035f);
                float bellB = t > 0.035f
                    ? (SmoothAttack(tShimmer, 0.010f) * Mathf.Exp(-tShimmer * 8.5f) * Mathf.Sin(2f * Mathf.PI * 1174.66f * tShimmer) * 0.26f)
                    : 0f;

                return (tap + bellA * bellEnv + bellB) * SoftEndFade(t, dur, 0.040f) * 0.56f;
            });
        }

        internal static AudioClip SynthesizeWav(string assetPath, float durationSec, Func<float, float, float> evaluator, bool streamingMusic = false)
        {
            int sampleCount = Mathf.Max(256, Mathf.CeilToInt(durationSec * SampleRate));
            float[] buffer = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float norm = i / (float)(sampleCount - 1);
                float s = evaluator(t, norm);
                // Soft tanh limiter prevents any harsh clipping while keeping punch warm.
                buffer[i] = (float)Math.Tanh(s);
            }

            string fullPath = Path.GetFullPath(assetPath);
            WritePcm16Wav(fullPath, buffer, SampleRate);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer != null)
            {
                importer.forceToMono = true;
                importer.loadInBackground = streamingMusic;
                var settings = importer.defaultSampleSettings;
                settings.loadType = streamingMusic ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = streamingMusic ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
                settings.quality = 0.72f;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        }

        static void WritePcm16Wav(string filePath, float[] samples, int sampleRate)
        {
            int dataBytes = samples.Length * 2;
            using var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write);
            using var bw = new BinaryWriter(fs);

            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataBytes);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1); // PCM
            bw.Write((short)1); // Mono
            bw.Write(sampleRate);
            bw.Write(sampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            bw.Write(dataBytes);

            for (int i = 0; i < samples.Length; i++)
            {
                float clamped = Mathf.Clamp(samples[i], -0.99f, 0.99f);
                bw.Write((short)(clamped * short.MaxValue));
            }
        }

        internal static float SmoothAttack(float t, float attackSec)
        {
            if (attackSec <= 0f || t >= attackSec) return 1f;
            float u = Mathf.Clamp01(t / attackSec);
            return u * u * (3f - 2f * u);
        }

        internal static float SoftEndFade(float t, float durationSec, float fadeSec)
        {
            float rem = durationSec - t;
            if (rem >= fadeSec) return 1f;
            if (rem <= 0f) return 0f;
            float u = rem / fadeSec;
            return u * u * (3f - 2f * u);
        }

        internal static float GlidePhase(float t, float startHz, float endHz, float rate)
        {
            float expTerm = (1f - Mathf.Exp(-rate * t)) / Mathf.Max(0.1f, rate);
            return 2f * Mathf.PI * (endHz * t + (startHz - endHz) * expTerm);
        }

        internal static float WhiteNoise(uint seed, float t)
        {
            uint n = seed ^ (uint)(t * SampleRate) * 747796405u + 2891336453u;
            n = ((n >> ((int)((n >> 28) & 15) + 4)) ^ n) * 277803737u;
            n = (n >> 22) ^ n;
            return ((n & 0xFFFFu) / 32768f) - 1f;
        }

        internal static float FilteredNoise(float t, float decaySec, uint seed)
        {
            float sum = 0f;
            for (int k = 0; k < 4; k++)
            {
                sum += WhiteNoise(seed + (uint)k * 31u, Mathf.Max(0f, t - k * 0.0001f));
            }
            return (sum * 0.25f) * Mathf.Exp(-t / Mathf.Max(0.001f, decaySec));
        }
    }
}

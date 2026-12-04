using System.IO;
using Lanefront.Data;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Lanefront.App.Editor
{
    /// <summary>Generates anti-aliased Clash Royale UI skins, spotlight vignette, feature card frame, detailed 128px vector icons, diorama, and TMP SDF materials.</summary>
    public static class ClashUiSkinGenerator
    {
        public const string UiArtDir = "Assets/_Project/Art/UI";
        const string MatchConfigPath = "Assets/_Project/Data/MatchConfig.asset";

        public sealed class UiSkinPack
        {
            public Texture2D QuiltedBgTex;
            public Sprite RadialSpotlight;
            public Sprite PanelNavy;
            public Sprite PanelDark;
            public Sprite FeatureCard;
            public Sprite RibbonGold;
            public Sprite DockBar;
            public Sprite DockTabActive;
            public Sprite ButtonGold;
            public Sprite ButtonBlue;
            public Sprite ButtonNavy;
            public Sprite ButtonRed;
            public Sprite CardFrame;
            public Sprite BarFill;
            public Sprite ElixirOrb;
            public Sprite ArenaDiorama;
            public Sprite IconShield;
            public Sprite IconSwords;
            public Sprite IconArDuel;
            public Sprite IconCards;
            public Sprite IconDoc;
            public Sprite IconTutorial;
            public Sprite IconGear;
            public Sprite IconParty;
            public Sprite IconMenu;
            public Sprite IconTorch;
            public Sprite[] CardIcons;
            public Material DisplayFontMat;
            public Material MediumFontMat;
        }

        /// <summary>Generates or loads the complete Clash UI sprite pack + TMP SDF materials.</summary>
        public static UiSkinPack EnsureSkinPack()
        {
            M2ProjectSetup.EnsureFolder("Assets/_Project", "Art");
            M2ProjectSetup.EnsureFolder("Assets/_Project/Art", "UI");

            TMP_FontAsset font = M2ProjectSetup.LoadDefaultFont();

            var pack = new UiSkinPack
            {
                QuiltedBgTex = WriteAndImportQuiltedBg($"{UiArtDir}/UiQuiltedBg.png"),
                RadialSpotlight = WriteAndImportRadialSpotlight($"{UiArtDir}/UiRadialSpotlight.png"),
                PanelNavy = WriteAndImport9Slice($"{UiArtDir}/UiPanelNavy.png", 128, 128, 22f, 32,
                    Hex("#243D5C"), Hex("#1B314D"), Hex("#14243A"), Hex("#0C1626"), Hex("#7EAEE8"), 0.36f, bottomLipHeight: 0f, Hex("#0C1626"), borderPx: 3.2f),
                PanelDark = WriteAndImport9Slice($"{UiArtDir}/UiPanelDark.png", 128, 128, 18f, 28,
                    Hex("#111D2D"), Hex("#0D1726"), Hex("#0A1220"), Hex("#060B14"), Hex("#3E628F"), 0.24f, bottomLipHeight: 0f, Hex("#060B14"), borderPx: 2.8f),
                FeatureCard = WriteAndImport9Slice($"{UiArtDir}/UiFeatureCard.png", 128, 128, 18f, 26,
                    new Color(0.06f, 0.16f, 0.28f, 0.72f), new Color(0.05f, 0.13f, 0.24f, 0.72f), new Color(0.04f, 0.10f, 0.20f, 0.76f),
                    Hex("#2A5B8E"), Hex("#4B87C4"), 0.22f, bottomLipHeight: 0f, Hex("#2A5B8E"), borderPx: 2.6f),
                RibbonGold = WriteAndImport9Slice($"{UiArtDir}/UiRibbonGold.png", 128, 128, 18f, 28,
                    Hex("#472E14"), Hex("#3B2510"), Hex("#2A1B0E"), Hex("#F6B93B"), Hex("#FFE596"), 0.22f, bottomLipHeight: 0f, Hex("#F6B93B"), borderPx: 3.4f),
                DockBar = WriteAndImport9Slice($"{UiArtDir}/UiDockBar.png", 64, 64, 0f, 8,
                    Hex("#304763"), Hex("#273B54"), Hex("#1E2F45"), Hex("#0C1524"), Hex("#5A7EA8"), 0.28f, bottomLipHeight: 0f, Hex("#0C1524"), borderPx: 2.0f),
                DockTabActive = WriteAndImport9Slice($"{UiArtDir}/UiDockTabActive.png", 128, 128, 18f, 26,
                    Hex("#5278A6"), Hex("#43638B"), Hex("#334E70"), Hex("#0C1524"), Hex("#8CC2FF"), 0.75f, bottomLipHeight: 0f, Hex("#0C1524"), borderPx: 2.8f),
                ButtonGold = WriteAndImport9Slice($"{UiArtDir}/UiButtonGold.png", 128, 128, 22f, 36,
                    Hex("#FFE14D"), Hex("#FFB703"), Hex("#F29300"), Hex("#141B29"), Hex("#FFFBD2"), 0.85f, bottomLipHeight: 11f, Hex("#8E4B00"), borderPx: 3.4f),
                ButtonBlue = WriteAndImport9Slice($"{UiArtDir}/UiButtonBlue.png", 128, 128, 22f, 36,
                    Hex("#56CBFF"), Hex("#1CA3FF"), Hex("#0D7DE5"), Hex("#141B29"), Hex("#CDF3FF"), 0.80f, bottomLipHeight: 11f, Hex("#063E80"), borderPx: 3.4f),
                ButtonNavy = WriteAndImport9Slice($"{UiArtDir}/UiButtonNavy.png", 128, 128, 20f, 32,
                    Hex("#32537A"), Hex("#274263"), Hex("#1C324E"), Hex("#0B1524"), Hex("#9AC6FF"), 0.45f, bottomLipHeight: 8f, Hex("#0C1728"), borderPx: 3.0f),
                ButtonRed = WriteAndImport9Slice($"{UiArtDir}/UiButtonRed.png", 128, 128, 22f, 36,
                    Hex("#FF7B73"), Hex("#E8453C"), Hex("#C72C24"), Hex("#141B29"), Hex("#FFD4D1"), 0.72f, bottomLipHeight: 10f, Hex("#7A1914"), borderPx: 3.2f),
                CardFrame = WriteAndImport9Slice($"{UiArtDir}/UiCardFrame.png", 128, 128, 18f, 28,
                    Hex("#FFFDF5"), Hex("#F6ECD2"), Hex("#EBD9B4"), Hex("#162033"), Color.white, 0.90f, bottomLipHeight: 9f, Hex("#B79F71"), borderPx: 3.2f),
                BarFill = WriteAndImport9Slice($"{UiArtDir}/UiBarFill.png", 64, 64, 14f, 18,
                    Color.white, new Color(0.92f, 0.92f, 0.92f, 1f), new Color(0.74f, 0.74f, 0.74f, 1f), new Color(0f, 0f, 0f, 0.22f), Color.white, 0.55f, bottomLipHeight: 0f, Color.white, borderPx: 2.0f),
                ElixirOrb = WriteAndImportElixirOrb($"{UiArtDir}/UiElixirOrb.png"),
                ArenaDiorama = WriteAndImportArenaDiorama($"{UiArtDir}/UiArenaDiorama.png"),
                IconShield = LoadMenuIconOrFallback($"{UiArtDir}/MenuIconCrest.png", WriteAndImportVectorIcon($"{UiArtDir}/UiIconShield.png", 0)),
                IconSwords = LoadMenuIconOrFallback($"{UiArtDir}/MenuIconSwords.png", WriteAndImportVectorIcon($"{UiArtDir}/UiIconSwords.png", 1)),
                IconArDuel = LoadMenuIconOrFallback($"{UiArtDir}/MenuIconArDuel.png", null),
                IconCards = LoadMenuIconOrFallback($"{UiArtDir}/MenuIconCards.png", WriteAndImportVectorIcon($"{UiArtDir}/UiIconCards.png", 2)),
                IconDoc = LoadMenuIconOrFallback($"{UiArtDir}/MenuIconBattleMat.png", WriteAndImportVectorIcon($"{UiArtDir}/UiIconDoc.png", 3)),
                IconTutorial = LoadMenuIconOrFallback($"{UiArtDir}/MenuIconTutorial.png", WriteAndImportVectorIcon($"{UiArtDir}/UiIconTutorial.png", 4)),
                IconGear = LoadMenuIconOrFallback($"{UiArtDir}/MenuIconSettings.png", WriteAndImportVectorIcon($"{UiArtDir}/UiIconGear.png", 5)),
                IconParty = LoadMenuIconOrFallback($"{UiArtDir}/MenuIconMultiplayer.png", WriteAndImportVectorIcon($"{UiArtDir}/UiIconParty.png", 6)),
                IconMenu = LoadMenuIconOrFallback($"{UiArtDir}/MenuIconSettings.png", WriteAndImportVectorIcon($"{UiArtDir}/UiIconMenu.png", 7)),
                IconTorch = WriteAndImportVectorIcon($"{UiArtDir}/UiIconTorch.png", 8),
                CardIcons = new Sprite[12],
                DisplayFontMat = CreateOrUpdateFontMaterial($"{UiArtDir}/ClashFontDisplay.mat", font, faceDilate: 0.22f, outlineWidth: 0.25f, underlayY: -0.60f),
                MediumFontMat = CreateOrUpdateFontMaterial($"{UiArtDir}/ClashFontMedium.mat", font, faceDilate: 0.16f, outlineWidth: 0.21f, underlayY: -0.45f)
            };

            for (byte i = 0; i < 12; i++)
            {
                pack.CardIcons[i] = WriteAndImportCardIcon($"{UiArtDir}/CardIcon_{i}.png", i);
            }

            AssignIconsToMatchConfig(pack.CardIcons);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return pack;
        }

        static Material CreateOrUpdateFontMaterial(string assetPath, TMP_FontAsset font, float faceDilate, float outlineWidth, float underlayY)
        {
            if (font == null || font.material == null)
            {
                return null;
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(font.material) { name = Path.GetFileNameWithoutExtension(assetPath) };
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.CopyPropertiesFromMaterial(font.material);
            }

            Color outlineColor = Hex("#091322");
            mat.SetFloat("_FaceDilate", faceDilate);
            mat.SetColor("_OutlineColor", outlineColor);
            mat.SetFloat("_OutlineWidth", outlineWidth);
            mat.SetFloat("_OutlineSoftness", 0.04f);
            mat.SetColor("_UnderlayColor", new Color(0.03f, 0.06f, 0.11f, 0.90f));
            mat.SetFloat("_UnderlayOffsetX", 0f);
            mat.SetFloat("_UnderlayOffsetY", underlayY);
            mat.SetFloat("_UnderlayDilate", faceDilate * 0.9f);
            mat.SetFloat("_UnderlaySoftness", 0.10f);
            mat.EnableKeyword("OUTLINE_ON");
            mat.EnableKeyword("UNDERLAY_ON");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void AssignIconsToMatchConfig(Sprite[] icons)
        {
            MatchConfig cfg = AssetDatabase.LoadAssetAtPath<MatchConfig>(MatchConfigPath);
            if (cfg == null || cfg.Cards == null)
            {
                return;
            }

            for (int i = 0; i < cfg.Cards.Length; i++)
            {
                CardDefinition card = cfg.Cards[i];
                if (card != null && card.Id < icons.Length && icons[card.Id] != null)
                {
                    card.Icon = icons[card.Id];
                    EditorUtility.SetDirty(card);
                }
            }
        }

        static Texture2D WriteAndImportQuiltedBg(string assetPath)
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];

            Color baseBlue = Hex("#164C82");
            Color darkSeam = Hex("#0B2340");
            Color lightBevel = Hex("#2870B8");

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int d1 = Mod(x + y, 64);
                    int d2 = Mod(x - y, 64);
                    Color c = baseBlue;

                    if (d1 < 2 || d2 < 2)
                    {
                        c = Color.Lerp(c, darkSeam, 0.48f);
                    }
                    else if (d1 < 4 || d2 < 4)
                    {
                        c = Color.Lerp(c, lightBevel, 0.20f);
                    }

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            SavePng(assetPath, tex);
            Object.DestroyImmediate(tex);

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        static Sprite WriteAndImportRadialSpotlight(string assetPath)
        {
            const int w = 256;
            const int h = 144;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color32[w * h];

            Color centerGlow = new Color(0.22f, 0.58f, 0.90f, 0.36f);
            Color edgeDark = new Color(0.02f, 0.08f, 0.18f, 0.85f);

            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) - 0.54f; // slightly above center like reference
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) - 0.5f;
                    float dist = Mathf.Sqrt(nx * nx * 2.2f + ny * ny * 3.0f);
                    float glowT = Mathf.Clamp01(1f - dist * 1.4f);
                    float vigT = Mathf.Clamp01((dist - 0.25f) * 1.15f);

                    Color c = Color.Lerp(new Color(centerGlow.r, centerGlow.g, centerGlow.b, 0f), centerGlow, glowT);
                    c = Color.Lerp(c, edgeDark, vigT);
                    pixels[y * w + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            SavePng(assetPath, tex);
            Object.DestroyImmediate(tex);
            return ConfigureSpriteImport(assetPath, Vector4.zero);
        }

        static Sprite WriteAndImport9Slice(
            string assetPath,
            int w,
            int h,
            float radius,
            int border,
            Color gradTop,
            Color gradMid,
            Color gradBot,
            Color outlineColor,
            Color shineColor,
            float shineAlpha,
            float bottomLipHeight,
            Color bottomLipColor,
            float borderPx)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color32[w * h];
            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;
            float halfW = w * 0.5f - 1.5f;
            float halfH = h * 0.5f - 1.5f;

            for (int y = 0; y < h; y++)
            {
                float vNorm = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float distOuter = SdRoundedBox(x - cx, y - cy, halfW, halfH, radius);
                    float outerAlpha = Mathf.Clamp01(0.8f - distOuter);
                    if (outerAlpha <= 0.001f)
                    {
                        pixels[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float distInner = SdRoundedBox(x - cx, y - cy, halfW - borderPx, halfH - borderPx, Mathf.Max(1f, radius - borderPx));
                    float innerMask = Mathf.Clamp01(0.6f - distInner);

                    Color body = vNorm > 0.5f
                        ? Color.Lerp(gradMid, gradTop, (vNorm - 0.5f) * 2f)
                        : Color.Lerp(gradBot, gradMid, vNorm * 2f);

                    if (bottomLipHeight > 0f && y < bottomLipHeight + 4f)
                    {
                        float lipT = Mathf.Clamp01((bottomLipHeight + 4f - y) / 4f);
                        body = Color.Lerp(body, bottomLipColor, lipT * 0.92f);
                    }

                    if (vNorm > 0.84f && distInner < -1.2f)
                    {
                        float shineT = Mathf.Clamp01((vNorm - 0.84f) / 0.10f);
                        body = Color.Lerp(body, shineColor, shineT * shineAlpha);
                    }

                    Color final = Color.Lerp(outlineColor, body, innerMask);
                    final.a *= outerAlpha;
                    pixels[y * w + x] = final;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            SavePng(assetPath, tex);
            Object.DestroyImmediate(tex);
            return ConfigureSpriteImport(assetPath, new Vector4(border, border, border, border));
        }

        static Sprite WriteAndImportVectorIcon(string assetPath, int kind)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            float cx = (size - 1) * 0.5f;
            float cy = (size - 1) * 0.5f;
            Color ink = Hex("#0B1422");

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - cx) * 0.5f; // keep SDF space normalized to [-32, +32]
                    float dy = (y - cy) * 0.5f;
                    float d = SampleUiIconSdf(kind, dx, dy, out Color fill);
                    if (d > 2.2f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    Color c = d < 0f ? fill : ink;
                    float edgeAlpha = d < 0f ? 1f : Mathf.Clamp01(1.35f - d * 0.7f);
                    c.a = edgeAlpha;
                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            SavePng(assetPath, tex);
            Object.DestroyImmediate(tex);
            return ConfigureSpriteImport(assetPath, Vector4.zero);
        }

        static float SampleUiIconSdf(int kind, float dx, float dy, out Color fill)
        {
            fill = Color.white;
            switch (kind)
            {
                case 0: // Shield Crest with dark center cross
                {
                    float shield = SdRoundedBox(dx, dy + 1f, 16f, 19f, 7f);
                    float crossV = SdRoundedBox(dx, dy + 1f, 3.2f, 10f, 1f);
                    float crossH = SdRoundedBox(dx, dy - 1f, 9f, 3.2f, 1f);
                    fill = (crossV < 0f || crossH < 0f) ? Hex("#1B314D") : Hex("#FFFFFF");
                    return shield;
                }
                case 1: // Crossed Clash Swords (Silver blades + Golden crossguards/hilts)
                {
                    float s1 = SdSegment(dx, dy, -22f, -22f, 22f, 22f) - 4.0f;
                    float s2 = SdSegment(dx, dy, 22f, -22f, -22f, 22f) - 4.0f;
                    float g1 = SdSegment(dx, dy, -20f, -6f, -6f, -20f) - 3.2f;
                    float g2 = SdSegment(dx, dy, 20f, -6f, 6f, -20f) - 3.2f;
                    float h1 = SdSegment(dx, dy, -24f, -24f, -15f, -15f) - 3.0f;
                    float h2 = SdSegment(dx, dy, 24f, -24f, 15f, -15f) - 3.0f;
                    bool isGold = g1 < 0f || g2 < 0f || h1 < 0f || h2 < 0f;
                    fill = isGold ? Hex("#FFD22B") : Hex("#F1F5F9");
                    return Mathf.Min(Mathf.Min(s1, s2), Mathf.Min(Mathf.Min(g1, g2), Mathf.Min(h1, h2)));
                }
                case 2: // Crisp Playing-Card / Joker Deck Silhouette matching Image 1
                {
                    float cLeft = SdRoundedBox(dx + 10f, dy - 2f, 10f, 15f, 2.5f);
                    float cRight = SdRoundedBox(dx - 10f, dy - 2f, 10f, 15f, 2.5f);
                    float cMid = SdRoundedBox(dx, dy + 2f, 13f, 18f, 3f);
                    if (cMid < 0f)
                    {
                        float dCenter = new Vector2(dx, dy + 2f).magnitude;
                        fill = dCenter < 6f ? Hex("#F59E0B") : Hex("#FFFFFF");
                    }
                    else if (cRight < cLeft)
                    {
                        fill = Hex("#FB7185");
                    }
                    else
                    {
                        fill = Hex("#60A5FA");
                    }
                    return Mathf.Min(cMid, Mathf.Min(cLeft, cRight));
                }
                case 3: // Crisp White Printed Document Page matching Image 1
                {
                    float page = SdRoundedBox(dx, dy, 15f, 20f, 2.5f);
                    float line1 = SdRoundedBox(dx, dy - 8f, 9f, 1.8f, 0.8f);
                    float line2 = SdRoundedBox(dx, dy - 1f, 9f, 1.8f, 0.8f);
                    float line3 = SdRoundedBox(dx - 2f, dy + 6f, 7f, 1.8f, 0.8f);
                    if (line1 < 0f || line2 < 0f || line3 < 0f) fill = Hex("#94A3B8");
                    else if (dx + dy > 16f) fill = Hex("#CBD5E1");
                    else fill = Hex("#F8FAFC");
                    return Mathf.Max(page, (dx + dy) - 27f);
                }
                case 4: // Bright Mortarboard Tutorial Graduation Cap + Gold Tassel
                {
                    float capTop = (Mathf.Abs(dx) * 0.50f + Mathf.Abs(dy - 5f)) - 15.5f;
                    float capBase = SdRoundedBox(dx, dy + 6f, 13f, 7f, 2.2f);
                    float tassel = SdSegment(dx, dy, 18f, 3f, 22f, -12f) - 2.4f;
                    fill = tassel < Mathf.Min(capTop, capBase) ? Hex("#FFD22B") : Hex("#94A3B8");
                    return Mathf.Min(tassel, Mathf.Min(capTop, capBase));
                }
                case 5: // Detailed Metallic 8-Tooth Gear
                {
                    float r = new Vector2(dx, dy).magnitude;
                    float ring = Mathf.Max(r - 16.5f, 7.2f - r);
                    float cross1 = SdRoundedBox(dx, dy, 21f, 3.8f, 1.2f);
                    float cross2 = SdRoundedBox(dx, dy, 3.8f, 21f, 1.2f);
                    float r45x = (dx + dy) * 0.707f;
                    float r45y = (dx - dy) * 0.707f;
                    float diag1 = SdRoundedBox(r45x, r45y, 21f, 3.8f, 1.2f);
                    float diag2 = SdRoundedBox(r45x, r45y, 3.8f, 21f, 1.2f);
                    float teeth = Mathf.Max(Mathf.Min(Mathf.Min(cross1, cross2), Mathf.Min(diag1, diag2)), 10f - r);
                    fill = Hex("#CBD5E1");
                    return Mathf.Min(ring, teeth);
                }
                case 6: // Party Two-Player Bust Silhouettes
                {
                    float hL = new Vector2(dx + 8f, dy - 7f).magnitude - 6.5f;
                    float bL = SdRoundedBox(dx + 8f, dy + 9f, 9f, 8f, 4f);
                    float hR = new Vector2(dx - 8f, dy - 7f).magnitude - 6.5f;
                    float bR = SdRoundedBox(dx - 8f, dy + 9f, 9f, 8f, 4f);
                    fill = (hR < 0f || bR < 0f) ? Hex("#7C83FF") : Hex("#60A5FA");
                    return Mathf.Min(Mathf.Min(hL, bL), Mathf.Min(hR, bR));
                }
                case 7: // Bold Rounded 3-Bar Menu Icon
                {
                    float m1 = SdRoundedBox(dx, dy - 11f, 17f, 3.4f, 1.7f);
                    float m2 = SdRoundedBox(dx, dy, 17f, 3.4f, 1.7f);
                    float m3 = SdRoundedBox(dx, dy + 11f, 17f, 3.4f, 1.7f);
                    fill = Color.white;
                    return Mathf.Min(m1, Mathf.Min(m2, m3));
                }
                default: // Bright Golden Lightning Torch Bolt
                {
                    float s1 = SdSegment(dx, dy, 5f, 21f, -9f, 1f) - 3.8f;
                    float s2 = SdSegment(dx, dy, -9f, 1f, 9f, 1f) - 3.4f;
                    float s3 = SdSegment(dx, dy, 9f, 1f, -5f, -21f) - 3.8f;
                    fill = Hex("#FFE14D");
                    return Mathf.Min(s1, Mathf.Min(s2, s3));
                }
            }
        }

        static Sprite WriteAndImportElixirOrb(string assetPath)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            float cxy = (size - 1) * 0.5f;
            float r = size * 0.44f;

            Color cTop = Hex("#F093FF");
            Color cMid = Hex("#B66CFF");
            Color cBot = Hex("#6D17B8");
            Color outline = Hex("#1B092E");

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(cxy, cxy)) - r;
                    float alpha = Mathf.Clamp01(0.8f - d);
                    if (alpha <= 0.001f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float inner = Mathf.Clamp01(0.6f - (d + 4f));
                    float v = y / (float)(size - 1);
                    Color body = v > 0.5f ? Color.Lerp(cMid, cTop, (v - 0.5f) * 2f) : Color.Lerp(cBot, cMid, v * 2f);

                    float glintDist = Vector2.Distance(new Vector2(x, y), new Vector2(cxy - 16f, cxy + 20f));
                    if (glintDist < 10f)
                    {
                        body = Color.Lerp(body, Color.white, Mathf.Clamp01(1f - glintDist / 10f) * 0.48f);
                    }

                    Color final = Color.Lerp(outline, body, inner);
                    final.a = alpha;
                    pixels[y * size + x] = final;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            SavePng(assetPath, tex);
            Object.DestroyImmediate(tex);
            return ConfigureSpriteImport(assetPath, Vector4.zero);
        }

        static Sprite WriteAndImportArenaDiorama(string assetPath)
        {
            const int w = 680;
            const int h = 388;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color32[w * h];

            Color darkBorder = Hex("#0C1524");
            Color woodDark = Hex("#6D4529");
            Color woodMain = Hex("#94653F");
            Color grassLight = Hex("#89C946");
            Color grassDark = Hex("#73B136");
            Color grassBorder = Hex("#527F26");
            Color stoneLane = Hex("#E3C19D");
            Color stoneEdge = Hex("#A67E56");
            Color riverMain = Hex("#2AD1F2");
            Color riverHighlight = Hex("#9BF3FF");
            Color bridgeWood = Hex("#BD8046");
            Color bridgeBorder = Hex("#4D2F18");

            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;

                    float dOuter = SdRoundedBox(dx, dy, 326f, 178f, 26f);
                    if (dOuter > 1f)
                    {
                        pixels[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float alpha = Mathf.Clamp01(0.8f - dOuter);
                    Color c = darkBorder;

                    float dWood = SdRoundedBox(dx, dy, 319f, 171f, 22f);
                    if (dWood < 0f)
                    {
                        c = y < cy - 150f ? woodDark : woodMain;
                    }

                    float dGrassBorder = SdRoundedBox(dx, dy, 294f, 148f, 14f);
                    if (dGrassBorder < 0f)
                    {
                        c = grassBorder;
                    }

                    float dGrass = SdRoundedBox(dx, dy, 290f, 144f, 12f);
                    if (dGrass < 0f)
                    {
                        int tx = Mathf.FloorToInt(x / 24f);
                        int ty = Mathf.FloorToInt(y / 24f);
                        c = ((tx + ty) & 1) == 0 ? grassLight : grassDark;

                        for (int side = -1; side <= 1; side += 2)
                        {
                            float lx = side * 145f;
                            float dLane = SdRoundedBox(dx - lx, dy, 46f, 138f, 8f);
                            if (dLane < 0f)
                            {
                                c = dLane > -3.5f ? stoneEdge : stoneLane;
                            }
                        }

                        if (Mathf.Abs(dy) < 24f)
                        {
                            c = dy > 16f ? riverHighlight : riverMain;
                        }

                        for (int side = -1; side <= 1; side += 2)
                        {
                            float lx = side * 145f;
                            float dBridge = SdRoundedBox(dx - lx, dy, 54f, 32f, 7f);
                            if (dBridge < 0f)
                            {
                                if (dBridge > -4f)
                                {
                                    c = bridgeBorder;
                                }
                                else
                                {
                                    bool plank = Mod(Mathf.RoundToInt(y), 12) < 2;
                                    c = plank ? Color.Lerp(bridgeWood, bridgeBorder, 0.45f) : bridgeWood;
                                }
                            }
                        }
                    }

                    c.a = alpha;
                    pixels[y * w + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            SavePng(assetPath, tex);
            Object.DestroyImmediate(tex);
            return ConfigureSpriteImport(assetPath, Vector4.zero);
        }

        static Sprite WriteAndImportCardIcon(string assetPath, byte id)
        {
            GetUnitPalette(id, out Color bgTop, out Color bgBot, out Color fgMain, out Color fgTrim);
            Color ink = Hex("#121A2A");

            if (UnitCardIconRenderer.TryRenderModelIcon(assetPath, id, bgTop, bgBot, ink))
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                return ConfigureSpriteImport(assetPath, Vector4.zero);
            }

            if (File.Exists(Path.GetFullPath(assetPath)))
            {
                return ConfigureSpriteImport(assetPath, Vector4.zero);
            }

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];

            float cx = (size - 1) * 0.5f;
            float cy = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float dCard = SdRoundedBox(dx, dy, 58f, 58f, 16f);
                    if (dCard > 1f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    Color bg = Color.Lerp(bgBot, bgTop, v);
                    float glow = Mathf.Clamp01(1f - new Vector2(dx, dy).magnitude / 62f);
                    bg = Color.Lerp(bg, Color.white, glow * 0.18f);

                    float shapeDist = SampleEmblemSdf(id, dx, dy, out bool isTrim);
                    Color outColor = bg;
                    if (shapeDist < 3.5f)
                    {
                        float inkBlend = Mathf.Clamp01(1f - (shapeDist - 0.2f));
                        Color fill = isTrim ? fgTrim : fgMain;
                        Color emblem = shapeDist < 0f ? fill : ink;
                        outColor = Color.Lerp(bg, emblem, inkBlend);
                    }

                    if (dCard > -2.5f)
                    {
                        outColor = ink;
                    }

                    outColor.a = Mathf.Clamp01(0.8f - dCard);
                    pixels[y * size + x] = outColor;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            SavePng(assetPath, tex);
            Object.DestroyImmediate(tex);
            return ConfigureSpriteImport(assetPath, Vector4.zero);
        }

        static float SampleEmblemSdf(byte id, float dx, float dy, out bool isTrim)
        {
            isTrim = false;
            switch (id)
            {
                case 0:
                {
                    float shield = SdRoundedBox(dx, dy - 2f, 22f, 26f, 10f);
                    float blade = SdSegment(dx, dy, -22f, -26f, 24f, 28f) - 4.5f;
                    isTrim = blade < shield;
                    return Mathf.Min(shield, blade);
                }
                case 1:
                {
                    float ring = Mathf.Abs(new Vector2(dx + 10f, dy).magnitude - 26f) - 4f;
                    float bow = dx > -8f ? ring : 99f;
                    float arrow = SdSegment(dx, dy, -28f, -12f, 28f, 18f) - 3.5f;
                    isTrim = arrow < bow;
                    return Mathf.Min(bow, arrow);
                }
                case 2:
                {
                    float s1 = SdSegment(dx, dy, -26f, -10f, 6f, 28f) - 4.2f;
                    float s2 = SdSegment(dx, dy, -10f, -22f, 20f, 18f) - 4.2f;
                    float s3 = SdSegment(dx, dy, 8f, -28f, 32f, 4f) - 4.2f;
                    isTrim = s2 < s1 && s2 < s3;
                    return Mathf.Min(s1, Mathf.Min(s2, s3));
                }
                case 3:
                {
                    float shield = SdRoundedBox(dx, dy, 30f, 34f, 8f);
                    float boss = new Vector2(dx, dy).magnitude - 10f;
                    isTrim = boss < 0f || Mathf.Abs(dx) < 4f;
                    return shield;
                }
                case 4:
                {
                    float wL = SdSegment(dx, dy, 0f, -12f, -34f, 22f) - 9f;
                    float wR = SdSegment(dx, dy, 0f, -12f, 34f, 22f) - 9f;
                    float core = SdRoundedBox(dx, dy + 4f, 8f, 22f, 5f);
                    isTrim = core < Mathf.Min(wL, wR);
                    return Mathf.Min(core, Mathf.Min(wL, wR));
                }
                case 5:
                {
                    float hBar = SdRoundedBox(dx, dy, 26f, 9f, 4f);
                    float vBar = SdRoundedBox(dx, dy, 9f, 26f, 4f);
                    float cross = Mathf.Min(hBar, vBar);
                    float halo = Mathf.Abs(new Vector2(dx, dy).magnitude - 34f) - 3.5f;
                    isTrim = halo < cross;
                    return Mathf.Min(cross, halo);
                }
                case 6:
                {
                    float barrel = SdSegment(dx, dy, -24f, -18f, 18f, 16f) - 12f;
                    float wheel = new Vector2(dx + 14f, dy + 18f).magnitude - 13f;
                    float spark = new Vector2(dx - 24f, dy - 22f).magnitude - 10f;
                    isTrim = spark < Mathf.Min(barrel, wheel);
                    return Mathf.Min(spark, Mathf.Min(barrel, wheel));
                }
                case 7:
                {
                    float crownBase = SdRoundedBox(dx, dy + 14f, 28f, 10f, 4f);
                    float p1 = SdSegment(dx, dy, -22f, -6f, -26f, 20f) - 5.5f;
                    float p2 = SdSegment(dx, dy, 0f, -6f, 0f, 26f) - 6.5f;
                    float p3 = SdSegment(dx, dy, 22f, -6f, 26f, 20f) - 5.5f;
                    isTrim = p2 < crownBase;
                    return Mathf.Min(crownBase, Mathf.Min(p1, Mathf.Min(p2, p3)));
                }
                case 8: // Fireball
                {
                    float orb = new Vector2(dx + 4f, dy + 4f).magnitude - 22f;
                    float tail = SdSegment(dx, dy, -10f, -10f, 26f, 26f) - 10f;
                    isTrim = tail < orb;
                    return Mathf.Min(orb, tail);
                }
                case 9: // Frost
                {
                    float c1 = SdSegment(dx, dy, 0f, -26f, 0f, 26f) - 5f;
                    float c2 = SdSegment(dx, dy, -22f, -12f, 22f, 12f) - 4.5f;
                    float c3 = SdSegment(dx, dy, -22f, 12f, 22f, -12f) - 4.5f;
                    isTrim = c2 < c1;
                    return Mathf.Min(c1, Mathf.Min(c2, c3));
                }
                case 10: // Rage
                {
                    float flask = new Vector2(dx, dy + 6f).magnitude - 22f;
                    float neck = SdRoundedBox(dx, dy - 20f, 9f, 12f, 3f);
                    isTrim = neck < flask;
                    return Mathf.Min(flask, neck);
                }
                default: // Lancer (11)
                {
                    float lance = SdSegment(dx, dy, -24f, -24f, 28f, 28f) - 4.5f;
                    float shield = SdRoundedBox(dx + 8f, dy - 4f, 14f, 18f, 6f);
                    isTrim = lance < shield;
                    return Mathf.Min(lance, shield);
                }
            }
        }

        static void GetUnitPalette(byte id, out Color bgTop, out Color bgBot, out Color fgMain, out Color fgTrim)
        {
            switch (id)
            {
                case 0: bgTop = Hex("#4DA6FF"); bgBot = Hex("#1A55B8"); fgMain = Hex("#EAF4FF"); fgTrim = Hex("#FFD22B"); break;
                case 1: bgTop = Hex("#4ADE80"); bgBot = Hex("#15803D"); fgMain = Hex("#F5E6C8"); fgTrim = Hex("#FBBF24"); break;
                case 2: bgTop = Hex("#34D399"); bgBot = Hex("#047857"); fgMain = Hex("#FFFBEB"); fgTrim = Hex("#FCA5A5"); break;
                case 3: bgTop = Hex("#94A3B8"); bgBot = Hex("#334155"); fgMain = Hex("#CBD5E1"); fgTrim = Hex("#FBBF24"); break;
                case 4: bgTop = Hex("#FBBF24"); bgBot = Hex("#B45309"); fgMain = Hex("#FFF7ED"); fgTrim = Hex("#38BDF8"); break;
                case 5: bgTop = Hex("#2DD4BF"); bgBot = Hex("#0F766E"); fgMain = Hex("#FFFFFF"); fgTrim = Hex("#FDE047"); break;
                case 6: bgTop = Hex("#78716C"); bgBot = Hex("#292524"); fgMain = Hex("#E7E5E4"); fgTrim = Hex("#FB923C"); break;
                case 7: bgTop = Hex("#F87171"); bgBot = Hex("#991B1B"); fgMain = Hex("#FFD22B"); fgTrim = Color.white; break;
                case 8: bgTop = Hex("#FF7A2F"); bgBot = Hex("#9A1B0C"); fgMain = Hex("#FFE066"); fgTrim = Color.white; break;
                case 9: bgTop = Hex("#38BDF8"); bgBot = Hex("#0369A1"); fgMain = Hex("#E0F7FF"); fgTrim = Color.white; break;
                case 10: bgTop = Hex("#E879F9"); bgBot = Hex("#701A75"); fgMain = Hex("#FAE8FF"); fgTrim = Hex("#FFD22B"); break;
                default: bgTop = Hex("#FCD34D"); bgBot = Hex("#B45309"); fgMain = Hex("#FFFBEB"); fgTrim = Hex("#38BDF8"); break;
            }
        }

        static Sprite LoadMenuIconOrFallback(string assetPath, Sprite fallback)
        {
            if (File.Exists(Path.GetFullPath(assetPath)))
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                Sprite loaded = ConfigureSpriteImport(assetPath, Vector4.zero);
                if (loaded != null)
                {
                    return loaded;
                }
            }

            return fallback;
        }

        static Sprite ConfigureSpriteImport(string assetPath, Vector4 border)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = border;
                importer.spritePixelsPerUnit = 100f;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        static void SavePng(string assetPath, Texture2D tex)
        {
            string fullPath = Path.GetFullPath(assetPath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        }

        static float SdRoundedBox(float px, float py, float halfW, float halfH, float r)
        {
            float qx = Mathf.Abs(px) - (halfW - r);
            float qy = Mathf.Abs(py) - (halfH - r);
            return new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        static float SdSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            float pax = px - ax;
            float pay = py - ay;
            float bax = bx - ax;
            float bay = by - ay;
            float denom = bax * bax + bay * bay;
            float h = denom > 1e-5f ? Mathf.Clamp01((pax * bax + pay * bay) / denom) : 0f;
            float dx = pax - bax * h;
            float dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        static int Mod(int a, int b)
        {
            int m = a % b;
            return m < 0 ? m + b : m;
        }

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }
    }
}

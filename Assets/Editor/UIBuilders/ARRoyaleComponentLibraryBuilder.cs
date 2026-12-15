using System;
using System.IO;
using Lanefront.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace Lanefront.App.Editor.UIBuilders
{
    /// <summary>Phase 2 Builder: Generates central Theme Config, TMP FontAssets, and 8 reusable Chibi Toybox UI prefabs.</summary>
    public static class ARRoyaleComponentLibraryBuilder
    {
        public const string ThemeAssetPath = "Assets/UI/Theme/ARRoyaleThemeConfig.asset";
        public const string FontsDir = "Assets/UI/Fonts";
        public const string ComponentsDir = "Assets/UI/Components";
        const string IconsDir = "Assets/UI/Sprites/Icons";
        const string PrimDir = "Assets/UI/Sprites/Primitives";
        const string ResultsDir = "Assets/UI/Sprites/Results";
        const string BgPath = "Assets/UI/Sprites/Backgrounds/bg_kingdom.png";

        [MenuItem("ARRoyale/UI/Build Phase 2 Component Library")]
        public static void RunFromMenu()
        {
            BuildLibrary();
        }

        /// <summary>Headless Unity CLI entrypoint for Phase 2 component library generation.</summary>
        public static void RunBatch()
        {
            try
            {
                BuildLibrary();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ARRoyaleComponentLibraryBuilder] Failed: {ex}");
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Builds/updates ARRoyaleThemeConfig, TMP fonts, and all 8 component prefabs idempotently.</summary>
        public static ARRoyaleThemeConfig BuildLibrary()
        {
            EnsureFolder("Assets/UI", "Theme");
            EnsureFolder("Assets/UI", "Fonts");
            EnsureFolder("Assets/UI", "Components");

            AssetDatabase.Refresh();

            TMP_FontAsset bodyFont = EnsureTmpFont("Fredoka-SemiBold.ttf", "Fredoka-SemiBold SDF.asset", 72, 6, null)
                                     ?? EnsureTmpFont("Fredoka-Bold.ttf", "Fredoka-Bold SDF.asset", 72, 6, null);
            TMP_FontAsset libFallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            TMP_FontAsset displayFont = EnsureTmpFont("TitanOne-Regular.ttf", "TitanOne-Regular SDF.asset", 80, 10, new[] { bodyFont, libFallback });

            ARRoyaleThemeConfig theme = LoadOrCreateTheme(displayFont, bodyFont);

            BuildSafeAreaFitterPrefab();
            BuildToyPanelPrefab(theme);
            BuildToyButtonPrefab(theme);
            BuildToyToggleSwitchPrefab(theme);
            BuildToySliderPrefab(theme);
            BuildBottomNavDockPrefab(theme);
            BuildTroopCardWidgetPrefab(theme);
            BuildTowerHealthBarPrefab(theme);
            BuildBattleDockPrefab(theme);

            AssetDatabase.SaveAssets();
            Debug.Log("[ARRoyaleComponentLibraryBuilder] Phase 2/5 Theme + 9 UI Component Prefabs built cleanly.");
            return theme;
        }

        static TMP_FontAsset EnsureTmpFont(string ttfName, string sdfAssetName, int samplingPointSize, int atlasPadding, TMP_FontAsset[] fallbacks)
        {
            string sdfPath = $"{FontsDir}/{sdfAssetName}";
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(sdfPath);
            TMP_FontAsset target = existing;
            if (target == null)
            {
                string ttfPath = $"{FontsDir}/{ttfName}";
                Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
                if (sourceFont == null)
                {
                    return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
                }

                TMP_FontAsset created = TMP_FontAsset.CreateFontAsset(
                    sourceFont, samplingPointSize, atlasPadding, GlyphRenderMode.SDFAA, 1024, 1024,
                    AtlasPopulationMode.Dynamic, enableMultiAtlasSupport: true);
                if (created == null)
                {
                    return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
                }

                created.name = Path.GetFileNameWithoutExtension(sdfAssetName);
                AssetDatabase.CreateAsset(created, sdfPath);
                if (created.material != null)
                {
                    created.material.name = created.name + " Material";
                    AssetDatabase.AddObjectToAsset(created.material, created);
                }
                if (created.atlasTextures != null)
                {
                    for (int i = 0; i < created.atlasTextures.Length; i++)
                    {
                        if (created.atlasTextures[i] != null)
                        {
                            created.atlasTextures[i].name = $"{created.name} Atlas {i}";
                            AssetDatabase.AddObjectToAsset(created.atlasTextures[i], created);
                        }
                    }
                }
                target = created;
            }

            if (fallbacks != null && fallbacks.Length > 0)
            {
                if (target.fallbackFontAssetTable == null)
                {
                    target.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>();
                }
                for (int i = 0; i < fallbacks.Length; i++)
                {
                    if (fallbacks[i] != null && !target.fallbackFontAssetTable.Contains(fallbacks[i]))
                    {
                        target.fallbackFontAssetTable.Add(fallbacks[i]);
                    }
                }
            }

            // Pre-populate standard ASCII & common digits/symbols cleanly
            target.TryAddCharacters(" 0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz!?:;.,+-*/()[]'\"&%#<>=", out _);
            EditorUtility.SetDirty(target);
            AssetDatabase.SaveAssets();
            return target;
        }

        static ARRoyaleThemeConfig LoadOrCreateTheme(TMP_FontAsset displayFont, TMP_FontAsset bodyFont)
        {
            var theme = AssetDatabase.LoadAssetAtPath<ARRoyaleThemeConfig>(ThemeAssetPath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<ARRoyaleThemeConfig>();
                AssetDatabase.CreateAsset(theme, ThemeAssetPath);
            }

            theme.DisplayFont = displayFont;
            theme.BodyFont = bodyFont ?? displayFont;
            EnsureMaterialPresets(displayFont, out Material ctaMat, out Material cleanPlumMat, out Material badgeMat);
            theme.DisplayOutlinedMaterial = ctaMat;
            theme.DisplayCleanPlumMaterial = cleanPlumMat;
            theme.DisplayBadgeNumbersMaterial = badgeMat;

            theme.BackgroundKingdom = LoadSprite(BgPath);
            theme.PanelCream = LoadSprite($"{PrimDir}/panel_cream_9slice.png");
            theme.SlotInset = LoadSprite($"{PrimDir}/slot_inset_9slice.png");
            theme.TicketDashed = LoadSprite($"{PrimDir}/ticket_dashed_9slice.png");
            theme.BtnBlue = LoadSprite($"{PrimDir}/btn_blue_9slice.png");
            theme.BtnGreen = LoadSprite($"{PrimDir}/btn_green_9slice.png");
            theme.BtnGold = LoadSprite($"{PrimDir}/btn_gold_9slice.png");
            theme.BtnCream = LoadSprite($"{PrimDir}/btn_cream_9slice.png");
            theme.BtnRed = LoadSprite($"{PrimDir}/btn_red_9slice.png");
            theme.BtnRedCircle = LoadSprite($"{PrimDir}/btn_red_circle.png");
            theme.ArReticleCorner = LoadSprite($"{PrimDir}/ar_reticle_corner.png");
            theme.SpeechTail = LoadSprite($"{PrimDir}/speech_tail.png");
            theme.RibbonRed = LoadSprite($"{PrimDir}/ribbon_red_9slice.png");
            theme.RibbonBlue = LoadSprite($"{PrimDir}/ribbon_blue_9slice.png");
            theme.PillTrack = LoadSprite($"{PrimDir}/pill_track_9slice.png");
            theme.PillBadge = LoadSprite($"{PrimDir}/pill_badge_9slice.png");
            theme.SliderFillBlue = LoadSprite($"{PrimDir}/slider_fill_blue_9slice.png");
            theme.SliderKnobGold = LoadSprite($"{PrimDir}/slider_knob_gold.png");
            theme.ElixirPip = LoadSprite($"{PrimDir}/elixir_pip.png");
            theme.ElixirPipCandy = LoadSprite($"{PrimDir}/elixir_pip_candy.png");
            theme.ElixirTrack = LoadSprite($"{PrimDir}/elixir_track_9slice.png");
            theme.HpBarFill = LoadSprite($"{PrimDir}/hp_bar_fill.png");
            theme.ScoreboardSilver = LoadSprite($"{PrimDir}/scoreboard_silver_9slice.png");

            theme.RibbonVictoryRed = LoadSprite($"{ResultsDir}/ribbon_victory_red.png");
            theme.RibbonDefeatBlue = LoadSprite($"{ResultsDir}/ribbon_defeat_blue.png");
            theme.PedestalBlueVelvet = LoadSprite($"{ResultsDir}/pedestal_blue_velvet.png");
            theme.ChestGoldenToy = LoadSprite($"{ResultsDir}/chest_golden_toy.png");
            theme.CrownGold3D = LoadSprite($"{ResultsDir}/crown_gold_3d.png");
            theme.CrownSilverOpp = LoadSprite($"{ResultsDir}/icon_crown_silver.png");
            theme.CrownVictoryTop = LoadSprite($"{ResultsDir}/crown_victory_top.png");
            theme.ChibiKingVictory = LoadSprite($"{ResultsDir}/chibi_king_victory.png");
            theme.ChibiKnightVictory = LoadSprite($"{ResultsDir}/chibi_knight_victory.png");
            theme.ChibiKnightDefeatDizzy = LoadSprite($"{ResultsDir}/chibi_knight_defeat_dizzy.png");
            theme.ChibiKingComfort = LoadSprite($"{ResultsDir}/chibi_king_comfort.png");
            theme.SunbeamBurst = LoadSprite($"{ResultsDir}/sunbeam_burst.png");
            theme.SparkleStar = LoadSprite($"{ResultsDir}/sparkle_star.png");
            theme.ConfettiPiece = LoadSprite($"{ResultsDir}/confetti_piece.png");

            theme.IconBack = LoadSprite($"{IconsDir}/icon_back.png");
            theme.IconBattle = LoadSprite($"{IconsDir}/icon_battle.png");
            theme.IconDeck = LoadSprite($"{IconsDir}/icon_deck.png");
            theme.IconWifiSwords = LoadSprite($"{IconsDir}/icon_wifi_swords.png");
            theme.IconGuide = LoadSprite($"{IconsDir}/icon_guide.png");
            theme.IconSettings = LoadSprite($"{IconsDir}/icon_settings.png");
            theme.IconHelp = LoadSprite($"{IconsDir}/icon_help.png");
            theme.IconCloseX = LoadSprite($"{IconsDir}/icon_close_x.png");
            theme.IconFlashlight = LoadSprite($"{IconsDir}/icon_flashlight.png");
            theme.IconRotateCamera = LoadSprite($"{IconsDir}/icon_rotate_camera.png");
            theme.IconEyeView = LoadSprite($"{IconsDir}/icon_eye_view.png");
            theme.IconZoomIn = LoadSprite($"{IconsDir}/icon_zoom_in.png");
            theme.IconZoomOut = LoadSprite($"{IconsDir}/icon_zoom_out.png");
            theme.IconMapPin = LoadSprite($"{IconsDir}/icon_map_pin.png");
            theme.IconArBracket = LoadSprite($"{IconsDir}/icon_ar_bracket.png");
            theme.IconCrownAnchor = LoadSprite($"{IconsDir}/icon_crown_anchor.png");
            theme.IconMusic = LoadSprite($"{IconsDir}/icon_music.png");
            theme.IconSfx = LoadSprite($"{IconsDir}/icon_sfx.png");
            theme.IconChat = LoadSprite($"{IconsDir}/icon_chat.png");
            theme.IconController = LoadSprite($"{IconsDir}/icon_controller.png");
            theme.IconGraphics = LoadSprite($"{IconsDir}/icon_graphics.png");
            theme.IconLanguage = LoadSprite($"{IconsDir}/icon_language.png");
            theme.IconDevice = LoadSprite($"{IconsDir}/icon_device.png");
            theme.IconWrench = LoadSprite($"{IconsDir}/icon_wrench.png");
            theme.IconElixir = LoadSprite($"{IconsDir}/icon_elixir.png");
            theme.IconKingCrown = LoadSprite($"{IconsDir}/icon_king_crown.png");
            theme.IconHp = LoadSprite($"{IconsDir}/icon_hp.png");
            theme.IconDamage = LoadSprite($"{IconsDir}/icon_damage.png");
            theme.IconSpeed = LoadSprite($"{IconsDir}/icon_speed.png");
            theme.IconCheckmark = LoadSprite($"{IconsDir}/icon_checkmark.png");
            theme.IconPause = LoadSprite($"{IconsDir}/icon_pause.png");
            theme.IconCopy = LoadSprite($"{IconsDir}/icon_copy.png");
            theme.IconRefresh = LoadSprite($"{IconsDir}/icon_refresh.png");
            theme.IconReplay = LoadSprite($"{IconsDir}/icon_replay.png");
            theme.IconPlus = LoadSprite($"{IconsDir}/icon_plus.png");
            theme.IconMinus = LoadSprite($"{IconsDir}/icon_minus.png");
            theme.IconMapPinLight = LoadSprite($"{IconsDir}/icon_map_pin_light.png");
            theme.IconTrophyGold = LoadSprite($"{IconsDir}/icon_trophy_gold.png");
            theme.IconTrophyLoss = LoadSprite($"{IconsDir}/icon_trophy_loss.png");
            theme.IconCoinStack = LoadSprite($"{IconsDir}/icon_coin_stack.png");
            theme.IconElixirShard = LoadSprite($"{IconsDir}/icon_elixir_shard.png");
            theme.IconXpStar = LoadSprite($"{IconsDir}/icon_xp_star.png");
            theme.IconShare = LoadSprite($"{IconsDir}/icon_share.png");
            theme.IconArrowRight = LoadSprite($"{IconsDir}/icon_arrow_right.png");

            EditorUtility.SetDirty(theme);
            return theme;
        }

        static void EnsureMaterialPresets(TMP_FontAsset displayFont, out Material ctaMat, out Material cleanPlumMat, out Material badgeMat)
        {
            ctaMat = null;
            cleanPlumMat = null;
            badgeMat = null;
            if (displayFont == null || displayFont.material == null)
            {
                return;
            }

            EnsureFolder(FontsDir, "Materials");
            string matDir = $"{FontsDir}/Materials";

            Material CreateOrReset(string fileName)
            {
                string path = $"{matDir}/{fileName}";
                Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null)
                {
                    m = new Material(displayFont.material);
                    AssetDatabase.CreateAsset(m, path);
                }
                else
                {
                    m.shader = displayFont.material.shader;
                    m.CopyPropertiesFromMaterial(displayFont.material);
                }
                return m;
            }

            Color32 plumInk = new Color32(0x2A, 0x1E, 0x3D, 0xFF);
            Color underlayCol = new Color(0x1A / 255f, 0x10 / 255f, 0x2B / 255f, 0.75f);

            ctaMat = CreateOrReset("TitanOne_ToyOutline_CTA.mat");
            ctaMat.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
            ctaMat.SetColor(ShaderUtilities.ID_OutlineColor, plumInk);
            ctaMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.20f);
            ctaMat.EnableKeyword("OUTLINE_ON");
            ctaMat.SetColor(ShaderUtilities.ID_UnderlayColor, underlayCol);
            ctaMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            ctaMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.55f);
            ctaMat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.25f);
            ctaMat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.06f);
            ctaMat.EnableKeyword("UNDERLAY_ON");
            EditorUtility.SetDirty(ctaMat);

            cleanPlumMat = CreateOrReset("TitanOne_CleanPlum.mat");
            cleanPlumMat.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
            cleanPlumMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0f);
            cleanPlumMat.DisableKeyword("OUTLINE_ON");
            cleanPlumMat.DisableKeyword("UNDERLAY_ON");
            EditorUtility.SetDirty(cleanPlumMat);

            badgeMat = CreateOrReset("TitanOne_BadgeNumbers.mat");
            badgeMat.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
            badgeMat.SetColor(ShaderUtilities.ID_OutlineColor, plumInk);
            badgeMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
            badgeMat.EnableKeyword("OUTLINE_ON");
            badgeMat.SetColor(ShaderUtilities.ID_UnderlayColor, underlayCol);
            badgeMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            badgeMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.40f);
            badgeMat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.12f);
            badgeMat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.04f);
            badgeMat.EnableKeyword("UNDERLAY_ON");
            EditorUtility.SetDirty(badgeMat);
        }

        // =================================================================
        // 1. SafeAreaFitter.prefab
        // =================================================================
        static void BuildSafeAreaFitterPrefab()
        {
            var go = new GameObject("SafeAreaFitter", typeof(RectTransform), typeof(SafeAreaFitter));
            RectTransform rt = go.GetComponent<RectTransform>();
            StretchFull(rt);
            SaveAndDestroy(go, $"{ComponentsDir}/SafeAreaFitter.prefab");
        }

        // =================================================================
        // 2. ToyPanel.prefab (Marshmallow-cream panel + optional Ribbon + Red X)
        // =================================================================
        static void BuildToyPanelPrefab(ARRoyaleThemeConfig theme)
        {
            var root = new GameObject("ToyPanel", typeof(RectTransform), typeof(Image), typeof(ToyPanel));
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(680f, 440f);

            Image bg = root.GetComponent<Image>();
            bg.sprite = theme.PanelCream;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 1.6f;
            bg.color = Color.white;

            var contentGo = new GameObject("ContentRoot", typeof(RectTransform));
            contentGo.transform.SetParent(root.transform, false);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            StretchFull(contentRt);
            contentRt.offsetMin = new Vector2(28f, 24f);
            contentRt.offsetMax = new Vector2(-28f, -34f);

            // Optional Top Overlapping Ribbon Header
            var ribbonGo = new GameObject("ToyRibbonHeader", typeof(RectTransform), typeof(Image));
            ribbonGo.transform.SetParent(root.transform, false);
            RectTransform ribRt = ribbonGo.GetComponent<RectTransform>();
            ribRt.anchorMin = new Vector2(0.5f, 1f);
            ribRt.anchorMax = new Vector2(0.5f, 1f);
            ribRt.pivot = new Vector2(0.5f, 0.5f);
            ribRt.anchoredPosition = new Vector2(0f, 4f);
            ribRt.sizeDelta = new Vector2(460f, 74f);
            Image ribBg = ribbonGo.GetComponent<Image>();
            ribBg.sprite = theme.RibbonRed;
            ribBg.type = Image.Type.Sliced;
            ribBg.pixelsPerUnitMultiplier = 1.6f;
            ribBg.raycastTarget = false;

            TMP_Text ribText = CreateTmp("RibbonLabel", ribbonGo.transform, "PANEL HEADER", 24f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayOutlinedMaterial != null)
            {
                ribText.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            }
            StretchFull(ribText.rectTransform);
            ribText.textWrappingMode = TextWrappingModes.NoWrap;
            ribText.enableAutoSizing = true;
            ribText.fontSizeMin = 17f;
            ribText.fontSizeMax = 24f;
            ribText.rectTransform.offsetMin = new Vector2(100f, 12f);
            ribText.rectTransform.offsetMax = new Vector2(-100f, -14f);

            // Optional Overlapping Glossy Red X Close Button
            GameObject closeGo = CreateToyButtonObject("CloseButton", root.transform, ToyButtonVariant.RedIcon, theme.IconCloseX, string.Empty, theme, new Vector2(68f, 68f));
            RectTransform closeRt = closeGo.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(0.5f, 0.5f);
            closeRt.anchoredPosition = new Vector2(-8f, -8f);
            ToyButton closeBtn = closeGo.GetComponent<ToyButton>();

            root.GetComponent<ToyPanel>().BindReferences(bg, contentRt, ribbonGo, ribBg, ribText, closeBtn, theme);
            SaveAndDestroy(root, $"{ComponentsDir}/ToyPanel.prefab");
        }

        // =================================================================
        // 3. ToyButton.prefab
        // =================================================================
        static void BuildToyButtonPrefab(ARRoyaleThemeConfig theme)
        {
            GameObject go = CreateToyButtonObject("ToyButton", null, ToyButtonVariant.Blue, theme.IconDamage, "ACTION", theme, new Vector2(280f, 88f));
            SaveAndDestroy(go, $"{ComponentsDir}/ToyButton.prefab");
        }

        // =================================================================
        // 4. ToyToggleSwitch.prefab
        // =================================================================
        static void BuildToyToggleSwitchPrefab(ARRoyaleThemeConfig theme)
        {
            var root = new GameObject("ToyToggleSwitch", typeof(RectTransform), typeof(Toggle), typeof(ToyToggleSwitch), typeof(ToyButtonJuice));
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(120f, 52f);

            var trackGo = new GameObject("Track", typeof(RectTransform), typeof(Image));
            trackGo.transform.SetParent(root.transform, false);
            StretchFull(trackGo.GetComponent<RectTransform>());
            Image trackImg = trackGo.GetComponent<Image>();
            trackImg.sprite = theme.PillTrack;
            trackImg.type = Image.Type.Sliced;
            trackImg.pixelsPerUnitMultiplier = 1.65f;
            trackImg.color = theme.ToggleBeigeOff;

            TMP_Text stateLbl = CreateTmp("StateLabel", trackGo.transform, "OFF", 20f, theme.DisplayFont, theme.MutedSubtext, TextAlignmentOptions.Center);
            stateLbl.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            stateLbl.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            stateLbl.rectTransform.sizeDelta = new Vector2(56f, 34f);
            stateLbl.rectTransform.anchoredPosition = new Vector2(16f, 0f);

            var knobGo = new GameObject("Knob", typeof(RectTransform), typeof(Image));
            knobGo.transform.SetParent(trackGo.transform, false);
            RectTransform knobRt = knobGo.GetComponent<RectTransform>();
            knobRt.anchorMin = new Vector2(0.5f, 0.5f);
            knobRt.anchorMax = new Vector2(0.5f, 0.5f);
            knobRt.sizeDelta = new Vector2(40f, 40f);
            knobRt.anchoredPosition = new Vector2(-28f, 0f);
            Image knobImg = knobGo.GetComponent<Image>();
            knobImg.sprite = theme.PillBadge != null ? theme.PillBadge : theme.PillTrack;
            knobImg.type = Image.Type.Simple;
            knobImg.preserveAspect = true;
            knobImg.color = Color.white;
            knobImg.raycastTarget = false;

            Toggle toggle = root.GetComponent<Toggle>();
            toggle.targetGraphic = trackImg;
            toggle.graphic = null;
            toggle.isOn = false;

            root.GetComponent<ToyToggleSwitch>().BindReferences(toggle, trackImg, knobRt, stateLbl, theme);
            SaveAndDestroy(root, $"{ComponentsDir}/ToyToggleSwitch.prefab");
        }

        // =================================================================
        // 5. ToySlider.prefab
        // =================================================================
        static void BuildToySliderPrefab(ARRoyaleThemeConfig theme)
        {
            var root = new GameObject("ToySlider", typeof(RectTransform), typeof(Slider), typeof(ToySlider));
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(420f, 44f);

            var bgGo = new GameObject("TrackBackground", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(root.transform, false);
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.5f);
            bgRt.anchorMax = new Vector2(1f, 0.5f);
            bgRt.sizeDelta = new Vector2(0f, 20f);
            Image bgImg = bgGo.GetComponent<Image>();
            bgImg.sprite = theme.PillTrack;
            bgImg.type = Image.Type.Sliced;
            bgImg.pixelsPerUnitMultiplier = 3.5f;
            bgImg.color = theme.SliderTrackBeige;

            var fillAreaGo = new GameObject("Fill Area", typeof(RectTransform));
            fillAreaGo.transform.SetParent(root.transform, false);
            RectTransform faRt = fillAreaGo.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.5f);
            faRt.anchorMax = new Vector2(1f, 0.5f);
            faRt.sizeDelta = new Vector2(-12f, 18f);

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(fillAreaGo.transform, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            StretchFull(fillRt);
            Image fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = theme.SliderFillBlue;
            fillImg.type = Image.Type.Sliced;
            fillImg.pixelsPerUnitMultiplier = 3.5f;
            fillImg.color = Color.white;

            var handleAreaGo = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleAreaGo.transform.SetParent(root.transform, false);
            RectTransform haRt = handleAreaGo.GetComponent<RectTransform>();
            StretchFull(haRt);
            haRt.offsetMin = new Vector2(18f, 0f);
            haRt.offsetMax = new Vector2(-18f, 0f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(handleAreaGo.transform, false);
            RectTransform hRt = handleGo.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(40f, 40f);
            Image knobImg = handleGo.GetComponent<Image>();
            knobImg.sprite = theme.SliderKnobGold;
            knobImg.preserveAspect = true;
            knobImg.color = Color.white;

            Slider slider = root.GetComponent<Slider>();
            slider.fillRect = fillRt;
            slider.handleRect = hRt;
            slider.targetGraphic = knobImg;
            slider.direction = Slider.Direction.LeftToRight;
            slider.value = 0.72f;

            root.GetComponent<ToySlider>().BindReferences(slider, bgImg, fillImg, knobImg, null, theme);
            SaveAndDestroy(root, $"{ComponentsDir}/ToySlider.prefab");
        }

        // =================================================================
        // 6. BottomNavDock.prefab
        // =================================================================
        static void BuildBottomNavDockPrefab(ARRoyaleThemeConfig theme)
        {
            var root = new GameObject("BottomNavDock", typeof(RectTransform), typeof(Image), typeof(BottomNavDock));
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(820f, 108f);

            Image dockBg = root.GetComponent<Image>();
            dockBg.sprite = theme.PanelCream;
            dockBg.type = Image.Type.Sliced;
            dockBg.pixelsPerUnitMultiplier = 1.65f;
            dockBg.color = Color.white;

            var layoutGo = new GameObject("TabsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            layoutGo.transform.SetParent(root.transform, false);
            StretchFull(layoutGo.GetComponent<RectTransform>());
            var hlg = layoutGo.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(16, 16, 8, 12);
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            string[] titles = { "Battle", "Deck", "2P Wi-Fi", "Guide" };
            Sprite[] icons = { theme.IconBattle, theme.IconDeck, theme.IconWifiSwords, theme.IconGuide };
            var slots = new BottomNavDock.TabSlot[4];

            for (int i = 0; i < 4; i++)
            {
                var tabGo = new GameObject($"Tab_{titles[i].Replace(" ", "")}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(ToyButtonJuice));
                tabGo.transform.SetParent(layoutGo.transform, false);
                Image hitImg = tabGo.GetComponent<Image>();
                hitImg.color = new Color(1f, 1f, 1f, 0.004f);

                // Inner CardLift wrapper pops +12px above dock top edge without HorizontalLayoutGroup resetting it
                var liftGo = new GameObject("CardLift", typeof(RectTransform), typeof(Image));
                liftGo.transform.SetParent(tabGo.transform, false);
                RectTransform liftRt = liftGo.GetComponent<RectTransform>();
                StretchFull(liftRt);
                if (i == 0) liftRt.offsetMax = new Vector2(0f, 12f);

                Image pillBg = liftGo.GetComponent<Image>();
                pillBg.sprite = theme.BtnBlue;
                pillBg.type = Image.Type.Sliced;
                pillBg.pixelsPerUnitMultiplier = 1.65f;
                pillBg.raycastTarget = false;
                pillBg.enabled = i == 0;

                var inner = new GameObject("Visuals", typeof(RectTransform), typeof(VerticalLayoutGroup));
                inner.transform.SetParent(liftGo.transform, false);
                StretchFull(inner.GetComponent<RectTransform>());
                var vlg = inner.GetComponent<VerticalLayoutGroup>();
                vlg.padding = new RectOffset(6, 6, 8, 12);
                vlg.spacing = 4f;
                vlg.childAlignment = TextAnchor.MiddleCenter;
                vlg.childControlWidth = false;
                vlg.childControlHeight = false;

                var icoGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icoGo.transform.SetParent(inner.transform, false);
                icoGo.GetComponent<RectTransform>().sizeDelta = new Vector2(48f, 48f);
                Image icoImg = icoGo.GetComponent<Image>();
                icoImg.sprite = icons[i];
                icoImg.preserveAspect = true;
                icoImg.raycastTarget = false;

                TMP_Text lbl = CreateTmp("Label", inner.transform, titles[i], 21f, i == 0 ? theme.DisplayFont : theme.BodyFont, i == 0 ? Color.white : theme.PlumInk, TextAlignmentOptions.Center);
                if (i == 0 && theme.DisplayOutlinedMaterial != null) lbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
                lbl.textWrappingMode = TextWrappingModes.NoWrap;
                lbl.rectTransform.sizeDelta = new Vector2(184f, 26f);

                Button btn = tabGo.GetComponent<Button>();
                btn.targetGraphic = hitImg;
                btn.transition = Selectable.Transition.None;

                slots[i] = new BottomNavDock.TabSlot
                {
                    Button = btn,
                    Container = liftRt,
                    ActivePillBg = pillBg,
                    Icon = icoImg,
                    Label = lbl,
                };
            }

            root.GetComponent<BottomNavDock>().BindReferences(slots, theme);
            SaveAndDestroy(root, $"{ComponentsDir}/BottomNavDock.prefab");
        }

        // =================================================================
        // 7. TroopCardWidget.prefab
        // =================================================================
        static void BuildTroopCardWidgetPrefab(ARRoyaleThemeConfig theme)
        {
            var root = new GameObject("TroopCardWidget", typeof(RectTransform), typeof(Button), typeof(ToyButtonJuice), typeof(TroopCardWidget));
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(168f, 210f);

            var visualGo = new GameObject("VisualRoot", typeof(RectTransform));
            visualGo.transform.SetParent(root.transform, false);
            StretchFull(visualGo.GetComponent<RectTransform>());
            RectTransform visualRt = visualGo.GetComponent<RectTransform>();

            // Selected Golden Glow behind card (expanded +5px without altering GridLayoutGroup cell bounds)
            var glowGo = new GameObject("SelectedGlow", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            glowGo.transform.SetParent(visualRt, false);
            glowGo.GetComponent<LayoutElement>().ignoreLayout = true;
            StretchFull(glowGo.GetComponent<RectTransform>());
            glowGo.GetComponent<RectTransform>().offsetMin = new Vector2(-5f, -5f);
            glowGo.GetComponent<RectTransform>().offsetMax = new Vector2(5f, 5f);
            Image glowImg = glowGo.GetComponent<Image>();
            glowImg.sprite = theme.BtnGold;
            glowImg.type = Image.Type.Sliced;
            glowImg.pixelsPerUnitMultiplier = 1.8f;
            glowImg.raycastTarget = false;
            glowGo.SetActive(false);

            // Cream Card Frame
            var frameGo = new GameObject("Frame", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(visualRt, false);
            StretchFull(frameGo.GetComponent<RectTransform>());
            Image frameImg = frameGo.GetComponent<Image>();
            frameImg.sprite = theme.BtnCream;
            frameImg.type = Image.Type.Sliced;
            frameImg.pixelsPerUnitMultiplier = 1.8f;

            // Portrait Art Window
            var artGo = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
            artGo.transform.SetParent(visualRt, false);
            RectTransform artRt = artGo.GetComponent<RectTransform>();
            artRt.anchorMin = new Vector2(0f, 0.24f);
            artRt.anchorMax = new Vector2(1f, 1f);
            artRt.offsetMin = new Vector2(12f, 2f);
            artRt.offsetMax = new Vector2(-12f, -10f);
            Image artImg = artGo.GetComponent<Image>();
            artImg.preserveAspect = true;
            artImg.raycastTarget = false;

            // Dim Overlay (when unaffordable)
            var dimGo = new GameObject("DimOverlay", typeof(RectTransform), typeof(Image));
            dimGo.transform.SetParent(visualRt, false);
            StretchFull(dimGo.GetComponent<RectTransform>());
            Image dimImg = dimGo.GetComponent<Image>();
            dimImg.sprite = theme.PanelCream;
            dimImg.type = Image.Type.Sliced;
            dimImg.color = new Color(0.18f, 0.15f, 0.25f, 0.45f);
            dimImg.raycastTarget = false;
            dimGo.SetActive(false);

            // Bottom Name Plate
            TMP_Text nameLbl = CreateTmp("CardName", visualRt, "Footman", 19f, theme.BodyFont, theme.PlumInk, TextAlignmentOptions.Center);
            nameLbl.rectTransform.anchorMin = new Vector2(0f, 0.05f);
            nameLbl.rectTransform.anchorMax = new Vector2(1f, 0.24f);
            nameLbl.rectTransform.offsetMin = new Vector2(10f, 4f);
            nameLbl.rectTransform.offsetMax = new Vector2(-10f, 0f);
            nameLbl.textWrappingMode = TextWrappingModes.NoWrap;

            // Top-Left Purple Elixir Droplet Badge
            var elxGo = new GameObject("ElixirBadge", typeof(RectTransform), typeof(Image));
            elxGo.transform.SetParent(visualRt, false);
            RectTransform elxRt = elxGo.GetComponent<RectTransform>();
            elxRt.anchorMin = new Vector2(0f, 1f);
            elxRt.anchorMax = new Vector2(0f, 1f);
            elxRt.sizeDelta = new Vector2(38f, 42f);
            elxRt.anchoredPosition = new Vector2(6f, -6f);
            Image elxImg = elxGo.GetComponent<Image>();
            elxImg.sprite = theme.IconElixir;
            elxImg.preserveAspect = true;
            elxImg.raycastTarget = false;

            TMP_Text costLbl = CreateTmp("Cost", elxRt, "2", 16f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayBadgeNumbersMaterial != null) costLbl.fontSharedMaterial = theme.DisplayBadgeNumbersMaterial;
            else if (theme.DisplayOutlinedMaterial != null) costLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(costLbl.rectTransform);
            costLbl.rectTransform.offsetMin = new Vector2(0f, -4f);
            costLbl.rectTransform.offsetMax = new Vector2(0f, -19f);
            costLbl.margin = new Vector4(0f, 2f, 0f, 0f);

            // Top-Right Green Checkmark Badge
            var chkGo = new GameObject("CheckBadge", typeof(RectTransform), typeof(Image));
            chkGo.transform.SetParent(visualRt, false);
            RectTransform chkRt = chkGo.GetComponent<RectTransform>();
            chkRt.anchorMin = new Vector2(1f, 1f);
            chkRt.anchorMax = new Vector2(1f, 1f);
            chkRt.sizeDelta = new Vector2(32f, 32f);
            chkRt.anchoredPosition = new Vector2(-6f, -6f);
            Image chkImg = chkGo.GetComponent<Image>();
            chkImg.sprite = theme.IconCheckmark;
            chkImg.preserveAspect = true;
            chkImg.raycastTarget = false;

            Button btn = root.GetComponent<Button>();
            btn.targetGraphic = frameImg;
            btn.transition = Selectable.Transition.None;

            root.GetComponent<TroopCardWidget>().BindReferences(btn, visualRt, frameImg, glowImg, artImg, costLbl, nameLbl, chkGo, dimGo, theme);
            SaveAndDestroy(root, $"{ComponentsDir}/TroopCardWidget.prefab");
        }

        // =================================================================
        // 8. TowerHealthBar.prefab
        // =================================================================
        static void BuildBattleDockPrefab(ARRoyaleThemeConfig theme)
        {
            var root = new GameObject("BattleDock", typeof(RectTransform), typeof(Image), typeof(BattleDock));
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-18f, 10f);
            rt.sizeDelta = new Vector2(1040f, 172f);

            Image dockBg = root.GetComponent<Image>();
            dockBg.sprite = theme.PanelCream;
            dockBg.type = Image.Type.Sliced;
            dockBg.pixelsPerUnitMultiplier = 1.6f;
            dockBg.color = Color.white;
            dockBg.raycastTarget = false;

            // --- Left / Stats & Elixir Side ---
            var statsGo = new GameObject("EnergyAndBaseSection", typeof(RectTransform));
            statsGo.transform.SetParent(root.transform, false);
            RectTransform statsRt = statsGo.GetComponent<RectTransform>();

            // Top row inside Stats: Blue Crown badge + YOU · KING 3000 + L/R tower bars
            var crownBadgeGo = new GameObject("OwnCrownBadge", typeof(RectTransform), typeof(Image));
            crownBadgeGo.transform.SetParent(statsRt, false);
            RectTransform crBadgeRt = crownBadgeGo.GetComponent<RectTransform>();
            crBadgeRt.anchorMin = new Vector2(0f, 1f);
            crBadgeRt.anchorMax = new Vector2(0f, 1f);
            crBadgeRt.pivot = new Vector2(0f, 1f);
            crBadgeRt.anchoredPosition = new Vector2(2f, -4f);
            crBadgeRt.sizeDelta = new Vector2(52f, 52f);
            Image crBadgeBg = crownBadgeGo.GetComponent<Image>();
            crBadgeBg.sprite = theme.BtnBlue;
            crBadgeBg.type = Image.Type.Sliced;
            crBadgeBg.pixelsPerUnitMultiplier = 1.65f;
            crBadgeBg.raycastTarget = false;

            var crIcoGo = new GameObject("CrownIcon", typeof(RectTransform), typeof(Image));
            crIcoGo.transform.SetParent(crBadgeRt, false);
            RectTransform crIcoRt = crIcoGo.GetComponent<RectTransform>();
            StretchFull(crIcoRt);
            crIcoRt.offsetMin = new Vector2(9f, 10f);
            crIcoRt.offsetMax = new Vector2(-9f, -7f);
            Image crIcoImg = crIcoGo.GetComponent<Image>();
            crIcoImg.sprite = theme.IconKingCrown;
            crIcoImg.preserveAspect = true;
            crIcoImg.raycastTarget = false;

            TMP_Text youPrefix = CreateTmp("YouKingPrefix", statsRt, "YOU · KING", 20f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Left);
            youPrefix.rectTransform.anchorMin = new Vector2(0f, 1f);
            youPrefix.rectTransform.anchorMax = new Vector2(0f, 1f);
            youPrefix.rectTransform.pivot = new Vector2(0f, 1f);
            youPrefix.rectTransform.anchoredPosition = new Vector2(62f, -3f);
            youPrefix.rectTransform.sizeDelta = new Vector2(124f, 26f);
            youPrefix.textWrappingMode = TextWrappingModes.NoWrap;

            TMP_Text ownHpLbl = CreateTmp("OwnBaseHpLabel", statsRt, "3000", 21f, theme.DisplayFont, theme.ActionBlue, TextAlignmentOptions.Left);
            ownHpLbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            ownHpLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            ownHpLbl.rectTransform.pivot = new Vector2(0f, 1f);
            ownHpLbl.rectTransform.offsetMin = new Vector2(182f, -29f);
            ownHpLbl.rectTransform.offsetMax = new Vector2(-4f, -3f);
            ownHpLbl.textWrappingMode = TextWrappingModes.NoWrap;

            // Slim Own King HP Bar
            CreateCompactBar(statsRt, "OwnBaseBar", new Vector2(62f, -31f), new Vector2(272f, 10f), theme, theme.ActionBlue, out Image ownBaseFill);

            // L & R Side Tower compact HP readouts + slim bars
            var leftIcoGo = new GameObject("OwnLeftIco", typeof(RectTransform), typeof(Image));
            leftIcoGo.transform.SetParent(statsRt, false);
            RectTransform lIcoRt = leftIcoGo.GetComponent<RectTransform>();
            lIcoRt.anchorMin = new Vector2(0f, 1f);
            lIcoRt.anchorMax = new Vector2(0f, 1f);
            lIcoRt.pivot = new Vector2(0f, 1f);
            lIcoRt.anchoredPosition = new Vector2(62f, -47f);
            lIcoRt.sizeDelta = new Vector2(16f, 16f);
            Image lIcoImg = leftIcoGo.GetComponent<Image>();
            lIcoImg.sprite = theme.IconHp;
            lIcoImg.color = theme.ActionBlue;
            lIcoImg.preserveAspect = true;
            lIcoImg.raycastTarget = false;

            TMP_Text ownLeftLbl = CreateTmp("OwnLeftTowerLabel", statsRt, "L 1500", 15f, theme.BodyFont, theme.MutedSubtext, TextAlignmentOptions.Left);
            ownLeftLbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            ownLeftLbl.rectTransform.anchorMax = new Vector2(0f, 1f);
            ownLeftLbl.rectTransform.pivot = new Vector2(0f, 1f);
            ownLeftLbl.rectTransform.anchoredPosition = new Vector2(82f, -44f);
            ownLeftLbl.rectTransform.sizeDelta = new Vector2(78f, 20f);
            ownLeftLbl.textWrappingMode = TextWrappingModes.NoWrap;

            CreateCompactBar(statsRt, "OwnLeftBar", new Vector2(82f, -65f), new Vector2(102f, 7f), theme, theme.ActionBlue, out Image ownLeftFill);

            TMP_Text ownRightLbl = CreateTmp("OwnRightTowerLabel", statsRt, "R 1500", 15f, theme.BodyFont, theme.MutedSubtext, TextAlignmentOptions.Left);
            ownRightLbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            ownRightLbl.rectTransform.anchorMax = new Vector2(0f, 1f);
            ownRightLbl.rectTransform.pivot = new Vector2(0f, 1f);
            ownRightLbl.rectTransform.anchoredPosition = new Vector2(196f, -44f);
            ownRightLbl.rectTransform.sizeDelta = new Vector2(78f, 20f);
            ownRightLbl.textWrappingMode = TextWrappingModes.NoWrap;

            CreateCompactBar(statsRt, "OwnRightBar", new Vector2(196f, -65f), new Vector2(102f, 7f), theme, theme.ActionBlue, out Image ownRightFill);

            // Bottom row inside Stats: Glossy Purple Elixir Droplet + Chibi 10-pip Candy Track + optional "7 / 10" badge
            var orbGo = new GameObject("ElixirOrb", typeof(RectTransform), typeof(Image));
            orbGo.transform.SetParent(statsRt, false);
            RectTransform orbRt = orbGo.GetComponent<RectTransform>();
            orbRt.anchorMin = new Vector2(0f, 0f);
            orbRt.anchorMax = new Vector2(0f, 0f);
            orbRt.pivot = new Vector2(0f, 0f);
            orbRt.anchoredPosition = new Vector2(2f, 4f);
            orbRt.sizeDelta = new Vector2(44f, 50f);
            Image orbImg = orbGo.GetComponent<Image>();
            orbImg.sprite = theme.IconElixir;
            orbImg.preserveAspect = true;
            orbImg.raycastTarget = false;

            TMP_Text energyNumLbl = CreateTmp("EnergyNumLabel", orbRt, "7", 20f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayBadgeNumbersMaterial != null) energyNumLbl.fontSharedMaterial = theme.DisplayBadgeNumbersMaterial;
            else if (theme.DisplayOutlinedMaterial != null) energyNumLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(energyNumLbl.rectTransform);
            energyNumLbl.rectTransform.offsetMin = new Vector2(0f, -4f);
            energyNumLbl.rectTransform.offsetMax = new Vector2(0f, -20f);
            energyNumLbl.margin = new Vector4(0f, 2f, 0f, 0f);
            energyNumLbl.textWrappingMode = TextWrappingModes.NoWrap;

            var trackGo = new GameObject("EnergyBarBg", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            trackGo.transform.SetParent(statsRt, false);
            RectTransform trackRt = trackGo.GetComponent<RectTransform>();
            trackRt.anchorMin = new Vector2(0f, 0f);
            trackRt.anchorMax = new Vector2(1f, 0f);
            trackRt.pivot = new Vector2(0.5f, 0f);
            trackRt.offsetMin = new Vector2(48f, 8f);
            trackRt.offsetMax = new Vector2(-64f, 44f);
            Image trackBg = trackGo.GetComponent<Image>();
            trackBg.sprite = theme.ElixirTrack != null ? theme.ElixirTrack : theme.SlotInset;
            trackBg.type = Image.Type.Sliced;
            trackBg.pixelsPerUnitMultiplier = 2.0f;
            trackBg.color = Color.white;
            trackBg.raycastTarget = false;

            var segHlg = trackGo.GetComponent<HorizontalLayoutGroup>();
            segHlg.padding = new RectOffset(6, 6, 5, 5);
            segHlg.spacing = 3f;
            segHlg.childControlWidth = true;
            segHlg.childControlHeight = true;
            segHlg.childForceExpandWidth = true;
            segHlg.childForceExpandHeight = true;

            var energySegs = new Image[10];
            Sprite candySprite = theme.ElixirPipCandy != null ? theme.ElixirPipCandy : theme.ElixirPip;
            for (int s = 0; s < 10; s++)
            {
                var segGo = new GameObject($"Seg_{s}", typeof(RectTransform), typeof(Image));
                segGo.transform.SetParent(trackRt, false);
                Image segImg = segGo.GetComponent<Image>();
                segImg.sprite = candySprite;
                segImg.type = Image.Type.Sliced;
                segImg.pixelsPerUnitMultiplier = 1.8f;
                segImg.color = s < 7 ? Color.white : new Color(0.26f, 0.14f, 0.35f, 0.90f);
                segImg.raycastTarget = false;
                energySegs[s] = segImg;
            }

            var fracBgGo = new GameObject("ElixirReadoutPill", typeof(RectTransform), typeof(Image));
            fracBgGo.transform.SetParent(statsRt, false);
            RectTransform fBgRt = fracBgGo.GetComponent<RectTransform>();
            fBgRt.anchorMin = new Vector2(1f, 0f);
            fBgRt.anchorMax = new Vector2(1f, 0f);
            fBgRt.pivot = new Vector2(1f, 0f);
            fBgRt.anchoredPosition = new Vector2(-2f, 11f);
            fBgRt.sizeDelta = new Vector2(58f, 30f);
            Image fBgImg = fracBgGo.GetComponent<Image>();
            fBgImg.sprite = theme.SlotInset;
            fBgImg.type = Image.Type.Sliced;
            fBgImg.pixelsPerUnitMultiplier = 2.2f;
            fBgImg.raycastTarget = false;

            TMP_Text elixirFracLbl = CreateTmp("ElixirReadoutLabel", fBgRt, "7 / 10", 15f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Center);
            StretchFull(elixirFracLbl.rectTransform);
            elixirFracLbl.textWrappingMode = TextWrappingModes.NoWrap;

            // --- Right / Playable Hand & NEXT Side ---
            var handGo = new GameObject("HandDockSection", typeof(RectTransform));
            handGo.transform.SetParent(root.transform, false);
            RectTransform handRt = handGo.GetComponent<RectTransform>();

            var cardsRowGo = new GameObject("CardsRow", typeof(RectTransform));
            cardsRowGo.transform.SetParent(handRt, false);
            RectTransform cardsRowRt = cardsRowGo.GetComponent<RectTransform>();

            string[] previewNames = { "Footman", "Archer", "Swarm", "Bulwark" };
            string[] previewCosts = { "2", "3", "3", "5" };
            Sprite[] previewIcons = new Sprite[5];
            for (int k = 0; k < 5; k++)
            {
                previewIcons[k] = LoadSprite($"Assets/_Project/Art/UI/CardIcon_{k}.png");
            }

            var cardSlots = new CardSlotView[4];
            for (int c = 0; c < 4; c++)
            {
                float slotX = -198f + c * 132f;
                cardSlots[c] = BuildBattleCardSlot($"CardSlot_{c}", cardsRowRt, c, new Vector2(slotX, 0f), previewNames[c], previewCosts[c], previewIcons[c], theme);
            }

            // NEXT mini card preview
            var nextGo = new GameObject("NextCardPreview", typeof(RectTransform));
            nextGo.transform.SetParent(handRt, false);
            RectTransform nextRt = nextGo.GetComponent<RectTransform>();

            TMP_Text nextHdr = CreateTmp("NextTitle", nextRt, "NEXT", 13f, theme.DisplayFont, theme.MutedSubtext, TextAlignmentOptions.Center);
            nextHdr.rectTransform.anchorMin = new Vector2(0f, 1f);
            nextHdr.rectTransform.anchorMax = new Vector2(1f, 1f);
            nextHdr.rectTransform.pivot = new Vector2(0.5f, 1f);
            nextHdr.rectTransform.anchoredPosition = Vector2.zero;
            nextHdr.rectTransform.sizeDelta = new Vector2(0f, 18f);
            nextHdr.textWrappingMode = TextWrappingModes.NoWrap;

            var nextFrameGo = new GameObject("NextCardFrame", typeof(RectTransform), typeof(Image));
            nextFrameGo.transform.SetParent(nextRt, false);
            RectTransform nfRt = nextFrameGo.GetComponent<RectTransform>();
            nfRt.anchorMin = new Vector2(0.5f, 0f);
            nfRt.anchorMax = new Vector2(0.5f, 0f);
            nfRt.pivot = new Vector2(0.5f, 0f);
            nfRt.anchoredPosition = new Vector2(0f, 4f);
            nfRt.sizeDelta = new Vector2(84f, 102f);
            Image nextBg = nextFrameGo.GetComponent<Image>();
            nextBg.sprite = theme.PanelCream;
            nextBg.type = Image.Type.Sliced;
            nextBg.pixelsPerUnitMultiplier = 1.9f;
            nextBg.color = Color.white;
            nextBg.raycastTarget = false;

            // Exact 1:1 square icon box so square card portrait fills 100% cleanly without side gaps
            var nextPortGo = new GameObject("NextCardIcon", typeof(RectTransform), typeof(Image));
            nextPortGo.transform.SetParent(nfRt, false);
            RectTransform npRt = nextPortGo.GetComponent<RectTransform>();
            npRt.anchorMin = new Vector2(0.5f, 1f);
            npRt.anchorMax = new Vector2(0.5f, 1f);
            npRt.pivot = new Vector2(0.5f, 1f);
            npRt.anchoredPosition = new Vector2(0f, -5f);
            npRt.sizeDelta = new Vector2(72f, 72f);
            Image nextIconImg = nextPortGo.GetComponent<Image>();
            nextIconImg.sprite = previewIcons[4];
            nextIconImg.preserveAspect = true;
            nextIconImg.raycastTarget = false;

            TMP_Text nextLbl = CreateTmp("NextCardLabel", nfRt, "Skyraider", 12f, theme.BodyFont, theme.PlumInk, TextAlignmentOptions.Center);
            nextLbl.rectTransform.anchorMin = new Vector2(0f, 0.03f);
            nextLbl.rectTransform.anchorMax = new Vector2(1f, 0.22f);
            nextLbl.rectTransform.offsetMin = new Vector2(3f, 0f);
            nextLbl.rectTransform.offsetMax = new Vector2(-3f, 0f);
            nextLbl.textWrappingMode = TextWrappingModes.NoWrap;

            var nextCostGo = new GameObject("NextCostBadge", typeof(RectTransform), typeof(Image));
            nextCostGo.transform.SetParent(nfRt, false);
            RectTransform ncRt = nextCostGo.GetComponent<RectTransform>();
            ncRt.anchorMin = new Vector2(0f, 1f);
            ncRt.anchorMax = new Vector2(0f, 1f);
            ncRt.pivot = new Vector2(0f, 1f);
            ncRt.anchoredPosition = new Vector2(-3f, 3f);
            ncRt.sizeDelta = new Vector2(26f, 30f);
            Image ncImg = nextCostGo.GetComponent<Image>();
            ncImg.sprite = theme.IconElixir;
            ncImg.preserveAspect = true;
            ncImg.raycastTarget = false;

            TMP_Text nextCostLbl = CreateTmp("Cost", ncRt, "4", 13f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayBadgeNumbersMaterial != null) nextCostLbl.fontSharedMaterial = theme.DisplayBadgeNumbersMaterial;
            else if (theme.DisplayOutlinedMaterial != null) nextCostLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(nextCostLbl.rectTransform);
            nextCostLbl.rectTransform.offsetMin = new Vector2(0f, -3f);
            nextCostLbl.rectTransform.offsetMax = new Vector2(0f, -13f);
            nextCostLbl.margin = new Vector4(0f, 1.5f, 0f, 0f);

            BattleDock dock = root.GetComponent<BattleDock>();
            dock.BindReferences(
                statsRt, handRt, cardsRowRt, nextRt,
                ownBaseFill, ownHpLbl, ownLeftFill, ownLeftLbl, ownRightFill, ownRightLbl,
                energySegs, energyNumLbl, elixirFracLbl,
                cardSlots, nextBg, nextIconImg, nextLbl, nextCostLbl);
            dock.ConfigureFractionReadout(false);
            dock.SetLeftHanded(false);

            SaveAndDestroy(root, $"{ComponentsDir}/BattleDock.prefab");
        }

        static void CreateCompactBar(RectTransform parent, string name, Vector2 pos, Vector2 size, ARRoyaleThemeConfig theme, Color fillColor, out Image fillImg)
        {
            var bgGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(parent, false);
            RectTransform rt = bgGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image bg = bgGo.GetComponent<Image>();
            bg.sprite = theme.PillTrack;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 5.5f;
            bg.color = theme.CreamBorder;
            bg.raycastTarget = false;

            var fGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fGo.transform.SetParent(rt, false);
            RectTransform fRt = fGo.GetComponent<RectTransform>();
            StretchFull(fRt);
            fRt.offsetMin = new Vector2(1.5f, 1.5f);
            fRt.offsetMax = new Vector2(-1.5f, -1.5f);
            fillImg = fGo.GetComponent<Image>();
            fillImg.sprite = theme.HpBarFill;
            fillImg.type = Image.Type.Sliced;
            fillImg.pixelsPerUnitMultiplier = 5.5f;
            fillImg.color = fillColor;
            fillImg.raycastTarget = false;
        }

        static CardSlotView BuildBattleCardSlot(string name, RectTransform parent, int index, Vector2 anchoredPos, string previewName, string previewCost, Sprite previewSprite, ARRoyaleThemeConfig theme)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(CardSlotView));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(124f, 142f);

            Image frameImg = go.GetComponent<Image>();
            frameImg.sprite = theme.PanelCream;
            frameImg.type = Image.Type.Sliced;
            frameImg.pixelsPerUnitMultiplier = 1.85f;
            frameImg.color = Color.white;
            frameImg.raycastTarget = true;

            // Exact 1:1 square artwork container with uniform margins
            var icoGo = new GameObject("UnitIcon", typeof(RectTransform), typeof(Image));
            icoGo.transform.SetParent(rt, false);
            RectTransform iRt = icoGo.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0.5f, 1f);
            iRt.anchorMax = new Vector2(0.5f, 1f);
            iRt.pivot = new Vector2(0.5f, 1f);
            iRt.anchoredPosition = new Vector2(0f, -6f);
            iRt.sizeDelta = new Vector2(108f, 108f);
            Image icoImg = icoGo.GetComponent<Image>();
            icoImg.sprite = previewSprite;
            icoImg.preserveAspect = true;
            icoImg.raycastTarget = false;

            TMP_Text nameLbl = CreateTmp("Name", rt, previewName, 13.5f, theme.BodyFont, theme.PlumInk, TextAlignmentOptions.Center);
            nameLbl.rectTransform.anchorMin = new Vector2(0f, 0.02f);
            nameLbl.rectTransform.anchorMax = new Vector2(1f, 0.21f);
            nameLbl.rectTransform.offsetMin = new Vector2(5f, 0f);
            nameLbl.rectTransform.offsetMax = new Vector2(-5f, 0f);
            nameLbl.textWrappingMode = TextWrappingModes.NoWrap;

            var dimGo = new GameObject("DimOverlay", typeof(RectTransform), typeof(Image));
            dimGo.transform.SetParent(rt, false);
            StretchFull(dimGo.GetComponent<RectTransform>());
            dimGo.GetComponent<RectTransform>().offsetMin = new Vector2(5f, 5f);
            dimGo.GetComponent<RectTransform>().offsetMax = new Vector2(-5f, -5f);
            Image dimImg = dimGo.GetComponent<Image>();
            dimImg.sprite = theme.SlotInset;
            dimImg.type = Image.Type.Sliced;
            dimImg.color = new Color(0.08f, 0.05f, 0.14f, 0.56f);
            dimImg.raycastTarget = false;
            dimGo.SetActive(false);

            var progGo = new GameObject("ProgressBar", typeof(RectTransform), typeof(Image));
            progGo.transform.SetParent(rt, false);
            RectTransform prRt = progGo.GetComponent<RectTransform>();
            prRt.anchorMin = new Vector2(0.08f, 0.03f);
            prRt.anchorMax = new Vector2(0.92f, 0.08f);
            prRt.offsetMin = Vector2.zero;
            prRt.offsetMax = Vector2.zero;
            Image progImg = progGo.GetComponent<Image>();
            progImg.sprite = theme.HpBarFill;
            progImg.type = Image.Type.Sliced;
            progImg.color = theme.ElixirPurple;
            progImg.raycastTarget = false;
            progGo.SetActive(false);

            var badgeGo = new GameObject("CostBadge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(rt, false);
            RectTransform bRt = badgeGo.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 1f);
            bRt.anchorMax = new Vector2(0f, 1f);
            bRt.pivot = new Vector2(0f, 1f);
            bRt.anchoredPosition = new Vector2(-5f, 5f);
            bRt.sizeDelta = new Vector2(32f, 36f);
            Image badgeImg = badgeGo.GetComponent<Image>();
            badgeImg.sprite = theme.IconElixir;
            badgeImg.preserveAspect = true;
            badgeImg.raycastTarget = false;

            TMP_Text costLbl = CreateTmp("CostLabel", bRt, previewCost, 15f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayBadgeNumbersMaterial != null) costLbl.fontSharedMaterial = theme.DisplayBadgeNumbersMaterial;
            else if (theme.DisplayOutlinedMaterial != null) costLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(costLbl.rectTransform);
            costLbl.rectTransform.offsetMin = new Vector2(0f, -4f);
            costLbl.rectTransform.offsetMax = new Vector2(0f, -16f);
            costLbl.margin = new Vector4(0f, 2f, 0f, 0f);
            costLbl.textWrappingMode = TextWrappingModes.NoWrap;

            var slot = go.GetComponent<CardSlotView>();
            slot.InitializeReferences(index, frameImg, null, dimImg, progImg, badgeImg, costLbl, nameLbl);
            slot.SetIconImage(icoImg);
            return slot;
        }

        static void BuildTowerHealthBarPrefab(ARRoyaleThemeConfig theme)
        {
            var root = new GameObject("TowerHealthBar", typeof(RectTransform), typeof(TowerHealthBar));
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(124f, 42f);

            TMP_Text hpLbl = CreateTmp("HpLabel", root.transform, "1500", 18f, theme.BodyFont, theme.PlumInk, TextAlignmentOptions.Center);
            hpLbl.rectTransform.anchorMin = new Vector2(0f, 0.45f);
            hpLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            StretchMarginsZero(hpLbl.rectTransform);

            var trackGo = new GameObject("Track", typeof(RectTransform), typeof(Image));
            trackGo.transform.SetParent(root.transform, false);
            RectTransform trackRt = trackGo.GetComponent<RectTransform>();
            trackRt.anchorMin = new Vector2(0f, 0f);
            trackRt.anchorMax = new Vector2(1f, 0.44f);
            StretchMarginsZero(trackRt);
            Image trackImg = trackGo.GetComponent<Image>();
            trackImg.sprite = theme.PillTrack;
            trackImg.type = Image.Type.Sliced;
            trackImg.color = theme.SliderTrackBeige;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(trackRt, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            StretchFull(fillRt);
            fillRt.offsetMin = new Vector2(3f, 3f);
            fillRt.offsetMax = new Vector2(-3f, -3f);
            Image fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = theme.HpBarFill;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.color = theme.AlertRed;

            root.GetComponent<TowerHealthBar>().BindReferences(trackImg, fillImg, hpLbl, theme, false);
            SaveAndDestroy(root, $"{ComponentsDir}/TowerHealthBar.prefab");
        }

        // =================================================================
        // HELPERS
        // =================================================================
        internal static GameObject CreateToyButtonObject(
            string name,
            Transform parent,
            ToyButtonVariant variant,
            Sprite icon,
            string text,
            ARRoyaleThemeConfig theme,
            Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(ToyButtonJuice), typeof(ToyButton));
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            go.GetComponent<RectTransform>().sizeDelta = size;

            Image bg = go.GetComponent<Image>();
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            contentGo.transform.SetParent(go.transform, false);
            RectTransform cRt = contentGo.GetComponent<RectTransform>();
            StretchFull(cRt);
            cRt.offsetMin = new Vector2(18f, 12f);
            cRt.offsetMax = new Vector2(-18f, -5f);
            var hlg = contentGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var icoGo = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            icoGo.transform.SetParent(contentGo.transform, false);
            float icoDim = Mathf.Clamp(size.y * 0.48f, 24f, 56f);
            icoGo.GetComponent<RectTransform>().sizeDelta = new Vector2(icoDim, icoDim);
            LayoutElement icoLe = icoGo.GetComponent<LayoutElement>();
            icoLe.preferredWidth = icoDim;
            icoLe.preferredHeight = icoDim;
            icoLe.flexibleWidth = 0f;
            icoLe.flexibleHeight = 0f;
            Image icoImg = icoGo.GetComponent<Image>();
            icoImg.preserveAspect = true;
            icoImg.raycastTarget = false;

            TMP_Text lbl = CreateTmp("Label", contentGo.transform, text ?? string.Empty, 24f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            lbl.verticalAlignment = VerticalAlignmentOptions.Middle;
            lbl.textWrappingMode = TextWrappingModes.NoWrap;
            lbl.overflowMode = TextOverflowModes.Overflow;

            ToyButton tb = go.GetComponent<ToyButton>();
            tb.BindReferences(btn, bg, icoImg, lbl, go.GetComponent<ToyButtonJuice>(), theme);
            tb.SetVariant(variant, theme);
            tb.SetContent(icon, text);
            return go;
        }

        internal static TMP_Text CreateTmp(string name, Transform parent, string text, float size, TMP_FontAsset font, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.font = font;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        internal static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        internal static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static void StretchMarginsZero(RectTransform rt)
        {
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{child}"))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        static void SaveAndDestroy(GameObject go, string prefabPath)
        {
            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}

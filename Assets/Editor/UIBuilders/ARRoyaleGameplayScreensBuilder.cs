using System.Collections.Generic;
using System.IO;
using Lanefront.App;
using Lanefront.Core;
using Lanefront.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Lanefront.App.Editor.UIBuilders
{
    /// <summary>
    /// Phase 5 Chibi Toybox Gameplay HUD & AR Placement Overlay Builder:
    /// 1) Assets/UI/Screens/ChibiBattleFlatHudScreen.prefab + Match_Flat.unity HUD upgrade
    /// 2) Assets/UI/Screens/ChibiArPlacementOverlay.prefab
    /// 3) Assets/UI/Screens/ChibiBattleArHudScreen.prefab + Match_AR.unity HUD upgrade
    /// Captures 1920x1080 and 2400x1080 verification screenshots across all 3 screens.
    /// </summary>
    public static class ARRoyaleGameplayScreensBuilder
    {
        const string ScreensDir = "Assets/UI/Screens";
        const string BattleFlatPrefabPath = ScreensDir + "/ChibiBattleFlatHudScreen.prefab";
        const string ArPlacementPrefabPath = ScreensDir + "/ChibiArPlacementOverlay.prefab";
        const string BattleArPrefabPath = ScreensDir + "/ChibiBattleArHudScreen.prefab";
        const string SettingsModalPrefabPath = ScreensDir + "/ChibiGameSettingsModal.prefab";
        const string EndMatchPopupPrefabPath = ScreensDir + "/ChibiEndMatchPopup.prefab";
        const string MatchFlatScenePath = "Assets/_Project/Scenes/Match_Flat.unity";
        const string MatchArScenePath = "Assets/_Project/Scenes/Match_AR.unity";
        const string PreviewDir = "Builds/UiPreviews";

        [MenuItem("ARRoyale/UI/Phase 5 - Build Gameplay HUDs + AR Overlay")]
        public static void RunFromMenu()
        {
            RunAll();
        }

        /// <summary>Headless Unity CLI entrypoint: builds prefabs, updates Match_Flat + Match_AR, captures 6 screenshots.</summary>
        public static void RunBatchAndCapture()
        {
            RunAll();

            Directory.CreateDirectory(PreviewDir);
            CapturePrefabPreview(BattleFlatPrefabPath, 1920, 1080, $"{PreviewDir}/phase5_battle_flat_1920x1080.png", PreviewBackdropKind.FlatKingdom);
            CapturePrefabPreview(BattleFlatPrefabPath, 2400, 1080, $"{PreviewDir}/phase5_battle_flat_2400x1080.png", PreviewBackdropKind.FlatKingdom);

            CapturePrefabPreview(ArPlacementPrefabPath, 1920, 1080, $"{PreviewDir}/phase5_ar_placement_1920x1080.png", PreviewBackdropKind.TabletopWood);
            CapturePrefabPreview(ArPlacementPrefabPath, 2400, 1080, $"{PreviewDir}/phase5_ar_placement_2400x1080.png", PreviewBackdropKind.TabletopWood);

            CapturePrefabPreview(BattleArPrefabPath, 1920, 1080, $"{PreviewDir}/phase5_battle_ar_1920x1080.png", PreviewBackdropKind.TabletopWood);
            CapturePrefabPreview(BattleArPrefabPath, 2400, 1080, $"{PreviewDir}/phase5_battle_ar_2400x1080.png", PreviewBackdropKind.TabletopWood);

            // Phase 6 Verification Captures (Standalone Game Settings Modal + Left-Handed Mirrored BattleDocks)
            CapturePrefabPreview(SettingsModalPrefabPath, 1920, 1080, $"{PreviewDir}/phase6_settings_1920x1080.png", PreviewBackdropKind.FlatKingdom);
            CapturePrefabPreview(SettingsModalPrefabPath, 2400, 1080, $"{PreviewDir}/phase6_settings_2400x1080.png", PreviewBackdropKind.FlatKingdom);
            CapturePrefabPreview(BattleFlatPrefabPath, 1920, 1080, $"{PreviewDir}/phase6_flat_lefthanded_1920x1080.png", PreviewBackdropKind.FlatKingdom, mirrorLeftHanded: true);
            CapturePrefabPreview(BattleArPrefabPath, 1920, 1080, $"{PreviewDir}/phase6_ar_lefthanded_1920x1080.png", PreviewBackdropKind.TabletopWood, mirrorLeftHanded: true);

            // Phase 7 Verification Captures (Victory & Defeat End-Match Popups at 1920x1080 and 2400x1080)
            CaptureEndMatchPreview(1920, 1080, $"{PreviewDir}/phase7_victory_1920x1080.png", isVictory: true);
            CaptureEndMatchPreview(2400, 1080, $"{PreviewDir}/phase7_victory_2400x1080.png", isVictory: true);
            CaptureEndMatchPreview(1920, 1080, $"{PreviewDir}/phase7_defeat_1920x1080.png", isVictory: false);
            CaptureEndMatchPreview(2400, 1080, $"{PreviewDir}/phase7_defeat_2400x1080.png", isVictory: false);

            Debug.Log("[ARRoyaleGameplayScreensBuilder] Phase 5 + Phase 6 + Phase 7 builds & preview captures complete.");
        }

        public static void RunAll()
        {
            ARRoyaleThemeConfig theme = ARRoyaleComponentLibraryBuilder.BuildLibrary();
            EnsureFolder("Assets/UI", "Screens");

            BuildArPlacementOverlayPrefab(theme);
            BuildGameSettingsModalPrefab(theme);
            BuildEndMatchPopupPrefab(theme);
            BuildHudScreenPrefab(theme, isArMode: false, BattleFlatPrefabPath);
            BuildHudScreenPrefab(theme, isArMode: true, BattleArPrefabPath);

            UpgradeSceneHud(MatchFlatScenePath, isArMode: false, theme);
            UpgradeSceneHud(MatchArScenePath, isArMode: true, theme);

            AssetDatabase.SaveAssets();
        }

        // =====================================================================
        // PHASE 6: STANDALONE GAME SETTINGS MODAL PREFAB (STRICT 4 ROWS)
        // =====================================================================
        static GameObject BuildGameSettingsModalPrefab(ARRoyaleThemeConfig theme)
        {
            var root = new GameObject("ChibiGameSettingsModal", typeof(RectTransform), typeof(Image), typeof(ChibiGameSettingsModal));
            RectTransform rootRt = root.GetComponent<RectTransform>();
            StretchFull(rootRt);

            Image backdrop = root.GetComponent<Image>();
            backdrop.color = new Color(20f / 255f, 15f / 255f, 35f / 255f, 0.55f);

            RectTransform cardRt = InstantiatePrefabRect("Assets/UI/Components/ToyPanel.prefab", rootRt, "SettingsPanel");
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.anchoredPosition = Vector2.zero;
            cardRt.sizeDelta = new Vector2(760f, 520f);
            cardRt.gameObject.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);

            ToyPanel tp = cardRt.GetComponent<ToyPanel>();
            tp.ConfigureRibbon(true, false, "GAME SETTINGS");
            tp.ConfigureCloseButton(true);
            tp.CloseButton.gameObject.name = "CloseSettings";

            Transform ribbonTf = cardRt.Find("ToyRibbonHeader");
            if (ribbonTf != null)
            {
                ribbonTf.GetComponent<RectTransform>().sizeDelta = new Vector2(460f, 74f);
            }

            var vlg = tp.ContentRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.padding = new RectOffset(24, 24, 28, 20);
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ToyToggleSwitch leftSw = BuildSettingsToggleRow(tp.ContentRoot, theme, "Left-Handed Battle Dock", defaultOn: false);
            leftSw.gameObject.name = "LeftHandedToggle";

            ToyToggleSwitch shSw = BuildSettingsToggleRow(tp.ContentRoot, theme, "Tabletop Drop Shadows", defaultOn: true);
            shSw.gameObject.name = "ShadowsToggle";

            ToySlider scaleSl = BuildSettingsSliderRow(tp.ContentRoot, theme, "Render Quality Scale", 0.03f, 0.08f, 0.05f);
            scaleSl.gameObject.name = "RenderScaleSlider";

            ToySlider sfxSl = BuildSettingsSliderRow(tp.ContentRoot, theme, "Toy SFX Volume", 0f, 1f, 0.85f);
            sfxSl.gameObject.name = "SfxVolumeSlider";

            ChibiGameSettingsModal modal = root.GetComponent<ChibiGameSettingsModal>();
            modal.BindReferences(leftSw, shSw, scaleSl, sfxSl, tp.CloseButton.Button, handleEventsInternally: true);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, SettingsModalPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static ToyToggleSwitch BuildSettingsToggleRow(Transform parent, ARRoyaleThemeConfig theme, string labelText, bool defaultOn)
        {
            RectTransform row = CreateSlicedImage($"Row_{labelText}", parent, theme.SlotInset, Color.white);
            row.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
            row.sizeDelta = new Vector2(0f, 76f);

            TMP_Text lbl = CreateTmp("Label", row, labelText, 24f, theme.BodyFont, theme.PlumInk, TextAlignmentOptions.Left);
            StretchFull(lbl.rectTransform);
            lbl.rectTransform.offsetMin = new Vector2(24f, 0f);
            lbl.rectTransform.offsetMax = new Vector2(-168f, 0f);
            lbl.textWrappingMode = TextWrappingModes.NoWrap;

            RectTransform togRt = InstantiatePrefabRect("Assets/UI/Components/ToyToggleSwitch.prefab", row, "Toggle");
            togRt.anchorMin = new Vector2(1f, 0.5f);
            togRt.anchorMax = new Vector2(1f, 0.5f);
            togRt.pivot = new Vector2(1f, 0.5f);
            togRt.anchoredPosition = new Vector2(-20f, 0f);
            ToyToggleSwitch sw = togRt.GetComponent<ToyToggleSwitch>();
            sw.SetIsOnWithoutNotify(defaultOn);
            return sw;
        }

        static ToySlider BuildSettingsSliderRow(Transform parent, ARRoyaleThemeConfig theme, string labelText, float min, float max, float val)
        {
            RectTransform row = CreateSlicedImage($"Row_{labelText}", parent, theme.SlotInset, Color.white);
            row.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
            row.sizeDelta = new Vector2(0f, 94f);

            TMP_Text lbl = CreateTmp("Label", row, labelText, 23f, theme.BodyFont, theme.PlumInk, TextAlignmentOptions.Left);
            lbl.rectTransform.anchorMin = new Vector2(0f, 0.48f);
            lbl.rectTransform.anchorMax = new Vector2(1f, 0.94f);
            lbl.rectTransform.offsetMin = new Vector2(24f, 0f);
            lbl.rectTransform.offsetMax = new Vector2(-24f, 0f);
            lbl.textWrappingMode = TextWrappingModes.NoWrap;

            RectTransform slRt = InstantiatePrefabRect("Assets/UI/Components/ToySlider.prefab", row, "Slider");
            slRt.anchorMin = new Vector2(0f, 0.12f);
            slRt.anchorMax = new Vector2(1f, 0.50f);
            slRt.offsetMin = new Vector2(24f, 0f);
            slRt.offsetMax = new Vector2(-24f, 0f);
            ToySlider sl = slRt.GetComponent<ToySlider>();
            sl.SetRangeAndValue(min, max, val);
            return sl;
        }

        // =====================================================================
        // 1. STANDALONE AR PLACEMENT OVERLAY PREFAB
        // =====================================================================
        static GameObject BuildArPlacementOverlayPrefab(ARRoyaleThemeConfig theme)
        {
            var root = new GameObject("ChibiArPlacementOverlay", typeof(RectTransform));
            StretchFull(root.GetComponent<RectTransform>());

            RectTransform safeRt = InstantiatePrefabRect("Assets/UI/Components/SafeAreaFitter.prefab", root.transform, "SafeAreaRoot");
            StretchFull(safeRt);

            BuildArPlacementOverlayContent(
                safeRt, theme, previewVisibleCta: true,
                out _, out _, out _, out _);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, ArPlacementPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        static void BuildArPlacementOverlayContent(
            RectTransform parentRt,
            ARRoyaleThemeConfig theme,
            bool previewVisibleCta,
            out Button menuBtn,
            out Button flashBtn,
            out Image flashBg,
            out Button placeTableBtn,
            out TMP_Text scanStatusLbl)
        {
            BuildArPlacementOverlayContent(
                parentRt, theme, previewVisibleCta,
                out menuBtn, out flashBtn, out flashBg, out placeTableBtn);
            scanStatusLbl = parentRt.Find("SpeechBubble/ArScanStatusLabel")?.GetComponent<TMP_Text>();
        }

        static void BuildArPlacementOverlayContent(
            RectTransform parentRt,
            ARRoyaleThemeConfig theme,
            bool previewVisibleCta,
            out Button menuBtn,
            out Button flashBtn,
            out Image flashBg,
            out Button placeTableBtn)
        {
            // Top bar: ← Menu | Tap Table / BattleMat Auto | Flashlight
            RectTransform topRt = CreateRect("TopOverlayBar", parentRt);
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = new Vector2(0f, -22f);
            topRt.sizeDelta = new Vector2(-72f, 76f);

            GameObject menuGo = InstantiateToyButton("ArScanMenuButton", topRt, ToyButtonVariant.Cream, theme.IconBack, "Menu", theme, new Vector2(166f, 72f));
            RectTransform menuRt = menuGo.GetComponent<RectTransform>();
            menuRt.anchorMin = new Vector2(0f, 0.5f);
            menuRt.anchorMax = new Vector2(0f, 0.5f);
            menuRt.pivot = new Vector2(0f, 0.5f);
            menuRt.anchoredPosition = Vector2.zero;
            menuGo.GetComponent<ToyButton>().Label.fontSize = 23f;
            menuBtn = menuGo.GetComponent<Button>();

            // Segmented Tap Table | BattleMat Auto pill
            RectTransform segTrack = CreateSlicedImage("PlacementModeToggle", topRt, theme.PanelCream, Color.white);
            segTrack.GetComponent<Image>().pixelsPerUnitMultiplier = 1.9f;
            segTrack.anchorMin = new Vector2(0.5f, 0.5f);
            segTrack.anchorMax = new Vector2(0.5f, 0.5f);
            segTrack.pivot = new Vector2(0.5f, 0.5f);
            segTrack.anchoredPosition = Vector2.zero;
            segTrack.sizeDelta = new Vector2(404f, 64f);

            RectTransform tapPill = CreateSlicedImage("TapTablePill", segTrack, theme.BtnBlue, Color.white);
            tapPill.GetComponent<Image>().pixelsPerUnitMultiplier = 1.65f;
            tapPill.anchorMin = new Vector2(0f, 0f);
            tapPill.anchorMax = new Vector2(0.49f, 1f);
            tapPill.offsetMin = new Vector2(5f, 5f);
            tapPill.offsetMax = new Vector2(-2f, -5f);

            RectTransform tapChk = CreateImage("Check", tapPill, theme.IconCheckmark);
            tapChk.anchorMin = new Vector2(0f, 0.5f);
            tapChk.anchorMax = new Vector2(0f, 0.5f);
            tapChk.sizeDelta = new Vector2(22f, 22f);
            tapChk.anchoredPosition = new Vector2(28f, 2f);

            TMP_Text tapLbl = CreateTmp("Label", tapPill, "Tap Table", 20f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayOutlinedMaterial != null) tapLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(tapLbl.rectTransform);
            tapLbl.rectTransform.offsetMin = new Vector2(30f, 4f);
            tapLbl.rectTransform.offsetMax = new Vector2(-8f, 0f);
            tapLbl.textWrappingMode = TextWrappingModes.NoWrap;

            RectTransform matSlot = CreateRect("BattleMatSlot", segTrack);
            matSlot.anchorMin = new Vector2(0.49f, 0f);
            matSlot.anchorMax = new Vector2(1f, 1f);
            matSlot.offsetMin = new Vector2(2f, 4f);
            matSlot.offsetMax = new Vector2(-6f, -4f);
            TMP_Text matLbl = CreateTmp("Label", matSlot, "BattleMat Auto", 20f, theme.BodyFont, theme.MutedSubtext, TextAlignmentOptions.Center);
            StretchFull(matLbl.rectTransform);
            matLbl.rectTransform.offsetMin = new Vector2(4f, 2f);
            matLbl.rectTransform.offsetMax = new Vector2(-4f, 0f);
            matLbl.textWrappingMode = TextWrappingModes.NoWrap;

            GameObject flashGo = InstantiateToyButton("ArScanFlashlightButton", topRt, ToyButtonVariant.Gold, theme.IconFlashlight, string.Empty, theme, new Vector2(74f, 74f));
            RectTransform flRt = flashGo.GetComponent<RectTransform>();
            flRt.anchorMin = new Vector2(1f, 0.5f);
            flRt.anchorMax = new Vector2(1f, 0.5f);
            flRt.pivot = new Vector2(1f, 0.5f);
            flRt.anchoredPosition = Vector2.zero;
            flashBtn = flashGo.GetComponent<Button>();
            flashBg = flashGo.GetComponent<Image>();

            // Center Drop Zone: Glowing Mint ✓ SURFACE READY + 4 Golden AR Reticle Brackets + Crown Anchor
            RectTransform centerZone = CreateRect("CenterReticleZone", parentRt);
            centerZone.anchorMin = new Vector2(0.5f, 0.5f);
            centerZone.anchorMax = new Vector2(0.5f, 0.5f);
            centerZone.pivot = new Vector2(0.5f, 0.5f);
            centerZone.anchoredPosition = new Vector2(0f, 24f);
            centerZone.sizeDelta = new Vector2(760f, 420f);

            // Soft outer mint glow halo behind Surface Ready pill
            RectTransform mintHalo = CreateSlicedImage("SurfaceReadyGlow", centerZone, theme.PillBadge, new Color(0.55f, 0.98f, 0.68f, 0.36f));
            mintHalo.GetComponent<Image>().pixelsPerUnitMultiplier = 1.6f;
            mintHalo.GetComponent<Image>().raycastTarget = false;
            mintHalo.anchorMin = new Vector2(0.5f, 1f);
            mintHalo.anchorMax = new Vector2(0.5f, 1f);
            mintHalo.pivot = new Vector2(0.5f, 0.5f);
            mintHalo.anchoredPosition = new Vector2(0f, -10f);
            mintHalo.sizeDelta = new Vector2(292f, 64f);

            RectTransform mintPill = CreateSlicedImage("SurfaceReadyPill", centerZone, theme.PillBadge, new Color32(0xC6, 0xFB, 0xD2, 0xFF));
            mintPill.GetComponent<Image>().pixelsPerUnitMultiplier = 1.9f;
            mintPill.GetComponent<Image>().raycastTarget = false;
            mintPill.anchorMin = new Vector2(0.5f, 1f);
            mintPill.anchorMax = new Vector2(0.5f, 1f);
            mintPill.pivot = new Vector2(0.5f, 0.5f);
            mintPill.anchoredPosition = new Vector2(0f, -10f);
            mintPill.sizeDelta = new Vector2(272f, 48f);

            var mintHlg = mintPill.gameObject.AddComponent<HorizontalLayoutGroup>();
            mintHlg.padding = new RectOffset(16, 16, 2, 2);
            mintHlg.spacing = 8f;
            mintHlg.childAlignment = TextAnchor.MiddleCenter;
            mintHlg.childControlWidth = false;
            mintHlg.childControlHeight = false;
            mintHlg.childForceExpandWidth = false;
            mintHlg.childForceExpandHeight = false;

            RectTransform readyChk = CreateImage("ReadyCheck", mintPill, theme.IconCheckmark);
            readyChk.sizeDelta = new Vector2(26f, 26f);

            TMP_Text readyLbl = CreateTmp("ReadyText", mintPill, "SURFACE READY", 20f, theme.DisplayFont, new Color32(0x1B, 0x5E, 0x35, 0xFF), TextAlignmentOptions.Capline);
            readyLbl.horizontalAlignment = HorizontalAlignmentOptions.Center;
            readyLbl.verticalAlignment = VerticalAlignmentOptions.Capline;
            readyLbl.rectTransform.sizeDelta = new Vector2(180f, 34f);
            readyLbl.textWrappingMode = TextWrappingModes.NoWrap;
            readyLbl.margin = Vector4.zero;
            var rCsf = readyLbl.gameObject.AddComponent<ContentSizeFitter>();
            rCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            rCsf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            // 4 Golden Corner AR Reticle Brackets
            Sprite cornerSprite = theme.ArReticleCorner != null ? theme.ArReticleCorner : theme.IconArBracket;
            (Vector2 pos, float rot)[] corners =
            {
                (new Vector2(-280f, 118f), 0f),
                (new Vector2(280f, 118f), -90f),
                (new Vector2(-280f, -138f), 90f),
                (new Vector2(280f, -138f), 180f),
            };
            for (int c = 0; c < corners.Length; c++)
            {
                RectTransform br = CreateImage($"ReticleCorner_{c}", centerZone, cornerSprite);
                br.anchorMin = new Vector2(0.5f, 0.5f);
                br.anchorMax = new Vector2(0.5f, 0.5f);
                br.anchoredPosition = corners[c].pos;
                br.sizeDelta = new Vector2(118f, 118f);
                br.localRotation = Quaternion.Euler(0f, 0f, corners[c].rot);
            }

            // Center Gold Crown Anchor indicator
            RectTransform crownAnchor = CreateImage("CenterCrownAnchor", centerZone, theme.IconCrownAnchor);
            crownAnchor.anchorMin = new Vector2(0.5f, 0.5f);
            crownAnchor.anchorMax = new Vector2(0.5f, 0.5f);
            crownAnchor.anchoredPosition = new Vector2(0f, 8f);
            crownAnchor.sizeDelta = new Vector2(88f, 88f);
            crownAnchor.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.90f);

            // Bottom Speech Bubble + Big Gold + PLACE ARENA ON TABLE CTA
            RectTransform bubble = CreateSlicedImage("SpeechBubble", parentRt, theme.PanelCream, Color.white);
            bubble.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
            bubble.GetComponent<Image>().raycastTarget = false;
            bubble.anchorMin = new Vector2(0.5f, 0f);
            bubble.anchorMax = new Vector2(0.5f, 0f);
            bubble.pivot = new Vector2(0.5f, 0f);
            bubble.anchoredPosition = new Vector2(0f, 128f);
            bubble.sizeDelta = new Vector2(680f, 54f);

            if (theme.SpeechTail != null)
            {
                RectTransform tail = CreateImage("SpeechTail", bubble, theme.SpeechTail);
                tail.anchorMin = new Vector2(0.5f, 0f);
                tail.anchorMax = new Vector2(0.5f, 0f);
                tail.pivot = new Vector2(0.5f, 1f);
                tail.anchoredPosition = new Vector2(0f, 3f);
                tail.sizeDelta = new Vector2(30f, 16f);
            }

            TMP_Text scanStatusLbl = CreateTmp(
                "ArScanStatusLabel", bubble,
                "Tap anywhere on your table to drop the chibi arena!",
                19f, theme.BodyFont, theme.PlumInk, TextAlignmentOptions.Center);
            StretchFull(scanStatusLbl.rectTransform);
            scanStatusLbl.rectTransform.offsetMin = new Vector2(20f, 4f);
            scanStatusLbl.rectTransform.offsetMax = new Vector2(-20f, -4f);
            scanStatusLbl.textWrappingMode = TextWrappingModes.NoWrap;
            scanStatusLbl.enableAutoSizing = true;
            scanStatusLbl.fontSizeMin = 13f;
            scanStatusLbl.fontSizeMax = 19f;

            GameObject placeGo = InstantiateToyButton(
                "PlaceOnTableButton", parentRt, ToyButtonVariant.Gold, theme.IconPlus, "PLACE ARENA ON TABLE", theme, new Vector2(476f, 84f));
            RectTransform pRt = placeGo.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 0f);
            pRt.anchorMax = new Vector2(0.5f, 0f);
            pRt.pivot = new Vector2(0.5f, 0f);
            pRt.anchoredPosition = new Vector2(0f, 32f);
            ToyButton placeTb = placeGo.GetComponent<ToyButton>();
            placeTb.Icon.color = Color.white;
            placeTb.Label.fontSize = 27f;
            placeBtnStateSync(placeGo, previewVisibleCta);
            placeTableBtn = placeGo.GetComponent<Button>();
        }

        static void placeBtnStateSync(GameObject go, bool visible)
        {
            go.SetActive(visible);
        }

        // =====================================================================
        // 2. GAMEPLAY HUD BUILDER (PREFABS + SCENE REBUILD)
        // =====================================================================
        static GameObject BuildHudScreenPrefab(ARRoyaleThemeConfig theme, bool isArMode, string prefabPath)
        {
            string rootName = isArMode ? "ChibiBattleArHudScreen" : "ChibiBattleFlatHudScreen";
            var root = new GameObject(rootName, typeof(RectTransform), typeof(MatchHudView));
            RectTransform rootRt = root.GetComponent<RectTransform>();
            StretchFull(rootRt);

            var hudView = root.GetComponent<MatchHudView>();
            PopulateMatchHudHierarchy(hudView, rootRt, theme, isArMode, previewMode: true);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        static void UpgradeSceneHud(string scenePath, bool isArMode, ARRoyaleThemeConfig theme)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            MatchInstaller installer = Object.FindFirstObjectByType<MatchInstaller>();
            MatchHudView hudView = installer != null ? installer.HudView : Object.FindFirstObjectByType<MatchHudView>();

            if (hudView == null)
            {
                Debug.LogWarning($"[ARRoyaleGameplayScreensBuilder] MatchHudView not found in {scenePath}; creating MatchHudCanvas.");
                var cGo = new GameObject("MatchHudCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(MatchHudView));
                hudView = cGo.GetComponent<MatchHudView>();
            }

            Canvas canvas = hudView.GetComponent<Canvas>();
            if (canvas == null) canvas = hudView.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = hudView.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = hudView.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            if (hudView.GetComponent<GraphicRaycaster>() == null)
            {
                hudView.gameObject.AddComponent<GraphicRaycaster>();
            }

            // Clear old HUD children cleanly while preserving root GameObject + MatchInstaller reference
            for (int i = hudView.transform.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(hudView.transform.GetChild(i).gameObject);
            }

            PopulateMatchHudHierarchy(hudView, hudView.GetComponent<RectTransform>(), theme, isArMode, previewMode: false);

            if (!isArMode)
            {
                var orbitCam = Object.FindFirstObjectByType<Lanefront.Presentation.OrbitCameraController>();
                if (orbitCam != null)
                {
                    orbitCam.SetZoomBounds(0.28f, 2.60f);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[ARRoyaleGameplayScreensBuilder] Upgraded {scenePath} MatchHudCanvas cleanly.");
        }

        static void PopulateMatchHudHierarchy(
            MatchHudView hudView,
            RectTransform rootRt,
            ARRoyaleThemeConfig theme,
            bool isArMode,
            bool previewMode)
        {
            RectTransform safeRt = InstantiatePrefabRect("Assets/UI/Components/SafeAreaFitter.prefab", rootRt, "SafeAreaRoot");
            StretchFull(safeRt);

            // ---------------- TOP EDGE BAR ----------------
            RectTransform topBar = CreateRect("TopEdgeBar", safeRt);
            topBar.anchorMin = new Vector2(0f, 1f);
            topBar.anchorMax = new Vector2(1f, 1f);
            topBar.pivot = new Vector2(0.5f, 1f);
            topBar.anchoredPosition = new Vector2(0f, -18f);
            topBar.sizeDelta = new Vector2(-72f, 104f);

            // TOP-LEFT: Opponent Crown + L 1500 | FOE 3000 | R 1500
            RectTransform enemyPill = CreateSlicedImage("EnemyTowerPlaque", topBar, theme.PanelCream, Color.white);
            enemyPill.GetComponent<Image>().pixelsPerUnitMultiplier = 1.85f;
            enemyPill.GetComponent<Image>().raycastTarget = false;
            enemyPill.anchorMin = new Vector2(0f, 0.5f);
            enemyPill.anchorMax = new Vector2(0f, 0.5f);
            enemyPill.pivot = new Vector2(0f, 0.5f);
            enemyPill.anchoredPosition = Vector2.zero;
            enemyPill.sizeDelta = new Vector2(476f, 76f);

            Sprite pillSprite = theme.PillBadge != null ? theme.PillBadge : theme.PillTrack;
            RectTransform foeCrownBox = CreateSlicedImage("EnemyCrownBadge", enemyPill, theme.BtnRed != null ? theme.BtnRed : pillSprite, Color.white);
            foeCrownBox.GetComponent<Image>().pixelsPerUnitMultiplier = 1.85f;
            foeCrownBox.anchorMin = new Vector2(0f, 0.5f);
            foeCrownBox.anchorMax = new Vector2(0f, 0.5f);
            foeCrownBox.pivot = new Vector2(0f, 0.5f);
            foeCrownBox.anchoredPosition = new Vector2(12f, 0f);
            foeCrownBox.sizeDelta = new Vector2(82f, 52f);

            RectTransform foeCrIco = CreateImage("CrownIcon", foeCrownBox, theme.IconKingCrown);
            foeCrIco.anchorMin = new Vector2(0f, 0.5f);
            foeCrIco.anchorMax = new Vector2(0f, 0.5f);
            foeCrIco.sizeDelta = new Vector2(30f, 30f);
            foeCrIco.anchoredPosition = new Vector2(24f, 1f);

            TMP_Text foeCrownsLbl = CreateTmp("EnemyCrownsCount", foeCrownBox, "0", 24f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayOutlinedMaterial != null) foeCrownsLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            foeCrownsLbl.rectTransform.anchorMin = new Vector2(0.45f, 0f);
            foeCrownsLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            foeCrownsLbl.rectTransform.offsetMin = new Vector2(0f, 4f);
            foeCrownsLbl.rectTransform.offsetMax = new Vector2(-6f, -2f);
            foeCrownsLbl.textWrappingMode = TextWrappingModes.NoWrap;

            CreateEnemyBarColumn(enemyPill, theme, new Vector2(150f, 0f), 96f, "L 1500", string.Empty, true, out Image enemyLeftFill, out TMP_Text enemyLeftLbl);
            CreateEnemyBarColumn(enemyPill, theme, new Vector2(262f, 0f), 112f, "3000", "FOE ", false, out Image enemyBaseFill, out TMP_Text enemyBaseHpLbl);
            CreateEnemyBarColumn(enemyPill, theme, new Vector2(374f, 0f), 96f, "R 1500", string.Empty, true, out Image enemyRightFill, out TMP_Text enemyRightLbl);

            // TOP-CENTER: Timer + Crown Score (Flat) OR Timer + AR LOCKED badge (AR) + Floating 2x ELIXIR! pill
            RectTransform timerPill = CreateSlicedImage("TimerPill", topBar, theme.PanelCream, Color.white);
            timerPill.GetComponent<Image>().pixelsPerUnitMultiplier = 1.85f;
            timerPill.GetComponent<Image>().raycastTarget = false;
            timerPill.anchorMin = new Vector2(0.5f, 0.5f);
            timerPill.anchorMax = new Vector2(0.5f, 0.5f);
            timerPill.pivot = new Vector2(0.5f, 0.5f);
            timerPill.anchoredPosition = new Vector2(0f, -2f);
            timerPill.sizeDelta = isArMode ? new Vector2(372f, 74f) : new Vector2(264f, 74f);

            TMP_Text timerLbl;
            TMP_Text crownsLbl;
            if (!isArMode)
            {
                timerLbl = CreateTmp("TimerLabel", timerPill, "02:14", 27f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Center);
                if (theme.DisplayCleanPlumMaterial != null) timerLbl.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
                timerLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
                timerLbl.rectTransform.anchorMax = new Vector2(0.49f, 1f);
                timerLbl.rectTransform.offsetMin = new Vector2(10f, 0f);
                timerLbl.rectTransform.offsetMax = new Vector2(-4f, 0f);
                timerLbl.textWrappingMode = TextWrappingModes.NoWrap;

                RectTransform div = CreateRect("Divider", timerPill);
                div.anchorMin = new Vector2(0.50f, 0.24f);
                div.anchorMax = new Vector2(0.50f, 0.76f);
                div.sizeDelta = new Vector2(2f, 0f);
                div.gameObject.AddComponent<Image>().color = theme.CreamBorder;

                RectTransform smCr = CreateImage("SmallCrown", timerPill, theme.IconKingCrown);
                smCr.anchorMin = new Vector2(0.54f, 0.5f);
                smCr.anchorMax = new Vector2(0.54f, 0.5f);
                smCr.sizeDelta = new Vector2(22f, 22f);
                smCr.anchoredPosition = new Vector2(10f, 0f);

                crownsLbl = CreateTmp("CrownsLabel", timerPill, "1 - 0", 23f, theme.DisplayFont, theme.ActionBlue, TextAlignmentOptions.Center);
                if (theme.DisplayCleanPlumMaterial != null) crownsLbl.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
                crownsLbl.rectTransform.anchorMin = new Vector2(0.62f, 0f);
                crownsLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
                crownsLbl.rectTransform.offsetMin = new Vector2(4f, 0f);
                crownsLbl.rectTransform.offsetMax = new Vector2(-10f, 0f);
                crownsLbl.textWrappingMode = TextWrappingModes.NoWrap;
            }
            else
            {
                timerLbl = CreateTmp("TimerLabel", timerPill, "02:45", 27f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Center);
                if (theme.DisplayCleanPlumMaterial != null) timerLbl.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
                timerLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
                timerLbl.rectTransform.anchorMax = new Vector2(0.42f, 1f);
                timerLbl.rectTransform.offsetMin = new Vector2(12f, 0f);
                timerLbl.rectTransform.offsetMax = new Vector2(-4f, 0f);
                timerLbl.textWrappingMode = TextWrappingModes.NoWrap;

                RectTransform arLocked = CreateSlicedImage("ArLockedBadge", timerPill, pillSprite, new Color32(0xBD, 0xF8, 0xCB, 0xFF));
                arLocked.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
                arLocked.anchorMin = new Vector2(0.44f, 0.5f);
                arLocked.anchorMax = new Vector2(0.965f, 0.5f);
                arLocked.sizeDelta = new Vector2(0f, 40f);
                var arHlg = arLocked.gameObject.AddComponent<HorizontalLayoutGroup>();
                arHlg.padding = new RectOffset(10, 10, 2, 2);
                arHlg.spacing = 6f;
                arHlg.childAlignment = TextAnchor.MiddleCenter;
                arHlg.childControlWidth = false;
                arHlg.childControlHeight = false;
                arHlg.childForceExpandWidth = false;
                arHlg.childForceExpandHeight = false;
                RectTransform lkChk = CreateImage("Check", arLocked, theme.IconCheckmark);
                lkChk.sizeDelta = new Vector2(18f, 18f);
                TMP_Text lkTxt = CreateTmp("Text", arLocked, "AR LOCKED", 14f, theme.DisplayFont, new Color32(0x1B, 0x5E, 0x35, 0xFF), TextAlignmentOptions.Center);
                lkTxt.textWrappingMode = TextWrappingModes.NoWrap;
                lkTxt.enableAutoSizing = true;
                lkTxt.fontSizeMin = 10f;
                lkTxt.fontSizeMax = 14f;
                lkTxt.margin = new Vector4(0f, 3f, 0f, 0f);
                var lCsf = lkTxt.gameObject.AddComponent<ContentSizeFitter>();
                lCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                lCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                // Keep compact hidden/small CrownsLabel cleanly bound so MatchHudView updates both
                crownsLbl = CreateTmp("CrownsLabel", timerPill, "0 - 0", 14f, theme.DisplayFont, new Color(1f, 1f, 1f, 0f), TextAlignmentOptions.Center);
                crownsLbl.GetComponent<CanvasRenderer>().cullTransparentMesh = true;
            }

            // Floating Purple 2x ELIXIR! Pill overlapping top edge of TimerPill
            RectTransform surgeRt = CreateSlicedImage("SurgeBadge", timerPill, pillSprite, theme.ElixirPurple);
            surgeRt.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
            surgeRt.anchorMin = new Vector2(0.5f, 1f);
            surgeRt.anchorMax = new Vector2(0.5f, 1f);
            surgeRt.pivot = new Vector2(0.5f, 0.5f);
            surgeRt.anchoredPosition = new Vector2(0f, 4f);
            surgeRt.sizeDelta = new Vector2(154f, 32f);
            TMP_Text surgeLbl = CreateTmp("SurgeText", surgeRt, "2x ELIXIR!", 16f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayOutlinedMaterial != null) surgeLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(surgeLbl.rectTransform);
            surgeRt.gameObject.SetActive(previewMode && !isArMode);

            // TOP-RIGHT: Tactile Icon Square Cluster (4 buttons Flat 3D, 2 buttons AR)
            RectTransform topRightCluster = CreateRect("TopUtilityCluster", topBar);
            topRightCluster.anchorMin = new Vector2(1f, 0.5f);
            topRightCluster.anchorMax = new Vector2(1f, 0.5f);
            topRightCluster.pivot = new Vector2(1f, 0.5f);
            topRightCluster.anchoredPosition = Vector2.zero;
            topRightCluster.sizeDelta = new Vector2(336f, 76f);
            var trHlg = topRightCluster.gameObject.AddComponent<HorizontalLayoutGroup>();
            trHlg.spacing = 12f;
            trHlg.childAlignment = TextAnchor.MiddleRight;
            trHlg.childControlWidth = false;
            trHlg.childControlHeight = false;
            trHlg.childForceExpandWidth = false;
            trHlg.childForceExpandHeight = false;

            Button resetCamBtn = null;
            Button helpBtn = null;
            if (!isArMode)
            {
                resetCamBtn = InstantiateSquareIconBtn("ResetCamButton", topRightCluster, ToyButtonVariant.Cream, theme.IconRotateCamera, theme, 78f);
            }
            Button emoteToggleBtn = InstantiateSquareIconBtn("EmoteToggleButton", topRightCluster, ToyButtonVariant.Blue, theme.IconChat, theme, 78f);
            if (!isArMode)
            {
                helpBtn = InstantiateSquareIconBtn("HelpButton", topRightCluster, ToyButtonVariant.Cream, theme.IconHelp, theme, 78f);
            }
            Button pauseBtn = InstantiateSquareIconBtn("PauseButton", topRightCluster, ToyButtonVariant.Gold, theme.IconPause, theme, 78f);

            // ---------------- BOTTOM CORNER-DOCKED COMPACT BATTLEDOCK ----------------
            RectTransform dockRt = InstantiatePrefabRect("Assets/UI/Components/BattleDock.prefab", safeRt, "BattleDock");
            dockRt.sizeDelta = new Vector2(1040f, 172f);
            BattleDock battleDock = dockRt.GetComponent<BattleDock>();
            battleDock.ConfigureFractionReadout(isArMode);
            battleDock.SetLeftHanded(false);

            if (previewMode)
            {
                // Visual preview matches mockups (Swarm selected+lifted on CardSlot_2, 7 Elixir, L1500/R1240)
                if (battleDock.OwnLeftTowerLabel != null) battleDock.OwnLeftTowerLabel.text = "L 1500";
                if (battleDock.OwnRightTowerLabel != null) battleDock.OwnRightTowerLabel.text = "R 1240";
                if (battleDock.OwnRightTowerFill != null) battleDock.OwnRightTowerFill.rectTransform.anchorMax = new Vector2(1240f / 1500f, 1f);
                if (battleDock.CardSlots != null && battleDock.CardSlots.Length > 2 && battleDock.CardSlots[2] != null)
                {
                    RectTransform c2 = battleDock.CardSlots[2].GetComponent<RectTransform>();
                    c2.anchoredPosition += new Vector2(0f, 16f);
                    c2.localScale = Vector3.one * 1.06f;
                    battleDock.CardSlots[2].GetComponent<Image>().color = new Color(1.00f, 0.86f, 0.28f, 1f);
                }
            }

            // ---------------- RIGHT EDGE AR TOOL RAIL (AR ONLY) ----------------
            GameObject arToolRail = null;
            Button flashBtn = null;
            Image flashBg = null;
            Button occlusionBtn = null;
            Button scaleUpBtn = null;
            Button scaleDownBtn = null;
            TMP_Text scaleValLbl = null;
            Button reanchorBtn = null;

            if (isArMode)
            {
                RectTransform railRt = CreateSlicedImage("ArToolRail", safeRt, theme.PanelCream, Color.white);
                railRt.GetComponent<Image>().pixelsPerUnitMultiplier = 1.65f;
                railRt.anchorMin = new Vector2(1f, 0.5f);
                railRt.anchorMax = new Vector2(1f, 0.5f);
                railRt.pivot = new Vector2(1f, 0.5f);
                railRt.anchoredPosition = new Vector2(-24f, 64f);
                railRt.sizeDelta = new Vector2(88f, 434f);
                var railVlg = railRt.gameObject.AddComponent<VerticalLayoutGroup>();
                railVlg.padding = new RectOffset(11, 11, 12, 12);
                railVlg.spacing = 10f;
                railVlg.childAlignment = TextAnchor.MiddleCenter;
                railVlg.childControlWidth = false;
                railVlg.childControlHeight = false;
                railVlg.childForceExpandWidth = false;
                railVlg.childForceExpandHeight = false;
                arToolRail = railRt.gameObject;

                flashBtn = InstantiateSquareIconBtn("FlashlightButton", railRt, ToyButtonVariant.Cream, theme.IconFlashlight, theme, 66f);
                flashBg = flashBtn.GetComponent<Image>();

                occlusionBtn = InstantiateSquareIconBtn("OcclusionToggleButton", railRt, ToyButtonVariant.Blue, theme.IconEyeView, theme, 66f);

                RectTransform stepperBox = CreateSlicedImage("ScaleStepperPill", railRt, theme.SlotInset, Color.white);
                stepperBox.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
                stepperBox.sizeDelta = new Vector2(66f, 144f);
                var stVlg = stepperBox.gameObject.AddComponent<VerticalLayoutGroup>();
                stVlg.padding = new RectOffset(4, 4, 6, 6);
                stVlg.spacing = 4f;
                stVlg.childAlignment = TextAnchor.MiddleCenter;
                stVlg.childControlWidth = false;
                stVlg.childControlHeight = false;
                stVlg.childForceExpandWidth = false;
                stVlg.childForceExpandHeight = false;

                scaleUpBtn = CreateRailGlyphButton("ScaleUpButton", stepperBox, theme.IconPlus, new Vector2(58f, 42f), theme.PlumInk);
                scaleValLbl = CreateTmp("ScaleValueLabel", stepperBox, "1.0x", 18f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Center);
                scaleValLbl.rectTransform.sizeDelta = new Vector2(58f, 30f);
                scaleValLbl.textWrappingMode = TextWrappingModes.NoWrap;
                scaleDownBtn = CreateRailGlyphButton("ScaleDownButton", stepperBox, theme.IconMinus, new Vector2(58f, 42f), theme.PlumInk);

                // Glossy Red Map Pin Re-Anchor Button (high-contrast cream-white pin on red)
                var pinGo = new GameObject("ReanchorButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(ToyButtonJuice));
                pinGo.transform.SetParent(railRt, false);
                RectTransform pinRt = pinGo.GetComponent<RectTransform>();
                pinRt.sizeDelta = new Vector2(66f, 66f);
                Image pinBg = pinGo.GetComponent<Image>();
                pinBg.sprite = theme.BtnRed != null ? theme.BtnRed : theme.BtnCream;
                pinBg.type = Image.Type.Sliced;
                pinBg.pixelsPerUnitMultiplier = 1.65f;
                reanchorBtn = pinGo.GetComponent<Button>();
                reanchorBtn.targetGraphic = pinBg;
                reanchorBtn.transition = Selectable.Transition.None;
                Sprite pinSprite = theme.IconMapPinLight != null ? theme.IconMapPinLight : theme.IconMapPin;
                RectTransform pinIco = CreateImage("Icon", pinRt, pinSprite);
                StretchFull(pinIco);
                pinIco.offsetMin = new Vector2(14f, 16f);
                pinIco.offsetMax = new Vector2(-14f, -12f);
            }

            // ---------------- TRANSIENT BANNERS, EMOTES, DEBUG ----------------
            RectTransform countdownRt = CreateSlicedImage("CountdownBanner", rootRt, theme.PanelCream, Color.white);
            countdownRt.anchorMin = new Vector2(0.5f, 0.58f);
            countdownRt.anchorMax = new Vector2(0.5f, 0.58f);
            countdownRt.sizeDelta = new Vector2(210f, 160f);
            TMP_Text countdownLbl = CreateTmp("CountdownLabel", countdownRt, "3", 92f, theme.DisplayFont, theme.GoldCta, TextAlignmentOptions.Center);
            if (theme.DisplayOutlinedMaterial != null) countdownLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(countdownLbl.rectTransform);
            countdownRt.gameObject.SetActive(false);

            RectTransform toastRt = CreateSlicedImage("ToastBanner", rootRt, theme.BtnRed != null ? theme.BtnRed : pillSprite, Color.white);
            toastRt.GetComponent<Image>().pixelsPerUnitMultiplier = 1.8f;
            toastRt.anchorMin = new Vector2(0.5f, 1f);
            toastRt.anchorMax = new Vector2(0.5f, 1f);
            toastRt.pivot = new Vector2(0.5f, 1f);
            toastRt.anchoredPosition = new Vector2(0f, -126f);
            toastRt.sizeDelta = new Vector2(520f, 52f);
            TMP_Text toastLbl = CreateTmp("ToastLabel", toastRt, string.Empty, 22f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayOutlinedMaterial != null) toastLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(toastLbl.rectTransform);
            toastRt.gameObject.SetActive(false);

            RectTransform emoteMenuRt = CreateSlicedImage("EmoteMenuBar", safeRt, theme.PanelCream, Color.white);
            emoteMenuRt.GetComponent<Image>().pixelsPerUnitMultiplier = 1.8f;
            emoteMenuRt.anchorMin = new Vector2(1f, 1f);
            emoteMenuRt.anchorMax = new Vector2(1f, 1f);
            emoteMenuRt.pivot = new Vector2(1f, 1f);
            emoteMenuRt.anchoredPosition = new Vector2(-36f, -108f);
            emoteMenuRt.sizeDelta = new Vector2(396f, 64f);
            var emHlg = emoteMenuRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            emHlg.padding = new RectOffset(10, 10, 8, 8);
            emHlg.spacing = 8f;
            emHlg.childAlignment = TextAnchor.MiddleCenter;
            emHlg.childControlWidth = true;
            emHlg.childControlHeight = true;
            emHlg.childForceExpandWidth = true;
            emHlg.childForceExpandHeight = true;

            string[] emoteTexts = { "GG!", "NICE!", "OOPS!", "WOW!" };
            var emoteOptBtns = new Button[4];
            for (int e = 0; e < 4; e++)
            {
                GameObject ebGo = InstantiateToyButton($"EmoteBtn_{e}", emoteMenuRt, ToyButtonVariant.Gold, null, emoteTexts[e], theme, new Vector2(86f, 44f));
                ebGo.GetComponent<ToyButton>().Label.fontSize = 18f;
                emoteOptBtns[e] = ebGo.GetComponent<Button>();
            }
            emoteMenuRt.gameObject.SetActive(false);

            RectTransform emotePopRt = CreateSlicedImage("EmotePopupBanner", safeRt, theme.BtnGold, Color.white);
            emotePopRt.GetComponent<Image>().pixelsPerUnitMultiplier = 1.8f;
            emotePopRt.anchorMin = new Vector2(0.5f, 0f);
            emotePopRt.anchorMax = new Vector2(0.5f, 0f);
            emotePopRt.pivot = new Vector2(0.5f, 0f);
            emotePopRt.anchoredPosition = new Vector2(0f, 214f);
            emotePopRt.sizeDelta = new Vector2(260f, 52f);
            TMP_Text emotePopLbl = CreateTmp("EmotePopupLabel", emotePopRt, "YOU: GG!", 22f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayOutlinedMaterial != null) emotePopLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(emotePopLbl.rectTransform);
            emotePopRt.gameObject.SetActive(false);

            RectTransform dbgRt = CreateSlicedImage("DebugOverlayPanel", safeRt, theme.PanelCream, new Color(1f, 1f, 1f, 0.92f));
            dbgRt.GetComponent<Image>().pixelsPerUnitMultiplier = 1.9f;
            dbgRt.anchorMin = new Vector2(0f, 1f);
            dbgRt.anchorMax = new Vector2(0f, 1f);
            dbgRt.pivot = new Vector2(0f, 1f);
            dbgRt.anchoredPosition = new Vector2(36f, -108f);
            dbgRt.sizeDelta = new Vector2(540f, 108f);
            TMP_Text dbgLbl = CreateTmp("DebugMetrics", dbgRt, "FPS: 60  Tick: 0", 17f, theme.BodyFont, theme.PlumInk, TextAlignmentOptions.TopLeft);
            StretchFull(dbgLbl.rectTransform);
            dbgLbl.rectTransform.offsetMin = new Vector2(16f, 10f);
            dbgLbl.rectTransform.offsetMax = new Vector2(-16f, -10f);
            dbgRt.gameObject.SetActive(false);

            // ---------------- CHIBI GAMEPLAY MODALS ----------------
            BuildChibiModals(
                rootRt, theme,
                out GameObject pauseOverlay, out Button resumeBtn, out Button leftBtn, out TMP_Text leftLbl, out Button quitBtn, out Button pauseSettingsBtn, out ChibiGameSettingsModal pauseSettingsModal,
                out GameObject helpOverlay, out Button helpCloseBtn,
                out GameObject resultOverlay, out ChibiEndMatchPopup endMatchPopup, out TMP_Text resTitle, out TMP_Text resSub, out TMP_Text resStats, out Button rematchBtn, out Button watchReplayBtn, out Button resMenuBtn,
                out GameObject offerOverlay, out TMP_Text offerLbl, out Button acceptBtn, out Button declineBtn,
                out GameObject noticeOverlay, out TMP_Text noticeLbl, out Button noticeOkBtn);

            // ---------------- BIND MATCH HUD VIEW ----------------
            hudView.SetTopBarContainer(topBar.gameObject);
            hudView.SetNextCardIcon(battleDock.NextCardIcon);
            hudView.AssignGeneratedReferences(
                pauseBtn, enemyBaseFill, enemyBaseHpLbl, timerLbl, surgeRt.gameObject, helpBtn, debugToggleButton: null, resetCamBtn,
                dockRt, battleDock.HandDockRect, battleDock.StatsSectionRect,
                battleDock.OwnBaseFill, battleDock.OwnBaseHpLabel, battleDock.EnergySegments, battleDock.EnergyNumberLabel,
                battleDock.CardSlots, battleDock.NextCardBg, battleDock.NextCardLabel,
                countdownRt.gameObject, countdownLbl, toastRt.gameObject, toastLbl,
                pauseOverlay, resumeBtn, leftBtn, leftLbl, quitBtn,
                helpOverlay, helpCloseBtn,
                resultOverlay, resTitle, resSub, resStats, rematchBtn, resMenuBtn,
                dbgRt.gameObject, dbgLbl);
            hudView.AssignSideTowerHudReferences(
                enemyLeftFill, enemyLeftLbl, enemyRightFill, enemyRightLbl,
                battleDock.OwnLeftTowerFill, battleDock.OwnLeftTowerLabel,
                battleDock.OwnRightTowerFill, battleDock.OwnRightTowerLabel);
            hudView.AssignM6FeatureReferences(
                crownsLbl, watchReplayBtn, emoteToggleBtn, emoteMenuRt.gameObject, emoteOptBtns, emotePopRt.gameObject, emotePopLbl);
            hudView.AssignRematchModalReferences(
                offerOverlay, offerLbl, acceptBtn, declineBtn,
                noticeOverlay, noticeLbl, noticeOkBtn);
            hudView.AssignChibiHudReferences(
                battleDock, arToolRail, foeCrownsLbl, ownCrownsCountLabel: null,
                useCompactCrownScore: true, useIconOnlyArRail: isArMode);
            hudView.AssignPauseSettingsReferences(pauseSettingsBtn, pauseSettingsModal);
            hudView.AssignChibiEndMatchPopup(endMatchPopup);

            ARRoyaleUIManager uiMgr = hudView.GetComponent<ARRoyaleUIManager>();
            if (uiMgr == null) uiMgr = hudView.gameObject.AddComponent<ARRoyaleUIManager>();
            uiMgr.Initialize(null, pauseSettingsModal, battleDock);

            // ---------------- AR PLACEMENT OVERLAY + WAYFINDER (AR ONLY) ----------------
            if (isArMode)
            {
                var scanRoot = new GameObject("ArScanOverlay", typeof(RectTransform));
                scanRoot.transform.SetParent(safeRt, false);
                RectTransform scanRt = scanRoot.GetComponent<RectTransform>();
                StretchFull(scanRt);

                BuildArPlacementOverlayContent(
                    scanRt, theme, previewVisibleCta: false,
                    out Button scanMenuBtn, out Button scanFlashBtn, out Image scanFlashBg,
                    out Button placeTableBtn, out TMP_Text scanStatusLbl);
                scanRoot.SetActive(false);

                // Off-screen AR Wayfinder Guide Pill
                RectTransform guideRt = CreateSlicedImage("ArArenaGuide", safeRt, theme.PanelCream, Color.white);
                guideRt.GetComponent<Image>().pixelsPerUnitMultiplier = 1.9f;
                guideRt.anchorMin = new Vector2(0.5f, 0.5f);
                guideRt.anchorMax = new Vector2(0.5f, 0.5f);
                guideRt.sizeDelta = new Vector2(280f, 58f);

                RectTransform arrowRt = CreateImage("GuideArrowRoot", guideRt, theme.IconBack);
                arrowRt.anchorMin = new Vector2(0f, 0.5f);
                arrowRt.anchorMax = new Vector2(0f, 0.5f);
                arrowRt.anchoredPosition = new Vector2(32f, 0f);
                arrowRt.sizeDelta = new Vector2(30f, 30f);

                TMP_Text guideLbl = CreateTmp("GuideLabel", guideRt, "ARENA  1.0m", 20f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Left);
                guideLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
                guideLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
                guideLbl.rectTransform.offsetMin = new Vector2(56f, 0f);
                guideLbl.rectTransform.offsetMax = new Vector2(-14f, 0f);
                guideLbl.textWrappingMode = TextWrappingModes.NoWrap;
                guideRt.gameObject.SetActive(false);

                hudView.AssignArReferences(
                    flashBtn, flashBg, flashlightLabel: null, reanchorBtn,
                    scanRoot, scanStatusLbl, placeTableBtn,
                    scanFlashBtn, scanFlashBg, scanMenuBtn,
                    occlusionBtn, occlusionButtonLabel: null, scaleDownBtn, scaleUpBtn, scaleValLbl,
                    guideRt.gameObject, guideRt, arrowRt, guideLbl);
            }
        }

        // =====================================================================
        // HELPERS
        // =====================================================================
        static void CreateEnemyBarColumn(
            RectTransform parent, ARRoyaleThemeConfig theme, Vector2 centerPos, float colWidth,
            string initialHpText, string prefix, bool miniTower,
            out Image fillImage, out TMP_Text hpLabel)
        {
            RectTransform col = CreateRect(miniTower ? "EnemySideCol" : "EnemyKingCol", parent);
            col.anchorMin = new Vector2(0f, 0.5f);
            col.anchorMax = new Vector2(0f, 0.5f);
            col.pivot = new Vector2(0.5f, 0.5f);
            col.anchoredPosition = centerPos;
            col.sizeDelta = new Vector2(colWidth, 50f);

            if (!string.IsNullOrEmpty(prefix))
            {
                TMP_Text preLbl = CreateTmp("Prefix", col, prefix, 15f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Right);
                preLbl.rectTransform.anchorMin = new Vector2(0f, 0.44f);
                preLbl.rectTransform.anchorMax = new Vector2(0.42f, 0.96f);
                preLbl.rectTransform.offsetMin = Vector2.zero;
                preLbl.rectTransform.offsetMax = Vector2.zero;
                preLbl.textWrappingMode = TextWrappingModes.NoWrap;

                hpLabel = CreateTmp("HpValue", col, initialHpText, 16f, theme.DisplayFont, theme.AlertRed, TextAlignmentOptions.Left);
                hpLabel.rectTransform.anchorMin = new Vector2(0.44f, 0.44f);
                hpLabel.rectTransform.anchorMax = new Vector2(1f, 0.96f);
                hpLabel.rectTransform.offsetMin = Vector2.zero;
                hpLabel.rectTransform.offsetMax = Vector2.zero;
                hpLabel.textWrappingMode = TextWrappingModes.NoWrap;
            }
            else
            {
                hpLabel = CreateTmp("HpValue", col, initialHpText, 15f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Center);
                hpLabel.rectTransform.anchorMin = new Vector2(0f, 0.44f);
                hpLabel.rectTransform.anchorMax = new Vector2(1f, 0.96f);
                hpLabel.rectTransform.offsetMin = Vector2.zero;
                hpLabel.rectTransform.offsetMax = Vector2.zero;
                hpLabel.textWrappingMode = TextWrappingModes.NoWrap;
            }

            RectTransform barBg = CreateSlicedImage("BarBg", col, theme.PillTrack, theme.CreamBorder);
            barBg.GetComponent<Image>().pixelsPerUnitMultiplier = 5.5f;
            barBg.anchorMin = new Vector2(0.05f, 0.08f);
            barBg.anchorMax = new Vector2(0.95f, 0.38f);
            barBg.offsetMin = Vector2.zero;
            barBg.offsetMax = Vector2.zero;

            RectTransform fRt = CreateSlicedImage("Fill", barBg, theme.HpBarFill, theme.AlertRed);
            fRt.GetComponent<Image>().pixelsPerUnitMultiplier = 5.5f;
            StretchFull(fRt);
            fRt.offsetMin = new Vector2(2f, 2f);
            fRt.offsetMax = new Vector2(-2f, -2f);
            fillImage = fRt.GetComponent<Image>();
            if (!miniTower) fillImage.rectTransform.anchorMax = Vector2.one;
            if (miniTower && initialHpText.StartsWith("R")) fillImage.rectTransform.anchorMax = new Vector2(0.75f, 1f);
        }

        static Button InstantiateSquareIconBtn(string name, Transform parent, ToyButtonVariant variant, Sprite icon, ARRoyaleThemeConfig theme, float side)
        {
            GameObject go = InstantiateToyButton(name, parent, variant, icon, string.Empty, theme, new Vector2(side, side));
            ToyButton tb = go.GetComponent<ToyButton>();
            if (tb.Label != null) tb.Label.gameObject.SetActive(false);
            if (tb.Icon != null)
            {
                RectTransform iRt = tb.Icon.GetComponent<RectTransform>();
                iRt.sizeDelta = new Vector2(side * 0.56f, side * 0.56f);
                var le = tb.Icon.GetComponent<LayoutElement>();
                if (le != null)
                {
                    le.preferredWidth = side * 0.56f;
                    le.preferredHeight = side * 0.56f;
                }
            }
            return go.GetComponent<Button>();
        }

        static Button CreateRailGlyphButton(string name, Transform parent, Sprite icon, Vector2 size, Color tint)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(ToyButtonJuice));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = size;
            Image bg = go.GetComponent<Image>();
            bg.color = new Color(1f, 1f, 1f, 0.01f);
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            RectTransform ico = CreateImage("Icon", go.transform, icon);
            ico.anchorMin = new Vector2(0.5f, 0.5f);
            ico.anchorMax = new Vector2(0.5f, 0.5f);
            ico.sizeDelta = new Vector2(22f, 22f);
            ico.GetComponent<Image>().color = tint;
            return btn;
        }

        static void BuildChibiModals(
            RectTransform root, ARRoyaleThemeConfig theme,
            out GameObject pauseOverlay, out Button resumeBtn, out Button leftToggleBtn, out TMP_Text leftBtnLbl, out Button pauseQuitBtn, out Button pauseSettingsBtn, out ChibiGameSettingsModal pauseSettingsModal,
            out GameObject helpOverlay, out Button helpCloseBtn,
            out GameObject resultOverlay, out ChibiEndMatchPopup endPopup, out TMP_Text resTitle, out TMP_Text resSub, out TMP_Text resStats, out Button rematchBtn, out Button watchReplayBtn, out Button resMenuBtn,
            out GameObject offerOverlay, out TMP_Text offerLbl, out Button acceptBtn, out Button declineBtn,
            out GameObject noticeOverlay, out TMP_Text noticeLbl, out Button noticeOkBtn)
        {
            // Pause Overlay
            pauseOverlay = CreateBackdrop("PauseOverlay", root);
            RectTransform pPanel = InstantiateToyPanel(pauseOverlay.transform, "PauseBox", "MATCH PAUSED", isBlueRibbon: false, hasClose: false, new Vector2(540f, 500f), out Transform pContent, out _);
            resumeBtn = InstantiateToyButton("ResumeButton", pContent, ToyButtonVariant.Gold, theme.IconBattle, "RESUME BATTLE", theme, new Vector2(400f, 80f)).GetComponent<Button>();
            GameObject settingsBtnGo = InstantiateToyButton("PauseSettingsButton", pContent, ToyButtonVariant.Blue, theme.IconSettings, "GAME SETTINGS", theme, new Vector2(400f, 72f));
            pauseSettingsBtn = settingsBtnGo.GetComponent<Button>();
            GameObject lhGo = InstantiateToyButton("LeftHandedButton", pContent, ToyButtonVariant.Cream, theme.IconController, "Left-Handed: OFF", theme, new Vector2(400f, 68f));
            leftToggleBtn = lhGo.GetComponent<Button>();
            leftBtnLbl = lhGo.GetComponent<ToyButton>().Label;
            GameObject pauseGo = InstantiateToyButton("QuitMatchButton", pContent, ToyButtonVariant.Red, theme.IconBack, "FORFEIT TO MENU", theme, new Vector2(400f, 72f));
            pauseQuitBtn = pauseGo.GetComponent<Button>();
            CenterRect(resumeBtn.GetComponent<RectTransform>(), new Vector2(0f, 114f));
            CenterRect(settingsBtnGo.GetComponent<RectTransform>(), new Vector2(0f, 32f));
            CenterRect(lhGo.GetComponent<RectTransform>(), new Vector2(0f, -44f));
            CenterRect(pauseGo.GetComponent<RectTransform>(), new Vector2(0f, -124f));
            pauseOverlay.SetActive(false);

            // Embedded Game Settings Modal inside Match HUD (opened from PauseBox -> GAME SETTINGS)
            RectTransform settingsRt = InstantiatePrefabRect(SettingsModalPrefabPath, root, "ChibiGameSettingsModal");
            StretchFull(settingsRt);
            pauseSettingsModal = settingsRt.GetComponent<ChibiGameSettingsModal>();
            settingsRt.gameObject.SetActive(false);

            // Help Overlay
            helpOverlay = CreateBackdrop("HowToPlayModal", root);
            RectTransform hPanel = InstantiateToyPanel(helpOverlay.transform, "HowToPanel", "HOW TO PLAY", isBlueRibbon: true, hasClose: true, new Vector2(820f, 540f), out Transform hContent, out _);
            string helpBodyText =
                "1. DEPLOY & POCKET: Elixir fills automatically (2x Surge in the final 60s). Place troops on your side — topple a 1500 HP Lane Tower to unlock Pocket Deploy!\n\n" +
                "2. SPELLS & KING TOWER: Fireball, Frost & Rage cast anywhere. The 3000 HP King Tower wakes when damaged or when a Lane Tower falls.\n\n" +
                "3. AR TABLETOP: Use the right AR rail for Flashlight, Occlusion, Arena Scale (+/-), or Re-Anchor.";
            TMP_Text hBody = CreateTmp("Body", hContent, helpBodyText, 21f, theme.BodyFont, theme.PlumInk, TextAlignmentOptions.TopLeft);
            StretchFull(hBody.rectTransform);
            hBody.rectTransform.offsetMin = new Vector2(36f, 98f);
            hBody.rectTransform.offsetMax = new Vector2(-36f, -46f);
            GameObject gotItGo = InstantiateToyButton("CloseHelp", hContent, ToyButtonVariant.Gold, null, "GOT IT!", theme, new Vector2(260f, 68f));
            RectTransform giRt = gotItGo.GetComponent<RectTransform>();
            giRt.anchorMin = new Vector2(0.5f, 0f); giRt.anchorMax = new Vector2(0.5f, 0f);
            giRt.pivot = new Vector2(0.5f, 0f); giRt.anchoredPosition = new Vector2(0f, 24f);
            helpCloseBtn = gotItGo.GetComponent<Button>();
            helpOverlay.SetActive(false);

            // Phase 7 Chibi End-Match Results Overlay (Victory & Defeat Popups + invisible test proxy labels)
            RectTransform resRt = InstantiatePrefabRect(EndMatchPopupPrefabPath, root, "ResultOverlay");
            StretchFull(resRt);
            resultOverlay = resRt.gameObject;
            endPopup = resultOverlay.GetComponent<ChibiEndMatchPopup>();

            var proxyGo = new GameObject("TestProxyLabels", typeof(RectTransform), typeof(CanvasGroup));
            proxyGo.transform.SetParent(resRt, false);
            RectTransform proxyRt = proxyGo.GetComponent<RectTransform>();
            StretchFull(proxyRt);
            CanvasGroup proxyCg = proxyGo.GetComponent<CanvasGroup>();
            proxyCg.alpha = 0f;
            proxyCg.interactable = false;
            proxyCg.blocksRaycasts = false;

            resTitle = CreateTmp("ResultTitle", proxyRt, "VICTORY!", 20f, theme.DisplayFont, Color.clear, TextAlignmentOptions.Center);
            resTitle.rectTransform.sizeDelta = new Vector2(600f, 44f);
            resSub = CreateTmp("ResultSub", proxyRt, string.Empty, 16f, theme.BodyFont, Color.clear, TextAlignmentOptions.Center);
            resSub.rectTransform.sizeDelta = new Vector2(600f, 36f);
            resStats = CreateTmp("ResultStats", proxyRt, string.Empty, 16f, theme.BodyFont, Color.clear, TextAlignmentOptions.Center);
            resStats.rectTransform.sizeDelta = new Vector2(600f, 36f);
            rematchBtn = null;
            watchReplayBtn = null;
            resMenuBtn = null;
            resultOverlay.SetActive(false);

            // Rematch Offer Overlay
            offerOverlay = CreateBackdrop("RematchOfferOverlay", root);
            InstantiateToyPanel(offerOverlay.transform, "RematchOfferBox", "REMATCH REQUEST!", isBlueRibbon: true, hasClose: false, new Vector2(640f, 350f), out Transform oContent, out _);
            offerLbl = CreateTmp("OfferBody", oContent, "Opponent from previous match wants a rematch!", 23f, theme.BodyFont, theme.PlumInk, TextAlignmentOptions.Center);
            CenterRect(offerLbl.rectTransform, new Vector2(0f, 22f)); offerLbl.rectTransform.sizeDelta = new Vector2(560f, 90f);
            acceptBtn = InstantiateToyButton("RematchAcceptButton", oContent, ToyButtonVariant.Green, theme.IconCheckmark, "ACCEPT", theme, new Vector2(236f, 68f)).GetComponent<Button>();
            CenterRect(acceptBtn.GetComponent<RectTransform>(), new Vector2(-132f, -94f));
            declineBtn = InstantiateToyButton("RematchDeclineButton", oContent, ToyButtonVariant.Red, theme.IconCloseX, "DECLINE", theme, new Vector2(236f, 68f)).GetComponent<Button>();
            CenterRect(declineBtn.GetComponent<RectTransform>(), new Vector2(132f, -94f));
            offerOverlay.SetActive(false);

            // Rematch Notice Overlay
            noticeOverlay = CreateBackdrop("RematchNoticeOverlay", root);
            InstantiateToyPanel(noticeOverlay.transform, "RematchNoticeBox", "REMATCH DECLINED", isBlueRibbon: false, hasClose: false, new Vector2(600f, 320f), out Transform nContent, out _);
            noticeLbl = CreateTmp("NoticeBody", nContent, "Opponent declined your rematch request.", 23f, theme.BodyFont, theme.PlumInk, TextAlignmentOptions.Center);
            CenterRect(noticeLbl.rectTransform, new Vector2(0f, 22f)); noticeLbl.rectTransform.sizeDelta = new Vector2(520f, 80f);
            noticeOkBtn = InstantiateToyButton("RematchNoticeOkButton", nContent, ToyButtonVariant.Blue, null, "OK", theme, new Vector2(220f, 66f)).GetComponent<Button>();
            CenterRect(noticeOkBtn.GetComponent<RectTransform>(), new Vector2(0f, -88f));
            noticeOverlay.SetActive(false);
        }

        static void CenterRect(RectTransform rt, Vector2 anchoredPos)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
        }

        static GameObject CreateBackdrop(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            StretchFull(go.GetComponent<RectTransform>());
            go.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.14f, 0.56f);
            return go;
        }

        static RectTransform InstantiateToyPanel(Transform parent, string name, string title, bool isBlueRibbon, bool hasClose, Vector2 size, out Transform contentRoot, out Button closeBtn)
        {
            RectTransform rt = InstantiatePrefabRect("Assets/UI/Components/ToyPanel.prefab", parent, name);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            ToyPanel tp = rt.GetComponent<ToyPanel>();
            tp.ConfigureRibbon(true, isBlueRibbon, title);
            tp.ConfigureCloseButton(hasClose);
            contentRoot = tp.ContentRoot;
            closeBtn = tp.CloseButton != null ? tp.CloseButton.Button : null;
            return rt;
        }

        // =====================================================================
        // SCREENSHOT PREVIEW CAPTURE
        // =====================================================================
        enum PreviewBackdropKind { FlatKingdom, TabletopWood }

        static void CapturePrefabPreview(string prefabPath, int width, int height, string pngPath, PreviewBackdropKind bgKind, bool mirrorLeftHanded = false)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("PreviewCamera", typeof(Camera), typeof(UniversalAdditionalCameraData));
            camGo.tag = "MainCamera";
            Camera cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bgKind == PreviewBackdropKind.TabletopWood
                ? new Color32(0xC6, 0x9C, 0x6D, 0xFF)
                : new Color32(0x7A, 0xCB, 0xF2, 0xFF);

            var canvasGo = new GameObject("PreviewCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Simulated arena/tabletop backdrop in Preview ONLY (Prefabs themselves keep transparent passthrough)
            Sprite bgSprite = bgKind == PreviewBackdropKind.FlatKingdom
                ? AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/Backgrounds/bg_kingdom.png")
                : null;
            if (bgSprite != null)
            {
                var bgGo = new GameObject("PreviewBg", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
                bgGo.transform.SetParent(canvasGo.transform, false);
                StretchFull(bgGo.GetComponent<RectTransform>());
                bgGo.GetComponent<Image>().sprite = bgSprite;
                AspectRatioFitter arf = bgGo.GetComponent<AspectRatioFitter>();
                arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                arf.aspectRatio = 16f / 9f;
            }
            else if (bgKind == PreviewBackdropKind.TabletopWood)
            {
                var tblGo = new GameObject("PreviewTableMat", typeof(RectTransform), typeof(Image));
                tblGo.transform.SetParent(canvasGo.transform, false);
                StretchFull(tblGo.GetComponent<RectTransform>());
                tblGo.GetComponent<Image>().color = new Color32(0xBF, 0x93, 0x62, 0xFF);
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvasGo.transform);
            StretchFull(inst.GetComponent<RectTransform>());
            if (mirrorLeftHanded)
            {
                BattleDock dock = inst.GetComponentInChildren<BattleDock>(true);
                if (dock != null) dock.SetLeftHanded(true);
            }

            RenderCanvasToPng(canvas, cam, width, height, pngPath);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        // =====================================================================
        // PHASE 7: END-MATCH RESULTS POPUP PREFAB (VICTORY & DEFEAT)
        // =====================================================================
        static void BuildEndMatchPopupPrefab(ARRoyaleThemeConfig theme)
        {
            var root = new GameObject("ChibiEndMatchPopup", typeof(RectTransform), typeof(ChibiEndMatchPopup));
            RectTransform rootRt = root.GetComponent<RectTransform>();
            StretchFull(rootRt);

            // ---------------- VICTORY GROUP ----------------
            var vicGo = new GameObject("VictoryGroup", typeof(RectTransform), typeof(Image));
            vicGo.transform.SetParent(rootRt, false);
            StretchFull(vicGo.GetComponent<RectTransform>());
            vicGo.GetComponent<Image>().color = new Color(24f / 255f, 16f / 255f, 10f / 255f, 0.48f);

            RectTransform sunRt = CreateImage("SunbeamBurst", vicGo.transform, theme.SunbeamBurst);
            CenterRect(sunRt, new Vector2(0f, 36f));
            sunRt.sizeDelta = new Vector2(980f, 980f);
            sunRt.GetComponent<Image>().color = new Color(1f, 0.94f, 0.72f, 0.72f);

            var confettiList = new List<RectTransform>(14);
            Vector2[] confettiPos =
            {
                new Vector2(-560f, 250f), new Vector2(-470f, 80f), new Vector2(-590f, -150f), new Vector2(-490f, -290f),
                new Vector2(560f, 240f), new Vector2(490f, 60f), new Vector2(580f, -130f), new Vector2(470f, -280f),
                new Vector2(-280f, 380f), new Vector2(280f, 380f), new Vector2(-380f, 330f), new Vector2(380f, 330f),
                new Vector2(-650f, 140f), new Vector2(650f, 140f),
            };
            Color[] confettiColors =
            {
                new Color32(0xFF, 0xCF, 0x48, 0xFF), new Color32(0xFF, 0x6B, 0x7A, 0xFF),
                new Color32(0x52, 0xC4, 0xFF, 0xFF), new Color32(0x63, 0xE2, 0x7C, 0xFF)
            };
            for (int i = 0; i < confettiPos.Length; i++)
            {
                bool isStar = i >= 8;
                RectTransform cp = CreateImage($"Confetti_{i}", vicGo.transform, isStar ? theme.SparkleStar : theme.ConfettiPiece);
                CenterRect(cp, confettiPos[i]);
                cp.sizeDelta = isStar ? new Vector2(38f, 38f) : new Vector2(28f, 16f);
                cp.localRotation = Quaternion.Euler(0f, 0f, (i * 37) % 360);
                cp.GetComponent<Image>().color = isStar ? Color.white : confettiColors[i % confettiColors.Length];
                confettiList.Add(cp);
            }

            RectTransform vCardRt = CreateSlicedImage("VictoryCard", vicGo.transform, theme.PanelCream, Color.white);
            CenterRect(vCardRt, new Vector2(0f, -12f));
            vCardRt.sizeDelta = new Vector2(880f, 590f);
            vCardRt.GetComponent<Image>().pixelsPerUnitMultiplier = 1.6f;

            // Arched Red & Gold Victory Ribbon overlapping top edge + Kawaii top Crown
            RectTransform vRibbonRt = CreateImage("VictoryRibbon", vCardRt, theme.RibbonVictoryRed);
            vRibbonRt.anchorMin = new Vector2(0.5f, 1f);
            vRibbonRt.anchorMax = new Vector2(0.5f, 1f);
            vRibbonRt.pivot = new Vector2(0.5f, 0.5f);
            vRibbonRt.anchoredPosition = new Vector2(0f, 18f);
            vRibbonRt.sizeDelta = new Vector2(740f, 200f);

            RectTransform vTopCrownRt = CreateImage("VictoryTopCrown", vRibbonRt, theme.CrownVictoryTop);
            vTopCrownRt.anchorMin = new Vector2(0.5f, 1f);
            vTopCrownRt.anchorMax = new Vector2(0.5f, 1f);
            vTopCrownRt.pivot = new Vector2(0.5f, 0.5f);
            vTopCrownRt.anchoredPosition = new Vector2(0f, 6f);
            vTopCrownRt.sizeDelta = new Vector2(118f, 118f);

            TMP_Text vBannerLbl = CreateTmp("VictoryTitle", vRibbonRt, "VICTORY!", 60f, theme.DisplayFont, new Color32(0xFF, 0xE6, 0x7A, 0xFF), TextAlignmentOptions.Center);
            if (theme.DisplayOutlinedMaterial != null) vBannerLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(vBannerLbl.rectTransform);
            vBannerLbl.rectTransform.offsetMin = new Vector2(96f, 44f);
            vBannerLbl.rectTransform.offsetMax = new Vector2(-96f, -34f);

            // Flanking Mascots
            RectTransform kVicRt = CreateImage("ChibiKingVictory", vCardRt, theme.ChibiKingVictory);
            CenterRect(kVicRt, new Vector2(-312f, 84f));
            kVicRt.sizeDelta = new Vector2(204f, 204f);

            RectTransform nVicRt = CreateImage("ChibiKnightVictory", vCardRt, theme.ChibiKnightVictory);
            CenterRect(nVicRt, new Vector2(314f, 84f));
            nVicRt.sizeDelta = new Vector2(196f, 196f);

            // Center 3-Crown Blue Velvet Pedestal & Scoreboard Pill
            RectTransform pedRoot = CreateRect("PedestalCluster", vCardRt);
            CenterRect(pedRoot, new Vector2(0f, 92f));
            pedRoot.sizeDelta = new Vector2(440f, 200f);

            RectTransform pedRt = CreateImage("PedestalBlueVelvet", pedRoot, theme.PedestalBlueVelvet);
            CenterRect(pedRt, new Vector2(0f, -20f));
            pedRt.sizeDelta = new Vector2(436f, 98f);

            var vCrowns = new Image[3];
            Vector2[] cOffsets = { new Vector2(-114f, 44f), new Vector2(0f, 54f), new Vector2(114f, 44f) };
            Vector2[] cSizes = { new Vector2(114f, 114f), new Vector2(130f, 130f), new Vector2(114f, 114f) };
            for (int i = 0; i < 3; i++)
            {
                RectTransform cr = CreateImage($"PedestalCrown_{i}", pedRoot, theme.CrownGold3D);
                CenterRect(cr, cOffsets[i]);
                cr.sizeDelta = cSizes[i];
                vCrowns[i] = cr.GetComponent<Image>();
            }

            TMP_Text vCrownsLbl = CreateTmp("CrownsCountText", pedRt, "3 CROWNS", 19f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayBadgeNumbersMaterial != null) vCrownsLbl.fontSharedMaterial = theme.DisplayBadgeNumbersMaterial;
            else if (theme.DisplayOutlinedMaterial != null) vCrownsLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(vCrownsLbl.rectTransform);
            vCrownsLbl.rectTransform.offsetMin = new Vector2(12f, 16f);
            vCrownsLbl.rectTransform.offsetMax = new Vector2(-12f, -6f);

            RectTransform vScorePill = CreateSlicedImage("VictoryScorePill", pedRoot, theme.PillBadge ?? theme.PanelCream, theme.CreamPanel);
            CenterRect(vScorePill, new Vector2(0f, -72f));
            vScorePill.sizeDelta = new Vector2(188f, 50f);
            vScorePill.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;

            var vsHlg = vScorePill.gameObject.AddComponent<HorizontalLayoutGroup>();
            vsHlg.padding = new RectOffset(18, 18, 4, 4);
            vsHlg.spacing = 10f;
            vsHlg.childAlignment = TextAnchor.MiddleCenter;
            vsHlg.childControlWidth = false;
            vsHlg.childControlHeight = false;

            TMP_Text vScoreTxt = CreateTmp("ScoreValue", vScorePill, "3 - 1", 28f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Center);
            if (theme.DisplayCleanPlumMaterial != null) vScoreTxt.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
            vScoreTxt.rectTransform.sizeDelta = new Vector2(88f, 40f);
            vScoreTxt.textWrappingMode = TextWrappingModes.NoWrap;
            RectTransform vSilvCr = CreateImage("SilverOppCrown", vScorePill, theme.CrownSilverOpp);
            vSilvCr.sizeDelta = new Vector2(36f, 34f);

            // REWARDS EARNED Recessed Box
            RectTransform vRewardsRt = CreateSlicedImage("RewardsEarnedBox", vCardRt, theme.SlotInset, Color.white);
            CenterRect(vRewardsRt, new Vector2(0f, -124f));
            vRewardsRt.sizeDelta = new Vector2(780f, 152f);
            vRewardsRt.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;

            RectTransform vTabRt = CreateSlicedImage("RewardsTab", vRewardsRt, theme.PanelCream, Color.white);
            vTabRt.anchorMin = new Vector2(0.5f, 1f);
            vTabRt.anchorMax = new Vector2(0.5f, 1f);
            vTabRt.pivot = new Vector2(0.5f, 0.5f);
            vTabRt.anchoredPosition = new Vector2(0f, 4f);
            vTabRt.sizeDelta = new Vector2(262f, 42f);
            vTabRt.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
            TMP_Text vTabTxt = CreateTmp("TabLabel", vTabRt, "REWARDS EARNED", 15f, theme.DisplayFont, theme.MutedSubtext, TextAlignmentOptions.Center);
            if (theme.DisplayCleanPlumMaterial != null) vTabTxt.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
            StretchFull(vTabTxt.rectTransform);

            var vRewRow = CreateRect("RewardsRow", vRewardsRt);
            StretchFull(vRewRow);
            vRewRow.offsetMin = new Vector2(20f, 10f);
            vRewRow.offsetMax = new Vector2(-20f, -20f);
            var vrHlg = vRewRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            vrHlg.spacing = 12f;
            vrHlg.childAlignment = TextAnchor.MiddleCenter;
            vrHlg.childControlWidth = true;
            vrHlg.childControlHeight = true;
            vrHlg.childForceExpandWidth = true;
            vrHlg.childForceExpandHeight = true;

            // Column 1: Golden Chest
            RectTransform chestCol = CreateRewardColumn("RewardChest", vRewRow, theme.ChestGoldenToy, null, "Golden Chest", theme, Color.white, iconSize: 70f, out _, out RectTransform chestRt);
            // Column 2: +30 Trophies
            CreateRewardColumn("RewardTrophies", vRewRow, theme.IconTrophyGold ?? theme.IconBattle, "+30", "Trophies", theme, theme.GoldCta, iconSize: 48f, out TMP_Text vTrophyVal, out _);
            // Column 3: +250 Gold Coins
            CreateRewardColumn("RewardGold", vRewRow, theme.IconCoinStack, "+250", "Gold Coins", theme, theme.GoldCta, iconSize: 50f, out TMP_Text vGoldVal, out _);
            // Column 4: +25 Elixir Shards
            CreateRewardColumn("RewardShards", vRewRow, theme.IconElixirShard, "+25", "Elixir Shards", theme, theme.ElixirPurple, iconSize: 48f, out TMP_Text vShardVal, out _);

            // Bottom Overlapping Action Buttons (SHARE + CLAIM & CONTINUE >)
            GameObject shareBtnGo = InstantiateToyButton("VictoryShareButton", vCardRt, ToyButtonVariant.Blue, theme.IconShare, "SHARE", theme, new Vector2(236f, 84f));
            RectTransform shareRt = shareBtnGo.GetComponent<RectTransform>();
            shareRt.anchorMin = new Vector2(0.5f, 0f);
            shareRt.anchorMax = new Vector2(0.5f, 0f);
            shareRt.pivot = new Vector2(0.5f, 0.5f);
            shareRt.anchoredPosition = new Vector2(-228f, 0f);
            ToyButton shareTb = shareBtnGo.GetComponent<ToyButton>();
            shareTb.Label.fontSize = 25f;

            GameObject claimBtnGo = InstantiateToyButton("VictoryClaimButton", vCardRt, ToyButtonVariant.Green, null, "CLAIM & CONTINUE", theme, new Vector2(442f, 84f));
            RectTransform claimRt = claimBtnGo.GetComponent<RectTransform>();
            claimRt.anchorMin = new Vector2(0.5f, 0f);
            claimRt.anchorMax = new Vector2(0.5f, 0f);
            claimRt.pivot = new Vector2(0.5f, 0.5f);
            claimRt.anchoredPosition = new Vector2(114f, 0f);
            ToyButton claimTb = claimBtnGo.GetComponent<ToyButton>();
            claimTb.Label.fontSize = 23f;
            AttachTrailingIcon(claimBtnGo, theme.IconArrowRight, new Vector2(30f, 30f));

            // ---------------- DEFEAT GROUP ----------------
            var defGo = new GameObject("DefeatGroup", typeof(RectTransform), typeof(Image));
            defGo.transform.SetParent(rootRt, false);
            StretchFull(defGo.GetComponent<RectTransform>());
            defGo.GetComponent<Image>().color = new Color(12f / 255f, 16f / 255f, 38f / 255f, 0.68f);

            var dustList = new List<RectTransform>(8);
            Vector2[] dustPos =
            {
                new Vector2(-560f, 220f), new Vector2(-520f, -140f), new Vector2(560f, 210f), new Vector2(530f, -160f),
                new Vector2(-420f, 320f), new Vector2(420f, 320f), new Vector2(-620f, 20f), new Vector2(620f, 20f)
            };
            for (int i = 0; i < dustPos.Length; i++)
            {
                RectTransform dp = CreateImage($"Dust_{i}", defGo.transform, theme.SparkleStar);
                CenterRect(dp, dustPos[i]);
                dp.sizeDelta = new Vector2(24f, 24f);
                dp.GetComponent<Image>().color = new Color(0.86f, 0.90f, 1.0f, 0.48f);
                dustList.Add(dp);
            }

            RectTransform dCardRt = CreateSlicedImage("DefeatCard", defGo.transform, theme.PanelCream, Color.white);
            CenterRect(dCardRt, new Vector2(0f, -10f));
            dCardRt.sizeDelta = new Vector2(880f, 590f);
            dCardRt.GetComponent<Image>().pixelsPerUnitMultiplier = 1.6f;

            // Arched Indigo-Blue Defeat Ribbon overlapping top edge
            RectTransform dRibbonRt = CreateImage("DefeatRibbon", dCardRt, theme.RibbonDefeatBlue);
            dRibbonRt.anchorMin = new Vector2(0.5f, 1f);
            dRibbonRt.anchorMax = new Vector2(0.5f, 1f);
            dRibbonRt.pivot = new Vector2(0.5f, 0.5f);
            dRibbonRt.anchoredPosition = new Vector2(0f, 16f);
            dRibbonRt.sizeDelta = new Vector2(720f, 194f);

            TMP_Text dBannerLbl = CreateTmp("DefeatTitle", dRibbonRt, "DEFEAT", 58f, theme.DisplayFont, new Color32(0xF6, 0xF8, 0xFF, 0xFF), TextAlignmentOptions.Center);
            if (theme.DisplayOutlinedMaterial != null) dBannerLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(dBannerLbl.rectTransform);
            dBannerLbl.rectTransform.offsetMin = new Vector2(96f, 44f);
            dBannerLbl.rectTransform.offsetMax = new Vector2(-96f, -34f);

            // Flanking Defeat Mascots
            RectTransform kDefRt = CreateImage("ChibiKnightDizzy", dCardRt, theme.ChibiKnightDefeatDizzy);
            CenterRect(kDefRt, new Vector2(-312f, 116f));
            kDefRt.sizeDelta = new Vector2(194f, 194f);

            RectTransform kingComfRt = CreateImage("ChibiKingComfort", dCardRt, theme.ChibiKingComfort);
            CenterRect(kingComfRt, new Vector2(314f, 114f));
            kingComfRt.sizeDelta = new Vector2(202f, 202f);

            // Silver Scoreboard Banner + "1 Crown Earned" Subpill
            RectTransform dScoreRoot = CreateRect("ScoreboardCluster", dCardRt);
            CenterRect(dScoreRoot, new Vector2(0f, 134f));
            dScoreRoot.sizeDelta = new Vector2(440f, 120f);

            RectTransform dSubPill = CreateSlicedImage("CrownsEarnedSubPill", dScoreRoot, theme.ScoreboardSilver ?? theme.SlotInset, Color.white);
            CenterRect(dSubPill, new Vector2(0f, -38f));
            dSubPill.sizeDelta = new Vector2(226f, 40f);
            dSubPill.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
            TMP_Text dEarnedLbl = CreateTmp("CrownsEarnedText", dSubPill, "1 Crown Earned", 17f, theme.BodyFont, theme.PlumInk, TextAlignmentOptions.Center);
            StretchFull(dEarnedLbl.rectTransform);
            dEarnedLbl.rectTransform.offsetMin = new Vector2(10f, 3f);
            dEarnedLbl.rectTransform.offsetMax = new Vector2(-10f, 0f);

            RectTransform dBannerPill = CreateSlicedImage("SilverScoreBanner", dScoreRoot, theme.ScoreboardSilver ?? theme.SlotInset, Color.white);
            CenterRect(dBannerPill, new Vector2(0f, 8f));
            dBannerPill.sizeDelta = new Vector2(436f, 66f);
            dBannerPill.GetComponent<Image>().pixelsPerUnitMultiplier = 1.8f;

            // Dead-center 1 - 3 scoreboard label with Player crown on Left and 3 Foe crowns grouped on Right
            TMP_Text dScoreTxt = CreateTmp("ScoreValue", dBannerPill, "1 - 3", 33f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayBadgeNumbersMaterial != null) dScoreTxt.fontSharedMaterial = theme.DisplayBadgeNumbersMaterial;
            else if (theme.DisplayOutlinedMaterial != null) dScoreTxt.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            CenterRect(dScoreTxt.rectTransform, new Vector2(0f, 3f));
            dScoreTxt.rectTransform.sizeDelta = new Vector2(114f, 46f);
            dScoreTxt.textWrappingMode = TextWrappingModes.NoWrap;

            Image dLeftCrown = CreateImage("LeftCrown", dBannerPill, theme.CrownGold3D).GetComponent<Image>();
            CenterRect(dLeftCrown.rectTransform, new Vector2(-88f, 3f));
            dLeftCrown.rectTransform.sizeDelta = new Vector2(44f, 44f);

            var dRightCrowns = new Image[3];
            float[] rOffsets = { 76f, 118f, 160f };
            for (int i = 0; i < 3; i++)
            {
                Image rc = CreateImage($"RightCrown_{i}", dBannerPill, theme.CrownGold3D).GetComponent<Image>();
                CenterRect(rc.rectTransform, new Vector2(rOffsets[i], 3f));
                rc.rectTransform.sizeDelta = new Vector2(38f, 38f);
                dRightCrowns[i] = rc;
            }

            // MATCH RESULTS Recessed Box
            RectTransform dResultsRt = CreateSlicedImage("MatchResultsBox", dCardRt, theme.SlotInset, Color.white);
            CenterRect(dResultsRt, new Vector2(0f, -86f));
            dResultsRt.sizeDelta = new Vector2(780f, 248f);
            dResultsRt.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;

            RectTransform dTabRt = CreateSlicedImage("MatchResultsTab", dResultsRt, theme.PanelCream, Color.white);
            dTabRt.anchorMin = new Vector2(0.5f, 1f);
            dTabRt.anchorMax = new Vector2(0.5f, 1f);
            dTabRt.pivot = new Vector2(0.5f, 0.5f);
            dTabRt.anchoredPosition = new Vector2(0f, 4f);
            dTabRt.sizeDelta = new Vector2(256f, 42f);
            dTabRt.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
            TMP_Text dTabTxt = CreateTmp("TabLabel", dTabRt, "MATCH RESULTS", 16f, theme.DisplayFont, theme.MutedSubtext, TextAlignmentOptions.Center);
            if (theme.DisplayCleanPlumMaterial != null) dTabTxt.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
            StretchFull(dTabTxt.rectTransform);

            TMP_Text dSubheadLbl = CreateTmp("Subheader", dResultsRt, "BETTER LUCK NEXT TIME!", 19f, theme.DisplayFont, new Color32(0x6C, 0x56, 0x47, 0xFF), TextAlignmentOptions.Center);
            if (theme.DisplayCleanPlumMaterial != null) dSubheadLbl.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
            dSubheadLbl.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            dSubheadLbl.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            dSubheadLbl.rectTransform.anchoredPosition = new Vector2(0f, -42f);
            dSubheadLbl.rectTransform.sizeDelta = new Vector2(680f, 34f);

            var dStatRow = CreateRect("DefeatStatsRow", dResultsRt);
            CenterRect(dStatRow, new Vector2(0f, -2f));
            dStatRow.sizeDelta = new Vector2(720f, 92f);
            var drHlg = dStatRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            drHlg.spacing = 10f;
            drHlg.childAlignment = TextAnchor.MiddleCenter;
            drHlg.childControlWidth = true;
            drHlg.childControlHeight = true;
            drHlg.childForceExpandWidth = true;
            drHlg.childForceExpandHeight = true;

            CreateDefeatStatColumn("TrophiesStat", dStatRow, theme.IconTrophyLoss, "-15", "Trophies", theme, new Color32(0xEA, 0x4E, 0x44, 0xFF), iconFirst: false, out TMP_Text dTrophyVal);
            CreateVerticalDivider(dStatRow);
            CreateDefeatStatColumn("GoldStat", dStatRow, theme.IconCoinStack, "+50", "Consolation Gold", theme, theme.GoldCta, iconFirst: false, out TMP_Text dGoldVal);
            CreateVerticalDivider(dStatRow);
            CreateDefeatStatColumn("XpStat", dStatRow, theme.IconXpStar, "+15", "XP", theme, new Color32(0x42, 0xA8, 0xFF, 0xFF), iconFirst: true, out TMP_Text dXpVal);

            // Tip Banner at bottom inside Match Results
            RectTransform tipPill = CreateSlicedImage("TipBanner", dResultsRt, theme.SlotInset, new Color32(0xEB, 0xD9, 0xBC, 0xFF));
            tipPill.anchorMin = new Vector2(0.5f, 0f);
            tipPill.anchorMax = new Vector2(0.5f, 0f);
            tipPill.pivot = new Vector2(0.5f, 0f);
            tipPill.anchoredPosition = new Vector2(0f, 14f);
            tipPill.sizeDelta = new Vector2(724f, 42f);
            tipPill.GetComponent<Image>().pixelsPerUnitMultiplier = 2.4f;
            TMP_Text tipLbl = CreateTmp("TipText", tipPill, "TIP: Try upgrading your Archers or adding Bulwark to your deck!", 16f, theme.BodyFont, new Color32(0x5B, 0x4A, 0x3D, 0xFF), TextAlignmentOptions.Center);
            StretchFull(tipLbl.rectTransform);
            tipLbl.rectTransform.offsetMin = new Vector2(16f, 2f);
            tipLbl.rectTransform.offsetMax = new Vector2(-16f, -2f);

            // Bottom Overlapping Action Buttons (TRY AGAIN + CONTINUE ->)
            GameObject tryAgainGo = InstantiateToyButton("DefeatTryAgainButton", dCardRt, ToyButtonVariant.Gold, theme.IconDamage, "TRY AGAIN", theme, new Vector2(308f, 84f));
            RectTransform tryRt = tryAgainGo.GetComponent<RectTransform>();
            tryRt.anchorMin = new Vector2(0.5f, 0f);
            tryRt.anchorMax = new Vector2(0.5f, 0f);
            tryRt.pivot = new Vector2(0.5f, 0.5f);
            tryRt.anchoredPosition = new Vector2(-170f, 0f);
            tryAgainGo.GetComponent<ToyButton>().Label.fontSize = 25f;

            GameObject contGo = InstantiateToyButton("DefeatContinueButton", dCardRt, ToyButtonVariant.Blue, null, "CONTINUE", theme, new Vector2(308f, 84f));
            RectTransform contRt = contGo.GetComponent<RectTransform>();
            contRt.anchorMin = new Vector2(0.5f, 0f);
            contRt.anchorMax = new Vector2(0.5f, 0f);
            contRt.pivot = new Vector2(0.5f, 0.5f);
            contRt.anchoredPosition = new Vector2(168f, 0f);
            contGo.GetComponent<ToyButton>().Label.fontSize = 25f;
            AttachTrailingIcon(contGo, theme.IconArrowRight, new Vector2(30f, 30f));

            ChibiEndMatchPopup popup = root.GetComponent<ChibiEndMatchPopup>();
            popup.BindReferences(
                vicGo, defGo,
                sunRt, chestRt, confettiList.ToArray(), dustList.ToArray(),
                vBannerLbl, vCrowns, vCrownsLbl, vScoreTxt, vTrophyVal, vGoldVal, vShardVal,
                shareBtnGo.GetComponent<Button>(), claimBtnGo.GetComponent<Button>(),
                dBannerLbl, dLeftCrown, dRightCrowns, dScoreTxt, dEarnedLbl, dSubheadLbl,
                dTrophyVal, dGoldVal, dXpVal, tipLbl,
                tryAgainGo.GetComponent<Button>(), contGo.GetComponent<Button>());
            popup.ShowResult(isVictory: true, isDraw: false, playerCrowns: 3, enemyCrowns: 1,
                new MatchRewardDelta(30, 250, 25, 25, 1), animateRollup: false);

            PrefabUtility.SaveAsPrefabAsset(root, EndMatchPopupPrefabPath);
            Object.DestroyImmediate(root);
        }

        static RectTransform CreateRewardColumn(
            string name, Transform parent, Sprite icon, string valStr, string captionStr,
            ARRoyaleThemeConfig theme, Color valColor, float iconSize,
            out TMP_Text valLbl, out RectTransform iconRt)
        {
            RectTransform col = CreateRect(name, parent);
            var vlg = col.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;

            if (string.IsNullOrEmpty(valStr))
            {
                iconRt = CreateImage("Icon", col, icon);
                iconRt.sizeDelta = new Vector2(iconSize, iconSize);
                valLbl = null;
            }
            else
            {
                var row = CreateRect("TopRow", col);
                row.sizeDelta = new Vector2(170f, 54f);
                var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = 6f;
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.childControlWidth = false;
                hlg.childControlHeight = false;

                iconRt = CreateImage("Icon", row, icon);
                iconRt.sizeDelta = new Vector2(iconSize, iconSize);
                valLbl = CreateTmp("Value", row, valStr, 25f, theme.DisplayFont, valColor, TextAlignmentOptions.Left);
                if (theme.DisplayBadgeNumbersMaterial != null) valLbl.fontSharedMaterial = theme.DisplayBadgeNumbersMaterial;
                else if (theme.DisplayOutlinedMaterial != null) valLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
                valLbl.rectTransform.sizeDelta = new Vector2(88f, 40f);
                valLbl.textWrappingMode = TextWrappingModes.NoWrap;
            }

            TMP_Text cap = CreateTmp("Caption", col, captionStr, 15f, theme.BodyFont, theme.PlumInk, TextAlignmentOptions.Center);
            cap.rectTransform.sizeDelta = new Vector2(168f, 22f);
            cap.textWrappingMode = TextWrappingModes.NoWrap;
            return col;
        }

        static void CreateDefeatStatColumn(
            string name, Transform parent, Sprite icon, string valStr, string captionStr,
            ARRoyaleThemeConfig theme, Color valColor, bool iconFirst, out TMP_Text valLbl)
        {
            RectTransform col = CreateRect(name, parent);
            var vlg = col.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;

            var row = CreateRect("TopRow", col);
            row.sizeDelta = new Vector2(210f, 52f);
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            if (iconFirst)
            {
                CreateImage("Icon", row, icon).sizeDelta = new Vector2(46f, 46f);
                valLbl = CreateTmp("Value", row, valStr, 30f, theme.DisplayFont, valColor, TextAlignmentOptions.Left);
                if (theme.DisplayBadgeNumbersMaterial != null) valLbl.fontSharedMaterial = theme.DisplayBadgeNumbersMaterial;
                else if (theme.DisplayOutlinedMaterial != null) valLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
                valLbl.rectTransform.sizeDelta = new Vector2(82f, 44f);
            }
            else
            {
                valLbl = CreateTmp("Value", row, valStr, 30f, theme.DisplayFont, valColor, TextAlignmentOptions.Right);
                if (theme.DisplayBadgeNumbersMaterial != null) valLbl.fontSharedMaterial = theme.DisplayBadgeNumbersMaterial;
                else if (theme.DisplayOutlinedMaterial != null) valLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
                valLbl.rectTransform.sizeDelta = new Vector2(84f, 44f);
                CreateImage("Icon", row, icon).sizeDelta = new Vector2(48f, 48f);
            }
            valLbl.textWrappingMode = TextWrappingModes.NoWrap;

            TMP_Text cap = CreateTmp("Caption", col, captionStr, 16f, theme.BodyFont, theme.PlumInk, TextAlignmentOptions.Center);
            cap.rectTransform.sizeDelta = new Vector2(204f, 24f);
            cap.textWrappingMode = TextWrappingModes.NoWrap;
        }

        static void CreateVerticalDivider(Transform parent)
        {
            var go = new GameObject("Divider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = new Color32(0xD8, 0xC6, 0xAA, 0xFF);
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = 2f;
            le.preferredHeight = 62f;
            le.flexibleWidth = 0f;
        }

        static void AttachTrailingIcon(GameObject buttonGo, Sprite trailingIcon, Vector2 iconSize)
        {
            if (buttonGo == null || trailingIcon == null) return;
            ToyButton tb = buttonGo.GetComponent<ToyButton>();
            if (tb == null || tb.Label == null) return;
            Transform contentRow = tb.Label.transform.parent;
            if (contentRow == null) return;
            RectTransform tr = CreateImage("TrailingIcon", contentRow, trailingIcon);
            tr.sizeDelta = iconSize;
            var le = tr.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = iconSize.x;
            le.preferredHeight = iconSize.y;
            le.flexibleWidth = 0f;
            tr.SetAsLastSibling();
        }

        static void CaptureEndMatchPreview(int width, int height, string pngPath, bool isVictory)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("PreviewCam", typeof(Camera));
            Camera cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0x7A, 0xCB, 0xF2, 0xFF);

            var canvasGo = new GameObject("PreviewCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            Sprite bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/Backgrounds/bg_kingdom.png");
            if (bgSprite != null)
            {
                var bgGo = new GameObject("PreviewBg", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
                bgGo.transform.SetParent(canvasGo.transform, false);
                StretchFull(bgGo.GetComponent<RectTransform>());
                bgGo.GetComponent<Image>().sprite = bgSprite;
                AspectRatioFitter arf = bgGo.GetComponent<AspectRatioFitter>();
                arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                arf.aspectRatio = 16f / 9f;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EndMatchPopupPrefabPath);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvasGo.transform);
            StretchFull(inst.GetComponent<RectTransform>());
            ChibiEndMatchPopup popup = inst.GetComponent<ChibiEndMatchPopup>();
            popup.ShowResult(
                isVictory: isVictory,
                isDraw: false,
                playerCrowns: isVictory ? 3 : 1,
                enemyCrowns: isVictory ? 1 : 3,
                delta: isVictory ? new MatchRewardDelta(30, 250, 25, 25, 1) : new MatchRewardDelta(-15, 50, 0, 15, 0),
                animateRollup: false);

            RenderCanvasToPng(canvas, cam, width, height, pngPath);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        static void RenderCanvasToPng(Canvas canvas, Camera cam, int width, int height, string pngPath)
        {
            Canvas.ForceUpdateCanvases();
            TMP_Text[] texts = canvas.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null) texts[i].ForceMeshUpdate(true, true);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(canvas.GetComponent<RectTransform>());
            Canvas.ForceUpdateCanvases();

            RenderTexture rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(pngPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            RenderTexture.active = prev;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
        }

        static GameObject InstantiateToyButton(string name, Transform parent, ToyButtonVariant variant, Sprite icon, string text, ARRoyaleThemeConfig theme, Vector2 size)
        {
            RectTransform rt = InstantiatePrefabRect("Assets/UI/Components/ToyButton.prefab", parent, name);
            rt.sizeDelta = size;
            ToyButton tb = rt.GetComponent<ToyButton>();
            tb.SetVariant(variant, theme);
            tb.SetContent(icon, text);
            return rt.gameObject;
        }

        static RectTransform InstantiatePrefabRect(string assetPath, Transform parent, string name)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.name = name;
            return inst.GetComponent<RectTransform>();
        }

        static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        static RectTransform CreateImage(string name, Transform parent, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return go.GetComponent<RectTransform>();
        }

        static RectTransform CreateSlicedImage(string name, Transform parent, Sprite sprite, Color tint)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = tint;
            return go.GetComponent<RectTransform>();
        }

        static TMP_Text CreateTmp(string name, Transform parent, string text, float size, TMP_FontAsset font, Color color, TextAlignmentOptions align)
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

        static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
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
    }
}

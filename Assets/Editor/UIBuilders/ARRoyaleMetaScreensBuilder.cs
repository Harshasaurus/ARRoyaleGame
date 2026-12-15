using System;
using System.IO;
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
    /// <summary>Phase 4 Builder: Creates ChibiDeckBuilderScreen.prefab & ChibiWifiPartyScreen.prefab + captures 1920x1080 and 2400x1080 previews.</summary>
    public static class ARRoyaleMetaScreensBuilder
    {
        public const string DeckScreenPrefabPath = "Assets/UI/Screens/ChibiDeckBuilderScreen.prefab";
        public const string WifiScreenPrefabPath = "Assets/UI/Screens/ChibiWifiPartyScreen.prefab";
        const string UiArtDir = "Assets/_Project/Art/UI";

        [MenuItem("ARRoyale/UI/Build Phase 4 Meta Screens")]
        public static void RunFromMenu()
        {
            ARRoyaleThemeConfig theme = ARRoyaleComponentLibraryBuilder.BuildLibrary();
            EnsureFolder("Assets/UI", "Screens");
            BuildDeckBuilderPrefab(theme);
            BuildWifiPartyPrefab(theme);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ARRoyaleMetaScreensBuilder] Built ChibiDeckBuilderScreen.prefab and ChibiWifiPartyScreen.prefab cleanly.");
        }

        /// <summary>Headless batch entrypoint: builds Phase 4 prefabs, upgrades MainMenu modals, and captures verification screenshots.</summary>
        public static void RunBatchAndCapture()
        {
            try
            {
                ARRoyaleThemeConfig theme = ARRoyaleComponentLibraryBuilder.BuildLibrary();
                EnsureFolder("Assets/UI", "Screens");
                BuildDeckBuilderPrefab(theme);
                BuildWifiPartyPrefab(theme);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Directory.CreateDirectory("Builds/UiPreviews");
                CaptureScreenPrefabAt(DeckScreenPrefabPath, 1920, 1080, "Builds/UiPreviews/phase4_deck_1920x1080.png");
                CaptureScreenPrefabAt(DeckScreenPrefabPath, 2400, 1080, "Builds/UiPreviews/phase4_deck_2400x1080.png");
                CaptureScreenPrefabAt(WifiScreenPrefabPath, 1920, 1080, "Builds/UiPreviews/phase4_wifi_1920x1080.png");
                CaptureScreenPrefabAt(WifiScreenPrefabPath, 2400, 1080, "Builds/UiPreviews/phase4_wifi_2400x1080.png");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ARRoyaleMetaScreensBuilder] Failed: {ex}");
                EditorApplication.Exit(1);
            }
        }

        public static GameObject BuildDeckBuilderPrefab(ARRoyaleThemeConfig theme)
        {
            var root = new GameObject("ChibiDeckBuilderScreen", typeof(RectTransform), typeof(ChibiDeckBuilderScreen));
            RectTransform rootRt = root.GetComponent<RectTransform>();
            StretchFull(rootRt);

            CreateKingdomBackdrop(rootRt, theme);

            RectTransform safeRt = InstantiatePrefabRect("Assets/UI/Components/SafeAreaFitter.prefab", rootRt, "SafeAreaRoot");
            StretchFull(safeRt);

            // Top Header Row (locked to shared 1720px horizontal rail)
            RectTransform topRt = CreateRect("TopBarRow", safeRt);
            topRt.anchorMin = new Vector2(0.5f, 1f);
            topRt.anchorMax = new Vector2(0.5f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = new Vector2(0f, -20f);
            topRt.sizeDelta = new Vector2(1720f, 88f);

            RectTransform titlePill = CreateSlicedImage("HeaderTitlePill", topRt, theme.PanelCream, Color.white);
            titlePill.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
            titlePill.anchorMin = new Vector2(0f, 0.5f);
            titlePill.anchorMax = new Vector2(0f, 0.5f);
            titlePill.pivot = new Vector2(0f, 0.5f);
            titlePill.anchoredPosition = Vector2.zero;
            titlePill.sizeDelta = new Vector2(560f, 84f);

            RectTransform hdrIco = CreateImage("Icon", titlePill, theme.IconDeck);
            hdrIco.anchorMin = new Vector2(0f, 0.5f);
            hdrIco.anchorMax = new Vector2(0f, 0.5f);
            hdrIco.sizeDelta = new Vector2(44f, 44f);
            hdrIco.anchoredPosition = new Vector2(44f, 2f);

            TMP_Text hdrTitle = CreateTmp("Title", titlePill, "CHIBI DECK BUILDER", 24f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Left);
            if (theme.DisplayCleanPlumMaterial != null) hdrTitle.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
            hdrTitle.rectTransform.anchorMin = new Vector2(0f, 0.48f);
            hdrTitle.rectTransform.anchorMax = new Vector2(1f, 0.87f);
            hdrTitle.rectTransform.offsetMin = new Vector2(82f, 0f);
            hdrTitle.rectTransform.offsetMax = new Vector2(-22f, 0f);
            hdrTitle.textWrappingMode = TextWrappingModes.NoWrap;

            TMP_Text hdrSub = CreateTmp("Subtitle", titlePill, "Tap any card to inspect or swap", 17f, theme.BodyFont, theme.MutedSubtext, TextAlignmentOptions.Left);
            hdrSub.rectTransform.anchorMin = new Vector2(0f, 0.16f);
            hdrSub.rectTransform.anchorMax = new Vector2(1f, 0.48f);
            hdrSub.rectTransform.offsetMin = new Vector2(82f, 0f);
            hdrSub.rectTransform.offsetMax = new Vector2(-22f, 0f);
            hdrSub.textWrappingMode = TextWrappingModes.NoWrap;

            GameObject testDeckGo = InstantiateToyButton("TestDeckButton", topRt, ToyButtonVariant.Blue, theme.IconDamage, "Test Deck", theme, new Vector2(236f, 82f));
            RectTransform tdRt = testDeckGo.GetComponent<RectTransform>();
            tdRt.anchorMin = new Vector2(1f, 0.5f);
            tdRt.anchorMax = new Vector2(1f, 0.5f);
            tdRt.pivot = new Vector2(1f, 0.5f);
            tdRt.anchoredPosition = new Vector2(-202f, 0f);
            testDeckGo.GetComponent<ToyButton>().Label.fontSize = 21f;

            GameObject backGo = InstantiateToyButton("BackToBattleButton", topRt, ToyButtonVariant.Cream, theme.IconBack, "Battle", theme, new Vector2(186f, 82f));
            RectTransform bkRt = backGo.GetComponent<RectTransform>();
            bkRt.anchorMin = new Vector2(1f, 0.5f);
            bkRt.anchorMax = new Vector2(1f, 0.5f);
            bkRt.pivot = new Vector2(1f, 0.5f);
            bkRt.anchoredPosition = Vector2.zero;
            backGo.GetComponent<ToyButton>().Label.fontSize = 22f;

            // Center Two-Column Stage (aligned with 1720px rail)
            RectTransform centerStage = CreateRect("CenterStage", safeRt);
            centerStage.anchorMin = new Vector2(0.5f, 0.5f);
            centerStage.anchorMax = new Vector2(0.5f, 0.5f);
            centerStage.pivot = new Vector2(0.5f, 0.5f);
            centerStage.anchoredPosition = new Vector2(0f, 12f);
            centerStage.sizeDelta = new Vector2(1720f, 640f);

            // LEFT PANEL: ACTIVE BATTLE DECK (8/8)
            RectTransform leftPanel = CreateSlicedImage("ActiveDeckPanel", centerStage, theme.PanelCream, Color.white);
            leftPanel.GetComponent<Image>().pixelsPerUnitMultiplier = 1.6f;
            leftPanel.anchorMin = new Vector2(0f, 0.5f);
            leftPanel.anchorMax = new Vector2(0f, 0.5f);
            leftPanel.pivot = new Vector2(0f, 0.5f);
            leftPanel.anchoredPosition = Vector2.zero;
            leftPanel.sizeDelta = new Vector2(988f, 646f);

            TMP_Text activeHdr = CreateTmp("ActiveHeader", leftPanel, "ACTIVE BATTLE DECK (8/8)", 24f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Left);
            if (theme.DisplayCleanPlumMaterial != null) activeHdr.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
            activeHdr.rectTransform.anchorMin = new Vector2(0f, 1f);
            activeHdr.rectTransform.anchorMax = new Vector2(0.64f, 1f);
            activeHdr.rectTransform.offsetMin = new Vector2(28f, -64f);
            activeHdr.rectTransform.offsetMax = new Vector2(0f, -16f);
            activeHdr.textWrappingMode = TextWrappingModes.NoWrap;

            Sprite pillSprite = theme.PillBadge != null ? theme.PillBadge : theme.PillTrack;
            RectTransform avgPill = CreateSlicedImage("AvgElixirPill", leftPanel, pillSprite, theme.ElixirPurple);
            avgPill.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
            avgPill.anchorMin = new Vector2(1f, 1f);
            avgPill.anchorMax = new Vector2(1f, 1f);
            avgPill.pivot = new Vector2(1f, 1f);
            avgPill.anchoredPosition = new Vector2(-28f, -19f);
            avgPill.sizeDelta = new Vector2(224f, 42f);
            var avgHlg = avgPill.gameObject.AddComponent<HorizontalLayoutGroup>();
            avgHlg.spacing = 8f;
            avgHlg.padding = new RectOffset(16, 16, 2, 4);
            avgHlg.childAlignment = TextAnchor.MiddleCenter;
            avgHlg.childControlWidth = false;
            avgHlg.childControlHeight = false;
            avgHlg.childForceExpandWidth = false;
            avgHlg.childForceExpandHeight = false;
            RectTransform avgIco = CreateImage("Drop", avgPill, theme.IconElixir);
            avgIco.sizeDelta = new Vector2(22f, 24f);
            TMP_Text avgLbl = CreateTmp("Text", avgPill, "3.50 Avg Elixir", 16f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayBadgeNumbersMaterial != null) avgLbl.fontSharedMaterial = theme.DisplayBadgeNumbersMaterial;
            else if (theme.DisplayOutlinedMaterial != null) avgLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            avgLbl.textWrappingMode = TextWrappingModes.NoWrap;
            var avgCsf = avgLbl.gameObject.AddComponent<ContentSizeFitter>();
            avgCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            avgCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            RectTransform activeGrid = CreateRect("ActiveCardsGrid", leftPanel);
            activeGrid.anchorMin = Vector2.zero;
            activeGrid.anchorMax = Vector2.one;
            activeGrid.offsetMin = new Vector2(26f, 22f);
            activeGrid.offsetMax = new Vector2(-26f, -82f);
            var activeGlg = activeGrid.gameObject.AddComponent<GridLayoutGroup>();
            activeGlg.cellSize = new Vector2(218f, 256f);
            activeGlg.spacing = new Vector2(18f, 20f);
            activeGlg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            activeGlg.constraintCount = 4;
            activeGlg.childAlignment = TextAnchor.MiddleCenter;

            Sprite[] cardSprites = LoadCardSprites();
            var activeWidgets = new TroopCardWidget[8];
            for (int i = 0; i < 8; i++)
            {
                RectTransform cRt = InstantiatePrefabRect("Assets/UI/Components/TroopCardWidget.prefab", activeGrid, $"ActiveCard_{i}");
                TuneCardWidgetProportions(cRt);
                activeWidgets[i] = cRt.GetComponent<TroopCardWidget>();
            }

            // RIGHT COLUMN (Reserve + Inspector)
            RectTransform rightCol = CreateRect("RightColumn", centerStage);
            rightCol.anchorMin = new Vector2(1f, 0.5f);
            rightCol.anchorMax = new Vector2(1f, 0.5f);
            rightCol.pivot = new Vector2(1f, 0.5f);
            rightCol.anchoredPosition = Vector2.zero;
            rightCol.sizeDelta = new Vector2(704f, 646f);

            // RIGHT TOP: RESERVE COLLECTION (4)
            RectTransform resPanel = CreateSlicedImage("ReservePanel", rightCol, theme.PanelCream, Color.white);
            resPanel.GetComponent<Image>().pixelsPerUnitMultiplier = 1.6f;
            resPanel.anchorMin = new Vector2(0f, 1f);
            resPanel.anchorMax = new Vector2(1f, 1f);
            resPanel.pivot = new Vector2(0.5f, 1f);
            resPanel.anchoredPosition = Vector2.zero;
            resPanel.sizeDelta = new Vector2(0f, 260f);

            TMP_Text resHdr = CreateTmp("ReserveHeader", resPanel, "RESERVE COLLECTION (4)", 23f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Left);
            if (theme.DisplayCleanPlumMaterial != null) resHdr.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
            resHdr.rectTransform.anchorMin = new Vector2(0f, 1f);
            resHdr.rectTransform.anchorMax = new Vector2(1f, 1f);
            resHdr.rectTransform.offsetMin = new Vector2(28f, -52f);
            resHdr.rectTransform.offsetMax = new Vector2(-28f, -14f);
            resHdr.textWrappingMode = TextWrappingModes.NoWrap;

            RectTransform resRow = CreateRect("ReserveCardsRow", resPanel);
            resRow.anchorMin = Vector2.zero;
            resRow.anchorMax = Vector2.one;
            resRow.offsetMin = new Vector2(26f, 20f);
            resRow.offsetMax = new Vector2(-26f, -58f);
            var resGlg = resRow.gameObject.AddComponent<GridLayoutGroup>();
            resGlg.cellSize = new Vector2(146f, 174f);
            resGlg.spacing = new Vector2(18f, 0f);
            resGlg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            resGlg.constraintCount = 4;
            resGlg.childAlignment = TextAnchor.MiddleCenter;

            var reserveWidgets = new TroopCardWidget[4];
            for (int r = 0; r < 4; r++)
            {
                RectTransform cRt = InstantiatePrefabRect("Assets/UI/Components/TroopCardWidget.prefab", resRow, $"ReserveCard_{r}");
                TuneCardWidgetProportions(cRt, compact: true);
                reserveWidgets[r] = cRt.GetComponent<TroopCardWidget>();
            }

            // RIGHT BOTTOM: CARD INSPECTOR
            RectTransform insPanel = CreateSlicedImage("InspectorPanel", rightCol, theme.PanelCream, Color.white);
            insPanel.GetComponent<Image>().pixelsPerUnitMultiplier = 1.6f;
            insPanel.anchorMin = new Vector2(0f, 0f);
            insPanel.anchorMax = new Vector2(1f, 0f);
            insPanel.pivot = new Vector2(0.5f, 0f);
            insPanel.anchoredPosition = Vector2.zero;
            insPanel.sizeDelta = new Vector2(0f, 362f);

            TMP_Text insHdr = CreateTmp("InspectorHeader", insPanel, "CARD INSPECTOR", 23f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Left);
            if (theme.DisplayCleanPlumMaterial != null) insHdr.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
            insHdr.rectTransform.anchorMin = new Vector2(0f, 1f);
            insHdr.rectTransform.anchorMax = new Vector2(1f, 1f);
            insHdr.rectTransform.offsetMin = new Vector2(28f, -52f);
            insHdr.rectTransform.offsetMax = new Vector2(-28f, -14f);
            insHdr.textWrappingMode = TextWrappingModes.NoWrap;

            // Exact square frame so 1:1 troop portrait sits with equal 9px padding on all 4 sides
            RectTransform porFrame = CreateSlicedImage("PortraitFrame", insPanel, theme.BtnGold, Color.white);
            porFrame.GetComponent<Image>().pixelsPerUnitMultiplier = 1.6f;
            porFrame.anchorMin = new Vector2(0f, 0f);
            porFrame.anchorMax = new Vector2(0f, 0f);
            porFrame.pivot = new Vector2(0f, 0f);
            porFrame.anchoredPosition = new Vector2(28f, 26f);
            porFrame.sizeDelta = new Vector2(256f, 258f);

            RectTransform porInner = CreateSlicedImage("Inner", porFrame, theme.SlotInset, Color.white);
            porInner.GetComponent<Image>().pixelsPerUnitMultiplier = 1.8f;
            StretchFull(porInner);
            porInner.offsetMin = new Vector2(8f, 10f);
            porInner.offsetMax = new Vector2(-8f, -8f);

            RectTransform porArt = CreateImage("InspectorPortrait", porInner, cardSprites[0]);
            StretchFull(porArt);
            porArt.offsetMin = new Vector2(8f, 8f);
            porArt.offsetMax = new Vector2(-8f, -8f);

            RectTransform insInfo = CreateRect("InspectorDetails", insPanel);
            insInfo.anchorMin = Vector2.zero;
            insInfo.anchorMax = Vector2.one;
            insInfo.offsetMin = new Vector2(304f, 26f);
            insInfo.offsetMax = new Vector2(-28f, -58f);

            TMP_Text insName = CreateTmp("CardName", insInfo, "Footman", 32f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Left);
            if (theme.DisplayCleanPlumMaterial != null) insName.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
            insName.rectTransform.anchorMin = new Vector2(0f, 0.80f);
            insName.rectTransform.anchorMax = new Vector2(1f, 1f);
            insName.rectTransform.offsetMin = Vector2.zero;
            insName.rectTransform.offsetMax = Vector2.zero;
            insName.textWrappingMode = TextWrappingModes.NoWrap;

            RectTransform rolePill = CreateSlicedImage("RoleBadge", insInfo, pillSprite, new Color32(0xF0, 0x7A, 0x24, 0xFF));
            rolePill.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
            rolePill.anchorMin = new Vector2(0f, 0.70f);
            rolePill.anchorMax = new Vector2(0f, 0.70f);
            rolePill.pivot = new Vector2(0f, 0.5f);
            rolePill.sizeDelta = new Vector2(126f, 34f);
            rolePill.anchoredPosition = Vector2.zero;
            TMP_Text roleTxt = CreateTmp("Text", rolePill, "FIGHTER", 14f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayOutlinedMaterial != null) roleTxt.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(roleTxt.rectTransform);
            roleTxt.rectTransform.offsetMin = new Vector2(12f, 0f);
            roleTxt.rectTransform.offsetMax = new Vector2(-12f, 1f);
            roleTxt.textWrappingMode = TextWrappingModes.NoWrap;

            RectTransform elxPill = CreateSlicedImage("ElixirBadge", insInfo, pillSprite, theme.ElixirPurple);
            elxPill.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
            elxPill.anchorMin = new Vector2(0f, 0.70f);
            elxPill.anchorMax = new Vector2(0f, 0.70f);
            elxPill.pivot = new Vector2(0f, 0.5f);
            elxPill.sizeDelta = new Vector2(118f, 34f);
            elxPill.anchoredPosition = new Vector2(136f, 0f);
            TMP_Text elxTxt = CreateTmp("Text", elxPill, "2 Elixir", 14f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayBadgeNumbersMaterial != null) elxTxt.fontSharedMaterial = theme.DisplayBadgeNumbersMaterial;
            else if (theme.DisplayOutlinedMaterial != null) elxTxt.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(elxTxt.rectTransform);
            elxTxt.rectTransform.offsetMin = new Vector2(12f, 0f);
            elxTxt.rectTransform.offsetMax = new Vector2(-12f, 1f);
            elxTxt.textWrappingMode = TextWrappingModes.NoWrap;

            TMP_Text insDesc = CreateTmp("Description", insInfo, "Brave little warrior ready for frontline duty!", 18f, theme.BodyFont, theme.MutedSubtext, TextAlignmentOptions.TopLeft);
            insDesc.rectTransform.anchorMin = new Vector2(0f, 0.34f);
            insDesc.rectTransform.anchorMax = new Vector2(1f, 0.58f);
            insDesc.rectTransform.offsetMin = Vector2.zero;
            insDesc.rectTransform.offsetMax = Vector2.zero;

            RectTransform statsRow = CreateRect("StatsRow", insInfo);
            statsRow.anchorMin = new Vector2(0f, 0f);
            statsRow.anchorMax = new Vector2(1f, 0.30f);
            statsRow.offsetMin = Vector2.zero;
            statsRow.offsetMax = Vector2.zero;
            var statsHlg = statsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            statsHlg.spacing = 12f;
            statsHlg.childControlWidth = true;
            statsHlg.childControlHeight = true;
            statsHlg.childForceExpandWidth = true;
            statsHlg.childForceExpandHeight = true;

            CreateInspectorStatBox(statsRow, theme, theme.IconHp, "HP", "208", out Image s1Ico, out TMP_Text s1Title, out TMP_Text s1Val);
            CreateInspectorStatBox(statsRow, theme, theme.IconDamage, "DMG", "24", out Image s2Ico, out TMP_Text s2Title, out TMP_Text s2Val);
            CreateInspectorStatBox(statsRow, theme, theme.IconSpeed, "SPD", "1.3", out Image s3Ico, out TMP_Text s3Title, out TMP_Text s3Val);

            // BottomNavDock (Deck tab active = 1)
            RectTransform dockRt = InstantiatePrefabRect("Assets/UI/Components/BottomNavDock.prefab", safeRt, "BottomNavDock");
            dockRt.anchorMin = new Vector2(0.5f, 0f);
            dockRt.anchorMax = new Vector2(0.5f, 0f);
            dockRt.pivot = new Vector2(0.5f, 0f);
            dockRt.anchoredPosition = new Vector2(0f, 10f);
            dockRt.sizeDelta = new Vector2(820f, 108f);
            BottomNavDock dock = dockRt.GetComponent<BottomNavDock>();
            dock.SetActiveTab(1, notify: false);

            var screen = root.GetComponent<ChibiDeckBuilderScreen>();
            screen.BindReferences(
                testDeckGo.GetComponent<Button>(),
                backGo.GetComponent<Button>(),
                dock,
                activeHdr,
                avgLbl,
                activeWidgets,
                resHdr,
                reserveWidgets,
                porArt.GetComponent<Image>(),
                insName,
                rolePill.GetComponent<Image>(),
                roleTxt,
                elxTxt,
                insDesc,
                s1Ico, s1Title, s1Val,
                s2Ico, s2Title, s2Val,
                s3Ico, s3Title, s3Val,
                theme,
                cardSprites);
            screen.PopulateEditorPreview();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, DeckScreenPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        public static GameObject BuildWifiPartyPrefab(ARRoyaleThemeConfig theme)
        {
            var root = new GameObject("ChibiWifiPartyScreen", typeof(RectTransform), typeof(ChibiWifiPartyScreen));
            RectTransform rootRt = root.GetComponent<RectTransform>();
            StretchFull(rootRt);

            CreateKingdomBackdrop(rootRt, theme);

            RectTransform safeRt = InstantiatePrefabRect("Assets/UI/Components/SafeAreaFitter.prefab", rootRt, "SafeAreaRoot");
            StretchFull(safeRt);

            // Top Header Row (locked to shared 1720px horizontal rail)
            RectTransform topRt = CreateRect("TopBarRow", safeRt);
            topRt.anchorMin = new Vector2(0.5f, 1f);
            topRt.anchorMax = new Vector2(0.5f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = new Vector2(0f, -20f);
            topRt.sizeDelta = new Vector2(1720f, 88f);

            RectTransform titlePill = CreateSlicedImage("HeaderTitlePill", topRt, theme.PanelCream, Color.white);
            titlePill.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
            titlePill.anchorMin = new Vector2(0f, 0.5f);
            titlePill.anchorMax = new Vector2(0f, 0.5f);
            titlePill.pivot = new Vector2(0f, 0.5f);
            titlePill.anchoredPosition = Vector2.zero;
            titlePill.sizeDelta = new Vector2(656f, 84f);

            RectTransform hdrIco = CreateImage("Icon", titlePill, theme.IconWifiSwords);
            hdrIco.anchorMin = new Vector2(0f, 0.5f);
            hdrIco.anchorMax = new Vector2(0f, 0.5f);
            hdrIco.sizeDelta = new Vector2(44f, 44f);
            hdrIco.anchoredPosition = new Vector2(44f, 2f);

            TMP_Text hdrTitle = CreateTmp("Title", titlePill, "2P WI-FI & HOTSPOT PARTY", 23f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Left);
            if (theme.DisplayCleanPlumMaterial != null) hdrTitle.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
            hdrTitle.rectTransform.anchorMin = new Vector2(0f, 0.48f);
            hdrTitle.rectTransform.anchorMax = new Vector2(1f, 0.87f);
            hdrTitle.rectTransform.offsetMin = new Vector2(82f, 0f);
            hdrTitle.rectTransform.offsetMax = new Vector2(-22f, 0f);
            hdrTitle.textWrappingMode = TextWrappingModes.NoWrap;

            TMP_Text hdrSub = CreateTmp("Subtitle", titlePill, "Zero-cloud local tabletop play with room codes", 17f, theme.BodyFont, theme.MutedSubtext, TextAlignmentOptions.Left);
            hdrSub.rectTransform.anchorMin = new Vector2(0f, 0.16f);
            hdrSub.rectTransform.anchorMax = new Vector2(1f, 0.48f);
            hdrSub.rectTransform.offsetMin = new Vector2(82f, 0f);
            hdrSub.rectTransform.offsetMax = new Vector2(-22f, 0f);
            hdrSub.textWrappingMode = TextWrappingModes.NoWrap;

            GameObject backGo = InstantiateToyButton("BackToBattleButton", topRt, ToyButtonVariant.Cream, theme.IconBack, "Battle", theme, new Vector2(186f, 82f));
            RectTransform bkRt = backGo.GetComponent<RectTransform>();
            bkRt.anchorMin = new Vector2(1f, 0.5f);
            bkRt.anchorMax = new Vector2(1f, 0.5f);
            bkRt.pivot = new Vector2(1f, 0.5f);
            bkRt.anchoredPosition = Vector2.zero;
            backGo.GetComponent<ToyButton>().Label.fontSize = 22f;

            // Direct children under rootRt (preserving MultiplayerPlayModeTests transform.Find("PartyPanel/...") hierarchy!)
            // RIGHT PANEL BACKDROP FIRST (rendered beneath PartyPanel's right-column interactive controls)
            RectTransform rightBgRt = InstantiatePrefabRect("Assets/UI/Components/ToyPanel.prefab", rootRt, "NearbyRoomsPanel");
            rightBgRt.anchorMin = new Vector2(0.5f, 0.5f);
            rightBgRt.anchorMax = new Vector2(0.5f, 0.5f);
            rightBgRt.pivot = new Vector2(0.5f, 0.5f);
            rightBgRt.anchoredPosition = new Vector2(439f, -8f);
            rightBgRt.sizeDelta = new Vector2(842f, 580f);
            ToyPanel rightTp = rightBgRt.GetComponent<ToyPanel>();
            rightTp.ConfigureRibbon(true, true, "NEARBY WI-FI ROOMS");
            rightTp.ConfigureCloseButton(false);
            rightTp.ContentRoot.gameObject.SetActive(false);
            Transform rightRibbonTf = rightBgRt.Find("ToyRibbonHeader");
            if (rightRibbonTf != null)
            {
                rightRibbonTf.GetComponent<RectTransform>().sizeDelta = new Vector2(560f, 74f);
            }

            // LEFT PANEL SECOND: Named "PartyPanel" directly under rootRt
            RectTransform leftPanelRt = InstantiatePrefabRect("Assets/UI/Components/ToyPanel.prefab", rootRt, "PartyPanel");
            leftPanelRt.anchorMin = new Vector2(0.5f, 0.5f);
            leftPanelRt.anchorMax = new Vector2(0.5f, 0.5f);
            leftPanelRt.pivot = new Vector2(0.5f, 0.5f);
            leftPanelRt.anchoredPosition = new Vector2(-439f, -8f);
            leftPanelRt.sizeDelta = new Vector2(842f, 580f);
            ToyPanel leftTp = leftPanelRt.GetComponent<ToyPanel>();
            leftTp.ConfigureRibbon(true, false, "HOST A DUEL");
            leftTp.ConfigureCloseButton(false);
            leftTp.ContentRoot.gameObject.SetActive(false);
            Transform leftRibbonTf = leftPanelRt.Find("ToyRibbonHeader");
            if (leftRibbonTf != null)
            {
                leftRibbonTf.GetComponent<RectTransform>().sizeDelta = new Vector2(450f, 74f);
            }

            // --- Left Panel Controls (Direct children of PartyPanel) ---
            RectTransform arenaTrack = CreateSlicedImage("PartyArenaToggleButton", leftPanelRt, theme.SlotInset, Color.white);
            arenaTrack.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
            arenaTrack.anchorMin = new Vector2(0.5f, 1f);
            arenaTrack.anchorMax = new Vector2(0.5f, 1f);
            arenaTrack.pivot = new Vector2(0.5f, 1f);
            arenaTrack.anchoredPosition = new Vector2(0f, -52f);
            arenaTrack.sizeDelta = new Vector2(440f, 56f);
            Button arenaBtn = arenaTrack.gameObject.AddComponent<Button>();
            arenaBtn.targetGraphic = arenaTrack.GetComponent<Image>();
            arenaTrack.gameObject.AddComponent<ToyButtonJuice>();

            RectTransform flatPill = CreateSlicedImage("FlatPill", arenaTrack, theme.BtnBlue, Color.white);
            flatPill.GetComponent<Image>().pixelsPerUnitMultiplier = 1.65f;
            flatPill.anchorMin = new Vector2(0f, 0f);
            flatPill.anchorMax = new Vector2(0.5f, 1f);
            flatPill.offsetMin = new Vector2(4f, 4f);
            flatPill.offsetMax = new Vector2(-2f, -4f);
            RectTransform flatChk = CreateImage("Check", flatPill, theme.IconCheckmark);
            flatChk.anchorMin = new Vector2(0f, 0.5f);
            flatChk.anchorMax = new Vector2(0f, 0.5f);
            flatChk.sizeDelta = new Vector2(20f, 20f);
            flatChk.anchoredPosition = new Vector2(36f, 2f);
            TMP_Text flatLbl = CreateTmp("Label", flatPill, "Flat 3D", 17f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayOutlinedMaterial != null) flatLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(flatLbl.rectTransform);
            flatLbl.rectTransform.offsetMin = new Vector2(36f, 0f);
            flatLbl.rectTransform.offsetMax = new Vector2(-8f, 0f);
            flatLbl.margin = new Vector4(0f, 2f, 0f, 0f);
            flatLbl.textWrappingMode = TextWrappingModes.NoWrap;
            flatLbl.enableAutoSizing = true;
            flatLbl.fontSizeMin = 12f;
            flatLbl.fontSizeMax = 17f;

            RectTransform arPill = CreateSlicedImage("ArPill", arenaTrack, theme.SlotInset, new Color(1f, 1f, 1f, 0.01f));
            arPill.GetComponent<Image>().pixelsPerUnitMultiplier = 1.65f;
            arPill.anchorMin = new Vector2(0.5f, 0f);
            arPill.anchorMax = new Vector2(1f, 1f);
            arPill.offsetMin = new Vector2(2f, 4f);
            arPill.offsetMax = new Vector2(-4f, -4f);
            TMP_Text arLbl = CreateTmp("Label", arPill, "AR Table", 17f, theme.DisplayFont, theme.MutedSubtext, TextAlignmentOptions.Center);
            if (theme.DisplayCleanPlumMaterial != null) arLbl.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
            StretchFull(arLbl.rectTransform);
            arLbl.rectTransform.offsetMin = new Vector2(6f, 0f);
            arLbl.rectTransform.offsetMax = new Vector2(-6f, 0f);
            arLbl.margin = new Vector4(0f, 2f, 0f, 0f);
            arLbl.textWrappingMode = TextWrappingModes.NoWrap;
            arLbl.enableAutoSizing = true;
            arLbl.fontSizeMin = 12f;
            arLbl.fontSizeMax = 17f;

            // Perforated Dashed Room Code Ticket (Image.Type.Simple at crisp 736x168 native resolution so dashes stay uniform!)
            RectTransform ticketRt = CreateSlicedImage("RoomCodeBanner", leftPanelRt, theme.TicketDashed, Color.white);
            ticketRt.GetComponent<Image>().type = Image.Type.Simple;
            ticketRt.GetComponent<Image>().preserveAspect = false;
            ticketRt.anchorMin = new Vector2(0.5f, 1f);
            ticketRt.anchorMax = new Vector2(0.5f, 1f);
            ticketRt.pivot = new Vector2(0.5f, 1f);
            ticketRt.anchoredPosition = new Vector2(0f, -122f);
            ticketRt.sizeDelta = new Vector2(766f, 168f);

            TMP_Text shareLbl = CreateTmp("ShareHeader", ticketRt, "SHARE ROOM CODE", 18f, theme.BodyFont, theme.MutedSubtext, TextAlignmentOptions.Center);
            shareLbl.rectTransform.anchorMin = new Vector2(0.03f, 0.62f);
            shareLbl.rectTransform.anchorMax = new Vector2(0.75f, 0.88f);
            shareLbl.rectTransform.offsetMin = Vector2.zero;
            shareLbl.rectTransform.offsetMax = Vector2.zero;

            TMP_Text codeLbl = CreateTmp("PartyRoomCodeLabel", ticketRt, "K7M-4QP", 46f, theme.DisplayFont, theme.ActionBlue, TextAlignmentOptions.Center);
            if (theme.DisplayCleanPlumMaterial != null) codeLbl.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
            codeLbl.rectTransform.anchorMin = new Vector2(0.03f, 0.14f);
            codeLbl.rectTransform.anchorMax = new Vector2(0.75f, 0.64f);
            codeLbl.rectTransform.offsetMin = new Vector2(12f, 0f);
            codeLbl.rectTransform.offsetMax = new Vector2(-8f, 0f);
            codeLbl.textWrappingMode = TextWrappingModes.NoWrap;

            // Vertical icon-over-label Copy button matching ticket mockup
            var copyGo = new GameObject("CopyCodeButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(ToyButtonJuice), typeof(ToyButton));
            copyGo.transform.SetParent(ticketRt, false);
            RectTransform copyRt = copyGo.GetComponent<RectTransform>();
            copyRt.anchorMin = new Vector2(1f, 0.5f);
            copyRt.anchorMax = new Vector2(1f, 0.5f);
            copyRt.pivot = new Vector2(1f, 0.5f);
            copyRt.anchoredPosition = new Vector2(-24f, 0f);
            copyRt.sizeDelta = new Vector2(114f, 120f);
            Image copyBg = copyGo.GetComponent<Image>();
            Button copyBtn = copyGo.GetComponent<Button>();
            copyBtn.targetGraphic = copyBg;
            copyBtn.transition = Selectable.Transition.None;
            RectTransform copyIcoRt = CreateImage("Icon", copyRt, theme.IconCopy);
            copyIcoRt.anchorMin = new Vector2(0.5f, 0.67f);
            copyIcoRt.anchorMax = new Vector2(0.5f, 0.67f);
            copyIcoRt.sizeDelta = new Vector2(40f, 40f);
            TMP_Text copyTxt = CreateTmp("Label", copyRt, "Copy", 18f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            copyTxt.rectTransform.anchorMin = new Vector2(0f, 0.20f);
            copyTxt.rectTransform.anchorMax = new Vector2(1f, 0.46f);
            copyTxt.rectTransform.offsetMin = new Vector2(6f, 0f);
            copyTxt.rectTransform.offsetMax = new Vector2(-6f, 0f);
            copyTxt.textWrappingMode = TextWrappingModes.NoWrap;
            ToyButton copyTb = copyGo.GetComponent<ToyButton>();
            copyTb.BindReferences(copyBtn, copyBg, copyIcoRt.GetComponent<Image>(), copyTxt, copyGo.GetComponent<ToyButtonJuice>(), theme);
            copyTb.SetVariant(ToyButtonVariant.Gold, theme);
            copyTb.SetContent(theme.IconCopy, "Copy");

            // Player Slots Row
            RectTransform playersRow = CreateRect("PlayersRow", leftPanelRt);
            playersRow.anchorMin = new Vector2(0.5f, 1f);
            playersRow.anchorMax = new Vector2(0.5f, 1f);
            playersRow.pivot = new Vector2(0.5f, 1f);
            playersRow.anchoredPosition = new Vector2(0f, -304f);
            playersRow.sizeDelta = new Vector2(766f, 92f);

            Sprite[] cardSprites = LoadCardSprites();
            CreatePlayerSlot(playersRow, new Vector2(0f, 0f), new Vector2(0.49f, 1f), theme, theme.ReadyGreen, string.Empty, cardSprites[0], "P1", "You · Ready", out Image p1Dot, out _, out TMP_Text p1Sub);
            CreatePlayerSlot(playersRow, new Vector2(0.51f, 0f), new Vector2(1f, 1f), theme, theme.GoldCta, "!", null, "P2", "Waiting...", out Image p2Dot, out TMP_Text p2Mark, out TMP_Text p2Sub);

            TMP_Text statusLbl = CreateTmp("StatusLabel", leftPanelRt, "Ready to host on Wi-Fi or join nearby table.", 17f, theme.BodyFont, theme.MutedSubtext, TextAlignmentOptions.Center);
            statusLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            statusLbl.rectTransform.anchorMax = new Vector2(1f, 0f);
            statusLbl.rectTransform.offsetMin = new Vector2(38f, 114f);
            statusLbl.rectTransform.offsetMax = new Vector2(-38f, 148f);
            statusLbl.textWrappingMode = TextWrappingModes.NoWrap;

            // Bottom Action Row inside Left Panel (equal widths, taller 68px height, generous bottom padding)
            GameObject hostGo = InstantiateToyButton("PartyHostButton", leftPanelRt, ToyButtonVariant.Blue, theme.IconSettings, "SIMULATE / HOST", theme, new Vector2(372f, 68f));
            RectTransform hostRt = hostGo.GetComponent<RectTransform>();
            hostRt.anchorMin = new Vector2(0f, 0f);
            hostRt.anchorMax = new Vector2(0f, 0f);
            hostRt.pivot = new Vector2(0f, 0f);
            hostRt.anchoredPosition = new Vector2(38f, 24f);
            hostGo.GetComponent<ToyButton>().Label.fontSize = 20f;

            GameObject leaveGo = InstantiateToyButton("PartyLeaveButton", leftPanelRt, ToyButtonVariant.Cream, theme.IconBack, "LEAVE ROOM", theme, new Vector2(372f, 68f));
            RectTransform leaveRt = leaveGo.GetComponent<RectTransform>();
            leaveRt.anchorMin = new Vector2(0f, 0f);
            leaveRt.anchorMax = new Vector2(0f, 0f);
            leaveRt.pivot = new Vector2(0f, 0f);
            leaveRt.anchoredPosition = new Vector2(38f, 24f);
            leaveGo.GetComponent<ToyButton>().Label.fontSize = 20f;
            leaveGo.SetActive(false);

            GameObject startGo = InstantiateToyButton("PartyStartDuelButton", leftPanelRt, ToyButtonVariant.Green, theme.IconDamage, "START DUEL", theme, new Vector2(372f, 68f));
            RectTransform startRt = startGo.GetComponent<RectTransform>();
            startRt.anchorMin = new Vector2(1f, 0f);
            startRt.anchorMax = new Vector2(1f, 0f);
            startRt.pivot = new Vector2(1f, 0f);
            startRt.anchoredPosition = new Vector2(-38f, 24f);
            startGo.GetComponent<ToyButton>().Label.fontSize = 21f;

            // --- Right Panel Interactive Controls (Direct children of PartyPanel offset +878px onto NearbyRoomsPanel!) ---
            const float rightOffsetX = 878f;

            // PartyRoomsSection (contains PartyRefreshButton & AvailableRoomsPanel/RoomRow_0..2)
            RectTransform roomsSec = CreateSlicedImage("PartyRoomsSection", leftPanelRt, theme.SlotInset, Color.white);
            roomsSec.GetComponent<Image>().pixelsPerUnitMultiplier = 1.6f;
            roomsSec.anchorMin = new Vector2(0f, 1f);
            roomsSec.anchorMax = new Vector2(0f, 1f);
            roomsSec.pivot = new Vector2(0f, 1f);
            roomsSec.anchoredPosition = new Vector2(rightOffsetX + 38f, -122f);
            roomsSec.sizeDelta = new Vector2(766f, 344f);

            Sprite refreshIcon = theme.IconRefresh != null ? theme.IconRefresh : theme.IconRotateCamera;
            GameObject refGo = InstantiateToyButton("PartyRefreshButton", roomsSec, ToyButtonVariant.Cream, refreshIcon, "Refresh", theme, new Vector2(164f, 54f));
            RectTransform refRt = refGo.GetComponent<RectTransform>();
            refRt.anchorMin = new Vector2(1f, 1f);
            refRt.anchorMax = new Vector2(1f, 1f);
            refRt.pivot = new Vector2(1f, 0f);
            refRt.anchoredPosition = new Vector2(0f, 12f);
            refGo.GetComponent<ToyButton>().Label.fontSize = 17f;

            TMP_Text emptyLbl = CreateTmp("EmptyLabel", roomsSec, "Scanning Wi-Fi / Hotspot for nearby tables...", 21f, theme.BodyFont, theme.MutedSubtext, TextAlignmentOptions.Center);
            StretchFull(emptyLbl.rectTransform);

            RectTransform availPanel = CreateRect("AvailableRoomsPanel", roomsSec);
            StretchFull(availPanel);
            availPanel.offsetMin = new Vector2(18f, 16f);
            availPanel.offsetMax = new Vector2(-18f, -16f);

            var roomBtns = new Button[3];
            var roomTitles = new TMP_Text[3];
            var roomSubs = new TMP_Text[3];
            var roomCompats = new TMP_Text[3];
            for (int i = 0; i < 3; i++)
            {
                RectTransform rowRt = CreateSlicedImage($"RoomRow_{i}", availPanel, theme.PanelCream, Color.white);
                rowRt.GetComponent<Image>().pixelsPerUnitMultiplier = 1.8f;
                rowRt.anchorMin = new Vector2(0.5f, 1f);
                rowRt.anchorMax = new Vector2(0.5f, 1f);
                rowRt.pivot = new Vector2(0.5f, 1f);
                rowRt.sizeDelta = new Vector2(730f, 98f);
                rowRt.anchoredPosition = new Vector2(0f, -i * 106f);

                Button rBtn = rowRt.gameObject.AddComponent<Button>();
                rBtn.targetGraphic = rowRt.GetComponent<Image>();
                rowRt.gameObject.AddComponent<ToyButtonJuice>();
                roomBtns[i] = rBtn;

                RectTransform devIco = CreateImage("DeviceIcon", rowRt, theme.IconDevice);
                devIco.anchorMin = new Vector2(0f, 0.5f);
                devIco.anchorMax = new Vector2(0f, 0.5f);
                devIco.sizeDelta = new Vector2(48f, 48f);
                devIco.anchoredPosition = new Vector2(44f, 0f);

                TMP_Text rTitle = CreateTmp("RoomTitle", rowRt, "Harshal's Pixel 8", 21f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Left);
                if (theme.DisplayCleanPlumMaterial != null) rTitle.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
                rTitle.rectTransform.anchorMin = new Vector2(0f, 0.46f);
                rTitle.rectTransform.anchorMax = new Vector2(1f, 0.90f);
                rTitle.rectTransform.offsetMin = new Vector2(86f, 0f);
                rTitle.rectTransform.offsetMax = new Vector2(-162f, 0f);
                rTitle.textWrappingMode = TextWrappingModes.NoWrap;
                roomTitles[i] = rTitle;

                TMP_Text rSub = CreateTmp("RoomSubtitle", rowRt, "AR Tabletop · 1/2", 18f, theme.BodyFont, theme.MutedSubtext, TextAlignmentOptions.Left);
                rSub.rectTransform.anchorMin = new Vector2(0f, 0.14f);
                rSub.rectTransform.anchorMax = new Vector2(1f, 0.48f);
                rSub.rectTransform.offsetMin = new Vector2(86f, 0f);
                rSub.rectTransform.offsetMax = new Vector2(-162f, 0f);
                rSub.textWrappingMode = TextWrappingModes.NoWrap;
                roomSubs[i] = rSub;

                RectTransform joinTag = CreateSlicedImage("JoinTag", rowRt, theme.BtnBlue, Color.white);
                joinTag.GetComponent<Image>().pixelsPerUnitMultiplier = 1.65f;
                joinTag.anchorMin = new Vector2(1f, 0.5f);
                joinTag.anchorMax = new Vector2(1f, 0.5f);
                joinTag.pivot = new Vector2(1f, 0.5f);
                joinTag.anchoredPosition = new Vector2(-20f, 0f);
                joinTag.sizeDelta = new Vector2(118f, 54f);
                TMP_Text jLbl = CreateTmp("Text", joinTag, "JOIN", 18f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
                jLbl.verticalAlignment = VerticalAlignmentOptions.Middle;
                if (theme.DisplayOutlinedMaterial != null) jLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
                StretchFull(jLbl.rectTransform);
                jLbl.rectTransform.offsetMin = new Vector2(4f, 6f);
                jLbl.rectTransform.offsetMax = new Vector2(-4f, -2f);
                jLbl.textWrappingMode = TextWrappingModes.NoWrap;

                // Direct child "RoomInfoLabel" for MultiplayerPlayModeTests compatibility (zero overdraw cull)
                TMP_Text compatLbl = CreateTmp("RoomInfoLabel", rowRt, string.Empty, 14f, theme.BodyFont, new Color(1f, 1f, 1f, 0f), TextAlignmentOptions.Left);
                compatLbl.GetComponent<CanvasRenderer>().cullTransparentMesh = true;
                roomCompats[i] = compatLbl;

                rowRt.gameObject.SetActive(i < 2);
            }

            // Bottom Join Code Input + JOIN Gold Button (matched exact 56px height)
            RectTransform inputBg = CreateSlicedImage("PartyJoinInput", leftPanelRt, theme.PanelCream, Color.white);
            inputBg.GetComponent<Image>().pixelsPerUnitMultiplier = 1.9f;
            inputBg.anchorMin = new Vector2(0f, 0f);
            inputBg.anchorMax = new Vector2(0f, 0f);
            inputBg.pivot = new Vector2(0f, 0f);
            inputBg.anchoredPosition = new Vector2(rightOffsetX + 38f, 24f);
            inputBg.sizeDelta = new Vector2(582f, 64f);

            RectTransform inputIco = CreateImage("InputIcon", inputBg, theme.IconWrench);
            inputIco.anchorMin = new Vector2(0f, 0.5f);
            inputIco.anchorMax = new Vector2(0f, 0.5f);
            inputIco.sizeDelta = new Vector2(22f, 22f);
            inputIco.anchoredPosition = new Vector2(26f, 0f);
            inputIco.GetComponent<Image>().color = new Color(0.55f, 0.49f, 0.62f, 0.78f);

            TMP_Text ph = CreateTmp("Placeholder", inputBg, "Enter Room Code or IP...", 20f, theme.BodyFont, theme.MutedSubtext, TextAlignmentOptions.Left);
            StretchFull(ph.rectTransform);
            ph.rectTransform.offsetMin = new Vector2(48f, 0f);
            ph.rectTransform.offsetMax = new Vector2(-16f, 0f);
            TMP_Text txtComp = CreateTmp("Text", inputBg, string.Empty, 20f, theme.BodyFont, theme.PlumInk, TextAlignmentOptions.Left);
            StretchFull(txtComp.rectTransform);
            txtComp.rectTransform.offsetMin = new Vector2(48f, 0f);
            txtComp.rectTransform.offsetMax = new Vector2(-16f, 0f);
            TMP_InputField joinInput = inputBg.gameObject.AddComponent<TMP_InputField>();
            joinInput.textViewport = inputBg;
            joinInput.textComponent = txtComp;
            joinInput.placeholder = ph;

            GameObject joinGo = InstantiateToyButton("PartyJoinButton", leftPanelRt, ToyButtonVariant.Gold, null, "JOIN", theme, new Vector2(168f, 64f));
            RectTransform joinRt = joinGo.GetComponent<RectTransform>();
            joinRt.anchorMin = new Vector2(0f, 0f);
            joinRt.anchorMax = new Vector2(0f, 0f);
            joinRt.pivot = new Vector2(0f, 0f);
            joinRt.anchoredPosition = new Vector2(rightOffsetX + 636f, 24f);
            joinGo.GetComponent<ToyButton>().Label.fontSize = 21f;

            // BottomNavDock (2P Wi-Fi tab active = 2)
            RectTransform dockRt = InstantiatePrefabRect("Assets/UI/Components/BottomNavDock.prefab", safeRt, "BottomNavDock");
            dockRt.anchorMin = new Vector2(0.5f, 0f);
            dockRt.anchorMax = new Vector2(0.5f, 0f);
            dockRt.pivot = new Vector2(0.5f, 0f);
            dockRt.anchoredPosition = new Vector2(0f, 10f);
            dockRt.sizeDelta = new Vector2(820f, 108f);
            BottomNavDock dock = dockRt.GetComponent<BottomNavDock>();
            dock.SetActiveTab(2, notify: false);

            var screen = root.GetComponent<ChibiWifiPartyScreen>();
            screen.BindReferences(
                backGo.GetComponent<Button>(),
                dock,
                arenaBtn,
                flatPill.GetComponent<Image>(),
                flatLbl,
                flatChk.gameObject,
                arPill.GetComponent<Image>(),
                arLbl,
                codeLbl,
                copyTb.Button,
                copyTb.Label,
                statusLbl,
                p1Dot,
                p1Sub,
                p2Dot,
                p2Mark,
                p2Sub,
                hostGo.GetComponent<Button>(),
                startGo.GetComponent<Button>(),
                leaveGo.GetComponent<Button>(),
                refGo.GetComponent<Button>(),
                roomsSec.gameObject,
                emptyLbl,
                roomBtns,
                roomTitles,
                roomSubs,
                roomCompats,
                joinInput,
                joinGo.GetComponent<Button>(),
                theme);
            screen.PopulateEditorPreview();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, WifiScreenPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        // =================================================================
        // VISUAL TUNING & HELPERS
        // =================================================================
        static void TuneCardWidgetProportions(RectTransform cRt, bool compact = false)
        {
            Transform vr = cRt.Find("VisualRoot");
            if (vr == null) return;

            Transform elx = vr.Find("ElixirBadge");
            if (elx != null)
            {
                RectTransform er = elx.GetComponent<RectTransform>();
                er.sizeDelta = compact ? new Vector2(36f, 40f) : new Vector2(40f, 44f);
                er.anchoredPosition = compact ? new Vector2(5f, -5f) : new Vector2(6f, -6f);
                Transform cLbl = elx.Find("Cost");
                if (cLbl != null)
                {
                    RectTransform cr = cLbl.GetComponent<RectTransform>();
                    StretchFull(cr);
                    cr.offsetMin = new Vector2(0f, -2f);
                    cr.offsetMax = new Vector2(0f, compact ? -14f : -16f);
                    TMP_Text tmp = cLbl.GetComponent<TMP_Text>();
                    tmp.fontSize = compact ? 13f : 16f;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.outlineWidth = 0.22f;
                    tmp.outlineColor = new Color32(0x2A, 0x1E, 0x3D, 0xFF);
                }
            }

            Transform chk = vr.Find("CheckBadge");
            if (chk != null)
            {
                RectTransform ck = chk.GetComponent<RectTransform>();
                ck.sizeDelta = compact ? new Vector2(28f, 28f) : new Vector2(32f, 32f);
                ck.anchoredPosition = compact ? new Vector2(-5f, -5f) : new Vector2(-6f, -6f);
            }

            Transform cName = vr.Find("CardName");
            if (cName != null)
            {
                RectTransform cRtName = cName.GetComponent<RectTransform>();
                cRtName.anchorMin = new Vector2(0f, 0.055f);
                cRtName.anchorMax = new Vector2(1f, 0.235f);
                cRtName.offsetMin = new Vector2(8f, 4f);
                cRtName.offsetMax = new Vector2(-8f, -1f);
                TMP_Text nTmp = cName.GetComponent<TMP_Text>();
                nTmp.fontSize = compact ? 16f : 19f;
                nTmp.textWrappingMode = TextWrappingModes.NoWrap;
            }
        }

        static void CreateInspectorStatBox(
            Transform parent, ARRoyaleThemeConfig theme, Sprite icon, string title, string value,
            out Image iconImg, out TMP_Text titleLbl, out TMP_Text valueLbl)
        {
            RectTransform box = CreateSlicedImage($"Stat_{title}", parent, theme.SlotInset, Color.white);
            box.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
            RectTransform ico = CreateImage("Icon", box, icon);
            ico.anchorMin = new Vector2(0f, 0.5f);
            ico.anchorMax = new Vector2(0f, 0.5f);
            ico.sizeDelta = new Vector2(28f, 28f);
            ico.anchoredPosition = new Vector2(28f, 0f);
            iconImg = ico.GetComponent<Image>();

            titleLbl = CreateTmp("Title", box, title, 13f, theme.BodyFont, theme.MutedSubtext, TextAlignmentOptions.Left);
            titleLbl.rectTransform.anchorMin = new Vector2(0f, 0.54f);
            titleLbl.rectTransform.anchorMax = new Vector2(1f, 0.88f);
            titleLbl.rectTransform.offsetMin = new Vector2(50f, 0f);
            titleLbl.rectTransform.offsetMax = new Vector2(-10f, 0f);
            titleLbl.textWrappingMode = TextWrappingModes.NoWrap;

            valueLbl = CreateTmp("Value", box, value, 21f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Left);
            valueLbl.rectTransform.anchorMin = new Vector2(0f, 0.14f);
            valueLbl.rectTransform.anchorMax = new Vector2(1f, 0.54f);
            valueLbl.rectTransform.offsetMin = new Vector2(50f, 0f);
            valueLbl.rectTransform.offsetMax = new Vector2(-10f, 0f);
            valueLbl.textWrappingMode = TextWrappingModes.NoWrap;
        }

        static void CreatePlayerSlot(
            Transform parent, Vector2 aMin, Vector2 aMax,
            ARRoyaleThemeConfig theme, Color dotColor, string mark, Sprite avatar, string title, string sub,
            out Image dotImg, out TMP_Text markLbl, out TMP_Text subLbl)
        {
            RectTransform slot = CreateSlicedImage($"PlayerSlot_{title}", parent, theme.SlotInset, Color.white);
            slot.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
            slot.anchorMin = aMin;
            slot.anchorMax = aMax;
            slot.offsetMin = Vector2.zero;
            slot.offsetMax = Vector2.zero;

            Sprite dotSprite = theme.PillBadge != null ? theme.PillBadge : theme.PillTrack;
            RectTransform dot = CreateSlicedImage("Dot", slot, dotSprite, dotColor);
            dot.anchorMin = new Vector2(0f, 0.5f);
            dot.anchorMax = new Vector2(0f, 0.5f);
            dot.sizeDelta = new Vector2(22f, 22f);
            dot.anchoredPosition = new Vector2(26f, 0f);
            dotImg = dot.GetComponent<Image>();
            markLbl = CreateTmp("Mark", dot, mark, 14f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayOutlinedMaterial != null) markLbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(markLbl.rectTransform);

            if (avatar != null)
            {
                RectTransform avaBg = CreateSlicedImage("AvatarFrame", slot, theme.SlotInset, new Color32(0xEB, 0xDF, 0xC6, 0xFF));
                avaBg.GetComponent<Image>().pixelsPerUnitMultiplier = 1.8f;
                avaBg.anchorMin = new Vector2(0f, 0.5f);
                avaBg.anchorMax = new Vector2(0f, 0.5f);
                avaBg.sizeDelta = new Vector2(56f, 56f);
                avaBg.anchoredPosition = new Vector2(76f, 0f);
                RectTransform avImg = CreateImage("Art", avaBg, avatar);
                StretchFull(avImg);
                avImg.offsetMin = new Vector2(5f, 5f);
                avImg.offsetMax = new Vector2(-5f, -5f);
            }
            else
            {
                // Clean transparent ? glyph with soft neutral backdrop ring — zero ugly cream box-in-box
                RectTransform avaBg = CreateSlicedImage("AvatarFrame", slot, theme.SlotInset, new Color32(0xE4, 0xD5, 0xB8, 0xFF));
                avaBg.GetComponent<Image>().pixelsPerUnitMultiplier = 1.8f;
                avaBg.anchorMin = new Vector2(0f, 0.5f);
                avaBg.anchorMax = new Vector2(0f, 0.5f);
                avaBg.sizeDelta = new Vector2(56f, 56f);
                avaBg.anchoredPosition = new Vector2(76f, 0f);
                RectTransform qImg = CreateImage("UnknownGlyph", avaBg, theme.IconHelp);
                StretchFull(qImg);
                qImg.offsetMin = new Vector2(10f, 10f);
                qImg.offsetMax = new Vector2(-10f, -10f);
                qImg.GetComponent<Image>().color = new Color(0.95f, 0.92f, 0.88f, 0.92f);
            }

            TMP_Text pTitle = CreateTmp("Title", slot, title, 23f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Left);
            pTitle.rectTransform.anchorMin = new Vector2(0f, 0.50f);
            pTitle.rectTransform.anchorMax = new Vector2(1f, 0.86f);
            pTitle.rectTransform.offsetMin = new Vector2(118f, 0f);
            pTitle.rectTransform.offsetMax = new Vector2(-14f, 0f);
            pTitle.textWrappingMode = TextWrappingModes.NoWrap;

            subLbl = CreateTmp("Sub", slot, sub, 17f, theme.BodyFont, theme.MutedSubtext, TextAlignmentOptions.Left);
            subLbl.rectTransform.anchorMin = new Vector2(0f, 0.18f);
            subLbl.rectTransform.anchorMax = new Vector2(1f, 0.50f);
            subLbl.rectTransform.offsetMin = new Vector2(118f, 0f);
            subLbl.rectTransform.offsetMax = new Vector2(-14f, 0f);
            subLbl.textWrappingMode = TextWrappingModes.NoWrap;
        }

        static void CreateKingdomBackdrop(RectTransform root, ARRoyaleThemeConfig theme)
        {
            if (theme.BackgroundKingdom == null) return;
            var bgGo = new GameObject("KingdomBackdrop", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
            bgGo.transform.SetParent(root, false);
            StretchFull(bgGo.GetComponent<RectTransform>());
            Image bgImg = bgGo.GetComponent<Image>();
            bgImg.sprite = theme.BackgroundKingdom;
            bgImg.raycastTarget = false;
            AspectRatioFitter arf = bgGo.GetComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            arf.aspectRatio = 16f / 9f;
        }

        static void CaptureScreenPrefabAt(string prefabPath, int width, int height, string pngPath)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("PreviewCamera", typeof(Camera), typeof(UniversalAdditionalCameraData));
            camGo.tag = "MainCamera";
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

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvasGo.transform);
            StretchFull(inst.GetComponent<RectTransform>());

            var deckScr = inst.GetComponent<ChibiDeckBuilderScreen>();
            if (deckScr != null) deckScr.PopulateEditorPreview();
            var wifiScr = inst.GetComponent<ChibiWifiPartyScreen>();
            if (wifiScr != null) wifiScr.PopulateEditorPreview();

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
            UnityEngine.Object.DestroyImmediate(tex);
            RenderTexture.active = prev;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        static Sprite[] LoadCardSprites()
        {
            var sprites = new Sprite[12];
            for (int i = 0; i < 12; i++)
            {
                sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiArtDir}/CardIcon_{i}.png");
            }
            return sprites;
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

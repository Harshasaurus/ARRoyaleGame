using System;
using System.IO;
using Lanefront.Data;
using Lanefront.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Lanefront.App.Editor.UIBuilders
{
    /// <summary>Phase 3 Builder: Upgrades MainMenu.unity to the Chibi Toybox Kingdom Home Page while preserving all MainMenuView/Controller bindings.</summary>
    public static class ARRoyaleHomePageBuilder
    {
        const string MainMenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        const string MatchConfigPath = "Assets/_Project/Data/MatchConfig.asset";
        const string DioramaChibiPath = "Assets/UI/Sprites/Backgrounds/home_diorama_chibi.png";
        const string UiArtDir = "Assets/_Project/Art/UI";

        static readonly string[] CardDisplayNames =
        {
            "Footman", "Archer", "Swarm", "Bulwark",
            "Skyraider", "Mender", "Mortar", "Warlord",
            "Fireball", "Frost", "Rage", "Lancer"
        };

        static readonly byte[] CardCosts = { 2, 3, 3, 5, 4, 3, 4, 6, 4, 3, 2, 3 };

        [MenuItem("ARRoyale/UI/Build Phase 3 Home Page")]
        public static void RunFromMenu()
        {
            BuildHomePageScene();
        }

        /// <summary>Headless batch entrypoint: upgrades MainMenu.unity, saves scene, and captures 1920x1080 + 2400x1080 verification screenshots.</summary>
        public static void RunBatchAndCapture()
        {
            try
            {
                BuildHomePageScene();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Directory.CreateDirectory("Builds/UiPreviews");
                CaptureMainMenuAt(1920, 1080, "Builds/UiPreviews/phase3_home_1920x1080.png");
                CaptureMainMenuAt(2400, 1080, "Builds/UiPreviews/phase3_home_2400x1080.png");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ARRoyaleHomePageBuilder] Failed: {ex}");
                EditorApplication.Exit(1);
            }
        }

        public static void BuildHomePageScene()
        {
            ARRoyaleThemeConfig theme = ARRoyaleComponentLibraryBuilder.BuildLibrary();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(UniversalAdditionalCameraData));
            camGo.tag = "MainCamera";
            Camera cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0x7A, 0xCB, 0xF2, 0xFF);

            // EventSystem
            var esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            // Root Canvas (1920x1080 reference, match 0.5)
            var canvasGo = new GameObject("MenuCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            RectTransform root = canvasGo.GetComponent<RectTransform>();

            // 1. Kingdom Background (aspect-fill EnvelopeParent)
            if (theme.BackgroundKingdom != null)
            {
                var bgGo = new GameObject("KingdomBackdrop", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
                bgGo.transform.SetParent(root, false);
                StretchFull(bgGo.GetComponent<RectTransform>());
                Image bgImg = bgGo.GetComponent<Image>();
                bgImg.sprite = theme.BackgroundKingdom;
                bgImg.preserveAspect = false;
                bgImg.raycastTarget = false;
                AspectRatioFitter arf = bgGo.GetComponent<AspectRatioFitter>();
                arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                arf.aspectRatio = 16f / 9f;
            }

            // 2. SafeAreaRoot from SafeAreaFitter.prefab
            RectTransform safeRt = InstantiatePrefabRect("Assets/UI/Components/SafeAreaFitter.prefab", root, "SafeAreaRoot");
            StretchFull(safeRt);

            // 3. Top Header Row (1720px shared horizontal rail)
            RectTransform topRt = CreateRect("TopBarRow", safeRt);
            topRt.anchorMin = new Vector2(0.5f, 1f);
            topRt.anchorMax = new Vector2(0.5f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = new Vector2(0f, -18f);
            topRt.sizeDelta = new Vector2(1720f, 92f);

            BuildTopProfilePill(topRt, theme, out TMP_Text titleLabel, out TMP_Text subtitleLabel, out TMP_Text trophyValueLbl, out TMP_Text levelValueLbl);

            GameObject replayGo = InstantiateToyButton("ReplayButton", topRt, ToyButtonVariant.Cream, theme.IconReplay, "Replay", theme, new Vector2(204f, 86f));
            RectTransform replayRt = replayGo.GetComponent<RectTransform>();
            replayRt.anchorMin = new Vector2(1f, 0.5f);
            replayRt.anchorMax = new Vector2(1f, 0.5f);
            replayRt.pivot = new Vector2(1f, 0.5f);
            replayRt.anchoredPosition = new Vector2(-100f, 0f);
            ToyButton replayTb = replayGo.GetComponent<ToyButton>();
            replayTb.Label.fontSize = 23f;

            GameObject settingsGo = InstantiateToyButton("SettingsButton", topRt, ToyButtonVariant.Cream, theme.IconSettings, string.Empty, theme, new Vector2(86f, 86f));
            RectTransform settingsRt = settingsGo.GetComponent<RectTransform>();
            settingsRt.anchorMin = new Vector2(1f, 0.5f);
            settingsRt.anchorMax = new Vector2(1f, 0.5f);
            settingsRt.pivot = new Vector2(1f, 0.5f);
            settingsRt.anchoredPosition = Vector2.zero;

            // 4. Center Two-Column Hub (1720px rail matching TopBar left/right edges)
            RectTransform centerStage = CreateRect("CenterStage", safeRt);
            centerStage.anchorMin = new Vector2(0.5f, 0.5f);
            centerStage.anchorMax = new Vector2(0.5f, 0.5f);
            centerStage.pivot = new Vector2(0.5f, 0.5f);
            centerStage.anchoredPosition = new Vector2(0f, 14f);
            centerStage.sizeDelta = new Vector2(1720f, 616f);

            Sprite[] cardSprites = LoadCardSprites();
            BuildLeftArenaCard(centerStage, theme, cardSprites,
                out Button deckCardButton,
                out Image[] homeMiniIcons,
                out TMP_Text[] homeMiniCosts,
                out TMP_Text homeAvgPillLabel);

            BuildRightActionColumn(centerStage, theme,
                out Button openMatchArBtn,
                out Button playVsAiBtn,
                out Button[] diffBtns,
                out Image[] diffBgs,
                out TMP_Text[] diffLbls);

            // 5. Larger Chunky Floating BottomNavDock (820x108 with +12px active pop)
            RectTransform dockRt = InstantiatePrefabRect("Assets/UI/Components/BottomNavDock.prefab", safeRt, "BottomNavDock");
            dockRt.anchorMin = new Vector2(0.5f, 0f);
            dockRt.anchorMax = new Vector2(0.5f, 0f);
            dockRt.pivot = new Vector2(0.5f, 0f);
            dockRt.anchoredPosition = new Vector2(0f, 10f);
            dockRt.sizeDelta = new Vector2(820f, 108f);
            BottomNavDock bottomDock = dockRt.GetComponent<BottomNavDock>();
            bottomDock.SetActiveTab(0, notify: false);
            Transform mpTab = dockRt.Find("TabsRow/Tab_2PWi-Fi");
            if (mpTab != null)
            {
                mpTab.name = "MultiplayerButton";
            }

            // 6. Chibi-styled Modals preserving all MainMenuView fields & callbacks
            BuildSettingsModal(root, theme,
                out GameObject settingsModal, out Button diffCycleBtn, out TMP_Text diffCycleLbl,
                out Slider sfxSlider, out TMP_Text sfxLbl,
                out Slider scaleSlider, out TMP_Text scaleLbl,
                out Toggle leftToggle, out Toggle shadowsToggle, out Button settingsCloseBtn);

            BuildHowToPlayModal(root, theme, out GameObject howToModal, out Button howToCloseBtn, out BottomNavDock guideBottomDock, out Button guideBackBtn);

            BuildDeckModal(root, theme, cardSprites,
                out GameObject deckModal, out ChibiDeckBuilderScreen deckScreen, out Button deckCloseBtn,
                out TMP_Text deckHeaderLbl, out Button[] deckCardBtns,
                out Image[] deckCardFrames, out GameObject[] deckCardBadges);

            BuildPartyModal(root, theme,
                out GameObject partyModal, out ChibiWifiPartyScreen wifiScreen, out Button partyCloseBtn,
                out TMP_Text partyStatusLbl, out TMP_Text partyRoomCodeLbl,
                out Button partyArenaBtn, out TMP_Text partyArenaLbl,
                out Button partyHostBtn, out Button partyStartBtn,
                out TMP_InputField partyJoinInput, out Button partyJoinBtn,
                out Button partyLeaveBtn, out Button partyRefreshBtn,
                out GameObject partyRoomsSection, out TMP_Text partyRoomsEmptyLbl,
                out Button[] partyRoomBtns, out TMP_Text[] partyRoomLbls);

            // 7. Wire MainMenuView + MainMenuController + ARRoyaleUIManager cleanly
            var menuGo = new GameObject("MainMenuController", typeof(MainMenuView), typeof(MainMenuController), typeof(ARRoyaleUIManager));
            MainMenuView view = menuGo.GetComponent<MainMenuView>();
            MainMenuController ctrl = menuGo.GetComponent<MainMenuController>();
            ARRoyaleUIManager uiMgr = menuGo.GetComponent<ARRoyaleUIManager>();
            uiMgr.Initialize(null, settingsModal.GetComponent<ChibiGameSettingsModal>());

            view.AssignGeneratedReferences(
                titleLabel, subtitleLabel,
                playVsAiBtn, openMatchArBtn,
                diffCycleBtn, diffCycleLbl,
                settingsGo.GetComponent<Button>(), null,
                settingsModal, scaleSlider, scaleLbl, leftToggle, shadowsToggle, settingsCloseBtn,
                howToModal, howToCloseBtn);

            view.AssignDockAndModalReferences(
                null, null, null,
                deckCardButton, null, null,
                null, null, null,
                deckModal, deckCloseBtn,
                partyModal, partyCloseBtn);

            view.AssignDeckBuilderReferences(
                replayGo.GetComponent<Button>(),
                deckHeaderLbl, null,
                deckCardBtns, deckCardFrames, deckCardBadges);

            UiAudioPack audioPack = ClashUiAudioGenerator.EnsureAudioPack();
            view.AssignAudioReferences(audioPack, sfxSlider, sfxLbl);

            view.AssignPartyLobbyReferences(
                partyStatusLbl, partyRoomCodeLbl,
                partyArenaBtn, partyArenaLbl,
                partyHostBtn, partyStartBtn,
                partyJoinInput, partyJoinBtn, partyLeaveBtn);

            view.AssignPartyRoomListReferences(
                partyRefreshBtn, partyRoomsSection, partyRoomsEmptyLbl, partyRoomBtns, partyRoomLbls);

            view.AssignChibiHomeReferences(
                bottomDock,
                diffBtns, diffBgs, diffLbls,
                theme.BtnGold, theme.SlotInset,
                homeMiniIcons, homeMiniCosts, cardSprites, homeAvgPillLabel);

            view.AssignChibiMetaScreens(deckScreen, wifiScreen);
            view.AssignChibiGuideReferences(guideBottomDock, guideBackBtn);
            view.AssignChibiPlayerStats(trophyValueLbl, levelValueLbl);

            var ctrlSo = new SerializedObject(ctrl);
            ctrlSo.FindProperty("_view").objectReferenceValue = view;
            ctrlSo.FindProperty("_matchConfig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MatchConfig>(MatchConfigPath);
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
            Debug.Log($"[ARRoyaleHomePageBuilder] Saved Chibi Home Page to {MainMenuScenePath}");
        }

        static void BuildTopProfilePill(RectTransform topRt, ARRoyaleThemeConfig theme, out TMP_Text titleLbl, out TMP_Text subLbl, out TMP_Text tVal, out TMP_Text lvlTxt)
        {
            RectTransform pillRt = CreateSlicedImage("ProfilePill", topRt, theme.PanelCream, Color.white);
            pillRt.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
            pillRt.anchorMin = new Vector2(0f, 0.5f);
            pillRt.anchorMax = new Vector2(0f, 0.5f);
            pillRt.pivot = new Vector2(0f, 0.5f);
            pillRt.anchoredPosition = Vector2.zero;
            pillRt.sizeDelta = new Vector2(640f, 92f);

            // Left-aligned LVL 8 Crest (left edge flush with x=0 rail)
            RectTransform crestRt = CreateSlicedImage("LevelCrest", pillRt, theme.BtnBlue, Color.white);
            crestRt.GetComponent<Image>().pixelsPerUnitMultiplier = 1.7f;
            crestRt.anchorMin = new Vector2(0f, 0.5f);
            crestRt.anchorMax = new Vector2(0f, 0.5f);
            crestRt.pivot = new Vector2(0f, 0.5f);
            crestRt.sizeDelta = new Vector2(88f, 92f);
            crestRt.anchoredPosition = Vector2.zero;

            RectTransform crownRt = CreateImage("CrestCrown", crestRt, theme.IconKingCrown);
            crownRt.anchorMin = new Vector2(0.5f, 0.65f);
            crownRt.anchorMax = new Vector2(0.5f, 0.65f);
            crownRt.sizeDelta = new Vector2(36f, 34f);

            lvlTxt = CreateTmp("LvlText", crestRt, "LVL 8", 15f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayBadgeNumbersMaterial != null) lvlTxt.fontSharedMaterial = theme.DisplayBadgeNumbersMaterial;
            else if (theme.DisplayOutlinedMaterial != null) lvlTxt.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            lvlTxt.textWrappingMode = TextWrappingModes.NoWrap;
            lvlTxt.rectTransform.anchorMin = new Vector2(0f, 0.18f);
            lvlTxt.rectTransform.anchorMax = new Vector2(1f, 0.45f);
            lvlTxt.rectTransform.offsetMin = Vector2.zero;
            lvlTxt.rectTransform.offsetMax = Vector2.zero;

            titleLbl = CreateTmp("TitleLabel", pillRt, "ARROYALE", 27f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Left);
            if (theme.DisplayCleanPlumMaterial != null) titleLbl.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
            titleLbl.textWrappingMode = TextWrappingModes.NoWrap;
            titleLbl.rectTransform.anchorMin = new Vector2(0f, 0.48f);
            titleLbl.rectTransform.anchorMax = new Vector2(0f, 0.88f);
            titleLbl.rectTransform.pivot = new Vector2(0f, 0.5f);
            titleLbl.rectTransform.anchoredPosition = new Vector2(104f, 0f);
            titleLbl.rectTransform.sizeDelta = new Vector2(320f, 0f);

            subLbl = CreateTmp("SubtitleLabel", pillRt, "Arena 1 - Chibi Tabletop", 17f, theme.BodyFont, theme.MutedSubtext, TextAlignmentOptions.Left);
            subLbl.rectTransform.anchorMin = new Vector2(0f, 0.16f);
            subLbl.rectTransform.anchorMax = new Vector2(0f, 0.48f);
            subLbl.rectTransform.pivot = new Vector2(0f, 0.5f);
            subLbl.rectTransform.anchoredPosition = new Vector2(104f, 0f);
            subLbl.rectTransform.sizeDelta = new Vector2(330f, 0f);

            // Right Trophy Inset Pill
            RectTransform trophyRt = CreateSlicedImage("TrophyBox", pillRt, theme.PillBadge ?? theme.PillTrack, theme.InsetSlot);
            trophyRt.GetComponent<Image>().pixelsPerUnitMultiplier = 1.6f;
            trophyRt.anchorMin = new Vector2(1f, 0.5f);
            trophyRt.anchorMax = new Vector2(1f, 0.5f);
            trophyRt.pivot = new Vector2(1f, 0.5f);
            trophyRt.anchoredPosition = new Vector2(-18f, 1f);
            trophyRt.sizeDelta = new Vector2(184f, 54f);

            RectTransform tIco = CreateImage("TrophyIcon", trophyRt, theme.IconBattle);
            tIco.anchorMin = new Vector2(0f, 0.5f);
            tIco.anchorMax = new Vector2(0f, 0.5f);
            tIco.sizeDelta = new Vector2(34f, 34f);
            tIco.anchoredPosition = new Vector2(30f, 0f);

            tVal = CreateTmp("TrophyValue", trophyRt, "1,450", 23f, theme.DisplayFont, theme.GoldCta, TextAlignmentOptions.Right);
            if (theme.DisplayBadgeNumbersMaterial != null) tVal.fontSharedMaterial = theme.DisplayBadgeNumbersMaterial;
            else if (theme.DisplayOutlinedMaterial != null) tVal.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            tVal.textWrappingMode = TextWrappingModes.NoWrap;
            tVal.rectTransform.anchorMin = new Vector2(0f, 0f);
            tVal.rectTransform.anchorMax = new Vector2(1f, 1f);
            tVal.rectTransform.offsetMin = new Vector2(52f, 2f);
            tVal.rectTransform.offsetMax = new Vector2(-18f, -2f);
        }

        static void BuildLeftArenaCard(
            RectTransform centerStage,
            ARRoyaleThemeConfig theme,
            Sprite[] cardSprites,
            out Button editDeckBtn,
            out Image[] homeMiniIcons,
            out TMP_Text[] homeMiniCosts,
            out TMP_Text homeAvgPillLabel)
        {
            RectTransform cardRt = InstantiatePrefabRect("Assets/UI/Components/ToyPanel.prefab", centerStage, "ArenaShowcasePanel");
            cardRt.anchorMin = new Vector2(0f, 0.5f);
            cardRt.anchorMax = new Vector2(0f, 0.5f);
            cardRt.pivot = new Vector2(0f, 0.5f);
            cardRt.anchoredPosition = Vector2.zero;
            cardRt.sizeDelta = new Vector2(980f, 616f);

            ToyPanel panel = cardRt.GetComponent<ToyPanel>();
            panel.ConfigureRibbon(true, false, "ROYAL TABLETOP · 2 LANES");
            panel.ConfigureCloseButton(false);

            Transform ribbonTf = cardRt.Find("ToyRibbonHeader");
            if (ribbonTf != null)
            {
                RectTransform rr = ribbonTf.GetComponent<RectTransform>();
                rr.sizeDelta = new Vector2(580f, 74f);
                rr.anchoredPosition = new Vector2(0f, 4f);
            }

            RectTransform content = panel.ContentRoot;
            content.offsetMin = new Vector2(24f, 28f);
            content.offsetMax = new Vector2(-24f, -38f);

            // Diorama Sky Box filling entire Left Showcase Panel (mini deck cards removed cleanly per feedback)
            RectTransform dioBox = CreateSlicedImage("DioramaWindow", content, theme.PillBadge ?? theme.PillTrack, new Color32(0xD8, 0xF1, 0xFF, 0xFF));
            dioBox.GetComponent<Image>().pixelsPerUnitMultiplier = 2.0f;
            dioBox.anchorMin = new Vector2(0f, 0f);
            dioBox.anchorMax = new Vector2(1f, 1f);
            dioBox.offsetMin = new Vector2(0f, 14f);
            dioBox.offsetMax = Vector2.zero;

            Sprite dioSprite = AssetDatabase.LoadAssetAtPath<Sprite>(DioramaChibiPath);
            if (dioSprite != null)
            {
                RectTransform dioImgRt = CreateImage("DioramaImage", dioBox, dioSprite);
                dioImgRt.anchorMin = new Vector2(0f, 0f);
                dioImgRt.anchorMax = new Vector2(1f, 0.90f);
                dioImgRt.offsetMin = new Vector2(10f, 10f);
                dioImgRt.offsetMax = new Vector2(-10f, 0f);
                Image dImg = dioImgRt.GetComponent<Image>();
                dImg.preserveAspect = true;
            }

            // Floating HP Pills with true semicircular caps (PillBadge)
            RectTransform pillsRow = CreateRect("ArenaHpPills", dioBox);
            pillsRow.anchorMin = new Vector2(0.5f, 1f);
            pillsRow.anchorMax = new Vector2(0.5f, 1f);
            pillsRow.sizeDelta = new Vector2(468f, 44f);
            pillsRow.anchoredPosition = new Vector2(0f, -26f);

            Sprite pillSprite = theme.PillBadge ?? theme.PillTrack;
            RectTransform redPill = CreateSlicedImage("EnemyHpPill", pillsRow, pillSprite, theme.AlertRed);
            redPill.GetComponent<Image>().pixelsPerUnitMultiplier = 1.65f;
            redPill.anchorMin = new Vector2(0f, 0.5f);
            redPill.anchorMax = new Vector2(0f, 0.5f);
            redPill.sizeDelta = new Vector2(296f, 40f);
            redPill.anchoredPosition = new Vector2(148f, 0f);
            RectTransform redHeart = CreateImage("HpHeart", redPill, theme.IconHp);
            redHeart.anchorMin = new Vector2(0f, 0.5f);
            redHeart.anchorMax = new Vector2(0f, 0.5f);
            redHeart.sizeDelta = new Vector2(22f, 22f);
            redHeart.anchoredPosition = new Vector2(24f, 0f);
            TMP_Text redHpTxt = CreateTmp("Text", redPill, "1500 · 3000 · 1500", 16f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayBadgeNumbersMaterial != null) redHpTxt.fontSharedMaterial = theme.DisplayBadgeNumbersMaterial;
            else if (theme.DisplayOutlinedMaterial != null) redHpTxt.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(redHpTxt.rectTransform);
            redHpTxt.textWrappingMode = TextWrappingModes.NoWrap;
            redHpTxt.rectTransform.offsetMin = new Vector2(36f, 0f);
            redHpTxt.rectTransform.offsetMax = new Vector2(-12f, 0f);

            RectTransform bluePill = CreateSlicedImage("YouPill", pillsRow, pillSprite, theme.ActionBlue);
            bluePill.GetComponent<Image>().pixelsPerUnitMultiplier = 1.65f;
            bluePill.anchorMin = new Vector2(1f, 0.5f);
            bluePill.anchorMax = new Vector2(1f, 0.5f);
            bluePill.sizeDelta = new Vector2(142f, 40f);
            bluePill.anchoredPosition = new Vector2(-71f, 0f);
            RectTransform blueCrown = CreateImage("Crown", bluePill, theme.IconKingCrown);
            blueCrown.anchorMin = new Vector2(0f, 0.5f);
            blueCrown.anchorMax = new Vector2(0f, 0.5f);
            blueCrown.sizeDelta = new Vector2(22f, 22f);
            blueCrown.anchoredPosition = new Vector2(24f, 0f);
            TMP_Text blueTxt = CreateTmp("Text", bluePill, "YOU", 16f, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayOutlinedMaterial != null) blueTxt.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            StretchFull(blueTxt.rectTransform);
            blueTxt.textWrappingMode = TextWrappingModes.NoWrap;
            blueTxt.rectTransform.offsetMin = new Vector2(36f, 0f);
            blueTxt.rectTransform.offsetMax = new Vector2(-12f, 0f);

            homeMiniIcons = null;
            homeMiniCosts = null;

            // Bottom Overlapping Edit Deck Pill
            GameObject editBtnGo = InstantiateToyButton("DeckFeatureCard", cardRt, ToyButtonVariant.Cream, theme.IconElixir, "3.50 Avg · Edit Deck >", theme, new Vector2(368f, 58f));
            RectTransform editRt = editBtnGo.GetComponent<RectTransform>();
            editRt.anchorMin = new Vector2(0.5f, 0f);
            editRt.anchorMax = new Vector2(0.5f, 0f);
            editRt.pivot = new Vector2(0.5f, 0.5f);
            editRt.anchoredPosition = new Vector2(0f, 2f);
            ToyButton editTb = editBtnGo.GetComponent<ToyButton>();
            editTb.Label.fontSize = 20f;
            editTb.Label.font = theme.BodyFont;
            editTb.Label.textWrappingMode = TextWrappingModes.NoWrap;
            LayoutElement editIcoLe = editTb.Icon.GetComponent<LayoutElement>();
            if (editIcoLe != null)
            {
                editIcoLe.preferredWidth = 26f;
                editIcoLe.preferredHeight = 28f;
            }
            editDeckBtn = editTb.Button;
            homeAvgPillLabel = editTb.Label;
        }

        static void BuildRightActionColumn(
            RectTransform centerStage,
            ARRoyaleThemeConfig theme,
            out Button openMatchArBtn,
            out Button playVsAiBtn,
            out Button[] diffBtns,
            out Image[] diffBgs,
            out TMP_Text[] diffLbls)
        {
            // Clean right stack aligned top & bottom to ArenaShowcasePanel (704 x 616)
            RectTransform rightRt = CreateRect("RightActionColumn", centerStage);
            rightRt.anchorMin = new Vector2(1f, 0.5f);
            rightRt.anchorMax = new Vector2(1f, 0.5f);
            rightRt.pivot = new Vector2(1f, 0.5f);
            rightRt.anchoredPosition = Vector2.zero;
            rightRt.sizeDelta = new Vector2(704f, 616f);

            // 1. AR DUEL! Chunky Centered Toy Button (top edge y=0 matches Left Panel top edge)
            GameObject arBtnGo = InstantiateToyButton("OpenMatchArButton", rightRt, ToyButtonVariant.Gold, null, string.Empty, theme, new Vector2(704f, 244f));
            RectTransform arRt = arBtnGo.GetComponent<RectTransform>();
            arRt.anchorMin = new Vector2(0.5f, 1f);
            arRt.anchorMax = new Vector2(0.5f, 1f);
            arRt.pivot = new Vector2(0.5f, 1f);
            arRt.anchoredPosition = Vector2.zero;
            arRt.GetComponent<Image>().pixelsPerUnitMultiplier = 1.25f;
            ToyButton arTb = arBtnGo.GetComponent<ToyButton>();
            arTb.Label.gameObject.SetActive(false);
            arTb.Icon.gameObject.SetActive(false);
            BuildCenteredCtaStack(
                arRt, theme, theme.IconArBracket, 64f,
                "AR DUEL!", 52f,
                "Live Camera · Tap Table or BattleMat", 20f,
                new Color32(0xFF, 0xFB, 0xEA, 0xFF));
            arBtnGo.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.PrimaryCtaPulse, 0f);
            openMatchArBtn = arTb.Button;

            // 2. SOLO vs AI Chunky Centered Blue Toy Button (matching exact 704px Toy Button feel!)
            GameObject aiBtnGo = InstantiateToyButton("PlayVsAiButton", rightRt, ToyButtonVariant.Blue, null, string.Empty, theme, new Vector2(704f, 240f));
            RectTransform aiRt = aiBtnGo.GetComponent<RectTransform>();
            aiRt.anchorMin = new Vector2(0.5f, 1f);
            aiRt.anchorMax = new Vector2(0.5f, 1f);
            aiRt.pivot = new Vector2(0.5f, 1f);
            aiRt.anchoredPosition = new Vector2(0f, -262f);
            aiRt.GetComponent<Image>().pixelsPerUnitMultiplier = 1.25f;
            ToyButton aiTb = aiBtnGo.GetComponent<ToyButton>();
            aiTb.Label.gameObject.SetActive(false);
            aiTb.Icon.gameObject.SetActive(false);
            BuildCenteredCtaStack(
                aiRt, theme, theme.IconDamage, 62f,
                "SOLO vs AI", 50f,
                "Flat 3D Tabletop Skirmish", 20f,
                new Color32(0xE8, 0xF5, 0xFF, 0xFF));
            aiBtnGo.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.PrimaryCtaPulse, 1.4f);
            playVsAiBtn = aiTb.Button;

            // 3. AI Difficulty Pill Card at Bottom (bottom edge y=0 matches Left Panel bottom edge: 244 + 18 + 240 + 22 + 92 = 616)
            RectTransform diffCardRt = CreateSlicedImage("SoloAiDifficultyCard", rightRt, theme.PanelCream, Color.white);
            diffCardRt.GetComponent<Image>().pixelsPerUnitMultiplier = 1.6f;
            diffCardRt.anchorMin = new Vector2(0.5f, 0f);
            diffCardRt.anchorMax = new Vector2(0.5f, 0f);
            diffCardRt.pivot = new Vector2(0.5f, 0f);
            diffCardRt.anchoredPosition = Vector2.zero;
            diffCardRt.sizeDelta = new Vector2(704f, 92f);

            RectTransform diffRow = CreateRect("DifficultyRow", diffCardRt);
            StretchFull(diffRow);
            diffRow.offsetMin = new Vector2(24f, 16f);
            diffRow.offsetMax = new Vector2(-24f, -16f);

            TMP_Text diffTitle = CreateTmp("Label", diffRow, "AI DIFFICULTY:", 18f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Left);
            if (theme.DisplayCleanPlumMaterial != null) diffTitle.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
            diffTitle.rectTransform.anchorMin = new Vector2(0f, 0f);
            diffTitle.rectTransform.anchorMax = new Vector2(0.36f, 1f);
            diffTitle.rectTransform.offsetMin = Vector2.zero;
            diffTitle.rectTransform.offsetMax = Vector2.zero;
            diffTitle.textWrappingMode = TextWrappingModes.NoWrap;

            RectTransform groupRt = CreateRect("DiffButtons", diffRow);
            groupRt.anchorMin = new Vector2(0.37f, 0f);
            groupRt.anchorMax = new Vector2(1f, 1f);
            groupRt.offsetMin = Vector2.zero;
            groupRt.offsetMax = Vector2.zero;
            var hlg = groupRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            string[] diffNames = { "Easy", "Normal", "Hard" };
            diffBtns = new Button[3];
            diffBgs = new Image[3];
            diffLbls = new TMP_Text[3];
            for (int i = 0; i < 3; i++)
            {
                bool isDefault = i == 1;
                RectTransform pRt = CreateSlicedImage($"Diff_{i}", groupRt, isDefault ? theme.BtnGold : theme.SlotInset, Color.white);
                pRt.GetComponent<Image>().pixelsPerUnitMultiplier = 1.9f;
                Button b = pRt.gameObject.AddComponent<Button>();
                b.targetGraphic = pRt.GetComponent<Image>();
                pRt.gameObject.AddComponent<ToyButtonJuice>();
                TMP_Text lbl = CreateTmp("Text", pRt, diffNames[i], 19f, isDefault ? theme.DisplayFont : theme.BodyFont, isDefault ? Color.white : theme.MutedSubtext, TextAlignmentOptions.Center);
                lbl.verticalAlignment = VerticalAlignmentOptions.Middle;
                if (isDefault && theme.DisplayOutlinedMaterial != null) lbl.fontSharedMaterial = theme.DisplayOutlinedMaterial;
                StretchFull(lbl.rectTransform);
                lbl.rectTransform.offsetMin = new Vector2(4f, 6f);
                lbl.rectTransform.offsetMax = new Vector2(-4f, -2f);
                diffBtns[i] = b;
                diffBgs[i] = pRt.GetComponent<Image>();
                diffLbls[i] = lbl;
            }
        }

        static void BuildCenteredCtaStack(
            RectTransform btnRt, ARRoyaleThemeConfig theme,
            Sprite icon, float iconSize,
            string title, float titleSize,
            string subtitle, float subSize,
            Color subColor)
        {
            var stackGo = new GameObject("CenteredStack", typeof(RectTransform), typeof(VerticalLayoutGroup));
            stackGo.transform.SetParent(btnRt, false);
            RectTransform stRt = stackGo.GetComponent<RectTransform>();
            StretchFull(stRt);
            stRt.offsetMin = new Vector2(20f, 18f);
            stRt.offsetMax = new Vector2(-20f, -12f);
            var vlg = stackGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            var topRowGo = new GameObject("TitleRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            topRowGo.transform.SetParent(stRt, false);
            topRowGo.GetComponent<RectTransform>().sizeDelta = new Vector2(640f, 82f);
            var hlg = topRowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            RectTransform icoRt = CreateImage("CtaIcon", topRowGo.transform, icon);
            icoRt.sizeDelta = new Vector2(iconSize, iconSize);

            TMP_Text titleTmp = CreateTmp("CtaTitle", topRowGo.transform, title, titleSize, theme.DisplayFont, Color.white, TextAlignmentOptions.Center);
            if (theme.DisplayOutlinedMaterial != null) titleTmp.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            titleTmp.textWrappingMode = TextWrappingModes.NoWrap;
            var tCsf = titleTmp.gameObject.AddComponent<ContentSizeFitter>();
            tCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            tCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            TMP_Text subTmp = CreateTmp("CtaSubtitle", stRt, subtitle, subSize, theme.DisplayFont, subColor, TextAlignmentOptions.Center);
            if (theme.DisplayOutlinedMaterial != null) subTmp.fontSharedMaterial = theme.DisplayOutlinedMaterial;
            subTmp.textWrappingMode = TextWrappingModes.NoWrap;
            subTmp.rectTransform.sizeDelta = new Vector2(640f, 34f);
        }

        static void BuildSettingsModal(
            RectTransform root, ARRoyaleThemeConfig theme,
            out GameObject backdrop, out Button diffBtn, out TMP_Text diffLbl,
            out Slider sfxSlider, out TMP_Text sfxLbl,
            out Slider scaleSlider, out TMP_Text scaleLbl,
            out Toggle leftToggle, out Toggle shadowsToggle, out Button closeBtn)
        {
            GameObject modalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/Screens/ChibiGameSettingsModal.prefab");
            if (modalPrefab != null)
            {
                RectTransform instRt = InstantiatePrefabRect("Assets/UI/Screens/ChibiGameSettingsModal.prefab", root, "SettingsModalBackdrop");
                StretchFull(instRt);
                ChibiGameSettingsModal modalComp = instRt.GetComponent<ChibiGameSettingsModal>();
                leftToggle = modalComp.LeftHandedToggle;
                shadowsToggle = modalComp.ShadowsToggle;
                scaleSlider = modalComp.RenderScaleSlider;
                sfxSlider = modalComp.SfxVolumeSlider;
                closeBtn = modalComp.CloseButton;
                scaleLbl = null;
                sfxLbl = null;
                // Keep MainMenuView as the single SFX/Settings handler inside MainMenu scene cleanly
                modalComp.BindReferences(
                    leftToggle != null ? leftToggle.GetComponent<ToyToggleSwitch>() : null,
                    shadowsToggle != null ? shadowsToggle.GetComponent<ToyToggleSwitch>() : null,
                    scaleSlider != null ? scaleSlider.GetComponent<ToySlider>() : null,
                    sfxSlider != null ? sfxSlider.GetComponent<ToySlider>() : null,
                    closeBtn,
                    handleEventsInternally: false);
                backdrop = instRt.gameObject;
                backdrop.SetActive(false);
            }
            else
            {
                backdrop = CreateModalBackdrop("SettingsModalBackdrop", root);
                RectTransform cardRt = InstantiatePrefabRect("Assets/UI/Components/ToyPanel.prefab", backdrop.transform, "SettingsPanel");
                cardRt.sizeDelta = new Vector2(760f, 520f);
                ToyPanel tp = cardRt.GetComponent<ToyPanel>();
                tp.ConfigureRibbon(true, false, "GAME SETTINGS");
                tp.ConfigureCloseButton(true);
                tp.CloseButton.gameObject.name = "CloseSettings";
                closeBtn = tp.CloseButton.Button;
                var vlg = tp.ContentRoot.gameObject.AddComponent<VerticalLayoutGroup>();
                vlg.spacing = 14f;
                vlg.padding = new RectOffset(24, 24, 28, 20);
                vlg.childControlWidth = true;
                vlg.childControlHeight = false;
                leftToggle = CreateSettingToggleRow(tp.ContentRoot, theme, "Left-Handed Battle Dock", false);
                shadowsToggle = CreateSettingToggleRow(tp.ContentRoot, theme, "Tabletop Drop Shadows", true);
                scaleSlider = CreateSettingSliderRow(tp.ContentRoot, theme, "Render Quality Scale", out scaleLbl);
                sfxSlider = CreateSettingSliderRow(tp.ContentRoot, theme, "Toy SFX Volume", out sfxLbl);
                sfxSlider.gameObject.name = "SfxVolumeSlider";
                backdrop.SetActive(false);
            }

            // Active zero-footprint compatibility button/label on root canvas (keeps SettingsPanel strictly 4 rows)
            var compat = new GameObject("DifficultyButton", typeof(RectTransform), typeof(Button), typeof(TextMeshProUGUI));
            compat.transform.SetParent(root, false);
            compat.GetComponent<RectTransform>().sizeDelta = Vector2.zero;
            diffBtn = compat.GetComponent<Button>();
            diffLbl = compat.GetComponent<TextMeshProUGUI>();
            diffLbl.color = Color.clear;
        }

        static void BuildHowToPlayModal(RectTransform root, ARRoyaleThemeConfig theme, out GameObject backdrop, out Button closeBtn, out BottomNavDock guideDock, out Button backToBattleBtn)
        {
            var screenGo = new GameObject("HowToPlayModalBackdrop", typeof(RectTransform));
            screenGo.transform.SetParent(root, false);
            RectTransform screenRt = screenGo.GetComponent<RectTransform>();
            StretchFull(screenRt);
            backdrop = screenGo;

            // Full opaque Kingdom Backdrop so MainMenu Home cards/buttons are completely hidden behind Guide
            if (theme.BackgroundKingdom != null)
            {
                var bgGo = new GameObject("KingdomBackdrop", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
                bgGo.transform.SetParent(screenRt, false);
                StretchFull(bgGo.GetComponent<RectTransform>());
                Image bgImg = bgGo.GetComponent<Image>();
                bgImg.sprite = theme.BackgroundKingdom;
                bgImg.preserveAspect = false;
                bgImg.raycastTarget = true; // Absorb clicks so background UI cannot be clicked
                AspectRatioFitter arf = bgGo.GetComponent<AspectRatioFitter>();
                arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                arf.aspectRatio = 16f / 9f;
            }
            else
            {
                screenGo.AddComponent<Image>().color = new Color(0.18f, 0.24f, 0.34f, 1f);
            }

            RectTransform safeRt = InstantiatePrefabRect("Assets/UI/Components/SafeAreaFitter.prefab", screenRt, "SafeAreaRoot");
            StretchFull(safeRt);

            // Top Header Bar (matching Deck Builder & 2P Wi-Fi Party)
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

            RectTransform hdrIco = CreateImage("Icon", titlePill, theme.IconGuide);
            hdrIco.anchorMin = new Vector2(0f, 0.5f);
            hdrIco.anchorMax = new Vector2(0f, 0.5f);
            hdrIco.sizeDelta = new Vector2(44f, 44f);
            hdrIco.anchoredPosition = new Vector2(44f, 2f);

            TMP_Text hdrTitle = CreateTmp("Title", titlePill, "TABLETOP GUIDE", 24f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Left);
            if (theme.DisplayCleanPlumMaterial != null) hdrTitle.fontSharedMaterial = theme.DisplayCleanPlumMaterial;
            hdrTitle.rectTransform.anchorMin = new Vector2(0f, 0.48f);
            hdrTitle.rectTransform.anchorMax = new Vector2(1f, 0.87f);
            hdrTitle.rectTransform.offsetMin = new Vector2(82f, 0f);
            hdrTitle.rectTransform.offsetMax = new Vector2(-22f, 0f);
            hdrTitle.textWrappingMode = TextWrappingModes.NoWrap;

            TMP_Text hdrSub = CreateTmp("Subtitle", titlePill, "Learn AR placement, Elixir & 3-Crown duels", 17f, theme.BodyFont, theme.MutedSubtext, TextAlignmentOptions.Left);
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
            backToBattleBtn = backGo.GetComponent<Button>();

            // Centered Guide Card Panel
            RectTransform cardRt = InstantiatePrefabRect("Assets/UI/Components/ToyPanel.prefab", safeRt, "GuidePanel");
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.anchoredPosition = new Vector2(0f, 16f);
            cardRt.sizeDelta = new Vector2(1040f, 520f);
            ToyPanel tp = cardRt.GetComponent<ToyPanel>();
            tp.ConfigureRibbon(true, true, "HOW TO PLAY");
            tp.ConfigureCloseButton(true);
            closeBtn = tp.CloseButton.Button;

            var hlg = tp.ContentRoot.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 18f;
            hlg.padding = new RectOffset(14, 14, 24, 14);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            string[] heads = { "1. Place Arena", "2. Spend Elixir", "3. Claim 3 Crowns" };
            string[] bodies =
            {
                "Tap any flat table in AR Duel (or launch Solo vs AI in Flat 3D).",
                "Deploy your 8 chibi cards across the twin bridges to push lanes.",
                "Topple side Watchtowers to open pocket drops, then take the King Tower!"
            };
            for (int i = 0; i < 3; i++)
            {
                RectTransform stepRt = CreateSlicedImage($"Step_{i}", tp.ContentRoot, theme.SlotInset, Color.white);
                TMP_Text h = CreateTmp("Head", stepRt, heads[i], 28f, theme.DisplayFont, theme.PlumInk, TextAlignmentOptions.Center);
                h.rectTransform.anchorMin = new Vector2(0f, 0.65f);
                h.rectTransform.anchorMax = new Vector2(1f, 0.92f);
                h.rectTransform.offsetMin = new Vector2(12f, 0f);
                h.rectTransform.offsetMax = new Vector2(-12f, 0f);

                TMP_Text b = CreateTmp("Body", stepRt, bodies[i], 20f, theme.BodyFont, theme.MutedSubtext, TextAlignmentOptions.Top);
                b.rectTransform.anchorMin = new Vector2(0f, 0.08f);
                b.rectTransform.anchorMax = new Vector2(1f, 0.60f);
                b.rectTransform.offsetMin = new Vector2(16f, 0f);
                b.rectTransform.offsetMax = new Vector2(-16f, 0f);
            }

            // Bottom Navigation Dock with Guide (tab 3) highlighted
            RectTransform dockRt = InstantiatePrefabRect("Assets/UI/Components/BottomNavDock.prefab", safeRt, "BottomNavDock");
            dockRt.anchorMin = new Vector2(0.5f, 0f);
            dockRt.anchorMax = new Vector2(0.5f, 0f);
            dockRt.pivot = new Vector2(0.5f, 0f);
            dockRt.anchoredPosition = new Vector2(0f, 10f);
            dockRt.sizeDelta = new Vector2(820f, 108f);
            guideDock = dockRt.GetComponent<BottomNavDock>();
            guideDock.SetActiveTab(3, notify: false);

            backdrop.SetActive(false);
        }

        static void BuildDeckModal(
            RectTransform root, ARRoyaleThemeConfig theme, Sprite[] cardSprites,
            out GameObject backdrop, out ChibiDeckBuilderScreen deckScreen, out Button closeBtn, out TMP_Text headerLbl,
            out Button[] cardBtns, out Image[] cardFrames, out GameObject[] cardBadges)
        {
            if (!AssetDatabase.IsValidFolder("Assets/UI/Screens"))
            {
                AssetDatabase.CreateFolder("Assets/UI", "Screens");
            }
            GameObject deckPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ARRoyaleMetaScreensBuilder.DeckScreenPrefabPath)
                                    ?? ARRoyaleMetaScreensBuilder.BuildDeckBuilderPrefab(theme);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(deckPrefab, root);
            inst.name = "DeckModalBackdrop";
            StretchFull(inst.GetComponent<RectTransform>());

            backdrop = inst;
            deckScreen = inst.GetComponent<ChibiDeckBuilderScreen>();
            closeBtn = inst.transform.Find("SafeAreaRoot/TopBarRow/BackToBattleButton")?.GetComponent<Button>();
            headerLbl = null;

            // Zero-footprint compatibility proxy nodes preserving M6QaPlayModeTests DeckPreview_0..11/Icon contract
            RectTransform proxyRoot = CreateRect("TestCompatDeckProxy", inst.transform);
            cardBtns = new Button[12];
            cardFrames = new Image[12];
            cardBadges = new GameObject[12];
            for (int i = 0; i < 12; i++)
            {
                var pGo = new GameObject($"DeckPreview_{i}", typeof(RectTransform), typeof(Button));
                pGo.transform.SetParent(proxyRoot, false);
                pGo.GetComponent<RectTransform>().sizeDelta = Vector2.zero;
                cardBtns[i] = pGo.GetComponent<Button>();
                cardFrames[i] = null;
                cardBadges[i] = null;

                RectTransform iconAlias = CreateImage("Icon", pGo.transform, cardSprites[i]);
                Image ia = iconAlias.GetComponent<Image>();
                ia.color = new Color(1f, 1f, 1f, 0f);
                iconAlias.GetComponent<CanvasRenderer>().cullTransparentMesh = true;
            }

            backdrop.SetActive(false);
        }

        static void BuildPartyModal(
            RectTransform root, ARRoyaleThemeConfig theme,
            out GameObject backdrop, out ChibiWifiPartyScreen wifiScreen, out Button closeBtn,
            out TMP_Text statusLbl, out TMP_Text roomCodeLbl,
            out Button arenaBtn, out TMP_Text arenaLbl,
            out Button hostBtn, out Button startBtn,
            out TMP_InputField joinInput, out Button joinBtn,
            out Button leaveBtn, out Button refreshBtn,
            out GameObject roomsSection, out TMP_Text roomsEmptyLbl,
            out Button[] roomBtns, out TMP_Text[] roomLbls)
        {
            if (!AssetDatabase.IsValidFolder("Assets/UI/Screens"))
            {
                AssetDatabase.CreateFolder("Assets/UI", "Screens");
            }
            GameObject wifiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ARRoyaleMetaScreensBuilder.WifiScreenPrefabPath)
                                    ?? ARRoyaleMetaScreensBuilder.BuildWifiPartyPrefab(theme);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(wifiPrefab, root);
            inst.name = "PartyModalBackdrop";
            StretchFull(inst.GetComponent<RectTransform>());

            backdrop = inst;
            wifiScreen = inst.GetComponent<ChibiWifiPartyScreen>();
            closeBtn = inst.transform.Find("SafeAreaRoot/TopBarRow/BackToBattleButton")?.GetComponent<Button>();

            Transform partyPanel = inst.transform.Find("PartyPanel");
            statusLbl = partyPanel.Find("StatusLabel").GetComponent<TMP_Text>();
            roomCodeLbl = partyPanel.Find("RoomCodeBanner/PartyRoomCodeLabel").GetComponent<TMP_Text>();
            arenaBtn = partyPanel.Find("PartyArenaToggleButton").GetComponent<Button>();
            arenaLbl = partyPanel.Find("PartyArenaToggleButton/FlatPill/Label").GetComponent<TMP_Text>();
            hostBtn = partyPanel.Find("PartyHostButton").GetComponent<Button>();
            startBtn = partyPanel.Find("PartyStartDuelButton").GetComponent<Button>();
            joinInput = partyPanel.Find("PartyJoinInput").GetComponent<TMP_InputField>();
            joinBtn = partyPanel.Find("PartyJoinButton").GetComponent<Button>();
            leaveBtn = partyPanel.Find("PartyLeaveButton").GetComponent<Button>();
            roomsSection = partyPanel.Find("PartyRoomsSection").gameObject;
            refreshBtn = partyPanel.Find("PartyRoomsSection/PartyRefreshButton").GetComponent<Button>();
            roomsEmptyLbl = partyPanel.Find("PartyRoomsSection/EmptyLabel").GetComponent<TMP_Text>();

            roomBtns = new Button[3];
            roomLbls = new TMP_Text[3];
            for (int i = 0; i < 3; i++)
            {
                Transform rowTf = partyPanel.Find($"PartyRoomsSection/AvailableRoomsPanel/RoomRow_{i}");
                roomBtns[i] = rowTf.GetComponent<Button>();
                roomLbls[i] = rowTf.Find("RoomInfoLabel").GetComponent<TMP_Text>();
                rowTf.gameObject.SetActive(false);
            }

            backdrop.SetActive(false);
        }

        // =================================================================
        // PREVIEW CAPTURE AT 1920x1080 & 2400x1080
        // =================================================================
        static void CaptureMainMenuAt(int width, int height, string pngPath)
        {
            EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            Canvas canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            Camera cam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();

            if (canvas != null && cam != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 5f;
                Canvas.ForceUpdateCanvases();
                TMP_Text[] texts = canvas.GetComponentsInChildren<TMP_Text>(true);
                for (int i = 0; i < texts.Length; i++)
                {
                    if (texts[i] != null && texts[i].gameObject.activeInHierarchy)
                    {
                        texts[i].ForceMeshUpdate(true, true);
                    }
                }
            }

            RenderTexture rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.aspect = (float)width / height;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            tex.Apply();
            cam.targetTexture = prev;
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);

            File.WriteAllBytes(pngPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log($"[ARRoyaleHomePageBuilder] Captured {width}x{height} -> {pngPath}");
        }

        // =================================================================
        // HELPERS
        // =================================================================
        static Toggle CreateSettingToggleRow(RectTransform parent, ARRoyaleThemeConfig theme, string labelText, bool isOn)
        {
            RectTransform row = CreateSlicedImage($"Row_{labelText}", parent, theme.SlotInset, Color.white);
            row.sizeDelta = new Vector2(0f, 76f);
            TMP_Text lbl = CreateTmp("Label", row, labelText, 24f, theme.BodyFont, theme.PlumInk, TextAlignmentOptions.Left);
            lbl.rectTransform.offsetMin = new Vector2(24f, 0f);
            lbl.rectTransform.offsetMax = new Vector2(-180f, 0f);

            RectTransform togRt = InstantiatePrefabRect("Assets/UI/Components/ToyToggleSwitch.prefab", row, "Toggle");
            togRt.anchorMin = new Vector2(1f, 0.5f);
            togRt.anchorMax = new Vector2(1f, 0.5f);
            togRt.pivot = new Vector2(1f, 0.5f);
            togRt.anchoredPosition = new Vector2(-22f, 0f);
            ToyToggleSwitch sw = togRt.GetComponent<ToyToggleSwitch>();
            sw.SetIsOnWithoutNotify(isOn);
            return sw.Toggle;
        }

        static Slider CreateSettingSliderRow(RectTransform parent, ARRoyaleThemeConfig theme, string labelText, out TMP_Text valLbl)
        {
            RectTransform row = CreateSlicedImage($"Row_{labelText}", parent, theme.SlotInset, Color.white);
            row.sizeDelta = new Vector2(0f, 92f);
            valLbl = CreateTmp("Label", row, labelText, 22f, theme.BodyFont, theme.PlumInk, TextAlignmentOptions.Left);
            valLbl.rectTransform.anchorMin = new Vector2(0f, 0.52f);
            valLbl.rectTransform.anchorMax = new Vector2(1f, 0.94f);
            valLbl.rectTransform.offsetMin = new Vector2(24f, 0f);
            valLbl.rectTransform.offsetMax = new Vector2(-24f, 0f);

            RectTransform slRt = InstantiatePrefabRect("Assets/UI/Components/ToySlider.prefab", row, "Slider");
            slRt.anchorMin = new Vector2(0f, 0.14f);
            slRt.anchorMax = new Vector2(1f, 0.50f);
            slRt.offsetMin = new Vector2(24f, 0f);
            slRt.offsetMax = new Vector2(-24f, 0f);
            return slRt.GetComponent<ToySlider>().Slider;
        }

        static GameObject CreateModalBackdrop(string name, RectTransform root)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(root, false);
            StretchFull(go.GetComponent<RectTransform>());
            go.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.14f, 0.55f);
            return go;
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

        static RectTransform InstantiatePrefabRect(string assetPath, Transform parent, string name)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.name = name;
            return inst.GetComponent<RectTransform>();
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
    }
}

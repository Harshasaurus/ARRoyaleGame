using System;
using Lanefront.AR;
using Lanefront.Core;
using Lanefront.Data;
using Lanefront.Presentation;
using Lanefront.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Lanefront.App.Editor
{
    /// <summary>Idempotent Milestone M2 scene builder for Clash Royale-styled MainMenu and Match_Flat scenes.</summary>
    public static class M2ProjectSetup
    {
        const string ScenesDir = "Assets/_Project/Scenes";
        const string MatchConfigPath = "Assets/_Project/Data/MatchConfig.asset";

        [MenuItem("Lanefront/Setup M2 Scenes (MainMenu + Match_Flat)")]
        public static void RunFromMenu()
        {
            BuildScenes();
        }

        /// <summary>Batch-mode entrypoint invoked via Unity CLI to build M2 scenes and update Build Settings.</summary>
        public static void RunBatch()
        {
            try
            {
                BuildScenes();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[M2ProjectSetup] Failed: {ex}");
                EditorApplication.Exit(1);
            }
        }

        public static void BuildScenes()
        {
            TMP_FontAsset font = LoadDefaultFont();
            string bootPath = $"{ScenesDir}/{AppScenes.Boot}.unity";
            string menuPath = $"{ScenesDir}/{AppScenes.MainMenu}.unity";
            string flatPath = $"{ScenesDir}/{AppScenes.MatchFlat}.unity";
            string arPath = $"{ScenesDir}/{AppScenes.MatchAr}.unity";

            BuildMainMenuScene(menuPath, font);
            BuildMatchFlatScene(flatPath, font);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(bootPath, true),
                new EditorBuildSettingsScene(menuPath, true),
                new EditorBuildSettingsScene(flatPath, true),
                new EditorBuildSettingsScene(arPath, true),
            };

            AssetDatabase.SaveAssets();
            Debug.Log("[M2ProjectSetup] MainMenu & Match_Flat scenes updated and added to Build Settings.");
        }

        static void BuildMainMenuScene(string scenePath, TMP_FontAsset font)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = HexColor("#10325A");
            camGo.tag = "MainCamera";
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            CreateEventSystem();

            Canvas canvas = CreateScreenCanvas("MenuCanvas");
            RectTransform root = canvas.GetComponent<RectTransform>();

            // Quilted royal-blue Clash arena backdrop
            GameObject backdrop = CreatePanel("RoyalBackdrop", root, Vector2.zero, HexColor("#164C82"));
            StretchFull(backdrop.GetComponent<RectTransform>());
            CreateBackgroundStripes(backdrop.transform);

            // Top beveled header bar
            GameObject topBar = CreateBeveledPanel("TopHeaderBar", root, HexColor("#172A42"), HexColor("#0C1626"));
            RectTransform topRt = topBar.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = Vector2.zero;
            topRt.sizeDelta = new Vector2(0f, 108f);

            TMP_Text title = CreateLabel("TitleLabel", topRt, "ARRoyale", 54f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white, font, outline: true);
            RectTransform titleRt = title.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 0f);
            titleRt.anchorMax = new Vector2(0.45f, 1f);
            titleRt.offsetMin = new Vector2(36f, 12f);
            titleRt.offsetMax = new Vector2(0f, -8f);

            TMP_Text subtitle = CreateLabel("SubtitleLabel", topRt, "Tabletop AR & Flat Lane Battler  |  3 Lanes  |  8 Cards", 24f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#A8D8FF"), font, outline: true);
            RectTransform subRt = subtitle.rectTransform;
            subRt.anchorMin = new Vector2(0.28f, 0f);
            subRt.anchorMax = new Vector2(0.76f, 1f);
            subRt.offsetMin = Vector2.zero;
            subRt.offsetMax = Vector2.zero;

            Button howToBtn = CreateClashButton("HowToPlayButton", topRt, "?", HexColor("#32537A"), HexColor("#0C1626"), Color.white, 30f, font);
            SetAnchorPosSize(howToBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-132f, 0f), new Vector2(72f, 70f));

            Button settingsBtn = CreateClashButton("SettingsButton", topRt, "CFG", HexColor("#32537A"), HexColor("#0C1626"), Color.white, 24f, font);
            SetAnchorPosSize(settingsBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-46f, 0f), new Vector2(84f, 70f));

            // Centerpiece: Left Tabletop Diorama Card + Right Action Panel
            GameObject dioramaCard = CreateBeveledPanel("ArenaShowcasePanel", root, HexColor("#1B3657"), HexColor("#0B1524"));
            SetAnchorPosSize(dioramaCard.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(-360f, -20f), new Vector2(680f, 520f));
            BuildMiniMenuDiorama(dioramaCard.transform, font);

            GameObject actionCard = CreateBeveledPanel("PlayActionsPanel", root, HexColor("#1B3657"), HexColor("#0B1524"));
            SetAnchorPosSize(actionCard.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(380f, -20f), new Vector2(640f, 520f));
            RectTransform actRt = actionCard.GetComponent<RectTransform>();

            TMP_Text modeHeader = CreateLabel("ModeHeader", actRt, "CHOOSE BATTLE MODE", 30f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, outline: true);
            SetAnchorPosSize(modeHeader.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 185f), new Vector2(560f, 56f));

            Button playAiBtn = CreateClashButton("PlayVsAiButton", actRt, "BATTLE vs AI (FLAT)", HexColor("#FFB703"), HexColor("#7A4200"), Color.white, 34f, font);
            SetAnchorPosSize(playAiBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 72f), new Vector2(540f, 120f));

            Button diffBtn = CreateClashButton("DifficultyButton", actRt, "AI: NORMAL (0.5s)", HexColor("#27466B"), HexColor("#0D1726"), HexColor("#E6F2FF"), 25f, font);
            SetAnchorPosSize(diffBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -45f), new Vector2(420f, 74f));
            TMP_Text diffLabel = diffBtn.GetComponentInChildren<TMP_Text>();

            Button arBtn = CreateClashButton("OpenMatchArButton", actRt, "AR CAMERA MODE (M0 SPIKE)", HexColor("#1CA3FF"), HexColor("#06458A"), Color.white, 26f, font);
            SetAnchorPosSize(arBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -155f), new Vector2(540f, 96f));

            // Modals: Settings + How To Play
            BuildMenuSettingsModal(root, font, out GameObject settingsModal, out Slider scaleSlider, out TMP_Text scaleLbl, out Toggle leftToggle, out Toggle shadowsToggle, out Button settingsCloseBtn);
            BuildHowToPlayModal(root, font, out GameObject howToModal, out Button howToCloseBtn);

            var view = canvas.gameObject.AddComponent<MainMenuView>();
            view.AssignGeneratedReferences(
                title, subtitle, playAiBtn, arBtn, diffBtn, diffLabel, settingsBtn, howToBtn,
                settingsModal, scaleSlider, scaleLbl, leftToggle, shadowsToggle, settingsCloseBtn,
                howToModal, howToCloseBtn);

            var controller = new GameObject("MainMenuController").AddComponent<MainMenuController>();
            AssignField(controller, "_view", view);

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        static void BuildMatchFlatScene(string scenePath, TMP_FontAsset font)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Sun directional light + soft flat-room ambient
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.90f);
            light.intensity = 1.15f;
            light.shadows = LightShadows.Hard;
            lightGo.transform.rotation = Quaternion.Euler(48f, -28f, 0f);
            lightGo.AddComponent<UniversalAdditionalLightData>();

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(UniversalAdditionalCameraData), typeof(OrbitCameraController));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = HexColor("#132234");
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 15f;
            var orbitCam = camGo.GetComponent<OrbitCameraController>();

            // Room tabletop floor under BattlefieldRoot
            GameObject roomFloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roomFloor.name = "TabletopRoomSurface";
            UnityEngine.Object.DestroyImmediate(roomFloor.GetComponent<Collider>());
            roomFloor.transform.position = new Vector3(0f, -0.045f, 0f);
            roomFloor.transform.localScale = new Vector3(2.4f, 0.05f, 2.4f);
            Material floorMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/M2_TableSurface.mat");
            if (floorMat == null)
            {
                EnsureFolder("Assets/_Project/Art", "Materials");
                floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                floorMat.color = HexColor("#2A221B");
                AssetDatabase.CreateAsset(floorMat, "Assets/_Project/Art/Materials/M2_TableSurface.mat");
            }
            roomFloor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            var battlefieldRoot = new GameObject("BattlefieldRoot").transform;
            var poolRoot = new GameObject("Pools").transform;
            var sharedOrigin = new GameObject("FixedOrigin").AddComponent<FixedPoseSharedOrigin>();

            CreateEventSystem();
            MatchHudView hudView = BuildMatchHudCanvas(font);

            var inputGo = new GameObject("MatchInputController");
            var inputController = inputGo.AddComponent<MatchInputController>();

            MatchConfig config = AssetDatabase.LoadAssetAtPath<MatchConfig>(MatchConfigPath);
            var installerGo = new GameObject("MatchInstaller");
            var installer = installerGo.AddComponent<MatchInstaller>();
            installer.ConfigureReferences(
                config,
                hudView,
                inputController,
                sharedOrigin,
                orbitCam,
                cam,
                light,
                battlefieldRoot,
                poolRoot,
                font);

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        internal static MatchHudView BuildMatchHudCanvas(TMP_FontAsset font)
        {
            Canvas canvas = CreateScreenCanvas("MatchHudCanvas");
            RectTransform root = canvas.GetComponent<RectTransform>();

            // 1. TOP EDGE BAR (height 84 px, center completely unobstructed)
            GameObject topBar = CreateBeveledPanel("TopEdgeBar", root, new Color(0.08f, 0.14f, 0.22f, 0.88f), HexColor("#09111D"));
            RectTransform topRt = topBar.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = Vector2.zero;
            topRt.sizeDelta = new Vector2(0f, 84f);

            Button pauseBtn = CreateClashButton("PauseButton", topRt, "||", HexColor("#2A486B"), HexColor("#0A1320"), Color.white, 28f, font);
            SetAnchorPosSize(pauseBtn.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(56f, 0f), new Vector2(72f, 62f));

            // Enemy Base Crimson Bar
            CreateBaseBarWidget("EnemyBaseBar", topRt, new Vector2(0f, 0.5f), new Vector2(280f, 0f), new Vector2(340f, 44f),
                "ENEMY", MiniVisualMaterials.TeamBColor, font, out Image enemyFill, out TMP_Text enemyHpLbl);

            // Match Timer + Surge Pill
            GameObject timerBox = CreateBeveledPanel("TimerPill", topRt, HexColor("#1D334D"), HexColor("#09111D"));
            SetAnchorPosSize(timerBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190f, 62f));
            TMP_Text timerLbl = CreateLabel("TimerLabel", timerBox.transform, "03:00", 34f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, outline: true);
            StretchFull(timerLbl.rectTransform);

            GameObject surgeBadge = CreateBeveledPanel("SurgeBadge", topRt, new Color(0.52f, 0.18f, 0.85f, 0.96f), HexColor("#260842"));
            SetAnchorPosSize(surgeBadge.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(185f, 0f), new Vector2(150f, 52f));
            TMP_Text surgeLbl = CreateLabel("SurgeText", surgeBadge.transform, "2x ENERGY!", 22f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFE66D"), font, outline: true);
            StretchFull(surgeLbl.rectTransform);
            surgeBadge.SetActive(false);

            Button resetCamBtn = CreateClashButton("ResetCamButton", topRt, "CAM", HexColor("#2A486B"), HexColor("#0A1320"), Color.white, 20f, font);
            SetAnchorPosSize(resetCamBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-212f, 0f), new Vector2(76f, 62f));

            Button dbgBtn = CreateClashButton("DebugButton", topRt, "DBG", HexColor("#2A486B"), HexColor("#0A1320"), HexColor("#99E6FF"), 20f, font);
            SetAnchorPosSize(dbgBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-128f, 0f), new Vector2(76f, 62f));

            Button helpBtn = CreateClashButton("HelpButton", topRt, "?", HexColor("#1CA3FF"), HexColor("#07468C"), Color.white, 28f, font);
            SetAnchorPosSize(helpBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-48f, 0f), new Vector2(68f, 62f));

            // 2. BOTTOM EDGE BAR (height 172 px, Clash Royale energy + 4 cards + Next + own base HP)
            GameObject bottomBar = CreateBeveledPanel("BottomEdgeBar", root, new Color(0.08f, 0.14f, 0.22f, 0.90f), HexColor("#09111D"));
            RectTransform botRt = bottomBar.GetComponent<RectTransform>();
            botRt.anchorMin = new Vector2(0f, 0f);
            botRt.anchorMax = new Vector2(1f, 0f);
            botRt.pivot = new Vector2(0.5f, 0f);
            botRt.anchoredPosition = Vector2.zero;
            botRt.sizeDelta = new Vector2(0f, 172f);

            // Energy + Own Base section (anchor configurable for Left-handed mirroring)
            var energySection = new GameObject("EnergyAndBaseSection", typeof(RectTransform));
            energySection.transform.SetParent(botRt, false);
            RectTransform eSecRt = energySection.GetComponent<RectTransform>();
            eSecRt.anchorMin = new Vector2(0f, 0f);
            eSecRt.anchorMax = new Vector2(0.32f, 1f);
            eSecRt.offsetMin = Vector2.zero;
            eSecRt.offsetMax = Vector2.zero;

            CreateBaseBarWidget("OwnBaseBar", eSecRt, new Vector2(0.5f, 0.72f), Vector2.zero, new Vector2(540f, 42f),
                "YOUR BASE", MiniVisualMaterials.TeamAColor, font, out Image ownFill, out TMP_Text ownHpLbl);

            // 10-segment purple Elixir/Energy bar + Orb numeric count
            GameObject eBarBg = CreateBeveledPanel("EnergyBarBg", eSecRt, HexColor("#0F1826"), HexColor("#050A12"));
            SetAnchorPosSize(eBarBg.GetComponent<RectTransform>(), new Vector2(0.56f, 0.28f), Vector2.zero, new Vector2(450f, 42f));

            Image[] energySegs = new Image[10];
            for (int s = 0; s < 10; s++)
            {
                GameObject segGo = CreatePanel($"Seg_{s}", eBarBg.transform, Vector2.zero, HexColor("#1D2433"));
                RectTransform sRt = segGo.GetComponent<RectTransform>();
                float minX = 0.02f + s * 0.096f;
                sRt.anchorMin = new Vector2(minX, 0.15f);
                sRt.anchorMax = new Vector2(minX + 0.088f, 0.85f);
                sRt.offsetMin = Vector2.zero;
                sRt.offsetMax = Vector2.zero;
                energySegs[s] = segGo.GetComponent<Image>();
            }

            GameObject orbGo = CreateBeveledPanel("ElixirOrb", eSecRt, HexColor("#B66CFF"), HexColor("#2A0845"));
            SetAnchorPosSize(orbGo.GetComponent<RectTransform>(), new Vector2(0.11f, 0.28f), Vector2.zero, new Vector2(68f, 68f));
            TMP_Text energyNumLbl = CreateLabel("EnergyNumLabel", orbGo.transform, "5", 34f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, outline: true);
            StretchFull(energyNumLbl.rectTransform);

            // Card Dock section (4 cards + Next card preview)
            var handSection = new GameObject("HandDockSection", typeof(RectTransform));
            handSection.transform.SetParent(botRt, false);
            RectTransform handRt = handSection.GetComponent<RectTransform>();
            handRt.anchorMin = new Vector2(0.32f, 0f);
            handRt.anchorMax = new Vector2(1f, 1f);
            handRt.offsetMin = Vector2.zero;
            handRt.offsetMax = Vector2.zero;

            CardSlotView[] cardSlots = new CardSlotView[4];
            for (int c = 0; c < 4; c++)
            {
                cardSlots[c] = CreateCardSlot($"CardSlot_{c}", handRt, c, new Vector2(-345f + c * 208f, 4f), font);
            }

            GameObject nextPanel = CreateBeveledPanel("NextCardPreview", handRt, HexColor("#1B2D45"), HexColor("#09111D"));
            SetAnchorPosSize(nextPanel.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(515f, 0f), new Vector2(168f, 118f));
            TMP_Text nextHeader = CreateLabel("NextTitle", nextPanel.transform, "NEXT", 18f, FontStyles.Bold, TextAlignmentOptions.Top, HexColor("#9BC5FF"), font, outline: true);
            SetAnchorPosSize(nextHeader.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(150f, 26f));
            GameObject nextSwatch = CreatePanel("NextColorSwatch", nextPanel.transform, new Vector2(142f, 66f), HexColor("#2E7DFF"));
            SetAnchorPosSize(nextSwatch.GetComponent<RectTransform>(), new Vector2(0.5f, 0.36f), Vector2.zero, new Vector2(142f, 66f));
            TMP_Text nextLbl = CreateLabel("NextCardLabel", nextSwatch.transform, "2  Footman", 20f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, outline: true);
            StretchFull(nextLbl.rectTransform);

            // 3. TRANSIENT BANNERS & DEBUG PANEL
            GameObject countdownBanner = CreateBeveledPanel("CountdownBanner", root, new Color(0.08f, 0.14f, 0.22f, 0.85f), HexColor("#FFD22B"));
            SetAnchorPosSize(countdownBanner.GetComponent<RectTransform>(), new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(220f, 160f));
            TMP_Text countdownLbl = CreateLabel("CountdownLabel", countdownBanner.transform, "3", 96f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, outline: true);
            StretchFull(countdownLbl.rectTransform);
            countdownBanner.SetActive(false);

            GameObject toastBanner = CreateBeveledPanel("ToastBanner", root, new Color(0.11f, 0.08f, 0.06f, 0.92f), HexColor("#E8453C"));
            SetAnchorPosSize(toastBanner.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(520f, 54f));
            TMP_Text toastLbl = CreateLabel("ToastLabel", toastBanner.transform, "", 25f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, outline: true);
            StretchFull(toastLbl.rectTransform);
            toastBanner.SetActive(false);

            GameObject debugPanel = CreatePanel("DebugOverlayPanel", root, new Vector2(640f, 108f), new Color(0.04f, 0.08f, 0.12f, 0.78f));
            SetAnchorPosSize(debugPanel.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(338f, -150f), new Vector2(640f, 108f));
            TMP_Text debugMetricsLbl = CreateLabel("DebugMetrics", debugPanel.transform, "FPS: 60  Tick: 0", 18f, FontStyles.Normal, TextAlignmentOptions.TopLeft, HexColor("#8BF0FF"), font, outline: false);
            RectTransform dRt = debugMetricsLbl.rectTransform;
            dRt.anchorMin = Vector2.zero; dRt.anchorMax = Vector2.one;
            dRt.offsetMin = new Vector2(12f, 8f); dRt.offsetMax = new Vector2(-12f, -8f);
            debugPanel.SetActive(false);

            // 4. PAUSE, HELP & RESULT MODALS
            BuildMatchModals(root, font,
                out GameObject pauseOverlay, out Button resumeBtn, out Button leftToggleBtn, out TMP_Text leftBtnLbl, out Button pauseQuitBtn,
                out GameObject helpOverlay, out Button helpCloseBtn,
                out GameObject resultOverlay, out TMP_Text resTitle, out TMP_Text resSub, out TMP_Text resStats, out Button rematchBtn, out Button resMenuBtn);

            var hudView = canvas.gameObject.AddComponent<MatchHudView>();
            hudView.AssignGeneratedReferences(
                pauseBtn, enemyFill, enemyHpLbl, timerLbl, surgeBadge, helpBtn, dbgBtn, resetCamBtn,
                botRt, handRt, eSecRt, ownFill, ownHpLbl, energySegs, energyNumLbl, cardSlots,
                nextSwatch.GetComponent<Image>(), nextLbl,
                countdownBanner, countdownLbl, toastBanner, toastLbl,
                pauseOverlay, resumeBtn, leftToggleBtn, leftBtnLbl, pauseQuitBtn,
                helpOverlay, helpCloseBtn,
                resultOverlay, resTitle, resSub, resStats, rematchBtn, resMenuBtn,
                debugPanel, debugMetricsLbl);

            return hudView;
        }

        static CardSlotView CreateCardSlot(string name, RectTransform parent, int slotIndex, Vector2 offset, TMP_FontAsset font)
        {
            GameObject cardGo = CreateBeveledPanel(name, parent, new Color(0.95f, 0.90f, 0.78f, 1f), HexColor("#141B29"));
            SetAnchorPosSize(cardGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), offset, new Vector2(184f, 134f));
            Image frameImg = cardGo.GetComponent<Image>();

            GameObject portrait = CreatePanel("PortraitBg", cardGo.transform, Vector2.zero, HexColor("#2E7DFF"));
            RectTransform pRt = portrait.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.06f, 0.28f);
            pRt.anchorMax = new Vector2(0.94f, 0.92f);
            pRt.offsetMin = Vector2.zero; pRt.offsetMax = Vector2.zero;
            Image portraitImg = portrait.GetComponent<Image>();

            TMP_Text nameLbl = CreateLabel("Name", cardGo.transform, "Footman", 20f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, outline: true);
            RectTransform nRt = nameLbl.rectTransform;
            nRt.anchorMin = new Vector2(0.04f, 0.04f);
            nRt.anchorMax = new Vector2(0.96f, 0.32f);
            nRt.offsetMin = Vector2.zero; nRt.offsetMax = Vector2.zero;

            GameObject dimGo = CreatePanel("DimOverlay", cardGo.transform, Vector2.zero, new Color(0.05f, 0.08f, 0.14f, 0.58f));
            StretchFull(dimGo.GetComponent<RectTransform>());
            Image dimImg = dimGo.GetComponent<Image>();
            dimImg.raycastTarget = false;

            GameObject progGo = CreatePanel("ProgressBar", cardGo.transform, Vector2.zero, new Color(0.714f, 0.424f, 1.0f, 0.92f));
            RectTransform prRt = progGo.GetComponent<RectTransform>();
            prRt.anchorMin = new Vector2(0f, 0f);
            prRt.anchorMax = new Vector2(0.5f, 0.08f);
            prRt.offsetMin = Vector2.zero; prRt.offsetMax = Vector2.zero;
            Image progImg = progGo.GetComponent<Image>();
            progImg.raycastTarget = false;

            GameObject badgeGo = CreateBeveledPanel("CostBadge", cardGo.transform, HexColor("#B66CFF"), HexColor("#1B0A2B"));
            SetAnchorPosSize(badgeGo.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(24f, -22f), new Vector2(46f, 46f));
            Image badgeImg = badgeGo.GetComponent<Image>();
            badgeImg.raycastTarget = false;
            TMP_Text costLbl = CreateLabel("CostLabel", badgeGo.transform, "2", 24f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, outline: true);
            StretchFull(costLbl.rectTransform);
            costLbl.raycastTarget = false;

            var slotView = cardGo.AddComponent<CardSlotView>();
            slotView.InitializeReferences(slotIndex, frameImg, portraitImg, dimImg, progImg, badgeImg, costLbl, nameLbl);
            return slotView;
        }

        static void CreateBaseBarWidget(
            string name,
            RectTransform parent,
            Vector2 anchor,
            Vector2 pos,
            Vector2 size,
            string teamTitle,
            Color fillColor,
            TMP_FontAsset font,
            out Image fillImage,
            out TMP_Text hpLabel)
        {
            GameObject container = CreateBeveledPanel(name, parent, HexColor("#141E2B"), HexColor("#070D15"));
            SetAnchorPosSize(container.GetComponent<RectTransform>(), anchor, pos, size);

            GameObject fillGo = CreatePanel("Fill", container.transform, Vector2.zero, fillColor);
            RectTransform fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
            fRt.offsetMin = new Vector2(4f, 4f); fRt.offsetMax = new Vector2(-4f, -4f);
            fillImage = fillGo.GetComponent<Image>();

            TMP_Text titleLbl = CreateLabel("TeamLabel", container.transform, teamTitle, 19f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white, font, outline: true);
            RectTransform tRt = titleLbl.rectTransform;
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = new Vector2(0.55f, 1f);
            tRt.offsetMin = new Vector2(12f, 0f); tRt.offsetMax = Vector2.zero;

            hpLabel = CreateLabel("HpValue", container.transform, "3000", 22f, FontStyles.Bold, TextAlignmentOptions.Right, Color.white, font, outline: true);
            RectTransform hRt = hpLabel.rectTransform;
            hRt.anchorMin = new Vector2(0.45f, 0f); hRt.anchorMax = Vector2.one;
            hRt.offsetMin = Vector2.zero; hRt.offsetMax = new Vector2(-12f, 0f);
        }

        static void BuildMiniMenuDiorama(Transform parent, TMP_FontAsset font)
        {
            TMP_Text lbl = CreateLabel("ArenaTitle", parent, "ROYAL TABLETOP ARENA · 3 LANES", 24f, FontStyles.Bold, TextAlignmentOptions.Top, Color.white, font, outline: true);
            SetAnchorPosSize(lbl.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(600f, 40f));

            GameObject board = CreatePanel("WoodBoard", parent, new Vector2(560f, 340f), MiniVisualMaterials.WoodColor);
            SetAnchorPosSize(board.GetComponent<RectTransform>(), new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(560f, 340f));

            GameObject grass = CreatePanel("GrassBed", board.transform, new Vector2(520f, 300f), MiniVisualMaterials.GrassColor);
            SetAnchorPosSize(grass.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 300f));

            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 155f;
                GameObject lane = CreatePanel($"Lane_{i}", grass.transform, new Vector2(78f, 276f), MiniVisualMaterials.StoneColor);
                SetAnchorPosSize(lane.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(78f, 276f));
            }

            GameObject river = CreatePanel("River", grass.transform, new Vector2(520f, 42f), MiniVisualMaterials.RiverColor);
            SetAnchorPosSize(river.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 42f));

            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 155f;
                GameObject bridge = CreatePanel($"Bridge_{i}", grass.transform, new Vector2(92f, 52f), Color.Lerp(MiniVisualMaterials.WoodColor, Color.white, 0.15f));
                SetAnchorPosSize(bridge.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(92f, 52f));
            }

            GameObject baseB = CreateBeveledPanel("MiniBaseB", grass.transform, MiniVisualMaterials.TeamBColor, HexColor("#111B2E"));
            SetAnchorPosSize(baseB.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(180f, 36f));
            TMP_Text txtB = CreateLabel("TxtB", baseB.transform, "ENEMY BASE · 3000", 16f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, outline: true);
            StretchFull(txtB.rectTransform);

            GameObject baseA = CreateBeveledPanel("MiniBaseA", grass.transform, MiniVisualMaterials.TeamAColor, HexColor("#111B2E"));
            SetAnchorPosSize(baseA.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(180f, 36f));
            TMP_Text txtA = CreateLabel("TxtA", baseA.transform, "YOUR BASE · 3000", 16f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, outline: true);
            StretchFull(txtA.rectTransform);
        }

        static void BuildMenuSettingsModal(
            RectTransform root,
            TMP_FontAsset font,
            out GameObject modal,
            out Slider scaleSlider,
            out TMP_Text scaleLabel,
            out Toggle leftToggle,
            out Toggle shadowsToggle,
            out Button closeBtn)
        {
            modal = CreatePanel("SettingsModalBackdrop", root, Vector2.zero, new Color(0.03f, 0.06f, 0.12f, 0.80f));
            StretchFull(modal.GetComponent<RectTransform>());

            GameObject box = CreateBeveledPanel("SettingsPanel", modal.transform, HexColor("#1B314D"), HexColor("#0A1220"));
            SetAnchorPosSize(box.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 500f));

            TMP_Text hdr = CreateLabel("Hdr", box.transform, "SETTINGS", 36f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, outline: true);
            SetAnchorPosSize(hdr.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -45f), new Vector2(400f, 50f));

            scaleLabel = CreateLabel("ScaleLbl", box.transform, "Board Scale: 0.05 m/sim (0.80 m)", 24f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white, font, outline: false);
            SetAnchorPosSize(scaleLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 115f), new Vector2(580f, 40f));

            scaleSlider = CreateSimpleSlider("RenderScaleSlider", box.transform, new Vector2(0f, 65f), new Vector2(580f, 36f));
            leftToggle = CreateSimpleToggle("LeftHandedToggle", box.transform, "Left-Handed Bottom Bar Layout", new Vector2(0f, -15f), font);
            shadowsToggle = CreateSimpleToggle("ShadowsToggle", box.transform, "Real-Time Tabletop Shadows", new Vector2(0f, -80f), font);

            closeBtn = CreateClashButton("CloseSettings", box.transform, "DONE", HexColor("#1CA3FF"), HexColor("#07468C"), Color.white, 28f, font);
            SetAnchorPosSize(closeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 56f), new Vector2(260f, 70f));
            modal.SetActive(false);
        }

        static void BuildHowToPlayModal(RectTransform root, TMP_FontAsset font, out GameObject modal, out Button closeBtn)
        {
            modal = CreatePanel("HowToPlayModal", root, Vector2.zero, new Color(0.03f, 0.06f, 0.12f, 0.80f));
            StretchFull(modal.GetComponent<RectTransform>());

            GameObject box = CreateBeveledPanel("HowToPanel", modal.transform, HexColor("#1B314D"), HexColor("#0A1220"));
            SetAnchorPosSize(box.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 520f));

            TMP_Text hdr = CreateLabel("Hdr", box.transform, "HOW TO PLAY ARROYALE", 34f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, outline: true);
            SetAnchorPosSize(hdr.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(680f, 48f));

            string bodyText =
                "1. DEPLOY: Energy regenerates automatically (0.5/s, then 1.0/s in the final 60s Surge). Tap or drag any affordable card into your highlighted lanes (s = 1.0 to 6.0).\n\n" +
                "2. COUNTERS: Footman rushes Mortar & Mender. Archer shoots flying Skyraiders. Swarm overwhelms Bulwark & Warlord. Mortar blasts clumped Swarms.\n\n" +
                "3. WINNING: Destroy the Enemy Base (3000 HP) or hold more HP at 03:00! Equal HP triggers Sudden Death (first base damage wins).\n\n" +
                "CONTROLS (FLAT): Drag empty background or right-click to orbit the tabletop; scroll wheel zooms. Tap [DBG] or triple-tap top-right for live sim s vs world coordinates.";
            TMP_Text body = CreateLabel("Body", box.transform, bodyText, 22f, FontStyles.Normal, TextAlignmentOptions.TopLeft, HexColor("#EAF4FF"), font, outline: false);
            SetAnchorPosSize(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(730f, 310f));

            closeBtn = CreateClashButton("CloseHelp", box.transform, "GOT IT!", HexColor("#FFB703"), HexColor("#7A4200"), Color.white, 28f, font);
            SetAnchorPosSize(closeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 54f), new Vector2(280f, 72f));
            modal.SetActive(false);
        }

        static void BuildMatchModals(
            RectTransform root,
            TMP_FontAsset font,
            out GameObject pauseOverlay,
            out Button resumeBtn,
            out Button leftToggleBtn,
            out TMP_Text leftBtnLbl,
            out Button pauseQuitBtn,
            out GameObject helpOverlay,
            out Button helpCloseBtn,
            out GameObject resultOverlay,
            out TMP_Text resTitle,
            out TMP_Text resSub,
            out TMP_Text resStats,
            out Button rematchBtn,
            out Button resMenuBtn)
        {
            // Pause modal
            pauseOverlay = CreatePanel("PauseOverlay", root, Vector2.zero, new Color(0.03f, 0.06f, 0.12f, 0.78f));
            StretchFull(pauseOverlay.GetComponent<RectTransform>());
            GameObject pBox = CreateBeveledPanel("PauseBox", pauseOverlay.transform, HexColor("#1B314D"), HexColor("#09111D"));
            SetAnchorPosSize(pBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 430f));

            TMP_Text pTitle = CreateLabel("PauseTitle", pBox.transform, "MATCH PAUSED", 38f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, outline: true);
            SetAnchorPosSize(pTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(460f, 52f));

            resumeBtn = CreateClashButton("ResumeButton", pBox.transform, "RESUME BATTLE", HexColor("#FFB703"), HexColor("#7A4200"), Color.white, 28f, font);
            SetAnchorPosSize(resumeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 65f), new Vector2(420f, 82f));

            leftToggleBtn = CreateClashButton("LeftHandedButton", pBox.transform, "Left-Handed: OFF", HexColor("#27466B"), HexColor("#0A1320"), Color.white, 24f, font);
            SetAnchorPosSize(leftToggleBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -32f), new Vector2(420f, 68f));
            leftBtnLbl = leftToggleBtn.GetComponentInChildren<TMP_Text>();

            pauseQuitBtn = CreateClashButton("QuitMatchButton", pBox.transform, "FORFEIT TO MENU", HexColor("#E8453C"), HexColor("#7A1914"), Color.white, 24f, font);
            SetAnchorPosSize(pauseQuitBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -124f), new Vector2(420f, 70f));
            pauseOverlay.SetActive(false);

            // In-match Help overlay
            BuildHowToPlayModal(root, font, out helpOverlay, out helpCloseBtn);

            // Result overlay
            resultOverlay = CreatePanel("ResultOverlay", root, Vector2.zero, new Color(0.03f, 0.06f, 0.12f, 0.84f));
            StretchFull(resultOverlay.GetComponent<RectTransform>());
            GameObject rBox = CreateBeveledPanel("ResultBox", resultOverlay.transform, HexColor("#1B314D"), HexColor("#FFD22B"));
            SetAnchorPosSize(rBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 480f));

            resTitle = CreateLabel("ResultTitle", rBox.transform, "VICTORY!", 58f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, outline: true);
            SetAnchorPosSize(resTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(620f, 76f));

            resSub = CreateLabel("ResultSub", rBox.transform, "Enemy base destroyed!", 26f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#CFE6FF"), font, outline: true);
            SetAnchorPosSize(resSub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 82f), new Vector2(640f, 44f));

            resStats = CreateLabel("ResultStats", rBox.transform, "", 24f, FontStyles.Normal, TextAlignmentOptions.Center, Color.white, font, outline: false);
            SetAnchorPosSize(resStats.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(640f, 100f));

            rematchBtn = CreateClashButton("RematchButton", rBox.transform, "REMATCH", HexColor("#FFB703"), HexColor("#7A4200"), Color.white, 30f, font);
            SetAnchorPosSize(rematchBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(-150f, 70f), new Vector2(270f, 86f));

            resMenuBtn = CreateClashButton("ResultMenuButton", rBox.transform, "MAIN MENU", HexColor("#1CA3FF"), HexColor("#07468C"), Color.white, 28f, font);
            SetAnchorPosSize(resMenuBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(150f, 70f), new Vector2(270f, 86f));

            resultOverlay.SetActive(false);
        }

        static Slider CreateSimpleSlider(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(parent, false);
            SetAnchorPosSize(go.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), pos, size);

            GameObject bg = CreatePanel("Bg", go.transform, Vector2.zero, HexColor("#0D1726"));
            StretchFull(bg.GetComponent<RectTransform>());

            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            StretchFull(fillArea.GetComponent<RectTransform>());
            GameObject fill = CreatePanel("Fill", fillArea.transform, Vector2.zero, HexColor("#1CA3FF"));
            StretchFull(fill.GetComponent<RectTransform>());

            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(go.transform, false);
            StretchFull(handleArea.GetComponent<RectTransform>());
            GameObject handle = CreatePanel("Handle", handleArea.transform, new Vector2(28f, 44f), HexColor("#FFD22B"));

            Slider slider = go.GetComponent<Slider>();
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.direction = Slider.Direction.LeftToRight;
            return slider;
        }

        static Toggle CreateSimpleToggle(string name, Transform parent, string caption, Vector2 pos, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Toggle));
            go.transform.SetParent(parent, false);
            SetAnchorPosSize(go.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), pos, new Vector2(580f, 48f));

            GameObject box = CreateBeveledPanel("CheckBox", go.transform, HexColor("#0D1726"), HexColor("#4A6D94"));
            SetAnchorPosSize(box.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(40f, 40f));

            GameObject mark = CreatePanel("Checkmark", box.transform, new Vector2(24f, 24f), HexColor("#22EE66"));
            SetAnchorPosSize(mark.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f));

            TMP_Text lbl = CreateLabel("Label", go.transform, caption, 24f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white, font, outline: false);
            RectTransform lRt = lbl.rectTransform;
            lRt.anchorMin = Vector2.zero; lRt.anchorMax = Vector2.one;
            lRt.offsetMin = new Vector2(62f, 0f); lRt.offsetMax = Vector2.zero;

            Toggle toggle = go.GetComponent<Toggle>();
            toggle.targetGraphic = box.GetComponent<Image>();
            toggle.graphic = mark.GetComponent<Image>();
            return toggle;
        }

        static void CreateBackgroundStripes(Transform parent)
        {
            for (int i = -4; i <= 4; i++)
            {
                GameObject stripe = CreatePanel($"Stripe_{i}", parent, new Vector2(2600f, 95f), new Color(1f, 1f, 1f, 0.03f));
                RectTransform rt = stripe.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(0f, i * 210f);
                rt.localRotation = Quaternion.Euler(0f, 0f, 26f);
                stripe.GetComponent<Image>().raycastTarget = false;
            }
        }

        internal static GameObject CreateBeveledPanel(string name, Transform parent, Color fill, Color border)
        {
            var outer = CreatePanel(name, parent, new Vector2(100f, 100f), fill);
            var ol = outer.AddComponent<Outline>();
            ol.effectColor = border;
            ol.effectDistance = new Vector2(3f, -3f);
            return outer;
        }

        internal static Button CreateClashButton(
            string name,
            Transform parent,
            string caption,
            Color fillColor,
            Color borderColor,
            Color textColor,
            float fontSize,
            TMP_FontAsset font)
        {
            GameObject go = CreateBeveledPanel(name, parent, fillColor, borderColor);
            var btn = go.AddComponent<Button>();

            TMP_Text label = CreateLabel("Label", go.transform, caption, fontSize, FontStyles.Bold, TextAlignmentOptions.Center, textColor, font, outline: true);
            StretchFull(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(10f, 6f);
            label.rectTransform.offsetMax = new Vector2(-10f, -6f);
            return btn;
        }

        internal static GameObject CreatePanel(string name, Transform parent, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            go.GetComponent<RectTransform>().sizeDelta = size;
            return go;
        }

        internal static TMP_Text CreateLabel(
            string name,
            Transform parent,
            string text,
            float fontSize,
            FontStyles style,
            TextAlignmentOptions alignment,
            Color color,
            TMP_FontAsset font,
            bool outline)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = alignment;
            tmp.color = color;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            if (font != null)
            {
                tmp.font = font;
                if (font.material != null)
                {
                    tmp.fontSharedMaterial = font.material;
                }
            }

            if (outline)
            {
                var ol = go.AddComponent<Outline>();
                ol.effectColor = new Color(0.035f, 0.06f, 0.12f, 0.95f);
                ol.effectDistance = new Vector2(2f, -2f);
            }

            return tmp;
        }

        static Canvas CreateScreenCanvas(string name)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        internal static void CreateEventSystem()
        {
            var esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            esGo.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        internal static TMP_FontAsset LoadDefaultFont()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            if (font == null && TMP_Settings.instance != null)
            {
                font = TMP_Settings.defaultFontAsset;
            }
            return font;
        }

        internal static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        internal static void SetAnchorPosSize(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static void AssignField(UnityEngine.Object target, string fieldName, UnityEngine.Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        internal static void EnsureFolder(string parent, string child)
        {
            string full = $"{parent}/{child}";
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        internal static Color HexColor(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }
    }
}

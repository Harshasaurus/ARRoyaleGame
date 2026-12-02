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
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Lanefront.App.Editor
{
    /// <summary>Idempotent scene builder creating Clash Royale-styled MainMenu and Match_Flat matching arroyale_clash_ui_design.html 1-to-1.</summary>
    public static class M2ProjectSetup
    {
        const string ScenesDir = "Assets/_Project/Scenes";
        const string MatchConfigPath = "Assets/_Project/Data/MatchConfig.asset";

        static ClashUiSkinGenerator.UiSkinPack _cachedSkin;
        static UiAudioPack _cachedAudioPack;

        internal static ClashUiSkinGenerator.UiSkinPack Skin
        {
            get
            {
                if (_cachedSkin == null || _cachedSkin.ButtonGold == null)
                {
                    _cachedSkin = ClashUiSkinGenerator.EnsureSkinPack();
                }

                return _cachedSkin;
            }
        }

        internal static UiAudioPack AudioPack
        {
            get
            {
                if (_cachedAudioPack == null || _cachedAudioPack.BattleStart == null)
                {
                    _cachedAudioPack = ClashUiAudioGenerator.EnsureAudioPack();
                }

                return _cachedAudioPack;
            }
        }

        [MenuItem("Lanefront/Setup M2 Scenes (MainMenu + Match_Flat)")]
        public static void RunFromMenu()
        {
            BuildScenes();
        }

        /// <summary>Batch-mode entrypoint invoked via Unity CLI to build MainMenu + Match_Flat scenes.</summary>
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
            _cachedSkin = ClashUiSkinGenerator.EnsureSkinPack();
            _cachedAudioPack = ClashUiAudioGenerator.EnsureAudioPack();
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
            Debug.Log("[M2ProjectSetup] MainMenu & Match_Flat built 1-to-1 with Clash UI reference.");
        }

        static void BuildMainMenuScene(string scenePath, TMP_FontAsset font)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = HexColor("#0B203B");
            camGo.tag = "MainCamera";
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            CreateEventSystem();

            Canvas canvas = CreateScreenCanvas("MenuCanvas");
            RectTransform root = canvas.GetComponent<RectTransform>();

            // 1. Quilted Royal-Blue Diamond Background + Radial Vignette Spotlight
            var bgGo = new GameObject("QuiltedBackdrop", typeof(RectTransform), typeof(RawImage));
            bgGo.transform.SetParent(root, false);
            StretchFull(bgGo.GetComponent<RectTransform>());
            var rawBg = bgGo.GetComponent<RawImage>();
            rawBg.texture = Skin.QuiltedBgTex;
            rawBg.uvRect = new Rect(0f, 0f, 8.2f, 4.6f);
            rawBg.raycastTarget = false;

            var vigGo = new GameObject("SpotlightVignette", typeof(RectTransform), typeof(Image));
            vigGo.transform.SetParent(root, false);
            StretchFull(vigGo.GetComponent<RectTransform>());
            Image vigImg = vigGo.GetComponent<Image>();
            vigImg.sprite = Skin.RadialSpotlight;
            vigImg.raycastTarget = false;

            // 2. Top Header Row matching Image 1 proportions cleanly
            GameObject topRow = CreatePanel("TopBarRow", root, Vector2.zero, Color.clear);
            RectTransform topRt = topRow.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = new Vector2(0f, -20f);
            topRt.sizeDelta = new Vector2(-72f, 88f);
            topRow.GetComponent<Image>().raycastTarget = false;

            GameObject crestPill = CreateBeveledPanel("BrandPill", topRt, Skin.PanelNavy);
            SetAnchorPosSize(crestPill.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(226f, 0f), new Vector2(452f, 84f));
            GameObject shieldBox = CreateBeveledPanel("CrestIconBox", crestPill.transform, Skin.ButtonBlue);
            SetAnchorPosSize(shieldBox.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(46f, 0f), new Vector2(58f, 58f));
            AddIconChild(shieldBox.transform, Skin.IconShield, 38f);

            TMP_Text title = CreateLabel("TitleLabel", crestPill.transform, "ARRoyale", 28f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white, font, Skin.MediumFontMat);
            SetAnchorPosSize(title.rectTransform, new Vector2(0f, 0.68f), new Vector2(262f, 0f), new Vector2(345f, 36f));
            TMP_Text subtitle = CreateLabel("SubtitleLabel", crestPill.transform, "Tabletop AR Arena · 3 Lanes", 20f, FontStyles.Bold, TextAlignmentOptions.Left, HexColor("#7EC8FF"), font, null);
            SetAnchorPosSize(subtitle.rectTransform, new Vector2(0f, 0.28f), new Vector2(262f, 0f), new Vector2(345f, 28f));

            // Center Gold-Bordered Mat Ribbon (exact width & gold border matching Image 1)
            Button matRibbonBtn = CreateAnimatedButton("MatRibbonButton", topRt, "", Skin.RibbonGold, Color.white, 20f, font, null, UiAnimPreset.ButtonPress);
            SetAnchorPosSize(matRibbonBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(55f, 0f), new Vector2(735f, 64f));
            GameObject matTag = CreateBeveledPanel("MatTag", matRibbonBtn.transform, Skin.ButtonGold);
            SetAnchorPosSize(matTag.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(70f, 0f), new Vector2(108f, 38f));
            TMP_Text matTagLbl = CreateLabel("MatTagLbl", matTag.transform, "MAT A4", 18f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#2E1900"), font, null);
            StretchFull(matTagLbl.rectTransform);
            TMP_Text matTxt = CreateLabel("MatBannerText", matRibbonBtn.transform, "Battle Mat Ready — Tap to Scan Table", 22f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white, font, Skin.MediumFontMat);
            SetAnchorPosSize(matTxt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(58f, 0f), new Vector2(560f, 40f));

            Button partyTopBtn = CreateIconSquareButton("PartyTopButton", topRt, Skin.ButtonNavy, Skin.IconParty, new Vector2(-104f, 0f), 72f);
            Button settingsBtn = CreateIconSquareButton("SettingsButton", topRt, Skin.ButtonNavy, Skin.IconMenu, new Vector2(-20f, 0f), 72f);

            // 3. Centerpiece: Balanced 2-Column Composition Matching Image 1 Exact Alignment
            GameObject dioramaCard = CreateBeveledPanel("ArenaShowcasePanel", root, Skin.PanelNavy);
            SetAnchorPosSize(dioramaCard.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(-435f, 28f), new Vector2(820f, 540f));
            BuildMiniMenuDiorama(dioramaCard.transform, font);

            GameObject rightCol = CreatePanel("RightActionColumn", root, Vector2.zero, Color.clear);
            RectTransform actRt = rightCol.GetComponent<RectTransform>();
            SetAnchorPosSize(actRt, new Vector2(0.5f, 0.5f), new Vector2(445f, 28f), new Vector2(830f, 540f));
            rightCol.GetComponent<Image>().raycastTarget = false;

            // Row 1: Primary Gold "Battle" + Sky-Blue "AR Duel!" (crisp SDF thick-outlined display typography + pulse anim)
            Button playAiBtn = CreateAnimatedButton("PlayVsAiButton", actRt, "", Skin.ButtonGold, Color.white, 52f, font, Skin.DisplayFontMat, UiAnimPreset.PrimaryCtaPulse, 0f);
            SetAnchorPosSize(playAiBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(-208f, 88f), new Vector2(396f, 180f));
            TMP_Text playTitle = CreateLabel("Label", playAiBtn.transform, "Battle", 56f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.DisplayFontMat);
            SetAnchorPosSize(playTitle.rectTransform, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(360f, 76f));
            TMP_Text playSub = CreateLabel("PlaySub", playAiBtn.transform, "Play vs AI (Flat 3D)", 22f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#5B2E00"), font, null);
            SetAnchorPosSize(playSub.rectTransform, new Vector2(0.5f, 0.22f), Vector2.zero, new Vector2(360f, 34f));

            Button arBtn = CreateAnimatedButton("OpenMatchArButton", actRt, "", Skin.ButtonBlue, Color.white, 52f, font, Skin.DisplayFontMat, UiAnimPreset.PrimaryCtaPulse, 1.5f);
            SetAnchorPosSize(arBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(208f, 88f), new Vector2(396f, 180f));
            TMP_Text arTitle = CreateLabel("Label", arBtn.transform, "AR Duel!", 54f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.DisplayFontMat);
            SetAnchorPosSize(arTitle.rectTransform, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(360f, 76f));
            TMP_Text arSub = CreateLabel("ArSub", arBtn.transform, "Tabletop AR Camera", 22f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#032D5E"), font, null);
            SetAnchorPosSize(arSub.rectTransform, new Vector2(0.5f, 0.22f), Vector2.zero, new Vector2(360f, 34f));

            // Row 2: Exact 3 Semi-Transparent Cyan-Bordered Feature Cards
            Button deckCardBtn = CreateFeatureSlotCard("DeckFeatureCard", actRt, new Vector2(-276f, -110f), Skin.IconCards, "8-Card Deck", "3.75 Avg", font);
            Button matCardBtn = CreateFeatureSlotCard("MatFeatureCard", actRt, new Vector2(0f, -110f), Skin.IconDoc, "Battle Mat", "Print A4 PDF", font);
            Button howToBtn = CreateFeatureSlotCard("HowToPlayButton", actRt, new Vector2(276f, -110f), Skin.IconTutorial, "Tutorial", "5-Step Guide", font);

            // 4. Bottom Metallic Slate 5-Tab Navigation Dock
            GameObject dock = CreateBeveledPanel("BottomSlateDock", root, Skin.DockBar);
            RectTransform dockRt = dock.GetComponent<RectTransform>();
            dockRt.anchorMin = new Vector2(0f, 0f);
            dockRt.anchorMax = new Vector2(1f, 0f);
            dockRt.pivot = new Vector2(0.5f, 0f);
            dockRt.anchoredPosition = Vector2.zero;
            dockRt.sizeDelta = new Vector2(0f, 112f);

            Button matDockBtn = CreateDockTabButton("DockTab_Mat", dockRt, 0.00f, 0.19f, Skin.IconDoc, "Mat", false, font);
            AddDockDivider(dockRt, 0.19f);
            Button cardsDockBtn = CreateDockTabButton("DockTab_Cards", dockRt, 0.19f, 0.375f, Skin.IconCards, "Cards", false, font);
            Button battleDockBtn = CreateDockTabButton("DockTab_Battle", dockRt, 0.375f, 0.625f, Skin.IconSwords, "Battle", true, font);
            Button partyDockBtn = CreateDockTabButton("DockTab_Party", dockRt, 0.625f, 0.81f, Skin.IconShield, "Party", false, font);
            AddDockDivider(dockRt, 0.81f);
            Button settingsDockBtn = CreateDockTabButton("DockTab_Settings", dockRt, 0.81f, 1.00f, Skin.IconGear, "Settings", false, font);

            // 5. Modals (Settings also houses AI Difficulty + SFX Volume so Home Screen stays clean and 1-to-1 with Image 1!)
            BuildMenuSettingsModal(root, font,
                out GameObject settingsModal, out Button diffBtn, out TMP_Text diffLabel,
                out Slider sfxSlider, out TMP_Text sfxLbl,
                out Slider scaleSlider, out TMP_Text scaleLbl, out Toggle leftToggle, out Toggle shadowsToggle, out Button settingsCloseBtn);
            BuildHowToPlayModal(root, font, out GameObject howToModal, out Button howToCloseBtn);
            BuildDeckShowcaseModal(root, font, out GameObject deckModal, out Button deckCloseBtn);
            BuildPartyInfoModal(root, font, out GameObject partyModal, out Button partyCloseBtn);

            var view = canvas.gameObject.AddComponent<MainMenuView>();
            view.AssignGeneratedReferences(
                title, subtitle, playAiBtn, arBtn, diffBtn, diffLabel, settingsBtn, howToBtn,
                settingsModal, scaleSlider, scaleLbl, leftToggle, shadowsToggle, settingsCloseBtn,
                howToModal, howToCloseBtn);
            view.AssignDockAndModalReferences(
                matRibbonBtn, matCardBtn, matDockBtn, deckCardBtn, cardsDockBtn, battleDockBtn,
                partyTopBtn, partyDockBtn, settingsDockBtn, deckModal, deckCloseBtn, partyModal, partyCloseBtn);
            view.AssignAudioReferences(AudioPack, sfxSlider, sfxLbl);

            var controller = new GameObject("MainMenuController").AddComponent<MainMenuController>();
            AssignField(controller, "_view", view);

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        static Button CreateIconSquareButton(string name, RectTransform parent, Sprite bg, Sprite icon, Vector2 anchoredRightOffset, float size)
        {
            GameObject go = CreateBeveledPanel(name, parent, bg);
            SetAnchorPosSize(go.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), anchoredRightOffset, new Vector2(size, size));
            var btn = go.AddComponent<Button>();
            go.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ButtonPress);
            AddIconChild(go.transform, icon, size * 0.56f);
            return btn;
        }

        static Button CreateFeatureSlotCard(string name, RectTransform parent, Vector2 offset, Sprite icon, string titleText, string subText, TMP_FontAsset font)
        {
            GameObject go = CreateBeveledPanel(name, parent, Skin.FeatureCard);
            SetAnchorPosSize(go.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), offset, new Vector2(262f, 162f));
            var btn = go.AddComponent<Button>();
            go.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.FeatureCardHover);

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(go.transform, false);
            Image iconImg = iconGo.GetComponent<Image>();
            iconImg.sprite = icon;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            SetAnchorPosSize(iconGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.71f), Vector2.zero, new Vector2(48f, 48f));

            TMP_Text tLbl = CreateLabel("Title", go.transform, titleText, 23f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.MediumFontMat);
            SetAnchorPosSize(tLbl.rectTransform, new Vector2(0.5f, 0.37f), Vector2.zero, new Vector2(240f, 34f));

            TMP_Text sLbl = CreateLabel("Subtitle", go.transform, subText, 19f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#8ECBFF"), font, null);
            SetAnchorPosSize(sLbl.rectTransform, new Vector2(0.5f, 0.16f), Vector2.zero, new Vector2(240f, 28f));
            return btn;
        }

        static Button CreateDockTabButton(string name, RectTransform dockRt, float minX, float maxX, Sprite icon, string caption, bool isActive, TMP_FontAsset font)
        {
            GameObject go = isActive
                ? CreateBeveledPanel(name, dockRt, Skin.DockTabActive)
                : CreatePanel(name, dockRt, Vector2.zero, new Color(1f, 1f, 1f, 0.01f));

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(minX, 0f);
            rt.anchorMax = new Vector2(maxX, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = isActive ? new Vector2(0f, 24f) : Vector2.zero;

            var btn = go.AddComponent<Button>();
            go.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.DockTabBounce);

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(go.transform, false);
            Image iconImg = iconGo.GetComponent<Image>();
            iconImg.sprite = icon;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            SetAnchorPosSize(iconGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.65f), Vector2.zero, new Vector2(isActive ? 54f : 42f, isActive ? 54f : 42f));
            if (isActive)
            {
                iconGo.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.IdleFloat, 0.5f);
            }

            TMP_Text lbl = CreateLabel("Label", go.transform, caption, isActive ? 25f : 20f, FontStyles.Bold, TextAlignmentOptions.Center,
                isActive ? Color.white : HexColor("#CBD5E1"), font, isActive ? Skin.MediumFontMat : null);
            SetAnchorPosSize(lbl.rectTransform, new Vector2(0.5f, 0.22f), Vector2.zero, new Vector2(220f, 34f));
            return btn;
        }

        static void AddDockDivider(RectTransform dockRt, float xAnchor)
        {
            GameObject div = CreatePanel($"Div_{xAnchor:0.00}", dockRt, new Vector2(2f, 0f), new Color(0f, 0f, 0f, 0.35f));
            RectTransform rt = div.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(xAnchor, 0.1f);
            rt.anchorMax = new Vector2(xAnchor, 0.9f);
            rt.sizeDelta = new Vector2(2f, 0f);
            div.GetComponent<Image>().raycastTarget = false;
        }

        static void AddIconChild(Transform parent, Sprite sprite, float size)
        {
            var go = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            SetAnchorPosSize(go.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
        }

        static void BuildMatchFlatScene(string scenePath, TMP_FontAsset font)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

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

            // 1. TOP EDGE BAR
            GameObject topBar = CreateBeveledPanel("TopEdgeBar", root, Skin.PanelDark, new Color(1f, 1f, 1f, 0.90f));
            RectTransform topRt = topBar.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = Vector2.zero;
            topRt.sizeDelta = new Vector2(0f, 90f);

            Button pauseBtn = CreateAnimatedButton("PauseButton", topRt, "||", Skin.ButtonNavy, Color.white, 28f, font, Skin.MediumFontMat);
            SetAnchorPosSize(pauseBtn.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(56f, 0f), new Vector2(74f, 66f));

            CreateBaseBarWidget("EnemyBaseBar", topRt, new Vector2(0f, 0.5f), new Vector2(285f, 0f), new Vector2(350f, 48f),
                "ENEMY", MiniVisualMaterials.TeamBColor, font, out Image enemyFill, out TMP_Text enemyHpLbl);

            GameObject timerBox = CreateBeveledPanel("TimerPill", topRt, Skin.PanelNavy);
            SetAnchorPosSize(timerBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(204f, 68f));
            TMP_Text timerLbl = CreateLabel("TimerLabel", timerBox.transform, "03:00", 36f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.MediumFontMat);
            StretchFull(timerLbl.rectTransform);

            GameObject surgeBadge = CreateBeveledPanel("SurgeBadge", topRt, Skin.ButtonRed, HexColor("#D946EF"));
            SetAnchorPosSize(surgeBadge.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(195f, 0f), new Vector2(162f, 54f));
            surgeBadge.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.PrimaryCtaPulse);
            TMP_Text surgeLbl = CreateLabel("SurgeText", surgeBadge.transform, "2x ENERGY!", 22f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFE66D"), font, Skin.MediumFontMat);
            StretchFull(surgeLbl.rectTransform);
            surgeBadge.SetActive(false);

            Button resetCamBtn = CreateAnimatedButton("ResetCamButton", topRt, "CAM", Skin.ButtonNavy, Color.white, 20f, font, Skin.MediumFontMat);
            SetAnchorPosSize(resetCamBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-216f, 0f), new Vector2(78f, 66f));

            Button dbgBtn = CreateAnimatedButton("DebugButton", topRt, "DBG", Skin.ButtonNavy, HexColor("#99E6FF"), 20f, font, Skin.MediumFontMat);
            SetAnchorPosSize(dbgBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-130f, 0f), new Vector2(78f, 66f));

            Button helpBtn = CreateAnimatedButton("HelpButton", topRt, "?", Skin.ButtonBlue, Color.white, 28f, font, Skin.MediumFontMat);
            SetAnchorPosSize(helpBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-48f, 0f), new Vector2(70f, 66f));

            // 2. BOTTOM EDGE BAR
            GameObject bottomBar = CreateBeveledPanel("BottomEdgeBar", root, Skin.PanelDark, new Color(1f, 1f, 1f, 0.92f));
            RectTransform botRt = bottomBar.GetComponent<RectTransform>();
            botRt.anchorMin = new Vector2(0f, 0f);
            botRt.anchorMax = new Vector2(1f, 0f);
            botRt.pivot = new Vector2(0.5f, 0f);
            botRt.anchoredPosition = Vector2.zero;
            botRt.sizeDelta = new Vector2(0f, 180f);

            var energySection = new GameObject("EnergyAndBaseSection", typeof(RectTransform));
            energySection.transform.SetParent(botRt, false);
            RectTransform eSecRt = energySection.GetComponent<RectTransform>();
            eSecRt.anchorMin = new Vector2(0f, 0f);
            eSecRt.anchorMax = new Vector2(0.33f, 1f);
            eSecRt.offsetMin = Vector2.zero;
            eSecRt.offsetMax = Vector2.zero;

            GameObject leftPanel = CreateBeveledPanel("EnergyDockCard", eSecRt, Skin.PanelNavy);
            RectTransform lpRt = leftPanel.GetComponent<RectTransform>();
            lpRt.anchorMin = Vector2.zero;
            lpRt.anchorMax = Vector2.one;
            lpRt.offsetMin = new Vector2(14f, 12f);
            lpRt.offsetMax = new Vector2(-8f, -12f);

            CreateBaseBarWidget("OwnBaseBar", lpRt, new Vector2(0.5f, 0.72f), Vector2.zero, new Vector2(540f, 44f),
                "MY BASE", MiniVisualMaterials.TeamAColor, font, out Image ownFill, out TMP_Text ownHpLbl);

            GameObject eBarBg = CreateBeveledPanel("EnergyBarBg", lpRt, Skin.PanelDark);
            SetAnchorPosSize(eBarBg.GetComponent<RectTransform>(), new Vector2(0.57f, 0.27f), Vector2.zero, new Vector2(448f, 44f));

            Image[] energySegs = new Image[10];
            for (int s = 0; s < 10; s++)
            {
                Color segColor = s < 5 ? HexColor("#B66CFF") : HexColor("#1D2433");
                GameObject segGo = CreatePanel($"Seg_{s}", eBarBg.transform, Vector2.zero, segColor);
                Image segImg = segGo.GetComponent<Image>();
                segImg.sprite = Skin.BarFill;
                segImg.type = Image.Type.Sliced;
                RectTransform sRt = segGo.GetComponent<RectTransform>();
                float minX = 0.025f + s * 0.095f;
                sRt.anchorMin = new Vector2(minX, 0.16f);
                sRt.anchorMax = new Vector2(minX + 0.086f, 0.84f);
                sRt.offsetMin = Vector2.zero;
                sRt.offsetMax = Vector2.zero;
                energySegs[s] = segImg;
            }

            var orbGo = new GameObject("ElixirOrb", typeof(RectTransform), typeof(Image));
            orbGo.transform.SetParent(lpRt, false);
            Image orbImg = orbGo.GetComponent<Image>();
            orbImg.sprite = Skin.ElixirOrb;
            orbImg.preserveAspect = true;
            SetAnchorPosSize(orbGo.GetComponent<RectTransform>(), new Vector2(0.11f, 0.27f), Vector2.zero, new Vector2(74f, 74f));
            TMP_Text energyNumLbl = CreateLabel("EnergyNumLabel", orbGo.transform, "5", 34f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.MediumFontMat);
            StretchFull(energyNumLbl.rectTransform);
            energyNumLbl.rectTransform.offsetMin = new Vector2(0f, 2f);
            energyNumLbl.rectTransform.offsetMax = Vector2.zero;

            var handSection = new GameObject("HandDockSection", typeof(RectTransform));
            handSection.transform.SetParent(botRt, false);
            RectTransform handRt = handSection.GetComponent<RectTransform>();
            handRt.anchorMin = new Vector2(0.33f, 0f);
            handRt.anchorMax = new Vector2(1f, 1f);
            handRt.offsetMin = Vector2.zero;
            handRt.offsetMax = Vector2.zero;

            CardSlotView[] cardSlots = new CardSlotView[4];
            for (int c = 0; c < 4; c++)
            {
                cardSlots[c] = CreateCardSlot($"CardSlot_{c}", handRt, c, new Vector2(-340f + c * 206f, 4f), font);
            }

            GameObject nextPanel = CreateBeveledPanel("NextCardPreview", handRt, Skin.PanelNavy);
            SetAnchorPosSize(nextPanel.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(510f, 0f), new Vector2(174f, 128f));
            TMP_Text nextHeader = CreateLabel("NextTitle", nextPanel.transform, "NEXT", 18f, FontStyles.Bold, TextAlignmentOptions.Top, HexColor("#9BC5FF"), font, Skin.MediumFontMat);
            SetAnchorPosSize(nextHeader.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(150f, 26f));
            GameObject nextSwatch = CreateBeveledPanel("NextColorSwatch", nextPanel.transform, Skin.BarFill, HexColor("#2E7DFF"));
            SetAnchorPosSize(nextSwatch.GetComponent<RectTransform>(), new Vector2(0.5f, 0.36f), Vector2.zero, new Vector2(146f, 72f));
            TMP_Text nextLbl = CreateLabel("NextCardLabel", nextSwatch.transform, "2  Footman", 20f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.MediumFontMat);
            StretchFull(nextLbl.rectTransform);

            // 3. TRANSIENT BANNERS & DEBUG PANEL
            GameObject countdownBanner = CreateBeveledPanel("CountdownBanner", root, Skin.PanelNavy);
            SetAnchorPosSize(countdownBanner.GetComponent<RectTransform>(), new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(230f, 168f));
            countdownBanner.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);
            TMP_Text countdownLbl = CreateLabel("CountdownLabel", countdownBanner.transform, "3", 98f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, Skin.DisplayFontMat);
            StretchFull(countdownLbl.rectTransform);
            countdownBanner.SetActive(false);

            GameObject toastBanner = CreateBeveledPanel("ToastBanner", root, Skin.ButtonRed);
            SetAnchorPosSize(toastBanner.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -126f), new Vector2(540f, 58f));
            toastBanner.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);
            TMP_Text toastLbl = CreateLabel("ToastLabel", toastBanner.transform, "", 24f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.MediumFontMat);
            StretchFull(toastLbl.rectTransform);
            toastBanner.SetActive(false);

            GameObject debugPanel = CreateBeveledPanel("DebugOverlayPanel", root, Skin.PanelDark, new Color(1f, 1f, 1f, 0.88f));
            SetAnchorPosSize(debugPanel.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(342f, -154f), new Vector2(648f, 114f));
            TMP_Text debugMetricsLbl = CreateLabel("DebugMetrics", debugPanel.transform, "FPS: 60  Tick: 0", 18f, FontStyles.Normal, TextAlignmentOptions.TopLeft, HexColor("#8BF0FF"), font, null);
            RectTransform dRt = debugMetricsLbl.rectTransform;
            dRt.anchorMin = Vector2.zero; dRt.anchorMax = Vector2.one;
            dRt.offsetMin = new Vector2(14f, 10f); dRt.offsetMax = new Vector2(-14f, -10f);
            debugPanel.SetActive(false);

            // 4. PAUSE, HELP & RESULT MODALS
            BuildMatchModals(root, font,
                out GameObject pauseOverlay, out Button resumeBtn, out Button leftToggleBtn, out TMP_Text leftBtnLbl, out Button pauseQuitBtn,
                out GameObject helpOverlay, out Button helpCloseBtn,
                out GameObject resultOverlay, out TMP_Text resTitle, out TMP_Text resSub, out TMP_Text resStats, out Button rematchBtn, out Button resMenuBtn);

            var hudView = canvas.gameObject.AddComponent<MatchHudView>();
            hudView.SetTopBarContainer(topBar);
            hudView.SetAudioPack(AudioPack);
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
            string[] defaultNames = { "Footman", "Archer", "Swarm", "Bulwark" };
            string[] defaultCosts = { "2", "3", "3", "5" };
            string previewName = slotIndex < defaultNames.Length ? defaultNames[slotIndex] : "Footman";
            string previewCost = slotIndex < defaultCosts.Length ? defaultCosts[slotIndex] : "2";

            GameObject cardGo = CreateBeveledPanel(name, parent, Skin.CardFrame);
            SetAnchorPosSize(cardGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), offset, new Vector2(186f, 142f));
            Image frameImg = cardGo.GetComponent<Image>();

            GameObject portrait = CreateBeveledPanel("PortraitBg", cardGo.transform, Skin.BarFill, HexColor("#121B2B"));
            RectTransform pRt = portrait.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.08f, 0.30f);
            pRt.anchorMax = new Vector2(0.92f, 0.92f);
            pRt.offsetMin = Vector2.zero; pRt.offsetMax = Vector2.zero;
            Image portraitImg = portrait.GetComponent<Image>();

            var iconGo = new GameObject("UnitIcon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(portrait.transform, false);
            StretchFull(iconGo.GetComponent<RectTransform>());
            Image iconImg = iconGo.GetComponent<Image>();
            iconImg.preserveAspect = false;
            iconImg.raycastTarget = false;
            if (Skin.CardIcons != null && slotIndex < Skin.CardIcons.Length)
            {
                iconImg.sprite = Skin.CardIcons[slotIndex];
            }

            TMP_Text nameLbl = CreateLabel("Name", cardGo.transform, previewName, 19f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#141B29"), font, null);
            RectTransform nRt = nameLbl.rectTransform;
            nRt.anchorMin = new Vector2(0.05f, 0.09f);
            nRt.anchorMax = new Vector2(0.95f, 0.30f);
            nRt.offsetMin = Vector2.zero; nRt.offsetMax = Vector2.zero;

            GameObject dimGo = CreatePanel("DimOverlay", cardGo.transform, Vector2.zero, new Color(0.05f, 0.08f, 0.14f, 0.55f));
            StretchFull(dimGo.GetComponent<RectTransform>());
            dimGo.SetActive(false);
            Image dimImg = dimGo.GetComponent<Image>();
            dimImg.raycastTarget = false;

            GameObject progGo = CreatePanel("ProgressBar", cardGo.transform, Vector2.zero, new Color(0.714f, 0.424f, 1.0f, 0.92f));
            RectTransform prRt = progGo.GetComponent<RectTransform>();
            prRt.anchorMin = new Vector2(0.10f, 0.04f);
            prRt.anchorMax = new Vector2(0.90f, 0.09f);
            prRt.offsetMin = Vector2.zero; prRt.offsetMax = Vector2.zero;
            progGo.SetActive(false);
            Image progImg = progGo.GetComponent<Image>();
            progImg.sprite = Skin.BarFill;
            progImg.type = Image.Type.Sliced;
            progImg.raycastTarget = false;

            CreateElixirBadge(cardGo.transform, new Vector2(20f, -18f), 54f, previewCost, 25f, font, out Image badgeImg, out TMP_Text costLbl);

            var slotView = cardGo.AddComponent<CardSlotView>();
            slotView.InitializeReferences(slotIndex, frameImg, portraitImg, dimImg, progImg, badgeImg, costLbl, nameLbl);
            slotView.SetIconImage(iconImg);
            return slotView;
        }

        static void CreateElixirBadge(
            Transform parent,
            Vector2 topLeftOffset,
            float size,
            string costText,
            float fontSize,
            TMP_FontAsset font,
            out Image badgeImg,
            out TMP_Text costLbl)
        {
            var badgeGo = new GameObject("CostBadge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(parent, false);
            SetAnchorPosSize(badgeGo.GetComponent<RectTransform>(), new Vector2(0f, 1f), topLeftOffset, new Vector2(size, size));
            badgeImg = badgeGo.GetComponent<Image>();
            badgeImg.sprite = Skin.ElixirOrb;
            badgeImg.preserveAspect = true;
            badgeImg.raycastTarget = false;

            costLbl = CreateLabel("CostLabel", badgeGo.transform, costText, fontSize, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.MediumFontMat);
            costLbl.textWrappingMode = TextWrappingModes.NoWrap;
            costLbl.overflowMode = TextOverflowModes.Overflow;
            costLbl.margin = Vector4.zero;
            costLbl.raycastTarget = false;
            SetAnchorPosSize(costLbl.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(size, size));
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
            GameObject container = CreateBeveledPanel(name, parent, Skin.PanelDark);
            SetAnchorPosSize(container.GetComponent<RectTransform>(), anchor, pos, size);

            GameObject fillGo = CreatePanel("Fill", container.transform, Vector2.zero, fillColor);
            RectTransform fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
            fRt.offsetMin = new Vector2(5f, 5f); fRt.offsetMax = new Vector2(-5f, -5f);
            fillImage = fillGo.GetComponent<Image>();
            fillImage.sprite = Skin.BarFill;
            fillImage.type = Image.Type.Sliced;

            TMP_Text titleLbl = CreateLabel("TeamLabel", container.transform, teamTitle, 19f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white, font, Skin.MediumFontMat);
            RectTransform tRt = titleLbl.rectTransform;
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = new Vector2(0.55f, 1f);
            tRt.offsetMin = new Vector2(14f, 0f); tRt.offsetMax = Vector2.zero;

            hpLabel = CreateLabel("HpValue", container.transform, "3000", 22f, FontStyles.Bold, TextAlignmentOptions.Right, Color.white, font, Skin.MediumFontMat);
            RectTransform hRt = hpLabel.rectTransform;
            hRt.anchorMin = new Vector2(0.45f, 0f); hRt.anchorMax = Vector2.one;
            hRt.offsetMin = Vector2.zero; hRt.offsetMax = new Vector2(-14f, 0f);
        }

        static void BuildMiniMenuDiorama(Transform parent, TMP_FontAsset font)
        {
            var arenaGo = new GameObject("ArenaGraphic", typeof(RectTransform), typeof(Image));
            arenaGo.transform.SetParent(parent, false);
            Image arenaImg = arenaGo.GetComponent<Image>();
            arenaImg.sprite = Skin.ArenaDiorama;
            arenaImg.preserveAspect = true;
            arenaImg.raycastTarget = false;
            SetAnchorPosSize(arenaGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(720f, 410f));

            GameObject baseB = CreateBeveledPanel("MiniBaseB", parent, Skin.ButtonRed);
            SetAnchorPosSize(baseB.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 194f), new Vector2(256f, 52f));
            baseB.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.IdleFloat, 0f);
            TMP_Text txtB = CreateLabel("TxtB", baseB.transform, "BASE B · 3000", 23f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.MediumFontMat);
            StretchFull(txtB.rectTransform);
            txtB.rectTransform.offsetMin = new Vector2(14f, 4f);
            txtB.rectTransform.offsetMax = new Vector2(-14f, -6f);

            GameObject baseA = CreateBeveledPanel("MiniBaseA", parent, Skin.ButtonBlue);
            SetAnchorPosSize(baseA.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -126f), new Vector2(256f, 52f));
            baseA.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.IdleFloat, 1.4f);
            TMP_Text txtA = CreateLabel("TxtA", baseA.transform, "BASE A · 3000", 23f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.MediumFontMat);
            StretchFull(txtA.rectTransform);
            txtA.rectTransform.offsetMin = new Vector2(14f, 4f);
            txtA.rectTransform.offsetMax = new Vector2(-14f, -6f);

            TMP_Text arenaName = CreateLabel("ArenaNameLabel", parent, "Tabletop Arena 1", 26f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white, font, Skin.MediumFontMat);
            SetAnchorPosSize(arenaName.rectTransform, new Vector2(0f, 0f), new Vector2(185f, 36f), new Vector2(300f, 42f));

            GameObject deckBadge = CreateBeveledPanel("ArenaDeckBadge", parent, Skin.PanelDark);
            SetAnchorPosSize(deckBadge.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-190f, 36f), new Vector2(330f, 46f));
            TMP_Text deckTxt = CreateLabel("DeckTxt", deckBadge.transform, "8-Card Fixed Deck · 3:00", 21f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, null);
            StretchFull(deckTxt.rectTransform);
        }

        static void BuildDeckShowcaseModal(RectTransform root, TMP_FontAsset font, out GameObject modal, out Button closeBtn)
        {
            modal = CreatePanel("DeckModalBackdrop", root, Vector2.zero, new Color(0.03f, 0.06f, 0.12f, 0.82f));
            StretchFull(modal.GetComponent<RectTransform>());

            GameObject box = CreateBeveledPanel("DeckPanel", modal.transform, Skin.PanelNavy);
            SetAnchorPosSize(box.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1020f, 640f));
            box.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);

            TMP_Text hdr = CreateLabel("Hdr", box.transform, "SHARED 8-CARD DECK  (3.75 AVG ENERGY)", 32f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, Skin.MediumFontMat);
            SetAnchorPosSize(hdr.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(820f, 48f));

            string[] names = { "Footman", "Archer", "Swarm x3", "Bulwark", "Skyraider", "Mender", "Mortar", "Warlord" };
            string[] costs = { "2", "3", "3", "5", "4", "3", "4", "6" };
            string[] roles = { "Melee", "Anti-Air", "Rush", "Tank", "Flyer", "Healer", "Splash", "Heavy x2" };

            for (int i = 0; i < 8; i++)
            {
                int col = i % 4;
                int row = i / 4;
                Vector2 pos = new Vector2(-330f + col * 220f, row == 0 ? 105f : -75f);

                GameObject cardGo = CreateBeveledPanel($"DeckPreview_{i}", box.transform, Skin.CardFrame);
                SetAnchorPosSize(cardGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), pos, new Vector2(190f, 152f));

                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(cardGo.transform, false);
                Image iconImg = iconGo.GetComponent<Image>();
                iconImg.sprite = Skin.CardIcons != null && i < Skin.CardIcons.Length ? Skin.CardIcons[i] : null;
                iconImg.preserveAspect = true;
                SetAnchorPosSize(iconGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(96f, 84f));

                CreateElixirBadge(cardGo.transform, new Vector2(22f, -20f), 48f, costs[i], 22f, font, out _, out _);

                TMP_Text nLbl = CreateLabel("N", cardGo.transform, $"{names[i]} ({roles[i]})", 17f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#141B29"), font, null);
                SetAnchorPosSize(nLbl.rectTransform, new Vector2(0.5f, 0.14f), Vector2.zero, new Vector2(180f, 34f));
            }

            closeBtn = CreateAnimatedButton("CloseDeckBtn", box.transform, "BACK TO ARENA", Skin.ButtonBlue, Color.white, 26f, font, Skin.MediumFontMat);
            SetAnchorPosSize(closeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(300f, 72f));
            modal.SetActive(false);
        }

        static void BuildPartyInfoModal(RectTransform root, TMP_FontAsset font, out GameObject modal, out Button closeBtn)
        {
            modal = CreatePanel("PartyModalBackdrop", root, Vector2.zero, new Color(0.03f, 0.06f, 0.12f, 0.80f));
            StretchFull(modal.GetComponent<RectTransform>());

            GameObject box = CreateBeveledPanel("PartyPanel", modal.transform, Skin.PanelNavy);
            SetAnchorPosSize(box.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 420f));
            box.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);

            TMP_Text hdr = CreateLabel("Hdr", box.transform, "2-PLAYER PARTY DUEL (M4)", 34f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#56CBFF"), font, Skin.MediumFontMat);
            SetAnchorPosSize(hdr.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(620f, 54f));

            string text =
                "Online 6-character Room Code lobby & Relay multiplayer is scheduled next in Milestone M4!\n\n" +
                "For now, tap Battle (Gold) for full 3D tabletop vs AI or AR Duel! (Blue) to battle on your real table.";
            TMP_Text body = CreateLabel("Body", box.transform, text, 24f, FontStyles.Normal, TextAlignmentOptions.Center, Color.white, font, null);
            SetAnchorPosSize(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(610f, 190f));

            closeBtn = CreateAnimatedButton("ClosePartyBtn", box.transform, "OK", Skin.ButtonGold, Color.white, 28f, font, Skin.MediumFontMat);
            SetAnchorPosSize(closeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 54f), new Vector2(240f, 72f));
            modal.SetActive(false);
        }

        static void BuildMenuSettingsModal(
            RectTransform root,
            TMP_FontAsset font,
            out GameObject modal,
            out Button diffBtn,
            out TMP_Text diffLabel,
            out Slider sfxSlider,
            out TMP_Text sfxLabel,
            out Slider scaleSlider,
            out TMP_Text scaleLabel,
            out Toggle leftToggle,
            out Toggle shadowsToggle,
            out Button closeBtn)
        {
            modal = CreatePanel("SettingsModalBackdrop", root, Vector2.zero, new Color(0.03f, 0.06f, 0.12f, 0.80f));
            StretchFull(modal.GetComponent<RectTransform>());

            GameObject box = CreateBeveledPanel("SettingsPanel", modal.transform, Skin.PanelNavy);
            SetAnchorPosSize(box.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 660f));
            box.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);

            TMP_Text hdr = CreateLabel("Hdr", box.transform, "SETTINGS & AI DIFFICULTY", 34f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, Skin.MediumFontMat);
            SetAnchorPosSize(hdr.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(640f, 52f));

            diffBtn = CreateAnimatedButton("DifficultyButton", box.transform, "AI: NORMAL (0.5s)", Skin.ButtonNavy, Color.white, 24f, font, Skin.MediumFontMat);
            SetAnchorPosSize(diffBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 206f), new Vector2(560f, 64f));
            diffLabel = diffBtn.GetComponentInChildren<TMP_Text>();

            sfxLabel = CreateLabel("SfxLbl", box.transform, "UI Sound Effects: 85%", 23f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white, font, null);
            SetAnchorPosSize(sfxLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 142f), new Vector2(580f, 34f));
            sfxSlider = CreateSimpleSlider("SfxVolumeSlider", box.transform, new Vector2(0f, 100f), new Vector2(580f, 28f));
            sfxSlider.minValue = 0f;
            sfxSlider.maxValue = 1f;
            sfxSlider.SetValueWithoutNotify(0.85f);

            scaleLabel = CreateLabel("ScaleLbl", box.transform, "Board Scale: 0.05 m/sim (0.80 m)", 23f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white, font, null);
            SetAnchorPosSize(scaleLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 46f), new Vector2(580f, 34f));

            scaleSlider = CreateSimpleSlider("RenderScaleSlider", box.transform, new Vector2(0f, 4f), new Vector2(580f, 28f));
            scaleSlider.minValue = 0.03f;
            scaleSlider.maxValue = 0.08f;
            scaleSlider.SetValueWithoutNotify(0.05f);
            leftToggle = CreateSimpleToggle("LeftHandedToggle", box.transform, "Left-Handed Bottom Bar Layout", new Vector2(0f, -64f), font);
            shadowsToggle = CreateSimpleToggle("ShadowsToggle", box.transform, "Real-Time Tabletop Shadows", new Vector2(0f, -124f), font);

            closeBtn = CreateAnimatedButton("CloseSettings", box.transform, "DONE", Skin.ButtonBlue, Color.white, 28f, font, Skin.MediumFontMat);
            SetAnchorPosSize(closeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(270f, 72f));
            modal.SetActive(false);
        }

        static void BuildHowToPlayModal(RectTransform root, TMP_FontAsset font, out GameObject modal, out Button closeBtn)
        {
            modal = CreatePanel("HowToPlayModal", root, Vector2.zero, new Color(0.03f, 0.06f, 0.12f, 0.80f));
            StretchFull(modal.GetComponent<RectTransform>());

            GameObject box = CreateBeveledPanel("HowToPanel", modal.transform, Skin.PanelNavy);
            SetAnchorPosSize(box.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(840f, 560f));
            box.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);

            TMP_Text hdr = CreateLabel("Hdr", box.transform, "HOW TO PLAY ARRoyale", 36f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, Skin.MediumFontMat);
            SetAnchorPosSize(hdr.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(640f, 54f));

            string bodyText =
                "1. DEPLOY: Energy regenerates automatically (0.5/s, then 1.0/s in the final 60s Surge). Tap or drag any affordable card into your highlighted lanes (s = 1.0 to 6.0).\n\n" +
                "2. COUNTERS: Footman rushes Mortar & Mender. Archer shoots flying Skyraiders. Swarm overwhelms Bulwark & Warlord. Mortar blasts clumped Swarms.\n\n" +
                "3. WINNING: Destroy the Enemy Base (3000 HP) or hold more HP at 03:00! Equal HP triggers Sudden Death (first base damage wins).\n\n" +
                "4. AR & FLAT: In AR mode, scan the Battle Mat or tap any flat table surface to place the arena. Use TORCH in dim rooms.";
            TMP_Text body = CreateLabel("Body", box.transform, bodyText, 22f, FontStyles.Normal, TextAlignmentOptions.TopLeft, HexColor("#EAF4FF"), font, null);
            SetAnchorPosSize(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(740f, 320f));

            closeBtn = CreateAnimatedButton("CloseHelp", box.transform, "GOT IT!", Skin.ButtonGold, Color.white, 28f, font, Skin.MediumFontMat);
            SetAnchorPosSize(closeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 56f), new Vector2(290f, 76f));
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
            pauseOverlay = CreatePanel("PauseOverlay", root, Vector2.zero, new Color(0.03f, 0.06f, 0.12f, 0.78f));
            StretchFull(pauseOverlay.GetComponent<RectTransform>());
            GameObject pBox = CreateBeveledPanel("PauseBox", pauseOverlay.transform, Skin.PanelNavy);
            SetAnchorPosSize(pBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(580f, 440f));
            pBox.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);

            TMP_Text pTitle = CreateLabel("PauseTitle", pBox.transform, "MATCH PAUSED", 38f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, Skin.MediumFontMat);
            SetAnchorPosSize(pTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(460f, 54f));

            resumeBtn = CreateAnimatedButton("ResumeButton", pBox.transform, "RESUME BATTLE", Skin.ButtonGold, Color.white, 28f, font, Skin.MediumFontMat);
            SetAnchorPosSize(resumeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 65f), new Vector2(430f, 84f));

            leftToggleBtn = CreateAnimatedButton("LeftHandedButton", pBox.transform, "Left-Handed: OFF", Skin.ButtonNavy, Color.white, 24f, font, Skin.MediumFontMat);
            SetAnchorPosSize(leftToggleBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -32f), new Vector2(430f, 70f));
            leftBtnLbl = leftToggleBtn.GetComponentInChildren<TMP_Text>();

            pauseQuitBtn = CreateAnimatedButton("QuitMatchButton", pBox.transform, "FORFEIT TO MENU", Skin.ButtonRed, Color.white, 24f, font, Skin.MediumFontMat);
            SetAnchorPosSize(pauseQuitBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -126f), new Vector2(430f, 74f));
            pauseOverlay.SetActive(false);

            BuildHowToPlayModal(root, font, out helpOverlay, out helpCloseBtn);

            resultOverlay = CreatePanel("ResultOverlay", root, Vector2.zero, new Color(0.03f, 0.06f, 0.12f, 0.84f));
            StretchFull(resultOverlay.GetComponent<RectTransform>());
            GameObject rBox = CreateBeveledPanel("ResultBox", resultOverlay.transform, Skin.PanelNavy);
            SetAnchorPosSize(rBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740f, 490f));
            rBox.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);

            resTitle = CreateLabel("ResultTitle", rBox.transform, "VICTORY!", 58f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, Skin.DisplayFontMat);
            SetAnchorPosSize(resTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(620f, 76f));

            resSub = CreateLabel("ResultSub", rBox.transform, "Enemy base destroyed!", 26f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#CFE6FF"), font, Skin.MediumFontMat);
            SetAnchorPosSize(resSub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 82f), new Vector2(640f, 44f));

            resStats = CreateLabel("ResultStats", rBox.transform, "", 24f, FontStyles.Normal, TextAlignmentOptions.Center, Color.white, font, null);
            SetAnchorPosSize(resStats.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(640f, 100f));

            rematchBtn = CreateAnimatedButton("RematchButton", rBox.transform, "REMATCH", Skin.ButtonGold, Color.white, 30f, font, Skin.MediumFontMat);
            SetAnchorPosSize(rematchBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(-152f, 70f), new Vector2(276f, 88f));

            resMenuBtn = CreateAnimatedButton("ResultMenuButton", rBox.transform, "MAIN MENU", Skin.ButtonBlue, Color.white, 28f, font, Skin.MediumFontMat);
            SetAnchorPosSize(resMenuBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(152f, 70f), new Vector2(276f, 88f));

            resultOverlay.SetActive(false);
        }

        static Slider CreateSimpleSlider(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(parent, false);
            SetAnchorPosSize(go.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), pos, size);

            GameObject bg = CreateBeveledPanel("Bg", go.transform, Skin.PanelDark);
            StretchFull(bg.GetComponent<RectTransform>());

            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            StretchFull(fillArea.GetComponent<RectTransform>());
            GameObject fill = CreateBeveledPanel("Fill", fillArea.transform, Skin.BarFill, HexColor("#1CA3FF"));
            StretchFull(fill.GetComponent<RectTransform>());

            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(go.transform, false);
            RectTransform haRt = handleArea.GetComponent<RectTransform>();
            StretchFull(haRt);
            haRt.offsetMin = new Vector2(14f, 0f);
            haRt.offsetMax = new Vector2(-14f, 0f);
            GameObject handle = CreateBeveledPanel("Handle", handleArea.transform, Skin.ButtonGold);
            handle.GetComponent<RectTransform>().sizeDelta = new Vector2(28f, 10f);

            var slider = go.GetComponent<Slider>();
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handle.GetComponent<Image>();
            return slider;
        }

        static Toggle CreateSimpleToggle(string name, Transform parent, string caption, Vector2 pos, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Toggle));
            go.transform.SetParent(parent, false);
            SetAnchorPosSize(go.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), pos, new Vector2(580f, 44f));

            GameObject box = CreateBeveledPanel("CheckBg", go.transform, Skin.PanelDark);
            SetAnchorPosSize(box.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(40f, 40f));

            GameObject mark = CreateBeveledPanel("CheckMark", box.transform, Skin.ButtonGold);
            StretchFull(mark.GetComponent<RectTransform>());
            mark.GetComponent<RectTransform>().offsetMin = new Vector2(6f, 6f);
            mark.GetComponent<RectTransform>().offsetMax = new Vector2(-6f, -6f);

            TMP_Text lbl = CreateLabel("Label", go.transform, caption, 24f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white, font, null);
            SetAnchorPosSize(lbl.rectTransform, new Vector2(0f, 0.5f), new Vector2(320f, 0f), new Vector2(510f, 40f));

            var toggle = go.GetComponent<Toggle>();
            toggle.targetGraphic = box.GetComponent<Image>();
            toggle.graphic = mark.GetComponent<Image>();
            return toggle;
        }

        internal static GameObject CreateBeveledPanel(string name, Transform parent, Sprite sprite, Color? tint = null)
        {
            var go = CreatePanel(name, parent, new Vector2(100f, 100f), tint ?? Color.white);
            Image img = go.GetComponent<Image>();
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            }
            return go;
        }

        internal static Button CreateAnimatedButton(
            string name,
            Transform parent,
            string caption,
            Sprite sprite,
            Color textColor,
            float fontSize,
            TMP_FontAsset font,
            Material fontMat,
            UiAnimPreset preset = UiAnimPreset.ButtonPress,
            float phaseOffset = 0f)
        {
            GameObject go = CreateBeveledPanel(name, parent, sprite);
            var btn = go.AddComponent<Button>();
            go.AddComponent<UiInteractiveAnimator>().Configure(preset, phaseOffset);

            if (!string.IsNullOrEmpty(caption))
            {
                TMP_Text label = CreateLabel("Label", go.transform, caption, fontSize, FontStyles.Bold, TextAlignmentOptions.Center, textColor, font, fontMat);
                StretchFull(label.rectTransform);
                label.rectTransform.offsetMin = new Vector2(12f, 10f);
                label.rectTransform.offsetMax = new Vector2(-12f, -6f);
            }

            return btn;
        }

        internal static Button CreateClashButton(
            string name,
            Transform parent,
            string caption,
            Sprite sprite,
            Color textColor,
            float fontSize,
            TMP_FontAsset font)
        {
            return CreateAnimatedButton(name, parent, caption, sprite, textColor, fontSize, font, Skin.MediumFontMat);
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
            Material customFontMat)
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
                if (customFontMat != null)
                {
                    tmp.fontSharedMaterial = customFontMat;
                }
                else if (font.material != null)
                {
                    tmp.fontSharedMaterial = font.material;
                }
            }

            return tmp;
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
            return CreateLabel(name, parent, text, fontSize, style, alignment, color, font, outline ? Skin.MediumFontMat : null);
        }

        internal static Canvas CreateScreenCanvas(string name)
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

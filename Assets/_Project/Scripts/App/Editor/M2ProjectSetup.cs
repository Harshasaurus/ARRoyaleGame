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

            // 1. Sunlit Royal Citadel Courtyard Backdrop + Soft Depth Vignette
            if (Skin.CitadelBackdrop != null)
            {
                var bgGo = new GameObject("CitadelBackdrop", typeof(RectTransform), typeof(Image));
                bgGo.transform.SetParent(root, false);
                StretchFull(bgGo.GetComponent<RectTransform>());
                Image bgImg = bgGo.GetComponent<Image>();
                bgImg.sprite = Skin.CitadelBackdrop;
                bgImg.preserveAspect = false;
                bgImg.color = new Color(0.92f, 0.94f, 0.98f, 1f);
                bgImg.raycastTarget = false;
            }
            else
            {
                var bgGo = new GameObject("QuiltedBackdrop", typeof(RectTransform), typeof(RawImage));
                bgGo.transform.SetParent(root, false);
                StretchFull(bgGo.GetComponent<RectTransform>());
                var rawBg = bgGo.GetComponent<RawImage>();
                rawBg.texture = Skin.QuiltedBgTex;
                rawBg.uvRect = new Rect(0f, 0f, 8.2f, 4.6f);
                rawBg.raycastTarget = false;
            }

            var vigGo = new GameObject("SpotlightVignette", typeof(RectTransform), typeof(Image));
            vigGo.transform.SetParent(root, false);
            StretchFull(vigGo.GetComponent<RectTransform>());
            Image vigImg = vigGo.GetComponent<Image>();
            vigImg.sprite = Skin.RadialSpotlight;
            vigImg.raycastTarget = false;

            // 2. Mobile Safe-Area Wrapper for Edge & Hub HUD Elements (modals remain direct Canvas children for tests/scrim)
            GameObject safeRootGo = CreatePanel("SafeAreaRoot", root, Vector2.zero, Color.clear);
            StretchFull(safeRootGo.GetComponent<RectTransform>());
            safeRootGo.GetComponent<Image>().raycastTarget = false;
            safeRootGo.AddComponent<SafeAreaFitter>();
            RectTransform safeRt = safeRootGo.GetComponent<RectTransform>();

            // 3. Top Header Row: LVL 8 Crest + Player Banner + Trophy Pill (Left) | REPLAY & Settings (Right)
            GameObject topRow = CreatePanel("TopBarRow", safeRt, Vector2.zero, Color.clear);
            RectTransform topRt = topRow.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = new Vector2(0f, -18f);
            topRt.sizeDelta = new Vector2(-64f, 92f);
            topRow.GetComponent<Image>().raycastTarget = false;

            GameObject levelCrest = CreateBeveledPanel("LevelCrest", topRt, Skin.ButtonBlue);
            SetAnchorPosSize(levelCrest.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(42f, 0f), new Vector2(84f, 84f));
            TMP_Text lvlSmall = CreateLabel("LvlLbl", levelCrest.transform, "LVL", 14f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(1f, 1f, 1f, 0.9f), font, null);
            SetAnchorPosSize(lvlSmall.rectTransform, new Vector2(0.5f, 0.76f), Vector2.zero, new Vector2(70f, 20f));
            TMP_Text lvlNum = CreateLabel("LvlNum", levelCrest.transform, "8", 38f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.DisplayFontMat);
            SetAnchorPosSize(lvlNum.rectTransform, new Vector2(0.5f, 0.38f), Vector2.zero, new Vector2(70f, 44f));

            GameObject crestPill = CreateBeveledPanel("BrandPill", topRt, Skin.PanelNavy);
            SetAnchorPosSize(crestPill.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(408f, 0f), new Vector2(616f, 84f));

            TMP_Text title = CreateLabel("TitleLabel", crestPill.transform, "ARRoyale", 33f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white, font, Skin.DisplayFontMat);
            SetAnchorPosSize(title.rectTransform, new Vector2(0f, 0.67f), new Vector2(214f, 0f), new Vector2(360f, 40f));
            TMP_Text subtitle = CreateLabel("SubtitleLabel", crestPill.transform, "Arena 1 · 2-Lane Tabletop", 18f, FontStyles.Bold, TextAlignmentOptions.Left, HexColor("#93C5FD"), font, null);
            SetAnchorPosSize(subtitle.rectTransform, new Vector2(0f, 0.27f), new Vector2(214f, 0f), new Vector2(360f, 28f));

            GameObject trophyPill = CreateBeveledPanel("TrophyPill", crestPill.transform, Skin.PanelDark);
            SetAnchorPosSize(trophyPill.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-114f, 0f), new Vector2(194f, 52f));
            AddIconAt(trophyPill.transform, Skin.RoyalCrest ?? Skin.IconShield, new Vector2(-62f, 0f), 36f);
            TMP_Text trophyVal = CreateLabel("TrophyValue", trophyPill.transform, "1,450", 25f, FontStyles.Bold, TextAlignmentOptions.Right, HexColor("#FFD94A"), font, Skin.MediumFontMat);
            SetAnchorPosSize(trophyVal.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(20f, 0f), new Vector2(124f, 38f));

            Button replayBtn = CreateAnimatedButton("ReplayButton", topRt, "REPLAY  >", Skin.ButtonNavy, Color.white, 22f, font, Skin.MediumFontMat);
            SetAnchorPosSize(replayBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-194f, 0f), new Vector2(194f, 72f));
            Button settingsBtn = CreateIconSquareButton("SettingsButton", topRt, Skin.ButtonNavy, Skin.IconGear, new Vector2(-42f, 0f), 78f);

            // 4. Centerpiece: Framed Arena 1 Diorama + Floating Crest (left) & Non-Repeating Play CTAs (right)
            GameObject dioramaCard = CreatePanel("ArenaShowcasePanel", safeRt, new Vector2(780f, 670f), Color.clear);
            dioramaCard.GetComponent<Image>().raycastTarget = false;
            SetAnchorPosSize(dioramaCard.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(-416f, 2f), new Vector2(780f, 670f));
            BuildMiniMenuDiorama(dioramaCard.transform, font);

            GameObject rightCol = CreatePanel("RightActionColumn", safeRt, Vector2.zero, Color.clear);
            RectTransform actRt = rightCol.GetComponent<RectTransform>();
            SetAnchorPosSize(actRt, new Vector2(0.5f, 0.5f), new Vector2(430f, 4f), new Vector2(780f, 560f));
            rightCol.GetComponent<Image>().raycastTarget = false;

            // Only the 2 distinct Play CTAs live on Battle Home (zero repeating tab buttons!)
            Button arBtn = CreateAnimatedButton("OpenMatchArButton", actRt, "", Skin.ButtonGold, Color.white, 48f, font, Skin.DisplayFontMat, UiAnimPreset.PrimaryCtaPulse, 0f);
            SetAnchorPosSize(arBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 114f), new Vector2(740f, 184f));
            AddIconAt(arBtn.transform, Skin.IconArDuel ?? Skin.IconShield, new Vector2(-262f, 4f), 104f);
            TMP_Text arTitle = CreateLabel("Label", arBtn.transform, "BATTLE! (AR DUEL)", 38f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white, font, Skin.DisplayFontMat);
            arTitle.textWrappingMode = TextWrappingModes.NoWrap;
            SetAnchorPosSize(arTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(80f, 24f), new Vector2(510f, 56f));
            TMP_Text arSub = CreateLabel("ArSub", arBtn.transform, "Tabletop AR Camera · 3:00 Match", 22f, FontStyles.Bold, TextAlignmentOptions.Left, HexColor("#3A1B00"), font, null);
            SetAnchorPosSize(arSub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(80f, -32f), new Vector2(510f, 34f));

            Button playAiBtn = CreateAnimatedButton("PlayVsAiButton", actRt, "", Skin.ButtonBlue, Color.white, 48f, font, Skin.DisplayFontMat, UiAnimPreset.PrimaryCtaPulse, 1.5f);
            SetAnchorPosSize(playAiBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -104f), new Vector2(740f, 184f));
            AddIconAt(playAiBtn.transform, Skin.IconSwords, new Vector2(-248f, 4f), 112f);
            TMP_Text aiTitle = CreateLabel("Label", playAiBtn.transform, "BATTLE vs AI", 46f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white, font, Skin.DisplayFontMat);
            SetAnchorPosSize(aiTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(62f, 24f), new Vector2(460f, 62f));
            TMP_Text aiSub = CreateLabel("AiSub", playAiBtn.transform, "Solo Skirmish · Flat 3D Tabletop", 22f, FontStyles.Bold, TextAlignmentOptions.Left, HexColor("#E8F5FF"), font, Skin.MediumFontMat);
            SetAnchorPosSize(aiSub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(62f, -32f), new Vector2(460f, 34f));

            // 5. Persistent Bottom Clash Royale Hub Navigation Dock (Cards | Battle | 2P Wi-Fi | Guide)
            GameObject bottomDock = CreateBeveledPanel("BottomDockBar", safeRt, Skin.DockBar ?? Skin.PanelNavy);
            RectTransform dockRt = bottomDock.GetComponent<RectTransform>();
            dockRt.anchorMin = new Vector2(0f, 0f);
            dockRt.anchorMax = new Vector2(1f, 0f);
            dockRt.pivot = new Vector2(0.5f, 0f);
            dockRt.anchoredPosition = new Vector2(0f, 16f);
            dockRt.sizeDelta = new Vector2(-72f, 108f);

            Button deckCardBtn = CreateDockTabButton("DeckFeatureCard", dockRt, 0.005f, 0.25f, Skin.IconCards, "Cards", false, font, badgeText: "3.75\nAvg");
            Button battleDockBtn = CreateDockTabButton("BattleDockButton", dockRt, 0.25f, 0.50f, Skin.IconSwords, "Battle", true, font);
            Button multiplayerBtn = CreateDockTabButton("MultiplayerButton", dockRt, 0.50f, 0.75f, Skin.IconParty, "2P Wi-Fi", false, font, badgeText: "2P");
            Button howToBtn = CreateDockTabButton("HowToPlayButton", dockRt, 0.75f, 0.995f, Skin.IconTutorial, "Guide", false, font);

            AddDockDivider(dockRt, 0.25f);
            AddDockDivider(dockRt, 0.50f);
            AddDockDivider(dockRt, 0.75f);

            // 6. Modals (Settings also houses AI Difficulty + SFX Volume so Home Screen stays clean and duplicate-free!)
            BuildMenuSettingsModal(root, font,
                out GameObject settingsModal, out Button diffBtn, out TMP_Text diffLabel,
                out Slider sfxSlider, out TMP_Text sfxLbl,
                out Slider scaleSlider, out TMP_Text scaleLbl, out Toggle leftToggle, out Toggle shadowsToggle, out Button settingsCloseBtn);
            BuildHowToPlayModal(root, font, out GameObject howToModal, out Button howToCloseBtn);
            BuildDeckShowcaseModal(root, font, out GameObject deckModal, out Button deckCloseBtn,
                out TMP_Text deckHdrLbl, out Button[] deckCardButtons, out Image[] deckCardFrames, out GameObject[] deckCardBadges);
            BuildPartyInfoModal(
                root, font,
                out GameObject partyModal, out Button partyCloseBtn,
                out TMP_Text partyStatusLabel, out TMP_Text partyRoomCodeLabel,
                out Button partyArenaToggleBtn, out TMP_Text partyArenaToggleLbl,
                out Button partyHostBtn, out Button partyStartDuelBtn,
                out TMP_InputField partyJoinInput, out Button partyJoinBtn, out Button partyLeaveBtn,
                out Button partyRefreshBtn, out GameObject partyRoomsSection, out TMP_Text partyRoomsEmptyLbl,
                out Button[] partyRoomBtns, out TMP_Text[] partyRoomLbls);

            Transform deckSubTf = deckCardBtn != null
                ? (deckCardBtn.transform.Find("TabBadge/Subtitle") ?? deckCardBtn.transform.Find("Subtitle"))
                : null;
            TMP_Text deckFeatureSubLbl = deckSubTf != null ? deckSubTf.GetComponent<TMP_Text>() : null;

            var view = canvas.gameObject.AddComponent<MainMenuView>();
            view.AssignGeneratedReferences(
                title, subtitle, playAiBtn, arBtn, diffBtn, diffLabel, settingsBtn, howToBtn,
                settingsModal, scaleSlider, scaleLbl, leftToggle, shadowsToggle, settingsCloseBtn,
                howToModal, howToCloseBtn);
            view.AssignDockAndModalReferences(
                null, null, null, deckCardBtn, deckCardBtn, battleDockBtn,
                multiplayerBtn, multiplayerBtn, null, deckModal, deckCloseBtn, partyModal, partyCloseBtn);
            view.AssignDeckBuilderReferences(
                replayBtn, deckHdrLbl, deckFeatureSubLbl, deckCardButtons, deckCardFrames, deckCardBadges);
            view.AssignPartyLobbyReferences(
                partyStatusLabel, partyRoomCodeLabel, partyArenaToggleBtn, partyArenaToggleLbl,
                partyHostBtn, partyStartDuelBtn, partyJoinInput, partyJoinBtn, partyLeaveBtn);
            view.AssignPartyRoomListReferences(
                partyRefreshBtn, partyRoomsSection, partyRoomsEmptyLbl, partyRoomBtns, partyRoomLbls);
            view.AssignAudioReferences(AudioPack, sfxSlider, sfxLbl);

            var controller = new GameObject("MainMenuController").AddComponent<MainMenuController>();
            AssignField(controller, "_view", view);
            AssignField(controller, "_matchConfig", AssetDatabase.LoadAssetAtPath<MatchConfig>(MatchConfigPath));

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        static Button CreateIconSquareButton(string name, RectTransform parent, Sprite bg, Sprite icon, Vector2 anchoredRightOffset, float size)
        {
            GameObject go = CreateBeveledPanel(name, parent, bg);
            SetAnchorPosSize(go.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), anchoredRightOffset, new Vector2(size, size));
            var btn = go.AddComponent<Button>();
            go.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ButtonPress);
            AddIconChild(go.transform, icon, size * 0.72f);
            return btn;
        }

        static Button CreateFeatureSlotCard(
            string name,
            RectTransform parent,
            Vector2 offset,
            Sprite icon,
            string titleText,
            string subText,
            TMP_FontAsset font,
            float width = 244f,
            bool showSubtitle = false,
            bool useCrimsonBadge = false)
        {
            GameObject go = CreateBeveledPanel(name, parent, Skin.ParchmentCard ?? Skin.FeatureCard);
            SetAnchorPosSize(go.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), offset, new Vector2(width, 186f));
            var btn = go.AddComponent<Button>();
            go.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.FeatureCardHover);

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(go.transform, false);
            Image iconImg = iconGo.GetComponent<Image>();
            iconImg.sprite = icon;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            SetAnchorPosSize(iconGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.60f), Vector2.zero, new Vector2(96f, 96f));

            TMP_Text tLbl = CreateLabel("Title", go.transform, titleText, 24f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#1B140C"), font, null);
            SetAnchorPosSize(tLbl.rectTransform, new Vector2(0.5f, 0.19f), Vector2.zero, new Vector2(width - 20f, 38f));

            if (useCrimsonBadge)
            {
                GameObject badgeGo = CreateBeveledPanel("AvgPillBadge", go.transform, Skin.BadgeCrimson ?? Skin.ButtonRed);
                SetAnchorPosSize(badgeGo.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-36f, -20f), new Vector2(92f, 48f));
                badgeGo.GetComponent<Image>().raycastTarget = false;
                TMP_Text sLbl = CreateLabel("Subtitle", badgeGo.transform, subText, 15f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.MediumFontMat);
                sLbl.lineSpacing = -4f;
                sLbl.raycastTarget = false;
                StretchFull(sLbl.rectTransform);
            }
            else if (showSubtitle)
            {
                TMP_Text sLbl = CreateLabel("Subtitle", go.transform, subText, 18f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#5C3D18"), font, null);
                SetAnchorPosSize(sLbl.rectTransform, new Vector2(0.5f, 0.11f), Vector2.zero, new Vector2(width - 22f, 26f));
            }
            return btn;
        }

        static Button CreateDockTabButton(string name, RectTransform dockRt, float minX, float maxX, Sprite icon, string caption, bool isActive, TMP_FontAsset font, string badgeText = null)
        {
            GameObject go = isActive
                ? CreateBeveledPanel(name, dockRt, Skin.DockTabActive)
                : CreatePanel(name, dockRt, Vector2.zero, new Color(1f, 1f, 1f, 0.01f));

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(minX, 0.06f);
            rt.anchorMax = new Vector2(maxX, 0.94f);
            rt.offsetMin = new Vector2(6f, 0f);
            rt.offsetMax = isActive ? new Vector2(-6f, 16f) : new Vector2(-6f, 0f);

            var btn = go.AddComponent<Button>();
            go.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.DockTabBounce);

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(go.transform, false);
            Image iconImg = iconGo.GetComponent<Image>();
            iconImg.sprite = icon;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            SetAnchorPosSize(iconGo.GetComponent<RectTransform>(), new Vector2(0.32f, 0.52f), Vector2.zero, new Vector2(isActive ? 64f : 52f, isActive ? 64f : 52f));
            if (isActive)
            {
                iconGo.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.IdleFloat, 0.4f);
            }

            TMP_Text lbl = CreateLabel("Label", go.transform, caption, isActive ? 28f : 23f, FontStyles.Bold, TextAlignmentOptions.Left,
                isActive ? HexColor("#FFE47A") : HexColor("#CBD5E1"), font, isActive ? Skin.MediumFontMat : Skin.MediumFontMat);
            SetAnchorPosSize(lbl.rectTransform, new Vector2(0.66f, 0.50f), Vector2.zero, new Vector2(184f, 40f));

            if (!string.IsNullOrEmpty(badgeText))
            {
                GameObject badgeGo = CreateBeveledPanel("TabBadge", go.transform, Skin.BadgeCrimson ?? Skin.ButtonRed);
                SetAnchorPosSize(badgeGo.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-42f, -14f), new Vector2(78f, 36f));
                badgeGo.GetComponent<Image>().raycastTarget = false;
                TMP_Text sLbl = CreateLabel("Subtitle", badgeGo.transform, badgeText, 12f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.MediumFontMat);
                sLbl.lineSpacing = -6f;
                sLbl.raycastTarget = false;
                StretchFull(sLbl.rectTransform);
            }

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
            AddIconAt(parent, sprite, Vector2.zero, size);
        }

        static void AddIconAt(Transform parent, Sprite sprite, Vector2 pos, float size)
        {
            var go = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            SetAnchorPosSize(go.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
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
            cam.backgroundColor = HexColor("#241810");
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
                AssetDatabase.CreateAsset(floorMat, "Assets/_Project/Art/Materials/M2_TableSurface.mat");
            }
            floorMat.color = HexColor("#4E3724");
            EditorUtility.SetDirty(floorMat);
            roomFloor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            var battlefieldRoot = new GameObject("BattlefieldRoot").transform;
            var poolRoot = new GameObject("Pools").transform;
            var sharedOrigin = new GameObject("FixedOrigin").AddComponent<FixedPoseSharedOrigin>();

            CreateEventSystem();
            MatchHudView hudView = BuildMatchHudCanvas(font);

            var inputGo = new GameObject("MatchInputController");
            var inputController = inputGo.AddComponent<MatchInputController>();

            MatchConfig config = AssetDatabase.LoadAssetAtPath<MatchConfig>(MatchConfigPath);
            MatchAudioPack matchAudio = ClashMatchAudioGenerator.EnsureAudioPack();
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
            installer.ConfigureMatchAudio(matchAudio);

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        internal static MatchHudView BuildMatchHudCanvas(TMP_FontAsset font)
        {
            Canvas canvas = CreateScreenCanvas("MatchHudCanvas");
            RectTransform root = canvas.GetComponent<RectTransform>();

            // 1. Safe-Area Edge Root + Floating Top HUD (matching Clash HTML Battle HUD)
            GameObject safeRootGo = CreatePanel("SafeAreaRoot", root, Vector2.zero, Color.clear);
            StretchFull(safeRootGo.GetComponent<RectTransform>());
            safeRootGo.GetComponent<Image>().raycastTarget = false;
            safeRootGo.AddComponent<SafeAreaFitter>();
            RectTransform safeRt = safeRootGo.GetComponent<RectTransform>();

            GameObject topBar = CreatePanel("TopEdgeBar", safeRt, Vector2.zero, Color.clear);
            topBar.GetComponent<Image>().raycastTarget = false;
            RectTransform topRt = topBar.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = new Vector2(0f, -12f);
            topRt.sizeDelta = new Vector2(0f, 108f);

            // Top-Left: Enemy King + Flank Guard HP Pod
            GameObject enemyPlaque = CreateBeveledPanel("EnemyTowerPlaque", topRt, Skin.PanelNavy);
            RectTransform epRt = enemyPlaque.GetComponent<RectTransform>();
            SetAnchorPosSize(epRt, new Vector2(0f, 0.5f), new Vector2(228f, 0f), new Vector2(408f, 100f));
            CreateBaseBarWidget("EnemyBaseBar", epRt, new Vector2(0.5f, 0.68f), Vector2.zero, new Vector2(376f, 38f),
                "FOE KING", MiniVisualMaterials.TeamBColor, font, out Image enemyFill, out TMP_Text enemyHpLbl);
            CreateMiniTowerBarWidget("EnemyLeftTowerBar", epRt, new Vector2(0.27f, 0.24f), Vector2.zero, new Vector2(182f, 30f),
                "L 1500", MiniVisualMaterials.TeamBColor, font, out Image enemyLeftFill, out TMP_Text enemyLeftLbl);
            CreateMiniTowerBarWidget("EnemyRightTowerBar", epRt, new Vector2(0.73f, 0.24f), Vector2.zero, new Vector2(182f, 30f),
                "R 1500", MiniVisualMaterials.TeamBColor, font, out Image enemyRightFill, out TMP_Text enemyRightLbl);

            // Top-Center: Unified Clock & Crown Pod
            GameObject clockBox = CreateBeveledPanel("TimerPill", topRt, Skin.PanelNavy);
            SetAnchorPosSize(clockBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(268f, 96f));
            TMP_Text timerLbl = CreateLabel("TimerLabel", clockBox.transform, "03:00", 34f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.DisplayFontMat);
            SetAnchorPosSize(timerLbl.rectTransform, new Vector2(0.5f, 0.66f), Vector2.zero, new Vector2(240f, 44f));
            TMP_Text crownsLbl = CreateLabel("CrownsLabel", clockBox.transform, "YOU 0  -  0 FOE", 17f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD94A"), font, Skin.MediumFontMat);
            SetAnchorPosSize(crownsLbl.rectTransform, new Vector2(0.5f, 0.24f), Vector2.zero, new Vector2(246f, 30f));

            GameObject surgeBadge = CreateBeveledPanel("SurgeBadge", topRt, Skin.ButtonRed, HexColor("#E845E0"));
            SetAnchorPosSize(surgeBadge.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(228f, 0f), new Vector2(166f, 54f));
            surgeBadge.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.PrimaryCtaPulse);
            TMP_Text surgeLbl = CreateLabel("SurgeText", surgeBadge.transform, "2x ELIXIR!", 21f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFE66D"), font, Skin.MediumFontMat);
            StretchFull(surgeLbl.rectTransform);
            surgeBadge.SetActive(false);

            // Top-Right: Grouped Utility Pill (CAM | DBG | ? | Pause ||)
            GameObject utilCluster = CreateBeveledPanel("TopUtilityCluster", topRt, Skin.PanelNavy);
            RectTransform utilRt = utilCluster.GetComponent<RectTransform>();
            SetAnchorPosSize(utilRt, new Vector2(1f, 0.5f), new Vector2(-194f, 0f), new Vector2(344f, 76f));

            Button resetCamBtn = CreateAnimatedButton("ResetCamButton", utilRt, "CAM", Skin.ButtonNavy, Color.white, 19f, font, Skin.MediumFontMat);
            SetAnchorPosSize(resetCamBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(-120f, 0f), new Vector2(78f, 58f));

            Button dbgBtn = CreateAnimatedButton("DebugButton", utilRt, "DBG", Skin.ButtonNavy, HexColor("#FFE596"), 19f, font, Skin.MediumFontMat);
            SetAnchorPosSize(dbgBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(-38f, 0f), new Vector2(78f, 58f));

            Button helpBtn = CreateAnimatedButton("HelpButton", utilRt, "?", Skin.ButtonBlue, Color.white, 26f, font, Skin.MediumFontMat);
            SetAnchorPosSize(helpBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(40f, 0f), new Vector2(68f, 58f));

            Button pauseBtn = CreateAnimatedButton("PauseButton", utilRt, "||", Skin.ButtonGold, Color.white, 26f, font, Skin.MediumFontMat);
            SetAnchorPosSize(pauseBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(118f, 0f), new Vector2(76f, 58f));

            // 2. FLOATING COMPACT BATTLE TRAY (Left Elixir Pod + Right Wood Card Hand; center arena stays open!)
            GameObject bottomBar = CreatePanel("BottomEdgeBar", safeRt, Vector2.zero, Color.clear);
            bottomBar.GetComponent<Image>().raycastTarget = false;
            RectTransform botRt = bottomBar.GetComponent<RectTransform>();
            botRt.anchorMin = new Vector2(0f, 0f);
            botRt.anchorMax = new Vector2(1f, 0f);
            botRt.pivot = new Vector2(0.5f, 0f);
            botRt.anchoredPosition = new Vector2(0f, 10f);
            botRt.sizeDelta = new Vector2(0f, 198f);

            var energySection = new GameObject("EnergyAndBaseSection", typeof(RectTransform));
            energySection.transform.SetParent(botRt, false);
            RectTransform eSecRt = energySection.GetComponent<RectTransform>();
            eSecRt.anchorMin = new Vector2(0f, 0f);
            eSecRt.anchorMax = new Vector2(0.325f, 0.80f);
            eSecRt.offsetMin = Vector2.zero;
            eSecRt.offsetMax = Vector2.zero;

            GameObject leftPanel = CreateBeveledPanel("EnergyDockCard", eSecRt, Skin.PanelNavy);
            RectTransform lpRt = leftPanel.GetComponent<RectTransform>();
            lpRt.anchorMin = Vector2.zero;
            lpRt.anchorMax = Vector2.one;
            lpRt.offsetMin = new Vector2(22f, 8f);
            lpRt.offsetMax = new Vector2(-6f, -8f);

            CreateMiniTowerBarWidget("OwnLeftTowerBar", lpRt, new Vector2(0.17f, 0.72f), Vector2.zero, new Vector2(138f, 34f),
                "L 1500", MiniVisualMaterials.TeamAColor, font, out Image ownLeftFill, out TMP_Text ownLeftLbl);
            CreateBaseBarWidget("OwnBaseBar", lpRt, new Vector2(0.50f, 0.72f), Vector2.zero, new Vector2(214f, 38f),
                "KING", MiniVisualMaterials.TeamAColor, font, out Image ownFill, out TMP_Text ownHpLbl);
            CreateMiniTowerBarWidget("OwnRightTowerBar", lpRt, new Vector2(0.83f, 0.72f), Vector2.zero, new Vector2(138f, 34f),
                "R 1500", MiniVisualMaterials.TeamAColor, font, out Image ownRightFill, out TMP_Text ownRightLbl);

            GameObject eBarBg = CreateBeveledPanel("EnergyBarBg", lpRt, Skin.PanelDark, HexColor("#1A0928"));
            SetAnchorPosSize(eBarBg.GetComponent<RectTransform>(), new Vector2(0.58f, 0.27f), Vector2.zero, new Vector2(448f, 40f));

            Image[] energySegs = new Image[10];
            for (int s = 0; s < 10; s++)
            {
                Color segColor = s < 5 ? HexColor("#E340FF") : HexColor("#3B1854");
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
            SetAnchorPosSize(orbGo.GetComponent<RectTransform>(), new Vector2(0.11f, 0.28f), Vector2.zero, new Vector2(72f, 72f));
            TMP_Text energyNumLbl = CreateLabel("EnergyNumLabel", orbGo.transform, "5", 30f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.MediumFontMat);
            StretchFull(energyNumLbl.rectTransform);

            var handSection = new GameObject("HandDockSection", typeof(RectTransform));
            handSection.transform.SetParent(botRt, false);
            RectTransform handRt = handSection.GetComponent<RectTransform>();
            handRt.anchorMin = new Vector2(0.495f, 0f);
            handRt.anchorMax = new Vector2(1f, 1f);
            handRt.offsetMin = Vector2.zero;
            handRt.offsetMax = new Vector2(-22f, 0f);

            GameObject handTray = CreateBeveledPanel("HandWoodTray", handRt, Skin.WoodFrame ?? Skin.PanelNavy);
            RectTransform trayRt = handTray.GetComponent<RectTransform>();
            trayRt.anchorMin = new Vector2(0f, 0.02f);
            trayRt.anchorMax = new Vector2(1f, 0.96f);
            trayRt.offsetMin = Vector2.zero;
            trayRt.offsetMax = Vector2.zero;
            handTray.GetComponent<Image>().raycastTarget = false;

            CardSlotView[] cardSlots = new CardSlotView[4];
            for (int c = 0; c < 4; c++)
            {
                cardSlots[c] = CreateCardSlot($"CardSlot_{c}", handRt, c, new Vector2(-358f + c * 178f, 0f), font);
            }

            // Rightmost column inside the Wood Tray: EMOTE button neatly stacked above NEXT mini card!
            Button emoteToggleBtn = CreateAnimatedButton("EmoteToggleButton", handRt, "EMOTE", Skin.ButtonNavy, Color.white, 17f, font, Skin.MediumFontMat);
            SetAnchorPosSize(emoteToggleBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(368f, 58f), new Vector2(138f, 40f));

            GameObject nextPanel = CreateBeveledPanel("NextCardPreview", handRt, Skin.PanelDark);
            SetAnchorPosSize(nextPanel.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(368f, -24f), new Vector2(138f, 114f));
            TMP_Text nextHeader = CreateLabel("NextTitle", nextPanel.transform, "NEXT", 15f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD94A"), font, Skin.MediumFontMat);
            SetAnchorPosSize(nextHeader.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -15f), new Vector2(120f, 22f));
            GameObject nextSwatch = CreateBeveledPanel("NextColorSwatch", nextPanel.transform, Skin.ParchmentCard ?? Skin.BarFill, Color.white);
            SetAnchorPosSize(nextSwatch.GetComponent<RectTransform>(), new Vector2(0.5f, 0.36f), Vector2.zero, new Vector2(114f, 68f));

            var nextIconGo = new GameObject("NextCardIcon", typeof(RectTransform), typeof(Image));
            nextIconGo.transform.SetParent(nextSwatch.transform, false);
            Image nextIconImg = nextIconGo.GetComponent<Image>();
            nextIconImg.sprite = Skin.CardIcons != null && Skin.CardIcons.Length > 0 ? Skin.CardIcons[0] : null;
            nextIconImg.preserveAspect = true;
            nextIconImg.raycastTarget = false;
            SetAnchorPosSize(nextIconGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.65f), Vector2.zero, new Vector2(54f, 42f));

            TMP_Text nextLbl = CreateLabel("NextCardLabel", nextSwatch.transform, "Footman", 13f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#0C1320"), font, null);
            SetAnchorPosSize(nextLbl.rectTransform, new Vector2(0.5f, 0.22f), Vector2.zero, new Vector2(106f, 20f));

            // 3. TRANSIENT BANNERS & DEBUG PANEL
            GameObject countdownBanner = CreateBeveledPanel("CountdownBanner", root, Skin.PlaqueIron ?? Skin.PanelNavy);
            SetAnchorPosSize(countdownBanner.GetComponent<RectTransform>(), new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(230f, 168f));
            countdownBanner.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);
            TMP_Text countdownLbl = CreateLabel("CountdownLabel", countdownBanner.transform, "3", 98f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, Skin.DisplayFontMat);
            StretchFull(countdownLbl.rectTransform);
            countdownBanner.SetActive(false);

            GameObject toastBanner = CreateBeveledPanel("ToastBanner", root, Skin.ButtonRed);
            SetAnchorPosSize(toastBanner.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -134f), new Vector2(540f, 58f));
            toastBanner.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);
            TMP_Text toastLbl = CreateLabel("ToastLabel", toastBanner.transform, "", 24f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.MediumFontMat);
            StretchFull(toastLbl.rectTransform);
            toastBanner.SetActive(false);

            GameObject emoteMenuPanel = CreateBeveledPanel("EmoteMenuBar", safeRt, Skin.PanelNavy);
            SetAnchorPosSize(emoteMenuPanel.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-248f, 232f), new Vector2(396f, 58f));
            string[] emoteTexts = { "GG!", "NICE!", "OOPS!", "WOW!" };
            Button[] emoteOptBtns = new Button[4];
            for (int e = 0; e < 4; e++)
            {
                emoteOptBtns[e] = CreateAnimatedButton($"EmoteBtn_{e}", emoteMenuPanel.transform, emoteTexts[e], Skin.ButtonGold, Color.white, 17f, font, Skin.MediumFontMat);
                SetAnchorPosSize(emoteOptBtns[e].GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(-136f + e * 91f, 0f), new Vector2(84f, 40f));
            }
            emoteMenuPanel.SetActive(false);

            GameObject emotePopupBanner = CreateBeveledPanel("EmotePopupBanner", safeRt, Skin.RibbonGold);
            SetAnchorPosSize(emotePopupBanner.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 224f), new Vector2(260f, 48f));
            emotePopupBanner.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);
            TMP_Text emotePopupLbl = CreateLabel("EmotePopupLabel", emotePopupBanner.transform, "YOU: GG!", 22f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.MediumFontMat);
            StretchFull(emotePopupLbl.rectTransform);
            emotePopupBanner.SetActive(false);

            GameObject debugPanel = CreateBeveledPanel("DebugOverlayPanel", safeRt, Skin.PanelDark, new Color(1f, 1f, 1f, 0.88f));
            SetAnchorPosSize(debugPanel.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(290f, -184f), new Vector2(540f, 108f));
            TMP_Text debugMetricsLbl = CreateLabel("DebugMetrics", debugPanel.transform, "FPS: 60  Tick: 0", 18f, FontStyles.Normal, TextAlignmentOptions.TopLeft, HexColor("#8BF0FF"), font, null);
            RectTransform dRt = debugMetricsLbl.rectTransform;
            dRt.anchorMin = Vector2.zero; dRt.anchorMax = Vector2.one;
            dRt.offsetMin = new Vector2(14f, 10f); dRt.offsetMax = new Vector2(-14f, -10f);
            debugPanel.SetActive(false);

            // 4. PAUSE, HELP & RESULT MODALS
            BuildMatchModals(root, font,
                out GameObject pauseOverlay, out Button resumeBtn, out Button leftToggleBtn, out TMP_Text leftBtnLbl, out Button pauseQuitBtn,
                out GameObject helpOverlay, out Button helpCloseBtn,
                out GameObject resultOverlay, out TMP_Text resTitle, out TMP_Text resSub, out TMP_Text resStats, out Button rematchBtn, out Button watchReplayBtn, out Button resMenuBtn,
                out GameObject rematchOfferOverlay, out TMP_Text rematchOfferLbl, out Button rematchAcceptBtn, out Button rematchDeclineBtn,
                out GameObject rematchNoticeOverlay, out TMP_Text rematchNoticeLbl, out Button rematchNoticeOkBtn);

            var hudView = canvas.gameObject.AddComponent<MatchHudView>();
            hudView.SetTopBarContainer(topBar);
            hudView.SetNextCardIcon(nextIconImg);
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
            hudView.AssignSideTowerHudReferences(
                enemyLeftFill, enemyLeftLbl, enemyRightFill, enemyRightLbl,
                ownLeftFill, ownLeftLbl, ownRightFill, ownRightLbl);
            hudView.AssignM6FeatureReferences(
                crownsLbl, watchReplayBtn, emoteToggleBtn, emoteMenuPanel, emoteOptBtns, emotePopupBanner, emotePopupLbl);
            hudView.AssignRematchModalReferences(
                rematchOfferOverlay, rematchOfferLbl, rematchAcceptBtn, rematchDeclineBtn,
                rematchNoticeOverlay, rematchNoticeLbl, rematchNoticeOkBtn);

            return hudView;
        }

        static CardSlotView CreateCardSlot(string name, RectTransform parent, int slotIndex, Vector2 offset, TMP_FontAsset font)
        {
            string[] defaultNames = { "Footman", "Archer", "Swarm", "Bulwark" };
            string[] defaultCosts = { "2", "3", "3", "5" };
            string previewName = slotIndex < defaultNames.Length ? defaultNames[slotIndex] : "Footman";
            string previewCost = slotIndex < defaultCosts.Length ? defaultCosts[slotIndex] : "2";

            GameObject cardGo = CreateBeveledPanel(name, parent, Skin.CardFrame);
            SetAnchorPosSize(cardGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), offset, new Vector2(164f, 162f));
            Image frameImg = cardGo.GetComponent<Image>();

            GameObject portrait = CreateBeveledPanel("PortraitBg", cardGo.transform, Skin.BarFill, HexColor("#152033"));
            RectTransform pRt = portrait.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.08f, 0.27f);
            pRt.anchorMax = new Vector2(0.92f, 0.92f);
            pRt.offsetMin = Vector2.zero; pRt.offsetMax = Vector2.zero;
            Image portraitImg = portrait.GetComponent<Image>();

            var iconGo = new GameObject("UnitIcon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(portrait.transform, false);
            StretchFull(iconGo.GetComponent<RectTransform>());
            Image iconImg = iconGo.GetComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            if (Skin.CardIcons != null && slotIndex < Skin.CardIcons.Length)
            {
                iconImg.sprite = Skin.CardIcons[slotIndex];
            }

            TMP_Text nameLbl = CreateLabel("Name", cardGo.transform, previewName, 17f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#0C1320"), font, null);
            RectTransform nRt = nameLbl.rectTransform;
            nRt.anchorMin = new Vector2(0.05f, 0.07f);
            nRt.anchorMax = new Vector2(0.95f, 0.27f);
            nRt.offsetMin = Vector2.zero; nRt.offsetMax = Vector2.zero;

            GameObject dimGo = CreatePanel("DimOverlay", cardGo.transform, Vector2.zero, new Color(0.05f, 0.08f, 0.14f, 0.55f));
            StretchFull(dimGo.GetComponent<RectTransform>());
            dimGo.SetActive(false);
            Image dimImg = dimGo.GetComponent<Image>();
            dimImg.raycastTarget = false;

            GameObject progGo = CreatePanel("ProgressBar", cardGo.transform, Vector2.zero, new Color(0.86f, 0.18f, 0.90f, 0.92f));
            RectTransform prRt = progGo.GetComponent<RectTransform>();
            prRt.anchorMin = new Vector2(0.10f, 0.04f);
            prRt.anchorMax = new Vector2(0.90f, 0.08f);
            prRt.offsetMin = Vector2.zero; prRt.offsetMax = Vector2.zero;
            progGo.SetActive(false);
            Image progImg = progGo.GetComponent<Image>();
            progImg.sprite = Skin.BarFill;
            progImg.type = Image.Type.Sliced;
            progImg.raycastTarget = false;

            CreateElixirBadge(cardGo.transform, new Vector2(14f, -12f), 50f, previewCost, 23f, font, out Image badgeImg, out TMP_Text costLbl);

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
            SetAnchorPosSize(costLbl.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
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

        static void CreateMiniTowerBarWidget(
            string name,
            RectTransform parent,
            Vector2 anchor,
            Vector2 pos,
            Vector2 size,
            string initialText,
            Color fillColor,
            TMP_FontAsset font,
            out Image fillImage,
            out TMP_Text hpLabel)
        {
            GameObject container = CreateBeveledPanel(name, parent, Skin.PanelDark);
            SetAnchorPosSize(container.GetComponent<RectTransform>(), anchor, pos, size);

            GameObject fillGo = CreatePanel("Fill", container.transform, Vector2.zero, Color.Lerp(fillColor, Color.white, 0.14f));
            RectTransform fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
            fRt.offsetMin = new Vector2(4f, 4f); fRt.offsetMax = new Vector2(-4f, -4f);
            fillImage = fillGo.GetComponent<Image>();
            fillImage.sprite = Skin.BarFill;
            fillImage.type = Image.Type.Sliced;

            hpLabel = CreateLabel("HpValue", container.transform, initialText, 19f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.MediumFontMat);
            StretchFull(hpLabel.rectTransform);
        }

        static void BuildMiniMenuDiorama(Transform parent, TMP_FontAsset font)
        {
            GameObject ribbon = CreateBeveledPanel("ArenaRibbon", parent, Skin.RibbonBanner ?? Skin.PanelNavy);
            SetAnchorPosSize(ribbon.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 304f), new Vector2(438f, 52f));
            GameObject badge = CreateBeveledPanel("ArenaBadgePill", ribbon.transform, Skin.ButtonGold);
            SetAnchorPosSize(badge.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(78f, 0f), new Vector2(128f, 36f));
            TMP_Text badgeTxt = CreateLabel("ArenaBadgeTxt", badge.transform, "ARENA 1", 17f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#0C1320"), font, null);
            StretchFull(badgeTxt.rectTransform);
            TMP_Text ribbonTxt = CreateLabel("ArenaRibbonTxt", ribbon.transform, "ROYAL TABLETOP", 22f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.MediumFontMat);
            SetAnchorPosSize(ribbonTxt.rectTransform, new Vector2(0.66f, 0.5f), Vector2.zero, new Vector2(264f, 36f));

            GameObject baseB = CreateBeveledPanel("MiniBaseB", parent, Skin.ButtonRed);
            SetAnchorPosSize(baseB.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 246f), new Vector2(316f, 40f));
            baseB.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.IdleFloat, 0f);
            TMP_Text txtB = CreateLabel("TxtB", baseB.transform, "1500 · KING 3000 · 1500", 16f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.MediumFontMat);
            txtB.textWrappingMode = TextWrappingModes.NoWrap;
            StretchFull(txtB.rectTransform);

            var arenaGo = new GameObject("ArenaGraphic", typeof(RectTransform), typeof(Image));
            arenaGo.transform.SetParent(parent, false);
            Image arenaImg = arenaGo.GetComponent<Image>();
            arenaImg.sprite = Skin.ArenaDiorama;
            arenaImg.preserveAspect = true;
            arenaImg.raycastTarget = false;
            SetAnchorPosSize(arenaGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.495f), Vector2.zero, new Vector2(540f, 434f));

            if (Skin.RoyalCrest != null)
            {
                var crestGo = new GameObject("RoyalCrest", typeof(RectTransform), typeof(Image));
                crestGo.transform.SetParent(parent, false);
                Image crestImg = crestGo.GetComponent<Image>();
                crestImg.sprite = Skin.RoyalCrest;
                crestImg.preserveAspect = true;
                crestImg.raycastTarget = false;
                SetAnchorPosSize(crestGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(252f, 198f), new Vector2(134f, 134f));
                crestGo.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.IdleFloat, 0.9f);
            }

            GameObject baseA = CreateBeveledPanel("MiniBaseA", parent, Skin.ButtonBlue);
            SetAnchorPosSize(baseA.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -248f), new Vector2(316f, 40f));
            baseA.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.IdleFloat, 1.4f);
            TMP_Text txtA = CreateLabel("TxtA", baseA.transform, "1500 · KING 3000 · 1500", 16f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, Skin.MediumFontMat);
            txtA.textWrappingMode = TextWrappingModes.NoWrap;
            StretchFull(txtA.rectTransform);
        }

        static void BuildDeckShowcaseModal(
            RectTransform root,
            TMP_FontAsset font,
            out GameObject modal,
            out Button closeBtn,
            out TMP_Text hdrLabel,
            out Button[] cardButtons,
            out Image[] cardFrames,
            out GameObject[] cardBadges)
        {
            modal = CreatePanel("DeckModalBackdrop", root, Vector2.zero, new Color(0.03f, 0.06f, 0.12f, 0.84f));
            StretchFull(modal.GetComponent<RectTransform>());

            GameObject box = CreateBeveledPanel("DeckPanel", modal.transform, Skin.WoodFrame ?? Skin.PanelNavy);
            SetAnchorPosSize(box.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1060f, 700f));
            box.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);

            hdrLabel = CreateLabel("Hdr", box.transform, "ACTIVE 8-CARD DECK  ·  3.75 AVG  (TAP CARD TO SWAP)", 28f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFE596"), font, Skin.MediumFontMat);
            SetAnchorPosSize(hdrLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(960f, 44f));

            string[] names = { "Footman", "Archer", "Swarm x3", "Bulwark", "Skyraider", "Mender", "Mortar", "Warlord", "Fireball", "Frost", "Rage", "Lancer" };
            string[] costs = { "2", "3", "3", "5", "4", "3", "4", "6", "4", "3", "2", "3" };
            string[] roles = { "Melee", "Anti-Air", "Rush", "Tank", "Flyer", "Healer", "Splash", "Heavy", "Blast", "Slow", "Boost", "Charge" };

            cardButtons = new Button[12];
            cardFrames = new Image[12];
            cardBadges = new GameObject[12];

            for (int i = 0; i < 12; i++)
            {
                int col = i % 4;
                int row = i / 4;
                Vector2 pos = new Vector2(-366f + col * 244f, 152f - row * 144f);

                GameObject cardGo = CreateBeveledPanel($"DeckPreview_{i}", box.transform, Skin.CardFrame);
                SetAnchorPosSize(cardGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), pos, new Vector2(218f, 128f));
                Button btn = cardGo.AddComponent<Button>();
                cardGo.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ButtonPress);
                cardButtons[i] = btn;
                cardFrames[i] = cardGo.GetComponent<Image>();

                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(cardGo.transform, false);
                Image iconImg = iconGo.GetComponent<Image>();
                iconImg.sprite = Skin.CardIcons != null && i < Skin.CardIcons.Length ? Skin.CardIcons[i] : null;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                SetAnchorPosSize(iconGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(76f, 68f));

                CreateElixirBadge(cardGo.transform, new Vector2(18f, -18f), 42f, costs[i], 20f, font, out _, out _);

                GameObject badgeGo = CreateBeveledPanel("InDeckBadge", cardGo.transform, Skin.ButtonGold);
                SetAnchorPosSize(badgeGo.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-28f, -18f), new Vector2(46f, 24f));
                TMP_Text badgeLbl = CreateLabel("InLbl", badgeGo.transform, "IN", 14f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#141B29"), font, null);
                StretchFull(badgeLbl.rectTransform);
                badgeGo.SetActive(i < 8);
                cardBadges[i] = badgeGo;

                TMP_Text nLbl = CreateLabel("N", cardGo.transform, $"{names[i]} ({roles[i]})", 15f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#141B29"), font, null);
                nLbl.raycastTarget = false;
                SetAnchorPosSize(nLbl.rectTransform, new Vector2(0.5f, 0.14f), Vector2.zero, new Vector2(204f, 30f));
            }

            closeBtn = CreateAnimatedButton("CloseDeckBtn", box.transform, "BACK TO ARENA", Skin.ButtonBlue, Color.white, 24f, font, Skin.MediumFontMat);
            SetAnchorPosSize(closeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(290f, 64f));
            modal.SetActive(false);
        }

        static void BuildPartyInfoModal(
            RectTransform root,
            TMP_FontAsset font,
            out GameObject modal,
            out Button closeBtn,
            out TMP_Text statusLabel,
            out TMP_Text roomCodeLabel,
            out Button arenaToggleBtn,
            out TMP_Text arenaToggleLabel,
            out Button hostBtn,
            out Button startDuelBtn,
            out TMP_InputField joinInput,
            out Button joinBtn,
            out Button leaveBtn,
            out Button refreshBtn,
            out GameObject roomsSection,
            out TMP_Text roomsEmptyLabel,
            out Button[] roomButtons,
            out TMP_Text[] roomLabels)
        {
            modal = CreatePanel("PartyModalBackdrop", root, Vector2.zero, new Color(0.03f, 0.06f, 0.12f, 0.80f));
            StretchFull(modal.GetComponent<RectTransform>());

            GameObject box = CreateBeveledPanel("PartyPanel", modal.transform, Skin.PanelNavy);
            SetAnchorPosSize(box.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 780f));
            box.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);

            TMP_Text hdr = CreateLabel("Hdr", box.transform, "2-PLAYER MULTIPLAYER DUEL", 33f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, Skin.MediumFontMat);
            SetAnchorPosSize(hdr.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(720f, 46f));

            statusLabel = CreateLabel(
                "PartyStatusLabel",
                box.transform,
                "Host on Wi-Fi / Hotspot, pick an available room, or enter Room Code.",
                20f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                HexColor("#D7ECFF"),
                font,
                null);
            SetAnchorPosSize(statusLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 298f), new Vector2(760f, 38f));

            GameObject codeBanner = CreateBeveledPanel("RoomCodeBanner", box.transform, Skin.CardFrame, HexColor("#102446"));
            SetAnchorPosSize(codeBanner.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 240f), new Vector2(680f, 54f));
            roomCodeLabel = CreateLabel("PartyRoomCodeLabel", codeBanner.transform, "ROOM CODE: -------", 30f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, Skin.MediumFontMat);
            StretchFull(roomCodeLabel.rectTransform);

            arenaToggleBtn = CreateAnimatedButton("PartyArenaToggleButton", box.transform, "Arena: Flat 3D Tabletop", Skin.ButtonNavy, HexColor("#D7ECFF"), 22f, font, Skin.MediumFontMat);
            SetAnchorPosSize(arenaToggleBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 174f), new Vector2(680f, 50f));
            arenaToggleLabel = arenaToggleBtn.GetComponentInChildren<TMP_Text>();

            hostBtn = CreateAnimatedButton("PartyHostButton", box.transform, "HOST ROOM", Skin.ButtonGold, Color.white, 24f, font, Skin.MediumFontMat);
            SetAnchorPosSize(hostBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 108f), new Vector2(420f, 54f));

            startDuelBtn = CreateAnimatedButton("PartyStartDuelButton", box.transform, "START DUEL!", Skin.ButtonGold, Color.white, 24f, font, Skin.MediumFontMat);
            SetAnchorPosSize(startDuelBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 108f), new Vector2(420f, 54f));
            startDuelBtn.gameObject.SetActive(false);

            // Available Wi-Fi / Hotspot Rooms Section + Refresh Button
            roomsSection = CreatePanel("PartyRoomsSection", box.transform, new Vector2(760f, 236f), Color.clear);
            SetAnchorPosSize(roomsSection.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -54f), new Vector2(760f, 236f));
            roomsSection.GetComponent<Image>().raycastTarget = false;

            TMP_Text roomsHdr = CreateLabel("RoomsHeaderLabel", roomsSection.transform, "AVAILABLE WI-FI / HOTSPOT ROOMS", 20f, FontStyles.Bold, TextAlignmentOptions.Left, HexColor("#56CBFF"), font, Skin.MediumFontMat);
            SetAnchorPosSize(roomsHdr.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-100f, 96f), new Vector2(520f, 34f));

            refreshBtn = CreateAnimatedButton("PartyRefreshButton", roomsSection.transform, "REFRESH", Skin.ButtonNavy, HexColor("#56CBFF"), 19f, font, Skin.MediumFontMat);
            SetAnchorPosSize(refreshBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(280f, 96f), new Vector2(168f, 42f));

            GameObject listBox = CreateBeveledPanel("AvailableRoomsPanel", roomsSection.transform, Skin.CardFrame, HexColor("#0C1932"));
            SetAnchorPosSize(listBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(740f, 174f));

            roomsEmptyLabel = CreateLabel(
                "PartyRoomsEmptyLabel",
                listBox.transform,
                "Scanning Wi-Fi / Hotspot for rooms... Tap REFRESH to reload.",
                20f,
                FontStyles.Italic,
                TextAlignmentOptions.Center,
                HexColor("#95B6DC"),
                font,
                null);
            StretchFull(roomsEmptyLabel.rectTransform);
            roomsEmptyLabel.rectTransform.offsetMin = new Vector2(20f, 10f);
            roomsEmptyLabel.rectTransform.offsetMax = new Vector2(-20f, -10f);

            const int maxRows = 3;
            roomButtons = new Button[maxRows];
            roomLabels = new TMP_Text[maxRows];
            for (int i = 0; i < maxRows; i++)
            {
                Button rowBtn = CreateAnimatedButton($"RoomRow_{i}", listBox.transform, string.Empty, Skin.ButtonGreen ?? Skin.ButtonBlue, Color.white, 20f, font, Skin.MediumFontMat);
                SetAnchorPosSize(rowBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 54f - i * 54f), new Vector2(706f, 46f));

                TMP_Text rowInfo = CreateLabel("RoomInfoLabel", rowBtn.transform, "ROOM: ------- · 192.168.43.1", 19f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white, font, Skin.MediumFontMat);
                SetAnchorPosSize(rowInfo.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-52f, 0f), new Vector2(560f, 36f));

                TMP_Text joinBadge = CreateLabel("JoinBadge", rowBtn.transform, "JOIN ->", 19f, FontStyles.Bold, TextAlignmentOptions.Right, HexColor("#FFD22B"), font, Skin.MediumFontMat);
                SetAnchorPosSize(joinBadge.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(276f, 0f), new Vector2(110f, 36f));

                rowBtn.gameObject.SetActive(false);
                roomButtons[i] = rowBtn;
                roomLabels[i] = rowInfo;
            }

            // Join by Code / IP Option
            joinInput = CreateSimpleInputField("PartyJoinInput", box.transform, new Vector2(-125f, -216f), new Vector2(440f, 58f), "Or enter Room Code / IP...", font);
            joinBtn = CreateAnimatedButton("PartyJoinButton", box.transform, "JOIN CODE", Skin.ButtonBlue, Color.white, 22f, font, Skin.MediumFontMat);
            SetAnchorPosSize(joinBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(225f, -216f), new Vector2(230f, 58f));

            leaveBtn = CreateAnimatedButton("PartyLeaveButton", box.transform, "LEAVE ROOM", Skin.ButtonNavy, HexColor("#FF8080"), 21f, font, Skin.MediumFontMat);
            SetAnchorPosSize(leaveBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(-155f, 44f), new Vector2(250f, 56f));
            leaveBtn.gameObject.SetActive(false);

            closeBtn = CreateAnimatedButton("ClosePartyBtn", box.transform, "CLOSE", Skin.ButtonNavy, Color.white, 21f, font, Skin.MediumFontMat);
            SetAnchorPosSize(closeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(155f, 44f), new Vector2(240f, 56f));

            modal.SetActive(false);
        }

        static TMP_InputField CreateSimpleInputField(string name, Transform parent, Vector2 pos, Vector2 size, string placeholderText, TMP_FontAsset font)
        {
            GameObject go = CreateBeveledPanel(name, parent, Skin.CardFrame, HexColor("#0E1E3B"));
            SetAnchorPosSize(go.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), pos, size);

            GameObject viewport = CreatePanel("TextArea", go.transform, Vector2.zero, new Color(1f, 1f, 1f, 0f));
            viewport.AddComponent<RectMask2D>();
            RectTransform vpRt = viewport.GetComponent<RectTransform>();
            StretchFull(vpRt);
            vpRt.offsetMin = new Vector2(18f, 8f);
            vpRt.offsetMax = new Vector2(-18f, -8f);

            TMP_Text placeholder = CreateLabel("Placeholder", viewport.transform, placeholderText, 24f, FontStyles.Italic, TextAlignmentOptions.Left, new Color(0.65f, 0.78f, 0.94f, 0.55f), font, null);
            StretchFull(placeholder.rectTransform);

            TMP_Text text = CreateLabel("Text", viewport.transform, string.Empty, 26f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white, font, null);
            StretchFull(text.rectTransform);

            var input = go.AddComponent<TMP_InputField>();
            input.targetGraphic = go.GetComponent<Image>();
            input.textViewport = vpRt;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.characterLimit = 24;
            input.contentType = TMP_InputField.ContentType.Standard;
            input.lineType = TMP_InputField.LineType.SingleLine;
            return input;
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

            GameObject box = CreateBeveledPanel("SettingsPanel", modal.transform, Skin.PlaqueIron ?? Skin.PanelNavy);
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

            GameObject box = CreateBeveledPanel("HowToPanel", modal.transform, Skin.PlaqueIron ?? Skin.PanelNavy);
            SetAnchorPosSize(box.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(840f, 560f));
            box.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);

            TMP_Text hdr = CreateLabel("Hdr", box.transform, "HOW TO PLAY ARRoyale", 36f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, Skin.MediumFontMat);
            SetAnchorPosSize(hdr.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(640f, 54f));

            string bodyText =
                "1. DEPLOY & POCKET: Energy builds over time (2x Surge in the final 60s). Place troops on your side — down an enemy 1500 HP Lane Tower to unlock Pocket Deploy forward!\n\n" +
                "2. SPELLS & KING TOWER: Fireball, Frost & Rage can be cast anywhere on any lane. The 3000 HP King Tower sleeps until struck or a lane tower falls.\n\n" +
                "3. CUSTOM 8-CARD DECK: Tap any card in 8-Card Deck to build your roster with Footman, Lancer, Warlord & Spells.\n\n" +
                "4. AR & REPLAY: Scan the Battle Mat or tap a table to place the arena, or tap REPLAY in Main Menu to re-watch your last duel.";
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
            out Button watchReplayBtn,
            out Button resMenuBtn,
            out GameObject rematchOfferOverlay,
            out TMP_Text rematchOfferLabel,
            out Button rematchAcceptBtn,
            out Button rematchDeclineBtn,
            out GameObject rematchNoticeOverlay,
            out TMP_Text rematchNoticeLabel,
            out Button rematchNoticeOkBtn)
        {
            pauseOverlay = CreatePanel("PauseOverlay", root, Vector2.zero, new Color(0.03f, 0.06f, 0.12f, 0.78f));
            StretchFull(pauseOverlay.GetComponent<RectTransform>());
            GameObject pBox = CreateBeveledPanel("PauseBox", pauseOverlay.transform, Skin.PlaqueIron ?? Skin.PanelNavy);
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
            GameObject rBox = CreateBeveledPanel("ResultBox", resultOverlay.transform, Skin.PlaqueIron ?? Skin.PanelNavy);
            SetAnchorPosSize(rBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 510f));
            rBox.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);

            resTitle = CreateLabel("ResultTitle", rBox.transform, "VICTORY!", 58f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, Skin.DisplayFontMat);
            SetAnchorPosSize(resTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(680f, 76f));

            resSub = CreateLabel("ResultSub", rBox.transform, "Enemy base destroyed!", 26f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#CFE6FF"), font, Skin.MediumFontMat);
            SetAnchorPosSize(resSub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 84f), new Vector2(700f, 44f));

            resStats = CreateLabel("ResultStats", rBox.transform, "", 22f, FontStyles.Normal, TextAlignmentOptions.Center, Color.white, font, null);
            SetAnchorPosSize(resStats.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(720f, 118f));

            rematchBtn = CreateAnimatedButton("RematchButton", rBox.transform, "REMATCH", Skin.ButtonGold, Color.white, 26f, font, Skin.MediumFontMat);
            SetAnchorPosSize(rematchBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(-234f, 68f), new Vector2(214f, 84f));

            watchReplayBtn = CreateAnimatedButton("WatchReplayButton", rBox.transform, "REPLAY", Skin.ButtonNavy, HexColor("#FFD22B"), 24f, font, Skin.MediumFontMat);
            SetAnchorPosSize(watchReplayBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 68f), new Vector2(204f, 84f));

            resMenuBtn = CreateAnimatedButton("ResultMenuButton", rBox.transform, "MAIN MENU", Skin.ButtonBlue, Color.white, 24f, font, Skin.MediumFontMat);
            SetAnchorPosSize(resMenuBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(234f, 68f), new Vector2(214f, 84f));

            resultOverlay.SetActive(false);

            // Rematch Offer Modal (shown cleanly on opponent's screen with ACCEPT / DECLINE)
            rematchOfferOverlay = CreatePanel("RematchOfferOverlay", root, Vector2.zero, new Color(0.02f, 0.04f, 0.09f, 0.86f));
            StretchFull(rematchOfferOverlay.GetComponent<RectTransform>());
            GameObject offerBox = CreateBeveledPanel("RematchOfferBox", rematchOfferOverlay.transform, Skin.PanelNavy);
            SetAnchorPosSize(offerBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 380f));
            offerBox.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);

            TMP_Text offerTitle = CreateLabel("OfferTitle", offerBox.transform, "REMATCH REQUEST!", 36f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FFD22B"), font, Skin.MediumFontMat);
            SetAnchorPosSize(offerTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(600f, 52f));

            rematchOfferLabel = CreateLabel("OfferBody", offerBox.transform, "Opponent from previous match wants a rematch!", 24f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#E6F2FF"), font, null);
            SetAnchorPosSize(rematchOfferLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 18f), new Vector2(600f, 90f));

            rematchAcceptBtn = CreateAnimatedButton("RematchAcceptButton", offerBox.transform, "ACCEPT", Skin.ButtonGold, Color.white, 26f, font, Skin.MediumFontMat);
            SetAnchorPosSize(rematchAcceptBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(-148f, 60f), new Vector2(256f, 76f));

            rematchDeclineBtn = CreateAnimatedButton("RematchDeclineButton", offerBox.transform, "DECLINE", Skin.ButtonRed, Color.white, 26f, font, Skin.MediumFontMat);
            SetAnchorPosSize(rematchDeclineBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(148f, 60f), new Vector2(256f, 76f));
            rematchOfferOverlay.SetActive(false);

            // Rematch Notice Modal (shown cleanly when opponent declines or leaves)
            rematchNoticeOverlay = CreatePanel("RematchNoticeOverlay", root, Vector2.zero, new Color(0.02f, 0.04f, 0.09f, 0.86f));
            StretchFull(rematchNoticeOverlay.GetComponent<RectTransform>());
            GameObject noticeBox = CreateBeveledPanel("RematchNoticeBox", rematchNoticeOverlay.transform, Skin.PanelNavy);
            SetAnchorPosSize(noticeBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 340f));
            noticeBox.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);

            TMP_Text noticeTitle = CreateLabel("NoticeTitle", noticeBox.transform, "REMATCH DECLINED", 34f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#FF8080"), font, Skin.MediumFontMat);
            SetAnchorPosSize(noticeTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(560f, 48f));

            rematchNoticeLabel = CreateLabel("NoticeBody", noticeBox.transform, "Opponent declined your rematch request.", 24f, FontStyles.Bold, TextAlignmentOptions.Center, HexColor("#E6F2FF"), font, null);
            SetAnchorPosSize(rematchNoticeLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(560f, 80f));

            rematchNoticeOkBtn = CreateAnimatedButton("RematchNoticeOkButton", noticeBox.transform, "OK", Skin.ButtonBlue, Color.white, 26f, font, Skin.MediumFontMat);
            SetAnchorPosSize(rematchNoticeOkBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 56f), new Vector2(240f, 72f));
            rematchNoticeOverlay.SetActive(false);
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

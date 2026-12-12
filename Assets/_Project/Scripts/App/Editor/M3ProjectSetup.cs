using System;
using Lanefront.AR;
using Lanefront.Core;
using Lanefront.Data;
using Lanefront.Presentation;
using Lanefront.UI;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Lanefront.App.Editor
{
    /// <summary>Builds the Milestone M3 Match_AR scene wiring AR Foundation, BattleMat + plane fallback, lighting, torch, and Clash HUD.</summary>
    public static class M3ProjectSetup
    {
        const string MatchArScenePath = "Assets/_Project/Scenes/Match_AR.unity";
        const string ReferenceLibraryPath = "Assets/_Project/Data/ReferenceImageLibrary.asset";
        const string MatchConfigPath = "Assets/_Project/Data/MatchConfig.asset";
        const string PlanePrefabPath = "Assets/_Project/Prefabs/AR/DefaultPlaneVisualizer.prefab";
        const string PlaneMatPath = "Assets/_Project/Art/Materials/M3_PlaneGuide.mat";

        [MenuItem("Lanefront/Setup M3 Scene (Match_AR)")]
        public static void RunFromMenu()
        {
            BuildMatchArScene();
        }

        /// <summary>Batch-mode entrypoint invoked via Unity CLI to build Match_AR and update assets.</summary>
        public static void RunBatch()
        {
            try
            {
                M2ProjectSetup.BuildScenes();
                BuildMatchArScene();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[M3ProjectSetup] Failed: {ex}");
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Captures actual Unity 1280x720 RenderTexture previews of MainMenu, Match_Flat, and Match_AR.</summary>
        public static void CapturePreviewsBatch()
        {
            try
            {
                M2ProjectSetup.BuildScenes();
                BuildMatchArScene();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                string outDir = GetCommandLineArg("-previewOutDir") ?? "Builds/UiPreviews";
                System.IO.Directory.CreateDirectory(outDir);

                CaptureScenePreview("Assets/_Project/Scenes/MainMenu.unity", System.IO.Path.Combine(outDir, "unity_mainmenu.png"), showScanOverlay: false);
                CaptureScenePreview("Assets/_Project/Scenes/Match_Flat.unity", System.IO.Path.Combine(outDir, "unity_match_flat.png"), showScanOverlay: false);
                CaptureScenePreview("Assets/_Project/Scenes/Match_AR.unity", System.IO.Path.Combine(outDir, "unity_match_ar_scan.png"), showScanOverlay: true);
                CaptureAnimationShowcase(System.IO.Path.Combine(outDir, "unity_ui_animations.png"));
                CapturePartyLobbyPreview(System.IO.Path.Combine(outDir, "unity_party_lobby.png"));

                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[M3ProjectSetup] CapturePreviewsBatch failed: {ex}");
                EditorApplication.Exit(1);
            }
        }

        static void CaptureScenePreview(string scenePath, string pngPath, bool showScanOverlay)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            PreparePreviewScene(scenePath, showScanOverlay, out Camera cam, out Canvas _);

            Texture2D tex = RenderCameraToTexture2D(cam, 1280, 720);
            System.IO.File.WriteAllBytes(pngPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log($"[M3ProjectSetup] Saved UI preview {pngPath} from {scene.name}");
        }

        static void CaptureAnimationShowcase(string pngPath)
        {
            const int tileW = 640;
            const int tileH = 360;
            var collage = new Texture2D(tileW * 2, tileH * 2, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave
            };

            // Tile Top-Left: 2P Wi-Fi tab press + Cards tab hover lift
            PreparePreviewScene("Assets/_Project/Scenes/MainMenu.unity", false, out Camera cam, out Canvas canvas);
            ApplyPressedVisual(canvas.transform.Find("SafeAreaRoot/BottomDockBar/MultiplayerButton"));
            ApplyHoveredCardVisual(canvas.transform.Find("SafeAreaRoot/BottomDockBar/DeckFeatureCard"));
            ForceUpdateAllTmpMeshes(canvas);
            BlitTileAndDestroy(collage, 0, tileH, RenderCameraToTexture2D(cam, tileW, tileH));

            // Tile Top-Right: 8-Card Deck modal pop-in
            PreparePreviewScene("Assets/_Project/Scenes/MainMenu.unity", false, out cam, out canvas);
            Transform deckModal = canvas.transform.Find("DeckModalBackdrop");
            if (deckModal != null) deckModal.gameObject.SetActive(true);
            ForceUpdateAllTmpMeshes(canvas);
            BlitTileAndDestroy(collage, tileW, tileH, RenderCameraToTexture2D(cam, tileW, tileH));

            // Tile Bottom-Left: Match_Flat active CardSlot lift & selection ring
            PreparePreviewScene("Assets/_Project/Scenes/Match_Flat.unity", false, out cam, out canvas);
            Transform card0 = canvas.transform.Find("SafeAreaRoot/BottomEdgeBar/HandDockSection/CardSlot_0");
            if (card0 != null)
            {
                RectTransform rt = card0.GetComponent<RectTransform>();
                rt.anchoredPosition += new Vector2(0f, 22f);
                rt.localScale = new Vector3(1.08f, 1.08f, 1f);
                Image img = card0.GetComponent<Image>();
                if (img != null) img.color = new Color(1f, 0.90f, 0.35f, 1f);
            }
            ForceUpdateAllTmpMeshes(canvas);
            BlitTileAndDestroy(collage, 0, 0, RenderCameraToTexture2D(cam, tileW, tileH));

            // Tile Bottom-Right: Settings & AI Difficulty modal pop-in
            PreparePreviewScene("Assets/_Project/Scenes/MainMenu.unity", false, out cam, out canvas);
            Transform settingsModal = canvas.transform.Find("SettingsModalBackdrop");
            if (settingsModal != null) settingsModal.gameObject.SetActive(true);
            ForceUpdateAllTmpMeshes(canvas);
            BlitTileAndDestroy(collage, tileW, 0, RenderCameraToTexture2D(cam, tileW, tileH));

            collage.Apply();
            System.IO.File.WriteAllBytes(pngPath, collage.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(collage);
            Debug.Log($"[M3ProjectSetup] Saved UI animation collage {pngPath}");
        }

        static void CapturePartyLobbyPreview(string pngPath)
        {
            PreparePreviewScene("Assets/_Project/Scenes/MainMenu.unity", false, out Camera cam, out Canvas canvas);
            Transform partyModal = canvas.transform.Find("PartyModalBackdrop");
            if (partyModal != null)
            {
                partyModal.gameObject.SetActive(true);
            }

            ForceUpdateAllTmpMeshes(canvas);
            Texture2D tex = RenderCameraToTexture2D(cam, 1280, 720);
            System.IO.File.WriteAllBytes(pngPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log($"[M3ProjectSetup] Saved Party Lobby preview {pngPath}");
        }

        static void ForceUpdateAllTmpMeshes(Canvas canvas)
        {
            Canvas.ForceUpdateCanvases();
            if (canvas == null) return;
            TMP_Text[] texts = canvas.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null && texts[i].gameObject.activeInHierarchy)
                {
                    texts[i].ForceMeshUpdate(true, true);
                }
            }
        }

        static void PreparePreviewScene(string scenePath, bool showScanOverlay, out Camera cam, out Canvas canvas)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            cam = Camera.main;
            if (cam == null)
            {
                cam = UnityEngine.Object.FindFirstObjectByType<Camera>();
            }

            if (canvas != null)
            {
                if (showScanOverlay)
                {
                    Transform top = canvas.transform.Find("SafeAreaRoot/TopEdgeBar") ?? canvas.transform.Find("TopEdgeBar");
                    Transform bot = canvas.transform.Find("SafeAreaRoot/BottomEdgeBar") ?? canvas.transform.Find("BottomEdgeBar");
                    Transform scan = canvas.transform.Find("ArScanOverlay");
                    if (top != null) top.gameObject.SetActive(false);
                    if (bot != null) bot.gameObject.SetActive(false);
                    if (scan != null)
                    {
                        scan.gameObject.SetActive(true);
                        Transform place = scan.Find("PlaceOnTableButton");
                        if (place != null) place.gameObject.SetActive(true);
                    }
                }
                else if (scenePath.EndsWith("Match_Flat.unity", StringComparison.Ordinal))
                {
                    GameObject bfRoot = GameObject.Find("BattlefieldRoot");
                    MatchConfig cfg = AssetDatabase.LoadAssetAtPath<MatchConfig>(MatchConfigPath);
                    TMP_FontAsset font = M2ProjectSetup.LoadDefaultFont();
                    if (bfRoot != null && cfg != null)
                    {
                        Lanefront.Sim.MatchRules rules = MatchConfigBaker.Bake(cfg);
                        var mapper = new Lanefront.Presentation.BattlefieldMapper(bfRoot.transform, in rules, 0.05f);
                        mapper.ApplyOriginPose(Pose.identity);
                        Lanefront.Presentation.ArenaBoardView.Create(bfRoot.transform, in rules, 0);

                        float sideOffset = Mathf.Min(Lanefront.Sim.SimConstants.SideTowerOffsetS, rules.LaneLength * 0.25f);
                        float sideRad = rules.BaseRadius * Lanefront.Sim.SimConstants.SideTowerRadiusScale;
                        byte rightLane = (byte)Mathf.Max(1, rules.LaneCount - 1);
                        var kA = Lanefront.Presentation.BaseView.Create(bfRoot.transform, 0, mapper.SimToLocalKing(0f), rules.BaseRadius, font, Lanefront.Sim.SimConstants.KingLaneSentinel, true);
                        var kB = Lanefront.Presentation.BaseView.Create(bfRoot.transform, 1, mapper.SimToLocalKing(rules.LaneLength), rules.BaseRadius, font, Lanefront.Sim.SimConstants.KingLaneSentinel, true);
                        var lA = Lanefront.Presentation.BaseView.Create(bfRoot.transform, 0, mapper.SimToLocal(0, sideOffset), sideRad, font, 0, false);
                        var rA = Lanefront.Presentation.BaseView.Create(bfRoot.transform, 0, mapper.SimToLocal(rightLane, sideOffset), sideRad, font, rightLane, false);
                        var lB = Lanefront.Presentation.BaseView.Create(bfRoot.transform, 1, mapper.SimToLocal(0, rules.LaneLength - sideOffset), sideRad, font, 0, false);
                        var rB = Lanefront.Presentation.BaseView.Create(bfRoot.transform, 1, mapper.SimToLocal(rightLane, rules.LaneLength - sideOffset), sideRad, font, rightLane, false);
                        kA.UpdateBase(3000f, 3000f, 0f, cam != null ? cam.transform : null);
                        kB.UpdateBase(3000f, 3000f, 0f, cam != null ? cam.transform : null);
                        lA.UpdateBase(1500f, 1500f, 0f, cam != null ? cam.transform : null);
                        rA.UpdateBase(1500f, 1500f, 0f, cam != null ? cam.transform : null);
                        lB.UpdateBase(1500f, 1500f, 0f, cam != null ? cam.transform : null);
                        rB.UpdateBase(1500f, 1500f, 0f, cam != null ? cam.transform : null);

                        // Preview 2 sculpted 3D troop models right on Left & Right lanes
                        var mA = Lanefront.Presentation.UnitView.CreatePreviewModel(bfRoot.transform, 0, 0, Color.white);
                        mA.transform.localPosition = mapper.SimToLocal(0, 5.2f, 0f);
                        mA.transform.localScale = Vector3.one * Lanefront.Presentation.UnitView.MiniatureScaleMultiplier;
                        var mB = Lanefront.Presentation.UnitView.CreatePreviewModel(bfRoot.transform, 7, 1, Color.white);
                        mB.transform.localPosition = mapper.SimToLocal(rightLane, 10.6f, 0f);
                        mB.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                        mB.transform.localScale = Vector3.one * Lanefront.Presentation.UnitView.MiniatureScaleMultiplier;
                    }
                }
            }

            if (cam != null)
            {
                cam.transform.position = new Vector3(0f, 0.72f, -0.78f);
                cam.transform.LookAt(Vector3.zero);
                if (showScanOverlay)
                {
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0.24f, 0.19f, 0.14f, 1f);
                }
            }

            if (canvas != null && cam != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 0.5f;
                ForceUpdateAllTmpMeshes(canvas);
            }
        }

        static void ApplyPressedVisual(Transform target)
        {
            if (target == null) return;
            RectTransform rt = target.GetComponent<RectTransform>();
            rt.localScale = new Vector3(0.92f, 0.92f, 1f);
            rt.anchoredPosition += new Vector2(0f, -5f);
            Image img = target.GetComponent<Image>();
            if (img != null)
            {
                if (img.sprite == null && img.color.a < 0.05f && M2ProjectSetup.Skin?.DockTabActive != null)
                {
                    img.sprite = M2ProjectSetup.Skin.DockTabActive;
                    img.type = Image.Type.Sliced;
                    img.color = new Color(0.88f, 0.94f, 1f, 0.9f);
                }
                else if (img.color.a >= 0.05f)
                {
                    img.color = new Color(0.92f, 0.92f, 0.92f, 1f);
                }
            }
        }

        static void ApplyHoveredCardVisual(Transform target)
        {
            if (target == null) return;
            RectTransform rt = target.GetComponent<RectTransform>();
            rt.localScale = new Vector3(1.06f, 1.06f, 1f);
            rt.anchoredPosition += new Vector2(0f, 6f);
            Image img = target.GetComponent<Image>();
            if (img != null)
            {
                if (img.sprite == null && img.color.a < 0.05f && M2ProjectSetup.Skin?.DockTabActive != null)
                {
                    img.sprite = M2ProjectSetup.Skin.DockTabActive;
                    img.type = Image.Type.Sliced;
                    img.color = new Color(1.0f, 0.95f, 0.72f, 0.95f);
                }
                else if (img.color.a >= 0.05f)
                {
                    img.color = new Color(1.0f, 0.96f, 0.76f, 1f);
                }
            }
        }

        static void BlitTileAndDestroy(Texture2D dest, int destX, int destY, Texture2D src)
        {
            dest.SetPixels(destX, destY, src.width, src.height, src.GetPixels());
            UnityEngine.Object.DestroyImmediate(src);
        }

        static Texture2D RenderCameraToTexture2D(Camera cam, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();

            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            return tex;
        }

        static string GetCommandLineArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.Ordinal))
                {
                    return args[i + 1];
                }
            }

            return null;
        }

        public static void BuildMatchArScene()
        {
            TMP_FontAsset font = M2ProjectSetup.LoadDefaultFont();
            XRReferenceImageLibrary referenceLibrary = AssetDatabase.LoadAssetAtPath<XRReferenceImageLibrary>(ReferenceLibraryPath);
            GameObject planePrefab = GetOrCreatePlaneVisualizerPrefab();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Directional light driven dynamically by ARLightEstimationDriver + crisp tabletop bounce fill light
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.97f, 0.92f);
            light.intensity = 1.45f;
            light.shadows = LightShadows.Hard;
            lightGo.transform.rotation = Quaternion.Euler(52f, -28f, 0f);
            lightGo.AddComponent<UniversalAdditionalLightData>();

            var fillLightGo = new GameObject("Fill Light");
            var fillLight = fillLightGo.AddComponent<Light>();
            fillLight.type = LightType.Directional;
            fillLight.color = new Color(0.84f, 0.90f, 1f);
            fillLight.intensity = 0.50f;
            fillLight.shadows = LightShadows.None;
            fillLightGo.transform.rotation = Quaternion.Euler(38f, 148f, 0f);
            fillLightGo.AddComponent<UniversalAdditionalLightData>();

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.ambientSkyColor = new Color(0.86f, 0.90f, 0.96f);
            RenderSettings.ambientEquatorColor = new Color(0.68f, 0.72f, 0.78f);
            RenderSettings.ambientGroundColor = new Color(0.44f, 0.42f, 0.40f);

            var arSessionGo = new GameObject("AR Session", typeof(ARSession), typeof(ARInputManager));

            var originGo = new GameObject("XR Origin", typeof(XROrigin));
            var offsetGo = new GameObject("Camera Offset");
            offsetGo.transform.SetParent(originGo.transform, false);

            var camGo = new GameObject(
                "Main Camera",
                typeof(Camera),
                typeof(AudioListener),
                typeof(ARCameraManager),
                typeof(ARCameraBackground),
                typeof(AROcclusionManager),
                typeof(TrackedPoseDriver),
                typeof(UniversalAdditionalCameraData));
            camGo.transform.SetParent(offsetGo.transform, false);
            camGo.tag = "MainCamera";

            var camera = camGo.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Color;
            camera.backgroundColor = Color.black;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 12f;

            var tpd = camGo.GetComponent<TrackedPoseDriver>();
            tpd.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            tpd.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            var posAction = new InputAction("Position", binding: "<XRHMD>/centerEyePosition", expectedControlType: "Vector3");
            posAction.AddBinding("<HandheldARInputDevice>/devicePosition");
            var rotAction = new InputAction("Rotation", binding: "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion");
            rotAction.AddBinding("<HandheldARInputDevice>/deviceRotation");
            tpd.positionInput = new InputActionProperty(posAction);
            tpd.rotationInput = new InputActionProperty(rotAction);

            var xrOrigin = originGo.GetComponent<XROrigin>();
            xrOrigin.CameraFloorOffsetObject = offsetGo;
            xrOrigin.Camera = camera;

            var arCamMgr = camGo.GetComponent<ARCameraManager>();
            arCamMgr.autoFocusRequested = true;
            var occlusionMgr = camGo.GetComponent<AROcclusionManager>();
            occlusionMgr.requestedEnvironmentDepthMode = EnvironmentDepthMode.Disabled;
            occlusionMgr.requestedOcclusionPreferenceMode = OcclusionPreferenceMode.NoOcclusion;
            occlusionMgr.requestedHumanStencilMode = HumanSegmentationStencilMode.Disabled;
            occlusionMgr.requestedHumanDepthMode = HumanSegmentationDepthMode.Disabled;

            var planeManager = originGo.AddComponent<ARPlaneManager>();
            planeManager.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            planeManager.planePrefab = planePrefab;

            var trackedImageManager = originGo.AddComponent<ARTrackedImageManager>();
            trackedImageManager.referenceLibrary = referenceLibrary;
            trackedImageManager.requestedMaxNumberOfMovingImages = 1;

            var anchorManager = originGo.AddComponent<ARAnchorManager>();
            var raycastManager = originGo.AddComponent<ARRaycastManager>();

            var arSystemsGo = new GameObject("ARSystems");
            var sharedOrigin = arSystemsGo.AddComponent<SharedOriginAnchor>();
            sharedOrigin.ConfigureReferences(trackedImageManager, anchorManager, planeManager, raycastManager, camera);
            sharedOrigin.ConfigureSession(arSessionGo.GetComponent<ARSession>());

            var torchCtrl = arSystemsGo.AddComponent<ARCameraTorchController>();
            torchCtrl.Configure(arCamMgr);

            var lightDriver = arSystemsGo.AddComponent<ARLightEstimationDriver>();
            lightDriver.Configure(arCamMgr, light);

            var occlusionCtrl = arSystemsGo.AddComponent<AROcclusionController>();
            occlusionCtrl.Configure(occlusionMgr);

            var battlefieldRoot = new GameObject("BattlefieldRoot").transform;
            var poolRoot = new GameObject("Pools").transform;

            M2ProjectSetup.CreateEventSystem();
            MatchHudView hudView = M2ProjectSetup.BuildMatchHudCanvas(font);
            AddArControlsToHud(hudView, font);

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
                orbitCamera: null,
                camera,
                light,
                battlefieldRoot,
                poolRoot,
                font);
            installer.ConfigureArReferences(isArMode: true, torchCtrl, occlusionCtrl);
            installer.ConfigureMatchAudio(matchAudio);

            arSessionGo.name = "AR Session";
            EditorSceneManager.SaveScene(scene, MatchArScenePath);
            Debug.Log("[M3ProjectSetup] Match_AR scene updated cleanly with BattleMat + plane placement + Clash HUD + Torch.");
        }

        static void AddArControlsToHud(MatchHudView hudView, TMP_FontAsset font)
        {
            ClashUiSkinGenerator.UiSkinPack skin = M2ProjectSetup.Skin;
            Transform root = hudView.transform;
            Transform topBar = root.Find("SafeAreaRoot/TopEdgeBar") ?? root.Find("TopEdgeBar");
            Transform pauseOverlay = root.Find("PauseOverlay");
            Transform pauseBox = pauseOverlay != null ? pauseOverlay.Find("PauseBox") : null;

            Button reanchorBtn = M2ProjectSetup.CreateClashButton(
                "ReanchorButton", topBar, "MAT", skin.ButtonBronze ?? skin.ButtonNavy, Color.white, 20f, font);
            M2ProjectSetup.SetAnchorPosSize(reanchorBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-422f, 0f), new Vector2(78f, 70f));

            Button torchBtn = M2ProjectSetup.CreateClashButton(
                "FlashlightButton", topBar, "TORCH", skin.ButtonBronze ?? skin.ButtonNavy, Color.white, 17f, font);
            M2ProjectSetup.SetAnchorPosSize(torchBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-518f, 0f), new Vector2(96f, 70f));
            Image torchBg = torchBtn.GetComponent<Image>();
            TMP_Text torchLbl = torchBtn.GetComponentInChildren<TMP_Text>();

            Button occlusionBtn = null;
            TMP_Text occlusionLbl = null;
            Button scaleDownBtn = null;
            Button scaleUpBtn = null;
            TMP_Text scaleValLbl = null;

            if (pauseBox != null)
            {
                RectTransform pBoxRt = pauseBox.GetComponent<RectTransform>();
                pBoxRt.sizeDelta = new Vector2(590f, 600f);

                Transform resumeTf = pauseBox.Find("ResumeButton");
                if (resumeTf != null) resumeTf.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 154f);

                Transform leftTf = pauseBox.Find("LeftHandedButton");
                if (leftTf != null) leftTf.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 66f);

                occlusionBtn = M2ProjectSetup.CreateClashButton(
                    "OcclusionToggleButton", pauseBox, "AR Depth Occlusion: ON", skin.ButtonNavy, Color.white, 22f, font);
                M2ProjectSetup.SetAnchorPosSize(occlusionBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -18f), new Vector2(440f, 66f));
                occlusionLbl = occlusionBtn.GetComponentInChildren<TMP_Text>();

                scaleValLbl = M2ProjectSetup.CreateLabel("ScaleValueLabel", pauseBox, "Scale: 0.05 (0.80m)", 22f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, skin.MediumFontMat);
                M2ProjectSetup.SetAnchorPosSize(scaleValLbl.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -96f), new Vector2(260f, 52f));

                scaleDownBtn = M2ProjectSetup.CreateClashButton(
                    "ScaleDownButton", pauseBox, "-", skin.ButtonNavy, Color.white, 30f, font);
                M2ProjectSetup.SetAnchorPosSize(scaleDownBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(-175f, -96f), new Vector2(78f, 58f));

                scaleUpBtn = M2ProjectSetup.CreateClashButton(
                    "ScaleUpButton", pauseBox, "+", skin.ButtonNavy, Color.white, 30f, font);
                M2ProjectSetup.SetAnchorPosSize(scaleUpBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(175f, -96f), new Vector2(78f, 58f));

                Transform quitTf = pauseBox.Find("QuitMatchButton");
                if (quitTf != null) quitTf.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -194f);
            }

            // AR Scanning Overlay matching Screen 3 (Gold Reticle + Flashlight icon + Dark-Navy Status Card)
            var scanOverlay = new GameObject("ArScanOverlay", typeof(RectTransform));
            scanOverlay.transform.SetParent(root, false);
            RectTransform scanRt = scanOverlay.GetComponent<RectTransform>();
            M2ProjectSetup.StretchFull(scanRt);

            BuildScanReticleCorners(scanRt);

            Button scanMenuBtn = M2ProjectSetup.CreateClashButton(
                "ArScanMenuButton", scanRt, "BACK", skin.ButtonNavy, Color.white, 22f, font);
            M2ProjectSetup.SetAnchorPosSize(scanMenuBtn.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(104f, -54f), new Vector2(148f, 70f));

            Button scanTorchBtn = M2ProjectSetup.CreateClashButton(
                "ArScanFlashlightButton", scanRt, "", skin.ButtonNavy, Color.white, 20f, font);
            M2ProjectSetup.SetAnchorPosSize(scanTorchBtn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-78f, -54f), new Vector2(84f, 72f));
            Image scanTorchBg = scanTorchBtn.GetComponent<Image>();
            var torchIconGo = new GameObject("TorchIcon", typeof(RectTransform), typeof(Image));
            torchIconGo.transform.SetParent(scanTorchBtn.transform, false);
            Image tImg = torchIconGo.GetComponent<Image>();
            tImg.sprite = skin.IconTorch;
            tImg.preserveAspect = true;
            tImg.raycastTarget = false;
            M2ProjectSetup.SetAnchorPosSize(torchIconGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));

            Button placeTableBtn = M2ProjectSetup.CreateAnimatedButton(
                "PlaceOnTableButton", scanRt, "PLACE ARENA HERE", skin.ButtonGold, Color.white, 24f, font, skin.MediumFontMat, UiAnimPreset.PrimaryCtaPulse);
            M2ProjectSetup.SetAnchorPosSize(placeTableBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 180f), new Vector2(480f, 76f));
            placeTableBtn.gameObject.SetActive(false);

            GameObject statusCard = M2ProjectSetup.CreateBeveledPanel("ArScanStatusCard", scanRt, skin.PanelNavy, new Color(1f, 1f, 1f, 0.94f));
            M2ProjectSetup.SetAnchorPosSize(statusCard.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 74f), new Vector2(880f, 84f));
            statusCard.GetComponent<Image>().raycastTarget = false;
            statusCard.AddComponent<UiInteractiveAnimator>().Configure(UiAnimPreset.ModalPopIn);
            TMP_Text scanStatusLbl = M2ProjectSetup.CreateLabel(
                "ArScanStatusLabel", statusCard.transform, "Tap anywhere on your table or floor to place the shadow arena", 24f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, skin.MediumFontMat);
            scanStatusLbl.raycastTarget = false;
            M2ProjectSetup.StretchFull(scanStatusLbl.rectTransform);
            scanOverlay.SetActive(false);

            // Off-screen AR Battle Arena directional guide pill (auto-shows only when anchored arena is outside view).
            GameObject guideGo = M2ProjectSetup.CreateBeveledPanel("ArArenaGuide", root, skin.PanelNavy, new Color(0.08f, 0.14f, 0.28f, 0.94f));
            RectTransform guideRt = guideGo.GetComponent<RectTransform>();
            M2ProjectSetup.SetAnchorPosSize(guideRt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(340f, 68f));

            var arrowRootGo = new GameObject("GuideArrowRoot", typeof(RectTransform));
            arrowRootGo.transform.SetParent(guideGo.transform, false);
            RectTransform guideArrowRt = arrowRootGo.GetComponent<RectTransform>();
            M2ProjectSetup.SetAnchorPosSize(guideArrowRt, new Vector2(0f, 0.5f), new Vector2(38f, 0f), new Vector2(36f, 36f));
            BuildChevronArm("ArmTop", guideArrowRt, -42f, new Vector2(2f, 6f), M2ProjectSetup.HexColor("#FFD22B"));
            BuildChevronArm("ArmBot", guideArrowRt, 42f, new Vector2(2f, -6f), M2ProjectSetup.HexColor("#FFD22B"));

            TMP_Text guideLbl = M2ProjectSetup.CreateLabel("GuideLabel", guideGo.transform, "ARENA  1.0m", 22f, FontStyles.Bold, TextAlignmentOptions.Left, M2ProjectSetup.HexColor("#FFD22B"), font, skin.MediumFontMat);
            M2ProjectSetup.SetAnchorPosSize(guideLbl.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(28f, 0f), new Vector2(246f, 44f));
            guideGo.SetActive(false);

            hudView.AssignArReferences(
                torchBtn, torchBg, torchLbl, reanchorBtn,
                scanOverlay, scanStatusLbl, placeTableBtn,
                scanTorchBtn, scanTorchBg, scanMenuBtn,
                occlusionBtn, occlusionLbl, scaleDownBtn, scaleUpBtn, scaleValLbl,
                guideGo, guideRt, guideArrowRt, guideLbl);
        }

        static void BuildChevronArm(string name, Transform parent, float zDeg, Vector2 offset, Color color)
        {
            GameObject arm = M2ProjectSetup.CreatePanel(name, parent, new Vector2(20f, 6f), color);
            RectTransform rt = arm.GetComponent<RectTransform>();
            M2ProjectSetup.SetAnchorPosSize(rt, new Vector2(0.5f, 0.5f), offset, new Vector2(20f, 6f));
            rt.localRotation = Quaternion.Euler(0f, 0f, zDeg);
            arm.GetComponent<Image>().raycastTarget = false;
        }

        static void BuildScanReticleCorners(RectTransform parent)
        {
            Color cornerColor = M2ProjectSetup.HexColor("#FFD22B");
            Vector2[] anchors =
            {
                new Vector2(-220f, 145f),
                new Vector2(220f, 145f),
                new Vector2(-220f, -65f),
                new Vector2(220f, -65f)
            };

            for (int i = 0; i < anchors.Length; i++)
            {
                float sx = anchors[i].x < 0f ? 1f : -1f;
                float sy = anchors[i].y > 0f ? -1f : 1f;

                GameObject hBar = M2ProjectSetup.CreatePanel($"ReticleH_{i}", parent, new Vector2(48f, 6f), cornerColor);
                M2ProjectSetup.SetAnchorPosSize(hBar.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), anchors[i] + new Vector2(sx * 21f, 0f), new Vector2(48f, 6f));
                hBar.GetComponent<Image>().raycastTarget = false;

                GameObject vBar = M2ProjectSetup.CreatePanel($"ReticleV_{i}", parent, new Vector2(6f, 48f), cornerColor);
                M2ProjectSetup.SetAnchorPosSize(vBar.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), anchors[i] + new Vector2(0f, sy * 21f), new Vector2(6f, 48f));
                vBar.GetComponent<Image>().raycastTarget = false;
            }
        }

        static GameObject GetOrCreatePlaneVisualizerPrefab()
        {
            M2ProjectSetup.EnsureFolder("Assets/_Project", "Prefabs");
            M2ProjectSetup.EnsureFolder("Assets/_Project/Prefabs", "AR");
            M2ProjectSetup.EnsureFolder("Assets/_Project/Art", "Materials");

            Material planeMat = AssetDatabase.LoadAssetAtPath<Material>(PlaneMatPath);
            if (planeMat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                planeMat = new Material(shader);
                planeMat.color = new Color(0.18f, 0.65f, 1f, 0.22f);
                planeMat.SetFloat("_Surface", 1f);
                planeMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                planeMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                planeMat.SetInt("_ZWrite", 0);
                planeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                planeMat.renderQueue = (int)RenderQueue.Transparent;
                AssetDatabase.CreateAsset(planeMat, PlaneMatPath);
            }

            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PlanePrefabPath);
            if (existing != null)
            {
                MeshRenderer existingMr = existing.GetComponent<MeshRenderer>();
                if (existingMr != null && (existingMr.shadowCastingMode != ShadowCastingMode.Off || existingMr.receiveShadows))
                {
                    existingMr.shadowCastingMode = ShadowCastingMode.Off;
                    existingMr.receiveShadows = false;
                    EditorUtility.SetDirty(existing);
                }
                return existing;
            }

            var go = new GameObject("DefaultPlaneVisualizer", typeof(ARPlane), typeof(ARPlaneMeshVisualizer), typeof(MeshRenderer), typeof(MeshFilter), typeof(MeshCollider));
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = planeMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, PlanePrefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return saved;
        }
    }
}

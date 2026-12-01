using System;
using Lanefront.AR;
using Lanefront.Core;
using Lanefront.Data;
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

        public static void BuildMatchArScene()
        {
            TMP_FontAsset font = M2ProjectSetup.LoadDefaultFont();
            XRReferenceImageLibrary referenceLibrary = AssetDatabase.LoadAssetAtPath<XRReferenceImageLibrary>(ReferenceLibraryPath);
            GameObject planePrefab = GetOrCreatePlaneVisualizerPrefab();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Directional light driven dynamically by ARLightEstimationDriver
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.90f);
            light.intensity = 1.1f;
            light.shadows = LightShadows.Hard;
            lightGo.transform.rotation = Quaternion.Euler(48f, -28f, 0f);
            lightGo.AddComponent<UniversalAdditionalLightData>();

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
            var occlusionMgr = camGo.GetComponent<AROcclusionManager>();
            occlusionMgr.requestedEnvironmentDepthMode = EnvironmentDepthMode.Fastest;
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

            arSessionGo.name = "AR Session";
            EditorSceneManager.SaveScene(scene, MatchArScenePath);
            Debug.Log("[M3ProjectSetup] Match_AR scene updated cleanly with BattleMat + plane placement + Clash HUD + Torch.");
        }

        static void AddArControlsToHud(MatchHudView hudView, TMP_FontAsset font)
        {
            Transform root = hudView.transform;
            Transform topBar = root.Find("TopEdgeBar");
            Transform pauseOverlay = root.Find("PauseOverlay");
            Transform pauseBox = pauseOverlay != null ? pauseOverlay.Find("PauseBox") : null;

            Button reanchorBtn = M2ProjectSetup.CreateClashButton(
                "ReanchorButton", topBar, "MAT", M2ProjectSetup.HexColor("#2A486B"), M2ProjectSetup.HexColor("#0A1320"), Color.white, 20f, font);
            M2ProjectSetup.SetAnchorPosSize(reanchorBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-212f, 0f), new Vector2(76f, 62f));

            Button torchBtn = M2ProjectSetup.CreateClashButton(
                "FlashlightButton", topBar, "TORCH", M2ProjectSetup.HexColor("#2A486B"), M2ProjectSetup.HexColor("#0A1320"), Color.white, 17f, font);
            M2ProjectSetup.SetAnchorPosSize(torchBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-304f, 0f), new Vector2(92f, 62f));
            Image torchBg = torchBtn.GetComponent<Image>();
            TMP_Text torchLbl = torchBtn.GetComponentInChildren<TMP_Text>();

            // Expand PauseBox slightly to hold AR Occlusion + Scale controls cleanly
            Button occlusionBtn = null;
            TMP_Text occlusionLbl = null;
            Button scaleDownBtn = null;
            Button scaleUpBtn = null;
            TMP_Text scaleValLbl = null;

            if (pauseBox != null)
            {
                RectTransform pBoxRt = pauseBox.GetComponent<RectTransform>();
                pBoxRt.sizeDelta = new Vector2(580f, 590f);

                Transform resumeTf = pauseBox.Find("ResumeButton");
                if (resumeTf != null) resumeTf.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 150f);

                Transform leftTf = pauseBox.Find("LeftHandedButton");
                if (leftTf != null) leftTf.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 64f);

                occlusionBtn = M2ProjectSetup.CreateClashButton(
                    "OcclusionToggleButton", pauseBox, "AR Depth Occlusion: ON", M2ProjectSetup.HexColor("#27466B"), M2ProjectSetup.HexColor("#0A1320"), Color.white, 22f, font);
                M2ProjectSetup.SetAnchorPosSize(occlusionBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -18f), new Vector2(440f, 64f));
                occlusionLbl = occlusionBtn.GetComponentInChildren<TMP_Text>();

                scaleValLbl = M2ProjectSetup.CreateLabel("ScaleValueLabel", pauseBox, "Scale: 0.05 (0.80m)", 22f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, outline: true);
                M2ProjectSetup.SetAnchorPosSize(scaleValLbl.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -96f), new Vector2(260f, 52f));

                scaleDownBtn = M2ProjectSetup.CreateClashButton(
                    "ScaleDownButton", pauseBox, "-", M2ProjectSetup.HexColor("#27466B"), M2ProjectSetup.HexColor("#0A1320"), Color.white, 30f, font);
                M2ProjectSetup.SetAnchorPosSize(scaleDownBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(-175f, -96f), new Vector2(76f, 56f));

                scaleUpBtn = M2ProjectSetup.CreateClashButton(
                    "ScaleUpButton", pauseBox, "+", M2ProjectSetup.HexColor("#27466B"), M2ProjectSetup.HexColor("#0A1320"), Color.white, 30f, font);
                M2ProjectSetup.SetAnchorPosSize(scaleUpBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(175f, -96f), new Vector2(76f, 56f));

                Transform quitTf = pauseBox.Find("QuitMatchButton");
                if (quitTf != null) quitTf.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -190f);
            }

            // AR Scanning & Placement Overlay (visible before BattleMat / table lock, keeps center camera open)
            var scanOverlay = new GameObject("ArScanOverlay", typeof(RectTransform));
            scanOverlay.transform.SetParent(root, false);
            RectTransform scanRt = scanOverlay.GetComponent<RectTransform>();
            M2ProjectSetup.StretchFull(scanRt);

            BuildScanReticleCorners(scanRt);

            Button scanMenuBtn = M2ProjectSetup.CreateClashButton(
                "ArScanMenuButton", scanRt, "MENU", M2ProjectSetup.HexColor("#2A486B"), M2ProjectSetup.HexColor("#0A1320"), Color.white, 22f, font);
            M2ProjectSetup.SetAnchorPosSize(scanMenuBtn.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(115f, -135f), new Vector2(150f, 68f));

            Button scanTorchBtn = M2ProjectSetup.CreateClashButton(
                "ArScanFlashlightButton", scanRt, "TORCH", M2ProjectSetup.HexColor("#2A486B"), M2ProjectSetup.HexColor("#0A1320"), Color.white, 20f, font);
            M2ProjectSetup.SetAnchorPosSize(scanTorchBtn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-115f, -135f), new Vector2(150f, 68f));
            Image scanTorchBg = scanTorchBtn.GetComponent<Image>();

            Button placeTableBtn = M2ProjectSetup.CreateClashButton(
                "PlaceOnTableButton", scanRt, "TAP TABLE TO PLACE", M2ProjectSetup.HexColor("#FFB703"), M2ProjectSetup.HexColor("#7A4200"), Color.white, 26f, font);
            M2ProjectSetup.SetAnchorPosSize(placeTableBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 290f), new Vector2(420f, 76f));
            placeTableBtn.gameObject.SetActive(false);

            GameObject statusCard = M2ProjectSetup.CreateBeveledPanel("ArScanStatusCard", scanRt, new Color(0.06f, 0.11f, 0.19f, 0.90f), M2ProjectSetup.HexColor("#1CA3FF"));
            M2ProjectSetup.SetAnchorPosSize(statusCard.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 202f), new Vector2(780f, 76f));
            TMP_Text scanStatusLbl = M2ProjectSetup.CreateLabel(
                "ArScanStatusLabel", statusCard.transform, "Point camera at printed Battle Mat (A4) or flat table", 24f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, font, outline: true);
            M2ProjectSetup.StretchFull(scanStatusLbl.rectTransform);
            scanOverlay.SetActive(false);

            hudView.AssignArReferences(
                torchBtn, torchBg, torchLbl, reanchorBtn,
                scanOverlay, scanStatusLbl, placeTableBtn,
                scanTorchBtn, scanTorchBg, scanMenuBtn,
                occlusionBtn, occlusionLbl, scaleDownBtn, scaleUpBtn, scaleValLbl);
        }

        static void BuildScanReticleCorners(RectTransform parent)
        {
            Color cornerColor = new Color(0.32f, 0.78f, 1f, 0.85f);
            Vector2[] anchors =
            {
                new Vector2(-210f, 150f),
                new Vector2(210f, 150f),
                new Vector2(-210f, -90f),
                new Vector2(210f, -90f)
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
                return existing;
            }

            var go = new GameObject("DefaultPlaneVisualizer", typeof(ARPlane), typeof(ARPlaneMeshVisualizer), typeof(MeshRenderer), typeof(MeshFilter), typeof(MeshCollider));
            go.GetComponent<MeshRenderer>().sharedMaterial = planeMat;
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, PlanePrefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return saved;
        }
    }
}

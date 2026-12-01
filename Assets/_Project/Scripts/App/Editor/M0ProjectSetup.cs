using System;
using System.IO;
using Lanefront.AR;
using Lanefront.Core;
using Lanefront.UI;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEditor.XR.ARCore;
using UnityEditor.XR.ARSubsystems;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.ARCore;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

namespace Lanefront.App.Editor
{
    /// <summary>Idempotent Milestone M0 project, URP, ARCore, XR, and scene configurator.</summary>
    public static class M0ProjectSetup
    {
        const string BattleMatTexturePath = "Assets/_Project/Data/BattleMat.png";
        const string ReferenceLibraryPath = "Assets/_Project/Data/ReferenceImageLibrary.asset";
        const string SettingsTargetDir = "Assets/_Project/Settings";
        const string ScenesDir = "Assets/_Project/Scenes";
        const string MaterialsDir = "Assets/_Project/Art/Materials";

        /// <summary>Menu entry to run full M0 setup inside the Unity Editor.</summary>
        [MenuItem("Lanefront/Setup M0 Project")]
        public static void RunFromMenu()
        {
            ConfigureAll();
        }

        /// <summary>Batch-mode entry point invoked via Unity CLI.</summary>
        public static void RunBatch()
        {
            ConfigureAll();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        static void ConfigureAll()
        {
            ImportTmpEssentialsIfMissing();
            CleanupTemplateClutter();
            MoveUrpSettingsToProjectFolder();
            ConfigureUrpAssets();
            ConfigurePlayerAndAndroidSettings();
            ConfigureXrAndArCore();
            XRReferenceImageLibrary referenceLibrary = CreateOrUpdateReferenceImageLibrary();
            CreateOrUpdateScenes(referenceLibrary);
            AssetDatabase.SaveAssets();
            Debug.Log("[M0ProjectSetup] M0 setup completed cleanly.");
        }

        static void ImportTmpEssentialsIfMissing()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
            {
                return;
            }

            var pkgInfo = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui/package.json");
            if (pkgInfo == null)
            {
                Debug.LogWarning("[M0ProjectSetup] Could not resolve com.unity.ugui package info.");
                return;
            }

            string pkgPath = Path.Combine(pkgInfo.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
            if (File.Exists(pkgPath))
            {
                AssetDatabase.ImportPackage(pkgPath, false);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
            else
            {
                Debug.LogWarning($"[M0ProjectSetup] TMP Essential Resources package not found at {pkgPath}");
            }
        }

        static void CleanupTemplateClutter()
        {
            DeleteAssetIfExists("Assets/TutorialInfo");
            DeleteAssetIfExists("Assets/Readme.asset");
            DeleteAssetIfExists("Assets/Scenes/SampleScene.unity");
            if (AssetDatabase.IsValidFolder("Assets/Scenes") && Directory.GetFiles("Assets/Scenes").Length == 0)
            {
                AssetDatabase.DeleteAsset("Assets/Scenes");
            }
        }

        static void DeleteAssetIfExists(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path) != null || AssetDatabase.IsValidFolder(path))
            {
                AssetDatabase.DeleteAsset(path);
            }
        }

        static void MoveUrpSettingsToProjectFolder()
        {
            EnsureFolder("Assets/_Project", "Settings");
            if (!AssetDatabase.IsValidFolder("Assets/Settings"))
            {
                return;
            }

            string[] guids = AssetDatabase.FindAssets(string.Empty, new[] { "Assets/Settings" });
            for (int i = 0; i < guids.Length; i++)
            {
                string src = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (AssetDatabase.IsValidFolder(src))
                {
                    continue;
                }

                string dst = Path.Combine(SettingsTargetDir, Path.GetFileName(src)).Replace('\\', '/');
                if (!string.Equals(src, dst, StringComparison.OrdinalIgnoreCase) &&
                    AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(dst) == null)
                {
                    AssetDatabase.MoveAsset(src, dst);
                }
            }

            if (Directory.Exists("Assets/Settings") && Directory.GetFileSystemEntries("Assets/Settings").Length == 0)
            {
                AssetDatabase.DeleteAsset("Assets/Settings");
            }
        }

        static void ConfigureUrpAssets()
        {
            string[] rendererPaths =
            {
                $"{SettingsTargetDir}/Mobile_Renderer.asset",
                $"{SettingsTargetDir}/PC_Renderer.asset",
            };

            for (int i = 0; i < rendererPaths.Length; i++)
            {
                var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPaths[i]);
                if (rendererData != null)
                {
                    EnsureArBackgroundRendererFeature(rendererData);
                }
            }

            string[] rpPaths =
            {
                $"{SettingsTargetDir}/Mobile_RPAsset.asset",
                $"{SettingsTargetDir}/PC_RPAsset.asset",
            };

            for (int i = 0; i < rpPaths.Length; i++)
            {
                var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(rpPaths[i]);
                if (rp != null)
                {
                    rp.useSRPBatcher = true;
                    EditorUtility.SetDirty(rp);
                }
            }
        }

        static void EnsureArBackgroundRendererFeature(ScriptableRendererData rendererData)
        {
            for (int i = 0; i < rendererData.rendererFeatures.Count; i++)
            {
                if (rendererData.rendererFeatures[i] is ARBackgroundRendererFeature)
                {
                    return;
                }
            }

            var feature = ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();
            feature.name = nameof(ARBackgroundRendererFeature);
            AssetDatabase.AddObjectToAsset(feature, rendererData);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

            var so = new SerializedObject(rendererData);
            so.Update();

            SerializedProperty featuresProp = so.FindProperty("m_RendererFeatures");
            int newIndex = featuresProp.arraySize;
            featuresProp.arraySize++;
            featuresProp.GetArrayElementAtIndex(newIndex).objectReferenceValue = feature;

            SerializedProperty mapProp = so.FindProperty("m_RendererFeatureMap");
            int mapIndex = mapProp.arraySize;
            mapProp.arraySize++;
            mapProp.GetArrayElementAtIndex(mapIndex).longValue = localId;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rendererData);
            EditorUtility.SetDirty(feature);
        }

        static void ConfigurePlayerAndAndroidSettings()
        {
            // ASSUMPTION: Final game title ARRoyale; com.arroyale.ar identifier used for Android build.
            PlayerSettings.companyName = "ARRoyale";
            PlayerSettings.productName = "ARRoyale";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.arroyale.ar");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.Android.forceSDCardPermission = false;

            // ASSUMPTION: AutoRotation restricted to LandscapeLeft/LandscapeRight for comfortable mobile landscape play.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });

            // Enforce Input System Package (New) only per GDD Section 1 tech stack (Touch only).
            UnityEngine.Object[] projectSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (projectSettings.Length > 0)
            {
                var so = new SerializedObject(projectSettings[0]);
                SerializedProperty inputProp = so.FindProperty("activeInputHandler");
                if (inputProp != null && inputProp.intValue != 2)
                {
                    inputProp.intValue = 2;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            }
        }

        static void ConfigureXrAndArCore()
        {
            EnsureFolder("Assets", "XR");
            EnsureFolder("Assets/XR", "Settings");

            const string generalSettingsPath = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";
            var perBuildTarget = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(generalSettingsPath);
            if (perBuildTarget == null)
            {
                perBuildTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perBuildTarget, generalSettingsPath);
            }

            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perBuildTarget, true);

            if (!perBuildTarget.HasSettingsForBuildTarget(BuildTargetGroup.Android))
            {
                perBuildTarget.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Android);
            }

            if (!perBuildTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android))
            {
                perBuildTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);
            }

            XRGeneralSettings androidGeneral = perBuildTarget.SettingsForBuildTarget(BuildTargetGroup.Android);
            androidGeneral.InitManagerOnStart = true;
            EditorUtility.SetDirty(androidGeneral);

            XRManagerSettings androidManager = perBuildTarget.ManagerSettingsForBuildTarget(BuildTargetGroup.Android);
            XRPackageMetadataStore.AssignLoader(androidManager, typeof(ARCoreLoader).FullName, BuildTargetGroup.Android);
            EditorUtility.SetDirty(perBuildTarget);

            ARCoreSettings arCoreSettings = ARCoreSettings.GetOrCreateSettings();
            const string arCoreSettingsPath = "Assets/XR/Settings/ARCoreSettings.asset";
            if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(arCoreSettings)))
            {
                AssetDatabase.CreateAsset(arCoreSettings, arCoreSettingsPath);
            }

            arCoreSettings.requirement = ARCoreSettings.Requirement.Required;
            ARCoreSettings.currentSettings = arCoreSettings;
            EditorUtility.SetDirty(arCoreSettings);
        }

        /// <summary>Reimports BattleMat.png and updates the ARCore XRReferenceImageLibrary without rebuilding scenes.</summary>
        [MenuItem("Lanefront/Refresh BattleMat AR Library")]
        public static void RefreshReferenceImageLibraryBatch()
        {
            AssetDatabase.ImportAsset(BattleMatTexturePath, ImportAssetOptions.ForceUpdate);
            CreateOrUpdateReferenceImageLibrary();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[M0ProjectSetup] Refreshed BattleMat ReferenceImageLibrary cleanly.");
        }

        static XRReferenceImageLibrary CreateOrUpdateReferenceImageLibrary()
        {
            var importer = AssetImporter.GetAtPath(BattleMatTexturePath) as TextureImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (importer.npotScale != TextureImporterNPOTScale.None)
                {
                    importer.npotScale = TextureImporterNPOTScale.None;
                    dirty = true;
                }
                if (importer.maxTextureSize < 2048)
                {
                    importer.maxTextureSize = 2048;
                    dirty = true;
                }
                if (dirty)
                {
                    importer.SaveAndReimport();
                }
            }

            Texture2D matTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(BattleMatTexturePath);
            var library = AssetDatabase.LoadAssetAtPath<XRReferenceImageLibrary>(ReferenceLibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<XRReferenceImageLibrary>();
                AssetDatabase.CreateAsset(library, ReferenceLibraryPath);
            }

            if (library.count == 0)
            {
                library.Add();
            }

            library.SetName(0, "BattleMat");
            if (matTexture != null)
            {
                library.SetTexture(0, matTexture, true);
            }
            library.SetSpecifySize(0, true);
            // A4 portrait texture: 0.210 m wide (X across lanes) x 0.297 m tall (Z toward Player B).
            library.SetSize(0, new Vector2(0.210f, 0.297f));
            EditorUtility.SetDirty(library);
            return library;
        }

        static void CreateOrUpdateScenes(XRReferenceImageLibrary referenceLibrary)
        {
            EnsureFolder("Assets/_Project", "Scenes");

            string bootPath = $"{ScenesDir}/{AppScenes.Boot}.unity";
            string menuPath = $"{ScenesDir}/{AppScenes.MainMenu}.unity";
            string matchArPath = $"{ScenesDir}/{AppScenes.MatchAr}.unity";

            BuildBootScene(bootPath);
            BuildMainMenuScene(menuPath);
            BuildMatchArScene(matchArPath, referenceLibrary);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(bootPath, true),
                new EditorBuildSettingsScene(menuPath, true),
                new EditorBuildSettingsScene(matchArPath, true),
            };
        }

        static void BuildBootScene(string scenePath)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = HexColor("#14202B");
            camGo.tag = "MainCamera";
            camGo.AddComponent<UniversalAdditionalCameraData>();

            var bootGo = new GameObject("Boot");
            bootGo.AddComponent<BootController>();

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        static void BuildMainMenuScene(string scenePath)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = HexColor("#14202B");
            camGo.tag = "MainCamera";
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            CreateEventSystem();

            Canvas canvas = CreateScreenCanvas("MenuCanvas");
            RectTransform rootRect = canvas.GetComponent<RectTransform>();

            GameObject panel = CreatePanel("CenterCard", rootRect, new Vector2(960f, 520f), HexColor("#1B2B3A"));
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;

            TMP_Text title = CreateTmpLabel("TitleLabel", panelRect, "ARRoyale", 64f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            SetAnchoredRect(title.rectTransform, new Vector2(0f, 150f), new Vector2(860f, 90f));

            TMP_Text subtitle = CreateTmpLabel("SubtitleLabel", panelRect, "M0 Build Verification", 28f, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.82f, 0.88f, 0.94f));
            SetAnchoredRect(subtitle.rectTransform, new Vector2(0f, 55f), new Vector2(860f, 90f));

            Button openArBtn = CreateButton("OpenMatchArButton", panelRect, "Open Match_AR (Camera + Origin Spike)", HexColor("#2E7DFF"), Color.white, 30f);
            SetAnchoredRect(openArBtn.GetComponent<RectTransform>(), new Vector2(0f, -95f), new Vector2(680f, 110f));

            TMP_Text note = CreateTmpLabel("PrintHintLabel", panelRect, "Place printed BattleMat (docs/BattleMat_A4.pdf) flat on a table at 100% scale.", 22f, FontStyles.Italic, TextAlignmentOptions.Center, new Color(0.72f, 0.80f, 0.88f));
            SetAnchoredRect(note.rectTransform, new Vector2(0f, -195f), new Vector2(860f, 60f));

            var view = canvas.gameObject.AddComponent<MainMenuView>();
            AssignField(view, "_titleLabel", title);
            AssignField(view, "_subtitleLabel", subtitle);
            AssignField(view, "_openMatchArButton", openArBtn);

            var controller = new GameObject("MainMenuController").AddComponent<MainMenuController>();
            AssignField(controller, "_view", view);

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        static void BuildMatchArScene(string scenePath, XRReferenceImageLibrary referenceLibrary)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Light
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.90f);
            light.intensity = 1.1f;
            light.shadows = LightShadows.Hard;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            lightGo.AddComponent<UniversalAdditionalLightData>();

            // AR Session
            var arSessionGo = new GameObject("AR Session", typeof(ARSession), typeof(ARInputManager));

            // XR Origin (Mobile AR) matching AR Foundation 6 SceneUtils/XROriginCreateUtil
            var originGo = new GameObject("XR Origin", typeof(XROrigin));
            var offsetGo = new GameObject("Camera Offset");
            offsetGo.transform.SetParent(originGo.transform, false);

            var camGo = new GameObject(
                "Main Camera",
                typeof(Camera),
                typeof(AudioListener),
                typeof(ARCameraManager),
                typeof(ARCameraBackground),
                typeof(TrackedPoseDriver),
                typeof(UniversalAdditionalCameraData));
            camGo.transform.SetParent(offsetGo.transform, false);
            camGo.tag = "MainCamera";

            var camera = camGo.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Color;
            camera.backgroundColor = Color.black;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 5f;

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

            var planeManager = originGo.AddComponent<ARPlaneManager>();
            planeManager.requestedDetectionMode = UnityEngine.XR.ARSubsystems.PlaneDetectionMode.Horizontal;

            var trackedImageManager = originGo.AddComponent<ARTrackedImageManager>();
            trackedImageManager.referenceLibrary = referenceLibrary;
            trackedImageManager.requestedMaxNumberOfMovingImages = 1;

            var anchorManager = originGo.AddComponent<ARAnchorManager>();

            // M0 Origin Spike visual cube + XYZ axis bars (sits at Battle Mat center once locked)
            GameObject spikeRoot = CreateOriginSpikeVisual();

            var arSystemsGo = new GameObject("ARSystems");
            var originSpike = arSystemsGo.AddComponent<OriginSpikeAnchor>();
            AssignField(originSpike, "_trackedImageManager", trackedImageManager);
            AssignField(originSpike, "_anchorManager", anchorManager);
            AssignField(originSpike, "_planeManager", planeManager);
            AssignField(originSpike, "_spikeRoot", spikeRoot.transform);

            // Minimal edge-anchored HUD overlay leaving the center camera view clear
            CreateEventSystem();
            Canvas hudCanvas = CreateScreenCanvas("MatchArHudCanvas");
            RectTransform hudRect = hudCanvas.GetComponent<RectTransform>();

            GameObject topBar = CreatePanel("TopStatusBar", hudRect, new Vector2(0f, 92f), new Color(0.08f, 0.125f, 0.17f, 0.72f));
            RectTransform topRect = topBar.GetComponent<RectTransform>();
            topRect.anchorMin = new Vector2(0f, 1f);
            topRect.anchorMax = new Vector2(1f, 1f);
            topRect.pivot = new Vector2(0.5f, 1f);
            topRect.anchoredPosition = Vector2.zero;
            topRect.sizeDelta = new Vector2(0f, 92f);

            Button backBtn = CreateButton("BackButton", topRect, "Menu", HexColor("#2A3B4C"), Color.white, 24f);
            RectTransform backRect = backBtn.GetComponent<RectTransform>();
            backRect.anchorMin = new Vector2(0f, 0.5f);
            backRect.anchorMax = new Vector2(0f, 0.5f);
            backRect.pivot = new Vector2(0f, 0.5f);
            backRect.anchoredPosition = new Vector2(20f, 0f);
            backRect.sizeDelta = new Vector2(150f, 64f);

            TMP_Text statusText = CreateTmpLabel("StatusLabel", topRect, "Initializing AR...", 26f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            RectTransform statusRect = statusText.rectTransform;
            statusRect.anchorMin = new Vector2(0f, 0f);
            statusRect.anchorMax = new Vector2(1f, 1f);
            statusRect.offsetMin = new Vector2(190f, 8f);
            statusRect.offsetMax = new Vector2(-230f, -8f);

            Button resetBtn = CreateButton("ResetOriginButton", topRect, "Reset Cube", HexColor("#2E7DFF"), Color.white, 24f);
            RectTransform resetRect = resetBtn.GetComponent<RectTransform>();
            resetRect.anchorMin = new Vector2(1f, 0.5f);
            resetRect.anchorMax = new Vector2(1f, 0.5f);
            resetRect.pivot = new Vector2(1f, 0.5f);
            resetRect.anchoredPosition = new Vector2(-20f, 0f);
            resetRect.sizeDelta = new Vector2(190f, 64f);

            var hudView = hudCanvas.gameObject.AddComponent<MatchArHudView>();
            AssignField(hudView, "_statusLabel", statusText);
            AssignField(hudView, "_backButton", backBtn);
            AssignField(hudView, "_resetButton", resetBtn);

            var controller = new GameObject("MatchArController").AddComponent<MatchArController>();
            AssignField(controller, "_hudView", hudView);
            AssignField(controller, "_sharedOriginComponent", originSpike);

            // Ensure ARSession stays referenced in scene hierarchy cleanly
            arSessionGo.name = "AR Session";

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        static GameObject CreateOriginSpikeVisual()
        {
            EnsureFolder("Assets/_Project/Art", "Materials");
            var root = new GameObject("OriginSpikeVisual");

            Material azureMat = GetOrCreateUrpLitMaterial($"{MaterialsDir}/M0_SpikeAzure.mat", HexColor("#2E7DFF"));
            Material redMat = GetOrCreateUrpLitMaterial($"{MaterialsDir}/M0_AxisX_Red.mat", HexColor("#E8453C"));
            Material greenMat = GetOrCreateUrpLitMaterial($"{MaterialsDir}/M0_AxisY_Green.mat", HexColor("#6BA368"));

            CreateColoredBox("CenterCube", root.transform, new Vector3(0f, 0.025f, 0f), new Vector3(0.05f, 0.05f, 0.05f), azureMat);
            CreateColoredBox("AxisX", root.transform, new Vector3(0.045f, 0.004f, 0f), new Vector3(0.09f, 0.008f, 0.008f), redMat);
            CreateColoredBox("AxisY", root.transform, new Vector3(0f, 0.045f, 0f), new Vector3(0.008f, 0.09f, 0.008f), greenMat);
            CreateColoredBox("AxisZ_PlayerB", root.transform, new Vector3(0f, 0.004f, 0.055f), new Vector3(0.008f, 0.008f, 0.11f), azureMat);

            root.SetActive(false);
            return root;
        }

        static void CreateColoredBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static Material GetOrCreateUrpLitMaterial(string assetPath, Color color)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(shader);
                mat.color = color;
                mat.enableInstancing = true;
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            return mat;
        }

        static void CreateEventSystem()
        {
            var esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            esGo.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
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

        static GameObject CreatePanel(string name, Transform parent, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            return go;
        }

        static TMP_Text CreateTmpLabel(string name, Transform parent, string text, float fontSize, FontStyles style, TextAlignmentOptions alignment, Color color)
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
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            if (font == null && TMP_Settings.instance != null)
            {
                font = TMP_Settings.defaultFontAsset;
            }
            if (font != null)
            {
                tmp.font = font;
                if (font.material != null)
                {
                    tmp.fontSharedMaterial = font.material;
                }
            }
            return tmp;
        }

        static Button CreateButton(string name, Transform parent, string caption, Color bgColor, Color textColor, float fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = bgColor;
            var btn = go.GetComponent<Button>();

            TMP_Text label = CreateTmpLabel("Label", go.transform, caption, fontSize, FontStyles.Bold, TextAlignmentOptions.Center, textColor);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(12f, 6f);
            label.rectTransform.offsetMax = new Vector2(-12f, -6f);

            return btn;
        }

        static void SetAnchoredRect(RectTransform rect, Vector2 pos, Vector2 size)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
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
            else
            {
                Debug.LogWarning($"[M0ProjectSetup] Missing serialized field '{fieldName}' on {target.GetType().Name}");
            }
        }

        static void EnsureFolder(string parent, string child)
        {
            string full = $"{parent}/{child}";
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        static Color HexColor(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }
    }
}

using System;
using System.Collections;
using Lanefront.App;
using Lanefront.AR;
using Lanefront.Core;
using Lanefront.Presentation;
using Lanefront.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Lanefront.Tests.PlayMode
{
    public sealed class MatchArPlayModeTests
    {
        [SetUp]
        public void SetUp()
        {
            PlayerPrefs.SetInt("arroyale.debugOverlay", 0);
            PlayerPrefs.SetFloat("arroyale.renderScale", 0.05f);
            PlayerPrefs.Save();
        }

        [TearDown]
        public void TearDown()
        {
            PlayerPrefs.SetInt("arroyale.debugOverlay", 0);
            PlayerPrefs.SetFloat("arroyale.renderScale", 0.05f);
            PlayerPrefs.Save();
        }

        [UnityTest]
        public IEnumerator MatchAr_StartsWithScanOverlayAndFlashlightButton_HidesBoardUntilLocked()
        {
            MatchInstaller installer = null;
            SharedOriginAnchor origin = null;
            yield return LoadMatchArCoroutine((inst, orig) =>
            {
                installer = inst;
                origin = orig;
            });

            Assert.IsTrue(installer.IsArMode, "Match_AR installer must run in AR mode.");
            Assert.IsTrue(installer.IsWaitingForInitialLock, "Match should wait for initial BattleMat or plane lock.");
            Assert.IsFalse(installer.BoardView.gameObject.activeInHierarchy, "Board must stay hidden before origin locks.");
            Assert.IsTrue(installer.HudView.IsArScanVisible, "AR Scan overlay should show while searching.");
            Assert.IsTrue(installer.HudView.HasFlashlightButton, "AR mode must display camera flashlight toggle button.");
            Assert.AreEqual(OriginState.Searching, origin.State);
        }

        [UnityTest]
        public IEnumerator MatchAr_BattleMatLock_EnablesPassthroughBoardAndSyncsTableCoordinates()
        {
            MatchInstaller installer = null;
            SharedOriginAnchor origin = null;
            yield return LoadMatchArCoroutine((inst, orig) =>
            {
                installer = inst;
                origin = orig;
            });

            var tablePose = new Pose(new Vector3(0.45f, 0.72f, -0.15f), Quaternion.Euler(0f, 32f, 0f));
            origin.ForceStateForTest(OriginState.Locked, tablePose, viaMarker: true);
            yield return null;

            Assert.IsFalse(installer.IsWaitingForInitialLock);
            Assert.IsTrue(installer.BoardView.gameObject.activeInHierarchy, "Board must activate once locked.");
            Assert.IsFalse(installer.HudView.IsArScanVisible, "AR scan overlay must close once locked.");

            Transform opaqueFloor = installer.BoardView.transform.Find("OpaqueSurfaceRoot");
            Assert.IsNotNull(opaqueFloor);
            Assert.IsFalse(opaqueFloor.gameObject.activeSelf, "BattleMat lock must enable pass-through by hiding opaque floor slabs.");

            // Fast-forward countdown and deploy unit onto real-world rotated table pose
            StepSeconds(installer, 5.5f);
            Assert.AreEqual(PresentationPhase.Regulation, installer.Feed.Phase);
            Assert.IsTrue(installer.Presenter.TryDeployAt(0, 1, 3.0f, insideArenaBounds: true));

            for (int i = 0; i < 15; i++)
            {
                installer.StepVisualFrame(0.05f);
            }

            Assert.Greater(installer.ViewManager.ActiveViewCount, 0);
            ushort sampleId = installer.Feed.DebugUnitId;
            UnitView sampleView = installer.ViewManager.TryGetActiveView(sampleId);
            Assert.IsNotNull(sampleView);

            int lane = installer.Replica.GetUnit(0).Lane;
            Vector3 expectedWorld = installer.Mapper.SimToWorld(lane, installer.Feed.DebugUnitInterpS);
            float err = Vector3.Distance(
                new Vector3(sampleView.transform.position.x, expectedWorld.y, sampleView.transform.position.z),
                expectedWorld);
            Assert.LessOrEqual(err, 0.005f, "AR UnitView transform must align with rotated table SimToWorld.");
        }

        [UnityTest]
        public IEnumerator MatchAr_PlaneFallbackShowsDiorama_TrackingLossPausesAndRelocalizes()
        {
            MatchInstaller installer = null;
            SharedOriginAnchor origin = null;
            yield return LoadMatchArCoroutine((inst, orig) =>
            {
                installer = inst;
                origin = orig;
            });

            // Plane fallback (viaMarker: false) should keep full 3D diorama visible
            origin.ForceStateForTest(OriginState.Locked, Pose.identity, viaMarker: false);
            yield return null;

            Transform opaqueFloor = installer.BoardView.transform.Find("OpaqueSurfaceRoot");
            Assert.IsNotNull(opaqueFloor);
            Assert.IsTrue(opaqueFloor.gameObject.activeSelf, "Horizontal plane fallback must keep opaque 3D diorama visible.");

            StepSeconds(installer, 5.5f);
            Assert.AreEqual(PresentationPhase.Regulation, installer.Feed.Phase);

            // Simulate AR tracking loss mid-match -> must auto-pause simulation & show scan banner
            origin.ForceStateForTest(OriginState.Lost, Pose.identity, viaMarker: false);
            yield return null;

            Assert.IsTrue(installer.HudView.IsArScanVisible);
            int frozenTick = installer.Feed.LatestTick;
            yield return null;
            yield return null;
            Assert.AreEqual(frozenTick, installer.Feed.LatestTick, "Tracking loss must pause simulation ticks.");

            // Recover tracking -> resumes cleanly
            origin.ForceStateForTest(OriginState.Locked, Pose.identity, viaMarker: false);
            yield return null;
            Assert.IsFalse(installer.HudView.IsArScanVisible);

            StepSeconds(installer, 0.4f);
            Assert.Greater(installer.Feed.LatestTick, frozenTick, "Recovered tracking must resume simulation progression.");

            // Re-anchor reset returns cleanly to Searching
            origin.Reset();
            yield return null;
            Assert.AreEqual(OriginState.Searching, origin.State);
            Assert.IsTrue(installer.HudView.IsArScanVisible);
        }

        [UnityTest]
        public IEnumerator MatchAr_WayfinderGuide_ShowsAndPointsWhenLookingAway_HidesWhenLookingAtArena()
        {
            MatchInstaller installer = null;
            SharedOriginAnchor origin = null;
            yield return LoadMatchArCoroutine((inst, orig) =>
            {
                installer = inst;
                origin = orig;
            });

            var tablePose = new Pose(new Vector3(0f, 0f, 1.0f), Quaternion.identity);
            origin.ForceStateForTest(OriginState.Locked, tablePose, viaMarker: false);

            Camera cam = Camera.main;
            Assert.IsNotNull(cam);
            cam.transform.SetPositionAndRotation(new Vector3(0f, 0.55f, 0f), Quaternion.LookRotation(tablePose.position - new Vector3(0f, 0.55f, 0f)));
            yield return null;
            yield return null;

            Assert.IsFalse(installer.HudView.IsArGuideVisible, "Wayfinder must stay hidden while looking directly at the anchored arena.");

            // Turn camera 180 degrees away from the arena -> wayfinder must appear and display distance + turn prompt
            cam.transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
            yield return null;
            yield return null;

            Assert.IsTrue(installer.HudView.IsArGuideVisible, "Wayfinder must guide player when arena is out of camera view.");
            Assert.IsTrue(installer.HudView.ArGuideText.Contains("ARENA"), "Wayfinder label should guide toward arena: " + installer.HudView.ArGuideText);
        }

        [UnityTest]
        public IEnumerator MatchAr_PinchZoom_ScalesWithoutRotatingOrMovingAnchor()
        {
            MatchInstaller installer = null;
            SharedOriginAnchor origin = null;
            yield return LoadMatchArCoroutine((inst, orig) =>
            {
                installer = inst;
                origin = orig;
            });

            var tablePose = new Pose(new Vector3(0.25f, 0.70f, 0.85f), Quaternion.identity);
            origin.ForceStateForTest(OriginState.Locked, tablePose, viaMarker: false);
            yield return null;

            MatchInputController input = UnityEngine.Object.FindFirstObjectByType<MatchInputController>();
            Assert.IsNotNull(input);

            float initialScale = installer.Mapper.RenderScale;
            Quaternion initialRot = origin.BattlefieldPose.rotation;

            input.ApplyPinchZoomGesture(0.5f);
            input.ApplyRotateYawGesture(45f);
            yield return null;

            Assert.Greater(installer.Mapper.RenderScale, initialScale, "Pinch out in AR must scale arena bigger.");
            Assert.Less(Quaternion.Angle(initialRot, origin.BattlefieldPose.rotation), 0.01f, "Rotation must be disabled in AR mode.");
            Assert.AreEqual(0f, Vector3.Distance(tablePose.position, origin.BattlefieldPose.position), 1e-4f, "AR anchor position must stay fixed.");

            input.ApplyPinchZoomGesture(-0.8f);
            yield return null;
            Assert.Less(installer.Mapper.RenderScale, initialScale, "Pinch in in AR must scale arena smaller.");
        }

        [UnityTest]
        public IEnumerator MatchAr_AreaSelectionPreview_SelectsMovesAndPlacesArenaAtSelectedArea()
        {
            MatchInstaller installer = null;
            SharedOriginAnchor origin = null;
            yield return LoadMatchArCoroutine((inst, orig) =>
            {
                installer = inst;
                origin = orig;
            });

            Assert.IsNotNull(installer.ArPlacementPreview, "AR mode must build the real-world ArPlacementPreviewView.");
            Assert.IsFalse(installer.ArPlacementPreview.gameObject.activeSelf, "Preview stays hidden until a surface area is selected.");

            Pose areaA = new Pose(new Vector3(0.15f, 0.70f, 0.80f), Quaternion.Euler(0f, 20f, 0f));
            origin.SetSelectedAreaForTest(areaA, pinned: true);
            yield return null;

            Assert.IsTrue(origin.HasSelectedArea);
            Assert.IsTrue(origin.IsSelectedAreaPinned);
            Assert.IsTrue(installer.ArPlacementPreview.gameObject.activeSelf, "Selected area footprint preview must become visible.");
            Assert.Less(Vector3.Distance(installer.ArPlacementPreview.transform.position, areaA.position), 0.005f);
            Assert.IsTrue(installer.HudView.IsPlaceTableVisible, "Confirm button must appear once area is selected.");
            Assert.IsFalse(installer.BoardView.gameObject.activeInHierarchy, "Full arena stays hidden until player confirms placement.");

            // Moving selection to a second spot updates preview pose cleanly
            Pose areaB = new Pose(new Vector3(-0.30f, 0.72f, 1.05f), Quaternion.Euler(0f, -15f, 0f));
            origin.SetSelectedAreaForTest(areaB, pinned: true);
            yield return null;
            Assert.Less(Vector3.Distance(installer.ArPlacementPreview.transform.position, areaB.position), 0.005f);

            // Confirming placement locks arena on areaB and hides the preview footprint
            Assert.IsTrue(origin.TryConfirmSelectedArea());
            yield return null;
            yield return null;

            Assert.AreEqual(OriginState.Locked, origin.State);
            Assert.IsTrue(installer.BoardView.gameObject.activeInHierarchy, "Arena must spawn on the selected area once confirmed.");
            Assert.IsFalse(installer.ArPlacementPreview.gameObject.activeSelf, "Preview footprint must hide once arena is placed.");
            Assert.Less(Vector3.Distance(installer.Mapper.BattlefieldRoot.position, areaB.position), 0.01f);
        }

        [UnityTest]
        public IEnumerator MatchAr_LevelOptimization_CombinesStaticMeshesIntoLowDrawCallBatches()
        {
            MatchInstaller installer = null;
            SharedOriginAnchor origin = null;
            yield return LoadMatchArCoroutine((inst, orig) =>
            {
                installer = inst;
                origin = orig;
            });

            MeshRenderer[] boardRenderers = installer.BoardView.GetComponentsInChildren<MeshRenderer>(true);
            Assert.LessOrEqual(boardRenderers.Length, 24, $"Combined arena board should keep Renderer count <= 24 for mobile performance, got {boardRenderers.Length}.");

            Assert.AreEqual(30, Application.targetFrameRate, "AR mode should target 30 FPS to match ARCore camera cadence and prevent thermal throttling.");
            Light[] lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional)
                {
                    Assert.AreEqual(LightShadows.None, lights[i].shadows, "AR mode must disable expensive realtime shadow map passes by default.");
                }
            }
        }

        static IEnumerator LoadMatchArCoroutine(Action<MatchInstaller, SharedOriginAnchor> onReady)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(AppScenes.MatchAr);
            while (!op.isDone)
            {
                yield return null;
            }

            yield return null;

            MatchInstaller installer = UnityEngine.Object.FindFirstObjectByType<MatchInstaller>();
            SharedOriginAnchor origin = UnityEngine.Object.FindFirstObjectByType<SharedOriginAnchor>();
            Assert.IsNotNull(installer, "Match_AR must contain MatchInstaller.");
            Assert.IsNotNull(origin, "Match_AR must contain SharedOriginAnchor.");
            Assert.IsNotNull(installer.HudView, "Match_AR must bind MatchHudView.");
            onReady(installer, origin);
        }

        static void StepSeconds(MatchInstaller installer, float totalSeconds)
        {
            float elapsed = 0f;
            while (elapsed < totalSeconds)
            {
                float step = Mathf.Min(0.25f, totalSeconds - elapsed);
                installer.StepVisualFrame(step);
                elapsed += step;
            }
        }
    }
}

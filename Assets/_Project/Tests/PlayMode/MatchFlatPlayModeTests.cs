using System;
using System.Collections;
using Lanefront.App;
using Lanefront.Core;
using Lanefront.Presentation;
using Lanefront.Sim;
using Lanefront.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Lanefront.Tests.PlayMode
{
    public sealed class MatchFlatPlayModeTests
    {
        [SetUp]
        public void SetUp()
        {
            PlayerPrefs.SetInt("arroyale.debugOverlay", 0);
            PlayerPrefs.Save();
        }

        [TearDown]
        public void TearDown()
        {
            PlayerPrefs.SetInt("arroyale.debugOverlay", 0);
            PlayerPrefs.Save();
        }

        [UnityTest]
        public IEnumerator MainMenu_LoadsCleanlyWithMenuView()
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(AppScenes.MainMenu);
            while (!op.isDone)
            {
                yield return null;
            }

            yield return null;

            MainMenuView menuView = UnityEngine.Object.FindFirstObjectByType<MainMenuView>();
            Assert.IsNotNull(menuView, "MainMenu scene must contain MainMenuView.");
        }

        [UnityTest]
        public IEnumerator MatchFlat_CountdownDeploy_MovesUnitViewSyncedWithSimulation()
        {
            MatchInstaller installer = null;
            yield return LoadMatchFlatCoroutine(result => installer = result);

            MatchPresentationFeed feed = installer.Feed;
            HudPresenter presenter = installer.Presenter;
            MatchHudView hud = installer.HudView;

            Assert.AreEqual(PresentationPhase.Countdown, feed.Phase);

            // Attempt deploy during countdown must trigger WrongPhase toast
            Assert.IsFalse(presenter.TryDeployAt(0, 1, 3.0f, insideArenaBounds: true));
            Assert.IsTrue(hud.IsToastVisible);
            Assert.AreEqual("Wait for battle start", hud.ToastText);

            // Fast-forward 3.0s countdown plus regen so any dealt slot 0 card (up to cost 6) is affordable
            StepSeconds(installer, 5.5f);
            Assert.AreEqual(PresentationPhase.Regulation, feed.Phase);

            // Outside deploy zone rejection displays exact toast
            Assert.IsFalse(presenter.TryDeployAt(0, 1, 11.5f, insideArenaBounds: true));
            Assert.IsTrue(hud.IsToastVisible);
            Assert.AreEqual("Place units on your side", hud.ToastText);

            // Deploy slot 0 cleanly on lane 1 at s = 3.0m
            Assert.IsTrue(presenter.TryDeployAt(0, 1, 3.0f, insideArenaBounds: true));
            for (int i = 0; i < 20; i++)
            {
                installer.StepVisualFrame(0.05f);
            }

            Assert.Greater(feed.ActiveUnitCount, 0, "Deployed unit should be active in replica and view pool.");
            Assert.Greater(installer.ViewManager.ActiveViewCount, 0);

            ushort sampleId = feed.DebugUnitId;
            UnitView sampleView = installer.ViewManager.TryGetActiveView(sampleId);
            Assert.IsNotNull(sampleView, "Sample active unit must have a live pooled UnitView.");

            int lane = installer.Replica.GetUnit(0).Lane;
            Vector3 expectedWorld = installer.Mapper.SimToWorld(lane, feed.DebugUnitInterpS);
            float posErr = Vector3.Distance(
                new Vector3(sampleView.transform.position.x, expectedWorld.y, sampleView.transform.position.z),
                expectedWorld);
            Assert.LessOrEqual(posErr, 0.005f, "UnitView world position must stay aligned with SimToWorld.");

            // Triple-tap corner toggles live debug overlay cleanly on and back off
            Assert.IsFalse(hud.IsDebugVisible);
            hud.RegisterTripleTapCorner();
            hud.RegisterTripleTapCorner();
            hud.RegisterTripleTapCorner();
            Assert.IsTrue(hud.IsDebugVisible);

            hud.RegisterTripleTapCorner();
            hud.RegisterTripleTapCorner();
            hud.RegisterTripleTapCorner();
            Assert.IsFalse(hud.IsDebugVisible);
        }

        [UnityTest]
        public IEnumerator MatchFlat_PauseFreeze_And_ZeroSteadyStateGcAllocations()
        {
            MatchInstaller installer = null;
            yield return LoadMatchFlatCoroutine(result => installer = result);

            StepSeconds(installer, 5.5f);
            Assert.AreEqual(PresentationPhase.Regulation, installer.Feed.Phase);

            // Pause freezes tick progression
            installer.Presenter.TogglePause();
            Assert.IsTrue(installer.HudView.IsPauseVisible);
            int pausedTick = installer.Feed.LatestTick;
            StepSeconds(installer, 0.5f);
            Assert.AreEqual(pausedTick, installer.Feed.LatestTick, "Paused match must not advance sim ticks.");

            installer.Presenter.ResumeGame();
            Assert.IsFalse(installer.HudView.IsPauseVisible);

            // Play a unit, warm up pools, then verify 0 B GC across 60 visual + sim frames
            installer.Presenter.TryDeployAt(0, 1, 3.0f, insideArenaBounds: true);
            for (int i = 0; i < 30; i++)
            {
                installer.StepVisualFrame(0.016f);
            }

            long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 60; i++)
            {
                installer.StepVisualFrame(0.016f);
            }
            long allocBytes = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
            Assert.Zero(allocBytes, "60 steady-state Match_Flat frames must allocate 0 GC bytes.");
        }

        [UnityTest]
        public IEnumerator MatchFlat_EndStates_VictoryDefeatDraw_AndRematchReset()
        {
            MatchInstaller installer = null;
            yield return LoadMatchFlatCoroutine(result => installer = result);

            StepSeconds(installer, 3.2f);

            // 1. Defeat via local forfeit -> ResultOverlay shows DEFEAT
            installer.Presenter.RequestQuitMatch();
            installer.StepVisualFrame(0.05f);
            Assert.AreEqual(PresentationPhase.Ended, installer.Feed.Phase);
            Assert.IsTrue(installer.HudView.IsResultVisible);
            Assert.AreEqual("DEFEAT", installer.HudView.ResultTitleText);

            // 2. Rematch resets phase, overlay, and units cleanly
            installer.Presenter.RequestRematch();
            installer.StepVisualFrame(0.05f);
            Assert.IsFalse(installer.HudView.IsResultVisible);
            Assert.AreEqual(PresentationPhase.Countdown, installer.Feed.Phase);
            Assert.AreEqual(0, installer.ViewManager.ActiveViewCount);

            // 3. Victory via real unit reaching weakened enemy base -> ResultOverlay shows VICTORY!
            installer.Replica.Reset();
            installer.Feed.ResetMatchCounters();
            installer.MatchLink.Runner.StartMatch(77u, 88u, skipCountdown: true, opponentSource: null);
            installer.MatchLink.Runner.World.GetPlayer(SimConstants.OwnerA).SetDeckOrder(0, 1, 2, 3, 4, 5, 6, 7);
            installer.MatchLink.Runner.World.Bases[SimConstants.OwnerB].Hp = 15f;
            installer.StepVisualFrame(0.05f);
            Assert.IsTrue(installer.Presenter.TryDeployAt(0, 1, 6.0f, insideArenaBounds: true));

            for (int i = 0; i < 300 && installer.Feed.Phase != PresentationPhase.Ended; i++)
            {
                installer.StepVisualFrame(0.10f);
            }

            Assert.AreEqual(PresentationPhase.Ended, installer.Feed.Phase);
            Assert.AreEqual(SimConstants.OwnerA, installer.Feed.WinnerSlot);
            Assert.AreEqual(PresentationEndReason.BaseDestroyed, installer.Feed.EndReason);
            Assert.IsTrue(installer.HudView.IsResultVisible);
            Assert.AreEqual("VICTORY!", installer.HudView.ResultTitleText);

            // 4. Draw via Sudden Death timeout with equal HP and no commands -> ResultOverlay shows DRAW
            installer.Presenter.RequestRematch();
            installer.Replica.Reset();
            installer.Feed.ResetMatchCounters();
            installer.MatchLink.Runner.StartMatch(99u, 111u, skipCountdown: true, opponentSource: null);
            StepSeconds(installer, 241.0f);

            Assert.AreEqual(PresentationPhase.Ended, installer.Feed.Phase);
            Assert.AreEqual(SimConstants.NoPlayer, installer.Feed.WinnerSlot);
            Assert.AreEqual(PresentationEndReason.SuddenDeathTimeoutDraw, installer.Feed.EndReason);
            Assert.IsTrue(installer.HudView.IsResultVisible);
            Assert.AreEqual("DRAW", installer.HudView.ResultTitleText);
        }

        static IEnumerator LoadMatchFlatCoroutine(Action<MatchInstaller> onReady)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(AppScenes.MatchFlat);
            while (!op.isDone)
            {
                yield return null;
            }

            yield return null;

            MatchInstaller installer = UnityEngine.Object.FindFirstObjectByType<MatchInstaller>();
            Assert.IsNotNull(installer, "Match_Flat scene must contain MatchInstaller.");
            Assert.IsNotNull(installer.Feed, "MatchInstaller.Feed must be initialized.");
            Assert.IsNotNull(installer.Presenter, "MatchInstaller.Presenter must be initialized.");
            Assert.IsNotNull(installer.HudView, "MatchInstaller.HudView must be assigned.");
            onReady(installer);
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

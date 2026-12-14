using System.Collections;
using Lanefront.App;
using Lanefront.Core;
using Lanefront.Net;
using Lanefront.Presentation;
using Lanefront.Sim;
using Lanefront.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Lanefront.Tests.PlayMode
{
    public sealed class ChibiUiPhase7PlayModeTests
    {
        [SetUp]
        public void SetUp()
        {
            ARRoyalePlayerProgress.ResetToDefaults();
        }

        [TearDown]
        public void TearDown()
        {
            ARRoyalePlayerProgress.ResetToDefaults();
        }

        [UnityTest]
        public IEnumerator MatchFlat_DefeatPopup_DisplaysRewards_PersistsLoss_AndRoutesTryAgainAndContinue()
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(AppScenes.MatchFlat);
            while (!op.isDone) yield return null;
            yield return null;

            MatchInstaller installer = Object.FindFirstObjectByType<MatchInstaller>();
            Assert.IsNotNull(installer);
            Assert.IsNotNull(installer.HudView);
            ChibiEndMatchPopup popup = installer.HudView.EndMatchPopup;
            Assert.IsNotNull(popup, "Match_Flat ResultOverlay must contain ChibiEndMatchPopup.");

            int startTrophies = ARRoyalePlayerProgress.Trophies;
            int startGold = ARRoyalePlayerProgress.Gold;
            int startXp = ARRoyalePlayerProgress.Xp;

            installer.Presenter.RequestQuitMatch();
            yield return null;

            Assert.IsTrue(installer.HudView.IsResultVisible);
            Assert.AreEqual("DEFEAT", installer.HudView.ResultTitleText);
            Assert.IsTrue(popup.IsDefeatActive, "Defeat popup view must be active on loss.");
            Assert.IsFalse(popup.IsVictoryActive, "Victory popup view must be inactive on loss.");

            Assert.AreEqual(Mathf.Max(0, startTrophies - 15), ARRoyalePlayerProgress.Trophies);
            Assert.AreEqual(startGold + 50, ARRoyalePlayerProgress.Gold);
            Assert.AreEqual(startXp + 15, ARRoyalePlayerProgress.Xp);

            // Try Again triggers rematch reset cleanly
            popup.DefeatTryAgainButton.onClick.Invoke();
            yield return null;
            Assert.IsFalse(installer.HudView.IsResultVisible, "Try Again button must dismiss Defeat popup and rematch.");

            // Trigger Defeat again and test CONTINUE routing back to MainMenu request
            installer.Presenter.RequestQuitMatch();
            yield return null;
            Assert.IsTrue(popup.IsDefeatActive);

            bool backToMenuFired = false;
            installer.HudView.BackToMenuRequested += () => backToMenuFired = true;
            popup.DefeatContinueButton.onClick.Invoke();
            Assert.IsTrue(backToMenuFired, "Defeat CONTINUE button must request return to Main Menu.");
        }

        [UnityTest]
        public IEnumerator MatchFlat_VictoryPopup_And_MainMenuProgress_PersistsTrophiesGoldShardsAndChest()
        {
            AsyncOperation matchOp = SceneManager.LoadSceneAsync(AppScenes.MatchFlat);
            while (!matchOp.isDone) yield return null;
            yield return null;

            MatchInstaller installer = Object.FindFirstObjectByType<MatchInstaller>();
            Assert.IsNotNull(installer);
            ChibiEndMatchPopup popup = installer.HudView.EndMatchPopup;
            Assert.IsNotNull(popup);

            int startTrophies = ARRoyalePlayerProgress.Trophies;
            int startGold = ARRoyalePlayerProgress.Gold;
            int startShards = ARRoyalePlayerProgress.ElixirShards;
            int startChests = ARRoyalePlayerProgress.ChestCount;

            // Trigger real simulation Victory cleanly by deploying unit onto weakened enemy King Base
            var localLink = (LocalMatchLink)installer.MatchLink;
            installer.Replica.Reset();
            installer.Feed.ResetMatchCounters();
            localLink.Runner.StartMatch(77u, 88u, skipCountdown: true, opponentSource: null);
            localLink.Runner.World.GetPlayer(SimConstants.OwnerA).SetDeckOrder(7, 0, 1, 2, 3, 4, 5, 6);
            localLink.Runner.World.SideTowers[3].Hp = 0f;
            localLink.Runner.World.Bases[SimConstants.OwnerB].Hp = 15f;
            installer.StepVisualFrame(0.05f);
            for (int s = 0; s < 22; s++) installer.StepVisualFrame(0.10f);
            Assert.IsTrue(installer.Presenter.TryDeployAt(0, 1, 6.0f, insideArenaBounds: true));

            for (int i = 0; i < 300 && installer.Feed.Phase != PresentationPhase.Ended; i++)
            {
                installer.StepVisualFrame(0.10f);
            }

            Assert.AreEqual(PresentationPhase.Ended, installer.Feed.Phase);
            Assert.AreEqual(SimConstants.OwnerA, installer.Feed.WinnerSlot);
            Assert.IsTrue(installer.HudView.IsResultVisible);
            Assert.IsTrue(popup.IsVictoryActive);
            Assert.IsFalse(popup.IsDefeatActive);

            Assert.AreEqual(startTrophies + 30, ARRoyalePlayerProgress.Trophies);
            Assert.AreEqual(startGold + 250, ARRoyalePlayerProgress.Gold);
            Assert.AreEqual(startShards + 25, ARRoyalePlayerProgress.ElixirShards);
            Assert.AreEqual(Mathf.Min(ARRoyalePlayerProgress.MaxChestSlots, startChests + 1), ARRoyalePlayerProgress.ChestCount);

            bool claimFired = false;
            installer.HudView.BackToMenuRequested += () => claimFired = true;

            popup.VictoryShareButton.onClick.Invoke();
            Assert.IsTrue(installer.HudView.IsToastVisible, "Victory SHARE button must show toast feedback.");

            popup.VictoryClaimButton.onClick.Invoke();
            Assert.IsTrue(claimFired, "Victory CLAIM & CONTINUE button must trigger BackToMenuRequested.");

            // Navigate to MainMenu and confirm updated Trophy count renders on Home TopBar
            AsyncOperation menuOp = SceneManager.LoadSceneAsync(AppScenes.MainMenu);
            while (!menuOp.isDone) yield return null;
            yield return null;

            GameObject trophyObj = GameObject.Find("TrophyValue");
            Assert.IsNotNull(trophyObj, "MainMenu ProfilePill must contain TrophyValue label.");
            Assert.AreEqual((startTrophies + 30).ToString("N0"), trophyObj.GetComponent<TMP_Text>().text,
                "Home Page TrophyValue must reflect persisted ARRoyalePlayerProgress trophies.");
        }
    }
}

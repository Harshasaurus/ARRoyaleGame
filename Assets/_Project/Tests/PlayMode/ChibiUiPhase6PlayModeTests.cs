using System.Collections;
using Lanefront.App;
using Lanefront.Core;
using Lanefront.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Lanefront.Tests.PlayMode
{
    public sealed class ChibiUiPhase6PlayModeTests
    {
        [SetUp]
        public void SetUp()
        {
            PlayerPrefs.SetInt("arroyale.leftHanded", 0);
            PlayerPrefs.SetInt("arroyale.shadows", 1);
            PlayerPrefs.SetFloat("arroyale.renderScale", 0.05f);
            PlayerPrefs.SetFloat("arroyale.sfxVol", 0.85f);
            PlayerPrefs.Save();
        }

        [TearDown]
        public void TearDown()
        {
            PlayerPrefs.SetInt("arroyale.leftHanded", 0);
            PlayerPrefs.SetInt("arroyale.shadows", 1);
            PlayerPrefs.SetFloat("arroyale.renderScale", 0.05f);
            PlayerPrefs.SetFloat("arroyale.sfxVol", 0.85f);
            PlayerPrefs.Save();
        }

        [UnityTest]
        public IEnumerator MainMenu_GameSettingsModal_HasFourStrictRowsAndPersistsPlayerPrefs()
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(AppScenes.MainMenu);
            while (!op.isDone) yield return null;
            yield return null;

            GameObject settingsBtn = GameObject.Find("SettingsButton");
            Assert.IsNotNull(settingsBtn, "MainMenu must have SettingsButton.");
            settingsBtn.GetComponent<Button>().onClick.Invoke();
            yield return null;

            ChibiGameSettingsModal modal = Object.FindFirstObjectByType<ChibiGameSettingsModal>();
            Assert.IsNotNull(modal, "ChibiGameSettingsModal must exist in MainMenu.");
            Assert.IsTrue(modal.IsOpen, "SettingsModal should open when SettingsButton is clicked.");

            Transform content = modal.transform.Find("SettingsPanel/ContentRoot");
            Assert.IsNotNull(content, "SettingsPanel/ContentRoot must exist.");
            Assert.AreEqual(4, content.childCount, "Game Settings Modal must contain strictly the 4 vertical setting rows.");

            modal.LeftHandedToggle.isOn = true;
            modal.ShadowsToggle.isOn = false;
            modal.RenderScaleSlider.value = 0.07f;
            modal.SfxVolumeSlider.value = 0.45f;
            yield return null;

            Assert.AreEqual(1, PlayerPrefs.GetInt("arroyale.leftHanded", 0));
            Assert.AreEqual(0, PlayerPrefs.GetInt("arroyale.shadows", 1));
            Assert.AreEqual(0.07f, PlayerPrefs.GetFloat("arroyale.renderScale", 0.05f), 0.002f);
            Assert.AreEqual(0.45f, PlayerPrefs.GetFloat("arroyale.sfxVol", 0.85f), 0.01f);

            modal.CloseButton.onClick.Invoke();
            yield return null;
            Assert.IsFalse(modal.IsOpen, "CloseSettings X button must close Game Settings Modal.");
        }

        [UnityTest]
        public IEnumerator MatchFlat_LeftHandedToggle_MirrorsBattleDockLiveViaPauseSettingsModal()
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(AppScenes.MatchFlat);
            while (!op.isDone) yield return null;
            yield return null;

            MatchInstaller installer = Object.FindFirstObjectByType<MatchInstaller>();
            Assert.IsNotNull(installer);
            BattleDock dock = Object.FindFirstObjectByType<BattleDock>();
            Assert.IsNotNull(dock, "Match_Flat must contain shared BattleDock component.");

            Assert.IsFalse(dock.IsLeftHanded);
            Assert.Greater(dock.GetComponent<RectTransform>().anchorMin.x, 0.9f, "Right-handed BattleDock sits in bottom-right corner.");
            Assert.Less(dock.StatsSectionRect.anchorMin.x, 0.1f, "Right-handed StatsSection sits on the left.");
            Assert.Greater(dock.HandDockRect.anchorMin.x, 0.3f, "Right-handed HandDock sits on the right.");

            // Open Pause Menu -> PauseSettingsButton -> toggle Left-Handed Battle Dock ON
            installer.Presenter.TogglePause();
            yield return null;
            GameObject pauseSettingsBtn = GameObject.Find("PauseSettingsButton");
            Assert.IsNotNull(pauseSettingsBtn, "PauseBox must have PauseSettingsButton.");
            pauseSettingsBtn.GetComponent<Button>().onClick.Invoke();
            yield return null;

            ChibiGameSettingsModal modal = Object.FindFirstObjectByType<ChibiGameSettingsModal>();
            Assert.IsNotNull(modal);
            Assert.IsTrue(modal.IsOpen);

            modal.LeftHandedToggle.isOn = true;
            yield return null;

            Assert.IsTrue(dock.IsLeftHanded, "BattleDock must mirror live when Left-Handed Battle Dock toggles ON.");
            Assert.Less(dock.GetComponent<RectTransform>().anchorMin.x, 0.1f, "Left-handed BattleDock moves to bottom-left corner.");
            Assert.Greater(dock.StatsSectionRect.anchorMin.x, 0.5f, "Left-handed StatsSection must move to the right.");
            Assert.Less(dock.HandDockRect.anchorMax.x, 0.7f, "Left-handed HandDock must move to the left.");
            Assert.AreEqual(1, PlayerPrefs.GetInt("arroyale.leftHanded", 0));

            modal.LeftHandedToggle.isOn = false;
            yield return null;
            Assert.IsFalse(dock.IsLeftHanded);
            Assert.AreEqual(0, PlayerPrefs.GetInt("arroyale.leftHanded", 1));
        }

        [UnityTest]
        public IEnumerator MatchAr_LeftHandedToggle_MirrorsBattleDockLiveInArHud()
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(AppScenes.MatchAr);
            while (!op.isDone) yield return null;
            yield return null;

            BattleDock dock = Object.FindFirstObjectByType<BattleDock>(FindObjectsInactive.Include);
            Assert.IsNotNull(dock, "Match_AR must contain shared BattleDock component.");
            ChibiGameSettingsModal modal = Object.FindFirstObjectByType<ChibiGameSettingsModal>(FindObjectsInactive.Include);
            Assert.IsNotNull(modal, "Match_AR must contain ChibiGameSettingsModal.");

            modal.Open();
            yield return null;

            modal.LeftHandedToggle.isOn = true;
            yield return null;
            Assert.IsTrue(dock.IsLeftHanded, "AR BattleDock must mirror live when Left-Handed Battle Dock toggles ON.");
            Assert.Greater(dock.StatsSectionRect.anchorMin.x, 0.5f);

            modal.LeftHandedToggle.isOn = false;
            modal.Close();
            yield return null;
            Assert.IsFalse(dock.IsLeftHanded);
        }
    }
}

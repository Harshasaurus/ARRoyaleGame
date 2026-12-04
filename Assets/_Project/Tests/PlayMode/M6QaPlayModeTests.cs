using System;
using System.Collections;
using Lanefront.App;
using Lanefront.Core;
using Lanefront.Net;
using Lanefront.Presentation;
using Lanefront.Sim;
using Lanefront.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Lanefront.Tests.PlayMode
{
    public sealed class M6QaPlayModeTests
    {
        static readonly string[] AllScenes = { AppScenes.MainMenu, AppScenes.MatchFlat, AppScenes.MatchAr };

        [UnityTest]
        public IEnumerator M6_AllScenes_HaveZeroMissingScriptsAndActiveCameras()
        {
            for (int s = 0; s < AllScenes.Length; s++)
            {
                AsyncOperation op = SceneManager.LoadSceneAsync(AllScenes[s]);
                while (!op.isDone) yield return null;
                yield return null;

                Scene active = SceneManager.GetActiveScene();
                GameObject[] roots = active.GetRootGameObjects();
                int missingScripts = 0;
                for (int r = 0; r < roots.Length; r++)
                {
                    MonoBehaviour[] behaviours = roots[r].GetComponentsInChildren<MonoBehaviour>(true);
                    for (int b = 0; b < behaviours.Length; b++)
                    {
                        if (behaviours[b] == null)
                        {
                            missingScripts++;
                        }
                    }
                }

                Assert.Zero(missingScripts, $"Scene {AllScenes[s]} contains missing MonoBehaviour scripts.");
                Assert.IsNotNull(Camera.main, $"Scene {AllScenes[s]} must contain a tagged MainCamera.");
            }
        }

        [UnityTest]
        public IEnumerator M6_MainMenu_Interactive12CardDeckBuilder_SwapsAndPersistsCustomMask()
        {
            PlayerPrefs.SetString("arroyale.deckMask", SimConstants.DefaultDeckMask.ToString());
            PlayerPrefs.Save();

            AsyncOperation op = SceneManager.LoadSceneAsync(AppScenes.MainMenu);
            while (!op.isDone) yield return null;
            yield return null;

            GameObject deckBtn = GameObject.Find("DeckFeatureCard");
            Assert.IsNotNull(deckBtn);
            deckBtn.GetComponent<Button>().onClick.Invoke();
            yield return null;

            // Verify all 12 deck cards exist with assigned icon sprites, then swap in Fireball (8) and Lancer (11).
            Button card8Btn = null;
            Button card11Btn = null;
            for (int i = 0; i < 12; i++)
            {
                GameObject cardGo = GameObject.Find($"DeckPreview_{i}");
                Assert.IsNotNull(cardGo, $"DeckPreview_{i} must exist inside DeckModalBackdrop.");
                Image iconImg = cardGo.transform.Find("Icon")?.GetComponent<Image>();
                Assert.IsNotNull(iconImg);
                Assert.IsNotNull(iconImg.sprite, $"DeckPreview_{i} icon sprite must be rendered and assigned.");
                if (i == 8) card8Btn = cardGo.GetComponent<Button>();
                if (i == 11) card11Btn = cardGo.GetComponent<Button>();
            }

            Assert.IsNotNull(card8Btn);
            Assert.IsNotNull(card11Btn);
            card8Btn.onClick.Invoke();
            card11Btn.onClick.Invoke();
            yield return null;

            var settings = new PlayerPrefsSettingsService();
            uint mask = settings.DeckMask;
            bool hasFireball = false;
            bool hasLancer = false;
            for (int slot = 0; slot < 8; slot++)
            {
                byte id = (byte)((mask >> (slot * 4)) & 0xFu);
                if (id == 8) hasFireball = true;
                if (id == 11) hasLancer = true;
            }

            Assert.IsTrue(hasFireball, "Tapping DeckPreview_8 must persist Fireball into custom 8-card DeckMask.");
            Assert.IsTrue(hasLancer, "Tapping DeckPreview_11 must persist Lancer into custom 8-card DeckMask.");

            PlayerPrefs.SetString("arroyale.deckMask", SimConstants.DefaultDeckMask.ToString());
            PlayerPrefs.Save();
        }

        [UnityTest]
        public IEnumerator M6_CustomSpellAndLancerDuel_ZeroSteadyStateGcOver120Frames()
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(AppScenes.MatchFlat);
            while (!op.isDone) yield return null;
            yield return null;

            MatchInstaller installer = UnityEngine.Object.FindFirstObjectByType<MatchInstaller>();
            Assert.IsNotNull(installer);

            var localLink = (LocalMatchLink)installer.MatchLink;
            localLink.Runner.World.GetPlayer(SimConstants.OwnerA).SetDeckOrder(8, 9, 10, 11, 0, 1, 2, 3);
            localLink.Runner.World.GetPlayer(SimConstants.OwnerA).Energy = 10f;

            // Fast-forward 3.0s countdown then cast Fireball (slot 0), Frost (slot 1), and Lancer (slot 3).
            for (int i = 0; i < 16; i++)
            {
                installer.StepVisualFrame(0.20f);
            }

            Assert.AreEqual(PresentationPhase.Regulation, installer.Feed.Phase);
            Assert.IsTrue(installer.Presenter.TryDeployAt(0, 1, 13.5f, insideArenaBounds: true), "Fireball spell should cast on enemy side.");
            Assert.IsTrue(installer.Presenter.TryDeployAt(1, 0, 8.0f, insideArenaBounds: true), "Frost spell should cast at center bridge.");
            localLink.Runner.World.GetPlayer(SimConstants.OwnerA).Energy = 10f;
            Assert.IsTrue(installer.Presenter.TryDeployAt(3, 0, 4.0f, insideArenaBounds: true), "Lancer should deploy cleanly.");

            for (int w = 0; w < 30; w++)
            {
                installer.StepVisualFrame(0.016f);
            }

            long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
            for (int f = 0; f < 120; f++)
            {
                installer.StepVisualFrame(0.016f);
            }
            long allocBytes = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;

            Assert.Zero(allocBytes, "120 frames with spells, Lancers, projectiles & VFX must allocate 0 managed GC bytes.");
            Assert.GreaterOrEqual(installer.ViewManager.TotalEffectsSpawned, 3, "Spells and Lancer spawn must trigger pooled VFX bursts.");
        }
    }
}

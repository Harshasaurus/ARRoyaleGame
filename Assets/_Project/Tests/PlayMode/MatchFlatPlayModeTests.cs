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
            PlayerPrefs.SetFloat("arroyale.sfxVol", 0.85f);
            PlayerPrefs.Save();

            UiSfxPlayer sfx = UnityEngine.Object.FindFirstObjectByType<UiSfxPlayer>();
            if (sfx != null)
            {
                UnityEngine.Object.DestroyImmediate(sfx.gameObject);
            }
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
        public IEnumerator MainMenu_InteractiveButtons_AnimateOnPointerPressAndHover()
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(AppScenes.MainMenu);
            while (!op.isDone)
            {
                yield return null;
            }

            yield return null;

            GameObject battleBtnGo = GameObject.Find("PlayVsAiButton");
            Assert.IsNotNull(battleBtnGo, "PlayVsAiButton must exist in MainMenu.");
            UiInteractiveAnimator anim = battleBtnGo.GetComponent<UiInteractiveAnimator>();
            Assert.IsNotNull(anim, "PlayVsAiButton must carry UiInteractiveAnimator.");

            var evData = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
            anim.OnPointerEnter(evData);
            Assert.IsTrue(anim.IsHovered, "OnPointerEnter should mark UiInteractiveAnimator as hovered.");

            for (int i = 0; i < 6; i++)
            {
                yield return null;
            }
            Assert.Greater(battleBtnGo.transform.localScale.x, 1.005f, "Hovered Battle CTA should lift scale smoothly above 1.0.");

            anim.OnPointerDown(evData);
            Assert.IsTrue(anim.IsPressed, "OnPointerDown should mark UiInteractiveAnimator as pressed.");
            for (int i = 0; i < 6; i++)
            {
                yield return null;
            }
            Assert.Less(battleBtnGo.transform.localScale.x, 0.985f, "Pressed Battle CTA should squish scale cleanly below 1.0.");

            anim.OnPointerUp(evData);
            anim.OnPointerExit(evData);
            Assert.IsFalse(anim.IsPressed, "OnPointerUp should release pressed state.");
            Assert.IsFalse(anim.IsHovered, "OnPointerExit should release hovered state.");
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
            float expectedUnitScale = installer.Mapper.RenderScale * UnitView.MiniatureScaleMultiplier;
            Assert.AreEqual(expectedUnitScale, sampleView.transform.localScale.x, 1e-4f, "UnitView scale must track BattlefieldMapper.RenderScale so units stay tabletop-miniature sized.");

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
            var localLink = (LocalMatchLink)installer.MatchLink;
            installer.Replica.Reset();
            installer.Feed.ResetMatchCounters();
            localLink.Runner.StartMatch(77u, 88u, skipCountdown: true, opponentSource: null);
            localLink.Runner.World.GetPlayer(SimConstants.OwnerA).SetDeckOrder(7, 0, 1, 2, 3, 4, 5, 6);
            localLink.Runner.World.SideTowers[3].Hp = 0f;
            localLink.Runner.World.Bases[SimConstants.OwnerB].Hp = 15f;
            installer.StepVisualFrame(0.05f);
            StepSeconds(installer, 2.2f);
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
            localLink.Runner.StartMatch(99u, 111u, skipCountdown: true, opponentSource: null);
            StepSeconds(installer, 241.0f);

            Assert.AreEqual(PresentationPhase.Ended, installer.Feed.Phase);
            Assert.AreEqual(SimConstants.NoPlayer, installer.Feed.WinnerSlot);
            Assert.AreEqual(PresentationEndReason.SuddenDeathTimeoutDraw, installer.Feed.EndReason);
            Assert.IsTrue(installer.HudView.IsResultVisible);
            Assert.AreEqual("DRAW", installer.HudView.ResultTitleText);
        }

        [UnityTest]
        public IEnumerator MainMenu_UiSfx_VariationsDoNotRepeat_CooldownGatesSpam_AndRespectsMute()
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(AppScenes.MainMenu);
            while (!op.isDone)
            {
                yield return null;
            }

            yield return null;

            GameObject settingsBtnGo = GameObject.Find("SettingsButton");
            Assert.IsNotNull(settingsBtnGo, "SettingsButton must exist in MainMenu.");
            UnityEngine.UI.Button settingsBtn = settingsBtnGo.GetComponent<UnityEngine.UI.Button>();
            settingsBtn.onClick.Invoke();

            UiSfxPlayer sfx = UnityEngine.Object.FindFirstObjectByType<UiSfxPlayer>();
            Assert.IsNotNull(sfx, "UiSfxPlayer should resolve cleanly when interacting with Menu UI.");
            Assert.AreEqual(UiSfxType.ModalOpen, sfx.LastPlayedType);
            int initialPlays = sfx.TotalPlayCount;

            // Immediate back-to-back invocation within the same frame should be throttled cleanly
            GameObject diffBtnGo = GameObject.Find("DifficultyButton");
            Assert.IsNotNull(diffBtnGo, "DifficultyButton must exist inside SettingsModal.");
            UnityEngine.UI.Button diffBtn = diffBtnGo.GetComponent<UnityEngine.UI.Button>();
            diffBtn.onClick.Invoke();
            Assert.GreaterOrEqual(sfx.SuppressedByCooldownCount, 1, "Same-frame button spam should be suppressed cleanly.");

            int lastVar = -1;
            for (int i = 0; i < 4; i++)
            {
                yield return new WaitForSecondsRealtime(0.075f);
                diffBtn.onClick.Invoke();
                Assert.AreEqual(UiSfxType.SoftClick, sfx.LastPlayedType);
                if (i > 0)
                {
                    Assert.AreNotEqual(lastVar, sfx.LastPlayedVariation, "Consecutive SoftClicks must not repeat the same variant.");
                }
                lastVar = sfx.LastPlayedVariation;
            }
            Assert.Greater(sfx.TotalPlayCount, initialPlays);

            // Setting SFX slider to 0 should mute subsequent UI sounds
            GameObject sfxSliderGo = GameObject.Find("SfxVolumeSlider");
            Assert.IsNotNull(sfxSliderGo, "SfxVolumeSlider should exist inside SettingsModal.");
            UnityEngine.UI.Slider sfxSlider = sfxSliderGo.GetComponent<UnityEngine.UI.Slider>();
            sfxSlider.value = 0f;
            yield return new WaitForSecondsRealtime(0.11f);
            int countBeforeMutedClose = sfx.TotalPlayCount;

            GameObject closeSettingsGo = GameObject.Find("CloseSettings");
            Assert.IsNotNull(closeSettingsGo);
            closeSettingsGo.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Assert.AreEqual(countBeforeMutedClose, sfx.TotalPlayCount, "Muted SFX slider (0%) must silence button clicks.");
        }

        [UnityTest]
        public IEnumerator MatchFlat_HudSfx_CardSelectDeployAndReject_PlayDistinctCues()
        {
            PlayerPrefs.SetFloat("arroyale.sfxVol", 0.85f);
            PlayerPrefs.Save();

            MatchInstaller installer = null;
            yield return LoadMatchFlatCoroutine(result => installer = result);

            StepSeconds(installer, 5.5f);

            UiSfxPlayer sfx = UnityEngine.Object.FindFirstObjectByType<UiSfxPlayer>();
            Assert.IsNotNull(sfx, "UiSfxPlayer should resolve cleanly in Match_Flat.");

            // Select slot 0 -> CardSelect
            installer.Presenter.SelectSlot(0);
            Assert.AreEqual(UiSfxType.CardSelect, sfx.LastPlayedType);

            yield return new WaitForSecondsRealtime(0.08f);
            // Toggle same slot off -> CardDeselect
            installer.Presenter.SelectSlot(0);
            Assert.AreEqual(UiSfxType.CardDeselect, sfx.LastPlayedType);

            yield return new WaitForSecondsRealtime(0.08f);
            // Outside deploy zone -> CardReject
            Assert.IsFalse(installer.Presenter.TryDeployAt(0, 1, 11.5f, insideArenaBounds: true));
            Assert.AreEqual(UiSfxType.CardReject, sfx.LastPlayedType);

            yield return new WaitForSecondsRealtime(0.25f);
            // Valid deploy -> CardDeploy (after sim processes tick; must not trigger CardDeselect)
            Assert.IsTrue(installer.Presenter.TryDeployAt(0, 1, 3.0f, insideArenaBounds: true));
            int beforeDeployCount = sfx.TotalPlayCount;
            StepSeconds(installer, 0.10f);
            Assert.AreEqual(UiSfxType.CardDeploy, sfx.LastPlayedType);
            Assert.AreEqual(beforeDeployCount + 1, sfx.TotalPlayCount, "Submitting deploy should play CardDeploy cleanly without a duplicate CardDeselect.");
        }

        [UnityTest]
        public IEnumerator MainMenu_AndMatch_EventSystemRaycast_HitsArButtonAndAllFourCards()
        {
            AsyncOperation menuOp = SceneManager.LoadSceneAsync(AppScenes.MainMenu);
            while (!menuOp.isDone)
            {
                yield return null;
            }

            yield return null;

            GameObject arBtnGo = GameObject.Find("OpenMatchArButton");
            Assert.IsNotNull(arBtnGo, "OpenMatchArButton must exist in MainMenu.");
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            Assert.IsNotNull(es);

            var rayHits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>(8);
            Vector2 arScreenPos = RectTransformUtility.WorldToScreenPoint(null, arBtnGo.GetComponent<RectTransform>().position);
            var pe = new UnityEngine.EventSystems.PointerEventData(es) { position = arScreenPos };
            es.RaycastAll(pe, rayHits);
            Assert.Greater(rayHits.Count, 0, "OpenMatchArButton center must hit Canvas UI.");
            Assert.IsTrue(rayHits[0].gameObject == arBtnGo || rayHits[0].gameObject.transform.IsChildOf(arBtnGo.transform),
                $"OpenMatchArButton must not be blocked; hit {rayHits[0].gameObject.name}");

            MatchInstaller installer = null;
            yield return LoadMatchFlatCoroutine(result => installer = result);

            StepSeconds(installer, 5.5f);
            Canvas hudCanvas = installer.HudView.GetComponent<Canvas>();
            Camera hudCam = hudCanvas != null && hudCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? hudCanvas.worldCamera : null;
            es = UnityEngine.EventSystems.EventSystem.current;

            for (int c = 0; c < 4; c++)
            {
                GameObject cardGo = GameObject.Find($"CardSlot_{c}");
                Assert.IsNotNull(cardGo, $"CardSlot_{c} must exist.");
                CardSlotView cardView = cardGo.GetComponent<CardSlotView>();
                Assert.IsNotNull(cardView);

                Vector2 cardPos = RectTransformUtility.WorldToScreenPoint(hudCam, cardGo.GetComponent<RectTransform>().position);
                pe.position = cardPos;
                rayHits.Clear();
                es.RaycastAll(pe, rayHits);
                Assert.Greater(rayHits.Count, 0, $"CardSlot_{c} must hit Canvas UI.");
                Assert.IsTrue(rayHits[0].gameObject == cardGo || rayHits[0].gameObject.transform.IsChildOf(cardGo.transform),
                    $"CardSlot_{c} is blocked by {rayHits[0].gameObject.name}");

                // Tap sequence (including slight thumb jitter under drag threshold) must select card c cleanly
                cardView.OnPointerDown(new UnityEngine.EventSystems.PointerEventData(es) { position = cardPos });
                cardView.OnDrag(new UnityEngine.EventSystems.PointerEventData(es) { position = cardPos + new Vector2(10f, 12f) });
                cardView.OnPointerUp(new UnityEngine.EventSystems.PointerEventData(es) { position = cardPos + new Vector2(10f, 12f) });
                Assert.AreEqual(c, installer.Presenter.SelectedSlot, $"Tapping CardSlot_{c} must select slot {c}.");
            }
        }

        [UnityTest]
        public IEnumerator MatchFlat_EmotesCrownsAndReplayPlayback_WorkCleanly()
        {
            MatchInstaller installer = null;
            yield return LoadMatchFlatCoroutine(result => installer = result);

            StepSeconds(installer, 3.2f);

            // Trigger local quick emote -> verify EmoteReceived fires cleanly
            byte receivedEmote = 255;
            installer.Feed.EmoteReceived += (slot, id) => receivedEmote = id;
            installer.Presenter.SendEmote(1);
            Assert.AreEqual(1, receivedEmote);

            // Collapse Enemy Left Tower -> step 0.25s for 10 Hz snapshot delivery -> verify 1 Crown & Replay auto-save
            var localLink = (LocalMatchLink)installer.MatchLink;
            localLink.Runner.World.SideTowers[2].Hp = 0f;
            StepSeconds(installer, 0.25f);
            Assert.AreEqual(1, installer.Feed.CrownsA, "Collapsing one enemy side tower must award 1 Crown.");

            installer.Presenter.RequestQuitMatch();
            StepSeconds(installer, 0.20f);
            Assert.IsTrue(LastMatchReplayStore.HasSavedReplay(), "Match end must automatically save last match replay.");
        }

        [UnityTest]
        public IEnumerator MatchFlat_DestroyedSideTower_TroopsRotateTowardEnemyKingTower()
        {
            MatchInstaller installer = null;
            yield return LoadMatchFlatCoroutine(result => installer = result);

            StepSeconds(installer, 5.5f);
            var localLink = (LocalMatchLink)installer.MatchLink;
            SimWorld world = localLink.Runner.World;

            // Spawn OwnerA Footman close to OwnerB Left Side Tower on Lane 0 (s=13.0)
            Assert.IsTrue(world.Rules.TryGetUnit(0, out UnitStats footmanStats));
            int slot = world.Units.Spawn(SimConstants.OwnerA, 0, in footmanStats, 13.0f, out ushort unitId);
            Assert.GreaterOrEqual(slot, 0);
            world.Units.State[slot] = UnitState.Moving;
            world.Units.DeployRemaining[slot] = 0f;

            // Isolate Footman vs towers by clearing AI-spawned opponent units during this unit-targeting check.
            for (int i = 0; i < 12; i++)
            {
                ClearEnemyUnits(world);
                installer.StepVisualFrame(0.05f);
            }

            UnitView view = installer.ViewManager.TryGetActiveView(unitId);
            Assert.IsNotNull(view);
            Transform pivot = view.transform.Find("VisualPivot");
            Assert.IsNotNull(pivot);

            float initialYaw = pivot.localEulerAngles.y;
            if (initialYaw > 180f) initialYaw -= 360f;
            Assert.Less(Mathf.Abs(initialYaw), 20f, "Troop on Lane 0 should initially face generally toward Lane 0 Side Tower.");

            // Destroy OwnerB Left Side Tower -> troop should re-orient sharply inward toward OwnerB King Tower.
            world.SideTowers[2].Hp = 0f;
            for (int i = 0; i < 16; i++)
            {
                ClearEnemyUnits(world);
                installer.StepVisualFrame(0.05f);
            }

            float newYaw = pivot.localEulerAngles.y;
            if (newYaw > 180f) newYaw -= 360f;
            Assert.Greater(newYaw, initialYaw + 20f, "After Side Tower is destroyed, troop must pivot toward the active King Tower.");
            Assert.Greater(newYaw, 30f, "After Side Tower is destroyed, troop must orient toward the active King Tower.");

            // Continue stepping so Footman physically walks inward across the diagonal path to Middle King Tower (x -> 0) and attacks it.
            float initialKingHp = world.Bases[SimConstants.OwnerB].Hp;
            for (int i = 0; i < 45; i++)
            {
                ClearEnemyUnits(world);
                installer.StepVisualFrame(0.05f);
            }
            Assert.Less(Mathf.Abs(view.transform.position.x), Mathf.Abs(installer.Mapper.SimToWorld(0, 13.0f).x) * 0.45f,
                "Troop must physically travel inward toward the Middle King Tower after Side Tower collapse.");
            Assert.Less(world.Bases[SimConstants.OwnerB].Hp, initialKingHp,
                "Troop must reach and deal damage to the Middle King Tower after travelling to it.");
        }

        [UnityTest]
        public IEnumerator MatchFlat_Skyraider_FacesForwardWhenAdvancingAfterGroundTroopPassesBehind()
        {
            MatchInstaller installer = null;
            yield return LoadMatchFlatCoroutine(result => installer = result);

            StepSeconds(installer, 5.5f);
            var localLink = (LocalMatchLink)installer.MatchLink;
            SimWorld world = localLink.Runner.World;

            ClearEnemyUnits(world);
            Assert.IsTrue(world.Rules.TryGetUnit(4, out UnitStats skyStats));
            Assert.IsTrue(world.Rules.TryGetUnit(3, out UnitStats bulwarkStats));

            int skySlot = world.Units.Spawn(SimConstants.OwnerA, 1, in skyStats, 4.2f, out ushort skyId);
            int enemySlot = world.Units.Spawn(SimConstants.OwnerB, 1, in bulwarkStats, 4.6f, out _);
            Assert.GreaterOrEqual(skySlot, 0);
            Assert.GreaterOrEqual(enemySlot, 0);
            world.Units.State[skySlot] = UnitState.Moving;
            world.Units.DeployRemaining[skySlot] = 0f;
            world.Units.State[enemySlot] = UnitState.Moving;
            world.Units.DeployRemaining[enemySlot] = 0f;

            // Step so Skyraider attacks enemy Bulwark while Bulwark ignores air and marches past toward OwnerA base.
            StepSeconds(installer, 1.5f);

            // Simulate enemy Bulwark walking past behind Skyraider out of range while staying alive near OwnerA tower.
            world.Units.PosS[enemySlot] = 1.6f;
            for (int i = 0; i < 20; i++)
            {
                installer.StepVisualFrame(0.05f);
            }

            UnitView skyView = installer.ViewManager.TryGetActiveView(skyId);
            Assert.IsNotNull(skyView, "Skyraider UnitView must stay active.");
            Transform pivot = skyView.transform.Find("VisualPivot");
            Assert.IsNotNull(pivot);

            float localYaw = pivot.localEulerAngles.y;
            if (localYaw > 180f) localYaw -= 360f;
            Assert.Less(Mathf.Abs(localYaw), 25f, "Skyraider moving toward enemy base must face forward, never backward toward old behind-target.");
        }

        [UnityTest]
        public IEnumerator MatchFlat_OrbitCamera_ZoomsCloseAndWideSmoothly()
        {
            MatchInstaller installer = null;
            yield return LoadMatchFlatCoroutine(result => installer = result);

            OrbitCameraController cam = UnityEngine.Object.FindFirstObjectByType<OrbitCameraController>();
            Assert.IsNotNull(cam);

            for (int i = 0; i < 14; i++)
            {
                cam.ZoomBy(2f);
            }
            Assert.LessOrEqual(cam.DistanceMeters, 0.35f, "Players must be able to zoom closely into the tabletop action (< 0.35m).");

            for (int i = 0; i < 24; i++)
            {
                cam.ZoomBy(-2f);
            }
            Assert.GreaterOrEqual(cam.DistanceMeters, 2.40f, "Players must be able to zoom out for a full kingdom view (>= 2.40m).");
        }

        static void ClearEnemyUnits(SimWorld world)
        {
            for (int ui = world.Units.ActiveCount - 1; ui >= 0; ui--)
            {
                int otherSlot = world.Units.ActiveSlots[ui];
                if (world.Units.Owner[otherSlot] == SimConstants.OwnerB)
                {
                    world.Units.Hp[otherSlot] = 0f;
                }
            }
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

using System.Collections;
using System.Collections.Generic;
using Lanefront.App;
using Lanefront.Core;
using Lanefront.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Lanefront.Tests.PlayMode
{
    public sealed class UiLayoutAuditPlayModeTests
    {
        [UnityTest]
        public IEnumerator MainMenu_GuideNavigation_OpaqueBackdrop_ActiveGuideTab_AndNoTextOverflow()
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(AppScenes.MainMenu);
            while (!op.isDone) yield return null;
            yield return null;

            Canvas canvas = Object.FindFirstObjectByType<Canvas>();
            Assert.IsNotNull(canvas);
            Canvas.ForceUpdateCanvases();

            // 1. Audit Home screen active NoWrap labels
            AssertNoOverflowingText(canvas.transform, "MainMenu Home");

            // 2. Open Deck -> click Guide -> verify Guide highlights tab 3 and has opaque backdrop covering Home
            BottomNavDock homeDock = canvas.transform.Find("SafeAreaRoot/BottomNavDock")?.GetComponent<BottomNavDock>();
            GameObject deckModal = canvas.transform.Find("DeckModalBackdrop")?.gameObject;
            GameObject partyModal = canvas.transform.Find("PartyModalBackdrop")?.gameObject;
            GameObject guideModal = canvas.transform.Find("HowToPlayModalBackdrop")?.gameObject;
            Assert.IsNotNull(homeDock);
            Assert.IsNotNull(deckModal);
            Assert.IsNotNull(partyModal);
            Assert.IsNotNull(guideModal);

            homeDock.SetActiveTab(1, notify: true);
            yield return null;
            Assert.IsTrue(deckModal.activeSelf, "Deck modal should open on tab 1.");
            Canvas.ForceUpdateCanvases();
            AssertNoOverflowingText(deckModal.transform, "Deck Builder");

            BottomNavDock deckDock = deckModal.GetComponentInChildren<BottomNavDock>(true);
            Assert.IsNotNull(deckDock);
            deckDock.SetActiveTab(3, notify: true);
            yield return null;

            Assert.IsFalse(deckModal.activeSelf, "Deck modal must close when switching to Guide.");
            Assert.IsTrue(guideModal.activeSelf, "Guide screen must open when clicking Guide from Deck.");
            Assert.AreEqual(3, homeDock.ActiveIndex, "Home BottomNavDock must reflect Guide (3) active.");
            BottomNavDock guideDock = guideModal.GetComponentInChildren<BottomNavDock>(true);
            Assert.IsNotNull(guideDock);
            Assert.AreEqual(3, guideDock.ActiveIndex, "Guide BottomNavDock must highlight Guide (3).");

            Image guideBg = guideModal.transform.Find("KingdomBackdrop")?.GetComponent<Image>();
            Assert.IsNotNull(guideBg, "Guide screen must have full opaque KingdomBackdrop covering Home UI.");
            Assert.GreaterOrEqual(guideBg.color.a, 0.99f, "Guide KingdomBackdrop must be fully opaque.");

            Canvas.ForceUpdateCanvases();
            AssertNoOverflowingText(guideModal.transform, "Guide Screen");

            // 3. Open 2P Wi-Fi -> check FlatPill text -> click Guide -> verify clean switch
            guideDock.SetActiveTab(2, notify: true);
            yield return null;
            Assert.IsFalse(guideModal.activeSelf);
            Assert.IsTrue(partyModal.activeSelf, "2P Wi-Fi screen must open on tab 2.");
            Canvas.ForceUpdateCanvases();

            TMP_Text flatPillLbl = partyModal.transform.Find("PartyPanel/PartyArenaToggleButton/FlatPill/Label")?.GetComponent<TMP_Text>();
            Assert.IsNotNull(flatPillLbl);
            Assert.AreEqual("Flat 3D", flatPillLbl.text, "2P Wi-Fi FlatPill must retain concise 'Flat 3D' label.");
            AssertNoOverflowingText(partyModal.transform, "2P Wi-Fi Party");

            BottomNavDock wifiDock = partyModal.GetComponentInChildren<BottomNavDock>(true);
            Assert.IsNotNull(wifiDock);
            wifiDock.SetActiveTab(3, notify: true);
            yield return null;
            Assert.IsFalse(partyModal.activeSelf, "2P Wi-Fi must close when clicking Guide.");
            Assert.IsTrue(guideModal.activeSelf, "Guide must open when clicked from 2P Wi-Fi.");
            Assert.AreEqual(3, guideDock.ActiveIndex);
            Canvas.ForceUpdateCanvases();
            AssertNoOverflowingText(guideModal.transform, "Guide");

            // 4. Verify BackToBattleButton dimensions and label font size are identical across Deck, 2P Wi-Fi, and Guide
            RectTransform deckBack = deckModal.transform.Find("SafeAreaRoot/TopBarRow/BackToBattleButton")?.GetComponent<RectTransform>();
            RectTransform wifiBack = partyModal.transform.Find("SafeAreaRoot/TopBarRow/BackToBattleButton")?.GetComponent<RectTransform>();
            RectTransform guideBack = guideModal.transform.Find("SafeAreaRoot/TopBarRow/BackToBattleButton")?.GetComponent<RectTransform>();
            Assert.IsNotNull(deckBack, "Deck TopBarRow/BackToBattleButton missing.");
            Assert.IsNotNull(wifiBack, "2P Wi-Fi TopBarRow/BackToBattleButton missing.");
            Assert.IsNotNull(guideBack, "Guide TopBarRow/BackToBattleButton missing.");
            Assert.AreEqual(deckBack.sizeDelta.x, wifiBack.sizeDelta.x, 0.5f, "Deck and Wi-Fi Back button widths must match.");
            Assert.AreEqual(deckBack.sizeDelta.y, wifiBack.sizeDelta.y, 0.5f, "Deck and Wi-Fi Back button heights must match.");
            Assert.AreEqual(deckBack.sizeDelta.x, guideBack.sizeDelta.x, 0.5f, "Deck and Guide Back button widths must match.");
            Assert.AreEqual(deckBack.sizeDelta.y, guideBack.sizeDelta.y, 0.5f, "Deck and Guide Back button heights must match.");

            TMP_Text deckBackLbl = deckBack.GetComponent<ToyButton>()?.Label;
            TMP_Text wifiBackLbl = wifiBack.GetComponent<ToyButton>()?.Label;
            TMP_Text guideBackLbl = guideBack.GetComponent<ToyButton>()?.Label;
            Assert.IsNotNull(deckBackLbl);
            Assert.IsNotNull(wifiBackLbl);
            Assert.IsNotNull(guideBackLbl);
            Assert.AreEqual(deckBackLbl.fontSize, wifiBackLbl.fontSize, 0.1f, "Deck and Wi-Fi Back button font sizes must match.");
            Assert.AreEqual(deckBackLbl.fontSize, guideBackLbl.fontSize, 0.1f, "Deck and Guide Back button font sizes must match.");
        }

        [UnityTest]
        public IEnumerator MatchFlatAndMatchAr_HudTextsFitCleanlyWithoutOverflow()
        {
            // Check Match_Flat HUD
            AsyncOperation flatOp = SceneManager.LoadSceneAsync(AppScenes.MatchFlat);
            while (!flatOp.isDone) yield return null;
            yield return null;

            Canvas flatCanvas = Object.FindFirstObjectByType<Canvas>();
            Assert.IsNotNull(flatCanvas);
            Canvas.ForceUpdateCanvases();
            AssertNoOverflowingText(flatCanvas.transform, "Match_Flat HUD");

            // Check Match_AR HUD (including ArLockedBadge)
            AsyncOperation arOp = SceneManager.LoadSceneAsync(AppScenes.MatchAr);
            while (!arOp.isDone) yield return null;
            yield return null;

            Canvas arCanvas = Object.FindFirstObjectByType<Canvas>();
            Assert.IsNotNull(arCanvas);
            Transform arLockedBadge = arCanvas.transform.Find("SafeAreaRoot/TopEdgeBar/TimerPill/ArLockedBadge");
            Assert.IsNotNull(arLockedBadge, "Match_AR HUD must contain ArLockedBadge.");
            Transform arLockedTextTf = arLockedBadge.Find("Text");
            Assert.IsNotNull(arLockedTextTf);
            TMP_Text arLockedTxt = arLockedTextTf.GetComponent<TMP_Text>();

            // Temporarily force TopEdgeBar active for layout measurement if hidden behind AR scan overlay
            Transform topBar = arCanvas.transform.Find("SafeAreaRoot/TopEdgeBar");
            bool wasTopActive = topBar != null && topBar.gameObject.activeSelf;
            if (topBar != null) topBar.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(arLockedBadge.GetComponent<RectTransform>());
            arLockedTxt.ForceMeshUpdate();

            Rect badgeRect = arLockedBadge.GetComponent<RectTransform>().rect;
            Rect textRect = arLockedTextTf.GetComponent<RectTransform>().rect;
            Assert.LessOrEqual(
                arLockedTxt.preferredWidth,
                badgeRect.width - 20f,
                $"AR LOCKED text ({arLockedTxt.preferredWidth:F1}px) must fit comfortably inside ArLockedBadge ({badgeRect.width:F1}px).");
            Assert.LessOrEqual(
                textRect.width,
                badgeRect.width - 10f,
                "ArLockedBadge/Text rect must stay inside ArLockedBadge.");
            Vector3 badgeWorldCenter = arLockedBadge.GetComponent<RectTransform>().TransformPoint(badgeRect.center);
            Vector3 textWorldCenter = arLockedTextTf.GetComponent<RectTransform>().TransformPoint(textRect.center);
            Assert.LessOrEqual(
                Mathf.Abs(badgeWorldCenter.y - textWorldCenter.y),
                3.5f,
                "ArLockedBadge/Text must stay vertically centered inside ArLockedBadge.");

            AssertNoOverflowingText(arCanvas.transform, "Match_AR HUD");
            if (topBar != null) topBar.gameObject.SetActive(wasTopActive);
        }

        static void AssertNoOverflowingText(Transform root, string contextName)
        {
            TMP_Text[] labels = root.GetComponentsInChildren<TMP_Text>(false);
            var failures = new List<string>();
            for (int i = 0; i < labels.Length; i++)
            {
                TMP_Text tmp = labels[i];
                if (tmp == null || !tmp.gameObject.activeInHierarchy) continue;
                if (tmp.textWrappingMode != TextWrappingModes.NoWrap) continue;
                if (string.IsNullOrWhiteSpace(tmp.text)) continue;

                // Ignore test-proxy / invisible zero-alpha compatibility labels
                CanvasGroup cg = tmp.GetComponentInParent<CanvasGroup>();
                if (cg != null && cg.alpha <= 0.01f) continue;
                if (tmp.color.a <= 0.01f) continue;
                if (tmp.rectTransform.rect.width <= 1f) continue;

                tmp.ForceMeshUpdate();
                float availW = tmp.rectTransform.rect.width;
                float availH = tmp.rectTransform.rect.height;
                float usedW = tmp.textInfo != null && tmp.textInfo.characterCount > 0
                    ? tmp.preferredWidth
                    : 0f;
                float usedH = tmp.textInfo != null && tmp.textInfo.characterCount > 0
                    ? tmp.preferredHeight
                    : 0f;

                // Allow auto-sized TMP labels (rendered font size may shrink below preferredWidth at maxSize)
                if (tmp.enableAutoSizing)
                {
                    Vector2 rendered = tmp.GetRenderedValues(onlyVisibleCharacters: true);
                    usedW = rendered.x;
                    usedH = rendered.y;
                }

                if (usedW > availW + 6f)
                {
                    failures.Add($"{tmp.name} ('{tmp.text}'): textW={usedW:F1} > rectW={availW:F1}");
                }
                if (availH > 4f && usedH > availH + 6f)
                {
                    failures.Add($"{tmp.name} ('{tmp.text}'): textH={usedH:F1} > rectH={availH:F1}");
                }
            }

            Assert.IsEmpty(failures, $"[{contextName}] Text overflow detected:\n" + string.Join("\n", failures));
        }
    }
}

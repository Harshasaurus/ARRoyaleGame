using System;
using Lanefront.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.UI
{
    /// <summary>
    /// Controls the dual-state Chibi Toybox End-Match Result Popups (Victory and Defeat):
    /// drives crown pedestals, sunbeam & confetti particles, animated reward counter rollups, and action hooks.
    /// </summary>
    public sealed class ChibiEndMatchPopup : MonoBehaviour
    {
        [Header("Root Mode Containers")]
        [SerializeField] GameObject _victoryGroup;
        [SerializeField] GameObject _defeatGroup;

        [Header("Shared Ambient Effects")]
        [SerializeField] RectTransform _sunbeamTransform;
        [SerializeField] RectTransform _victoryChestTransform;
        [SerializeField] RectTransform[] _victoryConfetti;
        [SerializeField] RectTransform[] _defeatDust;

        [Header("Victory Controls & Readouts")]
        [SerializeField] TMP_Text _victoryBannerLabel;
        [SerializeField] Image[] _victoryPedestalCrowns;
        [SerializeField] TMP_Text _victoryCrownsText;
        [SerializeField] TMP_Text _victoryScoreText;
        [SerializeField] TMP_Text _victoryTrophyValue;
        [SerializeField] TMP_Text _victoryGoldValue;
        [SerializeField] TMP_Text _victoryShardValue;
        [SerializeField] Button _victoryShareButton;
        [SerializeField] Button _victoryClaimButton;

        [Header("Defeat Controls & Readouts")]
        [SerializeField] TMP_Text _defeatBannerLabel;
        [SerializeField] Image _defeatLeftCrown;
        [SerializeField] Image[] _defeatRightCrowns;
        [SerializeField] TMP_Text _defeatScoreText;
        [SerializeField] TMP_Text _defeatCrownsEarnedText;
        [SerializeField] TMP_Text _defeatSubheaderText;
        [SerializeField] TMP_Text _defeatTrophyValue;
        [SerializeField] TMP_Text _defeatGoldValue;
        [SerializeField] TMP_Text _defeatXpValue;
        [SerializeField] TMP_Text _defeatTipText;
        [SerializeField] Button _defeatTryAgainButton;
        [SerializeField] Button _defeatContinueButton;

        public event Action ClaimOrContinueClicked;
        public event Action TryAgainClicked;
        public event Action ShareClicked;

        public Button VictoryClaimButton => _victoryClaimButton;
        public Button VictoryShareButton => _victoryShareButton;
        public Button DefeatTryAgainButton => _defeatTryAgainButton;
        public Button DefeatContinueButton => _defeatContinueButton;
        public bool IsVictoryActive => _victoryGroup != null && _victoryGroup.activeInHierarchy;
        public bool IsDefeatActive => _defeatGroup != null && _defeatGroup.activeInHierarchy;

        static readonly string[] TacticalTips =
        {
            "TIP: Try upgrading your Archers or adding Bulwark to your deck!",
            "TIP: Hold 3 Elixir to counter fast Swarm pushes with Fireball!",
            "TIP: Place Mender behind Bulwark so troops stay healed through the bridge!",
            "TIP: Drop Skyraider over ground-only melee counters for bonus tower damage!"
        };

        bool _isVictoryMode;
        bool _isDrawMode;
        int _targetTrophyDelta;
        int _targetGoldDelta;
        int _targetShardDelta;
        int _targetXpDelta;
        float _rollupTimer;
        bool _rollingNumbers;
        float _animClock;

        Vector2[] _confettiRestPos;
        float[] _confettiSpeeds;
        Vector2[] _dustRestPos;

        void Awake()
        {
            CacheParticleRestPoses();
        }

        void OnEnable()
        {
            WireButtons(true);
        }

        void OnDisable()
        {
            WireButtons(false);
        }

        /// <summary>Populates serialized UI references created by ARRoyaleGameplayScreensBuilder.</summary>
        public void BindReferences(
            GameObject victoryGroup,
            GameObject defeatGroup,
            RectTransform sunbeamTransform,
            RectTransform victoryChestTransform,
            RectTransform[] victoryConfetti,
            RectTransform[] defeatDust,
            TMP_Text victoryBannerLabel,
            Image[] victoryPedestalCrowns,
            TMP_Text victoryCrownsText,
            TMP_Text victoryScoreText,
            TMP_Text victoryTrophyValue,
            TMP_Text victoryGoldValue,
            TMP_Text victoryShardValue,
            Button victoryShareButton,
            Button victoryClaimButton,
            TMP_Text defeatBannerLabel,
            Image defeatLeftCrown,
            Image[] defeatRightCrowns,
            TMP_Text defeatScoreText,
            TMP_Text defeatCrownsEarnedText,
            TMP_Text defeatSubheaderText,
            TMP_Text defeatTrophyValue,
            TMP_Text defeatGoldValue,
            TMP_Text defeatXpValue,
            TMP_Text defeatTipText,
            Button defeatTryAgainButton,
            Button defeatContinueButton)
        {
            _victoryGroup = victoryGroup;
            _defeatGroup = defeatGroup;
            _sunbeamTransform = sunbeamTransform;
            _victoryChestTransform = victoryChestTransform;
            _victoryConfetti = victoryConfetti;
            _defeatDust = defeatDust;
            _victoryBannerLabel = victoryBannerLabel;
            _victoryPedestalCrowns = victoryPedestalCrowns;
            _victoryCrownsText = victoryCrownsText;
            _victoryScoreText = victoryScoreText;
            _victoryTrophyValue = victoryTrophyValue;
            _victoryGoldValue = victoryGoldValue;
            _victoryShardValue = victoryShardValue;
            _victoryShareButton = victoryShareButton;
            _victoryClaimButton = victoryClaimButton;
            _defeatBannerLabel = defeatBannerLabel;
            _defeatLeftCrown = defeatLeftCrown;
            _defeatRightCrowns = defeatRightCrowns;
            _defeatScoreText = defeatScoreText;
            _defeatCrownsEarnedText = defeatCrownsEarnedText;
            _defeatSubheaderText = defeatSubheaderText;
            _defeatTrophyValue = defeatTrophyValue;
            _defeatGoldValue = defeatGoldValue;
            _defeatXpValue = defeatXpValue;
            _defeatTipText = defeatTipText;
            _defeatTryAgainButton = defeatTryAgainButton;
            _defeatContinueButton = defeatContinueButton;
            CacheParticleRestPoses();
        }

        /// <summary>Displays Victory or Defeat state cleanly with animated reward rollups and dynamic crown scores.</summary>
        public void ShowResult(
            bool isVictory,
            bool isDraw,
            int playerCrowns,
            int enemyCrowns,
            MatchRewardDelta delta,
            bool animateRollup = true)
        {
            _isVictoryMode = isVictory || isDraw;
            _isDrawMode = isDraw;
            _targetTrophyDelta = delta.TrophyDelta;
            _targetGoldDelta = delta.GoldDelta;
            _targetShardDelta = delta.ElixirShardsDelta;
            _targetXpDelta = delta.XpDelta;
            _animClock = 0f;

            if (_victoryGroup != null) _victoryGroup.SetActive(_isVictoryMode);
            if (_defeatGroup != null) _defeatGroup.SetActive(!_isVictoryMode);

            int clampedMine = Mathf.Clamp(playerCrowns, 0, 3);
            int clampedFoe = Mathf.Clamp(enemyCrowns, 0, 3);

            if (_isVictoryMode)
            {
                if (_victoryBannerLabel != null)
                {
                    _victoryBannerLabel.text = isDraw ? "DRAW" : "VICTORY!";
                }

                if (_victoryPedestalCrowns != null)
                {
                    int earnedShown = isDraw ? clampedMine : Mathf.Max(1, clampedMine);
                    for (int i = 0; i < _victoryPedestalCrowns.Length; i++)
                    {
                        if (_victoryPedestalCrowns[i] == null) continue;
                        bool lit = i < earnedShown;
                        _victoryPedestalCrowns[i].color = lit
                            ? Color.white
                            : new Color(0.55f, 0.52f, 0.58f, 0.42f);
                    }
                }

                if (_victoryCrownsText != null)
                {
                    _victoryCrownsText.text = clampedMine == 1 ? "1 CROWN" : $"{clampedMine} CROWNS";
                }

                if (_victoryScoreText != null)
                {
                    _victoryScoreText.text = $"{clampedMine} - {clampedFoe}";
                }
            }
            else
            {
                if (_defeatBannerLabel != null) _defeatBannerLabel.text = "DEFEAT";
                if (_defeatLeftCrown != null)
                {
                    _defeatLeftCrown.color = clampedMine > 0 ? Color.white : new Color(0.65f, 0.68f, 0.78f, 0.45f);
                }

                if (_defeatRightCrowns != null)
                {
                    int foeShown = Mathf.Max(1, clampedFoe);
                    for (int i = 0; i < _defeatRightCrowns.Length; i++)
                    {
                        if (_defeatRightCrowns[i] == null) continue;
                        bool lit = i < foeShown;
                        _defeatRightCrowns[i].gameObject.SetActive(true);
                        _defeatRightCrowns[i].color = lit ? Color.white : new Color(0.65f, 0.68f, 0.78f, 0.35f);
                    }
                }

                if (_defeatScoreText != null) _defeatScoreText.text = $"{clampedMine} - {clampedFoe}";
                if (_defeatCrownsEarnedText != null)
                {
                    _defeatCrownsEarnedText.text = clampedMine == 1 ? "1 Crown Earned" : $"{clampedMine} Crowns Earned";
                }
                if (_defeatSubheaderText != null) _defeatSubheaderText.text = "BETTER LUCK NEXT TIME!";
                if (_defeatTipText != null)
                {
                    int idx = Mathf.Abs(clampedMine + clampedFoe + ARRoyalePlayerProgress.Trophies) % TacticalTips.Length;
                    _defeatTipText.text = idx == 0 ? TacticalTips[0] : TacticalTips[0];
                }
            }

            if (animateRollup)
            {
                _rollupTimer = 0f;
                _rollingNumbers = true;
                ApplyRolledProgress(0f);
            }
            else
            {
                _rollingNumbers = false;
                ApplyRolledProgress(1f);
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _animClock += dt;

            if (_isVictoryMode)
            {
                if (_sunbeamTransform != null)
                {
                    _sunbeamTransform.Rotate(0f, 0f, -10f * dt);
                }
                if (_victoryChestTransform != null)
                {
                    float s = 1f + Mathf.Sin(_animClock * 3.4f) * 0.045f;
                    _victoryChestTransform.localScale = new Vector3(s, s, 1f);
                }
                if (_victoryConfetti != null && _confettiRestPos != null)
                {
                    for (int i = 0; i < _victoryConfetti.Length; i++)
                    {
                        RectTransform rt = _victoryConfetti[i];
                        if (rt == null || i >= _confettiRestPos.Length) continue;
                        Vector2 p = _confettiRestPos[i];
                        float spd = _confettiSpeeds[i];
                        float dy = Mathf.Sin(_animClock * spd + i) * 18f;
                        float dx = Mathf.Cos(_animClock * (spd * 0.8f) + i * 1.3f) * 12f;
                        rt.anchoredPosition = new Vector2(p.x + dx, p.y + dy);
                        rt.Rotate(0f, 0f, (i % 2 == 0 ? 32f : -28f) * dt);
                    }
                }
            }
            else if (_defeatDust != null && _dustRestPos != null)
            {
                for (int i = 0; i < _defeatDust.Length; i++)
                {
                    RectTransform rt = _defeatDust[i];
                    if (rt == null || i >= _dustRestPos.Length) continue;
                    Vector2 p = _dustRestPos[i];
                    float dy = Mathf.Sin(_animClock * 1.4f + i * 0.9f) * 14f;
                    rt.anchoredPosition = new Vector2(p.x, p.y + dy);
                }
            }

            if (_rollingNumbers)
            {
                _rollupTimer += dt;
                float t = Mathf.Clamp01(_rollupTimer / 0.65f);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                ApplyRolledProgress(eased);
                if (t >= 1f)
                {
                    _rollingNumbers = false;
                }
            }
        }

        void ApplyRolledProgress(float t)
        {
            int curTrophy = Mathf.RoundToInt(_targetTrophyDelta * t);
            int curGold = Mathf.RoundToInt(_targetGoldDelta * t);
            int curShards = Mathf.RoundToInt(_targetShardDelta * t);
            int curXp = Mathf.RoundToInt(_targetXpDelta * t);

            if (_isVictoryMode)
            {
                if (_victoryTrophyValue != null) _victoryTrophyValue.text = curTrophy >= 0 ? $"+{curTrophy}" : curTrophy.ToString();
                if (_victoryGoldValue != null) _victoryGoldValue.text = $"+{curGold}";
                if (_victoryShardValue != null) _victoryShardValue.text = $"+{curShards}";
            }
            else
            {
                if (_defeatTrophyValue != null) _defeatTrophyValue.text = curTrophy >= 0 ? $"+{curTrophy}" : curTrophy.ToString();
                if (_defeatGoldValue != null) _defeatGoldValue.text = $"+{curGold}";
                if (_defeatXpValue != null) _defeatXpValue.text = $"+{curXp}";
            }
        }

        void CacheParticleRestPoses()
        {
            if (_victoryConfetti != null && (_confettiRestPos == null || _confettiRestPos.Length != _victoryConfetti.Length))
            {
                _confettiRestPos = new Vector2[_victoryConfetti.Length];
                _confettiSpeeds = new float[_victoryConfetti.Length];
                for (int i = 0; i < _victoryConfetti.Length; i++)
                {
                    if (_victoryConfetti[i] != null)
                    {
                        _confettiRestPos[i] = _victoryConfetti[i].anchoredPosition;
                    }
                    _confettiSpeeds[i] = 1.6f + (i % 5) * 0.35f;
                }
            }

            if (_defeatDust != null && (_dustRestPos == null || _dustRestPos.Length != _defeatDust.Length))
            {
                _dustRestPos = new Vector2[_defeatDust.Length];
                for (int i = 0; i < _defeatDust.Length; i++)
                {
                    if (_defeatDust[i] != null)
                    {
                        _dustRestPos[i] = _defeatDust[i].anchoredPosition;
                    }
                }
            }
        }

        void WireButtons(bool bind)
        {
            if (_victoryClaimButton != null)
            {
                _victoryClaimButton.onClick.RemoveListener(HandleClaimOrContinue);
                if (bind) _victoryClaimButton.onClick.AddListener(HandleClaimOrContinue);
            }
            if (_defeatContinueButton != null)
            {
                _defeatContinueButton.onClick.RemoveListener(HandleClaimOrContinue);
                if (bind) _defeatContinueButton.onClick.AddListener(HandleClaimOrContinue);
            }
            if (_defeatTryAgainButton != null)
            {
                _defeatTryAgainButton.onClick.RemoveListener(HandleTryAgain);
                if (bind) _defeatTryAgainButton.onClick.AddListener(HandleTryAgain);
            }
            if (_victoryShareButton != null)
            {
                _victoryShareButton.onClick.RemoveListener(HandleShare);
                if (bind) _victoryShareButton.onClick.AddListener(HandleShare);
            }
        }

        void HandleClaimOrContinue() => ClaimOrContinueClicked?.Invoke();
        void HandleTryAgain() => TryAgainClicked?.Invoke();
        void HandleShare() => ShareClicked?.Invoke();
    }
}

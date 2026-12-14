using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.UI
{
    /// <summary>
    /// Shared Chibi Toybox Kingdom live battle dock (Tower HP, 10-pip Elixir bar, 4 playable cards, NEXT preview).
    /// Supports dynamic horizontal mirroring for the Left-Handed Battle Dock preference without GC allocations.
    /// </summary>
    public sealed class BattleDock : MonoBehaviour
    {
        [Header("Layout Containers (Mirrored on Left-Handed)")]
        [SerializeField] RectTransform _statsSectionRect;
        [SerializeField] RectTransform _handDockRect;
        [SerializeField] RectTransform _cardsRowRect;
        [SerializeField] RectTransform _nextCardRect;

        [Header("Player Tower Readout")]
        [SerializeField] Image _ownBaseFill;
        [SerializeField] TMP_Text _ownBaseHpLabel;
        [SerializeField] Image _ownLeftTowerFill;
        [SerializeField] TMP_Text _ownLeftTowerLabel;
        [SerializeField] Image _ownRightTowerFill;
        [SerializeField] TMP_Text _ownRightTowerLabel;

        [Header("Elixir Bar")]
        [SerializeField] Image[] _energySegments = new Image[10];
        [SerializeField] TMP_Text _energyNumberLabel;
        [SerializeField] TMP_Text _elixirReadoutLabel;

        [Header("Hand Slots & Next Preview")]
        [SerializeField] CardSlotView[] _cardSlots = new CardSlotView[4];
        [SerializeField] Image _nextCardBg;
        [SerializeField] Image _nextCardIcon;
        [SerializeField] TMP_Text _nextCardLabel;
        [SerializeField] TMP_Text _nextCostLabel;

        [Header("Mode Options")]
        [SerializeField] bool _showFractionReadout;
        [SerializeField] bool _leftHanded;

        int _lastFractionInt = -1;

        public RectTransform StatsSectionRect => _statsSectionRect;
        public RectTransform HandDockRect => _handDockRect;
        public Image OwnBaseFill => _ownBaseFill;
        public TMP_Text OwnBaseHpLabel => _ownBaseHpLabel;
        public Image OwnLeftTowerFill => _ownLeftTowerFill;
        public TMP_Text OwnLeftTowerLabel => _ownLeftTowerLabel;
        public Image OwnRightTowerFill => _ownRightTowerFill;
        public TMP_Text OwnRightTowerLabel => _ownRightTowerLabel;
        public Image[] EnergySegments => _energySegments;
        public TMP_Text EnergyNumberLabel => _energyNumberLabel;
        public TMP_Text ElixirReadoutLabel => _elixirReadoutLabel;
        public CardSlotView[] CardSlots => _cardSlots;
        public Image NextCardBg => _nextCardBg;
        public Image NextCardIcon => _nextCardIcon;
        public TMP_Text NextCardLabel => _nextCardLabel;
        public TMP_Text NextCostLabel => _nextCostLabel;
        public bool IsLeftHanded => _leftHanded;

        /// <summary>Binds child references created by ARRoyaleComponentLibraryBuilder or HUD builders.</summary>
        public void BindReferences(
            RectTransform statsSectionRect,
            RectTransform handDockRect,
            RectTransform cardsRowRect,
            RectTransform nextCardRect,
            Image ownBaseFill,
            TMP_Text ownBaseHpLabel,
            Image ownLeftTowerFill,
            TMP_Text ownLeftTowerLabel,
            Image ownRightTowerFill,
            TMP_Text ownRightTowerLabel,
            Image[] energySegments,
            TMP_Text energyNumberLabel,
            TMP_Text elixirReadoutLabel,
            CardSlotView[] cardSlots,
            Image nextCardBg,
            Image nextCardIcon,
            TMP_Text nextCardLabel,
            TMP_Text nextCostLabel)
        {
            _statsSectionRect = statsSectionRect;
            _handDockRect = handDockRect;
            _cardsRowRect = cardsRowRect;
            _nextCardRect = nextCardRect;
            _ownBaseFill = ownBaseFill;
            _ownBaseHpLabel = ownBaseHpLabel;
            _ownLeftTowerFill = ownLeftTowerFill;
            _ownLeftTowerLabel = ownLeftTowerLabel;
            _ownRightTowerFill = ownRightTowerFill;
            _ownRightTowerLabel = ownRightTowerLabel;
            _energySegments = energySegments;
            _energyNumberLabel = energyNumberLabel;
            _elixirReadoutLabel = elixirReadoutLabel;
            _cardSlots = cardSlots;
            _nextCardBg = nextCardBg;
            _nextCardIcon = nextCardIcon;
            _nextCardLabel = nextCardLabel;
            _nextCostLabel = nextCostLabel;
        }

        /// <summary>Shows or hides the "X / 10" fraction readout next to the 10-pip Elixir bar (used on AR Tabletop HUD).</summary>
        public void ConfigureFractionReadout(bool showFraction)
        {
            _showFractionReadout = showFraction;
            if (_elixirReadoutLabel != null)
            {
                Transform pill = _elixirReadoutLabel.transform.parent;
                if (pill != null && pill.name == "ElixirReadoutPill")
                {
                    pill.gameObject.SetActive(showFraction);
                }
                _elixirReadoutLabel.gameObject.SetActive(showFraction);
            }

            if (_statsSectionRect != null)
            {
                Transform track = _statsSectionRect.Find("EnergyBarBg");
                if (track != null)
                {
                    var trackRt = track.GetComponent<RectTransform>();
                    if (trackRt != null)
                    {
                        trackRt.offsetMax = new Vector2(showFraction ? -64f : -6f, 44f);
                    }
                }
            }
        }

        /// <summary>
        /// Docks the compact BattleDock cleanly to bottom-right (Right-Handed) or bottom-left (Left-Handed)
        /// and mirrors internal Stats/Elixir vs Playable Cards + NEXT slot without mutating CardSlot local rest positions.
        /// </summary>
        public void SetLeftHanded(bool leftHanded)
        {
            _leftHanded = leftHanded;

            RectTransform dockRt = transform as RectTransform;
            if (dockRt != null)
            {
                dockRt.anchorMin = leftHanded ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
                dockRt.anchorMax = leftHanded ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
                dockRt.pivot = leftHanded ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
                dockRt.anchoredPosition = leftHanded ? new Vector2(18f, 10f) : new Vector2(-18f, 10f);
            }

            if (_statsSectionRect != null)
            {
                _statsSectionRect.anchorMin = leftHanded ? new Vector2(0.65f, 0f) : new Vector2(0f, 0f);
                _statsSectionRect.anchorMax = leftHanded ? new Vector2(1f, 1f) : new Vector2(0.35f, 1f);
                _statsSectionRect.offsetMin = leftHanded ? new Vector2(6f, 10f) : new Vector2(14f, 10f);
                _statsSectionRect.offsetMax = leftHanded ? new Vector2(-14f, -10f) : new Vector2(-6f, -10f);
            }

            if (_handDockRect != null)
            {
                _handDockRect.anchorMin = leftHanded ? new Vector2(0f, 0f) : new Vector2(0.35f, 0f);
                _handDockRect.anchorMax = leftHanded ? new Vector2(0.65f, 1f) : new Vector2(1f, 1f);
                _handDockRect.offsetMin = leftHanded ? new Vector2(12f, 6f) : new Vector2(6f, 6f);
                _handDockRect.offsetMax = leftHanded ? new Vector2(-6f, -6f) : new Vector2(-12f, -6f);
            }

            if (_cardsRowRect != null)
            {
                _cardsRowRect.anchorMin = leftHanded ? new Vector2(0.16f, 0f) : new Vector2(0f, 0f);
                _cardsRowRect.anchorMax = leftHanded ? new Vector2(1f, 1f) : new Vector2(0.84f, 1f);
                _cardsRowRect.offsetMin = new Vector2(4f, 4f);
                _cardsRowRect.offsetMax = new Vector2(-4f, -4f);
            }

            if (_nextCardRect != null)
            {
                _nextCardRect.anchorMin = leftHanded ? new Vector2(0.01f, 0.08f) : new Vector2(0.855f, 0.08f);
                _nextCardRect.anchorMax = leftHanded ? new Vector2(0.145f, 0.88f) : new Vector2(0.99f, 0.88f);
                _nextCardRect.offsetMin = Vector2.zero;
                _nextCardRect.offsetMax = Vector2.zero;
            }
        }

        /// <summary>Updates the optional "X / 10" readout cleanly only on integer Elixir change (zero GC allocations).</summary>
        public void SetElixirInt(int wholeElixir)
        {
            if (!_showFractionReadout || _elixirReadoutLabel == null)
            {
                return;
            }

            int clamped = Mathf.Clamp(wholeElixir, 0, 10);
            if (clamped != _lastFractionInt)
            {
                _lastFractionInt = clamped;
                _elixirReadoutLabel.SetText("{0} / 10", clamped);
            }
        }
    }
}

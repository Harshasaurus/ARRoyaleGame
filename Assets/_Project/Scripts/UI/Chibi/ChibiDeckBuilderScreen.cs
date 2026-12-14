using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.UI
{
    /// <summary>Decoupled Phase 4 Chibi Deck Builder screen with 8-card active grid, 4-card reserve collection, and live Card Inspector.</summary>
    [DisallowMultipleComponent]
    public sealed class ChibiDeckBuilderScreen : MonoBehaviour
    {
        [Header("Top Navigation")]
        [SerializeField] Button _testDeckButton;
        [SerializeField] Button _backToBattleButton;
        [SerializeField] BottomNavDock _bottomDock;

        [Header("Active Battle Deck (8/8)")]
        [SerializeField] TMP_Text _activeHeaderLabel;
        [SerializeField] TMP_Text _avgElixirLabel;
        [SerializeField] TroopCardWidget[] _activeSlots = new TroopCardWidget[8];

        [Header("Reserve Collection (4)")]
        [SerializeField] TMP_Text _reserveHeaderLabel;
        [SerializeField] TroopCardWidget[] _reserveSlots = new TroopCardWidget[4];

        [Header("Card Inspector")]
        [SerializeField] Image _inspectorPortrait;
        [SerializeField] TMP_Text _inspectorNameLabel;
        [SerializeField] Image _inspectorRoleBadgeBg;
        [SerializeField] TMP_Text _inspectorRoleLabel;
        [SerializeField] TMP_Text _inspectorElixirLabel;
        [SerializeField] TMP_Text _inspectorDescriptionLabel;
        [SerializeField] Image _stat1Icon;
        [SerializeField] TMP_Text _stat1TitleLabel;
        [SerializeField] TMP_Text _stat1ValueLabel;
        [SerializeField] Image _stat2Icon;
        [SerializeField] TMP_Text _stat2TitleLabel;
        [SerializeField] TMP_Text _stat2ValueLabel;
        [SerializeField] Image _stat3Icon;
        [SerializeField] TMP_Text _stat3TitleLabel;
        [SerializeField] TMP_Text _stat3ValueLabel;

        [Header("Theme & Art")]
        [SerializeField] ARRoyaleThemeConfig _theme;
        [SerializeField] Sprite[] _cardArtSprites = new Sprite[12];

        readonly byte[] _activeIds = { 0, 1, 2, 3, 4, 5, 6, 8 };
        readonly byte[] _reserveIds = { 7, 9, 10, 11 };

        int _selectedActiveSlot;
        int _selectedReserveSlot = -1;
        byte _inspectedCardId;
        bool _wired;

        public event Action<uint> DeckMaskChanged;
        public event Action TestDeckRequested;
        public event Action BackToBattleRequested;
        public event Action<int> DockTabRequested;

        public byte InspectedCardId => _inspectedCardId;
        public uint CurrentDeckMask => EncodeMask(_activeIds);

        /// <summary>Binds serialized UI widgets from ARRoyaleMetaScreensBuilder.</summary>
        public void BindReferences(
            Button testDeckButton,
            Button backToBattleButton,
            BottomNavDock bottomDock,
            TMP_Text activeHeaderLabel,
            TMP_Text avgElixirLabel,
            TroopCardWidget[] activeSlots,
            TMP_Text reserveHeaderLabel,
            TroopCardWidget[] reserveSlots,
            Image inspectorPortrait,
            TMP_Text inspectorNameLabel,
            Image inspectorRoleBadgeBg,
            TMP_Text inspectorRoleLabel,
            TMP_Text inspectorElixirLabel,
            TMP_Text inspectorDescriptionLabel,
            Image stat1Icon,
            TMP_Text stat1TitleLabel,
            TMP_Text stat1ValueLabel,
            Image stat2Icon,
            TMP_Text stat2TitleLabel,
            TMP_Text stat2ValueLabel,
            Image stat3Icon,
            TMP_Text stat3TitleLabel,
            TMP_Text stat3ValueLabel,
            ARRoyaleThemeConfig theme,
            Sprite[] cardArtSprites)
        {
            _testDeckButton = testDeckButton;
            _backToBattleButton = backToBattleButton;
            _bottomDock = bottomDock;
            _activeHeaderLabel = activeHeaderLabel;
            _avgElixirLabel = avgElixirLabel;
            _activeSlots = activeSlots;
            _reserveHeaderLabel = reserveHeaderLabel;
            _reserveSlots = reserveSlots;
            _inspectorPortrait = inspectorPortrait;
            _inspectorNameLabel = inspectorNameLabel;
            _inspectorRoleBadgeBg = inspectorRoleBadgeBg;
            _inspectorRoleLabel = inspectorRoleLabel;
            _inspectorElixirLabel = inspectorElixirLabel;
            _inspectorDescriptionLabel = inspectorDescriptionLabel;
            _stat1Icon = stat1Icon;
            _stat1TitleLabel = stat1TitleLabel;
            _stat1ValueLabel = stat1ValueLabel;
            _stat2Icon = stat2Icon;
            _stat2TitleLabel = stat2TitleLabel;
            _stat2ValueLabel = stat2ValueLabel;
            _stat3Icon = stat3Icon;
            _stat3TitleLabel = stat3TitleLabel;
            _stat3ValueLabel = stat3ValueLabel;
            _theme = theme;
            _cardArtSprites = cardArtSprites;
        }

        void OnEnable()
        {
            WireEvents(true);
            if (_bottomDock != null)
            {
                _bottomDock.SetActiveTab(1, notify: false);
            }
            RefreshView();
        }

        void OnDisable()
        {
            WireEvents(false);
        }

        void WireEvents(bool add)
        {
            if (add && _wired)
            {
                return;
            }
            if (!add && !_wired)
            {
                return;
            }
            _wired = add;

            if (_testDeckButton != null)
            {
                if (add) _testDeckButton.onClick.AddListener(HandleTestDeckClicked);
                else _testDeckButton.onClick.RemoveListener(HandleTestDeckClicked);
            }

            if (_backToBattleButton != null)
            {
                if (add) _backToBattleButton.onClick.AddListener(HandleBackClicked);
                else _backToBattleButton.onClick.RemoveListener(HandleBackClicked);
            }

            if (_bottomDock != null)
            {
                if (add) _bottomDock.TabSelected += HandleDockTabSelected;
                else _bottomDock.TabSelected -= HandleDockTabSelected;
            }

            if (_activeSlots != null)
            {
                for (int i = 0; i < _activeSlots.Length; i++)
                {
                    TroopCardWidget w = _activeSlots[i];
                    if (w == null || w.Button == null) continue;
                    int slotIdx = i;
                    if (add) w.Button.onClick.AddListener(() => HandleActiveSlotClicked(slotIdx));
                    else w.Button.onClick.RemoveAllListeners();
                }
            }

            if (_reserveSlots != null)
            {
                for (int i = 0; i < _reserveSlots.Length; i++)
                {
                    TroopCardWidget w = _reserveSlots[i];
                    if (w == null || w.Button == null) continue;
                    int resIdx = i;
                    if (add) w.Button.onClick.AddListener(() => HandleReserveSlotClicked(resIdx));
                    else w.Button.onClick.RemoveAllListeners();
                }
            }
        }

        /// <summary>Populates screen from a packed 8x4-bit deck mask and inspects the first selected card.</summary>
        public void ApplyDeckMask(uint deckMask)
        {
            DecodeMask(deckMask, _activeIds, _reserveIds);
            _selectedActiveSlot = Mathf.Clamp(_selectedActiveSlot, 0, 7);
            _selectedReserveSlot = -1;
            _inspectedCardId = _activeIds[_selectedActiveSlot];
            RefreshView();
        }

        /// <summary>Populates mockup-accurate preview state in Editor screenshots (Footman..Fireball active; Warlord, Frost, Rage, Lancer reserve).</summary>
        public void PopulateEditorPreview()
        {
            uint mockupMask = EncodeMask(new byte[] { 0, 1, 2, 3, 4, 5, 6, 8 });
            ApplyDeckMask(mockupMask);
            SelectCardById(0);
        }

        /// <summary>Highlights a card by ID across Active or Reserve grids and updates the Inspector panel.</summary>
        public void SelectCardById(byte cardId)
        {
            _inspectedCardId = cardId;
            _selectedActiveSlot = Array.IndexOf(_activeIds, cardId);
            _selectedReserveSlot = _selectedActiveSlot >= 0 ? -1 : Array.IndexOf(_reserveIds, cardId);
            RefreshView();
        }

        void HandleActiveSlotClicked(int slotIdx)
        {
            if (slotIdx < 0 || slotIdx >= _activeIds.Length) return;

            if (_selectedReserveSlot >= 0 && _selectedReserveSlot < _reserveIds.Length)
            {
                SwapActiveWithReserve(slotIdx, _selectedReserveSlot);
                return;
            }

            _selectedActiveSlot = slotIdx;
            _selectedReserveSlot = -1;
            _inspectedCardId = _activeIds[slotIdx];
            RefreshView();
        }

        void HandleReserveSlotClicked(int reserveIdx)
        {
            if (reserveIdx < 0 || reserveIdx >= _reserveIds.Length) return;

            if (_selectedActiveSlot >= 0 && _selectedActiveSlot < _activeIds.Length)
            {
                SwapActiveWithReserve(_selectedActiveSlot, reserveIdx);
                return;
            }

            _selectedReserveSlot = reserveIdx;
            _selectedActiveSlot = -1;
            _inspectedCardId = _reserveIds[reserveIdx];
            RefreshView();
        }

        void SwapActiveWithReserve(int activeIdx, int reserveIdx)
        {
            byte incoming = _reserveIds[reserveIdx];
            byte outgoing = _activeIds[activeIdx];
            _activeIds[activeIdx] = incoming;
            _reserveIds[reserveIdx] = outgoing;
            _selectedActiveSlot = activeIdx;
            _selectedReserveSlot = -1;
            _inspectedCardId = incoming;
            RefreshView();
            DeckMaskChanged?.Invoke(EncodeMask(_activeIds));
        }

        void HandleTestDeckClicked() => TestDeckRequested?.Invoke();
        void HandleBackClicked() => BackToBattleRequested?.Invoke();
        void HandleDockTabSelected(int tabIndex) => DockTabRequested?.Invoke(tabIndex);

        public void RefreshView()
        {
            int sumCost = 0;
            for (int i = 0; i < 8; i++)
            {
                byte cid = _activeIds[i];
                ChibiCardInfo info = ChibiCardCatalog.Get(cid);
                sumCost += info.Cost;

                if (_activeSlots != null && i < _activeSlots.Length && _activeSlots[i] != null)
                {
                    Sprite art = GetArt(cid);
                    bool selected = (_selectedActiveSlot == i) || (_inspectedCardId == cid);
                    _activeSlots[i].SetCardData(cid, info.Name, info.Cost, art, inDeck: true, selected: selected, affordable: true);
                }
            }

            for (int r = 0; r < 4; r++)
            {
                byte cid = _reserveIds[r];
                ChibiCardInfo info = ChibiCardCatalog.Get(cid);

                if (_reserveSlots != null && r < _reserveSlots.Length && _reserveSlots[r] != null)
                {
                    Sprite art = GetArt(cid);
                    bool selected = (_selectedReserveSlot == r) || (_inspectedCardId == cid);
                    _reserveSlots[r].SetCardData(cid, info.Name, info.Cost, art, inDeck: false, selected: selected, affordable: true);
                }
            }

            if (_activeHeaderLabel != null)
            {
                _activeHeaderLabel.text = "ACTIVE BATTLE DECK (8/8)";
            }

            if (_reserveHeaderLabel != null)
            {
                _reserveHeaderLabel.text = "RESERVE COLLECTION (4)";
            }

            if (_avgElixirLabel != null)
            {
                _avgElixirLabel.text = $"{sumCost / 8f:0.00} Avg Elixir";
            }

            RefreshInspector();
        }

        void RefreshInspector()
        {
            ChibiCardInfo info = ChibiCardCatalog.Get(_inspectedCardId);
            if (_inspectorPortrait != null)
            {
                _inspectorPortrait.sprite = GetArt(info.Id);
            }
            if (_inspectorNameLabel != null)
            {
                _inspectorNameLabel.text = info.Name;
            }
            if (_inspectorRoleBadgeBg != null)
            {
                _inspectorRoleBadgeBg.color = info.RoleColor;
            }
            if (_inspectorRoleLabel != null)
            {
                _inspectorRoleLabel.text = info.RoleBadge;
            }
            if (_inspectorElixirLabel != null)
            {
                _inspectorElixirLabel.text = $"{info.Cost} Elixir";
            }
            if (_inspectorDescriptionLabel != null)
            {
                _inspectorDescriptionLabel.text = info.Description;
            }

            if (_stat1TitleLabel != null) _stat1TitleLabel.text = info.Stat1Label;
            if (_stat1ValueLabel != null) _stat1ValueLabel.text = info.Stat1Value;
            if (_stat2TitleLabel != null) _stat2TitleLabel.text = info.Stat2Label;
            if (_stat2ValueLabel != null) _stat2ValueLabel.text = info.Stat2Value;
            if (_stat3TitleLabel != null) _stat3TitleLabel.text = info.Stat3Label;
            if (_stat3ValueLabel != null) _stat3ValueLabel.text = info.Stat3Value;

            if (_theme != null)
            {
                if (_stat1Icon != null) _stat1Icon.sprite = info.IsSpell ? _theme.IconElixir : _theme.IconHp;
                if (_stat2Icon != null) _stat2Icon.sprite = _theme.IconDamage;
                if (_stat3Icon != null) _stat3Icon.sprite = _theme.IconSpeed;
            }
        }

        Sprite GetArt(int cid)
        {
            if (_cardArtSprites != null && cid >= 0 && cid < _cardArtSprites.Length)
            {
                return _cardArtSprites[cid];
            }
            return null;
        }

        public static void DecodeMask(uint deckMask, byte[] active8, byte[] reserve4)
        {
            bool[] used = new bool[12];
            int count = 0;
            for (int slot = 0; slot < 8; slot++)
            {
                byte cid = (byte)((deckMask >> (slot * 4)) & 0xFu);
                if (cid >= 12 || used[cid])
                {
                    cid = 255;
                }
                else
                {
                    used[cid] = true;
                }
                active8[slot] = cid;
            }

            for (int slot = 0; slot < 8; slot++)
            {
                if (active8[slot] != 255) continue;
                for (byte c = 0; c < 12; c++)
                {
                    if (!used[c])
                    {
                        used[c] = true;
                        active8[slot] = c;
                        break;
                    }
                }
                count++;
            }

            int r = 0;
            for (byte c = 0; c < 12 && r < 4; c++)
            {
                if (!used[c])
                {
                    reserve4[r++] = c;
                }
            }
        }

        public static uint EncodeMask(byte[] active8)
        {
            uint mask = 0u;
            for (int i = 0; i < 8 && i < active8.Length; i++)
            {
                mask |= ((uint)(active8[i] & 0xFu)) << (i * 4);
            }
            return mask;
        }
    }
}

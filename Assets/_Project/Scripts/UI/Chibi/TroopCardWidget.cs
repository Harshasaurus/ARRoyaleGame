using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.UI
{
    /// <summary>Chibi Toybox troop/spell card widget with top-left purple elixir badge, optional green check, and golden selection lift.</summary>
    [DisallowMultipleComponent]
    public sealed class TroopCardWidget : MonoBehaviour
    {
        [SerializeField] Button _button;
        [SerializeField] RectTransform _visualRoot;
        [SerializeField] Image _frameBackground;
        [SerializeField] Image _selectedGlow;
        [SerializeField] Image _portraitImage;
        [SerializeField] TMP_Text _costLabel;
        [SerializeField] TMP_Text _nameLabel;
        [SerializeField] GameObject _checkBadge;
        [SerializeField] GameObject _dimOverlay;
        [SerializeField] ARRoyaleThemeConfig _theme;
        [SerializeField] float _selectionLiftPx = 0f;
        [SerializeField] float _selectionScale = 1.0f;

        int _cardId;
        bool _isSelected;
        public int CardId => _cardId;
        public Button Button => _button;
        public event Action<int> CardClicked;

        /// <summary>Binds serialized child references from Editor prefab builder.</summary>
        public void BindReferences(
            Button button,
            RectTransform visualRoot,
            Image frameBackground,
            Image selectedGlow,
            Image portraitImage,
            TMP_Text costLabel,
            TMP_Text nameLabel,
            GameObject checkBadge,
            GameObject dimOverlay,
            ARRoyaleThemeConfig theme)
        {
            _button = button;
            _visualRoot = visualRoot;
            _frameBackground = frameBackground;
            _selectedGlow = selectedGlow;
            _portraitImage = portraitImage;
            _costLabel = costLabel;
            _nameLabel = nameLabel;
            _checkBadge = checkBadge;
            _dimOverlay = dimOverlay;
            _theme = theme;
        }

        void OnEnable()
        {
            if (_button != null)
            {
                _button.onClick.AddListener(HandleClicked);
            }
        }

        void OnDisable()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(HandleClicked);
            }
        }

        /// <summary>Populates card art, elixir cost, name, and active/selected/affordable visual states.</summary>
        public void SetCardData(int cardId, string cardName, int elixirCost, Sprite art, bool inDeck = false, bool selected = false, bool affordable = true)
        {
            _cardId = cardId;
            if (_portraitImage != null)
            {
                _portraitImage.sprite = art;
            }
            if (_costLabel != null)
            {
                _costLabel.text = elixirCost.ToString();
            }
            if (_nameLabel != null)
            {
                _nameLabel.text = cardName ?? string.Empty;
            }
            if (_checkBadge != null)
            {
                _checkBadge.SetActive(inDeck);
            }
            if (_dimOverlay != null)
            {
                _dimOverlay.SetActive(!affordable);
            }

            SetSelected(selected);
        }

        /// <summary>Toggles golden selected highlight + smooth vertical lift.</summary>
        public void SetSelected(bool selected)
        {
            _isSelected = selected;
            if (_selectedGlow != null)
            {
                _selectedGlow.gameObject.SetActive(selected);
            }

            if (_frameBackground != null && _theme != null)
            {
                _frameBackground.color = selected ? _theme.GoldCta : Color.white;
            }

            if (_visualRoot != null)
            {
                _visualRoot.anchoredPosition = new Vector2(0f, selected ? _selectionLiftPx : 0f);
                _visualRoot.localScale = selected ? Vector3.one * _selectionScale : Vector3.one;
            }
        }

        void HandleClicked()
        {
            CardClicked?.Invoke(_cardId);
        }
    }
}

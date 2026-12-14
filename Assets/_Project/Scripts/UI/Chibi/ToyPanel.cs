using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.UI
{
    /// <summary>Reusable marshmallow-cream 9-slice panel with optional Red/Blue ribbon banner and glossy red X close button.</summary>
    [DisallowMultipleComponent]
    public sealed class ToyPanel : MonoBehaviour
    {
        [SerializeField] Image _panelBackground;
        [SerializeField] RectTransform _contentRoot;
        [SerializeField] GameObject _ribbonRoot;
        [SerializeField] Image _ribbonBackground;
        [SerializeField] TMP_Text _ribbonLabel;
        [SerializeField] ToyButton _closeButton;
        [SerializeField] ARRoyaleThemeConfig _theme;

        Action _onClose;

        public RectTransform ContentRoot => _contentRoot;
        public ToyButton CloseButton => _closeButton;

        /// <summary>Binds serialized child references from Editor prefab builder.</summary>
        public void BindReferences(
            Image panelBackground,
            RectTransform contentRoot,
            GameObject ribbonRoot,
            Image ribbonBackground,
            TMP_Text ribbonLabel,
            ToyButton closeButton,
            ARRoyaleThemeConfig theme)
        {
            _panelBackground = panelBackground;
            _contentRoot = contentRoot;
            _ribbonRoot = ribbonRoot;
            _ribbonBackground = ribbonBackground;
            _ribbonLabel = ribbonLabel;
            _closeButton = closeButton;
            _theme = theme;
        }

        void OnEnable()
        {
            if (_closeButton != null && _closeButton.Button != null)
            {
                _closeButton.Button.onClick.AddListener(HandleCloseClicked);
            }
        }

        void OnDisable()
        {
            if (_closeButton != null && _closeButton.Button != null)
            {
                _closeButton.Button.onClick.RemoveListener(HandleCloseClicked);
            }
        }

        /// <summary>Configures overlapping top ribbon header visibility, color (Red or Blue), and title text.</summary>
        public void ConfigureRibbon(bool visible, bool isBlue, string title)
        {
            if (_ribbonRoot != null)
            {
                _ribbonRoot.SetActive(visible);
            }

            if (!visible)
            {
                return;
            }

            if (_ribbonBackground != null && _theme != null)
            {
                _ribbonBackground.sprite = isBlue ? _theme.RibbonBlue : _theme.RibbonRed;
                _ribbonBackground.type = Image.Type.Sliced;
                _ribbonBackground.pixelsPerUnitMultiplier = 1.6f;
                _ribbonBackground.color = Color.white;
            }

            if (_ribbonLabel != null)
            {
                _ribbonLabel.text = title ?? string.Empty;
                if (_theme != null && _theme.DisplayOutlinedMaterial != null && _ribbonLabel.font == _theme.DisplayFont)
                {
                    _ribbonLabel.fontSharedMaterial = _theme.DisplayOutlinedMaterial;
                }
            }
        }

        /// <summary>Shows or hides the overlapping top-right glossy red X close button and assigns its callback.</summary>
        public void ConfigureCloseButton(bool visible, Action onClose = null)
        {
            _onClose = onClose;
            if (_closeButton != null)
            {
                _closeButton.gameObject.SetActive(visible);
            }
        }

        void HandleCloseClicked()
        {
            _onClose?.Invoke();
        }
    }
}

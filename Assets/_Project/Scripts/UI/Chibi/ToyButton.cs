using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.UI
{
    public enum ToyButtonVariant : byte
    {
        Blue = 0,
        Green = 1,
        Gold = 2,
        Cream = 3,
        RedIcon = 4,
        Red = 5,
    }

    /// <summary>Reusable tactile Chibi Toybox button (Blue/Green/Gold/Cream/RedIcon) with icon, TMP label, and squash-stretch juice.</summary>
    [DisallowMultipleComponent]
    public sealed class ToyButton : MonoBehaviour
    {
        [SerializeField] ToyButtonVariant _variant = ToyButtonVariant.Blue;
        [SerializeField] Button _button;
        [SerializeField] Image _background;
        [SerializeField] Image _icon;
        [SerializeField] TMP_Text _label;
        [SerializeField] ToyButtonJuice _juice;
        [SerializeField] ARRoyaleThemeConfig _theme;

        public Button Button => _button;
        public TMP_Text Label => _label;
        public Image Icon => _icon;
        public ToyButtonJuice Juice => _juice;

        /// <summary>Binds serialized widget references from Editor prefab builders.</summary>
        public void BindReferences(Button button, Image background, Image icon, TMP_Text label, ToyButtonJuice juice, ARRoyaleThemeConfig theme)
        {
            _button = button;
            _background = background;
            _icon = icon;
            _label = label;
            _juice = juice;
            _theme = theme;
        }

        /// <summary>Applies visual variant colors and 9-slice sprite from ARRoyaleThemeConfig.</summary>
        public void SetVariant(ToyButtonVariant variant, ARRoyaleThemeConfig themeOverride = null)
        {
            _variant = variant;
            ARRoyaleThemeConfig t = themeOverride != null ? themeOverride : _theme;
            if (t == null)
            {
                return;
            }

            _theme = t;
            if (_background != null)
            {
                _background.sprite = variant switch
                {
                    ToyButtonVariant.Blue => t.BtnBlue,
                    ToyButtonVariant.Green => t.BtnGreen,
                    ToyButtonVariant.Gold => t.BtnGold,
                    ToyButtonVariant.Red => t.BtnRed != null ? t.BtnRed : t.BtnRedCircle,
                    ToyButtonVariant.RedIcon => t.BtnRedCircle,
                    _ => t.BtnCream,
                };
                _background.type = variant == ToyButtonVariant.RedIcon ? Image.Type.Simple : Image.Type.Sliced;
                _background.pixelsPerUnitMultiplier = variant == ToyButtonVariant.RedIcon ? 1f : 1.65f;
                _background.color = Color.white;
            }

            if (_label != null)
            {
                bool isCream = variant == ToyButtonVariant.Cream;
                _label.color = isCream ? t.PlumInk : Color.white;
                if (t.DisplayFont != null && _label.font == null)
                {
                    _label.font = t.DisplayFont;
                }
                if (_label.font == t.DisplayFont && t.DisplayFont != null)
                {
                    if (!isCream && t.DisplayOutlinedMaterial != null)
                    {
                        _label.fontSharedMaterial = t.DisplayOutlinedMaterial;
                    }
                    else if (isCream && t.DisplayCleanPlumMaterial != null)
                    {
                        _label.fontSharedMaterial = t.DisplayCleanPlumMaterial;
                    }
                    else
                    {
                        _label.fontSharedMaterial = t.DisplayFont.material;
                    }
                }
            }
        }

        /// <summary>Updates optional icon sprite and caption text cleanly.</summary>
        public void SetContent(Sprite icon, string text)
        {
            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.gameObject.SetActive(icon != null);
            }

            if (_label != null)
            {
                bool hasText = !string.IsNullOrEmpty(text);
                _label.gameObject.SetActive(hasText);
                if (hasText)
                {
                    _label.text = text;
                }
            }
        }
    }
}

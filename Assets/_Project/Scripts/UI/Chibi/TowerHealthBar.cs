using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.UI
{
    /// <summary>Compact rounded tower health pill bar in Red (Foe) or Blue (Player) with crisp HP readout.</summary>
    [DisallowMultipleComponent]
    public sealed class TowerHealthBar : MonoBehaviour
    {
        [SerializeField] Image _trackImage;
        [SerializeField] Image _fillImage;
        [SerializeField] TMP_Text _hpLabel;
        [SerializeField] ARRoyaleThemeConfig _theme;
        [SerializeField] bool _isPlayerBlue;

        /// <summary>Binds serialized child references from Editor prefab builder.</summary>
        public void BindReferences(Image trackImage, Image fillImage, TMP_Text hpLabel, ARRoyaleThemeConfig theme, bool isPlayerBlue)
        {
            _trackImage = trackImage;
            _fillImage = fillImage;
            _hpLabel = hpLabel;
            _theme = theme;
            _isPlayerBlue = isPlayerBlue;
        }

        /// <summary>Sets Red (Foe) or Blue (Player) team tint cleanly.</summary>
        public void SetTeamBlue(bool isBlue)
        {
            _isPlayerBlue = isBlue;
            if (_fillImage != null && _theme != null)
            {
                _fillImage.color = isBlue ? _theme.ActionBlue : _theme.AlertRed;
            }
        }

        /// <summary>Updates fill fraction and compact HP label without string churn when unchanged.</summary>
        public void SetHealth(float currentHp, float maxHp, string customText = null)
        {
            float ratio = maxHp > 0.001f ? Mathf.Clamp01(currentHp / maxHp) : 0f;
            if (_fillImage != null)
            {
                _fillImage.type = Image.Type.Filled;
                _fillImage.fillMethod = Image.FillMethod.Horizontal;
                _fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
                _fillImage.fillAmount = ratio;
                if (_theme != null)
                {
                    _fillImage.color = _isPlayerBlue ? _theme.ActionBlue : _theme.AlertRed;
                }
            }

            if (_hpLabel != null)
            {
                _hpLabel.text = customText ?? Mathf.CeilToInt(Mathf.Max(0f, currentHp)).ToString();
            }
        }
    }
}

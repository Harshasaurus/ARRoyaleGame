using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.UI
{
    /// <summary>Chibi Toybox slider: recessed rounded track, glossy blue fill bar, and chunky golden circular knob.</summary>
    [DisallowMultipleComponent]
    public sealed class ToySlider : MonoBehaviour
    {
        [SerializeField] Slider _slider;
        [SerializeField] Image _trackBackground;
        [SerializeField] Image _fillBar;
        [SerializeField] Image _knobImage;
        [SerializeField] TMP_Text _valueLabel;
        [SerializeField] ARRoyaleThemeConfig _theme;

        public Slider Slider => _slider;
        public event Action<float> ValueChanged;

        /// <summary>Binds serialized child references from Editor prefab builder.</summary>
        public void BindReferences(Slider slider, Image trackBackground, Image fillBar, Image knobImage, TMP_Text valueLabel, ARRoyaleThemeConfig theme)
        {
            _slider = slider;
            _trackBackground = trackBackground;
            _fillBar = fillBar;
            _knobImage = knobImage;
            _valueLabel = valueLabel;
            _theme = theme;
        }

        void OnEnable()
        {
            if (_slider != null)
            {
                _slider.onValueChanged.AddListener(HandleChanged);
            }
        }

        void OnDisable()
        {
            if (_slider != null)
            {
                _slider.onValueChanged.RemoveListener(HandleChanged);
            }
        }

        /// <summary>Configures slider range and current value cleanly without notifying listeners.</summary>
        public void SetRangeAndValue(float min, float max, float current, string formattedValue = null)
        {
            if (_slider != null)
            {
                _slider.minValue = min;
                _slider.maxValue = max;
                _slider.SetValueWithoutNotify(current);
            }

            if (_valueLabel != null && formattedValue != null)
            {
                _valueLabel.text = formattedValue;
            }
        }

        void HandleChanged(float value)
        {
            ValueChanged?.Invoke(value);
        }
    }
}

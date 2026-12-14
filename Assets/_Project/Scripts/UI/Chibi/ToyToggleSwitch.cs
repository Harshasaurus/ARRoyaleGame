using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.UI
{
    /// <summary>Chunky 3D pill switch: muted beige OFF / glossy green ON with smooth animated cream knob.</summary>
    [DisallowMultipleComponent]
    public sealed class ToyToggleSwitch : MonoBehaviour
    {
        [SerializeField] Toggle _toggle;
        [SerializeField] Image _trackImage;
        [SerializeField] RectTransform _knobRect;
        [SerializeField] TMP_Text _stateLabel;
        [SerializeField] ARRoyaleThemeConfig _theme;
        [SerializeField] float _knobTravelX = 28f;
        [SerializeField] float _animSpeed = 14f;

        float _currentLerp;

        public Toggle Toggle => _toggle;
        public bool IsOn => _toggle != null && _toggle.isOn;

        public event Action<bool> ValueChanged;

        /// <summary>Binds serialized child references from Editor prefab builder.</summary>
        public void BindReferences(Toggle toggle, Image trackImage, RectTransform knobRect, TMP_Text stateLabel, ARRoyaleThemeConfig theme)
        {
            _toggle = toggle;
            _trackImage = trackImage;
            _knobRect = knobRect;
            _stateLabel = stateLabel;
            _theme = theme;
        }

        void OnEnable()
        {
            if (_toggle != null)
            {
                _toggle.onValueChanged.AddListener(HandleToggleChanged);
                _currentLerp = _toggle.isOn ? 1f : 0f;
            }
            ApplyVisualsImmediate();
        }

        void OnDisable()
        {
            if (_toggle != null)
            {
                _toggle.onValueChanged.RemoveListener(HandleToggleChanged);
            }
        }

        /// <summary>Sets switch value programmatically without emitting ValueChanged.</summary>
        public void SetIsOnWithoutNotify(bool value)
        {
            if (_toggle != null)
            {
                _toggle.SetIsOnWithoutNotify(value);
            }
            _currentLerp = value ? 1f : 0f;
            ApplyVisualsImmediate();
        }

        void HandleToggleChanged(bool isOn)
        {
            ApplyLabelAndColors(isOn);
            ValueChanged?.Invoke(isOn);
        }

        void Update()
        {
            float target = IsOn ? 1f : 0f;
            if (Mathf.Approximately(_currentLerp, target))
            {
                return;
            }

            _currentLerp = Mathf.MoveTowards(_currentLerp, target, Time.unscaledDeltaTime * _animSpeed);
            ApplyKnobAndColors(_currentLerp);
        }

        void ApplyVisualsImmediate()
        {
            ApplyLabelAndColors(IsOn);
            ApplyKnobAndColors(_currentLerp);
        }

        void ApplyLabelAndColors(bool isOn)
        {
            if (_stateLabel != null)
            {
                _stateLabel.text = isOn ? "ON" : "OFF";
                _stateLabel.color = isOn ? Color.white : (_theme != null ? _theme.MutedSubtext : new Color(0.45f, 0.39f, 0.35f, 1f));
                RectTransform rt = _stateLabel.rectTransform;
                rt.anchoredPosition = new Vector2(isOn ? -16f : 16f, 0f);
            }
        }

        void ApplyKnobAndColors(float t)
        {
            if (_knobRect != null)
            {
                _knobRect.anchoredPosition = new Vector2(Mathf.Lerp(-_knobTravelX, _knobTravelX, t), 0f);
            }

            if (_trackImage != null && _theme != null)
            {
                _trackImage.color = Color.Lerp(_theme.ToggleBeigeOff, _theme.ReadyGreen, t);
            }
        }
    }
}

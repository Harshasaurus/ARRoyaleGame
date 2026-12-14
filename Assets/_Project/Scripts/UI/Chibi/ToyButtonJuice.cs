using Lanefront.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Lanefront.UI
{
    /// <summary>Tactile toy-plastic button squash-and-stretch (0.94 press over 0.06s, overshoot spring release over 0.14s) + SFX hook.</summary>
    [DisallowMultipleComponent]
    public sealed class ToyButtonJuice : MonoBehaviour,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerEnterHandler,
        IPointerExitHandler,
        ISelectHandler,
        IDeselectHandler
    {
        [SerializeField] float _pressScale = 0.94f;
        [SerializeField] float _pressDuration = 0.06f;
        [SerializeField] float _releaseDuration = 0.14f;
        [SerializeField] float _overshootScale = 1.045f;
        [SerializeField] float _hoverScale = 1.03f;
        [SerializeField] UiSfxType _clickSfx = UiSfxType.SoftClick;
        [SerializeField] UiAudioPack _audioPack;

        Vector3 _baseScale = Vector3.one;
        bool _hasBaseScale;
        bool _isPressed;
        bool _isHoveredOrFocused;
        float _animElapsed;
        float _animDuration;
        float _startScale = 1f;
        float _targetScale = 1f;
        bool _isReleaseOvershoot;
        UiSfxPlayer _sfx;

        /// <summary>Configures SFX preset for this tactile toy control.</summary>
        public void Configure(UiSfxType sfxType, UiAudioPack audioPack = null)
        {
            _clickSfx = sfxType;
            if (audioPack != null)
            {
                _audioPack = audioPack;
            }
        }

        void Awake()
        {
            CaptureBaseScale();
        }

        void OnEnable()
        {
            CaptureBaseScale();
            _isPressed = false;
            _isHoveredOrFocused = false;
            _animDuration = 0f;
            transform.localScale = _baseScale;
        }

        void OnDisable()
        {
            _isPressed = false;
            _isHoveredOrFocused = false;
            _animDuration = 0f;
            if (_hasBaseScale)
            {
                transform.localScale = _baseScale;
            }
        }

        void CaptureBaseScale()
        {
            if (_hasBaseScale)
            {
                return;
            }

            Vector3 s = transform.localScale;
            _baseScale = (s.sqrMagnitude > 0.001f) ? s : Vector3.one;
            _hasBaseScale = true;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            CaptureBaseScale();
            _isPressed = true;
            _isReleaseOvershoot = false;
            _startScale = transform.localScale.x / Mathf.Max(0.001f, _baseScale.x);
            _targetScale = _pressScale;
            _animElapsed = 0f;
            _animDuration = _pressDuration;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_isPressed)
            {
                return;
            }

            _isPressed = false;
            _isReleaseOvershoot = true;
            _startScale = transform.localScale.x / Mathf.Max(0.001f, _baseScale.x);
            _targetScale = _isHoveredOrFocused ? _hoverScale : 1f;
            _animElapsed = 0f;
            _animDuration = _releaseDuration;

            if (_sfx == null)
            {
                _sfx = UiSfxPlayer.Resolve(_audioPack, null);
            }
            _sfx?.Play(_clickSfx);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHoveredOrFocused = true;
            if (!_isPressed)
            {
                StartSmoothTo(_hoverScale, 0.09f);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHoveredOrFocused = false;
            if (!_isPressed)
            {
                StartSmoothTo(1f, 0.11f);
            }
        }

        public void OnSelect(BaseEventData eventData)
        {
            _isHoveredOrFocused = true;
            if (!_isPressed)
            {
                StartSmoothTo(_hoverScale, 0.09f);
            }
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _isHoveredOrFocused = false;
            if (!_isPressed)
            {
                StartSmoothTo(1f, 0.11f);
            }
        }

        void StartSmoothTo(float target, float duration)
        {
            CaptureBaseScale();
            _isReleaseOvershoot = false;
            _startScale = transform.localScale.x / Mathf.Max(0.001f, _baseScale.x);
            _targetScale = target;
            _animElapsed = 0f;
            _animDuration = duration;
        }

        void Update()
        {
            if (_animDuration <= 0f)
            {
                return;
            }

            _animElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_animElapsed / _animDuration);

            float scalar;
            if (_isReleaseOvershoot)
            {
                // Two-stage spring curve: 0..0.65 hits overshoot, 0.65..1 settles to target
                if (t < 0.65f)
                {
                    float u = t / 0.65f;
                    float ease = 1f - (1f - u) * (1f - u);
                    scalar = Mathf.LerpUnclamped(_startScale, _overshootScale, ease);
                }
                else
                {
                    float u = (t - 0.65f) / 0.35f;
                    float ease = u * u * (3f - 2f * u);
                    scalar = Mathf.LerpUnclamped(_overshootScale, _targetScale, ease);
                }
            }
            else
            {
                float ease = 1f - (1f - t) * (1f - t);
                scalar = Mathf.Lerp(_startScale, _targetScale, ease);
            }

            transform.localScale = _baseScale * scalar;
            if (t >= 1f)
            {
                _animDuration = 0f;
                transform.localScale = _baseScale * _targetScale;
            }
        }
    }
}

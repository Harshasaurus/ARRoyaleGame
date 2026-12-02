using UnityEngine;
using UnityEngine.EventSystems;

namespace Lanefront.UI
{
    public enum UiAnimPreset : byte
    {
        ButtonPress = 0,
        PrimaryCtaPulse = 1,
        FeatureCardHover = 2,
        DockTabBounce = 3,
        ModalPopIn = 4,
        IdleFloat = 5,
    }

    /// <summary>Allocation-free tactile spring, press-squish, hover lift, idle pulse, and modal pop-in animations.</summary>
    public sealed class UiInteractiveAnimator : MonoBehaviour,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerEnterHandler,
        IPointerExitHandler
    {
        [SerializeField] UiAnimPreset _preset = UiAnimPreset.ButtonPress;
        [SerializeField] float _pulseSpeed = 2.6f;
        [SerializeField] float _pulseAmount = 0.02f;
        [SerializeField] float _pressScale = 0.93f;
        [SerializeField] float _pressDropPx = 4f;
        [SerializeField] float _hoverScale = 1.04f;
        [SerializeField] float _hoverLiftPx = 4f;
        [SerializeField] float _popDuration = 0.22f;

        RectTransform _rect;
        Vector2 _restAnchoredPos;
        Vector3 _restScale = Vector3.one;
        bool _capturedRest;

        bool _isHovered;
        bool _isPressed;
        float _popTimer;
        float _phaseOffset;

        public bool IsPressed => _isPressed;
        public bool IsHovered => _isHovered;

        /// <summary>Configures animation preset programmatically from UI builders.</summary>
        public void Configure(UiAnimPreset preset, float phaseOffset = 0f)
        {
            _preset = preset;
            _phaseOffset = phaseOffset;
        }

        void Awake()
        {
            CaptureRest();
        }

        void OnEnable()
        {
            CaptureRest();
            _isPressed = false;
            _isHovered = false;

            if (_preset == UiAnimPreset.ModalPopIn && _rect != null)
            {
                _popTimer = _popDuration;
                _rect.localScale = _restScale * 0.84f;
            }
        }

        void OnDisable()
        {
            _isPressed = false;
            _isHovered = false;
            if (_capturedRest && _rect != null)
            {
                _rect.localScale = _restScale;
                _rect.anchoredPosition = _restAnchoredPos;
            }
        }

        void CaptureRest()
        {
            if (_capturedRest)
            {
                return;
            }

            _rect = GetComponent<RectTransform>();
            if (_rect != null)
            {
                _restAnchoredPos = _rect.anchoredPosition;
                _restScale = _rect.localScale;
                _capturedRest = true;
            }
        }

        /// <summary>Re-captures baseline rest anchored position after dynamic layout updates.</summary>
        public void RefreshRestPosition()
        {
            if (_rect == null)
            {
                _rect = GetComponent<RectTransform>();
            }

            if (_rect != null)
            {
                _restAnchoredPos = _rect.anchoredPosition;
                _restScale = _rect.localScale;
                _capturedRest = true;
            }
        }

        void Update()
        {
            if (!_capturedRest || _rect == null)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (_preset == UiAnimPreset.ModalPopIn)
            {
                if (_popTimer > 0f)
                {
                    _popTimer = Mathf.Max(0f, _popTimer - dt);
                    float progress = 1f - (_popTimer / Mathf.Max(0.01f, _popDuration));
                    // Back-out overshoot curve: 0.84 -> 1.05 -> 1.00
                    float overshoot = progress < 0.72f
                        ? Mathf.Lerp(0.84f, 1.05f, progress / 0.72f)
                        : Mathf.Lerp(1.05f, 1.00f, (progress - 0.72f) / 0.28f);
                    _rect.localScale = _restScale * overshoot;
                }
                else
                {
                    _rect.localScale = _restScale;
                }
                return;
            }

            float targetScaleMul = 1f;
            float targetOffsetY = 0f;

            if (_isPressed)
            {
                targetScaleMul = _pressScale;
                targetOffsetY = -_pressDropPx;
            }
            else if (_isHovered)
            {
                targetScaleMul = _hoverScale;
                targetOffsetY = _preset == UiAnimPreset.FeatureCardHover || _preset == UiAnimPreset.DockTabBounce
                    ? _hoverLiftPx
                    : 1.5f;
            }
            else if (_preset == UiAnimPreset.PrimaryCtaPulse)
            {
                float wave = Mathf.Sin(Time.unscaledTime * _pulseSpeed + _phaseOffset);
                targetScaleMul = 1f + Mathf.Max(0f, wave) * _pulseAmount;
            }
            else if (_preset == UiAnimPreset.IdleFloat)
            {
                targetOffsetY = Mathf.Sin(Time.unscaledTime * _pulseSpeed + _phaseOffset) * 3f;
            }

            float lerpT = Mathf.Clamp01(dt * 18f);
            _rect.localScale = Vector3.Lerp(_rect.localScale, _restScale * targetScaleMul, lerpT);
            Vector2 targetPos = new Vector2(_restAnchoredPos.x, _restAnchoredPos.y + targetOffsetY);
            _rect.anchoredPosition = Vector2.Lerp(_rect.anchoredPosition, targetPos, lerpT);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _isPressed = true;
            if (_preset == UiAnimPreset.ModalPopIn || !_capturedRest || _rect == null)
            {
                return;
            }

            // Snap partway on frame 0 for immediate tactile feel
            _rect.localScale = _restScale * _pressScale;
            _rect.anchoredPosition = new Vector2(_restAnchoredPos.x, _restAnchoredPos.y - _pressDropPx);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _isPressed = false;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            _isPressed = false;
        }
    }
}

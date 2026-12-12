using System;
using Lanefront.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lanefront.UI
{
    /// <summary>Clash-styled interactive card button supporting click-select, drag-to-deploy, progress dim, and shake feedback.</summary>
    public sealed class CardSlotView : MonoBehaviour,
        IPointerDownHandler,
        IDragHandler,
        IPointerUpHandler,
        IPointerEnterHandler,
        IPointerExitHandler
    {
        [SerializeField] Image _frameImage;
        [SerializeField] Image _portraitBgImage;
        [SerializeField] Image _iconImage;
        [SerializeField] Image _dimOverlayImage;
        [SerializeField] Image _progressFillImage;
        [SerializeField] Image _costBadgeImage;
        [SerializeField] TMP_Text _costLabel;
        [SerializeField] TMP_Text _nameLabel;

        [SerializeField] int _slotIndex;
        RectTransform _rect;
        Vector2 _restPosition;
        bool _restPosCaptured;
        bool _isSelected;
        bool _isHovered;
        bool _isPressed;
        bool _isDragging;
        float _shakeTimer;
        Vector2 _pointerDownPos;

        byte _lastCardId = 255;
        int _lastCost = -1;

        static readonly Color FrameNormalColor = Color.white;
        static readonly Color FrameSelectedColor = new Color(1.00f, 0.86f, 0.28f, 1f);

        public event Action<int> Tapped;
        public event Action<int, Vector2> DragMoved;
        public event Action<int, Vector2> DragReleased;

        /// <summary>Configures serialized child references from UI builder and binds card index 0..3.</summary>
        public void InitializeReferences(
            int slotIndex,
            Image frameImage,
            Image portraitBgImage,
            Image dimOverlayImage,
            Image progressFillImage,
            Image costBadgeImage,
            TMP_Text costLabel,
            TMP_Text nameLabel)
        {
            _slotIndex = slotIndex;
            _frameImage = frameImage;
            _portraitBgImage = portraitBgImage;
            _dimOverlayImage = dimOverlayImage;
            _progressFillImage = progressFillImage;
            _costBadgeImage = costBadgeImage;
            _costLabel = costLabel;
            _nameLabel = nameLabel;
            _rect = GetComponent<RectTransform>();
        }

        /// <summary>Assigns slot index explicitly when binding from MatchHudView.</summary>
        public void SetSlotIndex(int slotIndex)
        {
            _slotIndex = slotIndex;
        }

        /// <summary>Assigns optional card portrait sprite renderer.</summary>
        public void SetIconImage(Image iconImage)
        {
            _iconImage = iconImage;
            if (_iconImage != null)
            {
                _iconImage.preserveAspect = true;
            }
        }

        void Awake()
        {
            _rect = GetComponent<RectTransform>();
        }

        void Update()
        {
            if (!_restPosCaptured && _rect != null)
            {
                _restPosition = _rect.anchoredPosition;
                _restPosCaptured = true;
            }

            if (_shakeTimer > 0f && _rect != null)
            {
                _shakeTimer -= Time.unscaledDeltaTime;
                float amp = Mathf.Clamp01(_shakeTimer / 0.28f) * 14f;
                float dx = Mathf.Sin(_shakeTimer * 52f) * amp;
                _rect.anchoredPosition = _restPosition + new Vector2(dx, _isSelected ? 18f : 0f);
                if (_shakeTimer <= 0f)
                {
                    ApplyLift();
                }
            }
            else if (_restPosCaptured && _rect != null)
            {
                float targetLift = _isPressed ? -3f : (_isSelected ? 18f : (_isHovered ? 6f : 0f));
                float targetScale = _isPressed ? 0.94f : (_isSelected ? 1.06f : (_isHovered ? 1.03f : 1.0f));
                float lerpT = Mathf.Clamp01(Time.unscaledDeltaTime * 18f);
                _rect.anchoredPosition = Vector2.Lerp(_rect.anchoredPosition, _restPosition + new Vector2(0f, targetLift), lerpT);
                _rect.localScale = Vector3.Lerp(_rect.localScale, Vector3.one * targetScale, lerpT);
            }
        }

        /// <summary>Refreshes card name, cost, tint, affordability progress, and highlight without string allocations.</summary>
        public void Bind(CardDefinition card, float currentEnergy, bool selected)
        {
            if (_rect == null)
            {
                _rect = GetComponent<RectTransform>();
            }

            if (!_restPosCaptured)
            {
                _restPosition = _rect.anchoredPosition;
                _restPosCaptured = true;
            }

            if (card != null && (_lastCardId != card.Id || _lastCost != card.Cost))
            {
                _lastCardId = card.Id;
                _lastCost = card.Cost;
                if (_nameLabel != null)
                {
                    _nameLabel.text = card.DisplayName;
                }

                if (_costLabel != null)
                {
                    _costLabel.SetText("{0}", card.Cost);
                }

                if (_iconImage != null)
                {
                    _iconImage.preserveAspect = true;
                    _iconImage.sprite = card.Icon;
                    _iconImage.enabled = card.Icon != null;
                }

                if (_portraitBgImage != null)
                {
                    _portraitBgImage.color = card.Icon != null
                        ? new Color(0.08f, 0.13f, 0.21f, 1f)
                        : card.AccentColor;
                }
            }

            int cost = card != null ? card.Cost : 1;
            bool affordable = currentEnergy + 1e-4f >= cost;

            if (_dimOverlayImage != null)
            {
                _dimOverlayImage.gameObject.SetActive(!affordable);
            }

            if (_progressFillImage != null)
            {
                float progress = affordable ? 1f : Mathf.Clamp01(currentEnergy / Mathf.Max(1f, cost));
                _progressFillImage.gameObject.SetActive(!affordable);
                _progressFillImage.rectTransform.anchorMax = new Vector2(Mathf.Lerp(0.10f, 0.90f, progress), 0.09f);
            }

            if (_costBadgeImage != null)
            {
                _costBadgeImage.color = affordable
                    ? Color.white
                    : new Color(0.45f, 0.42f, 0.55f, 1f);
            }

            if (_isSelected != selected)
            {
                _isSelected = selected;
                if (_frameImage != null)
                {
                    _frameImage.color = selected ? FrameSelectedColor : FrameNormalColor;
                }
            }
        }

        /// <summary>Triggers crisp horizontal shake feedback when deployment is rejected.</summary>
        public void TriggerRejectShake()
        {
            _shakeTimer = 0.28f;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _isDragging = false;
            _isPressed = true;
            _pointerDownPos = eventData.position;
        }

        public void OnDrag(PointerEventData eventData)
        {
            float dragThreshold = Screen.dpi > 0f ? Mathf.Max(36f, Screen.dpi * 0.14f) : 40f;
            if (!_isDragging && Vector2.Distance(_pointerDownPos, eventData.position) > dragThreshold)
            {
                _isDragging = true;
            }

            if (_isDragging)
            {
                DragMoved?.Invoke(_slotIndex, eventData.position);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _isPressed = false;
            if (_isDragging)
            {
                _isDragging = false;
                DragReleased?.Invoke(_slotIndex, eventData.position);
            }
            else
            {
                Tapped?.Invoke(_slotIndex);
            }
        }

        public void OnPointerEnter(PointerEventData eventData) => _isHovered = true;

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            _isPressed = false;
        }

        void ApplyLift()
        {
            if (_rect == null || !_restPosCaptured)
            {
                return;
            }

            _rect.anchoredPosition = _restPosition + new Vector2(0f, _isSelected ? 18f : 0f);
            _rect.localScale = _isSelected ? Vector3.one * 1.06f : Vector3.one;
        }
    }
}

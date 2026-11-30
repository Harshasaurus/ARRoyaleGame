using System;
using Lanefront.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lanefront.UI
{
    /// <summary>Clash-styled interactive card button supporting click-select, drag-to-deploy, progress dim, and shake feedback.</summary>
    public sealed class CardSlotView : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] Image _frameImage;
        [SerializeField] Image _portraitBgImage;
        [SerializeField] Image _dimOverlayImage;
        [SerializeField] Image _progressFillImage;
        [SerializeField] Image _costBadgeImage;
        [SerializeField] TMP_Text _costLabel;
        [SerializeField] TMP_Text _nameLabel;

        RectTransform _rect;
        Vector2 _restPosition;
        bool _restPosCaptured;
        int _slotIndex;
        bool _isSelected;
        bool _isDragging;
        float _shakeTimer;
        Vector2 _pointerDownPos;

        byte _lastCardId = 255;
        int _lastCost = -1;

        static readonly Color FrameNormalColor = new Color(0.95f, 0.90f, 0.78f, 1f);
        static readonly Color FrameSelectedColor = new Color(1.00f, 0.84f, 0.17f, 1f);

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
                _rect.anchoredPosition = _restPosition + new Vector2(dx, _isSelected ? 16f : 0f);
                if (_shakeTimer <= 0f)
                {
                    ApplyLift();
                }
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

                if (_portraitBgImage != null)
                {
                    _portraitBgImage.color = card.AccentColor;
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
                _progressFillImage.rectTransform.anchorMax = new Vector2(progress, 1f);
            }

            if (_costBadgeImage != null)
            {
                _costBadgeImage.color = affordable
                    ? new Color(0.714f, 0.424f, 1.0f, 1f)
                    : new Color(0.32f, 0.26f, 0.42f, 1f);
            }

            if (_isSelected != selected)
            {
                _isSelected = selected;
                if (_frameImage != null)
                {
                    _frameImage.color = selected ? FrameSelectedColor : FrameNormalColor;
                }

                ApplyLift();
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
            _pointerDownPos = eventData.position;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_isDragging && Vector2.Distance(_pointerDownPos, eventData.position) > 18f)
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

        void ApplyLift()
        {
            if (_rect == null || !_restPosCaptured)
            {
                return;
            }

            _rect.anchoredPosition = _restPosition + new Vector2(0f, _isSelected ? 16f : 0f);
            _rect.localScale = _isSelected ? Vector3.one * 1.06f : Vector3.one;
        }
    }
}

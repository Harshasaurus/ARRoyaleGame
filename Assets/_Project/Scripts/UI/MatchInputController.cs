using System;
using System.Collections.Generic;
using Lanefront.Core;
using Lanefront.Data;
using Lanefront.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Lanefront.UI
{
    /// <summary>Handles lane tap deployment, card drag ghost preview, outside-tap cancel, pinch zoom, and finger rotation.</summary>
    public sealed class MatchInputController : MonoBehaviour
    {
        const float SingleDragThresholdPx = 16f;

        readonly List<RaycastResult> _uiRaycastHits = new List<RaycastResult>(8);
        readonly Vector2[] _activeTouchPosScratch = new Vector2[2];
        PointerEventData _uiPointerData;
        Camera _camera;
        BattlefieldMapper _mapper;
        ArenaBoardView _boardView;
        GhostPreviewView _ghostPreview;
        MatchPresentationFeed _feed;
        HudPresenter _presenter;
        MatchHudView _hudView;
        OrbitCameraController _orbitCamera;
        Action<float> _rotateArenaYaw;
        Action<float> _pinchScaleDelta;
        IArSurfacePlacer _surfacePlacer;
        bool _awaitingArAnchor;

        bool _draggingCard;
        int _draggingSlot = -1;
        Vector2 _pointerDragScreenPos;

        bool _orbitingCamera;
        Vector2 _lastOrbitScreenPos;
        bool _wasPressedLastFrame;
        bool _singleTouchPressed;
        bool _singleTouchStartedOverUi;
        bool _singleTouchMoved;
        Vector2 _singlePressStartPos;

        bool _twoFingerGestureActive;
        bool _multiTouchCooldown;
        float _prevPinchDistance;
        Vector2 _prevPinchVector;

        /// <summary>Wires scene input dependencies explicitly without FindObjectOfType.</summary>
        public void Initialize(
            Camera matchCamera,
            BattlefieldMapper mapper,
            ArenaBoardView boardView,
            GhostPreviewView ghostPreview,
            MatchPresentationFeed feed,
            HudPresenter presenter,
            MatchHudView hudView,
            OrbitCameraController orbitCamera = null,
            Action<float> rotateArenaYaw = null,
            Action<float> scaleArenaDelta = null)
        {
            _camera = matchCamera;
            _mapper = mapper;
            _boardView = boardView;
            _ghostPreview = ghostPreview;
            _feed = feed;
            _presenter = presenter;
            _hudView = hudView;
            _orbitCamera = orbitCamera;
            _rotateArenaYaw = rotateArenaYaw;
            _pinchScaleDelta = scaleArenaDelta;

            if (_hudView != null)
            {
                _hudView.CardDragMoved += HandleCardDragMoved;
                _hudView.CardDragReleased += HandleCardDragReleased;
            }
        }

        /// <summary>Updates tap-to-place AR plane fallback state cleanly from MatchInstaller.</summary>
        public void SetArSurfacePlacement(IArSurfacePlacer surfacePlacer, bool awaitingAnchor)
        {
            _surfacePlacer = surfacePlacer;
            _awaitingArAnchor = awaitingAnchor;
        }

        void OnDestroy()
        {
            if (_hudView != null)
            {
                _hudView.CardDragMoved -= HandleCardDragMoved;
                _hudView.CardDragReleased -= HandleCardDragReleased;
            }
        }

        void Update()
        {
            if (_camera == null || _mapper == null || _boardView == null || _feed == null || _presenter == null)
            {
                return;
            }

            HandleMouseScrollZoom();
            if (!HandleTouchPinchAndTwist())
            {
                HandlePointerInteraction();
            }
            UpdateHighlightsAndGhost();
        }

        /// <summary>Applies pinch zoom delta across both Flat 3D OrbitCamera and AR Battlefield scale cleanly.</summary>
        public void ApplyPinchZoomGesture(float normalizedPinchDelta)
        {
            if (Mathf.Abs(normalizedPinchDelta) < 1e-5f)
            {
                return;
            }

            if (_orbitCamera != null)
            {
                _orbitCamera.ZoomBy(normalizedPinchDelta * 6.0f);
            }
            else
            {
                _pinchScaleDelta?.Invoke(normalizedPinchDelta * 0.08f);
            }
        }

        /// <summary>Applies finger rotation delta across both Flat 3D OrbitCamera and AR anchored board cleanly.</summary>
        public void ApplyRotateYawGesture(float deltaYawDegrees, float deltaPitchDegrees = 0f)
        {
            if (_orbitCamera != null)
            {
                _orbitCamera.OrbitBy(new Vector2(deltaYawDegrees / 0.26f, -deltaPitchDegrees / 0.20f));
            }
            else
            {
                _rotateArenaYaw?.Invoke(deltaYawDegrees);
            }
        }

        bool HandleTouchPinchAndTwist()
        {
            Touchscreen ts = Touchscreen.current;
            if (ts == null)
            {
                return false;
            }

            int activeCount = 0;
            var touches = ts.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                TouchControl tc = touches[i];
                TouchPhase phase = tc.phase.ReadValue();
                if (phase == TouchPhase.Began || phase == TouchPhase.Moved || phase == TouchPhase.Stationary)
                {
                    if (activeCount < 2)
                    {
                        _activeTouchPosScratch[activeCount] = tc.position.ReadValue();
                    }
                    activeCount++;
                }
            }

            if (activeCount == 0)
            {
                _twoFingerGestureActive = false;
                _multiTouchCooldown = false;
                return false;
            }

            if (activeCount >= 2 && !_draggingCard && !_awaitingArAnchor)
            {
                Vector2 p0 = _activeTouchPosScratch[0];
                Vector2 p1 = _activeTouchPosScratch[1];
                float curDist = Vector2.Distance(p0, p1);
                Vector2 curVec = p1 - p0;

                if (!_twoFingerGestureActive)
                {
                    if (!IsScreenPointOverUi(p0) && !IsScreenPointOverUi(p1))
                    {
                        _twoFingerGestureActive = true;
                        _multiTouchCooldown = true;
                        _singleTouchPressed = false;
                        _orbitingCamera = false;
                        _prevPinchDistance = curDist;
                        _prevPinchVector = curVec;
                    }
                }
                else
                {
                    float normBase = Mathf.Max(200f, Mathf.Min(Screen.width, Screen.height));
                    float normPinchDelta = (curDist - _prevPinchDistance) / normBase;
                    ApplyPinchZoomGesture(normPinchDelta);

                    if (_prevPinchVector.sqrMagnitude > 16f && curVec.sqrMagnitude > 16f)
                    {
                        float twistDeg = Vector2.SignedAngle(_prevPinchVector, curVec);
                        if (Mathf.Abs(twistDeg) > 0.05f && Mathf.Abs(twistDeg) < 35f)
                        {
                            ApplyRotateYawGesture(twistDeg);
                        }
                    }

                    _prevPinchDistance = curDist;
                    _prevPinchVector = curVec;
                }

                _wasPressedLastFrame = true;
                return true;
            }

            _twoFingerGestureActive = false;
            return false;
        }

        void HandleMouseScrollZoom()
        {
            if (_orbitCamera == null || Mouse.current == null)
            {
                return;
            }

            float scrollY = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.01f)
            {
                _orbitCamera.ZoomBy(scrollY > 0f ? 1f : -1f);
            }
        }

        void HandlePointerInteraction()
        {
            bool hasTouch = Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed;
            Pointer pointer = Pointer.current;
            if (!hasTouch && pointer == null)
            {
                if (_wasPressedLastFrame)
                {
                    _wasPressedLastFrame = false;
                }
                return;
            }

            bool isPressed = hasTouch || (pointer != null && pointer.press.isPressed);
            Vector2 screenPos = hasTouch
                ? Touchscreen.current.primaryTouch.position.ReadValue()
                : pointer.position.ReadValue();

            // Right-button drag always orbits smoothly on desktop/Editor.
            if (_orbitCamera != null && Mouse.current != null && Mouse.current.rightButton.isPressed)
            {
                if (!_orbitingCamera)
                {
                    _orbitingCamera = true;
                    _lastOrbitScreenPos = screenPos;
                }
                else
                {
                    _orbitCamera.OrbitBy(screenPos - _lastOrbitScreenPos);
                    _lastOrbitScreenPos = screenPos;
                }

                _wasPressedLastFrame = isPressed;
                return;
            }

            if (isPressed && !_wasPressedLastFrame)
            {
                bool overUi = IsScreenPointOverUi(screenPos);
                _singleTouchPressed = !overUi;
                _singleTouchStartedOverUi = overUi;
                _singleTouchMoved = false;
                _singlePressStartPos = screenPos;
                _lastOrbitScreenPos = screenPos;
                _orbitingCamera = false;

                if (!overUi && _awaitingArAnchor)
                {
                    _surfacePlacer?.TrySelectAreaAtScreenPoint(screenPos);
                    _wasPressedLastFrame = isPressed;
                    return;
                }
            }
            else if (isPressed && _singleTouchPressed && _awaitingArAnchor && !_multiTouchCooldown)
            {
                _surfacePlacer?.TrySelectAreaAtScreenPoint(screenPos);
                _wasPressedLastFrame = isPressed;
                return;
            }
            else if (isPressed && _singleTouchPressed && !_draggingCard && !_awaitingArAnchor && !_multiTouchCooldown)
            {
                // Single-finger drag orbits Flat 3D camera only; AR tabletop keeps rotation strictly to two-finger twist so touches never cause yaw drift.
                bool canOrbit = _orbitCamera != null;
                if (canOrbit && !_singleTouchMoved && Vector2.Distance(screenPos, _singlePressStartPos) > SingleDragThresholdPx)
                {
                    _singleTouchMoved = true;
                    _orbitingCamera = true;
                    _lastOrbitScreenPos = screenPos;
                }
                else if (_singleTouchMoved && canOrbit)
                {
                    Vector2 delta = screenPos - _lastOrbitScreenPos;
                    _orbitCamera.OrbitBy(delta);
                    _lastOrbitScreenPos = screenPos;
                }
            }
            else if (!isPressed && _wasPressedLastFrame)
            {
                if (!_singleTouchStartedOverUi && !_singleTouchMoved && !_multiTouchCooldown && !_draggingCard && !_awaitingArAnchor)
                {
                    if (screenPos.x > Screen.width * 0.88f && screenPos.y > Screen.height * 0.82f)
                    {
                        _hudView?.RegisterTripleTapCorner();
                    }

                    if (_presenter.SelectedSlot >= 0)
                    {
                        if (RaycastBoard(screenPos, out int lane, out float simS))
                        {
                            _presenter.TryDeployAt(_presenter.SelectedSlot, lane, simS, insideArenaBounds: true);
                        }
                        else
                        {
                            // Tapping outside arena cancels card selection cleanly per GDD Section 9.
                            _presenter.SelectSlot(-1);
                        }
                    }
                }

                _singleTouchPressed = false;
                _singleTouchMoved = false;
                _orbitingCamera = false;
            }
            else if (!isPressed)
            {
                _orbitingCamera = false;
                _singleTouchPressed = false;
            }

            _wasPressedLastFrame = isPressed;
        }

        void UpdateHighlightsAndGhost()
        {
            int activeSlot = _draggingCard ? _draggingSlot : _presenter.SelectedSlot;
            if (activeSlot < 0 || _presenter.PauseMenuOpen || _feed.Phase == PresentationPhase.Ended)
            {
                _boardView.SetDeployHighlight(false, -1, false);
                _ghostPreview?.Hide();
                return;
            }

            Vector2 sampleScreenPos = _draggingCard
                ? _pointerDragScreenPos
                : (Pointer.current != null ? Pointer.current.position.ReadValue() : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));

            bool hitBoard = RaycastBoard(sampleScreenPos, out int lane, out float simS);
            if (!hitBoard)
            {
                _boardView.SetDeployHighlight(true, -1, false);
                _ghostPreview?.Hide();
                return;
            }

            CardDefinition cardDef = _feed.GetCardDefinition(_feed.GetHandCardId(activeSlot));
            bool isSpell = _feed.IsSlotSpell(activeSlot);
            float zoneMin;
            float zoneMax;
            if (isSpell)
            {
                zoneMin = 0f;
                zoneMax = _feed.LaneLength;
            }
            else
            {
                _feed.GetDeployZoneBounds(lane, out zoneMin, out zoneMax);
            }

            float lowerTol = !isSpell && zoneMin <= 0.01f ? 0.35f : 0.02f;
            float upperTol = !isSpell && zoneMax >= _feed.LaneLength - 0.30f ? 0.35f : 0.02f;
            bool inZone = simS >= zoneMin - lowerTol && simS <= zoneMax + upperTol;
            bool affordable = cardDef == null || _feed.Energy + 1e-4f >= cardDef.Cost;
            bool valid = inZone && affordable &&
                         (_feed.Phase == PresentationPhase.Regulation || _feed.Phase == PresentationPhase.SuddenDeath);

            _boardView.SetDeployHighlight(true, lane, valid);
            float previewS = Mathf.Clamp(simS, zoneMin, zoneMax);
            int spawnCount = cardDef != null ? Mathf.Max(1, cardDef.SpawnCount) : 1;
            float spacing = cardDef != null ? cardDef.SpawnSpacing : 0f;

            _ghostPreview?.Show(_mapper, lane, previewS, spawnCount, spacing, _feed.LocalPlayerSlot == 0, valid);
        }

        bool RaycastBoard(Vector2 screenPos, out int lane, out float simS)
        {
            Ray ray = _camera.ScreenPointToRay(screenPos);
            if (_boardView.InputCollider != null && _boardView.InputCollider.Raycast(ray, out RaycastHit hit, 12f))
            {
                _mapper.WorldToSim(hit.point, out lane, out simS);
                return true;
            }

            lane = 0;
            simS = 0f;
            return false;
        }

        void HandleCardDragMoved(int slotIndex, Vector2 screenPos)
        {
            _draggingCard = true;
            _draggingSlot = slotIndex;
            _pointerDragScreenPos = screenPos;
        }

        void HandleCardDragReleased(int slotIndex, Vector2 screenPos)
        {
            _draggingCard = false;
            _draggingSlot = -1;

            if (IsScreenPointOverUi(screenPos))
            {
                // Released back over the card dock/HUD (common on slight finger slides) -> keep/toggle card selected cleanly.
                _presenter?.SelectSlot(slotIndex);
                return;
            }

            bool hitBoard = RaycastBoard(screenPos, out int lane, out float simS);
            _presenter?.TryDeployAt(slotIndex, lane, simS, hitBoard);
        }

        bool IsScreenPointOverUi(Vector2 screenPos)
        {
            EventSystem es = EventSystem.current;
            if (es == null)
            {
                return false;
            }

            _uiPointerData ??= new PointerEventData(es);
            _uiPointerData.position = screenPos;
            _uiRaycastHits.Clear();
            es.RaycastAll(_uiPointerData, _uiRaycastHits);
            return _uiRaycastHits.Count > 0;
        }
    }
}

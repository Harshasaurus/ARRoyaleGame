using System.Collections.Generic;
using Lanefront.Core;
using Lanefront.Data;
using Lanefront.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Lanefront.UI
{
    /// <summary>Handles lane tap deployment, card drag ghost preview, outside-tap cancel, and tabletop orbit/zoom input.</summary>
    public sealed class MatchInputController : MonoBehaviour
    {
        readonly List<RaycastResult> _uiRaycastHits = new List<RaycastResult>(8);
        PointerEventData _uiPointerData;
        Camera _camera;
        BattlefieldMapper _mapper;
        ArenaBoardView _boardView;
        GhostPreviewView _ghostPreview;
        MatchPresentationFeed _feed;
        HudPresenter _presenter;
        MatchHudView _hudView;
        OrbitCameraController _orbitCamera;
        IArSurfacePlacer _surfacePlacer;
        bool _awaitingArAnchor;

        bool _draggingCard;
        int _draggingSlot = -1;
        Vector2 _pointerDragScreenPos;

        bool _orbitingCamera;
        Vector2 _lastOrbitScreenPos;
        bool _wasPressedLastFrame;

        /// <summary>Wires scene input dependencies explicitly without FindObjectOfType.</summary>
        public void Initialize(
            Camera matchCamera,
            BattlefieldMapper mapper,
            ArenaBoardView boardView,
            GhostPreviewView ghostPreview,
            MatchPresentationFeed feed,
            HudPresenter presenter,
            MatchHudView hudView,
            OrbitCameraController orbitCamera = null)
        {
            _camera = matchCamera;
            _mapper = mapper;
            _boardView = boardView;
            _ghostPreview = ghostPreview;
            _feed = feed;
            _presenter = presenter;
            _hudView = hudView;
            _orbitCamera = orbitCamera;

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
            HandlePointerInteraction();
            UpdateHighlightsAndGhost();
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
            Pointer pointer = Pointer.current;
            if (pointer == null)
            {
                return;
            }

            bool isPressed = pointer.press.isPressed;
            Vector2 screenPos = pointer.position.ReadValue();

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
                if (!overUi)
                {
                    if (_awaitingArAnchor)
                    {
                        _surfacePlacer?.TryPlaceAtScreenPoint(screenPos);
                        _wasPressedLastFrame = isPressed;
                        return;
                    }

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
                    else if (_orbitCamera != null)
                    {
                        _orbitingCamera = true;
                        _lastOrbitScreenPos = screenPos;
                    }
                }
            }
            else if (isPressed && _orbitingCamera)
            {
                _orbitCamera?.OrbitBy(screenPos - _lastOrbitScreenPos);
                _lastOrbitScreenPos = screenPos;
            }
            else if (!isPressed)
            {
                _orbitingCamera = false;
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
            bool inZone = simS >= _feed.DeployZoneMin - 0.02f && simS <= _feed.DeployZoneMax + 0.02f;
            bool affordable = cardDef == null || _feed.Energy + 1e-4f >= cardDef.Cost;
            bool valid = inZone && affordable &&
                         (_feed.Phase == PresentationPhase.Regulation || _feed.Phase == PresentationPhase.SuddenDeath);

            _boardView.SetDeployHighlight(true, lane, valid);
            float previewS = Mathf.Clamp(simS, _feed.DeployZoneMin, _feed.DeployZoneMax);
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

            if (es.IsPointerOverGameObject())
            {
                return true;
            }

            _uiPointerData ??= new PointerEventData(es);
            _uiPointerData.position = screenPos;
            _uiRaycastHits.Clear();
            es.RaycastAll(_uiPointerData, _uiRaycastHits);
            return _uiRaycastHits.Count > 0;
        }
    }
}

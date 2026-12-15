using System;
using System.Collections.Generic;
using Lanefront.Core;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace Lanefront.AR
{
    // ASSUMPTION: Supports BattleMat ARTrackedImage as primary shared origin with tap-on-horizontal-plane placement as an immediate fallback.
    /// <summary>Full M3 shared-origin controller supporting Battle Mat marker lock, horizontal plane tap fallback, and relocalization.</summary>
    public sealed class SharedOriginAnchor : MonoBehaviour, ISharedOrigin, IOriginSpikeStatus, IArSurfacePlacer
    {
        const string Tag = "AR.SharedOrigin";

        [Header("AR Managers")]
        [SerializeField] ARSession _arSession;
        [SerializeField] ARTrackedImageManager _trackedImageManager;
        [SerializeField] ARAnchorManager _anchorManager;
        [SerializeField] ARPlaneManager _planeManager;
        [SerializeField] ARRaycastManager _raycastManager;
        [SerializeField] Camera _arCamera;

        [Header("Marker & Stability")]
        [SerializeField] string _markerName = "BattleMat";
        [SerializeField] float _yawOffsetDeg;
        [SerializeField] float _maxTiltDegrees = 22f;
        [SerializeField] float _lockHoldSeconds = 0.25f;
        [SerializeField] float _maxPositionJitterMeters = 0.03f;
        [SerializeField] float _maxAngleJitterDegrees = 5f;

        readonly List<ARRaycastHit> _raycastHits = new List<ARRaycastHit>(8);

        ARAnchor _anchor;
        ARPlane _anchoredPlane;
        byte _localPlayerSlot;
        float _userYawOffsetDeg;
        Pose _candidateStartPose;
        float _candidateStartTime;
        float _nextRetryAnchorTime;
        float _nextMarkerReanchorTime;
        float _nextPlaneUpgradeTime;
        bool _hasCandidatePose;
        bool _isLocking;
        bool _subscribed;
        bool _hasHorizontalPlane;
        bool _lockedViaMarker;
        bool _needsPlaneUpgrade;
        bool _planeVisualsVisible = true;
        bool _hasMarkerTarget;
        Pose _markerTargetPose;
        float _markerLastSeenTime;
        int _pendingJumpFrames;
        Pose _pendingJumpPose;
        bool _testOverrideActive;
        bool _hasSelectedArea;
        bool _isSelectedAreaPinned;
        bool _hasLockedOriginOnce;
        float _anchorLossElapsed;
        Pose _selectedAreaPose;
        ARPlane _selectedAreaPlane;

        public OriginState State { get; private set; } = OriginState.Searching;
        public Pose BattlefieldPose { get; private set; }
        public string StatusMessage { get; private set; } = "Starting AR camera...";
        public bool HasSurfaceCandidate => _hasHorizontalPlane;
        public bool LockedViaMarker => _lockedViaMarker;
        public bool HasSelectedArea => _hasSelectedArea;
        public bool IsSelectedAreaPinned => _isSelectedAreaPinned;
        public Pose SelectedAreaPose => _selectedAreaPose;
        public float UserYawOffsetDeg => _userYawOffsetDeg;

        public event Action<OriginState> StateChanged;
        public event Action<string> StatusMessageChanged;

        /// <summary>Assigns scene AR references cleanly from M3 setup scripts.</summary>
        public void ConfigureReferences(
            ARTrackedImageManager trackedImageManager,
            ARAnchorManager anchorManager,
            ARPlaneManager planeManager,
            ARRaycastManager raycastManager,
            Camera arCamera)
        {
            _trackedImageManager = trackedImageManager;
            _anchorManager = anchorManager;
            _planeManager = planeManager;
            _raycastManager = raycastManager;
            _arCamera = arCamera;
        }

        /// <summary>Assigns ARSession cleanly so permission grants can restart stalled sessions.</summary>
        public void ConfigureSession(ARSession arSession)
        {
            _arSession = arSession;
        }

        /// <summary>Sets local player slot (0 = OwnerA, 1 = OwnerB) so tabletop placement aligns home base toward the player.</summary>
        public void ConfigureLocalPlayerSlot(byte localPlayerSlot)
        {
            _localPlayerSlot = localPlayerSlot;
        }

        /// <summary>Rotates the anchored AR battlefield smoothly around its fixed tabletop center via finger rotation.</summary>
        public void AddUserYawOffset(float deltaYawDegrees)
        {
            if (State != OriginState.Locked || Mathf.Abs(deltaYawDegrees) < 1e-4f)
            {
                return;
            }

            _userYawOffsetDeg = Mathf.Repeat(_userYawOffsetDeg + deltaYawDegrees, 360f);
            BattlefieldPose = new Pose(
                BattlefieldPose.position,
                Quaternion.Euler(0f, deltaYawDegrees, 0f) * BattlefieldPose.rotation);
        }

        void OnEnable()
        {
            SubscribeEvents();
        }

        void OnDisable()
        {
            UnsubscribeEvents();
        }

        void Start()
        {
            EnsureCameraPermissionAndStart();
        }

        void Update()
        {
            if (_testOverrideActive)
            {
                return;
            }

            if (State == OriginState.Searching && !_hasHorizontalPlane && ARSession.state == ARSessionState.SessionTracking)
            {
                _hasHorizontalPlane = true;
                UpdateSearchPrompt();
            }

            if (State == OriginState.Locked)
            {
                UpdateAnchoredPlaneElevation();

                if (_lockedViaMarker && _hasMarkerTarget && Time.unscaledTime - _markerLastSeenTime < 0.25f)
                {
                    Pose opticalPose = ApplyUserYaw(_markerTargetPose);
                    FilterAndApplyPose(opticalPose);
                }
                else if (_anchor != null)
                {
                    if (_anchor.trackingState == TrackingState.None)
                    {
                        _anchorLossElapsed += Time.unscaledDeltaTime;
                        if (_anchorLossElapsed >= 1.5f && !_isLocking &&
                            ARSession.state == ARSessionState.SessionTracking &&
                            Time.unscaledTime >= _nextRetryAnchorTime)
                        {
                            // Keep battle uninterrupted on transient ARCore anchor loss; quietly re-anchor in place.
                            _nextRetryAnchorTime = Time.unscaledTime + 1.5f;
                            _ = RefreshAnchorAtPoseAsync(BattlefieldPose, _anchoredPlane);
                        }
                    }
                    else
                    {
                        _anchorLossElapsed = 0f;
                        Pose anchorTarget = ApplyUserYaw(ToLevelPose(
                            new Pose(_anchor.transform.position, _anchor.transform.rotation),
                            _anchor.transform.rotation));
                        anchorTarget = ConstrainPoseToAnchoredPlane(anchorTarget);
                        FilterAndApplyPose(anchorTarget);
                    }
                }
                else if (!_isLocking && _anchorManager != null && _anchorManager.subsystem != null &&
                         ARSession.state == ARSessionState.SessionTracking && Time.unscaledTime >= _nextRetryAnchorTime)
                {
                    // Retry attaching a hardware ARAnchor if initial placement happened before ARCore finished stabilizing.
                    _nextRetryAnchorTime = Time.unscaledTime + 0.75f;
                    _ = TryUpgradeDirectPoseToAnchorAsync(BattlefieldPose);
                }

                if (_needsPlaneUpgrade && !_lockedViaMarker && !_isLocking &&
                    ARSession.state == ARSessionState.SessionTracking && Time.unscaledTime >= _nextPlaneUpgradeTime)
                {
                    _nextPlaneUpgradeTime = Time.unscaledTime + 0.6f;
                    TryUpgradeFloatingPoseToPlane();
                }

                if (!_lockedViaMarker && !_needsPlaneUpgrade && _planeManager != null &&
                    _planeManager.requestedDetectionMode != PlaneDetectionMode.None)
                {
                    _planeManager.requestedDetectionMode = PlaneDetectionMode.None;
                }
            }
            else if (State == OriginState.Lost && _anchor != null &&
                     _anchor.trackingState == TrackingState.Tracking &&
                     ARSession.state == ARSessionState.SessionTracking)
            {
                BattlefieldPose = ApplyUserYaw(ToLevelPose(new Pose(_anchor.transform.position, _anchor.transform.rotation), _anchor.transform.rotation));
                _pendingJumpFrames = 0;
                SetState(OriginState.Locked);
                SetStatus(_lockedViaMarker ? "Locked on Battle Mat" : "Arena anchored on table");
            }
        }

        /// <summary>Begins searching for the Battle Mat marker and horizontal table planes.</summary>
        public void BeginSearch()
        {
            _testOverrideActive = false;
            SetPlanesActive(true);

            if (_planeManager != null)
            {
                _planeManager.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            }
            if (_trackedImageManager != null)
            {
                _trackedImageManager.enabled = true;
            }

            _userYawOffsetDeg = 0f;
            _hasCandidatePose = false;
            _lockedViaMarker = false;
            _hasLockedOriginOnce = false;
            _anchorLossElapsed = 0f;
            _anchoredPlane = null;
            _needsPlaneUpgrade = false;
            _hasMarkerTarget = false;
            _pendingJumpFrames = 0;
            _hasSelectedArea = false;
            _isSelectedAreaPinned = false;
            _selectedAreaPose = default;
            _selectedAreaPlane = null;
            _hasHorizontalPlane = ARSession.state == ARSessionState.SessionTracking;
            SetState(OriginState.Searching);
            UpdateSearchPrompt();
        }

        /// <summary>Clears any locked anchor and restarts Battle Mat / table placement cleanly.</summary>
        public void Reset()
        {
            _testOverrideActive = false;
            _hasCandidatePose = false;
            _isLocking = false;
            _lockedViaMarker = false;
            _anchoredPlane = null;
            _needsPlaneUpgrade = false;
            _hasMarkerTarget = false;
            _pendingJumpFrames = 0;
            _hasSelectedArea = false;
            _isSelectedAreaPinned = false;
            _selectedAreaPose = default;
            _selectedAreaPlane = null;

            if (_anchor != null)
            {
                if (_anchorManager == null || !_anchorManager.TryRemoveAnchor(_anchor))
                {
                    Destroy(_anchor.gameObject);
                }
                _anchor = null;
            }

            BattlefieldPose = default;
            BeginSearch();
        }

        /// <summary>Selects and pins the real-world arena placement area at the tapped screen position.</summary>
        public bool TrySelectAreaAtScreenPoint(Vector2 screenPoint)
        {
            if (State == OriginState.Locked || _isLocking)
            {
                return false;
            }

            if (TryRaycastSurfacePose(screenPoint, out Pose pose, out ARPlane plane))
            {
                _selectedAreaPose = pose;
                _selectedAreaPlane = plane;
                _hasSelectedArea = true;
                _isSelectedAreaPinned = true;
                _hasHorizontalPlane = true;
                UpdateSearchPrompt();
                return true;
            }

            return false;
        }

        /// <summary>Updates the unpinned live preview footprint under the center reticle while scanning real surfaces.</summary>
        public bool TryUpdateLiveAreaPreview()
        {
            if (State == OriginState.Locked || _isLocking || _isSelectedAreaPinned)
            {
                return _hasSelectedArea;
            }

            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.45f);
            if (TryRaycastSurfacePose(center, out Pose pose, out ARPlane plane))
            {
                _selectedAreaPose = _hasSelectedArea
                    ? new Pose(
                        Vector3.Lerp(_selectedAreaPose.position, pose.position, 0.35f),
                        Quaternion.Slerp(_selectedAreaPose.rotation, pose.rotation, 0.35f))
                    : pose;
                _selectedAreaPlane = plane;
                _hasSelectedArea = true;
                UpdateSearchPrompt();
                return true;
            }

            return _hasSelectedArea;
        }

        /// <summary>Confirms placement onto the currently selected real-world area (or falls back to best detected plane).</summary>
        public bool TryConfirmSelectedArea()
        {
            if (State == OriginState.Locked || _isLocking)
            {
                return false;
            }

            if (_hasSelectedArea)
            {
                ARPlane plane = ResolveRootPlane(_selectedAreaPlane) ?? FindBestHorizontalPlaneNear(_selectedAreaPose.position, 0.35f);
                _ = LockOriginAsync(_selectedAreaPose, viaMarker: false, plane);
                return true;
            }

            return TryAutoPlaceOnDetectedPlane();
        }

        /// <summary>Fallback placement via ARRaycast against detected horizontal table planes or surface feature points.</summary>
        public bool TryPlaceAtScreenPoint(Vector2 screenPoint)
        {
            if (State == OriginState.Locked || _isLocking || _raycastManager == null)
            {
                return false;
            }

            if (TryRaycastSurfacePose(screenPoint, out Pose aligned, out ARPlane hitPlane))
            {
                _ = LockOriginAsync(aligned, viaMarker: false, hitPlane);
                return true;
            }

            return false;
        }

        bool TryRaycastSurfacePose(Vector2 screenPoint, out Pose pose, out ARPlane targetPlane)
        {
            pose = default;
            targetPlane = null;
            if (_raycastManager != null)
            {
                _raycastHits.Clear();
                if (_raycastManager.Raycast(screenPoint, _raycastHits, TrackableType.PlaneWithinPolygon | TrackableType.PlaneWithinBounds))
            {
                for (int i = 0; i < _raycastHits.Count; i++)
                {
                    ARRaycastHit hit = _raycastHits[i];
                    if (Vector3.Angle(hit.pose.up, Vector3.up) > _maxTiltDegrees)
                    {
                        continue;
                    }

                    ARPlane hitPlane = ResolveRootPlane(hit.trackable as ARPlane);
                    Vector3 groundedPos = hit.pose.position;
                    if (hitPlane != null)
                    {
                        groundedPos.y = hitPlane.center.y;
                    }

                    pose = BuildCameraAlignedPose(groundedPos);
                    targetPlane = hitPlane;
                    return true;
                }
            }

            _raycastHits.Clear();
            if (_raycastManager.Raycast(screenPoint, _raycastHits, TrackableType.FeaturePoint))
            {
                for (int i = 0; i < _raycastHits.Count; i++)
                {
                    ARRaycastHit hit = _raycastHits[i];
                    float dist = _arCamera != null ? Vector3.Distance(_arCamera.transform.position, hit.pose.position) : 1.0f;
                    if (dist < 0.25f || dist > 2.5f)
                    {
                        continue;
                    }

                    ARPlane nearbyPlane = FindBestHorizontalPlaneNear(hit.pose.position, 0.25f);
                    Vector3 pos = hit.pose.position;
                    if (nearbyPlane != null)
                    {
                        pos.y = nearbyPlane.center.y;
                    }

                    pose = BuildCameraAlignedPose(pos);
                    targetPlane = nearbyPlane;
                    return true;
                }
            }
            }

            if (_arCamera != null)
            {
                // Tier 3: guaranteed camera screen-ray intersection against detected or estimated tabletop/floor height
                // so tapping anywhere on screen always places the shadow arena right under the player's finger.
                ARPlane refPlane = FindBestHorizontalPlaneForCamera();
                float estY = refPlane != null ? refPlane.center.y : (_arCamera.transform.position.y - 0.65f);
                Plane tablePlane = new Plane(Vector3.up, new Vector3(0f, estY, 0f));
                Ray ray = _arCamera.ScreenPointToRay(screenPoint);
                if (tablePlane.Raycast(ray, out float enter) && enter >= 0.25f && enter <= 4.5f)
                {
                    float clampedDist = Mathf.Clamp(enter, 0.35f, 3.0f);
                    Vector3 pos = ray.GetPoint(clampedDist);
                    pose = BuildCameraAlignedPose(pos);
                    targetPlane = refPlane;
                    return true;
                }

                Vector3 forwardFlat = Vector3.ProjectOnPlane(ray.direction, Vector3.up);
                if (forwardFlat.sqrMagnitude < 1e-4f)
                {
                    forwardFlat = Vector3.ProjectOnPlane(_arCamera.transform.forward, Vector3.up);
                }
                if (forwardFlat.sqrMagnitude < 1e-4f)
                {
                    forwardFlat = Vector3.forward;
                }

                Vector3 fallbackPos = _arCamera.transform.position + forwardFlat.normalized * 1.0f;
                fallbackPos.y = estY;
                pose = BuildCameraAlignedPose(fallbackPos);
                targetPlane = refPlane;
                return true;
            }

            return false;
        }

        /// <summary>Places the battlefield at the selected area, center of a detected horizontal plane, surface hit, or camera tabletop fallback.</summary>
        public bool TryAutoPlaceOnDetectedPlane()
        {
            if (State == OriginState.Locked || _isLocking)
            {
                return false;
            }

            if (_hasSelectedArea)
            {
                ARPlane selectedPlane = ResolveRootPlane(_selectedAreaPlane) ?? FindBestHorizontalPlaneNear(_selectedAreaPose.position, 0.35f);
                _ = LockOriginAsync(_selectedAreaPose, viaMarker: false, selectedPlane);
                return true;
            }

            if (TryPlaceAtScreenPoint(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)) ||
                TryPlaceAtScreenPoint(new Vector2(Screen.width * 0.5f, Screen.height * 0.38f)))
            {
                return true;
            }

            ARPlane bestPlane = FindBestHorizontalPlaneForCamera();
            if (bestPlane != null)
            {
                Pose aligned = BuildCameraAlignedPose(bestPlane.center);
                _ = LockOriginAsync(aligned, viaMarker: false, bestPlane);
                return true;
            }

            if (ARSession.state == ARSessionState.SessionTracking && _arCamera != null)
            {
                Vector3 fwd = Vector3.ProjectOnPlane(_arCamera.transform.forward, Vector3.up);
                if (fwd.sqrMagnitude < 1e-4f)
                {
                    fwd = Vector3.forward;
                }

                Vector3 tabletopPos = _arCamera.transform.position + fwd.normalized * 0.85f + Vector3.down * 0.35f;
                Pose fallbackPose = BuildCameraAlignedPose(tabletopPos);
                _ = LockOriginAsync(fallbackPose, viaMarker: false);
                return true;
            }

            return false;
        }

        /// <summary>Deterministic helper allowing PlayMode tests to set a selected AR placement area cleanly without ARCore hardware.</summary>
        public void SetSelectedAreaForTest(Pose pose, bool pinned)
        {
            _testOverrideActive = true;
            _selectedAreaPose = pose;
            _selectedAreaPlane = null;
            _hasSelectedArea = true;
            _isSelectedAreaPinned = pinned;
            _hasHorizontalPlane = true;
            UpdateSearchPrompt();
        }

        /// <summary>Deterministic helper allowing automated PlayMode tests to verify AR lock/loss transitions without hardware ARCore.</summary>
        public void ForceStateForTest(OriginState nextState, Pose pose, bool viaMarker)
        {
            _testOverrideActive = true;
            _lockedViaMarker = viaMarker;
            if (nextState == OriginState.Locked)
            {
                BattlefieldPose = pose;
            }

            SetState(nextState);
            SetStatus(nextState switch
            {
                OriginState.Locked => viaMarker ? "Locked on Battle Mat" : "Arena anchored on table",
                OriginState.Lost => "Tracking lost — point back at the Battle Mat",
                OriginState.Candidate => "Hold steady on Battle Mat...",
                _ => "Point at Battle Mat or tap table to place"
            });
        }

        void SubscribeEvents()
        {
            if (_subscribed)
            {
                return;
            }

            ARSession.stateChanged += OnSessionStateChanged;
            if (_trackedImageManager != null)
            {
                _trackedImageManager.trackablesChanged.AddListener(OnTrackedImagesChanged);
            }

            if (_planeManager != null)
            {
                _planeManager.trackablesChanged.AddListener(OnPlanesChanged);
            }

            _subscribed = true;
        }

        void UnsubscribeEvents()
        {
            if (!_subscribed)
            {
                return;
            }

            ARSession.stateChanged -= OnSessionStateChanged;
            if (_trackedImageManager != null)
            {
                _trackedImageManager.trackablesChanged.RemoveListener(OnTrackedImagesChanged);
            }

            if (_planeManager != null)
            {
                _planeManager.trackablesChanged.RemoveListener(OnPlanesChanged);
            }

            _subscribed = false;
        }

        void EnsureCameraPermissionAndStart()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                SetStatus("Camera permission required for AR...");
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ =>
                {
                    if (_arSession == null)
                    {
                        _arSession = FindFirstObjectByType<ARSession>();
                    }
                    _arSession?.Reset();
                    BeginSearch();
                };
                callbacks.PermissionDenied += _ => SetStatus("Camera permission denied. Enable in Settings.");
                Permission.RequestUserPermission(Permission.Camera, callbacks);
                return;
            }
#endif
            BeginSearch();
        }

        void OnSessionStateChanged(ARSessionStateChangedEventArgs args)
        {
            if (_testOverrideActive)
            {
                return;
            }

            if (State == OriginState.Locked)
            {
                // Keep live AR battle locked on BattlefieldPose during brief ARCore session hiccups instead of reopening scan overlay.
                return;
            }

            if (State == OriginState.Lost && args.state == ARSessionState.SessionTracking)
            {
                if (_anchor != null && _anchor.trackingState == TrackingState.Tracking)
                {
                    BattlefieldPose = new Pose(_anchor.transform.position, _anchor.transform.rotation);
                    SetState(OriginState.Locked);
                    SetStatus(_lockedViaMarker ? "Locked on Battle Mat" : "Arena anchored on table");
                }
                else if (_hasLockedOriginOnce)
                {
                    SetState(OriginState.Locked);
                    SetStatus(_lockedViaMarker ? "Locked on Battle Mat" : "Arena anchored on table");
                }
                else
                {
                    SetState(OriginState.Searching);
                    UpdateSearchPrompt();
                }

                return;
            }

            UpdateStatusFromSession(args.state);
        }

        void OnPlanesChanged(ARTrackablesChangedEventArgs<ARPlane> args)
        {
            bool foundHorizontal = false;
            if (_planeManager != null)
            {
                foreach (ARPlane plane in _planeManager.trackables)
                {
                    if (plane == null)
                    {
                        continue;
                    }

                    if (!_planeVisualsVisible)
                    {
                        ApplyPlaneVisualState(plane, false);
                    }

                    if (plane.subsumedBy == null && plane.alignment == PlaneAlignment.HorizontalUp &&
                        plane.trackingState == TrackingState.Tracking)
                    {
                        foundHorizontal = true;
                    }
                }
            }

            _hasHorizontalPlane = foundHorizontal;
            if (State == OriginState.Searching)
            {
                UpdateSearchPrompt();
            }
        }

        void UpdateStatusFromSession(ARSessionState sessionState)
        {
            switch (sessionState)
            {
                case ARSessionState.Unsupported:
                    SetStatus("ARCore is not supported on this device.");
                    break;
                case ARSessionState.NeedsInstall:
                case ARSessionState.Installing:
                    SetStatus("Installing Google Play Services for AR...");
                    break;
                case ARSessionState.SessionTracking:
                    if (State == OriginState.Searching)
                    {
                        _hasHorizontalPlane = true;
                        UpdateSearchPrompt();
                    }
                    break;
                default:
                    SetStatus("Starting AR camera feed...");
                    break;
            }
        }

        void UpdateSearchPrompt()
        {
            if (_isSelectedAreaPinned || _hasSelectedArea)
            {
                SetStatus("Shadow arena placed — tap another spot to move, or tap PLACE ARENA ON TABLE");
            }
            else if (_hasHorizontalPlane)
            {
                SetStatus("Tap anywhere on table or floor to place the shadow arena");
            }
            else
            {
                SetStatus("Point at table/floor and tap anywhere to place the shadow arena");
            }
        }

        void OnTrackedImagesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> args)
        {
            if (_testOverrideActive)
            {
                return;
            }

            if (State == OriginState.Locked)
            {
                for (int i = 0; i < args.added.Count; i++)
                {
                    ProcessLockedTrackedImage(args.added[i]);
                }

                for (int i = 0; i < args.updated.Count; i++)
                {
                    ProcessLockedTrackedImage(args.updated[i]);
                }

                return;
            }

            if (_isLocking)
            {
                return;
            }

            for (int i = 0; i < args.added.Count; i++)
            {
                ProcessTrackedImage(args.added[i]);
            }

            for (int i = 0; i < args.updated.Count; i++)
            {
                ProcessTrackedImage(args.updated[i]);
            }
        }

        void ProcessLockedTrackedImage(ARTrackedImage image)
        {
            if (image == null || image.trackingState != TrackingState.Tracking ||
                !string.Equals(image.referenceImage.name, _markerName, StringComparison.Ordinal))
            {
                return;
            }

            Pose? levelPose = ToBattlefieldPose(new Pose(image.transform.position, image.transform.rotation));
            if (!levelPose.HasValue)
            {
                return;
            }

            _markerTargetPose = levelPose.Value;
            _hasMarkerTarget = true;
            _markerLastSeenTime = Time.unscaledTime;

            if (_lockedViaMarker && !_isLocking && Time.unscaledTime >= _nextMarkerReanchorTime)
            {
                Pose corrected = ApplyUserYaw(_markerTargetPose);
                Vector3 anchorPos = _anchor != null ? _anchor.transform.position : BattlefieldPose.position;
                Quaternion anchorRot = _anchor != null
                    ? ApplyUserYaw(ToLevelPose(new Pose(anchorPos, _anchor.transform.rotation), _anchor.transform.rotation)).rotation
                    : BattlefieldPose.rotation;

                float driftPos = Vector3.Distance(anchorPos, corrected.position);
                float driftAng = Quaternion.Angle(anchorRot, corrected.rotation);
                if (driftPos > 0.015f || driftAng > 1.5f)
                {
                    _nextMarkerReanchorTime = Time.unscaledTime + 1.25f;
                    _ = RefreshAnchorAtPoseAsync(corrected);
                }
            }
        }

        void ProcessTrackedImage(ARTrackedImage image)
        {
            if (image == null || State == OriginState.Locked || _isLocking)
            {
                return;
            }

            if (!string.Equals(image.referenceImage.name, _markerName, StringComparison.Ordinal))
            {
                return;
            }

            if (image.trackingState != TrackingState.Tracking)
            {
                _hasCandidatePose = false;
                if (State != OriginState.Lost)
                {
                    SetState(OriginState.Searching);
                    UpdateSearchPrompt();
                }

                return;
            }

            Pose? levelPose = ToBattlefieldPose(new Pose(image.transform.position, image.transform.rotation));
            if (!levelPose.HasValue)
            {
                _hasCandidatePose = false;
                SetState(OriginState.Candidate);
                SetStatus("Lay the Battle Mat flat on the table");
                return;
            }

            Pose pose = levelPose.Value;
            float now = Time.unscaledTime;

            if (!_hasCandidatePose)
            {
                _candidateStartPose = pose;
                _candidateStartTime = now;
                _hasCandidatePose = true;
                SetState(OriginState.Candidate);
                SetStatus("Battle Mat detected. Hold steady...");
                return;
            }

            float deltaPos = Vector3.Distance(_candidateStartPose.position, pose.position);
            float deltaAng = Quaternion.Angle(_candidateStartPose.rotation, pose.rotation);
            if (deltaPos > _maxPositionJitterMeters || deltaAng > _maxAngleJitterDegrees)
            {
                _candidateStartPose = pose;
                _candidateStartTime = now;
                SetStatus("Hold steady on the Battle Mat...");
                return;
            }

            if (now - _candidateStartTime >= _lockHoldSeconds)
            {
                _ = LockOriginAsync(pose, viaMarker: true);
            }
        }

        Pose? ToBattlefieldPose(Pose imagePose)
        {
            if (Vector3.Angle(imagePose.rotation * Vector3.up, Vector3.up) > _maxTiltDegrees)
            {
                return null;
            }

            Vector3 fwd = Vector3.ProjectOnPlane(imagePose.rotation * Vector3.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f)
            {
                return null;
            }

            Quaternion yaw = Quaternion.LookRotation(fwd.normalized, Vector3.up) * Quaternion.Euler(0f, _yawOffsetDeg, 0f);
            return new Pose(imagePose.position, yaw);
        }

        Pose BuildCameraAlignedPose(Vector3 worldPos)
        {
            Vector3 fwd = _arCamera != null
                ? Vector3.ProjectOnPlane(_arCamera.transform.forward, Vector3.up)
                : Vector3.forward;

            if (fwd.sqrMagnitude < 1e-4f)
            {
                fwd = Vector3.forward;
            }

            Quaternion yaw = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            if (_localPlayerSlot == 1)
            {
                // Flip +180 degrees so Player B's home zone (+Z) sits directly in front of Player B across the table.
                yaw *= Quaternion.Euler(0f, 180f, 0f);
            }

            return new Pose(worldPos, yaw);
        }

        Pose ApplyUserYaw(Pose levelPose)
        {
            if (Mathf.Abs(_userYawOffsetDeg) < 1e-4f)
            {
                return levelPose;
            }

            return new Pose(levelPose.position, Quaternion.Euler(0f, _userYawOffsetDeg, 0f) * levelPose.rotation);
        }

        static Pose ToLevelPose(Pose raw, Quaternion fallbackRot)
        {
            Vector3 fwd = Vector3.ProjectOnPlane(raw.rotation * Vector3.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f)
            {
                fwd = Vector3.ProjectOnPlane(fallbackRot * Vector3.forward, Vector3.up);
            }

            if (fwd.sqrMagnitude < 1e-4f)
            {
                fwd = Vector3.forward;
            }

            return new Pose(raw.position, Quaternion.LookRotation(fwd.normalized, Vector3.up));
        }

        void FilterAndApplyPose(Pose targetPose)
        {
            Vector3 delta = targetPose.position - BattlefieldPose.position;
            float horizDist = new Vector2(delta.x, delta.z).magnitude;
            float vertDist = Mathf.Abs(delta.y);
            float ang = Quaternion.Angle(BattlefieldPose.rotation, targetPose.rotation);

            // Micro-jitter deadzone: keep board completely rock-steady when camera is held still.
            if (horizDist < 0.0018f && vertDist < 0.0015f && ang < 0.25f)
            {
                _pendingJumpFrames = 0;
                return;
            }

            // Large jump guard: ignore 1-frame tracking spikes, but converge cleanly if sustained across 3 frames (genuine loop closure).
            if (horizDist > 0.35f || vertDist > 0.20f || ang > 22f)
            {
                if (_pendingJumpFrames == 0 || Vector3.Distance(_pendingJumpPose.position, targetPose.position) > 0.08f)
                {
                    _pendingJumpPose = targetPose;
                    _pendingJumpFrames = 1;
                    return;
                }

                _pendingJumpFrames++;
                if (_pendingJumpFrames < 3)
                {
                    return;
                }
            }
            else
            {
                _pendingJumpFrames = 0;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.05f);
            float rate = (_pendingJumpFrames >= 3 || horizDist > 0.08f) ? 14f : 10f;
            float t = 1f - Mathf.Exp(-rate * dt);

            BattlefieldPose = new Pose(
                Vector3.Lerp(BattlefieldPose.position, targetPose.position, t),
                Quaternion.Slerp(BattlefieldPose.rotation, targetPose.rotation, t));
        }

        void UpdateAnchoredPlaneElevation()
        {
            while (_anchoredPlane != null && _anchoredPlane.subsumedBy != null)
            {
                _anchoredPlane = _anchoredPlane.subsumedBy;
            }
        }

        Pose ConstrainPoseToAnchoredPlane(Pose pose)
        {
            if (_anchoredPlane == null || _anchoredPlane.trackingState != TrackingState.Tracking)
            {
                return pose;
            }

            Vector2 offsetXZ = new Vector2(pose.position.x - _anchoredPlane.center.x, pose.position.z - _anchoredPlane.center.z);
            float maxExtent = Mathf.Max(_anchoredPlane.extents.x, _anchoredPlane.extents.y) + 0.35f;
            if (offsetXZ.magnitude <= maxExtent && Mathf.Abs(pose.position.y - _anchoredPlane.center.y) < 0.12f)
            {
                pose.position.y = Mathf.Lerp(pose.position.y, _anchoredPlane.center.y, 0.35f);
            }

            return pose;
        }

        ARPlane ResolveRootPlane(ARPlane plane)
        {
            while (plane != null && plane.subsumedBy != null)
            {
                plane = plane.subsumedBy;
            }

            return plane;
        }

        ARPlane FindBestHorizontalPlaneNear(Vector3 pos, float maxVerticalDelta)
        {
            if (_planeManager == null)
            {
                return null;
            }

            ARPlane best = null;
            float bestScore = float.MaxValue;
            foreach (ARPlane candidate in _planeManager.trackables)
            {
                ARPlane plane = ResolveRootPlane(candidate);
                if (plane == null || plane.alignment != PlaneAlignment.HorizontalUp ||
                    plane.trackingState != TrackingState.Tracking)
                {
                    continue;
                }

                float vDiff = Mathf.Abs(plane.center.y - pos.y);
                float area = plane.size.x * plane.size.y;
                if (vDiff > maxVerticalDelta || area < 0.04f)
                {
                    continue;
                }

                float hDist = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(plane.center.x, plane.center.z));
                float maxReach = Mathf.Max(plane.extents.x, plane.extents.y) + 0.35f;
                if (hDist > maxReach)
                {
                    continue;
                }

                float score = hDist - Mathf.Min(area, 2.0f) * 0.15f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = plane;
                }
            }

            return best;
        }

        ARPlane FindBestHorizontalPlaneForCamera()
        {
            if (_planeManager == null)
            {
                return null;
            }

            ARPlane best = null;
            float bestScore = float.MinValue;
            Vector3 camPos = _arCamera != null ? _arCamera.transform.position : Vector3.zero;
            Vector3 camFwd = _arCamera != null ? Vector3.ProjectOnPlane(_arCamera.transform.forward, Vector3.up).normalized : Vector3.forward;

            foreach (ARPlane candidate in _planeManager.trackables)
            {
                ARPlane plane = ResolveRootPlane(candidate);
                if (plane == null || plane.alignment != PlaneAlignment.HorizontalUp ||
                    plane.trackingState != TrackingState.Tracking)
                {
                    continue;
                }

                float area = plane.size.x * plane.size.y;
                if (area < 0.03f)
                {
                    continue;
                }

                Vector3 toPlane = plane.center - camPos;
                float dist = toPlane.magnitude;
                float forwardAlign = dist > 0.05f ? Vector3.Dot(Vector3.ProjectOnPlane(toPlane, Vector3.up).normalized, camFwd) : 1f;
                float score = Mathf.Min(area, 2.5f) * 1.4f + forwardAlign * 0.6f - dist * 0.25f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = plane;
                }
            }

            return best;
        }

        void TryUpgradeFloatingPoseToPlane()
        {
            ARPlane plane = FindBestHorizontalPlaneNear(BattlefieldPose.position, 0.45f);
            if (plane == null)
            {
                return;
            }

            Pose grounded = BattlefieldPose;
            grounded.position.y = plane.center.y;
            _needsPlaneUpgrade = false;
            _anchoredPlane = plane;
            _ = RefreshAnchorAtPoseAsync(grounded, plane);
        }

        async Awaitable RefreshAnchorAtPoseAsync(Pose pose, ARPlane plane = null)
        {
            if (_anchorManager == null || _anchorManager.subsystem == null || _isLocking)
            {
                return;
            }

            _isLocking = true;
            ARAnchor replacement = null;

            if (plane != null)
            {
                replacement = _anchorManager.AttachAnchor(plane, pose);
            }
            else
            {
                var result = await _anchorManager.TryAddAnchorAsync(pose);
                if (result.status.IsSuccess())
                {
                    replacement = result.value;
                }
            }

            if (this != null && isActiveAndEnabled && State == OriginState.Locked && replacement != null)
            {
                ARAnchor previous = _anchor;
                _anchor = replacement;
                if (plane != null)
                {
                    _anchoredPlane = plane;
                }

                if (previous != null && previous != replacement)
                {
                    if (!_anchorManager.TryRemoveAnchor(previous))
                    {
                        Destroy(previous.gameObject);
                    }
                }
            }
            else if (replacement != null)
            {
                if (!_anchorManager.TryRemoveAnchor(replacement))
                {
                    Destroy(replacement.gameObject);
                }
            }

            _isLocking = false;
        }

        async Awaitable TryUpgradeDirectPoseToAnchorAsync(Pose pose)
        {
            if (_anchorManager == null || _anchorManager.subsystem == null || _anchor != null || _isLocking)
            {
                return;
            }

            var result = await _anchorManager.TryAddAnchorAsync(pose);
            if (this != null && isActiveAndEnabled && State == OriginState.Locked && _anchor == null &&
                result.status.IsSuccess() && result.value != null)
            {
                _anchor = result.value;
            }
        }

        async Awaitable LockOriginAsync(Pose pose, bool viaMarker, ARPlane hitPlane = null)
        {
            _isLocking = true;
            pose = ToLevelPose(pose, pose.rotation);
            hitPlane = ResolveRootPlane(hitPlane);

            if (hitPlane != null && _anchorManager != null)
            {
                ARAnchor planeAnchor = _anchorManager.AttachAnchor(hitPlane, pose);
                if (planeAnchor != null)
                {
                    ApplyLockedPose(pose, planeAnchor, viaMarker, hitPlane);
                    _isLocking = false;
                    return;
                }
            }

            if (_anchorManager == null || _anchorManager.subsystem == null)
            {
                ApplyLockedPose(pose, null, viaMarker, hitPlane);
                _isLocking = false;
                return;
            }

            var result = await _anchorManager.TryAddAnchorAsync(pose);
            if (this == null || !isActiveAndEnabled)
            {
                _isLocking = false;
                return;
            }

            if (result.status.IsSuccess() && result.value != null)
            {
                ApplyLockedPose(pose, result.value, viaMarker, hitPlane);
            }
            else
            {
                Log.Warn(Tag, "TryAddAnchorAsync failed; keeping stabilized direct pose and retrying.");
                _nextRetryAnchorTime = Time.unscaledTime + 0.75f;
                ApplyLockedPose(pose, null, viaMarker, hitPlane);
            }

            _isLocking = false;
        }

        void ApplyLockedPose(Pose pose, ARAnchor anchor, bool viaMarker, ARPlane anchoredPlane = null)
        {
            _anchor = anchor;
            _anchoredPlane = anchoredPlane;
            _lockedViaMarker = viaMarker;
            _hasLockedOriginOnce = true;
            _anchorLossElapsed = 0f;
            _needsPlaneUpgrade = !viaMarker && anchoredPlane == null;
            _pendingJumpFrames = 0;
            BattlefieldPose = pose;
            SetPlanesActive(false);

            // Stop redundant BattleMat marker scanning & heavy plane detection when already anchored via Tap Table.
            if (!viaMarker && _trackedImageManager != null)
            {
                _trackedImageManager.enabled = false;
            }
            if (!viaMarker && !_needsPlaneUpgrade && _planeManager != null)
            {
                _planeManager.requestedDetectionMode = PlaneDetectionMode.None;
            }

            SetState(OriginState.Locked);
            SetStatus(viaMarker ? "Locked on Battle Mat" : "Arena anchored on table");
            Log.Info(Tag, $"Locked origin ({(viaMarker ? "BattleMat" : (anchoredPlane != null ? "Plane" : "Point"))}) at {pose.position}");
        }

        void SetPlanesActive(bool visible)
        {
            _planeVisualsVisible = visible;
            if (_planeManager == null)
            {
                return;
            }

            // Keep ARPlaneManager enabled even when locked so ARCore continues refining plane anchors & preventing drift!
            _planeManager.enabled = true;
            foreach (ARPlane plane in _planeManager.trackables)
            {
                if (plane != null)
                {
                    ApplyPlaneVisualState(plane, visible);
                }
            }
        }

        static void ApplyPlaneVisualState(ARPlane plane, bool visible)
        {
            ARPlaneMeshVisualizer meshViz = plane.GetComponent<ARPlaneMeshVisualizer>();
            if (meshViz != null)
            {
                meshViz.enabled = visible;
            }

            MeshRenderer mr = plane.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.enabled = visible;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            LineRenderer lr = plane.GetComponent<LineRenderer>();
            if (lr != null)
            {
                lr.enabled = visible;
            }

            MeshCollider mc = plane.GetComponent<MeshCollider>();
            if (mc != null)
            {
                mc.enabled = visible;
            }
        }

        void SetState(OriginState next)
        {
            if (State == next)
            {
                return;
            }

            State = next;
            StateChanged?.Invoke(next);
        }

        void SetStatus(string message)
        {
            if (string.Equals(StatusMessage, message, StringComparison.Ordinal))
            {
                return;
            }

            StatusMessage = message;
            StatusMessageChanged?.Invoke(message);
        }
    }
}

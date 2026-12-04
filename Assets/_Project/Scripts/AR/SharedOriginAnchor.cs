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
        [SerializeField] float _maxTiltDegrees = 26f;
        [SerializeField] float _lockHoldSeconds = 0.20f;
        [SerializeField] float _maxPositionJitterMeters = 0.045f;
        [SerializeField] float _maxAngleJitterDegrees = 7f;

        readonly List<ARRaycastHit> _raycastHits = new List<ARRaycastHit>(8);

        ARAnchor _anchor;
        byte _localPlayerSlot;
        float _userYawOffsetDeg;
        Pose _candidateStartPose;
        float _candidateStartTime;
        float _nextRetryAnchorTime;
        bool _hasCandidatePose;
        bool _isLocking;
        bool _subscribed;
        bool _hasHorizontalPlane;
        bool _lockedViaMarker;
        bool _testOverrideActive;

        public OriginState State { get; private set; } = OriginState.Searching;
        public Pose BattlefieldPose { get; private set; }
        public string StatusMessage { get; private set; } = "Starting AR camera...";
        public bool HasSurfaceCandidate => _hasHorizontalPlane;
        public bool LockedViaMarker => _lockedViaMarker;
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
                if (_anchor != null)
                {
                    if (_anchor.trackingState == TrackingState.None)
                    {
                        SetState(OriginState.Lost);
                        SetStatus("Tracking lost — point back at the Battle Mat or table");
                    }
                    else
                    {
                        Pose stabilized = ApplyUserYaw(ToLevelPose(new Pose(_anchor.transform.position, _anchor.transform.rotation), _anchor.transform.rotation));
                        if (ShouldApplyAnchorUpdate(BattlefieldPose, stabilized))
                        {
                            BattlefieldPose = stabilized;
                        }
                    }
                }
                else if (!_isLocking && _anchorManager != null && _anchorManager.subsystem != null &&
                         ARSession.state == ARSessionState.SessionTracking && Time.unscaledTime >= _nextRetryAnchorTime)
                {
                    // Retry attaching a hardware ARAnchor if initial placement happened before ARCore finished stabilizing.
                    _nextRetryAnchorTime = Time.unscaledTime + 0.75f;
                    _ = TryUpgradeDirectPoseToAnchorAsync(BattlefieldPose);
                }
            }
            else if (State == OriginState.Lost && _anchor != null &&
                     _anchor.trackingState == TrackingState.Tracking &&
                     ARSession.state == ARSessionState.SessionTracking)
            {
                BattlefieldPose = ApplyUserYaw(ToLevelPose(new Pose(_anchor.transform.position, _anchor.transform.rotation), _anchor.transform.rotation));
                SetState(OriginState.Locked);
                SetStatus(_lockedViaMarker ? "Locked on Battle Mat" : "Arena anchored on table");
            }
        }

        /// <summary>Begins searching for the Battle Mat marker and horizontal table planes.</summary>
        public void BeginSearch()
        {
            _testOverrideActive = false;
            SetPlanesActive(true);

            if (_trackedImageManager != null)
            {
                _trackedImageManager.enabled = true;
            }

            _userYawOffsetDeg = 0f;
            _hasCandidatePose = false;
            _lockedViaMarker = false;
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

        /// <summary>Fallback placement via ARRaycast against detected horizontal table planes or surface feature points.</summary>
        public bool TryPlaceAtScreenPoint(Vector2 screenPoint)
        {
            if (State == OriginState.Locked || _isLocking || _raycastManager == null)
            {
                return false;
            }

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

                    Pose aligned = BuildCameraAlignedPose(hit.pose.position);
                    ARPlane hitPlane = hit.trackable as ARPlane;
                    _ = LockOriginAsync(aligned, viaMarker: false, hitPlane);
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
                    if (dist < 0.25f || dist > 3.5f)
                    {
                        continue;
                    }

                    Pose aligned = BuildCameraAlignedPose(hit.pose.position);
                    _ = LockOriginAsync(aligned, viaMarker: false);
                    return true;
                }
            }

            return false;
        }

        /// <summary>Places the battlefield at the center of a detected horizontal plane, surface hit, or camera tabletop fallback.</summary>
        public bool TryAutoPlaceOnDetectedPlane()
        {
            if (State == OriginState.Locked || _isLocking)
            {
                return false;
            }

            if (_planeManager != null)
            {
                foreach (ARPlane plane in _planeManager.trackables)
                {
                    if (plane != null && plane.trackingState == TrackingState.Tracking &&
                        plane.alignment == PlaneAlignment.HorizontalUp)
                    {
                        Pose aligned = BuildCameraAlignedPose(plane.center);
                        _ = LockOriginAsync(aligned, viaMarker: false, plane);
                        return true;
                    }
                }
            }

            if (TryPlaceAtScreenPoint(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)) ||
                TryPlaceAtScreenPoint(new Vector2(Screen.width * 0.5f, Screen.height * 0.38f)))
            {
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
                if (args.state != ARSessionState.SessionTracking && args.state != ARSessionState.Ready)
                {
                    SetState(OriginState.Lost);
                    SetStatus("AR tracking lost — move phone over Battle Mat");
                }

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
                    if (plane != null && plane.alignment == PlaneAlignment.HorizontalUp &&
                        plane.trackingState == TrackingState.Tracking)
                    {
                        foundHorizontal = true;
                        break;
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
            if (_hasHorizontalPlane)
            {
                SetStatus("Point at Battle Mat — or tap a table surface to place");
            }
            else
            {
                SetStatus("Point camera at Battle Mat (A4) or flat table");
            }
        }

        void OnTrackedImagesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> args)
        {
            if (State == OriginState.Locked || _isLocking || _testOverrideActive)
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

        static bool ShouldApplyAnchorUpdate(Pose current, Pose next)
        {
            Vector3 delta = next.position - current.position;
            float horizDist = new Vector2(delta.x, delta.z).magnitude;
            float vertDist = Mathf.Abs(delta.y);
            float ang = Quaternion.Angle(current.rotation, next.rotation);

            // Filter sub-millimeter ARCore jitter AND discard anomalous relocalization teleports (> 30cm / 18 deg in one frame).
            if (horizDist > 0.30f || vertDist > 0.15f || ang > 18f)
            {
                return false;
            }

            return horizDist > 0.004f || vertDist > 0.003f || ang > 0.6f;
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

            if (hitPlane != null && _anchorManager != null)
            {
                ARAnchor planeAnchor = _anchorManager.AttachAnchor(hitPlane, pose);
                if (planeAnchor != null)
                {
                    ApplyLockedPose(pose, planeAnchor, viaMarker);
                    _isLocking = false;
                    return;
                }
            }

            if (_anchorManager == null || _anchorManager.subsystem == null)
            {
                ApplyLockedPose(pose, null, viaMarker);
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
                ApplyLockedPose(pose, result.value, viaMarker);
            }
            else
            {
                Log.Warn(Tag, "TryAddAnchorAsync failed; keeping stabilized direct pose and retrying.");
                _nextRetryAnchorTime = Time.unscaledTime + 0.75f;
                ApplyLockedPose(pose, null, viaMarker);
            }

            _isLocking = false;
        }

        void ApplyLockedPose(Pose pose, ARAnchor anchor, bool viaMarker)
        {
            _anchor = anchor;
            _lockedViaMarker = viaMarker;
            BattlefieldPose = pose;
            SetPlanesActive(false);

            SetState(OriginState.Locked);
            SetStatus(viaMarker ? "Locked on Battle Mat" : "Arena anchored on table");
            Log.Info(Tag, $"Locked origin ({(viaMarker ? "BattleMat" : "Plane")}) at {pose.position}");
        }

        void SetPlanesActive(bool active)
        {
            if (_planeManager == null)
            {
                return;
            }

            _planeManager.enabled = active;
            foreach (ARPlane plane in _planeManager.trackables)
            {
                if (plane != null)
                {
                    plane.gameObject.SetActive(active);
                }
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

using System;
using Lanefront.Core;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace Lanefront.AR
{
    /// <summary>M0 shared-origin spike that anchors a debug cube to the Battle Mat pose.</summary>
    public sealed class OriginSpikeAnchor : MonoBehaviour, ISharedOrigin, IOriginSpikeStatus
    {
        const string Tag = "AR.OriginSpike";

        [SerializeField] ARTrackedImageManager _trackedImageManager;
        [SerializeField] ARAnchorManager _anchorManager;
        [SerializeField] ARPlaneManager _planeManager;
        [SerializeField] Transform _spikeRoot;
        [SerializeField] string _markerName = "BattleMat";
        [SerializeField] float _yawOffsetDeg;
        [SerializeField] float _maxTiltDegrees = 10f;
        [SerializeField] float _lockHoldSeconds = 0.5f;
        [SerializeField] float _maxPositionJitterMeters = 0.01f;
        [SerializeField] float _maxAngleJitterDegrees = 2f;

        ARAnchor _anchor;
        Pose _candidateStartPose;
        float _candidateStartTime;
        bool _hasCandidatePose;
        bool _isLocking;
        bool _subscribed;

        /// <summary>Current shared-origin tracking state.</summary>
        public OriginState State { get; private set; } = OriginState.Searching;

        /// <summary>World pose of the locked Battle Mat center.</summary>
        public Pose BattlefieldPose { get; private set; }

        /// <summary>Latest user-facing status message.</summary>
        public string StatusMessage { get; private set; } = "Initializing AR...";

        /// <summary>Raised when <see cref="State"/> changes.</summary>
        public event Action<OriginState> StateChanged;

        /// <summary>Raised when <see cref="StatusMessage"/> changes.</summary>
        public event Action<string> StatusMessageChanged;

        void Awake()
        {
            if (_spikeRoot != null)
            {
                _spikeRoot.gameObject.SetActive(false);
            }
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

        /// <summary>Starts or restarts searching for the Battle Mat marker.</summary>
        public void BeginSearch()
        {
            if (_planeManager != null)
            {
                _planeManager.enabled = true;
            }

            if (_trackedImageManager != null)
            {
                _trackedImageManager.enabled = true;
            }

            _hasCandidatePose = false;
            SetState(OriginState.Searching);
            UpdateStatusFromSession(ARSession.state);
        }

        /// <summary>Clears any active anchor and restarts Battle Mat search.</summary>
        public void Reset()
        {
            _hasCandidatePose = false;
            _isLocking = false;

            if (_spikeRoot != null)
            {
                _spikeRoot.SetParent(null, false);
                _spikeRoot.gameObject.SetActive(false);
            }

            if (_anchor != null)
            {
                Destroy(_anchor.gameObject);
                _anchor = null;
            }

            BattlefieldPose = default;
            BeginSearch();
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

            _subscribed = false;
        }

        void EnsureCameraPermissionAndStart()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                SetStatus("Camera permission required for AR...");
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => BeginSearch();
                callbacks.PermissionDenied += _ => SetStatus("Camera permission denied. Enable in Settings.");
                Permission.RequestUserPermission(Permission.Camera, callbacks);
                return;
            }
#endif
            BeginSearch();
        }

        void OnSessionStateChanged(ARSessionStateChangedEventArgs args)
        {
            if (State != OriginState.Locked)
            {
                UpdateStatusFromSession(args.state);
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
                        SetStatus("Point camera at the printed Battle Mat (A4)");
                    }
                    break;
                default:
                    SetStatus("Starting AR camera feed...");
                    break;
            }
        }

        void OnTrackedImagesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> args)
        {
            if (State == OriginState.Locked || _isLocking)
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
                SetState(OriginState.Searching);
                return;
            }

            Pose? levelPose = ToBattlefieldPose(new Pose(image.transform.position, image.transform.rotation));
            if (!levelPose.HasValue)
            {
                _hasCandidatePose = false;
                SetState(OriginState.Candidate);
                SetStatus("Place the mat flat");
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
                _ = LockOriginAsync(pose);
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

        async Awaitable LockOriginAsync(Pose pose)
        {
            _isLocking = true;

            if (_anchorManager == null || _anchorManager.subsystem == null)
            {
                Log.Warn(Tag, "ARAnchorManager subsystem unavailable; using direct pose.");
                ApplyLockedPose(pose, null);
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
                ApplyLockedPose(pose, result.value);
            }
            else
            {
                Log.Warn(Tag, "TryAddAnchorAsync failed; retrying.");
                _hasCandidatePose = false;
                SetState(OriginState.Searching);
                SetStatus("Hold steady and try again");
            }

            _isLocking = false;
        }

        void ApplyLockedPose(Pose pose, ARAnchor anchor)
        {
            _anchor = anchor;
            BattlefieldPose = pose;

            if (_spikeRoot != null)
            {
                if (_anchor != null)
                {
                    _spikeRoot.SetParent(_anchor.transform, false);
                    _spikeRoot.localPosition = Vector3.zero;
                    _spikeRoot.localRotation = Quaternion.identity;
                }
                else
                {
                    _spikeRoot.SetPositionAndRotation(pose.position, pose.rotation);
                }

                _spikeRoot.gameObject.SetActive(true);
            }

            if (_planeManager != null)
            {
                _planeManager.enabled = false;
            }

            SetState(OriginState.Locked);
            SetStatus("Locked on Battle Mat! Walk around table to verify cube.");
            Log.Info(Tag, $"Locked origin at {pose.position}");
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

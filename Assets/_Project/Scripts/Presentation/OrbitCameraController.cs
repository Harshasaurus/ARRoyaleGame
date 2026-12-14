using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Orbiting tabletop camera controller for the non-AR Match_Flat scene.</summary>
    public sealed class OrbitCameraController : MonoBehaviour
    {
        [SerializeField] Transform _targetPivot;
        [SerializeField] float _defaultYawDegrees = 0f;
        [SerializeField] float _yawDegrees = 0f;
        [SerializeField] float _pitchDegrees = 42f;
        [SerializeField] float _distanceMeters = 1.08f;
        [SerializeField] float _minDistance = 0.28f;
        [SerializeField] float _maxDistance = 2.60f;

        float _shakeTimer;
        float _shakeDuration;
        float _shakeIntensity;
        uint _shakeRng = 0x13579BDFu;

        public float YawDegrees => _yawDegrees;
        public float PitchDegrees => _pitchDegrees;
        public float DistanceMeters => _distanceMeters;

        void Awake()
        {
            EnsureEffectiveZoomBounds();
        }

        void EnsureEffectiveZoomBounds()
        {
            if (_minDistance > 0.28f) _minDistance = 0.28f;
            if (_maxDistance < 2.60f) _maxDistance = 2.60f;
        }

        /// <summary>Configures wide zoom limits explicitly (used by Editor scene upgraders).</summary>
        public void SetZoomBounds(float minMeters, float maxMeters)
        {
            _minDistance = Mathf.Max(0.15f, minMeters);
            _maxDistance = Mathf.Max(_minDistance + 0.5f, maxMeters);
            _distanceMeters = Mathf.Clamp(_distanceMeters, _minDistance, _maxDistance);
            ApplyTransform();
        }

        void LateUpdate()
        {
            ApplyTransform();
        }

        /// <summary>Triggers decaying zero-GC procedural camera micro-shake on heavy impacts.</summary>
        public void TriggerShake(float intensityMeters = 0.018f, float durationSeconds = 0.22f)
        {
            if (intensityMeters <= 0f || durationSeconds <= 0f)
            {
                return;
            }

            if (intensityMeters >= _shakeIntensity || _shakeTimer <= 0f)
            {
                _shakeIntensity = Mathf.Clamp(intensityMeters, 0.002f, 0.045f);
                _shakeDuration = Mathf.Clamp(durationSeconds, 0.05f, 0.50f);
                _shakeTimer = _shakeDuration;
            }
        }

        /// <summary>Sets default player-facing yaw (0 for Player A, 180 for Player B) and resets camera cleanly.</summary>
        public void SetDefaultYaw(float yawDegrees)
        {
            _defaultYawDegrees = yawDegrees;
            _yawDegrees = yawDegrees;
            ApplyTransform();
        }

        /// <summary>Binds pivot target cleanly from MatchInstaller without FindObjectOfType.</summary>
        public void SetTarget(Transform pivot)
        {
            _targetPivot = pivot;
            ApplyTransform();
        }

        /// <summary>Applies normalized horizontal/vertical drag delta cleanly to orbit yaw and pitch.</summary>
        public void OrbitBy(Vector2 screenDelta)
        {
            _yawDegrees += screenDelta.x * 0.26f;
            _pitchDegrees = Mathf.Clamp(_pitchDegrees - screenDelta.y * 0.20f, 15f, 82f);
            ApplyTransform();
        }

        /// <summary>Rotates camera yaw directly around the tabletop center (used by two-finger twist gestures).</summary>
        public void RotateYaw(float deltaYawDegrees)
        {
            _yawDegrees += deltaYawDegrees;
            ApplyTransform();
        }

        /// <summary>Zooms distance in/out within wide tabletop viewing limits.</summary>
        public void ZoomBy(float scrollDelta)
        {
            EnsureEffectiveZoomBounds();
            float step = Mathf.Max(0.06f, _distanceMeters * 0.14f) * scrollDelta;
            _distanceMeters = Mathf.Clamp(_distanceMeters - step, _minDistance, _maxDistance);
            ApplyTransform();
        }

        /// <summary>Resets camera smoothly back behind the active player's base.</summary>
        public void ResetView()
        {
            _yawDegrees = _defaultYawDegrees;
            _pitchDegrees = 42f;
            _distanceMeters = 1.08f;
            ApplyTransform();
        }

        void ApplyTransform()
        {
            Vector3 focus = _targetPivot != null ? _targetPivot.position : Vector3.zero;
            Quaternion rot = Quaternion.Euler(_pitchDegrees, _yawDegrees, 0f);
            Vector3 offset = rot * new Vector3(0f, 0f, -_distanceMeters);
            Vector3 shakeOffset = Vector3.zero;

            if (_shakeTimer > 0f && _shakeDuration > 0f)
            {
                _shakeTimer = Mathf.Max(0f, _shakeTimer - Time.unscaledDeltaTime);
                float falloff = _shakeTimer / _shakeDuration;
                float amp = _shakeIntensity * falloff * falloff;
                shakeOffset = new Vector3(
                    (NextShakeNoise() * 2f - 1f) * amp,
                    (NextShakeNoise() * 2f - 1f) * amp * 0.7f,
                    (NextShakeNoise() * 2f - 1f) * amp);
            }

            transform.SetPositionAndRotation(focus + offset + shakeOffset, rot);
        }

        float NextShakeNoise()
        {
            uint x = _shakeRng;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _shakeRng = x;
            return (x & 0xFFFFu) / 65536f;
        }
    }
}

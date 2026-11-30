using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Orbiting tabletop camera controller for the non-AR Match_Flat scene.</summary>
    public sealed class OrbitCameraController : MonoBehaviour
    {
        [SerializeField] Transform _targetPivot;
        [SerializeField] float _yawDegrees = 0f;
        [SerializeField] float _pitchDegrees = 42f;
        [SerializeField] float _distanceMeters = 1.08f;
        [SerializeField] float _minDistance = 0.65f;
        [SerializeField] float _maxDistance = 1.85f;

        void LateUpdate()
        {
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
            _yawDegrees += screenDelta.x * 0.22f;
            _pitchDegrees = Mathf.Clamp(_pitchDegrees - screenDelta.y * 0.18f, 22f, 75f);
            ApplyTransform();
        }

        /// <summary>Zooms distance in/out within safe tabletop viewing limits.</summary>
        public void ZoomBy(float scrollDelta)
        {
            _distanceMeters = Mathf.Clamp(_distanceMeters - scrollDelta * 0.08f, _minDistance, _maxDistance);
            ApplyTransform();
        }

        /// <summary>Resets camera smoothly back behind Player A base.</summary>
        public void ResetView()
        {
            _yawDegrees = 0f;
            _pitchDegrees = 42f;
            _distanceMeters = 1.08f;
            ApplyTransform();
        }

        void ApplyTransform()
        {
            Vector3 focus = _targetPivot != null ? _targetPivot.position : Vector3.zero;
            Quaternion rot = Quaternion.Euler(_pitchDegrees, _yawDegrees, 0f);
            Vector3 offset = rot * new Vector3(0f, 0f, -_distanceMeters);
            transform.SetPositionAndRotation(focus + offset, rot);
        }
    }
}

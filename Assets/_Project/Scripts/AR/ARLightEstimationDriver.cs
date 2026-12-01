using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;

namespace Lanefront.AR
{
    /// <summary>Drives the directional light intensity, color temperature, direction, and ambient harmonics from ARCore light estimation.</summary>
    public sealed class ARLightEstimationDriver : MonoBehaviour
    {
        [SerializeField] ARCameraManager _cameraManager;
        [SerializeField] Light _directionalLight;
        [SerializeField] float _minIntensity = 0.45f;
        [SerializeField] float _maxIntensity = 1.65f;
        [SerializeField] float _smoothing = 6f;

        float _targetIntensity = 1.1f;
        Color _targetColor = new Color(1f, 0.96f, 0.90f);
        Quaternion _targetRotation = Quaternion.Euler(48f, -28f, 0f);
        bool _hasLiveEstimate;

        /// <summary>Assigns ARCameraManager and directional scene light cleanly from setup scripts.</summary>
        public void Configure(ARCameraManager cameraManager, Light directionalLight)
        {
            _cameraManager = cameraManager;
            _directionalLight = directionalLight;
        }

        void OnEnable()
        {
            if (_cameraManager != null)
            {
                _cameraManager.requestedLightEstimation = LightEstimation.AmbientIntensity
                    | LightEstimation.AmbientColor
                    | LightEstimation.MainLightDirection
                    | LightEstimation.MainLightIntensity
                    | LightEstimation.AmbientSphericalHarmonics;
                _cameraManager.frameReceived += OnCameraFrameReceived;
            }
        }

        void OnDisable()
        {
            if (_cameraManager != null)
            {
                _cameraManager.frameReceived -= OnCameraFrameReceived;
            }
        }

        void Update()
        {
            if (!_hasLiveEstimate || _directionalLight == null)
            {
                return;
            }

            float t = Mathf.Clamp01(Time.unscaledDeltaTime * _smoothing);
            _directionalLight.intensity = Mathf.Lerp(_directionalLight.intensity, _targetIntensity, t);
            _directionalLight.color = Color.Lerp(_directionalLight.color, _targetColor, t);
            _directionalLight.transform.rotation = Quaternion.Slerp(_directionalLight.transform.rotation, _targetRotation, t);
        }

        void OnCameraFrameReceived(ARCameraFrameEventArgs args)
        {
            ARLightEstimationData le = args.lightEstimation;

            if (le.mainLightIntensityLumens.HasValue)
            {
                _targetIntensity = Mathf.Clamp(le.mainLightIntensityLumens.Value / 1000f, _minIntensity, _maxIntensity);
                _hasLiveEstimate = true;
            }
            else if (le.averageBrightness.HasValue)
            {
                _targetIntensity = Mathf.Clamp(le.averageBrightness.Value * 1.4f, _minIntensity, _maxIntensity);
                _hasLiveEstimate = true;
            }

            if (le.mainLightColor.HasValue)
            {
                _targetColor = le.mainLightColor.Value;
                _hasLiveEstimate = true;
            }
            else if (le.colorCorrection.HasValue)
            {
                _targetColor = le.colorCorrection.Value;
                _hasLiveEstimate = true;
            }
            else if (le.averageColorTemperature.HasValue)
            {
                _targetColor = Mathf.CorrelatedColorTemperatureToRGB(le.averageColorTemperature.Value);
                _hasLiveEstimate = true;
            }

            if (le.mainLightDirection.HasValue)
            {
                Vector3 dir = le.mainLightDirection.Value;
                if (dir.y > -0.25f)
                {
                    dir.y = -0.55f;
                }

                if (dir.sqrMagnitude > 1e-4f)
                {
                    _targetRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    _hasLiveEstimate = true;
                }
            }

            if (le.ambientSphericalHarmonics.HasValue)
            {
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientProbe = le.ambientSphericalHarmonics.Value;
            }
        }
    }
}

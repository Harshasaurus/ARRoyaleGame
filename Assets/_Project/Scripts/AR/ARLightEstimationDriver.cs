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
        [SerializeField] float _minIntensity = 1.15f;
        [SerializeField] float _maxIntensity = 1.90f;
        [SerializeField] float _smoothing = 6f;

        static readonly Color BaseSkyAmbient = new Color(0.86f, 0.90f, 0.96f);
        static readonly Color BaseEquatorAmbient = new Color(0.68f, 0.72f, 0.78f);
        static readonly Color BaseGroundAmbient = new Color(0.44f, 0.42f, 0.40f);

        const float AmbientUpdateIntervalSeconds = 0.15f;

        float _targetIntensity = 1.45f;
        float _targetAmbientScale = 1.0f;
        float _currentAmbientScale = 1.0f;
        Color _targetColor = new Color(1f, 0.97f, 0.92f);
        Quaternion _targetRotation = Quaternion.Euler(52f, -28f, 0f);
        bool _hasLiveEstimate;
        bool _dirtyEstimate;
        float _updateAccum;

        /// <summary>Assigns ARCameraManager and directional scene light cleanly from setup scripts.</summary>
        public void Configure(ARCameraManager cameraManager, Light directionalLight)
        {
            _cameraManager = cameraManager;
            _directionalLight = directionalLight;
        }

        void OnEnable()
        {
            ApplyAmbientLighting(1.0f);

            if (_cameraManager != null)
            {
                _cameraManager.requestedLightEstimation = LightEstimation.AmbientIntensity
                    | LightEstimation.AmbientColor
                    | LightEstimation.MainLightDirection
                    | LightEstimation.MainLightIntensity;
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
            if (!_hasLiveEstimate || !_dirtyEstimate || _directionalLight == null)
            {
                return;
            }

            _updateAccum += Time.unscaledDeltaTime;
            if (_updateAccum < AmbientUpdateIntervalSeconds)
            {
                return;
            }

            float stepDt = _updateAccum;
            _updateAccum = 0f;

            float t = Mathf.Clamp01(stepDt * _smoothing);
            _directionalLight.intensity = Mathf.Lerp(_directionalLight.intensity, _targetIntensity, t);
            _directionalLight.color = Color.Lerp(_directionalLight.color, _targetColor, t);
            _directionalLight.transform.rotation = Quaternion.Slerp(_directionalLight.transform.rotation, _targetRotation, t);

            if (Mathf.Abs(_currentAmbientScale - _targetAmbientScale) > 0.004f)
            {
                _currentAmbientScale = Mathf.Lerp(_currentAmbientScale, _targetAmbientScale, t);
                ApplyAmbientLighting(_currentAmbientScale);
            }

            bool converged =
                Mathf.Abs(_directionalLight.intensity - _targetIntensity) < 0.005f &&
                Mathf.Abs(_currentAmbientScale - _targetAmbientScale) <= 0.004f &&
                Quaternion.Angle(_directionalLight.transform.rotation, _targetRotation) < 0.25f;
            if (converged)
            {
                _dirtyEstimate = false;
            }
        }

        void OnCameraFrameReceived(ARCameraFrameEventArgs args)
        {
            ARLightEstimationData le = args.lightEstimation;

            if (le.mainLightIntensityLumens.HasValue)
            {
                float norm = le.mainLightIntensityLumens.Value / 1000f;
                _targetIntensity = Mathf.Clamp(0.95f + norm * 0.75f, _minIntensity, _maxIntensity);
                _targetAmbientScale = Mathf.Clamp(0.88f + norm * 0.28f, 0.88f, 1.25f);
                _hasLiveEstimate = true;
            }
            else if (le.averageBrightness.HasValue)
            {
                float b = le.averageBrightness.Value;
                _targetIntensity = Mathf.Clamp(0.95f + b * 1.10f, _minIntensity, _maxIntensity);
                _targetAmbientScale = Mathf.Clamp(0.88f + b * 0.45f, 0.88f, 1.25f);
                _hasLiveEstimate = true;
            }

            if (le.mainLightColor.HasValue)
            {
                _targetColor = LiftColorLuminance(le.mainLightColor.Value);
                _hasLiveEstimate = true;
            }
            else if (le.colorCorrection.HasValue)
            {
                _targetColor = LiftColorLuminance(le.colorCorrection.Value);
                _hasLiveEstimate = true;
            }
            else if (le.averageColorTemperature.HasValue)
            {
                _targetColor = LiftColorLuminance(Mathf.CorrelatedColorTemperatureToRGB(le.averageColorTemperature.Value));
                _hasLiveEstimate = true;
            }

            if (le.mainLightDirection.HasValue)
            {
                Vector3 dir = le.mainLightDirection.Value;
                if (dir.y > -0.58f)
                {
                    dir.y = -0.68f;
                }

                if (dir.sqrMagnitude > 1e-4f)
                {
                    _targetRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    _hasLiveEstimate = true;
                }
            }

            if (_hasLiveEstimate)
            {
                _dirtyEstimate = true;
            }
        }

        static Color LiftColorLuminance(Color raw)
        {
            float maxCh = Mathf.Max(raw.r, Mathf.Max(raw.g, raw.b));
            Color normalized = maxCh > 0.05f ? raw / maxCh : Color.white;
            return Color.Lerp(normalized, new Color(1f, 0.97f, 0.92f), 0.55f);
        }

        static void ApplyAmbientLighting(float scale)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.ambientSkyColor = BaseSkyAmbient * scale;
            RenderSettings.ambientEquatorColor = BaseEquatorAmbient * scale;
            RenderSettings.ambientGroundColor = BaseGroundAmbient * scale;
        }
    }
}

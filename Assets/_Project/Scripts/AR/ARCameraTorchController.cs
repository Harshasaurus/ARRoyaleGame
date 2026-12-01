using System;
using Lanefront.Core;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Lanefront.AR
{
    // ASSUMPTION: Uses AR Foundation XRCameraTorchMode on ARCameraManager so ARCore owns Camera2 cleanly without hardware contention.
    /// <summary>Controls the rear AR camera flashlight/torch safely via ARCameraManager.</summary>
    public sealed class ARCameraTorchController : MonoBehaviour, ITorchController
    {
        [SerializeField] ARCameraManager _cameraManager;

        bool _isTorchOn;

        public bool IsTorchOn => _isTorchOn;
        public event Action<bool> TorchStateChanged;

        public bool IsSupported
        {
            get
            {
                if (_cameraManager == null || _cameraManager.subsystem == null)
                {
                    return false;
                }

                try
                {
                    return _cameraManager.DoesCurrentCameraSupportTorch();
                }
                catch
                {
                    return false;
                }
            }
        }

        /// <summary>Assigns ARCameraManager cleanly from scene setup scripts.</summary>
        public void Configure(ARCameraManager cameraManager)
        {
            _cameraManager = cameraManager;
        }

        void OnDisable()
        {
            if (_isTorchOn)
            {
                SetTorchEnabled(false);
            }
        }

        /// <summary>Enables or disables rear camera torch mode if supported by the current AR device.</summary>
        public bool SetTorchEnabled(bool enabled)
        {
            if (!IsSupported)
            {
                if (_isTorchOn)
                {
                    _isTorchOn = false;
                    TorchStateChanged?.Invoke(false);
                }

                return false;
            }

            try
            {
                _cameraManager.requestedCameraTorchMode = enabled ? XRCameraTorchMode.On : XRCameraTorchMode.Off;
                _isTorchOn = enabled;
                TorchStateChanged?.Invoke(_isTorchOn);
                return true;
            }
            catch
            {
                _isTorchOn = false;
                TorchStateChanged?.Invoke(false);
                return false;
            }
        }

        /// <summary>Toggles camera flashlight state cleanly.</summary>
        public void ToggleTorch()
        {
            SetTorchEnabled(!_isTorchOn);
        }
    }
}

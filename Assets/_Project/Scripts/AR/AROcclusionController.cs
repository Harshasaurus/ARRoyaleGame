using Lanefront.Core;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Lanefront.AR
{
    // ASSUMPTION: Toggles ARCore Fastest environment depth occlusion with human segmentation disabled for clean tabletop miniature silhouettes.
    /// <summary>Manages AR environment depth occlusion settings cleanly via ISettingsService preferences.</summary>
    public sealed class AROcclusionController : MonoBehaviour, IArEnvironmentController
    {
        [SerializeField] AROcclusionManager _occlusionManager;

        /// <summary>Assigns AROcclusionManager cleanly from scene setup scripts.</summary>
        public void Configure(AROcclusionManager occlusionManager)
        {
            _occlusionManager = occlusionManager;
        }

        /// <summary>Enables or disables ARCore environment depth occlusion safely when hardware-supported.</summary>
        public void SetOcclusionEnabled(bool enabled)
        {
            if (_occlusionManager == null)
            {
                return;
            }

            bool depthSupported = _occlusionManager.descriptor != null &&
                                  _occlusionManager.descriptor.environmentDepthImageSupported == Supported.Supported;
            bool enableDepth = enabled && depthSupported;

            // Keep _occlusionManager.enabled untouched to avoid AR Foundation OnDisable NRE when subsystem is uninitialized.
            _occlusionManager.requestedEnvironmentDepthMode = enableDepth
                ? EnvironmentDepthMode.Fastest
                : EnvironmentDepthMode.Disabled;
            _occlusionManager.requestedOcclusionPreferenceMode = enableDepth
                ? OcclusionPreferenceMode.PreferEnvironmentOcclusion
                : OcclusionPreferenceMode.NoOcclusion;
            _occlusionManager.requestedHumanStencilMode = HumanSegmentationStencilMode.Disabled;
            _occlusionManager.requestedHumanDepthMode = HumanSegmentationDepthMode.Disabled;
        }
    }
}

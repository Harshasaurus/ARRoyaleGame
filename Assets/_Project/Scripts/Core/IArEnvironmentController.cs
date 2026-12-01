using System;

namespace Lanefront.Core
{
    /// <summary>Dynamic runtime setting for AR environment depth occlusion cleanly decoupled from AR Foundation.</summary>
    public interface IArEnvironmentController
    {
        void SetOcclusionEnabled(bool enabled);
    }
}

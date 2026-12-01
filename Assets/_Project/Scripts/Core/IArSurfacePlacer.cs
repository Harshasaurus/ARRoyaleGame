using UnityEngine;

namespace Lanefront.Core
{
    /// <summary>Surface placement fallback contract bridging UI screen taps to AR plane raycasts cleanly.</summary>
    public interface IArSurfacePlacer
    {
        bool HasSurfaceCandidate { get; }
        bool LockedViaMarker { get; }
        bool TryPlaceAtScreenPoint(Vector2 screenPoint);
        bool TryAutoPlaceOnDetectedPlane();
    }
}

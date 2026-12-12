using UnityEngine;

namespace Lanefront.Core
{
    /// <summary>Surface placement contract supporting live AR area selection/repositioning and confirmed placement.</summary>
    public interface IArSurfacePlacer
    {
        bool HasSurfaceCandidate { get; }
        bool LockedViaMarker { get; }
        bool HasSelectedArea { get; }
        bool IsSelectedAreaPinned { get; }
        Pose SelectedAreaPose { get; }
        bool TrySelectAreaAtScreenPoint(Vector2 screenPoint);
        bool TryUpdateLiveAreaPreview();
        bool TryConfirmSelectedArea();
        bool TryPlaceAtScreenPoint(Vector2 screenPoint);
        bool TryAutoPlaceOnDetectedPlane();
    }
}

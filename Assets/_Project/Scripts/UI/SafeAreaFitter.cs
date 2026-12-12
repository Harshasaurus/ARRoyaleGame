using UnityEngine;

namespace Lanefront.UI
{
    /// <summary>Adjusts RectTransform anchors inside Screen.safeArea so notched mobile displays never clip edge HUD elements.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        Rect _lastSafeArea;
        Vector2Int _lastScreenSize;
        RectTransform _rt;

        void Awake()
        {
            _rt = GetComponent<RectTransform>();
            ApplySafeArea();
        }

        void OnEnable()
        {
            ApplySafeArea();
        }

        void OnRectTransformDimensionsChange()
        {
            ApplySafeArea();
        }

        /// <summary>Applies Screen.safeArea normalized anchors when running on non-trivial displays.</summary>
        public void ApplySafeArea()
        {
            if (_rt == null)
            {
                _rt = GetComponent<RectTransform>();
            }

            if (_rt == null || Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            Rect safe = Screen.safeArea;
            if (safe.width <= 0f || safe.height <= 0f)
            {
                return;
            }

            var screenSize = new Vector2Int(Screen.width, Screen.height);
            if (safe == _lastSafeArea && screenSize == _lastScreenSize)
            {
                return;
            }

            _lastSafeArea = safe;
            _lastScreenSize = screenSize;

            Vector2 minAnchor = safe.position;
            Vector2 maxAnchor = safe.position + safe.size;
            minAnchor.x /= Screen.width;
            minAnchor.y /= Screen.height;
            maxAnchor.x /= Screen.width;
            maxAnchor.y /= Screen.height;

            _rt.anchorMin = new Vector2(Mathf.Clamp01(minAnchor.x), Mathf.Clamp01(minAnchor.y));
            _rt.anchorMax = new Vector2(Mathf.Clamp01(maxAnchor.x), Mathf.Clamp01(maxAnchor.y));
        }
    }
}

using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Translucent deployment preview markers rendered over the hovered lane during card drag/select.</summary>
    public sealed class GhostPreviewView : MonoBehaviour
    {
        readonly Transform[] _markers = new Transform[3];
        readonly Renderer[] _renderers = new Renderer[3];
        MaterialPropertyBlock _block;
        bool _visible;
        bool _isValid;
        Color _activeColor;

        static readonly Color ValidColor = new Color(0.22f, 0.94f, 0.45f, 0.58f);
        static readonly Color InvalidColor = new Color(0.96f, 0.25f, 0.25f, 0.58f);

        /// <summary>Creates the translucent ghost preview pool under BattlefieldRoot.</summary>
        public static GhostPreviewView Create(Transform battlefieldRoot)
        {
            var root = new GameObject("GhostPreviewView");
            root.transform.SetParent(battlefieldRoot, false);
            var view = root.AddComponent<GhostPreviewView>();
            view.BuildMarkers();
            view.Hide();
            return view;
        }

        void BuildMarkers()
        {
            _block = new MaterialPropertyBlock();
            Material mat = MiniVisualMaterials.GetSharedTransparent();

            for (int i = 0; i < _markers.Length; i++)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = $"GhostMarker_{i}";
                Collider col = go.GetComponent<Collider>();
                if (col != null)
                {
                    Destroy(col);
                }

                go.transform.SetParent(transform, false);
                go.transform.localScale = new Vector3(0.72f, 0.16f, 0.72f);
                _markers[i] = go.transform;
                _renderers[i] = go.GetComponent<MeshRenderer>();
                _renderers[i].sharedMaterial = mat;
            }
        }

        /// <summary>Positions 1 or 3 preview rings along the lane in valid emerald or invalid crimson tint with subtle pulse.</summary>
        public void Show(BattlefieldMapper mapper, int lane, float s, int count, float spacing, bool isOwnerA, bool isValid)
        {
            if (!_visible)
            {
                gameObject.SetActive(true);
                _visible = true;
            }

            _isValid = isValid;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f);
            Color col = isValid ? ValidColor : InvalidColor;
            col.a = Mathf.Lerp(0.42f, 0.72f, pulse);
            _activeColor = col;

            float scalePulse = _isValid ? Mathf.Lerp(0.94f, 1.06f, pulse) : 1.0f;
            float bobY = 0.22f + pulse * 0.08f;

            int activeCount = Mathf.Clamp(count, 1, _markers.Length);
            float baseDir = isOwnerA ? -1f : 1f;

            for (int i = 0; i < _markers.Length; i++)
            {
                bool enable = i < activeCount;
                _markers[i].gameObject.SetActive(enable);
                if (enable)
                {
                    float markerS = Mathf.Clamp(s + baseDir * (i * spacing), 0.05f, mapper.LaneLength - 0.05f);
                    float groundH = mapper.SampleGroundHeightForLane(lane, markerS);
                    _markers[i].localPosition = mapper.SimToLocal(lane, markerS, groundH + bobY);
                    _markers[i].localScale = new Vector3(0.72f * scalePulse, 0.16f, 0.72f * scalePulse);
                    MiniVisualMaterials.SetRendererColor(_renderers[i], _block, _activeColor);
                }
            }
        }

        /// <summary>Hides the preview markers cleanly when selection cancels or card deploys.</summary>
        public void Hide()
        {
            if (!_visible && !gameObject.activeSelf)
            {
                return;
            }

            _visible = false;
            gameObject.SetActive(false);
        }
    }
}

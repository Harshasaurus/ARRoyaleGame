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

        /// <summary>Positions 1 or 3 preview rings along the lane in valid emerald or invalid crimson tint.</summary>
        public void Show(BattlefieldMapper mapper, int lane, float s, int count, float spacing, bool isOwnerA, bool isValid)
        {
            if (!_visible)
            {
                gameObject.SetActive(true);
                _visible = true;
            }

            Color col = isValid ? ValidColor : InvalidColor;
            int activeCount = Mathf.Clamp(count, 1, _markers.Length);
            float baseDir = isOwnerA ? -1f : 1f;

            for (int i = 0; i < _markers.Length; i++)
            {
                bool enable = i < activeCount;
                _markers[i].gameObject.SetActive(enable);
                if (enable)
                {
                    float markerS = Mathf.Clamp(s + baseDir * (i * spacing), 0.05f, mapper.LaneLength - 0.05f);
                    _markers[i].localPosition = mapper.SimToLocal(lane, markerS, 0.22f);
                    MiniVisualMaterials.SetRendererColor(_renderers[i], _block, col);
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

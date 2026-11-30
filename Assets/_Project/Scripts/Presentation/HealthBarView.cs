using UnityEngine;

namespace Lanefront.Presentation
{
    // ASSUMPTION: Uses billboarded world-space quads with MaterialPropertyBlock instead of per-unit Canvases to hold 0 B steady-state GC.
    /// <summary>Lightweight world-space billboarded health bar rendered without per-unit Canvas overhead.</summary>
    public sealed class HealthBarView : MonoBehaviour
    {
        const float FullWidth = 0.85f;
        const float FullHeight = 0.13f;

        Transform _fillTransform;
        Renderer _fillRenderer;
        Renderer _bgRenderer;
        MaterialPropertyBlock _block;
        Color _teamColor;
        float _lastRatio = -1f;
        bool _visible = true;

        /// <summary>Creates a pre-wired pooled HealthBarView child hierarchy.</summary>
        public static HealthBarView Create(Transform parent)
        {
            var root = new GameObject("HealthBar");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, 1.35f, 0f);

            var view = root.AddComponent<HealthBarView>();
            view.BuildQuads();
            return view;
        }

        void BuildQuads()
        {
            _block = new MaterialPropertyBlock();
            Material unlit = MiniVisualMaterials.GetSharedUnlit();

            GameObject bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bg.name = "Bg";
            DestroyCollider(bg);
            bg.transform.SetParent(transform, false);
            bg.transform.localScale = new Vector3(FullWidth + 0.08f, FullHeight + 0.06f, 1f);
            _bgRenderer = bg.GetComponent<MeshRenderer>();
            _bgRenderer.sharedMaterial = unlit;
            MiniVisualMaterials.SetRendererColor(_bgRenderer, _block, new Color(0.05f, 0.09f, 0.14f, 0.92f));

            GameObject fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fill.name = "Fill";
            DestroyCollider(fill);
            fill.transform.SetParent(transform, false);
            fill.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            fill.transform.localScale = new Vector3(FullWidth, FullHeight, 1f);
            _fillTransform = fill.transform;
            _fillRenderer = fill.GetComponent<MeshRenderer>();
            _fillRenderer.sharedMaterial = unlit;
        }

        /// <summary>Configures bar tint once when rented for a team.</summary>
        public void ConfigureTeam(Color teamColor)
        {
            _teamColor = teamColor;
            _lastRatio = -1f;
            MiniVisualMaterials.SetRendererColor(_fillRenderer, _block, _teamColor);
        }

        /// <summary>Sets health bar fraction in [0, 1] and billboards cleanly toward camera.</summary>
        public void UpdateBar(float hpRatio, Transform cameraTransform, bool showBar, float verticalSimOffset)
        {
            Vector3 p = transform.localPosition;
            p.y = verticalSimOffset;
            transform.localPosition = p;

            if (_visible != showBar)
            {
                _visible = showBar;
                gameObject.SetActive(showBar);
            }

            if (!showBar)
            {
                return;
            }

            float clamped = Mathf.Clamp01(hpRatio);
            if (Mathf.Abs(clamped - _lastRatio) > 0.002f)
            {
                _lastRatio = clamped;
                float w = Mathf.Max(0.001f, FullWidth * clamped);
                _fillTransform.localScale = new Vector3(w, FullHeight, 1f);
                _fillTransform.localPosition = new Vector3((w - FullWidth) * 0.5f, 0f, -0.01f);
            }

            if (cameraTransform != null)
            {
                transform.rotation = cameraTransform.rotation;
            }
        }

        static void DestroyCollider(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }
        }
    }
}

using Lanefront.Sim;
using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Renders a live real-world 3D arena footprint preview during AR scanning so players can select and confirm their table/floor area before locking.</summary>
    public sealed class ArPlacementPreviewView : MonoBehaviour
    {
        const float FootprintWidthSim = 14.56f;
        const float FootprintLengthSim = 22.04f;
        const float BorderThickness = 0.24f;
        const float CornerArmLen = 1.65f;

        static readonly Color LiveHoverFill = new Color(0.18f, 0.78f, 1.00f, 0.20f);
        static readonly Color LiveHoverFrame = new Color(0.28f, 0.90f, 1.00f, 0.88f);
        static readonly Color PinnedFill = new Color(0.18f, 0.96f, 0.52f, 0.26f);
        static readonly Color PinnedFrame = new Color(0.26f, 1.00f, 0.58f, 0.95f);
        static readonly Color NearSideAccent = new Color(0.22f, 0.62f, 1.00f, 0.92f);

        MaterialPropertyBlock _block;
        Renderer _fillRenderer;
        Renderer _riverRenderer;
        readonly System.Collections.Generic.List<Renderer> _frameRenderers = new System.Collections.Generic.List<Renderer>(16);
        bool _visible;

        /// <summary>Creates the AR area-selection footprint stage outside BattlefieldRoot so it renders while BattlefieldRoot awaits lock.</summary>
        public static ArPlacementPreviewView Create(in MatchRules rules)
        {
            var go = new GameObject("ArPlacementPreviewView");
            var view = go.AddComponent<ArPlacementPreviewView>();
            view.BuildVisual(in rules);
            view.gameObject.SetActive(false);
            return view;
        }

        void BuildVisual(in MatchRules rules)
        {
            _block = new MaterialPropertyBlock();
            float w = FootprintWidthSim;
            float l = Mathf.Max(FootprintLengthSim, rules.LaneLength + 5.5f);
            float halfW = w * 0.5f;
            float halfL = l * 0.5f;

            Material transparentMat = MiniVisualMaterials.GetSharedTransparent();
            Material unlitMat = MiniVisualMaterials.GetSharedUnlit();

            // Ground selection mat quad
            GameObject fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fill.name = "AreaFill";
            DestroyCol(fill);
            fill.transform.SetParent(transform, false);
            fill.transform.localPosition = new Vector3(0f, 0.015f, 0f);
            fill.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            fill.transform.localScale = new Vector3(w - 0.35f, l - 0.35f, 1f);
            _fillRenderer = fill.GetComponent<MeshRenderer>();
            _fillRenderer.sharedMaterial = transparentMat;
            _fillRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _fillRenderer.receiveShadows = false;

            // Center river divider strip so player sees left/right lane split orientation
            GameObject river = CreateStrip("RiverGuide", transform, new Vector3(0f, 0.025f, 0f), new Vector3(w - 0.45f, 0.02f, 0.52f), transparentMat);
            _riverRenderer = river.GetComponent<MeshRenderer>();

            // Crisp perimeter rails (South, North, West, East)
            AddFrameStrip("RailSouth", new Vector3(0f, 0.03f, -halfL), new Vector3(w, 0.05f, BorderThickness), unlitMat);
            AddFrameStrip("RailNorth", new Vector3(0f, 0.03f, halfL), new Vector3(w, 0.05f, BorderThickness), unlitMat);
            AddFrameStrip("RailWest", new Vector3(-halfW, 0.03f, 0f), new Vector3(BorderThickness, 0.05f, l), unlitMat);
            AddFrameStrip("RailEast", new Vector3(halfW, 0.03f, 0f), new Vector3(BorderThickness, 0.05f, l), unlitMat);

            // Bold L-shaped corner brackets for high-visibility sizing bounds
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    AddFrameStrip(
                        $"CornerX_{sx}_{sz}",
                        new Vector3(sx * (halfW - CornerArmLen * 0.5f), 0.045f, sz * halfL),
                        new Vector3(CornerArmLen, 0.07f, BorderThickness * 1.45f),
                        unlitMat);
                    AddFrameStrip(
                        $"CornerZ_{sx}_{sz}",
                        new Vector3(sx * halfW, 0.045f, sz * (halfL - CornerArmLen * 0.5f)),
                        new Vector3(BorderThickness * 1.45f, 0.07f, CornerArmLen),
                        unlitMat);
                }
            }

            // Near-side chevron indicator showing which end faces the player's home side
            GameObject chevL = CreateStrip("PlayerArrowL", transform, new Vector3(-0.72f, 0.04f, -halfL + 1.35f), new Vector3(1.55f, 0.06f, 0.30f), unlitMat);
            chevL.transform.localRotation = Quaternion.Euler(0f, -35f, 0f);
            MiniVisualMaterials.SetRendererColor(chevL.GetComponent<MeshRenderer>(), _block, NearSideAccent);

            GameObject chevR = CreateStrip("PlayerArrowR", transform, new Vector3(0.72f, 0.04f, -halfL + 1.35f), new Vector3(1.55f, 0.06f, 0.30f), unlitMat);
            chevR.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
            MiniVisualMaterials.SetRendererColor(chevR.GetComponent<MeshRenderer>(), _block, NearSideAccent);
        }

        /// <summary>Updates visibility, real-world pose, scale, and live-hover vs pinned visual feedback.</summary>
        public void SetAreaPreview(bool visible, Pose pose, float renderScale, bool pinned, float timeSeconds)
        {
            if (_visible != visible)
            {
                _visible = visible;
                gameObject.SetActive(visible);
            }

            if (!visible)
            {
                return;
            }

            transform.SetPositionAndRotation(pose.position, pose.rotation);
            transform.localScale = Vector3.one * Mathf.Clamp(renderScale, 0.025f, 0.12f);

            float pulse = 0.85f + 0.15f * Mathf.Sin(timeSeconds * (pinned ? 3.5f : 6.0f));
            Color fillCol = pinned ? PinnedFill : LiveHoverFill;
            fillCol.a *= pulse;
            Color frameCol = pinned ? PinnedFrame : LiveHoverFrame;

            if (_fillRenderer != null)
            {
                MiniVisualMaterials.SetRendererColor(_fillRenderer, _block, fillCol);
            }

            if (_riverRenderer != null)
            {
                Color riverCol = frameCol;
                riverCol.a = pinned ? 0.55f : 0.40f;
                MiniVisualMaterials.SetRendererColor(_riverRenderer, _block, riverCol);
            }

            for (int i = 0; i < _frameRenderers.Count; i++)
            {
                if (_frameRenderers[i] != null)
                {
                    MiniVisualMaterials.SetRendererColor(_frameRenderers[i], _block, frameCol);
                }
            }
        }

        void AddFrameStrip(string stripName, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = CreateStrip(stripName, transform, localPos, scale, mat);
            _frameRenderers.Add(go.GetComponent<MeshRenderer>());
        }

        static GameObject CreateStrip(string stripName, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = stripName;
            DestroyCol(go);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            MeshRenderer r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        static void DestroyCol(GameObject go)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null)
            {
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }
        }
    }
}

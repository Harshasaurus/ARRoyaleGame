using Lanefront.Sim;
using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Tabletop diorama board mesh, river/bridges, BattlefieldInput plane, and interactive lane deploy highlights.</summary>
    public sealed class ArenaBoardView : MonoBehaviour
    {
        readonly Renderer[] _deployHighlightRenderers = new Renderer[3];
        readonly Renderer[] _rimRenderers = new Renderer[4];
        GameObject _opaqueSurfaceRoot;
        MaterialPropertyBlock _block;
        BoxCollider _inputCollider;

        Color _baseWoodTint;
        bool _highlightActive;
        int _hoveredLane = -1;
        bool _hoveredValid;
        float _laneLength = 16f;
        byte _localPlayerSlot;
        float _baseZoneMin = 1f;
        float _baseZoneMax = 6f;
        int _rightLaneIndex = 1;
        bool _pocketLeftOpen;
        bool _pocketRightOpen;

        static readonly Color IdleZoneColor = new Color(0.18f, 0.62f, 1.0f, 0.20f);
        static readonly Color ValidZoneColor = new Color(0.22f, 0.94f, 0.45f, 0.44f);
        static readonly Color InvalidZoneColor = new Color(0.95f, 0.24f, 0.24f, 0.40f);
        static readonly Color SurgeRimColor = new Color(0.714f, 0.424f, 1.0f, 1f); // #B66CFF

        public BoxCollider InputCollider => _inputCollider;

        /// <summary>Generates the complete miniature tabletop arena under BattlefieldRoot.</summary>
        public static ArenaBoardView Create(Transform battlefieldRoot, in MatchRules rules, byte localPlayerSlot)
        {
            var boardGo = new GameObject("ArenaBoardView");
            boardGo.transform.SetParent(battlefieldRoot, false);
            var view = boardGo.AddComponent<ArenaBoardView>();
            view.BuildBoard(in rules, localPlayerSlot);
            return view;
        }

        void BuildBoard(in MatchRules rules, byte localPlayerSlot)
        {
            _block = new MaterialPropertyBlock();
            _baseWoodTint = MiniVisualMaterials.WoodColor;
            _laneLength = rules.LaneLength;
            _localPlayerSlot = localPlayerSlot;
            _baseZoneMin = localPlayerSlot == SimConstants.OwnerA ? rules.DeployZoneMinA : rules.DeployZoneMinB;
            _baseZoneMax = localPlayerSlot == SimConstants.OwnerA ? rules.DeployZoneMaxA : rules.DeployZoneMaxB;
            _rightLaneIndex = Mathf.Max(1, rules.LaneCount - 1);
            _pocketLeftOpen = false;
            _pocketRightOpen = false;

            Material opaqueLit = MiniVisualMaterials.GetSharedOpaqueLit();
            Material grassLit = MiniVisualMaterials.GetSharedCheckeredGrassLit();
            Material transparent = MiniVisualMaterials.GetSharedTransparent();

            float length = rules.LaneLength;
            float spacing = rules.LaneSpacing;
            float boardWidth = rules.LaneCount * spacing + 2.2f;
            float boardLength = length + 2.6f;

            _opaqueSurfaceRoot = new GameObject("OpaqueSurfaceRoot");
            _opaqueSurfaceRoot.transform.SetParent(transform, false);

            // Wooden diorama base slab (hidden cleanly in AR BattleMat pass-through mode)
            CreateBox("WoodenFrame", _opaqueSurfaceRoot.transform, new Vector3(0f, -0.18f, 0f), new Vector3(boardWidth, 0.36f, boardLength), opaqueLit, _baseWoodTint);

            // Checkered grass top bed
            CreateBox("GrassSurface", _opaqueSurfaceRoot.transform, new Vector3(0f, -0.02f, 0f), new Vector3(boardWidth - 0.8f, 0.06f, boardLength - 0.8f), grassLit, MiniVisualMaterials.GrassColor);

            // Three stone lanes from A base (s=0) to B base (s=16)
            float centerLane = (rules.LaneCount - 1) * 0.5f;
            for (int lane = 0; lane < rules.LaneCount; lane++)
            {
                float x = (lane - centerLane) * spacing;
                CreateBox($"StoneLane_{lane}", _opaqueSurfaceRoot.transform, new Vector3(x, 0.01f, 0f), new Vector3(1.55f, 0.03f, length), opaqueLit, MiniVisualMaterials.StoneColor);

                // Timber bridge over river (kept visible in both Flat & AR modes for clear spatial grounding)
                CreateBox($"Bridge_{lane}", transform, new Vector3(x, 0.045f, 0f), new Vector3(1.75f, 0.06f, 2.2f), opaqueLit, Color.Lerp(_baseWoodTint, Color.white, 0.16f));
            }

            // Center River across s = 7..9 (local Z = -1..+1)
            CreateBox("River", _opaqueSurfaceRoot.transform, new Vector3(0f, 0.018f, 0f), new Vector3(boardWidth - 0.9f, 0.022f, 2.0f), opaqueLit, MiniVisualMaterials.RiverColor);

            // Subtle wooden rim rails visible in both Flat & AR modes and pulsed during Surge
            float halfW = boardWidth * 0.5f - 0.14f;
            float halfL = boardLength * 0.5f - 0.14f;
            _rimRenderers[0] = CreateBox("RimSouth", transform, new Vector3(0f, 0.05f, -halfL), new Vector3(boardWidth, 0.10f, 0.28f), opaqueLit, _baseWoodTint).GetComponent<MeshRenderer>();
            _rimRenderers[1] = CreateBox("RimNorth", transform, new Vector3(0f, 0.05f, halfL), new Vector3(boardWidth, 0.10f, 0.28f), opaqueLit, _baseWoodTint).GetComponent<MeshRenderer>();
            _rimRenderers[2] = CreateBox("RimWest", transform, new Vector3(-halfW, 0.05f, 0f), new Vector3(0.28f, 0.10f, boardLength), opaqueLit, _baseWoodTint).GetComponent<MeshRenderer>();
            _rimRenderers[3] = CreateBox("RimEast", transform, new Vector3(halfW, 0.05f, 0f), new Vector3(0.28f, 0.10f, boardLength), opaqueLit, _baseWoodTint).GetComponent<MeshRenderer>();

            // Input raycast plane matching full arena extent
            var inputPlaneGo = new GameObject("BattlefieldInput");
            inputPlaneGo.transform.SetParent(transform, false);
            inputPlaneGo.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            _inputCollider = inputPlaneGo.AddComponent<BoxCollider>();
            _inputCollider.size = new Vector3(boardWidth - 0.4f, 0.05f, length + 0.6f);

            // Lane deploy zone highlight quads for the local player's side
            float zoneMin = localPlayerSlot == SimConstants.OwnerA ? rules.DeployZoneMinA : rules.DeployZoneMinB;
            float zoneMax = localPlayerSlot == SimConstants.OwnerA ? rules.DeployZoneMaxA : rules.DeployZoneMaxB;
            float zoneCenterS = (zoneMin + zoneMax) * 0.5f;
            float zoneSpan = Mathf.Max(0.5f, zoneMax - zoneMin);
            float zoneLocalZ = zoneCenterS - length * 0.5f;

            for (int lane = 0; lane < rules.LaneCount; lane++)
            {
                float x = (lane - centerLane) * spacing;
                GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = $"DeployHighlight_Lane{lane}";
                SafeDestroyCollider(quad);

                quad.transform.SetParent(transform, false);
                quad.transform.localPosition = new Vector3(x, 0.06f, zoneLocalZ);
                quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                quad.transform.localScale = new Vector3(1.65f, zoneSpan, 1f);

                Renderer r = quad.GetComponent<MeshRenderer>();
                r.sharedMaterial = transparent;
                _deployHighlightRenderers[lane] = r;
                quad.SetActive(false);
            }
        }

        /// <summary>Updates Left/Right lane deploy highlight quads dynamically when Pocket Deploy unlocks.</summary>
        public void UpdatePocketDeployState(bool openLeftLane, bool openRightLane)
        {
            if (_pocketLeftOpen == openLeftLane && _pocketRightOpen == openRightLane)
            {
                return;
            }

            _pocketLeftOpen = openLeftLane;
            _pocketRightOpen = openRightLane;
            ApplyLaneZoneGeometry(0, openLeftLane);
            ApplyLaneZoneGeometry(_rightLaneIndex, openRightLane);
        }

        void ApplyLaneZoneGeometry(int lane, bool pocketOpen)
        {
            Renderer r = lane >= 0 && lane < _deployHighlightRenderers.Length ? _deployHighlightRenderers[lane] : null;
            if (r == null)
            {
                return;
            }

            float minS = _baseZoneMin;
            float maxS = _baseZoneMax;
            if (pocketOpen)
            {
                if (_localPlayerSlot == SimConstants.OwnerA)
                {
                    maxS = Mathf.Min(_laneLength - 0.5f, _baseZoneMax + SimConstants.PocketDeployExtensionS);
                }
                else
                {
                    minS = Mathf.Max(0.5f, _baseZoneMin - SimConstants.PocketDeployExtensionS);
                }
            }

            float centerS = (minS + maxS) * 0.5f;
            float span = Mathf.Max(0.5f, maxS - minS);
            Vector3 p = r.transform.localPosition;
            r.transform.localPosition = new Vector3(p.x, p.y, centerS - _laneLength * 0.5f);
            r.transform.localScale = new Vector3(1.65f, span, 1f);
        }

        /// <summary>Updates deploy-zone lane highlights when a card is selected/dragged or idle.</summary>
        public void SetDeployHighlight(bool active, int hoveredLane, bool isValidDrop)
        {
            if (_highlightActive == active && _hoveredLane == hoveredLane && _hoveredValid == isValidDrop)
            {
                return;
            }

            _highlightActive = active;
            _hoveredLane = hoveredLane;
            _hoveredValid = isValidDrop;

            for (int lane = 0; lane < _deployHighlightRenderers.Length; lane++)
            {
                Renderer r = _deployHighlightRenderers[lane];
                if (r == null)
                {
                    continue;
                }

                r.gameObject.SetActive(active);
                if (!active)
                {
                    continue;
                }

                Color c = lane == hoveredLane ? (isValidDrop ? ValidZoneColor : InvalidZoneColor) : IdleZoneColor;
                MiniVisualMaterials.SetRendererColor(r, _block, c);
            }
        }

        /// <summary>Hides opaque tabletop slabs in AR BattleMat pass-through mode so the physical mat shows beneath 3D pieces.</summary>
        public void SetArMatPassthrough(bool enabled)
        {
            if (_opaqueSurfaceRoot != null)
            {
                _opaqueSurfaceRoot.SetActive(!enabled);
            }
        }

        /// <summary>Pulses board wood rim gently purple during final-minute Surge or Sudden Death.</summary>
        public void UpdateSurgeEffect(bool surgeActive, float timeSeconds)
        {
            Color target = surgeActive
                ? Color.Lerp(_baseWoodTint, SurgeRimColor, 0.25f + 0.25f * Mathf.Sin(timeSeconds * 4.5f))
                : _baseWoodTint;

            for (int i = 0; i < _rimRenderers.Length; i++)
            {
                if (_rimRenderers[i] != null)
                {
                    MiniVisualMaterials.SetRendererColor(_rimRenderers[i], _block, target);
                }
            }
        }

        GameObject CreateBox(string objName, Transform parent, Vector3 localPos, Vector3 scale, Material mat, Color color)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = objName;
            SafeDestroyCollider(go);

            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            MiniVisualMaterials.SetRendererColor(r, _block, color);
            return go;
        }

        static void SafeDestroyCollider(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(col);
            }
            else
            {
                DestroyImmediate(col);
            }
        }
    }
}

using Lanefront.Sim;
using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Tabletop diorama board mesh, river/bridges, BattlefieldInput plane, and interactive lane deploy highlights.</summary>
    public sealed class ArenaBoardView : MonoBehaviour
    {
        const float HexScale = 0.625f;
        const float HexDx = 2.0f * HexScale;
        static readonly float HexDz = 1.7320508f * HexScale;

        readonly Renderer[] _deployHighlightRenderers = new Renderer[3];
        readonly System.Collections.Generic.List<Renderer> _rimRenderers = new System.Collections.Generic.List<Renderer>(64);
        readonly System.Collections.Generic.Dictionary<string, GameObject> _prefabCache = new System.Collections.Generic.Dictionary<string, GameObject>(32);
        readonly System.Collections.Generic.List<Mesh> _runtimeMeshes = new System.Collections.Generic.List<Mesh>(16);
        GameObject _opaqueSurfaceRoot;
        MaterialPropertyBlock _block;
        BoxCollider _inputCollider;
        Material _arenaHexMat;

        Color _baseWoodTint;
        Color _rimRestTint = Color.white;
        bool _usesHexLevel;
        bool _highlightActive;
        bool _wasSurgeActive;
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
            _arenaHexMat = MiniVisualMaterials.GetSharedArenaHexLit();

            float length = rules.LaneLength;
            float spacing = rules.LaneSpacing;
            float boardWidth = rules.LaneCount * spacing + 2.2f;
            float boardLength = length + 2.6f;

            _opaqueSurfaceRoot = new GameObject("OpaqueSurfaceRoot");
            _opaqueSurfaceRoot.transform.SetParent(transform, false);

            _usesHexLevel = LoadArenaPrefab("Arena/Tiles/hex_grass") != null;
            if (_usesHexLevel)
            {
                _rimRestTint = Color.white;
                BuildKayKitHexagonDiorama(in rules);
            }
            else
            {
                _rimRestTint = _baseWoodTint;
                BuildPrimitiveFallbackBoard(in rules, opaqueLit, grassLit, length, spacing, boardWidth, boardLength);
            }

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

            float centerLane = (rules.LaneCount - 1) * 0.5f;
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
                    maxS = Mathf.Min(_laneLength - 0.25f, _baseZoneMax + SimConstants.PocketDeployExtensionS);
                }
                else
                {
                    minS = Mathf.Max(0.25f, _baseZoneMin - SimConstants.PocketDeployExtensionS);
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

        /// <summary>Pulses board wood/wall rim gently purple during final-minute Surge or Sudden Death.</summary>
        public void UpdateSurgeEffect(bool surgeActive, float timeSeconds)
        {
            if (!surgeActive && !_wasSurgeActive)
            {
                return;
            }

            _wasSurgeActive = surgeActive;
            Color target = surgeActive
                ? Color.Lerp(_rimRestTint, SurgeRimColor, 0.25f + 0.25f * Mathf.Sin(timeSeconds * 4.5f))
                : _rimRestTint;

            for (int i = 0; i < _rimRenderers.Count; i++)
            {
                if (_rimRenderers[i] != null)
                {
                    MiniVisualMaterials.SetRendererColor(_rimRenderers[i], _block, target);
                }
            }
        }

        void OnDestroy()
        {
            for (int i = 0; i < _runtimeMeshes.Count; i++)
            {
                if (_runtimeMeshes[i] == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(_runtimeMeshes[i]);
                }
                else
                {
                    DestroyImmediate(_runtimeMeshes[i]);
                }
            }
            _runtimeMeshes.Clear();
        }

        void BuildKayKitHexagonDiorama(in MatchRules rules)
        {
            Color mossDeck = new Color(0.27f, 0.42f, 0.17f);
            Color riverUnderBed = new Color(0.16f, 0.28f, 0.36f);
            Color stoneBastion = new Color(0.55f, 0.58f, 0.63f);
            Color stoneCap = new Color(0.67f, 0.70f, 0.75f);

            // 0. Solid Sealed Tabletop Base Slab + River Channel Under-Bed (enclosed cleanly inside outer fortress walls)
            Transform trayRoot = new GameObject("TabletopFoundation").transform;
            trayRoot.SetParent(_opaqueSurfaceRoot.transform, false);
            CreateSolidBox("TabletopDeckSouth", trayRoot, new Vector3(0f, -0.33f, -5.66f), new Vector3(14.96f, 0.62f, 10.22f), mossDeck);
            CreateSolidBox("TabletopDeckNorth", trayRoot, new Vector3(0f, -0.33f, 5.66f), new Vector3(14.96f, 0.62f, 10.22f), mossDeck);
            CreateSolidBox("TabletopRiverBed", trayRoot, new Vector3(0f, -0.39f, 0f), new Vector3(14.96f, 0.50f, 1.30f), riverUnderBed);

            Transform groundRoot = new GameObject("HexGridTiles").transform;
            groundRoot.SetParent(_opaqueSurfaceRoot.transform, false);

            // 1. Hexagonal Grass & River Water Tiles (-9..+9 rows; odd grass rows use -6..+5 tucked inside walls to eliminate edge gaps)
            for (int r = -9; r <= 9; r++)
            {
                bool isOdd = Mathf.Abs(r % 2) == 1;
                int qMin = (r != 0 && isOdd) ? -6 : -5;
                int qMax = 5;
                for (int q = qMin; q <= qMax; q++)
                {
                    Vector3 pos = HexCoordToLocal(q, r);
                    if (r == 0)
                    {
                        SpawnArenaProp("Arena/Tiles/hex_water", groundRoot, pos, 0f, HexScale);
                        continue;
                    }

                    SpawnArenaProp("Arena/Tiles/hex_grass", groundRoot, pos, 0f, HexScale);
                }
            }

            // 2. Arched Stone-and-Timber Bridges across the river at Left (-2.5) and Right (+2.5) lanes (visible in Flat & AR)
            Transform bridgesRoot = new GameObject("BridgesGroup").transform;
            bridgesRoot.SetParent(transform, false);
            float centerLane = (rules.LaneCount - 1) * 0.5f;
            for (int lane = 0; lane < rules.LaneCount; lane++)
            {
                float lx = (lane - centerLane) * rules.LaneSpacing;
                GameObject bridge = SpawnArenaProp("Arena/Buildings/building_bridge_A", bridgesRoot, new Vector3(lx, 0.04f, 0f), 0f, 1.16f, 1.00f, 1.06f);
                if (bridge != null) bridge.name = $"Bridge_{lane}";
            }

            // 2b. High-contrast cobblestone lane pathways & Castle-to-Tower paths so lanes read crisply at tabletop scale
            BuildVisibleCobblestoneLanePaths(_opaqueSurfaceRoot.transform, in rules);

            // 3. Clean Open River Lined Symmetrically with Shoreline Plants, Pebbles & Grass Bridgehead Banners
            Transform riverProps = new GameObject("RiverShoreDetails").transform;
            riverProps.SetParent(_opaqueSurfaceRoot.transform, false);
            float[] shorePlantXs = { 0.00f, 1.25f, 3.75f, 5.00f, 6.38f };
            float[] shoreRockXs = { 0.62f, 4.38f, 5.62f, 6.18f };
            for (int sz = -1; sz <= 1; sz += 2)
            {
                for (int i = 0; i < shorePlantXs.Length; i++)
                {
                    float px = shorePlantXs[i];
                    if (px < 0.05f)
                    {
                        SpawnArenaProp("Arena/Nature/waterplant_A", riverProps, new Vector3(0f, -0.05f, sz * 0.48f), sz > 0 ? 180f : 0f, 1.00f);
                        continue;
                    }

                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        SpawnArenaProp("Arena/Nature/waterplant_A", riverProps, new Vector3(sx * px, -0.05f, sz * 0.47f), 45f * sx * sz, i == shorePlantXs.Length - 1 ? 1.12f : 0.98f);
                    }
                }

                for (int i = 0; i < shoreRockXs.Length; i++)
                {
                    float rx = shoreRockXs[i];
                    string rockRes = i == shoreRockXs.Length - 1 ? "Arena/Nature/rock_single_C" : "Arena/Nature/rock_single_A";
                    float rockScale = i == shoreRockXs.Length - 1 ? 0.72f : 0.85f;
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        SpawnArenaProp(rockRes, riverProps, new Vector3(sx * rx, -0.06f, sz * 0.45f), 30f * sx + 15f * sz, rockScale);
                    }
                }
            }
            for (int dir = -1; dir <= 1; dir += 2)
            {
                // Team bridgehead banners framing bridge entrances symmetrically on grass (center river stays clean blue)
                SpawnArenaProp("Arena/Props/flag_blue", riverProps, new Vector3(dir * 3.52f, 0f, -1.24f), 20f * dir, 1.25f);
                SpawnArenaProp("Arena/Props/flag_red", riverProps, new Vector3(dir * 3.52f, 0f, 1.24f), 180f - 20f * dir, 1.25f);
            }

            // 4. Symmetric Terraced Hills, Woods, Boulders & Paddock Fences along Left & Right Flanks
            Transform natureRoot = new GameObject("SideHillsAndNature").transform;
            natureRoot.SetParent(_opaqueSurfaceRoot.transform, false);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float hillYaw = sx < 0 ? 90f : -90f;
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    SpawnArenaProp("Arena/Nature/hills_A", natureRoot, new Vector3(sx * 5.35f, 0f, sz * 2.16f), hillYaw, 0.64f);
                    SpawnArenaProp("Arena/Nature/tree_single_A", natureRoot, new Vector3(sx * 4.95f, 0f, sz * 1.95f), 25f * sz, 0.72f);
                    SpawnArenaProp("Arena/Nature/trees_A_medium", natureRoot, new Vector3(sx * 5.45f, 0f, sz * 4.33f), 40f * sx, 0.66f);
                    SpawnArenaProp("Arena/Nature/tree_single_B", natureRoot, new Vector3(sx * 6.22f, 0f, sz * 3.25f), -30f * sx, 0.56f);
                    SpawnArenaProp("Arena/Nature/rock_single_A", natureRoot, new Vector3(sx * 6.18f, 0f, sz * 5.40f), 20f * sx, 0.90f);
                    SpawnArenaProp("Arena/Nature/hills_B", natureRoot, new Vector3(sx * 5.35f, 0f, sz * 6.50f), hillYaw, 0.60f);
                    SpawnArenaProp("Arena/Buildings/fence_wood_straight", natureRoot, new Vector3(sx * 4.40f, 0f, sz * 5.05f), 18f * sx * sz, 0.82f);
                    SpawnArenaProp("Arena/Nature/rock_single_C", natureRoot, new Vector3(sx * 4.48f, 0f, sz * 3.05f), 35f * sx, 0.88f);
                }
            }

            // 5. Symmetric Blue & Red Behind-Base Kingdom Villages (mirrored Market, Well, Cottages, Tents, Lumber & Flags)
            Transform villageRoot = new GameObject("CornerVillages").transform;
            villageRoot.SetParent(_opaqueSurfaceRoot.transform, false);
            for (int side = -1; side <= 1; side += 2)
            {
                bool isBlue = side < 0;
                string team = isBlue ? "blue" : "red";
                float rotBase = isBlue ? 0f : 180f;
                float s = side;

                // Left kingdom wing (Market, Well, Tent, Barrel, Trees)
                SpawnArenaProp($"Arena/Buildings/building_market_{team}", villageRoot, new Vector3(-4.35f, 0f, s * 8.40f), rotBase + 18f * s, 0.72f);
                SpawnArenaProp($"Arena/Buildings/building_well_{team}", villageRoot, new Vector3(-2.95f, 0f, s * 9.05f), rotBase + 12f * s, 0.86f);
                SpawnArenaProp("Arena/Props/tent", villageRoot, new Vector3(-2.02f, 0f, s * 9.00f), rotBase - 14f * s, 0.82f);
                SpawnArenaProp("Arena/Props/barrel", villageRoot, new Vector3(-3.62f, 0f, s * 9.10f), rotBase + 25f, 0.88f);
                SpawnArenaProp("Arena/Nature/trees_A_small", villageRoot, new Vector3(-5.55f, 0f, s * 8.10f), rotBase - 20f * s, 0.70f);

                // Right kingdom wing (Manor Home A & Cottage B cleanly aligned vertically, Lumber, Crate, Trees)
                SpawnArenaProp($"Arena/Buildings/building_home_A_{team}", villageRoot, new Vector3(4.25f, 0f, s * 8.45f), rotBase, 0.92f);
                SpawnArenaProp($"Arena/Buildings/building_home_B_{team}", villageRoot, new Vector3(2.75f, 0f, s * 9.02f), rotBase, 0.86f);
                SpawnArenaProp("Arena/Props/resource_lumber", villageRoot, new Vector3(5.05f, 0f, s * 9.15f), rotBase - 30f * s, 0.86f);
                SpawnArenaProp("Arena/Props/crate_A_small", villageRoot, new Vector3(1.92f, 0f, s * 9.05f), rotBase + 16f, 0.88f);
                SpawnArenaProp("Arena/Nature/trees_B_small", villageRoot, new Vector3(5.55f, 0f, s * 8.10f), rotBase + 20f * s, 0.70f);

                // King Castle courtyard banners
                SpawnArenaProp($"Arena/Props/flag_{team}", villageRoot, new Vector3(-1.14f, 0f, s * 9.18f), rotBase + 15f, 1.25f);
                SpawnArenaProp($"Arena/Props/flag_{team}", villageRoot, new Vector3(1.14f, 0f, s * 9.18f), rotBase - 15f, 1.25f);
            }

            // 6. Sealed Continuous Perimeter Fortress Walls & Corner Stone Bastions (tuck all outer hex edges cleanly inside walls)
            Transform wallRoot = new GameObject("PerimeterWalls").transform;
            wallRoot.SetParent(_opaqueSurfaceRoot.transform, false);
            const float wallScaleX = 0.68f;
            const float wallScaleY = 0.88f;
            const float sideWallX = 7.16f;
            const float endWallZ = 10.48f;
            const float wallY = -0.36f;

            for (int i = 0; i < 17; i++)
            {
                float wz = -10.00f + i * 1.25f;
                float sy = (i == 8) ? 0.72f : wallScaleY; // slightly stepped river bank parapet at z = 0 without leaving a gap
                SpawnArenaProp("Arena/Buildings/wall_straight", wallRoot, new Vector3(-sideWallX, wallY, wz), 90f, 0.65f, sy, 0.90f);
                SpawnArenaProp("Arena/Buildings/wall_straight", wallRoot, new Vector3(sideWallX, wallY, wz), -90f, 0.65f, sy, 0.90f);
            }
            for (int i = 0; i < 11; i++)
            {
                float wx = -6.50f + i * 1.30f;
                SpawnArenaProp("Arena/Buildings/wall_straight", wallRoot, new Vector3(wx, wallY, -endWallZ), 0f, wallScaleX, wallScaleY, 0.85f);
                SpawnArenaProp("Arena/Buildings/wall_straight", wallRoot, new Vector3(wx, wallY, endWallZ), 180f, wallScaleX, wallScaleY, 0.85f);
            }

            // Solid 2-tier corner stone bastions locking perpendicular walls together with zero corner gaps
            Transform bastionsRoot = new GameObject("CornerBastions").transform;
            bastionsRoot.SetParent(_opaqueSurfaceRoot.transform, false);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    float cx = sx * sideWallX;
                    float cz = sz * endWallZ;
                    CreateSolidBox("CornerBastionBase", bastionsRoot, new Vector3(cx, 0.02f, cz), new Vector3(0.96f, 1.32f, 0.96f), stoneBastion);
                    CreateSolidBox("CornerBastionCap", bastionsRoot, new Vector3(cx, 0.74f, cz), new Vector3(1.06f, 0.16f, 1.06f), stoneCap);
                }
            }

            // Static mesh combining pass: turns ~480 individual GameObjects/draw calls into ~12 batched static GPU meshes
            CombineStaticGroup(groundRoot, UnityEngine.Rendering.ShadowCastingMode.Off, true);
            CombineStaticGroup(riverProps, UnityEngine.Rendering.ShadowCastingMode.Off, true);
            CombineStaticGroup(natureRoot, UnityEngine.Rendering.ShadowCastingMode.On, true);
            CombineStaticGroup(villageRoot, UnityEngine.Rendering.ShadowCastingMode.On, true);
            CombineStaticGroup(bridgesRoot, UnityEngine.Rendering.ShadowCastingMode.On, true);
            CombineStaticGroup(trayRoot, UnityEngine.Rendering.ShadowCastingMode.Off, true);
            CombineStaticGroup(bastionsRoot, UnityEngine.Rendering.ShadowCastingMode.On, true);
            CombineStaticGroup(wallRoot, UnityEngine.Rendering.ShadowCastingMode.On, true);
            RegisterRimWall(wallRoot.gameObject);
        }

        void BuildPrimitiveFallbackBoard(in MatchRules rules, Material opaqueLit, Material grassLit, float length, float spacing, float boardWidth, float boardLength)
        {
            CreateBox("WoodenFrame", _opaqueSurfaceRoot.transform, new Vector3(0f, -0.18f, 0f), new Vector3(boardWidth, 0.36f, boardLength), opaqueLit, _baseWoodTint);
            CreateBox("GrassSurface", _opaqueSurfaceRoot.transform, new Vector3(0f, -0.02f, 0f), new Vector3(boardWidth - 0.8f, 0.06f, boardLength - 0.8f), grassLit, MiniVisualMaterials.GrassColor);

            float centerLane = (rules.LaneCount - 1) * 0.5f;
            for (int lane = 0; lane < rules.LaneCount; lane++)
            {
                float x = (lane - centerLane) * spacing;
                CreateBox($"StoneLane_{lane}", _opaqueSurfaceRoot.transform, new Vector3(x, 0.01f, 0f), new Vector3(1.55f, 0.03f, length), opaqueLit, MiniVisualMaterials.StoneColor);
                CreateBox($"Bridge_{lane}", transform, new Vector3(x, 0.045f, 0f), new Vector3(1.75f, 0.06f, 2.2f), opaqueLit, Color.Lerp(_baseWoodTint, Color.white, 0.16f));
            }

            CreateBox("River", _opaqueSurfaceRoot.transform, new Vector3(0f, 0.018f, 0f), new Vector3(boardWidth - 0.9f, 0.022f, 2.0f), opaqueLit, MiniVisualMaterials.RiverColor);

            float halfW = boardWidth * 0.5f - 0.14f;
            float halfL = boardLength * 0.5f - 0.14f;
            _rimRenderers.Add(CreateBox("RimSouth", transform, new Vector3(0f, 0.05f, -halfL), new Vector3(boardWidth, 0.10f, 0.28f), opaqueLit, _baseWoodTint).GetComponent<MeshRenderer>());
            _rimRenderers.Add(CreateBox("RimNorth", transform, new Vector3(0f, 0.05f, halfL), new Vector3(boardWidth, 0.10f, 0.28f), opaqueLit, _baseWoodTint).GetComponent<MeshRenderer>());
            _rimRenderers.Add(CreateBox("RimWest", transform, new Vector3(-halfW, 0.05f, 0f), new Vector3(0.28f, 0.10f, boardLength), opaqueLit, _baseWoodTint).GetComponent<MeshRenderer>());
            _rimRenderers.Add(CreateBox("RimEast", transform, new Vector3(halfW, 0.05f, 0f), new Vector3(0.28f, 0.10f, boardLength), opaqueLit, _baseWoodTint).GetComponent<MeshRenderer>());
        }

        static Vector3 HexCoordToLocal(int q, int r)
        {
            float oddShift = (Mathf.Abs(r % 2) == 1) ? 0.5f : 0f;
            return new Vector3((q + oddShift) * HexDx, 0f, r * HexDz);
        }

        static void ResolveRoadTile(int q, int r, out string tileRes, out float yawDeg)
        {
            if (r >= -5 && r <= 5 && (q == -2 || q == 2))
            {
                tileRes = "Arena/Tiles/hex_road_B";
                yawDeg = (Mathf.Abs(r % 2) == 0) ? 120f : 300f;
                return;
            }

            if (r == -6 && q == -2) { tileRes = "Arena/Tiles/hex_road_B"; yawDeg = 120f; return; }
            if (r == -6 && q == 2)  { tileRes = "Arena/Tiles/hex_road_B"; yawDeg = 300f; return; }
            if (r == -7 && q == -2) { tileRes = "Arena/Tiles/hex_road_A"; yawDeg = 120f; return; }
            if (r == -7 && q == 1)  { tileRes = "Arena/Tiles/hex_road_A"; yawDeg = 60f;  return; }
            if (r == -8 && q == -1) { tileRes = "Arena/Tiles/hex_road_B"; yawDeg = 60f;  return; }
            if (r == -8 && q == 1)  { tileRes = "Arena/Tiles/hex_road_B"; yawDeg = 0f;   return; }
            if (r == -8 && q == 0)  { tileRes = "Arena/Tiles/hex_road_A"; yawDeg = 0f;   return; }

            if (r == 6 && q == -2)  { tileRes = "Arena/Tiles/hex_road_B"; yawDeg = 120f; return; }
            if (r == 6 && q == 2)   { tileRes = "Arena/Tiles/hex_road_B"; yawDeg = 300f; return; }
            if (r == 7 && q == -2)  { tileRes = "Arena/Tiles/hex_road_A"; yawDeg = 60f;  return; }
            if (r == 7 && q == 1)   { tileRes = "Arena/Tiles/hex_road_A"; yawDeg = 120f; return; }
            if (r == 8 && q == -1)  { tileRes = "Arena/Tiles/hex_road_B"; yawDeg = 180f; return; }
            if (r == 8 && q == 1)   { tileRes = "Arena/Tiles/hex_road_B"; yawDeg = 240f; return; }
            if (r == 8 && q == 0)   { tileRes = "Arena/Tiles/hex_road_A"; yawDeg = 0f;   return; }

            tileRes = "Arena/Tiles/hex_grass";
            yawDeg = 0f;
        }

        GameObject LoadArenaPrefab(string resourcePath)
        {
            if (!_prefabCache.TryGetValue(resourcePath, out GameObject prefab))
            {
                prefab = Resources.Load<GameObject>(resourcePath);
                _prefabCache[resourcePath] = prefab;
            }
            return prefab;
        }

        GameObject SpawnArenaProp(string resourcePath, Transform parent, Vector3 localPos, float yawDeg, float uniformScale)
        {
            return SpawnArenaProp(resourcePath, parent, localPos, yawDeg, uniformScale, uniformScale, uniformScale);
        }

        GameObject SpawnArenaProp(string resourcePath, Transform parent, Vector3 localPos, float yawDeg, float sx, float sy, float sz)
        {
            GameObject prefab = LoadArenaPrefab(resourcePath);
            if (prefab == null)
            {
                return null;
            }

            GameObject go = Instantiate(prefab, parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.transform.localScale = new Vector3(sx, sy, sz);

            MeshRenderer[] rends = go.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                rends[i].sharedMaterial = _arenaHexMat;
            }

            return go;
        }

        void CombineStaticGroup(Transform groupRoot, UnityEngine.Rendering.ShadowCastingMode shadowMode, bool receiveShadows)
        {
            if (groupRoot == null)
            {
                return;
            }

            MeshFilter[] filters = groupRoot.GetComponentsInChildren<MeshFilter>(true);
            if (filters.Length <= 1)
            {
                for (int i = 0; i < filters.Length; i++)
                {
                    Renderer r = filters[i].GetComponent<Renderer>();
                    if (r != null)
                    {
                        r.shadowCastingMode = shadowMode;
                        r.receiveShadows = receiveShadows;
                    }
                }
                return;
            }

            Matrix4x4 rootInv = groupRoot.worldToLocalMatrix;
            var buckets = new System.Collections.Generic.Dictionary<Material, System.Collections.Generic.List<CombineInstance>>(8);
            var combinedSourceNodes = new System.Collections.Generic.List<GameObject>(filters.Length);
            bool anyUnreadable = false;

            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                Mesh m = mf != null ? mf.sharedMesh : null;
                MeshRenderer mr = mf != null ? mf.GetComponent<MeshRenderer>() : null;
                if (m == null || mr == null || mr.sharedMaterial == null)
                {
                    continue;
                }

                if (!m.isReadable)
                {
                    anyUnreadable = true;
                    mr.shadowCastingMode = shadowMode;
                    mr.receiveShadows = receiveShadows;
                    continue;
                }

                if (!buckets.TryGetValue(mr.sharedMaterial, out var list))
                {
                    list = new System.Collections.Generic.List<CombineInstance>(32);
                    buckets[mr.sharedMaterial] = list;
                }

                list.Add(new CombineInstance
                {
                    mesh = m,
                    transform = rootInv * mf.transform.localToWorldMatrix,
                    subMeshIndex = 0
                });
                combinedSourceNodes.Add(mf.gameObject);
            }

            if (buckets.Count == 0)
            {
                return;
            }

            // Only destroy original child transforms after building combined meshes safely
            int batchIdx = 0;
            foreach (var kv in buckets)
            {
                var instances = kv.Value;
                int totalVerts = 0;
                for (int i = 0; i < instances.Count; i++)
                {
                    totalVerts += instances[i].mesh.vertexCount;
                }

                var combinedMesh = new Mesh
                {
                    name = $"{groupRoot.name}_Combined_{batchIdx++}",
                    indexFormat = totalVerts > 60000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16
                };
                combinedMesh.CombineMeshes(instances.ToArray(), true, true, false);
                combinedMesh.UploadMeshData(Application.isPlaying);
                _runtimeMeshes.Add(combinedMesh);

                var batchGo = new GameObject(combinedMesh.name);
                batchGo.transform.SetParent(groupRoot, false);
                var batchMf = batchGo.AddComponent<MeshFilter>();
                batchMf.sharedMesh = combinedMesh;
                var batchMr = batchGo.AddComponent<MeshRenderer>();
                batchMr.sharedMaterial = kv.Key;
                batchMr.shadowCastingMode = shadowMode;
                batchMr.receiveShadows = receiveShadows;
            }

            // Destroy combined leaf renderers/transforms; keep container clean when fully combined
            if (!anyUnreadable)
            {
                for (int i = groupRoot.childCount - 1; i >= 0; i--)
                {
                    GameObject child = groupRoot.GetChild(i).gameObject;
                    if (!child.name.StartsWith($"{groupRoot.name}_Combined_", System.StringComparison.Ordinal))
                    {
                        SafeDestroyGameObject(child);
                    }
                }
            }
            else
            {
                for (int i = 0; i < combinedSourceNodes.Count; i++)
                {
                    if (combinedSourceNodes[i] != null)
                    {
                        SafeDestroyGameObject(combinedSourceNodes[i]);
                    }
                }
            }
        }

        static void SafeDestroyGameObject(GameObject go)
        {
            if (go == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(go);
            }
            else
            {
                DestroyImmediate(go);
            }
        }

        void RegisterRimWall(GameObject wallGo)
        {
            if (wallGo == null)
            {
                return;
            }

            MeshRenderer[] rends = wallGo.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                _rimRenderers.Add(rends[i]);
            }
        }

        void BuildVisibleCobblestoneLanePaths(Transform parent, in MatchRules rules)
        {
            Transform pathRoot = new GameObject("VisibleLanePaths").transform;
            pathRoot.SetParent(parent, false);

            Material dummyMat = MiniVisualMaterials.GetSharedOpaqueLit();
            Color earthBed = new Color(0.56f, 0.46f, 0.34f);
            Color cobbleLight = new Color(0.80f, 0.76f, 0.68f);
            Color cobbleMid = new Color(0.67f, 0.63f, 0.56f);
            Color curbStone = new Color(0.54f, 0.52f, 0.48f);

            float centerLane = (rules.LaneCount - 1) * 0.5f;
            float sideZ = Mathf.Abs(rules.LaneLength * 0.5f - Mathf.Min(SimConstants.SideTowerOffsetS, rules.LaneLength * 0.25f));
            float kingZ = rules.LaneLength * 0.5f;

            for (int lane = 0; lane < rules.LaneCount; lane++)
            {
                float lx = (lane - centerLane) * rules.LaneSpacing;

                // South half (Tower -> South Bridge edge) & North half (North Bridge edge -> Enemy Tower)
                BuildCobbleSegment(pathRoot, dummyMat, lx, -sideZ + 0.52f, -1.06f, 1.24f, earthBed, cobbleLight, cobbleMid, curbStone);
                BuildCobbleSegment(pathRoot, dummyMat, lx, 1.06f, sideZ - 0.52f, 1.24f, earthBed, cobbleLight, cobbleMid, curbStone);

                // Angled King Castle <-> Side Tower connector cobble trails (South & North)
                BuildAngledCobbleTrail(pathRoot, dummyMat, new Vector3(0f, 0f, -kingZ), new Vector3(lx, 0f, -sideZ), earthBed, cobbleLight, cobbleMid);
                BuildAngledCobbleTrail(pathRoot, dummyMat, new Vector3(0f, 0f, kingZ), new Vector3(lx, 0f, sideZ), earthBed, cobbleLight, cobbleMid);
            }

            CombineStaticGroup(pathRoot, UnityEngine.Rendering.ShadowCastingMode.Off, true);
        }

        void BuildCobbleSegment(
            Transform parent,
            Material mat,
            float laneX,
            float zStart,
            float zEnd,
            float width,
            Color bedColor,
            Color cobbleLight,
            Color cobbleMid,
            Color curbColor)
        {
            float zCenter = (zStart + zEnd) * 0.5f;
            float span = Mathf.Abs(zEnd - zStart);
            CreateSolidBox("LaneEarthBed", parent, new Vector3(laneX, 0.005f, zCenter), new Vector3(width, 0.010f, span), bedColor);

            // Subtle stone curb rails along outer edge of lane path
            float curbX = width * 0.5f - 0.04f;
            CreateSolidBox("LaneCurbL", parent, new Vector3(laneX - curbX, 0.010f, zCenter), new Vector3(0.08f, 0.016f, span), curbColor);
            CreateSolidBox("LaneCurbR", parent, new Vector3(laneX + curbX, 0.010f, zCenter), new Vector3(0.08f, 0.016f, span), curbColor);

            // Staggered flagstone cobblestones along the lane path
            const float stepZ = 0.52f;
            int rows = Mathf.Max(2, Mathf.FloorToInt(span / stepZ));
            for (int i = 0; i < rows; i++)
            {
                float rz = Mathf.Lerp(zStart + 0.24f, zEnd - 0.24f, (i + 0.5f) / rows);
                bool alt = (i & 1) == 0;
                if (alt)
                {
                    CreateSolidBox("CobbleL", parent, new Vector3(laneX - 0.24f, 0.011f, rz), new Vector3(0.46f, 0.018f, 0.36f), cobbleLight);
                    CreateSolidBox("CobbleR", parent, new Vector3(laneX + 0.25f, 0.011f, rz + 0.04f), new Vector3(0.44f, 0.018f, 0.34f), cobbleMid);
                }
                else
                {
                    CreateSolidBox("CobbleC", parent, new Vector3(laneX, 0.011f, rz), new Vector3(0.52f, 0.018f, 0.36f), cobbleLight);
                    CreateSolidBox("CobbleSL", parent, new Vector3(laneX - 0.38f, 0.011f, rz - 0.03f), new Vector3(0.24f, 0.016f, 0.28f), cobbleMid);
                    CreateSolidBox("CobbleSR", parent, new Vector3(laneX + 0.38f, 0.011f, rz + 0.03f), new Vector3(0.24f, 0.016f, 0.28f), cobbleMid);
                }
            }
        }

        void BuildAngledCobbleTrail(Transform parent, Material mat, Vector3 from, Vector3 to, Color bedColor, Color cobbleLight, Color cobbleMid)
        {
            Vector3 delta = to - from;
            float dist = new Vector2(delta.x, delta.z).magnitude;
            if (dist < 0.5f)
            {
                return;
            }

            Vector3 mid = (from + to) * 0.5f;
            float yaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
            GameObject bed = CreateSolidBox("ApproachBed", parent, new Vector3(mid.x, 0.005f, mid.z), new Vector3(0.92f, 0.010f, dist * 0.78f), bedColor);
            bed.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            int steps = 5;
            for (int i = 1; i < steps; i++)
            {
                float t = (float)i / steps;
                Vector3 p = Vector3.Lerp(from, to, t);
                GameObject stone = CreateSolidBox("ApproachStone", parent, new Vector3(p.x, 0.011f, p.z), new Vector3(0.58f, 0.018f, 0.36f), (i & 1) == 0 ? cobbleLight : cobbleMid);
                stone.transform.localRotation = Quaternion.Euler(0f, yaw + ((i & 1) == 0 ? 6f : -6f), 0f);
            }
        }

        GameObject CreateSolidBox(string objName, Transform parent, Vector3 localPos, Vector3 scale, Color color)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = objName;
            SafeDestroyCollider(go);

            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = MiniVisualMaterials.GetSharedSolidLitVariant(color);
            return go;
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

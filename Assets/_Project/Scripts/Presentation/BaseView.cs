using Lanefront.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.Presentation
{
    /// <summary>Base structure and rotating turret view with world-space billboarded HP bar and damage states.</summary>
    public sealed class BaseView : MonoBehaviour
    {
        Transform _turretHead;
        Transform _visualGroup;
        Transform _kingCannonGroup;
        Transform _archerLeftPivot;
        Transform _archerRightPivot;
        Renderer _keepRenderer;
        Renderer _emblemRenderer;
        MaterialPropertyBlock _block;

        Canvas _worldCanvas;
        Image _hpFillImage;
        TMP_Text _hpLabel;

        Color _baseColor;
        Color _keepStoneRestColor;
        float _hitFlashTimer;
        float _impactShakeTimer;
        float _turretRecoil;
        int _lastIntHp = -1;
        float _lastRatio = -1f;

        bool _isKingTower = true;
        bool _isAwake = true;
        bool _collapsed;
        bool _usesKayKitMesh;
        float _turretAwakeY = 1.38f;
        float _turretSleepY = 1.22f;
        float _turretSideY = 1.00f;

        public byte Owner { get; private set; }
        public byte Lane { get; private set; }
        public bool IsKingTower => _isKingTower;
        public bool IsCollapsed => _collapsed;
        public Vector3 TurretMuzzleWorldPosition => _turretHead != null
            ? _turretHead.position + Vector3.up * (_isKingTower ? 0.08f : 0.28f * _turretHead.lossyScale.y)
            : transform.position;

        /// <summary>Builds a complete procedural BaseView (3000 HP King Keep or 1500 HP Lane Guard Tower) parented to BattlefieldRoot.</summary>
        public static BaseView Create(Transform battlefieldRoot, byte owner, Vector3 localPos, float baseRadiusSim, TMP_FontAsset font, byte lane = 1, bool isKingTower = true)
        {
            string tag = isKingTower ? "King" : (lane == 0 ? "Left" : "Right");
            var root = new GameObject($"{(owner == SimConstants.OwnerA ? "TowerA" : "TowerB")}_{tag}");
            root.transform.SetParent(battlefieldRoot, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = owner == SimConstants.OwnerA ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);

            var view = root.AddComponent<BaseView>();
            view.Owner = owner;
            view.Lane = lane;
            view._isKingTower = isKingTower;
            view._isAwake = true;
            view.BuildVisuals(baseRadiusSim, font);
            if (isKingTower)
            {
                view.SetKingAwake(false);
            }
            return view;
        }

        void BuildVisuals(float radiusSim, TMP_FontAsset font)
        {
            _block = new MaterialPropertyBlock();
            _baseColor = Owner == SimConstants.OwnerA ? MiniVisualMaterials.TeamAColor : MiniVisualMaterials.TeamBColor;
            Material mat = MiniVisualMaterials.GetSharedOpaqueLit();
            Color stoneLight = new Color(0.77f, 0.74f, 0.68f);
            Color stoneMid = new Color(0.60f, 0.58f, 0.55f);
            Color stoneDark = new Color(0.36f, 0.37f, 0.40f);
            Color oakWood = new Color(0.50f, 0.33f, 0.18f);
            Color darkIron = new Color(0.20f, 0.23f, 0.28f);
            Color goldCol = new Color(0.95f, 0.76f, 0.22f);
            _keepStoneRestColor = Color.Lerp(stoneLight, _baseColor, 0.14f);

            var groupGo = new GameObject("VisualGroup");
            groupGo.transform.SetParent(transform, false);
            _visualGroup = groupGo.transform;

            if (_isKingTower)
            {
                BuildKingTowerVisuals(radiusSim, mat, _keepStoneRestColor, stoneMid, stoneDark, oakWood, darkIron, goldCol);
            }
            else
            {
                BuildSideWatchtowerVisuals(radiusSim, mat, _keepStoneRestColor, stoneMid, stoneDark, oakWood, goldCol);
            }

            BuildWorldCanvas(font);
        }

        bool TryBuildKayKitModel(string resourcePath, float scale, Vector3 localOffset)
        {
            GameObject prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null)
            {
                return false;
            }

            GameObject instance = Instantiate(prefab, _visualGroup, false);
            instance.name = "KayKitStructure";
            instance.transform.localPosition = localOffset;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = new Vector3(scale, scale, scale);

            Material hexMat = MiniVisualMaterials.GetSharedArenaHexLit();
            MeshRenderer[] renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].sharedMaterial = hexMat;
                MiniVisualMaterials.SetRendererColor(renderers[i], _block, Color.white);
                if (_keepRenderer == null)
                {
                    _keepRenderer = renderers[i];
                }
            }

            _usesKayKitMesh = true;
            _keepStoneRestColor = Color.white;
            return _keepRenderer != null;
        }

        void BuildKingTowerVisuals(
            float radiusSim,
            Material mat,
            Color stoneWall,
            Color stoneTrim,
            Color stoneDark,
            Color oakWood,
            Color darkIron,
            Color goldCol)
        {
            string castleRes = Owner == SimConstants.OwnerA
                ? "Arena/Buildings/building_castle_blue"
                : "Arena/Buildings/building_castle_red";

            if (TryBuildKayKitModel(castleRes, 0.70f, Vector3.zero))
            {
                _turretAwakeY = 1.72f;
                _turretSleepY = 1.50f;

                var kayKingTurret = new GameObject("TurretHead");
                kayKingTurret.transform.SetParent(_visualGroup, false);
                kayKingTurret.transform.localPosition = new Vector3(0f, _turretSleepY, 0.18f);
                _turretHead = kayKingTurret.transform;

                var kayKingCannon = new GameObject("KingCannonGroup");
                kayKingCannon.transform.SetParent(_turretHead, false);
                _kingCannonGroup = kayKingCannon.transform;

                AddPart("CannonCarriage", PrimitiveType.Cube, _kingCannonGroup,
                    new Vector3(0f, 0.04f, 0f), new Vector3(0.42f, 0.18f, 0.44f), Quaternion.identity, mat, stoneDark);
                AddPart("CannonBarrel", PrimitiveType.Cylinder, _kingCannonGroup,
                    new Vector3(0f, 0.12f, 0.28f), new Vector3(0.20f, 0.34f, 0.20f), Quaternion.Euler(86f, 0f, 0f), mat, darkIron);
                AddPart("CannonMuzzleGold", PrimitiveType.Cylinder, _kingCannonGroup,
                    new Vector3(0f, 0.14f, 0.58f), new Vector3(0.24f, 0.05f, 0.24f), Quaternion.Euler(86f, 0f, 0f), mat, goldCol);
                return;
            }

            _turretAwakeY = 1.38f;
            _turretSleepY = 1.22f;
            float w = Mathf.Max(1.88f, radiusSim * 1.94f);
            float d = Mathf.Max(1.52f, radiusSim * 1.56f);

            // Stepped stone foundation plinth
            AddPart("KingPlinth", PrimitiveType.Cube, _visualGroup,
                new Vector3(0f, 0.09f, 0f), new Vector3(w + 0.30f, 0.18f, d + 0.28f), Quaternion.identity, mat, stoneDark);

            // Main masonry fortress keep
            _keepRenderer = AddPart("KingFortressBase", PrimitiveType.Cube, _visualGroup,
                new Vector3(0f, 0.58f, 0f), new Vector3(w, 0.84f, d), Quaternion.identity, mat, stoneWall);

            // Corbelled stone upper deck trim & oak platform
            AddPart("KingCornice", PrimitiveType.Cube, _visualGroup,
                new Vector3(0f, 1.04f, 0f), new Vector3(w + 0.16f, 0.10f, d + 0.16f), Quaternion.identity, mat, stoneTrim);
            AddPart("KingDeckFloor", PrimitiveType.Cube, _visualGroup,
                new Vector3(0f, 1.10f, 0f), new Vector3(w - 0.08f, 0.04f, d - 0.08f), Quaternion.identity, mat, oakWood);

            // Four cylindrical corner bastion turrets with team-colored bands & gold caps
            float bx = w * 0.48f;
            float bz = d * 0.47f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 pos = new Vector3(sx * bx, 0.62f, sz * bz);
                    AddPart($"KingCornerTurret_{sx}_{sz}", PrimitiveType.Cylinder, _visualGroup,
                        pos, new Vector3(0.42f, 0.62f, 0.42f), Quaternion.identity, mat, stoneTrim);
                    AddPart($"KingCornerBand_{sx}_{sz}", PrimitiveType.Cylinder, _visualGroup,
                        new Vector3(pos.x, 1.06f, pos.z), new Vector3(0.46f, 0.07f, 0.46f), Quaternion.identity, mat, _baseColor);
                    AddPart($"KingCornerCap_{sx}_{sz}", PrimitiveType.Cylinder, _visualGroup,
                        new Vector3(pos.x, 1.27f, pos.z), new Vector3(0.32f, 0.05f, 0.32f), Quaternion.identity, mat, goldCol);
                }
            }

            // Perimeter crenellated battlements
            BuildCrenellationRing(_visualGroup, mat, stoneWall, w + 0.08f, d + 0.08f, 1.18f, 0.20f, 0.16f, 3, 2);

            // Front arched gate, stone frame & royal tapestry banners
            float frontZ = d * 0.50f + 0.02f;
            AddPart("GateArchFrame", PrimitiveType.Cube, _visualGroup,
                new Vector3(0f, 0.38f, frontZ), new Vector3(0.62f, 0.56f, 0.08f), Quaternion.identity, mat, stoneDark);
            AddPart("GateDoorOak", PrimitiveType.Cube, _visualGroup,
                new Vector3(0f, 0.34f, frontZ + 0.025f), new Vector3(0.44f, 0.46f, 0.06f), Quaternion.identity, mat, oakWood);
            AddPart("GateHeaderGold", PrimitiveType.Cube, _visualGroup,
                new Vector3(0f, 0.68f, frontZ + 0.03f), new Vector3(0.56f, 0.07f, 0.08f), Quaternion.identity, mat, goldCol);

            // Flanking team banners on front & rear faces
            AddPart("KingBannerFrontL", PrimitiveType.Cube, _visualGroup,
                new Vector3(-w * 0.32f, 0.62f, frontZ + 0.01f), new Vector3(0.28f, 0.52f, 0.05f), Quaternion.identity, mat, _baseColor);
            AddPart("KingBannerFrontR", PrimitiveType.Cube, _visualGroup,
                new Vector3(w * 0.32f, 0.62f, frontZ + 0.01f), new Vector3(0.28f, 0.52f, 0.05f), Quaternion.identity, mat, _baseColor);
            _emblemRenderer = AddPart("KingRoyalShield", PrimitiveType.Cylinder, _visualGroup,
                new Vector3(0f, 0.86f, frontZ + 0.04f), new Vector3(0.38f, 0.05f, 0.38f), Quaternion.Euler(90f, 0f, 0f), mat, _baseColor);
            AddPart("KingRoyalShieldRim", PrimitiveType.Cylinder, _visualGroup,
                new Vector3(0f, 0.86f, frontZ + 0.03f), new Vector3(0.45f, 0.03f, 0.45f), Quaternion.Euler(90f, 0f, 0f), mat, goldCol);

            // Central Royal Pavilion Base & Rotating Crown Cannon Turret
            AddPart("KingCrownPedestal", PrimitiveType.Cylinder, _visualGroup,
                new Vector3(0f, 1.18f, 0f), new Vector3(0.92f, 0.09f, 0.92f), Quaternion.identity, mat, _baseColor);
            AddPart("KingCrownRing", PrimitiveType.Cylinder, _visualGroup,
                new Vector3(0f, 1.28f, 0f), new Vector3(0.98f, 0.05f, 0.98f), Quaternion.identity, mat, goldCol);
            for (int p = 0; p < 6; p++)
            {
                float ang = p * 60f * Mathf.Deg2Rad;
                Vector3 prongPos = new Vector3(Mathf.Cos(ang) * 0.38f, 1.40f, Mathf.Sin(ang) * 0.38f);
                AddPart($"CrownProng_{p}", PrimitiveType.Cube, _visualGroup,
                    prongPos, new Vector3(0.11f, 0.18f, 0.11f), Quaternion.Euler(0f, -p * 60f, 0f), mat, goldCol);
            }

            var turretGo = new GameObject("TurretHead");
            turretGo.transform.SetParent(_visualGroup, false);
            turretGo.transform.localPosition = new Vector3(0f, 1.28f, 0f);
            _turretHead = turretGo.transform;

            var cannonGo = new GameObject("KingCannonGroup");
            cannonGo.transform.SetParent(_turretHead, false);
            _kingCannonGroup = cannonGo.transform;

            AddPart("CannonCarriage", PrimitiveType.Cube, _kingCannonGroup,
                new Vector3(0f, 0.06f, 0f), new Vector3(0.52f, 0.24f, 0.54f), Quaternion.identity, mat, stoneDark);
            AddPart("CannonBarrel", PrimitiveType.Cylinder, _kingCannonGroup,
                new Vector3(0f, 0.14f, 0.34f), new Vector3(0.24f, 0.42f, 0.24f), Quaternion.Euler(86f, 0f, 0f), mat, darkIron);
            AddPart("CannonMuzzleGold", PrimitiveType.Cylinder, _kingCannonGroup,
                new Vector3(0f, 0.16f, 0.72f), new Vector3(0.28f, 0.06f, 0.28f), Quaternion.Euler(86f, 0f, 0f), mat, goldCol);
            AddPart("KingTurretCrownCap", PrimitiveType.Sphere, _kingCannonGroup,
                new Vector3(0f, 0.24f, -0.02f), new Vector3(0.54f, 0.32f, 0.54f), Quaternion.identity, mat, _baseColor);
            AddPart("KingTurretCrownFinial", PrimitiveType.Cylinder, _kingCannonGroup,
                new Vector3(0f, 0.44f, -0.02f), new Vector3(0.18f, 0.07f, 0.18f), Quaternion.identity, mat, goldCol);
        }

        void BuildSideWatchtowerVisuals(
            float radiusSim,
            Material mat,
            Color stoneWall,
            Color stoneTrim,
            Color stoneDark,
            Color oakWood,
            Color goldCol)
        {
            string towerRes = Owner == SimConstants.OwnerA
                ? "Arena/Buildings/building_tower_base_blue"
                : "Arena/Buildings/building_tower_base_red";

            if (TryBuildKayKitModel(towerRes, 0.92f, Vector3.zero))
            {
                _turretSideY = 1.38f;
                GameObject flagPrefab = Resources.Load<GameObject>(Owner == SimConstants.OwnerA ? "Arena/Props/flag_blue" : "Arena/Props/flag_red");
                if (flagPrefab != null)
                {
                    GameObject flag = Instantiate(flagPrefab, _visualGroup, false);
                    flag.name = "TowerFlag";
                    flag.transform.localPosition = new Vector3(-0.30f, 1.34f, -0.26f);
                    flag.transform.localScale = Vector3.one * 1.1f;
                    Material hexMat = MiniVisualMaterials.GetSharedArenaHexLit();
                    MeshRenderer[] flagRends = flag.GetComponentsInChildren<MeshRenderer>(true);
                    for (int i = 0; i < flagRends.Length; i++)
                    {
                        flagRends[i].sharedMaterial = hexMat;
                        MiniVisualMaterials.SetRendererColor(flagRends[i], _block, Color.white);
                    }
                }

                var kayTurret = new GameObject("TurretHead");
                kayTurret.transform.SetParent(_visualGroup, false);
                kayTurret.transform.localPosition = new Vector3(0f, _turretSideY, 0f);
                _turretHead = kayTurret.transform;

                _archerLeftPivot = AttachTowerArcher("TowerArcherLeft", _turretHead, new Vector3(-0.21f, 0.02f, 0.08f), 0.56f);
                _archerRightPivot = AttachTowerArcher("TowerArcherRight", _turretHead, new Vector3(0.21f, 0.02f, 0.08f), 0.56f);
                return;
            }

            _turretSideY = 1.00f;
            float w = radiusSim * 1.56f; // ~1.17 sim units at BaseRadius*0.75

            // Stepped ashlar foundation plinth
            AddPart("TowerPlinth", PrimitiveType.Cube, _visualGroup,
                new Vector3(0f, 0.07f, 0f), new Vector3(w + 0.24f, 0.14f, w + 0.24f), Quaternion.identity, mat, stoneDark);

            // Main square stone watchtower shaft
            _keepRenderer = AddPart("SideWatchtower", PrimitiveType.Cube, _visualGroup,
                new Vector3(0f, 0.51f, 0f), new Vector3(w, 0.74f, w), Quaternion.identity, mat, stoneWall);

            // Four corner stone buttress columns defining tower silhouette
            float bOff = w * 0.46f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    AddPart($"TowerButtress_{sx}_{sz}", PrimitiveType.Cube, _visualGroup,
                        new Vector3(sx * bOff, 0.51f, sz * bOff), new Vector3(0.20f, 0.78f, 0.20f), Quaternion.identity, mat, stoneTrim);
                }
            }

            // Corbelled stone upper gallery & timber archer deck floor
            float deckY = 0.94f;
            AddPart("TowerCorbel", PrimitiveType.Cube, _visualGroup,
                new Vector3(0f, 0.91f, 0f), new Vector3(w + 0.18f, 0.11f, w + 0.18f), Quaternion.identity, mat, stoneTrim);
            AddPart("TowerTeamTrimBand", PrimitiveType.Cube, _visualGroup,
                new Vector3(0f, 0.84f, 0f), new Vector3(w + 0.08f, 0.06f, w + 0.08f), Quaternion.identity, mat, _baseColor);
            AddPart("ArcherDeckFloor", PrimitiveType.Cube, _visualGroup,
                new Vector3(0f, deckY + 0.04f, 0f), new Vector3(w + 0.04f, 0.04f, w + 0.04f), Quaternion.identity, mat, oakWood);

            // Crenellated stone merlons around the top battlement rim
            BuildCrenellationRing(_visualGroup, mat, stoneWall, w + 0.10f, w + 0.10f, deckY + 0.14f, 0.18f, 0.18f, 1, 1);

            // Front heraldic shield & banner drape + slit arrow window
            float faceZ = w * 0.50f + 0.025f;
            AddPart("TowerBanner", PrimitiveType.Cube, _visualGroup,
                new Vector3(0f, 0.52f, faceZ), new Vector3(0.44f, 0.52f, 0.05f), Quaternion.identity, mat, _baseColor);
            AddPart("TowerBannerTrim", PrimitiveType.Cube, _visualGroup,
                new Vector3(0f, 0.26f, faceZ + 0.005f), new Vector3(0.46f, 0.06f, 0.05f), Quaternion.identity, mat, goldCol);
            _emblemRenderer = AddPart("ShieldEmblem", PrimitiveType.Cylinder, _visualGroup,
                new Vector3(0f, 0.64f, faceZ + 0.03f), new Vector3(0.32f, 0.04f, 0.32f), Quaternion.Euler(90f, 0f, 0f), mat, _baseColor);
            AddPart("ShieldEmblemRim", PrimitiveType.Cylinder, _visualGroup,
                new Vector3(0f, 0.64f, faceZ + 0.02f), new Vector3(0.38f, 0.025f, 0.38f), Quaternion.Euler(90f, 0f, 0f), mat, goldCol);

            // Arrow-slit windows on left & right stone flanks
            AddPart("ArrowSlitL", PrimitiveType.Cube, _visualGroup,
                new Vector3(-w * 0.505f, 0.56f, 0f), new Vector3(0.04f, 0.28f, 0.09f), Quaternion.identity, mat, stoneDark);
            AddPart("ArrowSlitR", PrimitiveType.Cube, _visualGroup,
                new Vector3(w * 0.505f, 0.56f, 0f), new Vector3(0.04f, 0.28f, 0.09f), Quaternion.identity, mat, stoneDark);

            // Rotating Archer Platform & 2 Guard Archers (Troop_1_Archer FBX) standing atop the tower deck
            float deckTopY = deckY + 0.06f;
            var turretGo = new GameObject("TurretHead");
            turretGo.transform.SetParent(_visualGroup, false);
            turretGo.transform.localPosition = new Vector3(0f, deckTopY, 0f);
            _turretHead = turretGo.transform;

            _archerLeftPivot = AttachTowerArcher("TowerArcherLeft", _turretHead, new Vector3(-0.23f, 0.04f, 0.04f), 0.65f);
            _archerRightPivot = AttachTowerArcher("TowerArcherRight", _turretHead, new Vector3(0.23f, 0.04f, 0.04f), 0.65f);
        }

        Transform AttachTowerArcher(string name, Transform parent, Vector3 localPos, float scale)
        {
            var pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = localPos;
            pivot.transform.localScale = Vector3.one * scale;
            UnitModelBuilder.BuildArchetypeModel(pivot.transform, 1, _baseColor, Color.white, _block, out _);
            return pivot.transform;
        }

        void BuildCrenellationRing(
            Transform parent,
            Material mat,
            Color stoneCol,
            float width,
            float depth,
            float centerY,
            float merlonHeight,
            float thickness,
            int midPerXSide,
            int midPerZSide)
        {
            float hx = width * 0.5f - thickness * 0.5f;
            float hz = depth * 0.5f - thickness * 0.5f;

            // 4 corner merlons
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    AddPart($"MerlonCorner_{sx}_{sz}", PrimitiveType.Cube, parent,
                        new Vector3(sx * hx, centerY, sz * hz),
                        new Vector3(thickness * 1.12f, merlonHeight, thickness * 1.12f),
                        Quaternion.identity, mat, stoneCol);
                }
            }

            // Mid merlons along Front & Back edges
            for (int i = 1; i <= midPerXSide; i++)
            {
                float t = (float)i / (midPerXSide + 1);
                float mx = Mathf.Lerp(-hx, hx, t);
                AddPart($"MerlonFront_{i}", PrimitiveType.Cube, parent,
                    new Vector3(mx, centerY, hz), new Vector3(thickness * 1.25f, merlonHeight * 0.92f, thickness), Quaternion.identity, mat, stoneCol);
                AddPart($"MerlonBack_{i}", PrimitiveType.Cube, parent,
                    new Vector3(mx, centerY, -hz), new Vector3(thickness * 1.25f, merlonHeight * 0.92f, thickness), Quaternion.identity, mat, stoneCol);
            }

            // Mid merlons along Left & Right edges
            for (int i = 1; i <= midPerZSide; i++)
            {
                float t = (float)i / (midPerZSide + 1);
                float mz = Mathf.Lerp(-hz, hz, t);
                AddPart($"MerlonLeft_{i}", PrimitiveType.Cube, parent,
                    new Vector3(-hx, centerY, mz), new Vector3(thickness, merlonHeight * 0.92f, thickness * 1.25f), Quaternion.identity, mat, stoneCol);
                AddPart($"MerlonRight_{i}", PrimitiveType.Cube, parent,
                    new Vector3(hx, centerY, mz), new Vector3(thickness, merlonHeight * 0.92f, thickness * 1.25f), Quaternion.identity, mat, stoneCol);
            }
        }

        Renderer AddPart(
            string partName,
            PrimitiveType primitive,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Quaternion localRot,
            Material mat,
            Color color)
        {
            GameObject go = GameObject.CreatePrimitive(primitive);
            go.name = partName;
            DestroyCol(go);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            Renderer r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            MiniVisualMaterials.SetRendererColor(r, _block, color);
            return r;
        }

        void BuildWorldCanvas(TMP_FontAsset font)
        {
            var canvasGo = new GameObject("BaseHpCanvas", typeof(RectTransform), typeof(Canvas));
            canvasGo.transform.SetParent(transform, false);
            float canvasY = _usesKayKitMesh
                ? (_isKingTower ? 3.05f : 2.34f)
                : (_isKingTower ? 2.24f : 1.94f);
            canvasGo.transform.localPosition = new Vector3(0f, canvasY, 0f);
            canvasGo.transform.localScale = Vector3.one * (_isKingTower ? 0.0135f : 0.012f);

            _worldCanvas = canvasGo.GetComponent<Canvas>();
            _worldCanvas.renderMode = RenderMode.WorldSpace;

            RectTransform rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(116f, 38f);

            var bgGo = new GameObject("Plate", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(rt, false);
            Image bgImg = bgGo.GetComponent<Image>();
            bgImg.color = new Color(0.06f, 0.10f, 0.16f, 0.86f);
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(rt, false);
            _hpFillImage = fillGo.GetComponent<Image>();
            _hpFillImage.color = _baseColor;
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(1f, 0.28f);
            fillRt.offsetMin = new Vector2(4f, 3f);
            fillRt.offsetMax = new Vector2(-4f, 0f);

            var textGo = new GameObject("HpText", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(rt, false);
            var tmp = textGo.GetComponent<TextMeshProUGUI>();
            if (font != null)
            {
                tmp.font = font;
                tmp.fontSharedMaterial = font.material;
            }
            tmp.fontSize = 23f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            RectTransform txtRt = textGo.GetComponent<RectTransform>();
            txtRt.anchorMin = new Vector2(0f, 0.28f);
            txtRt.anchorMax = new Vector2(1f, 1f);
            txtRt.offsetMin = new Vector2(3f, 0f);
            txtRt.offsetMax = new Vector2(-3f, -1f);
            _hpLabel = tmp;
        }

        /// <summary>Flashes crimson/white briefly and triggers tactile fortress micro-tremor on base impact.</summary>
        public void TriggerHitFlash()
        {
            _hitFlashTimer = 0.09f;
            _impactShakeTimer = 0.16f;
            MiniVisualMaterials.SetRendererColor(_keepRenderer, _block, new Color(1f, 0.45f, 0.45f));
        }

        /// <summary>Sets whether the middle King Tower turret is awakened and raised above battlements.</summary>
        public void SetKingAwake(bool awake)
        {
            if (!_isKingTower || _isAwake == awake)
            {
                return;
            }

            _isAwake = awake;
            if (_turretHead != null)
            {
                float targetY = awake ? _turretAwakeY : _turretSleepY;
                Vector3 cur = _turretHead.localPosition;
                _turretHead.localPosition = new Vector3(cur.x, targetY, _usesKayKitMesh ? 0.18f - _turretRecoil : -_turretRecoil);
                _turretHead.localScale = awake ? Vector3.one : new Vector3(0.95f, 0.90f, 0.95f);
            }
            if (_kingCannonGroup != null)
            {
                if (_usesKayKitMesh)
                {
                    _kingCannonGroup.gameObject.SetActive(awake);
                }
                else
                {
                    Transform barrel = _kingCannonGroup.Find("CannonBarrel");
                    Transform muzzle = _kingCannonGroup.Find("CannonMuzzleGold");
                    if (barrel != null) barrel.gameObject.SetActive(awake);
                    if (muzzle != null) muzzle.gameObject.SetActive(awake);
                }
            }
        }

        /// <summary>Updates base HP label, fill ratio, collapse ruins on destruction, recoil recovery, and billboards HP canvas. Returns true on the exact frame the tower collapses.</summary>
        public bool UpdateBase(float hp, float maxHp, float deltaTime, Transform cameraTransform)
        {
            float ratio = maxHp > 0f ? Mathf.Clamp01(hp / maxHp) : 0f;
            bool shouldCollapse = hp <= 0f;
            bool justCollapsed = false;
            if (_collapsed != shouldCollapse)
            {
                _collapsed = shouldCollapse;
                justCollapsed = shouldCollapse;
                if (_visualGroup != null)
                {
                    _visualGroup.localScale = shouldCollapse ? new Vector3(1f, 0.18f, 1f) : Vector3.one;
                }
                if (_worldCanvas != null)
                {
                    _worldCanvas.gameObject.SetActive(!shouldCollapse);
                }
            }

            if (_turretRecoil > 0f && _turretHead != null)
            {
                _turretRecoil = Mathf.Max(0f, _turretRecoil - deltaTime * 1.4f);
                float baseH = _isKingTower ? (_isAwake ? _turretAwakeY : _turretSleepY) : _turretSideY;
                float recoilZ = _isKingTower ? _turretRecoil : _turretRecoil * 0.25f;
                float baseZ = (_isKingTower && _usesKayKitMesh) ? 0.18f : 0f;
                _turretHead.localPosition = new Vector3(0f, baseH, baseZ - recoilZ);
                if (!_isKingTower)
                {
                    Quaternion kickRot = Quaternion.Euler(-_turretRecoil * 35f, 0f, 0f);
                    if (_archerLeftPivot != null) _archerLeftPivot.localRotation = kickRot;
                    if (_archerRightPivot != null) _archerRightPivot.localRotation = kickRot;
                }
            }
            else if (!_isKingTower && (_archerLeftPivot != null || _archerRightPivot != null))
            {
                if (_archerLeftPivot != null) _archerLeftPivot.localRotation = Quaternion.identity;
                if (_archerRightPivot != null) _archerRightPivot.localRotation = Quaternion.identity;
            }

            if (_visualGroup != null)
            {
                if (_impactShakeTimer > 0f)
                {
                    _impactShakeTimer = Mathf.Max(0f, _impactShakeTimer - deltaTime);
                    float amp = (_impactShakeTimer / 0.16f) * 0.14f;
                    float wave = Mathf.Sin(Time.time * 64f);
                    _visualGroup.localPosition = new Vector3(wave * amp, Mathf.Abs(wave) * amp * 0.35f, 0f);
                }
                else
                {
                    _visualGroup.localPosition = Vector3.zero;
                }
            }

            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer -= deltaTime;
                if (_hitFlashTimer <= 0f)
                {
                    ApplyDamageStateTint(ratio);
                }
            }
            else if (Mathf.Abs(ratio - _lastRatio) > 0.01f || ratio < 0.25f)
            {
                ApplyDamageStateTint(ratio);
            }

            _lastRatio = ratio;
            if (_hpFillImage != null)
            {
                _hpFillImage.rectTransform.anchorMax = new Vector2(Mathf.Max(0.01f, ratio), 0.28f);
            }

            int intHp = Mathf.Max(0, Mathf.CeilToInt(hp));
            if (intHp != _lastIntHp && _hpLabel != null)
            {
                _lastIntHp = intHp;
                _hpLabel.SetText("{0}", intHp);
            }

            if (_worldCanvas != null && cameraTransform != null)
            {
                _worldCanvas.transform.rotation = cameraTransform.rotation;
            }

            return justCollapsed;
        }

        /// <summary>Rotates turret head smoothly toward last attacked world target position and kicks turret barrel recoil.</summary>
        public void AimTurretToward(Vector3 worldTargetPos)
        {
            if (_turretHead == null)
            {
                return;
            }

            Vector3 dir = worldTargetPos - _turretHead.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 1e-5f)
            {
                _turretHead.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }

            _turretRecoil = _isKingTower ? 0.22f : 0.14f;
            float baseH = _isKingTower ? (_isAwake ? _turretAwakeY : _turretSleepY) : _turretSideY;
            float recoilZ = _isKingTower ? _turretRecoil : _turretRecoil * 0.25f;
            float baseZ = (_isKingTower && _usesKayKitMesh) ? 0.18f : 0f;
            _turretHead.localPosition = new Vector3(0f, baseH, baseZ - recoilZ);
        }

        void ApplyDamageStateTint(float ratio)
        {
            Color tint;
            if (_usesKayKitMesh)
            {
                tint = ratio < 0.20f
                    ? new Color(0.90f, 0.36f, 0.36f, 1f)
                    : (ratio < 0.50f
                        ? new Color(0.78f, 0.72f, 0.70f, 1f)
                        : Color.white);
            }
            else
            {
                tint = ratio < 0.20f
                    ? Color.Lerp(Color.red, Color.black, 0.45f)
                    : (ratio < 0.50f
                        ? Color.Lerp(_keepStoneRestColor, new Color(0.28f, 0.22f, 0.20f), 0.55f)
                        : _keepStoneRestColor);
            }

            MiniVisualMaterials.SetRendererColor(_keepRenderer, _block, tint);
        }

        static void DestroyCol(GameObject go)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(c);
                }
                else
                {
                    DestroyImmediate(c);
                }
            }
        }
    }
}

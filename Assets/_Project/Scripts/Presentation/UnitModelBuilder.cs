using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Articulated part transforms and material-zone slots produced by UnitModelBuilder.</summary>
    public struct UnitRigHandles
    {
        public Renderer[] PrimaryParts;
        public int PrimaryCount;
        public Renderer[] SecondaryParts;
        public int SecondaryCount;
        public Renderer[] AccentParts;
        public int AccentCount;

        public Transform Spine;
        public Transform Head;
        public Transform ArmLeft;
        public Transform ArmRight;
        public Transform SpecialPivot;

        public Quaternion RestArmLeftRot;
        public Quaternion RestArmRightRot;
        public Quaternion RestSpecialRot;
        public Vector3 RestArmLeftPos;
        public Vector3 RestArmRightPos;
        public Vector3 RestSpecialPos;

        public Animator Animator;
        public bool UsesTexturedMaterial;
        public GameObject MortarBlueRoot;
        public GameObject MortarRedRoot;
        public Transform MortarArmBlue;
        public Transform MortarArmRed;

        public float BasePadScale;
        public float HealthBarHeight;
    }

    /// <summary>Builds detailed multi-part procedural 3D tabletop miniatures for all 9 unit archetypes cleanly without rigged assets.</summary>
    public static class UnitModelBuilder
    {
        static readonly Color SteelColor = new Color(0.62f, 0.66f, 0.72f);
        static readonly Color DarkIronColor = new Color(0.24f, 0.27f, 0.32f);
        static readonly Color GoldTrimColor = new Color(0.95f, 0.76f, 0.24f);
        static readonly Color SkinWarmColor = new Color(0.92f, 0.76f, 0.62f);
        static readonly Color GoblinGreenColor = new Color(0.36f, 0.74f, 0.30f);
        static readonly Color LeatherColor = new Color(0.45f, 0.28f, 0.16f);
        static readonly Color OakWoodColor = new Color(0.52f, 0.34f, 0.19f);
        static readonly Color HealGlowColor = new Color(0.28f, 0.96f, 0.56f);
        static readonly Color EmberGlowColor = new Color(1.00f, 0.52f, 0.12f);
        static readonly Color FurColor = new Color(0.54f, 0.40f, 0.28f);

        static readonly string[] TroopResourcePaths =
        {
            "TroopModels/Troop_0_Footman",
            "TroopModels/Troop_1_Archer",
            "TroopModels/Troop_2_Swarm",
            "TroopModels/Troop_3_Bulwark",
            "TroopModels/Troop_4_Skyraider",
            "TroopModels/Troop_5_Mender",
            "TroopModels/Troop_6_Mortar_Blue",
            "TroopModels/Troop_7_Warlord",
            "TroopModels/Troop_8_Lancer"
        };

        const string MortarRedResourcePath = "TroopModels/Troop_6_Mortar_Red";

        static readonly float[] KayKitModelScales =
        {
            0.36f, // 0 Footman
            0.35f, // 1 Archer
            0.29f, // 2 Swarm
            0.42f, // 3 Bulwark
            0.28f, // 4 Skyraider
            0.35f, // 5 Mender
            0.82f, // 6 Mortar (with useFileScale=false -> 1 Blender unit = 1m)
            0.43f, // 7 Warlord
            0.37f  // 8 Lancer
        };

        static readonly float[] ArchetypePadScales =
        {
            0.48f, // 0 Footman
            0.44f, // 1 Archer
            0.36f, // 2 Swarm
            0.66f, // 3 Bulwark
            0.42f, // 4 Skyraider
            0.46f, // 5 Mender
            0.62f, // 6 Mortar
            0.68f, // 7 Warlord
            0.50f  // 8 Lancer
        };

        static readonly float[] ArchetypeHealthBarHeights =
        {
            1.05f, // 0 Footman
            1.02f, // 1 Archer
            0.78f, // 2 Swarm
            1.24f, // 3 Bulwark
            0.84f, // 4 Skyraider
            1.06f, // 5 Mender
            1.00f, // 6 Mortar
            1.32f, // 7 Warlord
            1.14f  // 8 Lancer
        };

        static readonly GameObject[] CachedFbxPrefabs = new GameObject[9];
        static GameObject _cachedMortarRedPrefab;
        static readonly RuntimeAnimatorController[] CachedAnimators = new RuntimeAnimatorController[9];

        /// <summary>Constructs the complete 3D miniature hierarchy for defId (0..8) beneath visualPivot.</summary>
        public static void BuildArchetypeModel(
            Transform visualPivot,
            byte defId,
            Color teamColor,
            Color unitTint,
            MaterialPropertyBlock block,
            out UnitRigHandles rig,
            byte owner = 255)
        {
            byte effectiveOwner = owner <= 1
                ? owner
                : (teamColor == MiniVisualMaterials.TeamBColor ? (byte)1 : (byte)0);

            rig = new UnitRigHandles
            {
                PrimaryParts = new Renderer[16],
                SecondaryParts = new Renderer[16],
                AccentParts = new Renderer[16],
                BasePadScale = 0.68f,
                HealthBarHeight = 1.45f
            };

            Material litMat = MiniVisualMaterials.GetSharedOpaqueLit();
            Color armorPrimary = Color.Lerp(unitTint, teamColor, 0.42f);
            Color clothAccent = Color.Lerp(teamColor, Color.white, 0.15f);

            if (TryBuildFromFbx(visualPivot, defId, effectiveOwner, litMat, block, armorPrimary, clothAccent, ref rig))
            {
                if (rig.ArmLeft != null) { rig.RestArmLeftPos = rig.ArmLeft.localPosition; rig.RestArmLeftRot = rig.ArmLeft.localRotation; }
                if (rig.ArmRight != null) { rig.RestArmRightPos = rig.ArmRight.localPosition; rig.RestArmRightRot = rig.ArmRight.localRotation; }
                if (rig.SpecialPivot != null) { rig.RestSpecialPos = rig.SpecialPivot.localPosition; rig.RestSpecialRot = rig.SpecialPivot.localRotation; }
                return;
            }

            var spineGo = new GameObject("Spine");
            spineGo.transform.SetParent(visualPivot, false);
            rig.Spine = spineGo.transform;

            switch (defId)
            {
                case 0: BuildFootman(ref rig, spineGo.transform, litMat, block, armorPrimary, clothAccent); break;
                case 1: BuildArcher(ref rig, spineGo.transform, litMat, block, armorPrimary, clothAccent); break;
                case 2: BuildSwarm(ref rig, spineGo.transform, litMat, block, armorPrimary, clothAccent); break;
                case 3: BuildBulwark(ref rig, spineGo.transform, litMat, block, armorPrimary, clothAccent); break;
                case 4: BuildSkyraider(ref rig, spineGo.transform, litMat, block, armorPrimary, clothAccent); break;
                case 5: BuildMender(ref rig, spineGo.transform, litMat, block, armorPrimary, clothAccent); break;
                case 6: BuildMortar(ref rig, spineGo.transform, litMat, block, armorPrimary, clothAccent); break;
                case 7: BuildWarlord(ref rig, spineGo.transform, litMat, block, armorPrimary, clothAccent); break;
                case 8:
                default: BuildLancer(ref rig, spineGo.transform, litMat, block, armorPrimary, clothAccent); break;
            }

            if (rig.ArmLeft != null) { rig.RestArmLeftPos = rig.ArmLeft.localPosition; rig.RestArmLeftRot = rig.ArmLeft.localRotation; }
            if (rig.ArmRight != null) { rig.RestArmRightPos = rig.ArmRight.localPosition; rig.RestArmRightRot = rig.ArmRight.localRotation; }
            if (rig.SpecialPivot != null) { rig.RestSpecialPos = rig.SpecialPivot.localPosition; rig.RestSpecialRot = rig.SpecialPivot.localRotation; }
        }

        // 0: Armored Knight Footman (helmet plume, steel cuirass, buckler shield, broadsword, cape)
        static void BuildFootman(ref UnitRigHandles rig, Transform root, Material mat, MaterialPropertyBlock block, Color primary, Color team)
        {
            rig.BasePadScale = 0.68f;
            rig.HealthBarHeight = 1.48f;

            // Boots + Greaves
            AddPart(root, "BootL", PrimitiveType.Cube, new Vector3(-0.10f, 0.09f, 0f), new Vector3(0.11f, 0.18f, 0.18f), Quaternion.identity, mat, block, DarkIronColor);
            AddPart(root, "BootR", PrimitiveType.Cube, new Vector3(0.10f, 0.09f, 0f), new Vector3(0.11f, 0.18f, 0.18f), Quaternion.identity, mat, block, DarkIronColor);
            // Torso Breastplate + Belt
            AddPrimary(ref rig, root, "Cuirass", PrimitiveType.Cylinder, new Vector3(0f, 0.38f, 0f), new Vector3(0.34f, 0.20f, 0.26f), Quaternion.identity, mat, block, SteelColor);
            AddSecondary(ref rig, root, "Tabard", PrimitiveType.Cube, new Vector3(0f, 0.34f, 0.03f), new Vector3(0.24f, 0.34f, 0.26f), Quaternion.identity, mat, block, team);
            AddPart(root, "Cape", PrimitiveType.Cube, new Vector3(0f, 0.34f, -0.17f), new Vector3(0.32f, 0.42f, 0.05f), Quaternion.Euler(10f, 0f, 0f), mat, block, team);
            // Shoulder Pauldrons
            AddSecondary(ref rig, root, "PauldronL", PrimitiveType.Sphere, new Vector3(-0.22f, 0.50f, 0f), new Vector3(0.18f, 0.16f, 0.20f), Quaternion.identity, mat, block, primary);
            AddSecondary(ref rig, root, "PauldronR", PrimitiveType.Sphere, new Vector3(0.22f, 0.50f, 0f), new Vector3(0.18f, 0.16f, 0.20f), Quaternion.identity, mat, block, primary);

            // Helmet + Visor + Crest Plume
            var head = MakePivot(root, "Head", new Vector3(0f, 0.68f, 0f));
            rig.Head = head;
            AddPart(head, "Helm", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.27f, 0.28f, 0.28f), Quaternion.identity, mat, block, SteelColor);
            AddPart(head, "Visor", PrimitiveType.Cube, new Vector3(0f, -0.02f, 0.12f), new Vector3(0.18f, 0.08f, 0.08f), Quaternion.identity, mat, block, DarkIronColor);
            AddAccent(ref rig, head, "Plume", PrimitiveType.Cube, new Vector3(0f, 0.16f, -0.04f), new Vector3(0.06f, 0.14f, 0.26f), Quaternion.Euler(-12f, 0f, 0f), mat, block, team);

            // Left Arm: Round Bossed Shield
            var armL = MakePivot(root, "ArmL", new Vector3(-0.26f, 0.40f, 0.10f));
            rig.ArmLeft = armL;
            AddAccent(ref rig, armL, "ShieldRim", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.06f), new Vector3(0.36f, 0.04f, 0.36f), Quaternion.Euler(85f, 0f, 0f), mat, block, team);
            AddPart(armL, "ShieldBoss", PrimitiveType.Sphere, new Vector3(0f, 0f, 0.10f), new Vector3(0.12f, 0.12f, 0.08f), Quaternion.identity, mat, block, GoldTrimColor);

            // Right Arm: Broadsword
            var armR = MakePivot(root, "ArmR", new Vector3(0.25f, 0.40f, 0.06f));
            rig.ArmRight = armR;
            AddPart(armR, "Hilt", PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0.10f), new Vector3(0.05f, 0.08f, 0.05f), Quaternion.Euler(70f, 0f, 0f), mat, block, GoldTrimColor);
            AddPart(armR, "Crossguard", PrimitiveType.Cube, new Vector3(0f, 0.05f, 0.15f), new Vector3(0.18f, 0.04f, 0.04f), Quaternion.identity, mat, block, GoldTrimColor);
            AddPart(armR, "Blade", PrimitiveType.Cube, new Vector3(0f, 0.22f, 0.22f), new Vector3(0.05f, 0.42f, 0.09f), Quaternion.Euler(22f, 0f, 0f), mat, block, SteelColor);
        }

        // 1: Elven Ranger Archer (hooded cowl, quiver of arrows, recurve bow, nimble boots)
        static void BuildArcher(ref UnitRigHandles rig, Transform root, Material mat, MaterialPropertyBlock block, Color primary, Color team)
        {
            rig.BasePadScale = 0.62f;
            rig.HealthBarHeight = 1.44f;

            AddPart(root, "BootL", PrimitiveType.Capsule, new Vector3(-0.08f, 0.12f, 0f), new Vector3(0.09f, 0.13f, 0.11f), Quaternion.identity, mat, block, LeatherColor);
            AddPart(root, "BootR", PrimitiveType.Capsule, new Vector3(0.08f, 0.12f, 0f), new Vector3(0.09f, 0.13f, 0.11f), Quaternion.identity, mat, block, LeatherColor);
            AddPrimary(ref rig, root, "Tunic", PrimitiveType.Cylinder, new Vector3(0f, 0.37f, 0f), new Vector3(0.26f, 0.21f, 0.22f), Quaternion.identity, mat, block, primary);
            AddSecondary(ref rig, root, "Cloak", PrimitiveType.Cube, new Vector3(0f, 0.36f, -0.14f), new Vector3(0.26f, 0.40f, 0.06f), Quaternion.Euler(14f, 0f, 0f), mat, block, team);
            AddPart(root, "Quiver", PrimitiveType.Cylinder, new Vector3(-0.10f, 0.46f, -0.18f), new Vector3(0.09f, 0.18f, 0.09f), Quaternion.Euler(-18f, 0f, -15f), mat, block, LeatherColor);

            var head = MakePivot(root, "Head", new Vector3(0f, 0.66f, 0f));
            rig.Head = head;
            AddPart(head, "Face", PrimitiveType.Sphere, new Vector3(0f, -0.01f, 0.03f), new Vector3(0.20f, 0.22f, 0.20f), Quaternion.identity, mat, block, SkinWarmColor);
            AddAccent(ref rig, head, "Hood", PrimitiveType.Sphere, new Vector3(0f, 0.03f, -0.02f), new Vector3(0.25f, 0.25f, 0.26f), Quaternion.identity, mat, block, team);
            AddAccent(ref rig, head, "HoodTip", PrimitiveType.Capsule, new Vector3(0f, 0.12f, -0.12f), new Vector3(0.11f, 0.12f, 0.11f), Quaternion.Euler(-55f, 0f, 0f), mat, block, team);

            // Bow Arm (Left forward)
            var armL = MakePivot(root, "ArmL", new Vector3(0.06f, 0.44f, 0.20f));
            rig.ArmLeft = armL;
            AddPart(armL, "BowUpper", PrimitiveType.Capsule, new Vector3(0f, 0.18f, 0.06f), new Vector3(0.045f, 0.20f, 0.045f), Quaternion.Euler(-22f, 0f, 0f), mat, block, OakWoodColor);
            AddPart(armL, "BowLower", PrimitiveType.Capsule, new Vector3(0f, -0.18f, 0.06f), new Vector3(0.045f, 0.20f, 0.045f), Quaternion.Euler(22f, 0f, 0f), mat, block, OakWoodColor);
            AddPart(armL, "NockedArrow", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.10f), new Vector3(0.025f, 0.22f, 0.025f), Quaternion.Euler(90f, 0f, 0f), mat, block, GoldTrimColor);
        }

        // 2: Goblin Swarm Raider (pointed ears, jagged twin daggers, hunched speedster)
        static void BuildSwarm(ref UnitRigHandles rig, Transform root, Material mat, MaterialPropertyBlock block, Color primary, Color team)
        {
            rig.BasePadScale = 0.50f;
            rig.HealthBarHeight = 1.05f;

            AddPart(root, "FootL", PrimitiveType.Cube, new Vector3(-0.08f, 0.06f, 0.03f), new Vector3(0.09f, 0.10f, 0.14f), Quaternion.identity, mat, block, GoblinGreenColor);
            AddPart(root, "FootR", PrimitiveType.Cube, new Vector3(0.08f, 0.06f, 0.03f), new Vector3(0.09f, 0.10f, 0.14f), Quaternion.identity, mat, block, GoblinGreenColor);
            AddPrimary(ref rig, root, "Body", PrimitiveType.Sphere, new Vector3(0f, 0.24f, 0f), new Vector3(0.24f, 0.26f, 0.22f), Quaternion.identity, mat, block, team);

            var head = MakePivot(root, "Head", new Vector3(0f, 0.42f, 0.07f));
            rig.Head = head;
            AddPart(head, "Cranium", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.21f, 0.19f, 0.21f), Quaternion.identity, mat, block, GoblinGreenColor);
            AddPart(head, "EarL", PrimitiveType.Capsule, new Vector3(-0.14f, 0.03f, -0.02f), new Vector3(0.05f, 0.10f, 0.04f), Quaternion.Euler(0f, 0f, 65f), mat, block, GoblinGreenColor);
            AddPart(head, "EarR", PrimitiveType.Capsule, new Vector3(0.14f, 0.03f, -0.02f), new Vector3(0.05f, 0.10f, 0.04f), Quaternion.Euler(0f, 0f, -65f), mat, block, GoblinGreenColor);
            AddPart(head, "Bandana", PrimitiveType.Cylinder, new Vector3(0f, 0.06f, 0f), new Vector3(0.21f, 0.04f, 0.21f), Quaternion.identity, mat, block, team);

            var armL = MakePivot(root, "ArmL", new Vector3(-0.16f, 0.26f, 0.08f));
            rig.ArmLeft = armL;
            AddPart(armL, "DaggerL", PrimitiveType.Cube, new Vector3(0f, 0.03f, 0.12f), new Vector3(0.03f, 0.06f, 0.22f), Quaternion.Euler(-12f, 0f, 0f), mat, block, SteelColor);

            var armR = MakePivot(root, "ArmR", new Vector3(0.16f, 0.26f, 0.08f));
            rig.ArmRight = armR;
            AddPart(armR, "DaggerR", PrimitiveType.Cube, new Vector3(0f, 0.03f, 0.12f), new Vector3(0.03f, 0.06f, 0.22f), Quaternion.Euler(-12f, 0f, 0f), mat, block, SteelColor);
        }

        // 3: Heavy Colossus Bulwark (massive armored torso, horned helm, huge tower shield, heavy siege mace)
        static void BuildBulwark(ref UnitRigHandles rig, Transform root, Material mat, MaterialPropertyBlock block, Color primary, Color team)
        {
            rig.BasePadScale = 0.94f;
            rig.HealthBarHeight = 1.75f;

            AddPart(root, "GreaveL", PrimitiveType.Cylinder, new Vector3(-0.16f, 0.14f, 0f), new Vector3(0.18f, 0.14f, 0.18f), Quaternion.identity, mat, block, DarkIronColor);
            AddPart(root, "GreaveR", PrimitiveType.Cylinder, new Vector3(0.16f, 0.14f, 0f), new Vector3(0.18f, 0.14f, 0.18f), Quaternion.identity, mat, block, DarkIronColor);
            AddPrimary(ref rig, root, "Chestplate", PrimitiveType.Cylinder, new Vector3(0f, 0.48f, -0.02f), new Vector3(0.54f, 0.26f, 0.42f), Quaternion.identity, mat, block, SteelColor);
            AddSecondary(ref rig, root, "PauldronL", PrimitiveType.Sphere, new Vector3(-0.34f, 0.64f, 0f), new Vector3(0.24f, 0.22f, 0.24f), Quaternion.identity, mat, block, team);
            AddSecondary(ref rig, root, "PauldronR", PrimitiveType.Sphere, new Vector3(0.34f, 0.64f, 0f), new Vector3(0.24f, 0.22f, 0.24f), Quaternion.identity, mat, block, team);

            var head = MakePivot(root, "Head", new Vector3(0f, 0.88f, 0f));
            rig.Head = head;
            AddPart(head, "GreatHelm", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.30f, 0.16f, 0.30f), Quaternion.identity, mat, block, DarkIronColor);
            AddPart(head, "BrowTrim", PrimitiveType.Cube, new Vector3(0f, 0.04f, 0.14f), new Vector3(0.24f, 0.06f, 0.06f), Quaternion.identity, mat, block, GoldTrimColor);

            // Colossal Front Tower Shield
            var armL = MakePivot(root, "ArmL", new Vector3(-0.08f, 0.46f, 0.30f));
            rig.ArmLeft = armL;
            AddAccent(ref rig, armL, "TowerShield", PrimitiveType.Cube, Vector3.zero, new Vector3(0.62f, 0.66f, 0.08f), Quaternion.identity, mat, block, team);
            AddPart(armL, "ShieldTrim", PrimitiveType.Cube, new Vector3(0f, 0f, 0.04f), new Vector3(0.66f, 0.12f, 0.04f), Quaternion.identity, mat, block, GoldTrimColor);

            // Studded Siege Mace
            var armR = MakePivot(root, "ArmR", new Vector3(0.38f, 0.48f, 0.08f));
            rig.ArmRight = armR;
            AddPart(armR, "Shaft", PrimitiveType.Cylinder, new Vector3(0f, 0.12f, 0.08f), new Vector3(0.06f, 0.24f, 0.06f), Quaternion.Euler(20f, 0f, 0f), mat, block, OakWoodColor);
            AddPart(armR, "MaceHead", PrimitiveType.Sphere, new Vector3(0f, 0.32f, 0.16f), new Vector3(0.22f, 0.22f, 0.22f), Quaternion.identity, mat, block, SteelColor);
        }

        // 4: Skyraider Winged Ace (glider fuselage rider + wide flapping feathered wings + aviator goggles + nose blaster)
        static void BuildSkyraider(ref UnitRigHandles rig, Transform root, Material mat, MaterialPropertyBlock block, Color primary, Color team)
        {
            rig.BasePadScale = 0.66f;
            rig.HealthBarHeight = 1.15f;

            AddPrimary(ref rig, root, "Fuselage", PrimitiveType.Capsule, new Vector3(0f, 0.24f, 0f), new Vector3(0.24f, 0.30f, 0.24f), Quaternion.Euler(85f, 0f, 0f), mat, block, primary);
            AddSecondary(ref rig, root, "TailFin", PrimitiveType.Cube, new Vector3(0f, 0.32f, -0.28f), new Vector3(0.05f, 0.20f, 0.16f), Quaternion.Euler(-20f, 0f, 0f), mat, block, team);

            var head = MakePivot(root, "Head", new Vector3(0f, 0.42f, 0.12f));
            rig.Head = head;
            AddPart(head, "AviatorCap", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.22f, 0.22f, 0.22f), Quaternion.identity, mat, block, LeatherColor);
            AddPart(head, "Goggles", PrimitiveType.Cube, new Vector3(0f, 0.02f, 0.10f), new Vector3(0.18f, 0.07f, 0.06f), Quaternion.identity, mat, block, GoldTrimColor);
            AddAccent(ref rig, head, "Scarf", PrimitiveType.Cube, new Vector3(0f, -0.06f, -0.18f), new Vector3(0.10f, 0.05f, 0.26f), Quaternion.Euler(10f, 0f, 0f), mat, block, team);

            var wingL = MakePivot(root, "ArmL", new Vector3(-0.14f, 0.28f, 0.02f));
            rig.ArmLeft = wingL;
            AddAccent(ref rig, wingL, "WingL", PrimitiveType.Cube, new Vector3(-0.28f, 0f, -0.04f), new Vector3(0.56f, 0.05f, 0.24f), Quaternion.Euler(0f, -12f, 0f), mat, block, team);
            AddPart(wingL, "StrutL", PrimitiveType.Cube, new Vector3(-0.26f, 0.03f, 0.08f), new Vector3(0.52f, 0.04f, 0.05f), Quaternion.Euler(0f, -12f, 0f), mat, block, GoldTrimColor);

            var wingR = MakePivot(root, "ArmR", new Vector3(0.14f, 0.28f, 0.02f));
            rig.ArmRight = wingR;
            AddAccent(ref rig, wingR, "WingR", PrimitiveType.Cube, new Vector3(0.28f, 0f, -0.04f), new Vector3(0.56f, 0.05f, 0.24f), Quaternion.Euler(0f, 12f, 0f), mat, block, team);
            AddPart(wingR, "StrutR", PrimitiveType.Cube, new Vector3(0.26f, 0.03f, 0.08f), new Vector3(0.52f, 0.04f, 0.05f), Quaternion.Euler(0f, 12f, 0f), mat, block, GoldTrimColor);
        }

        // 5: Mender Radiant Cleric (layered robes, spinning golden halo crest, emerald healing staff)
        static void BuildMender(ref UnitRigHandles rig, Transform root, Material mat, MaterialPropertyBlock block, Color primary, Color team)
        {
            rig.BasePadScale = 0.66f;
            rig.HealthBarHeight = 1.50f;

            AddPrimary(ref rig, root, "RobeLower", PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0f), new Vector3(0.38f, 0.22f, 0.38f), Quaternion.identity, mat, block, primary);
            AddSecondary(ref rig, root, "Mantle", PrimitiveType.Cylinder, new Vector3(0f, 0.44f, 0f), new Vector3(0.28f, 0.15f, 0.26f), Quaternion.identity, mat, block, team);
            AddPart(root, "Sash", PrimitiveType.Cube, new Vector3(0f, 0.36f, 0.14f), new Vector3(0.14f, 0.30f, 0.06f), Quaternion.identity, mat, block, GoldTrimColor);

            var head = MakePivot(root, "Head", new Vector3(0f, 0.68f, 0f));
            rig.Head = head;
            AddPart(head, "Face", PrimitiveType.Sphere, new Vector3(0f, 0f, 0.03f), new Vector3(0.21f, 0.22f, 0.21f), Quaternion.identity, mat, block, SkinWarmColor);
            AddAccent(ref rig, head, "Veil", PrimitiveType.Sphere, new Vector3(0f, 0.02f, -0.03f), new Vector3(0.25f, 0.25f, 0.25f), Quaternion.identity, mat, block, team);

            var halo = MakePivot(root, "SpecialPivot", new Vector3(0f, 0.96f, -0.04f));
            rig.SpecialPivot = halo;
            AddPart(halo, "HaloBarA", PrimitiveType.Cube, Vector3.zero, new Vector3(0.40f, 0.05f, 0.06f), Quaternion.identity, mat, block, GoldTrimColor);
            AddPart(halo, "HaloBarB", PrimitiveType.Cube, Vector3.zero, new Vector3(0.06f, 0.05f, 0.40f), Quaternion.identity, mat, block, GoldTrimColor);
            AddPart(halo, "HaloJewel", PrimitiveType.Sphere, new Vector3(0f, 0.04f, 0f), new Vector3(0.10f, 0.10f, 0.10f), Quaternion.identity, mat, block, HealGlowColor);

            var staffArm = MakePivot(root, "ArmR", new Vector3(0.22f, 0.40f, 0.12f));
            rig.ArmRight = staffArm;
            AddPart(staffArm, "StaffRod", PrimitiveType.Cylinder, new Vector3(0f, 0.08f, 0f), new Vector3(0.05f, 0.34f, 0.05f), Quaternion.identity, mat, block, GoldTrimColor);
            AddPart(staffArm, "HealOrb", PrimitiveType.Sphere, new Vector3(0f, 0.44f, 0f), new Vector3(0.16f, 0.16f, 0.16f), Quaternion.identity, mat, block, HealGlowColor);
        }

        // 6: Mortar Siege Bombardier (oak gun carriage, 4 iron wheels, brass-ringed angled iron cannon barrel, stacked shells)
        static void BuildMortar(ref UnitRigHandles rig, Transform root, Material mat, MaterialPropertyBlock block, Color primary, Color team)
        {
            rig.BasePadScale = 0.80f;
            rig.HealthBarHeight = 1.38f;

            AddPart(root, "Carriage", PrimitiveType.Cube, new Vector3(0f, 0.20f, -0.02f), new Vector3(0.46f, 0.16f, 0.52f), Quaternion.identity, mat, block, OakWoodColor);
            AddSecondary(ref rig, root, "FrontPlate", PrimitiveType.Cube, new Vector3(0f, 0.26f, 0.24f), new Vector3(0.48f, 0.24f, 0.06f), Quaternion.identity, mat, block, team);

            // 4 Wheels
            AddPart(root, "WheelFL", PrimitiveType.Cylinder, new Vector3(-0.27f, 0.14f, 0.16f), new Vector3(0.26f, 0.05f, 0.26f), Quaternion.Euler(0f, 0f, 90f), mat, block, DarkIronColor);
            AddPart(root, "WheelFR", PrimitiveType.Cylinder, new Vector3(0.27f, 0.14f, 0.16f), new Vector3(0.26f, 0.05f, 0.26f), Quaternion.Euler(0f, 0f, 90f), mat, block, DarkIronColor);
            AddPart(root, "WheelBL", PrimitiveType.Cylinder, new Vector3(-0.27f, 0.14f, -0.18f), new Vector3(0.26f, 0.05f, 0.26f), Quaternion.Euler(0f, 0f, 90f), mat, block, DarkIronColor);
            AddPart(root, "WheelBR", PrimitiveType.Cylinder, new Vector3(0.27f, 0.14f, -0.18f), new Vector3(0.26f, 0.05f, 0.26f), Quaternion.Euler(0f, 0f, 90f), mat, block, DarkIronColor);

            // Angled Brass-Trimmed Cannon Barrel
            var barrelPivot = MakePivot(root, "SpecialPivot", new Vector3(0f, 0.30f, -0.02f));
            barrelPivot.localRotation = Quaternion.Euler(40f, 0f, 0f);
            rig.SpecialPivot = barrelPivot;
            AddPart(barrelPivot, "CannonTube", PrimitiveType.Cylinder, new Vector3(0f, 0.18f, 0f), new Vector3(0.26f, 0.26f, 0.26f), Quaternion.identity, mat, block, DarkIronColor);
            AddPart(barrelPivot, "MuzzleRim", PrimitiveType.Cylinder, new Vector3(0f, 0.40f, 0f), new Vector3(0.31f, 0.05f, 0.31f), Quaternion.identity, mat, block, GoldTrimColor);
            AddPart(barrelPivot, "FuseSpark", PrimitiveType.Sphere, new Vector3(0f, -0.06f, -0.12f), new Vector3(0.09f, 0.09f, 0.09f), Quaternion.identity, mat, block, EmberGlowColor);
        }

        // 7: Crowned Warlord Champion (fur mantle, horned gold crown, spiked gauntlets, giant twin-blade axe)
        static void BuildWarlord(ref UnitRigHandles rig, Transform root, Material mat, MaterialPropertyBlock block, Color primary, Color team)
        {
            rig.BasePadScale = 0.96f;
            rig.HealthBarHeight = 1.88f;

            AddPart(root, "BootL", PrimitiveType.Cube, new Vector3(-0.15f, 0.13f, 0f), new Vector3(0.16f, 0.26f, 0.20f), Quaternion.identity, mat, block, DarkIronColor);
            AddPart(root, "BootR", PrimitiveType.Cube, new Vector3(0.15f, 0.13f, 0f), new Vector3(0.16f, 0.26f, 0.20f), Quaternion.identity, mat, block, DarkIronColor);
            AddPrimary(ref rig, root, "Torso", PrimitiveType.Cylinder, new Vector3(0f, 0.50f, 0f), new Vector3(0.50f, 0.26f, 0.38f), Quaternion.identity, mat, block, team);
            AddPart(root, "FurMantle", PrimitiveType.Sphere, new Vector3(0f, 0.68f, -0.06f), new Vector3(0.58f, 0.18f, 0.36f), Quaternion.identity, mat, block, LeatherColor);
            AddPart(root, "ShoulderL", PrimitiveType.Sphere, new Vector3(-0.34f, 0.66f, 0f), new Vector3(0.24f, 0.24f, 0.24f), Quaternion.identity, mat, block, DarkIronColor);
            AddPart(root, "ShoulderR", PrimitiveType.Sphere, new Vector3(0.34f, 0.66f, 0f), new Vector3(0.24f, 0.24f, 0.24f), Quaternion.identity, mat, block, DarkIronColor);

            var head = MakePivot(root, "Head", new Vector3(0f, 0.92f, 0f));
            rig.Head = head;
            AddPart(head, "Helm", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.30f, 0.30f, 0.30f), Quaternion.identity, mat, block, DarkIronColor);
            AddPart(head, "Crown", PrimitiveType.Cylinder, new Vector3(0f, 0.14f, 0f), new Vector3(0.26f, 0.06f, 0.26f), Quaternion.identity, mat, block, GoldTrimColor);
            AddPart(head, "HornL", PrimitiveType.Capsule, new Vector3(-0.18f, 0.16f, 0f), new Vector3(0.06f, 0.12f, 0.06f), Quaternion.Euler(0f, 0f, 35f), mat, block, GoldTrimColor);
            AddPart(head, "HornR", PrimitiveType.Capsule, new Vector3(0.18f, 0.16f, 0f), new Vector3(0.06f, 0.12f, 0.06f), Quaternion.Euler(0f, 0f, -35f), mat, block, GoldTrimColor);

            var armL = MakePivot(root, "ArmL", new Vector3(-0.36f, 0.48f, 0.10f));
            rig.ArmLeft = armL;
            AddPart(armL, "Gauntlet", PrimitiveType.Cube, Vector3.zero, new Vector3(0.16f, 0.22f, 0.16f), Quaternion.identity, mat, block, DarkIronColor);

            var armR = MakePivot(root, "ArmR", new Vector3(0.38f, 0.50f, 0.10f));
            rig.ArmRight = armR;
            AddPart(armR, "AxeShaft", PrimitiveType.Cylinder, new Vector3(0f, 0.16f, 0.12f), new Vector3(0.06f, 0.38f, 0.06f), Quaternion.Euler(24f, 0f, 0f), mat, block, OakWoodColor);
            AddPart(armR, "AxeBladeA", PrimitiveType.Cube, new Vector3(0f, 0.40f, 0.28f), new Vector3(0.06f, 0.28f, 0.32f), Quaternion.Euler(24f, 0f, 0f), mat, block, SteelColor);
            AddPart(armR, "AxeEdge", PrimitiveType.Cube, new Vector3(0f, 0.40f, 0.32f), new Vector3(0.07f, 0.24f, 0.10f), Quaternion.Euler(24f, 0f, 0f), mat, block, GoldTrimColor);
        }

        // 8: Agile Royal Lancer (swift armored charger knight with spiked kite shield, gold helm crest, and couched jousting lance)
        static void BuildLancer(ref UnitRigHandles rig, Transform root, Material mat, MaterialPropertyBlock block, Color primary, Color team)
        {
            rig.BasePadScale = 0.72f;
            rig.HealthBarHeight = 1.62f;

            // Armored Stride Greaves
            AddPart(root, "BootL", PrimitiveType.Cube, new Vector3(-0.11f, 0.10f, 0f), new Vector3(0.10f, 0.20f, 0.18f), Quaternion.identity, mat, block, DarkIronColor);
            AddPart(root, "BootR", PrimitiveType.Cube, new Vector3(0.11f, 0.10f, 0f), new Vector3(0.10f, 0.20f, 0.18f), Quaternion.identity, mat, block, DarkIronColor);
            // Gold-trimmed Cuirass + Team Surcoat
            AddPrimary(ref rig, root, "Cuirass", PrimitiveType.Cylinder, new Vector3(0f, 0.41f, 0f), new Vector3(0.32f, 0.22f, 0.24f), Quaternion.identity, mat, block, GoldTrimColor);
            AddSecondary(ref rig, root, "Surcoat", PrimitiveType.Cube, new Vector3(0f, 0.37f, 0.02f), new Vector3(0.22f, 0.34f, 0.25f), Quaternion.identity, mat, block, team);
            AddAccent(ref rig, root, "Cape", PrimitiveType.Cube, new Vector3(0f, 0.38f, -0.15f), new Vector3(0.28f, 0.36f, 0.04f), Quaternion.Euler(14f, 0f, 0f), mat, block, team);
            AddPart(root, "PauldronL", PrimitiveType.Sphere, new Vector3(-0.22f, 0.56f, 0f), new Vector3(0.14f, 0.14f, 0.14f), Quaternion.identity, mat, block, GoldTrimColor);
            AddPart(root, "PauldronR", PrimitiveType.Sphere, new Vector3(0.22f, 0.56f, 0f), new Vector3(0.14f, 0.14f, 0.14f), Quaternion.identity, mat, block, GoldTrimColor);

            var head = MakePivot(root, "Head", new Vector3(0f, 0.72f, 0f));
            rig.Head = head;
            AddPart(head, "Helm", PrimitiveType.Capsule, Vector3.zero, new Vector3(0.20f, 0.14f, 0.20f), Quaternion.identity, mat, block, SteelColor);
            AddPart(head, "Visor", PrimitiveType.Cube, new Vector3(0f, 0.01f, 0.09f), new Vector3(0.16f, 0.05f, 0.06f), Quaternion.identity, mat, block, DarkIronColor);
            AddAccent(ref rig, head, "Plume", PrimitiveType.Capsule, new Vector3(0f, 0.16f, -0.04f), new Vector3(0.08f, 0.14f, 0.18f), Quaternion.Euler(-28f, 0f, 0f), mat, block, GoldTrimColor);

            var armL = MakePivot(root, "ArmL", new Vector3(-0.23f, 0.46f, 0.08f));
            rig.ArmLeft = armL;
            AddSecondary(ref rig, armL, "KiteShield", PrimitiveType.Cube, new Vector3(-0.04f, -0.02f, 0.10f), new Vector3(0.06f, 0.34f, 0.24f), Quaternion.Euler(0f, 18f, 0f), mat, block, team);
            AddPart(armL, "ShieldBoss", PrimitiveType.Sphere, new Vector3(-0.07f, -0.01f, 0.11f), new Vector3(0.07f, 0.12f, 0.12f), Quaternion.identity, mat, block, GoldTrimColor);

            var armR = MakePivot(root, "ArmR", new Vector3(0.24f, 0.48f, 0.06f));
            rig.ArmRight = armR;
            AddPart(armR, "LanceGrip", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.14f), new Vector3(0.045f, 0.24f, 0.045f), Quaternion.Euler(78f, 0f, 0f), mat, block, OakWoodColor);
            AddPart(armR, "LanceCone", PrimitiveType.Cylinder, new Vector3(0f, 0.07f, 0.44f), new Vector3(0.08f, 0.26f, 0.08f), Quaternion.Euler(78f, 0f, 0f), mat, block, GoldTrimColor);
            AddPart(armR, "LanceTip", PrimitiveType.Capsule, new Vector3(0f, 0.13f, 0.68f), new Vector3(0.04f, 0.14f, 0.04f), Quaternion.Euler(78f, 0f, 0f), mat, block, SteelColor);
        }

        static bool TryBuildFromFbx(
            Transform visualPivot,
            byte defId,
            byte owner,
            Material litMat,
            MaterialPropertyBlock block,
            Color primary,
            Color team,
            ref UnitRigHandles rig)
        {
            if (defId >= TroopResourcePaths.Length)
            {
                return false;
            }

            GameObject prefab = CachedFbxPrefabs[defId];
            if (prefab == null)
            {
                prefab = Resources.Load<GameObject>(TroopResourcePaths[defId]);
                CachedFbxPrefabs[defId] = prefab;
            }

            if (prefab == null)
            {
                return false;
            }

            rig.BasePadScale = ArchetypePadScales[defId];
            rig.HealthBarHeight = ArchetypeHealthBarHeights[defId];

            if (defId == 6)
            {
                return BuildMortarDualTeamModel(visualPivot, prefab, owner, block, ref rig);
            }

            bool isKayKitSkinned = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length > 0;
            Transform modelParent = visualPivot;
            if (isKayKitSkinned)
            {
                var scaleHolder = new GameObject("ModelScaleHolder");
                scaleHolder.transform.SetParent(visualPivot, false);
                scaleHolder.transform.localPosition = Vector3.zero;
                scaleHolder.transform.localRotation = Quaternion.identity;
                scaleHolder.transform.localScale = Vector3.one * KayKitModelScales[defId];
                modelParent = scaleHolder.transform;
            }

            GameObject instance = Object.Instantiate(prefab, modelParent, false);
            instance.name = "ModelRoot";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            rig.Spine = FindChildRecursive(instance.transform, "Spine")
                        ?? FindChildRecursive(instance.transform, "spine")
                        ?? instance.transform;
            rig.Head = FindChildRecursive(instance.transform, "Head")
                       ?? FindChildRecursive(instance.transform, "head");
            rig.ArmLeft = FindChildRecursive(instance.transform, "ArmL");
            rig.ArmRight = FindChildRecursive(instance.transform, "ArmR");
            rig.SpecialPivot = FindChildRecursive(instance.transform, "SpecialPivot");

            if (isKayKitSkinned)
            {
                rig.UsesTexturedMaterial = true;
                Material teamMat = MiniVisualMaterials.GetTroopTeamMaterial(defId, owner);
                Renderer[] allRenderers = instance.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < allRenderers.Length; i++)
                {
                    Renderer renderer = allRenderers[i];
                    DestroyRendererCollider(renderer);
                    renderer.sharedMaterial = teamMat;
                    MiniVisualMaterials.SetRendererColor(renderer, block, Color.white);
                }

                RuntimeAnimatorController ctrl = LoadTroopAnimator(defId);
                if (ctrl != null)
                {
                    Animator anim = instance.GetComponent<Animator>();
                    if (anim == null)
                    {
                        anim = instance.AddComponent<Animator>();
                    }
                    anim.runtimeAnimatorController = ctrl;
                    anim.applyRootMotion = false;
                    anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    anim.updateMode = AnimatorUpdateMode.Normal;
                    rig.Animator = anim;
                }
            }
            else
            {
                MeshRenderer[] renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    MeshRenderer renderer = renderers[i];
                    DestroyRendererCollider(renderer);
                    renderer.sharedMaterial = litMat;
                    Color colValue = ResolvePartZoneAndColor(renderer.gameObject.name, primary, team, out int zone);
                    MiniVisualMaterials.SetRendererColor(renderer, block, colValue);

                    if (zone == 1 && rig.PrimaryCount < rig.PrimaryParts.Length) rig.PrimaryParts[rig.PrimaryCount++] = renderer;
                    else if (zone == 2 && rig.SecondaryCount < rig.SecondaryParts.Length) rig.SecondaryParts[rig.SecondaryCount++] = renderer;
                    else if (zone == 3 && rig.AccentCount < rig.AccentParts.Length) rig.AccentParts[rig.AccentCount++] = renderer;
                }
            }

            return true;
        }

        static bool BuildMortarDualTeamModel(
            Transform visualPivot,
            GameObject bluePrefab,
            byte owner,
            MaterialPropertyBlock block,
            ref UnitRigHandles rig)
        {
            if (_cachedMortarRedPrefab == null)
            {
                _cachedMortarRedPrefab = Resources.Load<GameObject>(MortarRedResourcePath);
            }

            Material mortarMat = MiniVisualMaterials.GetTroopTeamMaterial(6, owner);
            rig.UsesTexturedMaterial = true;

            GameObject blueGo = Object.Instantiate(bluePrefab, visualPivot, false);
            blueGo.name = "ModelRoot_Blue";
            blueGo.transform.localPosition = Vector3.zero;
            blueGo.transform.localRotation = Quaternion.identity;
            blueGo.transform.localScale = Vector3.one * KayKitModelScales[6];
            ApplyMortarMaterialAndFindArm(blueGo, mortarMat, block, out rig.MortarArmBlue);
            rig.MortarBlueRoot = blueGo;

            if (_cachedMortarRedPrefab != null)
            {
                GameObject redGo = Object.Instantiate(_cachedMortarRedPrefab, visualPivot, false);
                redGo.name = "ModelRoot_Red";
                redGo.transform.localPosition = Vector3.zero;
                redGo.transform.localRotation = Quaternion.identity;
                redGo.transform.localScale = Vector3.one * KayKitModelScales[6];
                ApplyMortarMaterialAndFindArm(redGo, mortarMat, block, out rig.MortarArmRed);
                rig.MortarRedRoot = redGo;
                redGo.SetActive(owner == 1);
            }

            blueGo.SetActive(owner == 0 || rig.MortarRedRoot == null);
            rig.SpecialPivot = (owner == 1 && rig.MortarArmRed != null) ? rig.MortarArmRed : rig.MortarArmBlue;
            rig.Spine = visualPivot;
            return true;
        }

        static void ApplyMortarMaterialAndFindArm(GameObject root, Material mat, MaterialPropertyBlock block, out Transform armTransform)
        {
            armTransform = null;
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer r = renderers[i];
                DestroyRendererCollider(r);
                r.sharedMaterial = mat;
                MiniVisualMaterials.SetRendererColor(r, block, Color.white);
                if (r.name.IndexOf("catapult_arm", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    armTransform = r.transform;
                }
            }
        }

        static RuntimeAnimatorController LoadTroopAnimator(byte defId)
        {
            if (defId >= CachedAnimators.Length)
            {
                return null;
            }

            if (CachedAnimators[defId] == null)
            {
                CachedAnimators[defId] = Resources.Load<RuntimeAnimatorController>($"TroopModels/TroopAnimator_{defId}")
                                         ?? Resources.Load<RuntimeAnimatorController>("TroopModels/TroopAnimator_Base");
            }

            return CachedAnimators[defId];
        }

        static void DestroyRendererCollider(Renderer renderer)
        {
            Collider col = renderer.GetComponent<Collider>();
            if (col == null)
            {
                return;
            }

            if (Application.isPlaying) Object.Destroy(col);
            else Object.DestroyImmediate(col);
        }

        static Transform FindChildRecursive(Transform root, string exactName)
        {
            if (root == null)
            {
                return null;
            }

            if (string.Equals(root.name, exactName, System.StringComparison.Ordinal))
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChildRecursive(root.GetChild(i), exactName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        static Color ResolvePartZoneAndColor(string partName, Color primary, Color team, out int zone)
        {
            zone = 0;
            if (string.IsNullOrEmpty(partName))
            {
                return SteelColor;
            }

            int idx = partName.IndexOf("__", System.StringComparison.Ordinal);
            if (idx < 0 || idx + 5 > partName.Length)
            {
                return SteelColor;
            }

            int tagStart = idx + 2;
            if (string.CompareOrdinal(partName, tagStart, "PRI", 0, 3) == 0) { zone = 1; return primary; }
            if (string.CompareOrdinal(partName, tagStart, "SEC", 0, 3) == 0) { zone = 2; return team; }
            if (string.CompareOrdinal(partName, tagStart, "ACC", 0, 3) == 0) { zone = 3; return team; }
            if (string.CompareOrdinal(partName, tagStart, "STL", 0, 3) == 0) return SteelColor;
            if (string.CompareOrdinal(partName, tagStart, "IRN", 0, 3) == 0) return DarkIronColor;
            if (string.CompareOrdinal(partName, tagStart, "GLD", 0, 3) == 0) return GoldTrimColor;
            if (string.CompareOrdinal(partName, tagStart, "SKN", 0, 3) == 0) return SkinWarmColor;
            if (string.CompareOrdinal(partName, tagStart, "GOB", 0, 3) == 0) return GoblinGreenColor;
            if (string.CompareOrdinal(partName, tagStart, "LTH", 0, 3) == 0) return LeatherColor;
            if (string.CompareOrdinal(partName, tagStart, "OAK", 0, 3) == 0) return OakWoodColor;
            if (string.CompareOrdinal(partName, tagStart, "HEL", 0, 3) == 0) return HealGlowColor;
            if (string.CompareOrdinal(partName, tagStart, "EMB", 0, 3) == 0) return EmberGlowColor;
            if (string.CompareOrdinal(partName, tagStart, "FUR", 0, 3) == 0) return FurColor;
            return SteelColor;
        }

        static Transform MakePivot(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        static Renderer AddPart(
            Transform parent,
            string partName,
            PrimitiveType type,
            Vector3 localPos,
            Vector3 localScale,
            Quaternion localRot,
            Material mat,
            MaterialPropertyBlock block,
            Color color)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = partName;
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }

            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            Renderer r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            MiniVisualMaterials.SetRendererColor(r, block, color);
            return r;
        }

        static void AddPrimary(ref UnitRigHandles rig, Transform p, string n, PrimitiveType t, Vector3 lp, Vector3 ls, Quaternion lr, Material m, MaterialPropertyBlock b, Color c)
        {
            Renderer r = AddPart(p, n, t, lp, ls, lr, m, b, c);
            if (rig.PrimaryCount < rig.PrimaryParts.Length) rig.PrimaryParts[rig.PrimaryCount++] = r;
        }

        static void AddSecondary(ref UnitRigHandles rig, Transform p, string n, PrimitiveType t, Vector3 lp, Vector3 ls, Quaternion lr, Material m, MaterialPropertyBlock b, Color c)
        {
            Renderer r = AddPart(p, n, t, lp, ls, lr, m, b, c);
            if (rig.SecondaryCount < rig.SecondaryParts.Length) rig.SecondaryParts[rig.SecondaryCount++] = r;
        }

        static void AddAccent(ref UnitRigHandles rig, Transform p, string n, PrimitiveType t, Vector3 lp, Vector3 ls, Quaternion lr, Material m, MaterialPropertyBlock b, Color c)
        {
            Renderer r = AddPart(p, n, t, lp, ls, lr, m, b, c);
            if (rig.AccentCount < rig.AccentParts.Length) rig.AccentParts[rig.AccentCount++] = r;
        }
    }
}

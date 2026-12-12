using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Lanefront.App.Editor
{
    /// <summary>Builds shared Generic AnimatorController and archetype AnimatorOverrideControllers for KayKit troops.</summary>
    public static class KayKitAnimatorBuilder
    {
        const string AnimFolder = "Assets/_Project/Art/Troops/Animations";
        const string OutFolder = "Assets/_Project/Resources/TroopModels";
        const string BaseControllerPath = OutFolder + "/TroopAnimator_Base.controller";

        static readonly (byte defId, string idle, string move, string attack, string die)[] ArchetypeClipMap =
        {
            (0, "Idle_A",         "Running_A",          "Melee_1H_Attack_Slice_Diagonal", "Death_A"),
            (1, "Ranged_Bow_Idle","Running_HoldingBow", "Ranged_Bow_Release",             "Death_A"),
            (2, "Skeletons_Idle", "Running_A",          "Melee_Dualwield_Attack_Chop",    "Skeletons_Death"),
            (3, "Skeletons_Idle",      "Skeletons_Walking",  "Melee_1H_Attack_Chop",           "Skeletons_Death"),
            (4, "Skyraider_HoverIdle","Skyraider_Fly_Loop", "Skyraider_AirAttack",             "Death_A"),
            (5, "Idle_A",              "Running_A",          "Ranged_Magic_Shoot",             "Death_A"),
            (7, "Melee_2H_Idle",  "Running_A",          "Melee_2H_Attack_Chop",           "Death_A"),
            (8, "Idle_A",         "Running_A",          "Melee_1H_Attack_Stab",           "Death_A"),
        };

        [MenuItem("Tools/LanefrontAR/Rebuild KayKit Animator Controllers")]
        public static void BuildAll()
        {
            if (!Directory.Exists(OutFolder))
            {
                Directory.CreateDirectory(OutFolder);
            }

            // Re-import animations, textures, and troop FBXs cleanly first
            AssetDatabase.ImportAsset(AnimFolder + "/Skyraider_Flight.fbx", ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var clipLookup = CollectAllClips();
            if (clipLookup.Count == 0)
            {
                Debug.LogWarning("[KayKitAnimatorBuilder] No Rig_Medium animation clips found under " + AnimFolder);
                return;
            }

            AnimationClip baseIdle = FindClip(clipLookup, "Idle_A");
            AnimationClip baseMove = FindClip(clipLookup, "Running_A");
            AnimationClip baseAttack = FindClip(clipLookup, "Melee_1H_Attack_Slice_Diagonal");
            AnimationClip baseDie = FindClip(clipLookup, "Death_A");

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(BaseControllerPath) != null)
            {
                AssetDatabase.DeleteAsset(BaseControllerPath);
            }

            AnimatorController baseCtrl = AnimatorController.CreateAnimatorControllerAtPath(BaseControllerPath);
            baseCtrl.AddParameter("Moving", AnimatorControllerParameterType.Bool);
            baseCtrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            baseCtrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = baseCtrl.layers[0].stateMachine;
            AnimatorState sIdle = sm.AddState("Idle");
            sIdle.motion = baseIdle;
            sm.defaultState = sIdle;

            AnimatorState sMove = sm.AddState("Move");
            sMove.motion = baseMove;

            AnimatorState sAttack = sm.AddState("Attack");
            sAttack.motion = baseAttack;
            sAttack.speed = 1.35f;

            AnimatorState sDie = sm.AddState("Die");
            sDie.motion = baseDie;

            // Idle <-> Move
            AnimatorStateTransition tToMove = sIdle.AddTransition(sMove);
            tToMove.hasExitTime = false;
            tToMove.duration = 0.08f;
            tToMove.AddCondition(AnimatorConditionMode.If, 0f, "Moving");

            AnimatorStateTransition tToIdle = sMove.AddTransition(sIdle);
            tToIdle.hasExitTime = false;
            tToIdle.duration = 0.08f;
            tToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "Moving");

            // AnyState -> Attack (excluding self-reentry)
            AnimatorStateTransition tAnyAttack = sm.AddAnyStateTransition(sAttack);
            tAnyAttack.canTransitionToSelf = true;
            tAnyAttack.hasExitTime = false;
            tAnyAttack.duration = 0.06f;
            tAnyAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

            // Attack -> Move / Idle on completion
            AnimatorStateTransition tAtkToMove = sAttack.AddTransition(sMove);
            tAtkToMove.hasExitTime = true;
            tAtkToMove.exitTime = 0.88f;
            tAtkToMove.duration = 0.08f;
            tAtkToMove.AddCondition(AnimatorConditionMode.If, 0f, "Moving");

            AnimatorStateTransition tAtkToIdle = sAttack.AddTransition(sIdle);
            tAtkToIdle.hasExitTime = true;
            tAtkToIdle.exitTime = 0.88f;
            tAtkToIdle.duration = 0.08f;
            tAtkToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "Moving");

            // AnyState -> Die
            AnimatorStateTransition tDie = sm.AddAnyStateTransition(sDie);
            tDie.canTransitionToSelf = false;
            tDie.hasExitTime = false;
            tDie.duration = 0.05f;
            tDie.AddCondition(AnimatorConditionMode.If, 0f, "Die");

            EditorUtility.SetDirty(baseCtrl);

            // Build per-archetype AnimatorOverrideControllers
            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(4);
            for (int i = 0; i < ArchetypeClipMap.Length; i++)
            {
                var entry = ArchetypeClipMap[i];
                string ovPath = $"{OutFolder}/TroopAnimator_{entry.defId}.overrideController";
                if (AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(ovPath) != null)
                {
                    AssetDatabase.DeleteAsset(ovPath);
                }

                var ov = new AnimatorOverrideController(baseCtrl);
                overrides.Clear();
                overrides.Add(new KeyValuePair<AnimationClip, AnimationClip>(baseIdle, FindClip(clipLookup, entry.idle) ?? baseIdle));
                overrides.Add(new KeyValuePair<AnimationClip, AnimationClip>(baseMove, FindClip(clipLookup, entry.move) ?? baseMove));
                overrides.Add(new KeyValuePair<AnimationClip, AnimationClip>(baseAttack, FindClip(clipLookup, entry.attack) ?? baseAttack));
                overrides.Add(new KeyValuePair<AnimationClip, AnimationClip>(baseDie, FindClip(clipLookup, entry.die) ?? baseDie));
                ov.ApplyOverrides(overrides);

                AssetDatabase.CreateAsset(ov, ovPath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[KayKitAnimatorBuilder] Built TroopAnimator_Base + {ArchetypeClipMap.Length} archetype override controllers cleanly.");
        }

        public static void BuildFromCommandLine()
        {
            BuildAll();
        }

        [MenuItem("Tools/LanefrontAR/Regenerate KayKit Card Icons")]
        public static void RebuildCardIconsFromCommandLine()
        {
            byte[] ids = { 0, 1, 2, 3, 4, 5, 6, 7, 11 };
            Color ink = new Color(0.071f, 0.102f, 0.165f, 1f);
            int rendered = 0;

            for (int i = 0; i < ids.Length; i++)
            {
                byte id = ids[i];
                ResolveIconGradient(id, out Color top, out Color bot);
                string assetPath = $"Assets/_Project/Art/UI/CardIcon_{id}.png";
                if (UnitCardIconRenderer.TryRenderModelIcon(assetPath, id, top, bot, ink))
                {
                    AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                    rendered++;
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[KayKitAnimatorBuilder] Regenerated {rendered}/{ids.Length} KayKit card icons cleanly.");
        }

        [MenuItem("Tools/LanefrontAR/Capture Full Arena Preview")]
        public static void CaptureArenaPreview()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Debug.LogWarning("[KayKitAnimatorBuilder] Graphics device unavailable; skipping arena preview capture.");
                return;
            }

            UnityEngine.SceneManagement.Scene previewScene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var root = new GameObject("ArenaPreviewStage");
            var camGo = new GameObject("PreviewCam");
            var keyGo = new GameObject("PreviewSun");
            var fillGo = new GameObject("PreviewFill");
            RenderTexture rt = null;
            Texture2D tex = null;

            try
            {
                UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(root, previewScene);
                UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(camGo, previewScene);
                UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(keyGo, previewScene);
                UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(fillGo, previewScene);

                Lanefront.Data.MatchConfig cfg = AssetDatabase.LoadAssetAtPath<Lanefront.Data.MatchConfig>("Assets/_Project/Data/MatchConfig.asset");
                Lanefront.Sim.MatchRules rules = Lanefront.Data.MatchConfigBaker.Bake(cfg);
                var mapper = new Lanefront.Presentation.BattlefieldMapper(root.transform, in rules, 0.05f);

                Lanefront.Presentation.ArenaBoardView.Create(root.transform, in rules, Lanefront.Sim.SimConstants.OwnerA);
                float sideOffset = Mathf.Min(Lanefront.Sim.SimConstants.SideTowerOffsetS, rules.LaneLength * 0.25f);
                float sideRadius = rules.BaseRadius * Lanefront.Sim.SimConstants.SideTowerRadiusScale;
                Lanefront.Presentation.BaseView.Create(root.transform, Lanefront.Sim.SimConstants.OwnerA, mapper.SimToLocalKing(0f), rules.BaseRadius, null, Lanefront.Sim.SimConstants.KingLaneSentinel, true);
                Lanefront.Presentation.BaseView.Create(root.transform, Lanefront.Sim.SimConstants.OwnerB, mapper.SimToLocalKing(rules.LaneLength), rules.BaseRadius, null, Lanefront.Sim.SimConstants.KingLaneSentinel, true);
                Lanefront.Presentation.BaseView.Create(root.transform, Lanefront.Sim.SimConstants.OwnerA, mapper.SimToLocal(0, sideOffset), sideRadius, null, 0, false);
                Lanefront.Presentation.BaseView.Create(root.transform, Lanefront.Sim.SimConstants.OwnerA, mapper.SimToLocal(1, sideOffset), sideRadius, null, 1, false);
                Lanefront.Presentation.BaseView.Create(root.transform, Lanefront.Sim.SimConstants.OwnerB, mapper.SimToLocal(0, rules.LaneLength - sideOffset), sideRadius, null, 0, false);
                Lanefront.Presentation.BaseView.Create(root.transform, Lanefront.Sim.SimConstants.OwnerB, mapper.SimToLocal(1, rules.LaneLength - sideOffset), sideRadius, null, 1, false);

                var unitsStage = new GameObject("PreviewUnitsStage");
                UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(unitsStage, previewScene);

                // Place sample troops (including Footman & resized Skyraider) on bridges/lanes to show scale match
                (byte defId, byte owner, int lane, float s, float y)[] samples =
                {
                    (0, Lanefront.Sim.SimConstants.OwnerA, 0, 6.2f, 0f),
                    (1, Lanefront.Sim.SimConstants.OwnerA, 0, 5.1f, 0f),
                    (4, Lanefront.Sim.SimConstants.OwnerA, 1, 6.5f, 1.52f),
                    (3, Lanefront.Sim.SimConstants.OwnerB, 1, 9.6f, 0f),
                    (7, Lanefront.Sim.SimConstants.OwnerB, 0, 9.8f, 0f),
                    (8, Lanefront.Sim.SimConstants.OwnerA, 1, 7.8f, 0f),
                };
                for (int i = 0; i < samples.Length; i++)
                {
                    var sp = samples[i];
                    var u = Lanefront.Presentation.UnitView.CreatePreviewModel(unitsStage.transform, sp.defId, sp.owner, Color.white);
                    u.transform.position = mapper.SimToWorld(sp.lane, sp.s, sp.y);
                    u.transform.rotation = sp.owner == Lanefront.Sim.SimConstants.OwnerA ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
                    u.transform.localScale = Vector3.one * (mapper.RenderScale * Lanefront.Presentation.UnitView.MiniatureScaleMultiplier);
                    if (sp.defId == 0 || sp.defId == 4)
                    {
                        SkinnedMeshRenderer smr = u.GetComponentInChildren<SkinnedMeshRenderer>();
                        Transform mr = u.transform.Find("VisualPivot/ModelScaleHolder/ModelRoot");
                        Debug.Log($"[PreviewUnit] def={sp.defId} skinSize={(smr != null ? smr.bounds.size.ToString("F3") : "null")} modelRootScale={(mr != null ? mr.localScale.ToString("F3") : "null")}");
                    }
                }

                Light sun = keyGo.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.color = new Color(1f, 0.97f, 0.90f);
                sun.intensity = 1.65f;
                sun.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

                Light fill = fillGo.AddComponent<Light>();
                fill.type = LightType.Directional;
                fill.color = new Color(0.68f, 0.84f, 1.0f);
                fill.intensity = 0.72f;
                fill.transform.rotation = Quaternion.Euler(35f, 145f, 0f);

                Camera cam = camGo.AddComponent<Camera>();
                cam.scene = previewScene;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.16f, 0.19f, 0.24f, 1f);
                cam.fieldOfView = 36f;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 20f;

                string outDir = @"C:\Users\Harshal\.gemini\antigravity\brain\de821f46-1cba-4ff7-b2e2-127bfaeeeb8e\scratch";
                Directory.CreateDirectory(outDir);

                // Warm up URP SRP-Batcher shader variants in Editor batchmode before capturing screenshots
                cam.transform.position = new Vector3(0f, 1.08f, -1.26f);
                cam.transform.LookAt(new Vector3(0f, 0.0f, -0.02f), Vector3.up);
                RenderTexture warmRt = RenderTexture.GetTemporary(128, 128, 16, RenderTextureFormat.ARGB32);
                cam.targetTexture = warmRt;
                for (int w = 0; w < 6; w++)
                {
                    cam.Render();
                    System.Threading.Thread.Sleep(50);
                }
                cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(warmRt);

                void RenderShot(Vector3 pos, Vector3 lookAt, int w, int h, string fileName)
                {
                    cam.transform.position = pos;
                    cam.transform.LookAt(lookAt, Vector3.up);
                    rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = null;
                    RenderTexture prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    File.WriteAllBytes(Path.Combine(outDir, fileName), tex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(tex); tex = null;
                    RenderTexture.ReleaseTemporary(rt); rt = null;
                }

                // Board world extent: ~0.70m wide x ~1.10m deep (at RenderScale=0.05)
                RenderShot(new Vector3(0f, 1.08f, -1.26f), new Vector3(0f, 0.0f, -0.02f), 1280, 960, "arena_unity_3quarter.png");
                RenderShot(new Vector3(0f, 1.62f, 0.0f), new Vector3(0f, 0.0f, 0.0f), 1024, 1280, "arena_unity_top.png");
                Debug.Log("[KayKitAnimatorBuilder] Captured Unity arena preview screenshots cleanly.");
            }
            finally
            {
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(camGo);
                UnityEngine.Object.DestroyImmediate(keyGo);
                UnityEngine.Object.DestroyImmediate(fillGo);
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }

        static Transform FindDeep(Transform root, string exactName)
        {
            if (root == null) return null;
            if (root.name == exactName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform f = FindDeep(root.GetChild(i), exactName);
                if (f != null) return f;
            }
            return null;
        }

        public static void RunLivePlaytestAndCapture()
        {
            AssetDatabase.ImportAsset("Assets/_Project/Resources/TroopModels/Troop_3_Bulwark.fbx", ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset("Assets/_Project/Art/Troops/Animations/Skyraider_Flight.fbx", ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Inspect Animator & clip curve bindings for Footman(0), Bulwark(3), Skyraider(4)
            foreach (byte checkDef in new byte[] { 0, 3, 4 })
            {
                var probeRoot = new GameObject($"Probe_{checkDef}");
                var view = Lanefront.Presentation.UnitView.CreatePreviewModel(probeRoot.transform, checkDef, 0, Color.white);
                Animator anim = view.GetComponentInChildren<Animator>(true);
                Debug.Log($"[PLAYTEST_RIG] def={checkDef} hasAnim={anim != null} hasAvatar={anim?.avatar != null} avatarValid={anim?.avatar?.isValid} human={anim?.avatar?.isHuman} ctrl={anim?.runtimeAnimatorController?.name}");
                if (anim != null && anim.runtimeAnimatorController != null)
                {
                    foreach (AnimationClip c in anim.runtimeAnimatorController.animationClips)
                    {
                        if (c == null) continue;
                        EditorCurveBinding[] binds = AnimationUtility.GetCurveBindings(c);
                        int matched = 0;
                        string samplePath = binds.Length > 0 ? binds[0].path : "<none>";
                        string sampleBonePath = "";
                        foreach (var b in binds)
                        {
                            if (!string.IsNullOrEmpty(b.path))
                            {
                                if (string.IsNullOrEmpty(sampleBonePath)) sampleBonePath = b.path;
                                if (anim.transform.Find(b.path) != null)
                                {
                                    matched++;
                                }
                            }
                        }
                        Debug.Log($"[PLAYTEST_CLIP] def={checkDef} clip='{c.name}' len={c.length:F3}s loop={c.isLooping} totalCurves={binds.Length} matchedTransforms={matched} samplePath='{samplePath}' sampleBonePath='{sampleBonePath}'");
                    }
                    // Also sample Move & Attack directly on probe Animator and print live hips/upperarm.r/upperleg.l angles!
                    anim.SetBool("Moving", true);
                    anim.Update(0.05f);
                    anim.Update(0.25f);
                    var hipsT = anim.transform.Find("Rig_Medium/root/hips") ?? anim.transform.Find("Rig_Medium/hips");
                    var uarT = hipsT != null ? (hipsT.Find("spine/chest/upperarm.r") ?? FindDeep(anim.transform, "upperarm.r")) : FindDeep(anim.transform, "upperarm.r");
                    var ulT = FindDeep(anim.transform, "upperleg.l");
                    Debug.Log($"[PLAYTEST_POSE_MOVE] def={checkDef} clip='{(anim.GetCurrentAnimatorClipInfo(0).Length > 0 ? anim.GetCurrentAnimatorClipInfo(0)[0].clip.name : "none")}' hipsRot={(hipsT != null ? hipsT.localEulerAngles.ToString("F1") : "null")} upperlegL={(ulT != null ? ulT.localEulerAngles.ToString("F1") : "null")} armR={(uarT != null ? uarT.localEulerAngles.ToString("F1") : "null")}");
                    anim.SetBool("Moving", false);
                    anim.SetTrigger("Attack");
                    anim.Update(0.05f);
                    anim.Update(0.30f);
                    Debug.Log($"[PLAYTEST_POSE_ATK] def={checkDef} clip='{(anim.GetCurrentAnimatorClipInfo(0).Length > 0 ? anim.GetCurrentAnimatorClipInfo(0)[0].clip.name : "none")}' hipsRot={(hipsT != null ? hipsT.localEulerAngles.ToString("F1") : "null")} upperlegL={(ulT != null ? ulT.localEulerAngles.ToString("F1") : "null")} armR={(uarT != null ? uarT.localEulerAngles.ToString("F1") : "null")}");
                }
                UnityEngine.Object.DestroyImmediate(probeRoot);
            }

            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Debug.LogWarning("[PLAYTEST] Graphics device null; skipping rendered shots.");
                return;
            }

            // 2. Run a full live match simulation with ALL 9 troops, bridge crossing, Skyraider combat, Bulwark walk/attack, and side-passing
            UnityEngine.SceneManagement.Scene scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var root = new GameObject("LivePlaytestRoot");
            var poolRoot = new GameObject("PoolRoot");
            var camGo = new GameObject("PlaytestCam");
            var sunGo = new GameObject("Sun");
            var fillGo = new GameObject("Fill");
            RenderTexture rt = null;
            Texture2D tex = null;

            try
            {
                UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(root, scene);
                UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(poolRoot, scene);
                UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(camGo, scene);
                UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(sunGo, scene);
                UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(fillGo, scene);

                Lanefront.Data.MatchConfig cfg = AssetDatabase.LoadAssetAtPath<Lanefront.Data.MatchConfig>("Assets/_Project/Data/MatchConfig.asset");
                Lanefront.Sim.MatchRules rules = Lanefront.Data.MatchConfigBaker.Bake(cfg);
                var mapper = new Lanefront.Presentation.BattlefieldMapper(root.transform, in rules, 0.05f);
                var board = Lanefront.Presentation.ArenaBoardView.Create(root.transform, in rules, Lanefront.Sim.SimConstants.OwnerA);

                TMPro.TMP_FontAsset worldFont = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
                float sideOffset = Mathf.Min(Lanefront.Sim.SimConstants.SideTowerOffsetS, rules.LaneLength * 0.25f);
                float sideRadius = rules.BaseRadius * Lanefront.Sim.SimConstants.SideTowerRadiusScale;
                var kingA = Lanefront.Presentation.BaseView.Create(root.transform, 0, mapper.SimToLocalKing(0f), rules.BaseRadius, worldFont, Lanefront.Sim.SimConstants.KingLaneSentinel, true);
                var kingB = Lanefront.Presentation.BaseView.Create(root.transform, 1, mapper.SimToLocalKing(rules.LaneLength), rules.BaseRadius, worldFont, Lanefront.Sim.SimConstants.KingLaneSentinel, true);
                var leftA = Lanefront.Presentation.BaseView.Create(root.transform, 0, mapper.SimToLocal(0, sideOffset), sideRadius, worldFont, 0, false);
                var rightA = Lanefront.Presentation.BaseView.Create(root.transform, 0, mapper.SimToLocal(1, sideOffset), sideRadius, worldFont, 1, false);
                var leftB = Lanefront.Presentation.BaseView.Create(root.transform, 1, mapper.SimToLocal(0, rules.LaneLength - sideOffset), sideRadius, worldFont, 0, false);
                var rightB = Lanefront.Presentation.BaseView.Create(root.transform, 1, mapper.SimToLocal(1, rules.LaneLength - sideOffset), sideRadius, worldFont, 1, false);

                var link = new Lanefront.Net.LocalMatchLink(in rules, Lanefront.Sim.Ai.AiDifficulty.Easy, 11u, 22u, skipCountdown: true, Lanefront.Sim.SimConstants.DefaultDeckMask);
                var world = link.Runner.World;
                var replica = new Lanefront.Net.ClientReplica(in rules);
                replica.Attach(link);
                var viewMgr = new Lanefront.Presentation.UnitViewManager(poolRoot.transform, mapper, cfg, in rules, kingA, kingB);
                viewMgr.BindSideTowers(leftA, rightA, leftB, rightB);
                ushort trackedSkyId = 0;
                link.EventReceived += ev =>
                {
                    viewMgr.HandleSimEvent(in ev);
                    if (ev.Type == Lanefront.Sim.MatchEventType.UnitAttacked && ev.UnitId == trackedSkyId)
                    {
                        Debug.Log($"[PLAYTEST_EVENT] Skyraider FIRED UnitAttacked -> target={ev.TargetId}");
                    }
                };
                link.RequestInitialSync();

                // Spawn all key scenarios cleanly:
                // Lane 0: Blue Bulwark (3) + Footman (0) + Swarm(2) + Lancer(8) + Archer(1) walking across Bridge_0 + Red Footman(0) & Warlord(7)
                // Lane 1: Blue Skyraider (4) + Mender(5) vs Red Footman (0) & Mortar(6)
                world.Rules.TryGetUnit(3, out var uBulwark);
                world.Rules.TryGetUnit(0, out var uFootman);
                world.Rules.TryGetUnit(2, out var uSwarm);
                world.Rules.TryGetUnit(8, out var uLancer);
                world.Rules.TryGetUnit(1, out var uArcher);
                world.Rules.TryGetUnit(4, out var uSkyraider);
                world.Rules.TryGetUnit(5, out var uMender);
                world.Rules.TryGetUnit(6, out var uMortar);
                world.Rules.TryGetUnit(7, out var uWarlord);

                int sBul = world.Units.Spawn(0, 0, in uBulwark, 5.8f, out ushort idBul); world.Units.State[sBul] = Lanefront.Sim.UnitState.Moving; world.Units.DeployRemaining[sBul] = 0f;
                int sF0 = world.Units.Spawn(0, 0, in uFootman, 5.2f, out ushort idF0); world.Units.State[sF0] = Lanefront.Sim.UnitState.Moving; world.Units.DeployRemaining[sF0] = 0f;
                int sSw1 = world.Units.Spawn(0, 0, in uSwarm, 4.9f, out ushort idSw1); world.Units.State[sSw1] = Lanefront.Sim.UnitState.Moving; world.Units.DeployRemaining[sSw1] = 0f;
                int sSw2 = world.Units.Spawn(0, 0, in uSwarm, 4.5f, out ushort idSw2); world.Units.State[sSw2] = Lanefront.Sim.UnitState.Moving; world.Units.DeployRemaining[sSw2] = 0f;
                int sLan = world.Units.Spawn(0, 0, in uLancer, 4.1f, out ushort idLan); world.Units.State[sLan] = Lanefront.Sim.UnitState.Moving; world.Units.DeployRemaining[sLan] = 0f;
                int sArc = world.Units.Spawn(0, 0, in uArcher, 3.6f, out ushort idArc); world.Units.State[sArc] = Lanefront.Sim.UnitState.Moving; world.Units.DeployRemaining[sArc] = 0f;
                int sEnF = world.Units.Spawn(1, 0, in uFootman, 10.8f, out ushort idEnF); world.Units.State[sEnF] = Lanefront.Sim.UnitState.Moving; world.Units.DeployRemaining[sEnF] = 0f;
                int sEnW = world.Units.Spawn(1, 0, in uWarlord, 11.4f, out ushort idEnW); world.Units.State[sEnW] = Lanefront.Sim.UnitState.Moving; world.Units.DeployRemaining[sEnW] = 0f;

                int sSky = world.Units.Spawn(0, 1, in uSkyraider, 6.2f, out ushort idSky); world.Units.State[sSky] = Lanefront.Sim.UnitState.Moving; world.Units.DeployRemaining[sSky] = 0f;
                trackedSkyId = idSky;
                int sMen = world.Units.Spawn(0, 1, in uMender, 5.0f, out ushort idMen); world.Units.State[sMen] = Lanefront.Sim.UnitState.Moving; world.Units.DeployRemaining[sMen] = 0f;
                int sEnSkyTgt = world.Units.Spawn(1, 1, in uFootman, 9.8f, out ushort idEnSkyTgt); world.Units.State[sEnSkyTgt] = Lanefront.Sim.UnitState.Moving; world.Units.DeployRemaining[sEnSkyTgt] = 0f;
                int sEnMor = world.Units.Spawn(1, 1, in uMortar, 12.2f, out ushort idEnMor); world.Units.State[sEnMor] = Lanefront.Sim.UnitState.Moving; world.Units.DeployRemaining[sEnMor] = 0f;
                // Push an immediate snapshot so replica has initial units cleanly
                link.RequestInitialSync();

                Light sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.color = new Color(1f, 0.97f, 0.90f);
                sun.intensity = 1.65f;
                sun.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
                Light fill = fillGo.AddComponent<Light>();
                fill.type = LightType.Directional;
                fill.color = new Color(0.68f, 0.84f, 1.0f);
                fill.intensity = 0.72f;
                fill.transform.rotation = Quaternion.Euler(35f, 145f, 0f);

                Camera cam = camGo.AddComponent<Camera>();
                cam.scene = scene;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.16f, 0.19f, 0.24f, 1f);
                cam.fieldOfView = 34f;
                cam.nearClipPlane = 0.02f;
                cam.farClipPlane = 20f;

                string outDir = @"C:\Users\Harshal\.gemini\antigravity\brain\de821f46-1cba-4ff7-b2e2-127bfaeeeb8e\scratch";
                void Snap(Vector3 pos, Vector3 lookAt, string fname)
                {
                    cam.transform.position = pos;
                    cam.transform.LookAt(lookAt, Vector3.up);
                    rt = RenderTexture.GetTemporary(1280, 960, 24, RenderTextureFormat.ARGB32);
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = null;
                    RenderTexture prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex = new Texture2D(1280, 960, TextureFormat.RGBA32, false);
                    tex.ReadPixels(new Rect(0, 0, 1280, 960), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    File.WriteAllBytes(Path.Combine(outDir, fname), tex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(tex); tex = null;
                    RenderTexture.ReleaseTemporary(rt); rt = null;
                }

                // Warm up shaders
                cam.transform.position = new Vector3(0f, 0.6f, -0.6f);
                cam.transform.LookAt(Vector3.zero, Vector3.up);
                rt = RenderTexture.GetTemporary(128, 128, 16, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                for (int w = 0; w < 4; w++) cam.Render();
                cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt); rt = null;

                float dt = 0.05f;
                float minBridgeY = float.MaxValue;
                float maxBridgeY = float.MinValue;
                float min2DDistSim = float.MaxValue;
                string minPairInfo = "none";
                float maxLateralJumpPerStep = 0f;
                var prevVisXById = new System.Collections.Generic.Dictionary<ushort, float>(32);
                bool skyEnteredAttack = false;
                bool bulwarkOnBridgeShot = false;
                bool clashShot = false;
                bool skyFlyShot = false;
                bool skyAttackShot = false;

                for (int step = 0; step < 160; step++) // 8.0 seconds simulated gameplay
                {
                    link.Tick(dt);
                    replica.AdvanceFrame(dt);

                    // Step animators manually in Editor batchmode just like runtime frame update
                    viewMgr.SyncAndRender(replica.UnitCount, replica.GetUnit, dt, cam.transform, out _, out _, out _, out _);
                    kingA?.UpdateBase(replica.BaseHpA, replica.BaseMaxHpA, dt, cam.transform);
                    kingB?.UpdateBase(replica.BaseHpB, replica.BaseMaxHpB, dt, cam.transform);
                    leftA?.UpdateBase(replica.LeftTowerHpA, replica.SideTowerMaxHp, dt, cam.transform);
                    rightA?.UpdateBase(replica.RightTowerHpA, replica.SideTowerMaxHp, dt, cam.transform);
                    leftB?.UpdateBase(replica.LeftTowerHpB, replica.SideTowerMaxHp, dt, cam.transform);
                    rightB?.UpdateBase(replica.RightTowerHpB, replica.SideTowerMaxHp, dt, cam.transform);
                    bool captureSkyPeak = false;
                    for (int ui = 0; ui < replica.UnitCount; ui++)
                    {
                        var st = replica.GetUnit(ui);
                        var uv = viewMgr.TryGetActiveView(st.UnitId);
                        if (uv == null) continue;
                        Animator an = uv.GetComponentInChildren<Animator>();
                        if (an != null && an.isActiveAndEnabled)
                        {
                            an.Update(dt);
                            if (st.UnitId == idSky)
                            {
                                var info = an.GetCurrentAnimatorStateInfo(0);
                                var clips = an.GetCurrentAnimatorClipInfo(0);
                                string cname = clips.Length > 0 && clips[0].clip != null ? clips[0].clip.name : "none";
                                if (info.IsName("Attack"))
                                {
                                    skyEnteredAttack = true;
                                    if (info.normalizedTime >= 0.35f) captureSkyPeak = true;
                                }
                                if (step % 5 == 0 || info.IsName("Attack"))
                                {
                                    Debug.Log($"[SKY_ANIM] t={step * dt:F2}s state={st.State} s={st.InterpolatedS:F2} animStateAttack={info.IsName("Attack")} animStateMove={info.IsName("Move")} clip='{cname}' normT={info.normalizedTime:F2}");
                                }
                            }
                        }

                        if (st.UnitId == idBul && Mathf.Abs(st.InterpolatedS - 8.0f) < 0.8f)
                        {
                            float localY = mapper.BattlefieldRoot.InverseTransformPoint(uv.transform.position).y;
                            minBridgeY = Mathf.Min(minBridgeY, localY);
                            maxBridgeY = Mathf.Max(maxBridgeY, localY);
                            if (!bulwarkOnBridgeShot && st.InterpolatedS >= 7.35f)
                            {
                                bulwarkOnBridgeShot = true;
                                Snap(mapper.SimPosToWorld(-1.6f, 7.6f, 0.9f), mapper.SimPosToWorld(-2.5f, 8.0f, 0.45f), "playtest_bridge_bulwark.png");
                            }
                        }
                    }

                    // Check minimum 2D gap between every pair of ground units AND lateral smoothness
                    for (int a = 0; a < replica.UnitCount; a++)
                    {
                        var sa = replica.GetUnit(a);
                        var va = viewMgr.TryGetActiveView(sa.UnitId);
                        if (va == null || sa.Layer != Lanefront.Sim.UnitLayer.Ground) continue;
                        Vector3 pa = mapper.BattlefieldRoot.InverseTransformPoint(va.GetVisualWorldPosition());
                        if (prevVisXById.TryGetValue(sa.UnitId, out float px))
                        {
                            float dxStep = Mathf.Abs(pa.x - px);
                            if (dxStep > maxLateralJumpPerStep)
                            {
                                maxLateralJumpPerStep = dxStep;
                                if (dxStep > 0.24f) Debug.Log($"[LAT_JUMP] t={step * dt:F2}s id={sa.UnitId}(def{sa.DefId},{sa.State}) px={px:F3}->x={pa.x:F3} jump={dxStep:F3}");
                            }
                        }
                        prevVisXById[sa.UnitId] = pa.x;

                        for (int b = a + 1; b < replica.UnitCount; b++)
                        {
                            var sb = replica.GetUnit(b);
                            var vb = viewMgr.TryGetActiveView(sb.UnitId);
                            if (vb == null || sb.Layer != Lanefront.Sim.UnitLayer.Ground) continue;
                            Vector3 pb = mapper.BattlefieldRoot.InverseTransformPoint(vb.GetVisualWorldPosition());
                            float d = Vector2.Distance(new Vector2(pa.x, pa.z), new Vector2(pb.x, pb.z));
                            if (d < 0.25f)
                            {
                                Debug.Log($"[PAIR_CLOSE] t={step * dt:F2}s d={d:F3} idA={sa.UnitId}(def{sa.DefId},{sa.State},s={sa.InterpolatedS:F2}) pa=({pa.x:F2},{pa.z:F2}) idB={sb.UnitId}(def{sb.DefId},{sb.State},s={sb.InterpolatedS:F2}) pb=({pb.x:F2},{pb.z:F2})");
                            }
                            if (d < min2DDistSim)
                            {
                                min2DDistSim = d;
                                minPairInfo = $"t={step * dt:F2}s idA={sa.UnitId}(def{sa.DefId},{sa.State}) idB={sb.UnitId}(def{sb.DefId},{sb.State}) pa=({pa.x:F2},{pa.z:F2}) pb=({pb.x:F2},{pb.z:F2})";
                            }
                        }
                    }

                    if (!clashShot && step == 64) // ~3.2s when units clash around bridge/river
                    {
                        clashShot = true;
                        Snap(mapper.SimPosToWorld(-1.45f, 6.2f, 1.3f), mapper.SimPosToWorld(-2.5f, 8.2f, 0.25f), "playtest_clash_closeup.png");
                    }
                    if (!skyFlyShot && step == 10) // ~0.50s while Skyraider is gliding forward over the arena
                    {
                        skyFlyShot = true;
                        var sv = viewMgr.TryGetActiveView(idSky);
                        if (sv != null)
                        {
                            var h = FindDeep(sv.transform, "hips");
                            var ch = FindDeep(sv.transform, "chest");
                            var uar = FindDeep(sv.transform, "upperarm.r");
                            var an = sv.GetComponentInChildren<Animator>();
                            var ci = an != null && an.GetCurrentAnimatorClipInfo(0).Length > 0 ? an.GetCurrentAnimatorClipInfo(0)[0].clip.name : "none";
                            Debug.Log($"[SKY_BONES_FLY] clip='{ci}' hips={(h?h.localEulerAngles.ToString("F1"):"?")} chest={(ch?ch.localEulerAngles.ToString("F1"):"?")} armR={(uar?uar.localEulerAngles.ToString("F1"):"?")}");
                            Snap(sv.transform.position + new Vector3(0.28f, 0.05f, 0.02f), sv.transform.position + Vector3.up * 0.01f, "playtest_skyraider_fly.png");
                        }
                    }
                    if (!skyAttackShot && captureSkyPeak)
                    {
                        skyAttackShot = true;
                        var sv = viewMgr.TryGetActiveView(idSky);
                        if (sv != null)
                        {
                            var h = FindDeep(sv.transform, "hips");
                            var ch = FindDeep(sv.transform, "chest");
                            var uar = FindDeep(sv.transform, "upperarm.r");
                            var an = sv.GetComponentInChildren<Animator>();
                            var ci = an != null && an.GetCurrentAnimatorClipInfo(0).Length > 0 ? an.GetCurrentAnimatorClipInfo(0)[0].clip.name : "none";
                            Debug.Log($"[SKY_BONES_ATK] clip='{ci}' hips={(h?h.localEulerAngles.ToString("F1"):"?")} chest={(ch?ch.localEulerAngles.ToString("F1"):"?")} armR={(uar?uar.localEulerAngles.ToString("F1"):"?")}");
                            Snap(sv.transform.position + new Vector3(0.28f, 0.05f, 0.06f), sv.transform.position + Vector3.up * 0.015f, "playtest_skyraider_attack.png");
                        }
                    }
                }

                Debug.Log($"[PLAYTEST_SUMMARY] bridgeY=({minBridgeY:F3}..{maxBridgeY:F3}) min2DGroundPairDist={min2DDistSim:F3} [{minPairInfo}] maxLatJump={maxLateralJumpPerStep:F3} skyEnteredAttack={skyEnteredAttack}");
                replica.Detach(link);
                viewMgr.ResetAll();

                // 3. Automated full-match soak + spell/tower/rematch regression check (simulates 60s of full combat across all 12 cards)
                var soakLink = new Lanefront.Net.LocalMatchLink(in rules, Lanefront.Sim.Ai.AiDifficulty.Hard, 101u, 202u, skipCountdown: true, Lanefront.Sim.SimConstants.DefaultDeckMask);
                var soakReplica = new Lanefront.Net.ClientReplica(in rules);
                soakReplica.Attach(soakLink);
                var soakViewMgr = new Lanefront.Presentation.UnitViewManager(poolRoot.transform, mapper, cfg, in rules, kingA, kingB);
                soakViewMgr.BindSideTowers(leftA, rightA, leftB, rightB);
                int attackEvents = 0;
                int dieEvents = 0;
                int spellEvents = 0;
                soakLink.EventReceived += ev =>
                {
                    soakViewMgr.HandleSimEvent(in ev);
                    if (ev.Type == Lanefront.Sim.MatchEventType.UnitAttacked) attackEvents++;
                    else if (ev.Type == Lanefront.Sim.MatchEventType.UnitDied) dieEvents++;
                    else if (ev.Type == Lanefront.Sim.MatchEventType.SpellCast) spellEvents++;
                };
                soakLink.RequestInitialSync();

                var sworld = soakLink.Runner.World;
                for (int t = 0; t < 1000; t++) // 50s live battle
                {
                    if (t % 50 == 10 && sworld.Phase == Lanefront.Sim.MatchPhase.Regulation)
                    {
                        byte slotIdx = (byte)((t / 50) % 4);
                        byte laneIdx = (byte)((t / 50) % 2);
                        byte cardId = sworld.GetPlayer(0).Hand[slotIdx];
                        bool isSpell = rules.TryGetCard(cardId, out var cstat) && cstat.Kind != Lanefront.Sim.CardKind.Unit;
                        float dpos = isSpell ? 10.5f : 3.5f;
                        soakLink.Send(new Lanefront.Sim.PlayCardCommand(0, slotIdx, laneIdx, dpos));
                    }
                    soakLink.Tick(0.05f);
                    soakReplica.AdvanceFrame(0.05f);
                    soakViewMgr.SyncAndRender(soakReplica.UnitCount, soakReplica.GetUnit, 0.05f, cam.transform, out _, out _, out _, out _);
                }

                soakViewMgr.ResetAll();
                soakReplica.Reset();
                soakLink.RequestRematch(303u, 404u, skipCountdown: true);
                soakLink.RequestInitialSync();
                soakLink.Tick(0.05f);
                soakReplica.AdvanceFrame(0.05f);
                Debug.Log($"[PLAYTEST_SOAK] phase={soakReplica.Phase} tick={soakReplica.LatestTick} activeUnitsAfterRematch={soakReplica.UnitCount} attacks={attackEvents} deaths={dieEvents} spells={spellEvents}");
                soakReplica.Detach(soakLink);
            }
            finally
            {
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(poolRoot);
                UnityEngine.Object.DestroyImmediate(camGo);
                UnityEngine.Object.DestroyImmediate(sunGo);
                UnityEngine.Object.DestroyImmediate(fillGo);
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static void ResolveIconGradient(byte id, out Color top, out Color bot)
        {
            switch (id)
            {
                case 0:  ColorUtility.TryParseHtmlString("#4DA6FF", out top); ColorUtility.TryParseHtmlString("#1A55B8", out bot); break;
                case 1:  ColorUtility.TryParseHtmlString("#4ADE80", out top); ColorUtility.TryParseHtmlString("#15803D", out bot); break;
                case 2:  ColorUtility.TryParseHtmlString("#34D399", out top); ColorUtility.TryParseHtmlString("#047857", out bot); break;
                case 3:  ColorUtility.TryParseHtmlString("#94A3B8", out top); ColorUtility.TryParseHtmlString("#334155", out bot); break;
                case 4:  ColorUtility.TryParseHtmlString("#FBBF24", out top); ColorUtility.TryParseHtmlString("#B45309", out bot); break;
                case 5:  ColorUtility.TryParseHtmlString("#2DD4BF", out top); ColorUtility.TryParseHtmlString("#0F766E", out bot); break;
                case 6:  ColorUtility.TryParseHtmlString("#78716C", out top); ColorUtility.TryParseHtmlString("#292524", out bot); break;
                case 7:  ColorUtility.TryParseHtmlString("#F87171", out top); ColorUtility.TryParseHtmlString("#991B1B", out bot); break;
                default: ColorUtility.TryParseHtmlString("#FCD34D", out top); ColorUtility.TryParseHtmlString("#B45309", out bot); break;
            }
        }

        static Dictionary<string, AnimationClip> CollectAllClips()
        {
            var dict = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            string[] guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { AnimFolder });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                UnityEngine.Object[] objs = AssetDatabase.LoadAllAssetsAtPath(path);
                for (int j = 0; j < objs.Length; j++)
                {
                    if (objs[j] is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                    {
                        dict[clip.name] = clip;
                    }
                }
            }
            return dict;
        }

        static AnimationClip FindClip(Dictionary<string, AnimationClip> dict, string suffix)
        {
            if (dict.TryGetValue(suffix, out AnimationClip exact))
            {
                return exact;
            }

            foreach (var kv in dict)
            {
                if (kv.Key.EndsWith("|" + suffix, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(kv.Key, suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return kv.Value;
                }
            }

            return null;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using CartoonFX;
using Lanefront.App;
using Lanefront.Presentation;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Lanefront.App.Editor
{
    /// <summary>
    /// Creates AR/URP-safe Prefab Variants + cloned URP materials under Assets/_Project/Art/Vfx/Mapped/,
    /// populates Assets/_Project/Data/VFX/ToyVfxCatalog.asset, and auto-wires MatchInstaller in Match scenes.
    /// </summary>
    public static class ToyVfxCatalogBuilder
    {
        public const string CatalogAssetPath = "Assets/_Project/Data/VFX/ToyVfxCatalog.asset";
        public const string MappedRootDir = "Assets/_Project/Art/Vfx/Mapped";
        public const string MappedMaterialsDir = "Assets/_Project/Art/Vfx/Mapped/Materials";

        const string MatchFlatScenePath = "Assets/_Project/Scenes/Match_Flat.unity";
        const string MatchArScenePath = "Assets/_Project/Scenes/Match_AR.unity";

        // Approved Source Prefabs
        const string SrcTroopSpawnDust = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Misc/CFXR Magic Poof.prefab";
        const string SrcRangedHit = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Impacts/CFXR Hit D 3D (Yellow).prefab";
        const string SrcFireballImpact = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Explosions/CFXR3 Fire Explosion B.prefab";
        const string SrcFrostImpact = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Ice/CFXR3 Hit Ice B (Air).prefab";
        const string SrcFrostStatusLoop = "Assets/Hovl Studio/Magic effects pack/Prefabs/Hits and explosions/Snow hit.prefab";
        const string SrcRageAuraLoop = "Assets/Hovl Studio/Magic effects pack/Prefabs/Character auras/Star aura.prefab";
        const string SrcHealPulse = "Assets/Hovl Studio/Magic effects pack/Prefabs/Character auras/Healing.prefab";
        const string SrcUnitDeath = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Eerie/CFXR2 Souls Escape.prefab";
        const string SrcTowerHit = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Explosions/CFXR Explosion 1.prefab";
        const string SrcTowerExplosion = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Explosions/CFXR2 WW Explosion.prefab";
        const string SrcTowerFirework = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Explosions/CFXR4 Firework 1 Cyan-Purple (HDR).prefab";
        const string SrcFrostZoneCircle = "Assets/Hovl Studio/Magic effects pack/Prefabs/Magic circles/Freeze circle.prefab";
        const string SrcRageZoneCircle = "Assets/Hovl Studio/Magic effects pack/Prefabs/Magic circles/Magic circle 2.prefab";

        [MenuItem("ARRoyale/VFX/Build & Auto-Map ToyVfxCatalog")]
        public static void BuildFromMenu()
        {
            BuildAndAutoMap();
        }

        /// <summary>Headless CLI entrypoint for unity run -executeMethod.</summary>
        public static void RunBatch()
        {
            try
            {
                BuildAndAutoMap();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ToyVfxCatalogBuilder] Failed: {ex}");
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Builds all 10 AR/URP-safe Variants, populates ToyVfxCatalog.asset, and wires Match_Flat & Match_AR.</summary>
        public static ToyVfxCatalog BuildAndAutoMap()
        {
            EnsureFolder("Assets/_Project/Data", "VFX");
            EnsureFolder("Assets/_Project/Art", "Vfx");
            EnsureFolder("Assets/_Project/Art/Vfx", "Mapped");
            EnsureFolder(MappedRootDir, "Materials");

            Shader urpParticleUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (urpParticleUnlit == null)
            {
                throw new InvalidOperationException("Shader 'Universal Render Pipeline/Particles/Unlit' not found.");
            }

            var matCache = new Dictionary<Material, Material>();

            GameObject troopSpawnDust = BuildVariant(SrcTroopSpawnDust, $"{MappedRootDir}/Vfx_TroopSpawnDust.prefab", urpParticleUnlit, matCache, null);
            GameObject rangedHit = BuildVariant(SrcRangedHit, $"{MappedRootDir}/Vfx_RangedHit.prefab", urpParticleUnlit, matCache, null);
            GameObject fireballImpact = BuildVariant(SrcFireballImpact, $"{MappedRootDir}/Vfx_FireballImpact.prefab", urpParticleUnlit, matCache, null);
            GameObject frostImpact = BuildVariant(SrcFrostImpact, $"{MappedRootDir}/Vfx_FrostImpact.prefab", urpParticleUnlit, matCache, null);
            GameObject frostStatusLoop = BuildVariant(SrcFrostStatusLoop, $"{MappedRootDir}/Vfx_FrostStatusLoop.prefab", urpParticleUnlit, matCache, ConfigureSubtleFrostStatusLoop);
            GameObject rageAuraLoop = BuildVariant(SrcRageAuraLoop, $"{MappedRootDir}/Vfx_RageAuraLoop.prefab", urpParticleUnlit, matCache, ConfigureLoopingAura);
            GameObject healPulse = BuildVariant(SrcHealPulse, $"{MappedRootDir}/Vfx_HealPulse.prefab", urpParticleUnlit, matCache, ConfigureOneShotPulse);
            GameObject unitDeath = BuildVariant(SrcUnitDeath, $"{MappedRootDir}/Vfx_UnitDeath.prefab", urpParticleUnlit, matCache, null);
            GameObject towerHit = BuildVariant(SrcTowerHit, $"{MappedRootDir}/Vfx_TowerHit.prefab", urpParticleUnlit, matCache, null);
            GameObject towerCollapse = BuildLayeredTowerCollapseVariant(urpParticleUnlit, matCache);
            GameObject frostZoneCircle = BuildVariant(SrcFrostZoneCircle, $"{MappedRootDir}/Vfx_FrostZoneCircle.prefab", urpParticleUnlit, matCache, ConfigureSpellZoneCircle);
            GameObject rageZoneCircle = BuildVariant(SrcRageZoneCircle, $"{MappedRootDir}/Vfx_RageZoneCircle.prefab", urpParticleUnlit, matCache, ConfigureSpellZoneCircle);

            ToyVfxCatalog catalog = AssetDatabase.LoadAssetAtPath<ToyVfxCatalog>(CatalogAssetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ToyVfxCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogAssetPath);
            }

            var entries = new List<VfxEntry>(12)
            {
                VfxEntry.CreateDefault(VfxEventType.TroopSpawnDust, troopSpawnDust, scaleMultiplier: 0.18f, yOffset: 0.05f, fallbackLifetime: 1.6f, prewarmCount: 6),
                VfxEntry.CreateDefault(VfxEventType.RangedHit, rangedHit, scaleMultiplier: 0.15f, yOffset: 0.0f, fallbackLifetime: 1.0f, prewarmCount: 8),
                VfxEntry.CreateDefault(VfxEventType.FireballImpact, fireballImpact, scaleMultiplier: 0.34f, yOffset: 0.08f, fallbackLifetime: 2.0f, prewarmCount: 3),
                VfxEntry.CreateDefault(VfxEventType.FrostImpact, frostImpact, scaleMultiplier: 0.34f, yOffset: 0.08f, fallbackLifetime: 1.6f, prewarmCount: 3),
                VfxEntry.CreateDefault(VfxEventType.FrostStatusLoop, frostStatusLoop, scaleMultiplier: 0.55f, yOffset: 0.55f, fallbackLifetime: 6.0f, prewarmCount: 6),
                VfxEntry.CreateDefault(VfxEventType.RageAuraLoop, rageAuraLoop, scaleMultiplier: 0.55f, yOffset: 0.15f, fallbackLifetime: 4.5f, prewarmCount: 6),
                VfxEntry.CreateDefault(VfxEventType.HealPulse, healPulse, scaleMultiplier: 0.20f, yOffset: 0.0f, fallbackLifetime: 0.95f, prewarmCount: 4),
                VfxEntry.CreateDefault(VfxEventType.UnitDeath, unitDeath, scaleMultiplier: 0.22f, yOffset: 0.18f, fallbackLifetime: 2.2f, prewarmCount: 6),
                VfxEntry.CreateDefault(VfxEventType.TowerHit, towerHit, scaleMultiplier: 0.18f, yOffset: 0.0f, fallbackLifetime: 2.2f, prewarmCount: 4),
                VfxEntry.CreateDefault(VfxEventType.TowerCollapse, towerCollapse, scaleMultiplier: 0.32f, yOffset: 0.65f, fallbackLifetime: 2.5f, prewarmCount: 2),
                VfxEntry.CreateDefault(VfxEventType.FrostZoneCircle, frostZoneCircle, scaleMultiplier: 0.50f, yOffset: 0.04f, fallbackLifetime: 6.0f, prewarmCount: 2),
                VfxEntry.CreateDefault(VfxEventType.RageZoneCircle, rageZoneCircle, scaleMultiplier: 1.25f, yOffset: 0.04f, fallbackLifetime: 4.5f, prewarmCount: 2),
            };

            catalog.SetEntries(entries);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(CatalogAssetPath, ImportAssetOptions.ForceSynchronousImport);

            WireCatalogIntoMatchScene(MatchFlatScenePath);
            WireCatalogIntoMatchScene(MatchArScenePath);

            AssetDatabase.SaveAssets();
            Debug.Log($"[ToyVfxCatalogBuilder] Built {entries.Count} AR/URP-safe VFX Variants and populated {CatalogAssetPath}.");
            return catalog;
        }

        static GameObject BuildVariant(
            string sourcePrefabPath,
            string targetVariantPath,
            Shader urpParticleUnlit,
            Dictionary<Material, Material> matCache,
            Action<GameObject> customize)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePrefabPath);
            if (source == null)
            {
                throw new FileNotFoundException($"Source VFX prefab not found: {sourcePrefabPath}", sourcePrefabPath);
            }

            GameObject instance = PrefabUtility.InstantiatePrefab(source) as GameObject;
            if (instance == null)
            {
                throw new InvalidOperationException($"Failed to instantiate prefab: {sourcePrefabPath}");
            }

            try
            {
                SanitizeHierarchyForArAndUrp(instance, urpParticleUnlit, matCache);
                customize?.Invoke(instance);

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, targetVariantPath, out bool success);
                if (!success || saved == null)
                {
                    throw new InvalidOperationException($"Failed to save Prefab Variant at {targetVariantPath}");
                }

                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        static GameObject BuildLayeredTowerCollapseVariant(
            Shader urpParticleUnlit,
            Dictionary<Material, Material> matCache)
        {
            string targetPath = $"{MappedRootDir}/Vfx_TowerCollapse.prefab";
            GameObject explosionSrc = AssetDatabase.LoadAssetAtPath<GameObject>(SrcTowerExplosion);
            GameObject fireworkSrc = AssetDatabase.LoadAssetAtPath<GameObject>(SrcTowerFirework);
            if (explosionSrc == null || fireworkSrc == null)
            {
                throw new InvalidOperationException("Missing TowerCollapse source prefabs (CFXR2 WW Explosion or CFXR4 Firework 1).");
            }

            var root = new GameObject("Vfx_TowerCollapse");
            try
            {
                GameObject explosion = PrefabUtility.InstantiatePrefab(explosionSrc, root.transform) as GameObject;
                if (explosion != null)
                {
                    explosion.name = "Explosion";
                    explosion.transform.localPosition = Vector3.zero;
                    explosion.transform.localRotation = Quaternion.identity;
                    explosion.transform.localScale = Vector3.one;
                }

                GameObject firework = PrefabUtility.InstantiatePrefab(fireworkSrc, root.transform) as GameObject;
                if (firework != null)
                {
                    firework.name = "Firework";
                    firework.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                    firework.transform.localRotation = Quaternion.identity;
                    firework.transform.localScale = new Vector3(1.15f, 1.15f, 1.15f);
                }

                SanitizeHierarchyForArAndUrp(root, urpParticleUnlit, matCache);

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, targetPath, out bool success);
                if (!success || saved == null)
                {
                    throw new InvalidOperationException($"Failed to save layered TowerCollapse prefab at {targetPath}");
                }

                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static void SanitizeHierarchyForArAndUrp(
            GameObject root,
            Shader urpParticleUnlit,
            Dictionary<Material, Material> matCache)
        {
            // 1. Force Hierarchy scaling and pooled-safe StopAction on every ParticleSystem.
            ParticleSystem[] systems = root.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem.MainModule main = systems[i].main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.stopAction = ParticleSystemStopAction.None;
                main.playOnAwake = false;
            }

            // 2. Clean all CFXR_Effect components: Disable instead of Destroy, no cameraShake, no animatedLights.
            CFXR_Effect[] cfxrs = root.GetComponentsInChildren<CFXR_Effect>(true);
            for (int i = 0; i < cfxrs.Length; i++)
            {
                CFXR_Effect fx = cfxrs[i];
                fx.clearBehavior = CFXR_Effect.ClearBehavior.Disable;
                if (fx.cameraShake != null)
                {
                    fx.cameraShake.enabled = false;
                }
                fx.animatedLights = Array.Empty<CFXR_Effect.AnimatedLight>();
            }

            // 3. Disable all dynamic Light components for mobile ARCore URP fill-rate safety.
            Light[] lights = root.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                lights[i].enabled = false;
            }

            // 4. Clone any Built-in / legacy materials into URP/Particles/Unlit variants.
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material srcMat = mats[m];
                    if (srcMat == null)
                    {
                        continue;
                    }

                    string shaderName = srcMat.shader != null ? srcMat.shader.name : string.Empty;
                    bool isUrpOrCfxr = shaderName.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal) ||
                                       shaderName.StartsWith("Cartoon FX/", StringComparison.Ordinal);
                    if (!isUrpOrCfxr)
                    {
                        mats[m] = GetOrCreateUrpParticleMaterial(srcMat, urpParticleUnlit, matCache);
                        changed = true;
                    }
                }

                if (changed)
                {
                    r.sharedMaterials = mats;
                }
            }
        }

        static Material GetOrCreateUrpParticleMaterial(
            Material sourceMat,
            Shader urpParticleUnlit,
            Dictionary<Material, Material> cache)
        {
            if (cache.TryGetValue(sourceMat, out Material cached) && cached != null)
            {
                return cached;
            }

            string safeName = SanitizeFileName(sourceMat.name);
            string targetMatPath = $"{MappedMaterialsDir}/{safeName}_URP.mat";
            Material urpMat = AssetDatabase.LoadAssetAtPath<Material>(targetMatPath);
            if (urpMat == null)
            {
                urpMat = new Material(urpParticleUnlit)
                {
                    name = $"{safeName}_URP"
                };
                AssetDatabase.CreateAsset(urpMat, targetMatPath);
            }
            else if (urpMat.shader != urpParticleUnlit)
            {
                urpMat.shader = urpParticleUnlit;
            }

            // Detect Additive vs Alpha Blend accurately from original Built-in shader/properties.
            string origShader = sourceMat.shader != null ? sourceMat.shader.name : string.Empty;
            float origMode = sourceMat.HasProperty("_Mode") ? sourceMat.GetFloat("_Mode") : -1f;
            int origDstBlend = sourceMat.HasProperty("_DstBlend") ? Mathf.RoundToInt(sourceMat.GetFloat("_DstBlend")) : (int)BlendMode.OneMinusSrcAlpha;

            bool isAdditive = origShader.IndexOf("Add", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              origDstBlend == (int)BlendMode.One ||
                              Mathf.Approximately(origMode, 4f);

            Texture mainTex = sourceMat.HasProperty("_MainTex") ? sourceMat.GetTexture("_MainTex") : null;
            Vector2 texScale = sourceMat.HasProperty("_MainTex") ? sourceMat.GetTextureScale("_MainTex") : Vector2.one;
            Vector2 texOffset = sourceMat.HasProperty("_MainTex") ? sourceMat.GetTextureOffset("_MainTex") : Vector2.zero;

            Color tint = Color.white;
            if (sourceMat.HasProperty("_Color"))
            {
                tint = sourceMat.GetColor("_Color");
            }
            else if (sourceMat.HasProperty("_TintColor"))
            {
                tint = sourceMat.GetColor("_TintColor");
            }

            urpMat.SetTexture("_BaseMap", mainTex);
            urpMat.SetTextureScale("_BaseMap", texScale);
            urpMat.SetTextureOffset("_BaseMap", texOffset);
            urpMat.SetColor("_BaseColor", tint);

            // Surface = Transparent (1), Blend = Additive (2) or Alpha (0)
            urpMat.SetFloat("_Surface", 1f);
            urpMat.SetFloat("_Blend", isAdditive ? 2f : 0f);
            urpMat.SetFloat("_BlendOp", 0f);
            urpMat.SetFloat("_ZWrite", 0f);
            urpMat.SetFloat("_AlphaClip", 0f);
            urpMat.SetFloat("_ColorMode", 0f); // Multiply particle color * material BaseColor
            if (sourceMat.HasProperty("_Cull"))
            {
                urpMat.SetFloat("_Cull", sourceMat.GetFloat("_Cull"));
            }

            // Soft Particles OFF + Camera Fading OFF + Distortion OFF for Mobile_RPAsset (RequireDepthTexture = 0)
            urpMat.SetFloat("_SoftParticlesEnabled", 0f);
            urpMat.SetFloat("_CameraFadingEnabled", 0f);
            urpMat.SetFloat("_DistortionEnabled", 0f);

            // Let URP's ParticleGUI configure RenderType, keywords, and queue first, then lock Blend factors.
            BaseShaderGUI.SetMaterialKeywords(urpMat, null, ParticleGUI.SetMaterialKeywords);

            urpMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            urpMat.SetFloat("_DstBlend", isAdditive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            urpMat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            urpMat.SetFloat("_DstBlendAlpha", isAdditive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            CoreUtils.SetKeyword(urpMat, "_SURFACE_TYPE_TRANSPARENT", true);
            CoreUtils.SetKeyword(urpMat, "_SOFTPARTICLES_ON", false);
            CoreUtils.SetKeyword(urpMat, "_FADING_ON", false);
            CoreUtils.SetKeyword(urpMat, "_ALPHAPREMULTIPLY_ON", false);
            CoreUtils.SetKeyword(urpMat, "_ALPHAMODULATE_ON", false);
            urpMat.renderQueue = (int)RenderQueue.Transparent;

            EditorUtility.SetDirty(urpMat);
            cache[sourceMat] = urpMat;
            return urpMat;
        }

        static void ConfigureSubtleFrostStatusLoop(GameObject root)
        {
            // Snow hit.prefab children: Sparks, Snow hit, Smoke, Glow, Flash.
            // Disable impact Flash, Glow, and burst Sparks; convert Snow hit + Smoke into gentle continuous chilled emitters.
            ParticleSystem[] systems = root.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                string n = ps.gameObject.name;
                if (n.IndexOf("Flash", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Sparks", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    ParticleSystem.EmissionModule emOff = ps.emission;
                    emOff.enabled = false;
                    emOff.burstCount = 0;
                    ps.gameObject.SetActive(false);
                    continue;
                }

                ParticleSystem.MainModule main = ps.main;
                main.loop = true;
                main.duration = 2.0f;

                ParticleSystem.EmissionModule em = ps.emission;
                em.enabled = true;
                em.burstCount = 0;

                if (n.IndexOf("Smoke", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    em.rateOverTime = 4.5f;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.2f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.55f);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.86f, 1.0f, 0.24f));
                }
                else
                {
                    // Gentle falling/drifting icy snowflakes
                    em.rateOverTime = 9.0f;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.40f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.15f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.68f, 0.94f, 1.0f, 0.90f));
                }
            }
        }

        static void ConfigureLoopingAura(GameObject root)
        {
            ParticleSystem[] systems = root.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem.MainModule main = systems[i].main;
                main.loop = true;
            }
        }

        static void ConfigureSpellZoneCircle(GameObject root)
        {
            ParticleSystem[] systems = root.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                ParticleSystem.MainModule main = ps.main;
                main.loop = true;

                bool isLightGlow = ps.gameObject.name.IndexOf("Light", StringComparison.OrdinalIgnoreCase) >= 0;
                float rgbScale = isLightGlow ? 0.34f : 0.48f;
                float alphaScale = isLightGlow ? 0.28f : 0.68f;
                main.startColor = ScaleMinMaxGradient(main.startColor, rgbScale, alphaScale);
            }
        }

        static ParticleSystem.MinMaxGradient ScaleMinMaxGradient(ParticleSystem.MinMaxGradient grad, float rgbScale, float alphaScale)
        {
            switch (grad.mode)
            {
                case ParticleSystemGradientMode.Color:
                    grad.color = ScaleColor(grad.color, rgbScale, alphaScale);
                    break;
                case ParticleSystemGradientMode.TwoColors:
                    grad.colorMin = ScaleColor(grad.colorMin, rgbScale, alphaScale);
                    grad.colorMax = ScaleColor(grad.colorMax, rgbScale, alphaScale);
                    break;
                case ParticleSystemGradientMode.Gradient:
                case ParticleSystemGradientMode.RandomColor:
                    grad.gradient = ScaleGradient(grad.gradient, rgbScale, alphaScale);
                    break;
                case ParticleSystemGradientMode.TwoGradients:
                    grad.gradientMin = ScaleGradient(grad.gradientMin, rgbScale, alphaScale);
                    grad.gradientMax = ScaleGradient(grad.gradientMax, rgbScale, alphaScale);
                    break;
            }

            return grad;
        }

        static Color ScaleColor(Color c, float rgbScale, float alphaScale)
        {
            return new Color(c.r * rgbScale, c.g * rgbScale, c.b * rgbScale, Mathf.Clamp01(c.a * alphaScale));
        }

        static Gradient ScaleGradient(Gradient src, float rgbScale, float alphaScale)
        {
            if (src == null)
            {
                return null;
            }

            GradientColorKey[] cKeys = src.colorKeys;
            for (int i = 0; i < cKeys.Length; i++)
            {
                cKeys[i].color = new Color(cKeys[i].color.r * rgbScale, cKeys[i].color.g * rgbScale, cKeys[i].color.b * rgbScale, cKeys[i].color.a);
            }

            GradientAlphaKey[] aKeys = src.alphaKeys;
            for (int i = 0; i < aKeys.Length; i++)
            {
                aKeys[i].alpha = Mathf.Clamp01(aKeys[i].alpha * alphaScale);
            }

            var dst = new Gradient();
            dst.SetKeys(cKeys, aKeys);
            dst.mode = src.mode;
            return dst;
        }

        static void ConfigureOneShotPulse(GameObject root)
        {
            ParticleSystem[] systems = root.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem.MainModule main = systems[i].main;
                main.loop = false;
                if (main.duration > 0.75f)
                {
                    main.duration = 0.65f;
                }
            }
        }

        static void WireCatalogIntoMatchScene(string scenePath)
        {
            if (!File.Exists(scenePath))
            {
                return;
            }

            Scene opened = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            ToyVfxCatalog persisted = AssetDatabase.LoadAssetAtPath<ToyVfxCatalog>(CatalogAssetPath);
            if (persisted == null)
            {
                throw new InvalidOperationException($"Failed to reload persisted ToyVfxCatalog at {CatalogAssetPath}");
            }

            MatchInstaller installer = UnityEngine.Object.FindFirstObjectByType<MatchInstaller>(FindObjectsInactive.Include);
            if (installer == null)
            {
                throw new InvalidOperationException($"No MatchInstaller found in scene {scenePath}");
            }

            installer.ConfigureVfxCatalog(persisted);
            var so = new SerializedObject(installer);
            so.Update();
            SerializedProperty prop = so.FindProperty("_vfxCatalog");
            if (prop != null)
            {
                prop.objectReferenceValue = persisted;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            if (installer.VfxCatalog == null)
            {
                throw new InvalidOperationException($"Failed to assign _vfxCatalog on MatchInstaller in {scenePath}");
            }

            EditorUtility.SetDirty(installer);
            EditorSceneManager.MarkSceneDirty(opened);
            EditorSceneManager.SaveScene(opened);
        }

        static void EnsureFolder(string parent, string folderName)
        {
            string full = $"{parent}/{folderName}";
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }

        static string SanitizeFileName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "Material";
            }

            char[] invalid = Path.GetInvalidFileNameChars();
            for (int i = 0; i < invalid.Length; i++)
            {
                name = name.Replace(invalid[i], '_');
            }

            return name.Replace(' ', '_');
        }
    }
}

using System;
using Lanefront.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Lanefront.Tests.EditMode
{
    public sealed class ToyVfxCatalogEditModeTests
    {
        const string CatalogPath = "Assets/_Project/Data/VFX/ToyVfxCatalog.asset";

        [Test]
        public void ToyVfxCatalog_All10Events_ResolveWithUrpShaders_HierarchyScaling_AndPoolSafeCleanup()
        {
            ToyVfxCatalog catalog = AssetDatabase.LoadAssetAtPath<ToyVfxCatalog>(CatalogPath);
            Assert.IsNotNull(catalog, $"Catalog asset missing at {CatalogPath}. Run ARRoyale/VFX/Build & Auto-Map ToyVfxCatalog.");

            string[] enumNames = Enum.GetNames(typeof(VfxEventType));
            Assert.AreEqual(12, enumNames.Length, "VfxEventType must contain all 12 approved events (including spell zone circles, no MeleeHit).");
            Assert.IsFalse(Enum.IsDefined(typeof(VfxEventType), "MeleeHit"), "MeleeHit must NOT exist in VfxEventType.");

            foreach (VfxEventType eventType in Enum.GetValues(typeof(VfxEventType)))
            {
                Assert.IsTrue(catalog.TryGetEntry(eventType, out VfxEntry entry), $"Missing entry for {eventType}.");
                Assert.IsNotNull(entry.Prefab, $"Prefab slot is null for {eventType}.");
                Assert.Greater(entry.ScaleMultiplier, 0f, $"ScaleMultiplier must be > 0 for {eventType}.");
                Assert.GreaterOrEqual(entry.PrewarmCount, 1, $"PrewarmCount must be >= 1 for {eventType}.");

                // Verify Hierarchy scaling and no StopAction.Destroy on all ParticleSystems.
                ParticleSystem[] systems = entry.Prefab.GetComponentsInChildren<ParticleSystem>(true);
                Assert.Greater(systems.Length, 0, $"Prefab for {eventType} must contain at least one ParticleSystem.");
                for (int i = 0; i < systems.Length; i++)
                {
                    ParticleSystem.MainModule main = systems[i].main;
                    Assert.AreEqual(
                        ParticleSystemScalingMode.Hierarchy,
                        main.scalingMode,
                        $"{eventType} -> {systems[i].name} must use Hierarchy scaling for AR scale compatibility.");
                    Assert.AreNotEqual(
                        ParticleSystemStopAction.Destroy,
                        main.stopAction,
                        $"{eventType} -> {systems[i].name} must not use StopAction.Destroy.");

                    if (eventType == VfxEventType.HealPulse)
                    {
                        Assert.IsFalse(main.loop, $"HealPulse -> {systems[i].name} must be non-looping.");
                    }
                }

                // Verify FrostStatusLoop disabled impact Flash/Glow/Sparks emitters.
                if (eventType == VfxEventType.FrostStatusLoop)
                {
                    Transform flash = entry.Prefab.transform.Find("Flash");
                    Transform glow = entry.Prefab.transform.Find("Glow");
                    Transform sparks = entry.Prefab.transform.Find("Sparks");
                    if (flash != null) Assert.IsFalse(flash.gameObject.activeSelf, "FrostStatusLoop Flash emitter must be disabled.");
                    if (glow != null) Assert.IsFalse(glow.gameObject.activeSelf, "FrostStatusLoop Glow emitter must be disabled.");
                    if (sparks != null) Assert.IsFalse(sparks.gameObject.activeSelf, "FrostStatusLoop Sparks emitter must be disabled.");
                }

                // Verify all dynamic lights are disabled.
                Light[] lights = entry.Prefab.GetComponentsInChildren<Light>(true);
                for (int i = 0; i < lights.Length; i++)
                {
                    Assert.IsFalse(lights[i].enabled, $"{eventType} -> Light {lights[i].name} must be disabled for mobile URP.");
                }

                // Verify CFXR_Effect auto-destroy, cameraShake, and animatedLights are disabled via SerializedObject.
                MonoBehaviour[] behaviours = entry.Prefab.GetComponentsInChildren<MonoBehaviour>(true);
                for (int i = 0; i < behaviours.Length; i++)
                {
                    MonoBehaviour mb = behaviours[i];
                    if (mb == null || mb.GetType().Name != "CFXR_Effect")
                    {
                        continue;
                    }

                    using var so = new SerializedObject(mb);
                    SerializedProperty clearProp = so.FindProperty("clearBehavior");
                    Assert.IsNotNull(clearProp);
                    Assert.AreNotEqual(2, clearProp.enumValueIndex, $"{eventType} CFXR_Effect.clearBehavior must NOT be Destroy.");

                    SerializedProperty shakeEnabled = so.FindProperty("cameraShake.enabled");
                    if (shakeEnabled != null)
                    {
                        Assert.IsFalse(shakeEnabled.boolValue, $"{eventType} CFXR_Effect.cameraShake.enabled must be false.");
                    }

                    SerializedProperty animLights = so.FindProperty("animatedLights");
                    if (animLights != null)
                    {
                        Assert.AreEqual(0, animLights.arraySize, $"{eventType} CFXR_Effect.animatedLights must be empty.");
                    }
                }

                // Verify all Renderer materials use valid URP or CFXR shaders (no Built-in legacy or error shaders).
                Renderer[] renderers = entry.Prefab.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Material[] mats = renderers[i].sharedMaterials;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        Material mat = mats[m];
                        if (mat == null) continue;
                        Assert.IsNotNull(mat.shader, $"{eventType} material {mat.name} has null shader.");
                        string sh = mat.shader.name;
                        Assert.AreNotEqual("Hidden/InternalErrorShader", sh, $"{eventType} material {mat.name} has error shader.");
                        bool validUrp = sh.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal) ||
                                        sh.StartsWith("Cartoon FX/", StringComparison.Ordinal);
                        Assert.IsTrue(validUrp, $"{eventType} material {mat.name} uses non-URP shader '{sh}'.");

                        if (sh == "Universal Render Pipeline/Particles/Unlit" && mat.HasProperty("_SoftParticlesEnabled"))
                        {
                            Assert.AreEqual(0f, mat.GetFloat("_SoftParticlesEnabled"), 0.001f, $"{mat.name} must keep Soft Particles OFF for Mobile_RPAsset.");
                        }
                    }
                }
            }
        }

        [Test]
        public void ToyVfxPool_SpawnsUnderArenaRoot_PreservesScaleAtArScale005_AndRecyclesCleanly()
        {
            ToyVfxCatalog catalog = AssetDatabase.LoadAssetAtPath<ToyVfxCatalog>(CatalogPath);
            Assert.IsNotNull(catalog);
            Assert.IsTrue(catalog.TryGetEntry(VfxEventType.FireballImpact, out VfxEntry fireballEntry));

            var arenaRoot = new GameObject("TestArenaRoot");
            arenaRoot.transform.position = new Vector3(1.5f, 0.2f, -0.5f);
            arenaRoot.transform.localScale = Vector3.one * 0.05f;

            var unitDummy = new GameObject("TestUnitDummy");
            unitDummy.transform.SetParent(arenaRoot.transform, false);

            try
            {
                var pool = new ToyVfxPool(catalog, arenaRoot.transform);
                Assert.AreEqual(0, pool.ActiveCount);

                // Warm up once before allocation measurement
                Vector3 worldHit = new Vector3(1.75f, 0.2f, -0.25f);
                GameObject fx = pool.PlayAtWorldPos(VfxEventType.FireballImpact, worldHit);
                Assert.IsNotNull(fx);
                Assert.AreEqual(arenaRoot.transform, fx.transform.parent, "World VFX must parent under Arena Root.");
                Assert.AreEqual(fireballEntry.ScaleMultiplier, fx.transform.localScale.x, 1e-4f, "Local scale must match catalog ScaleMultiplier.");
                Assert.AreEqual(0.05f * fireballEntry.ScaleMultiplier, fx.transform.lossyScale.x, 1e-4f, "World scale must scale proportionally at AR scale 0.05.");

                Vector3 expectedLocal = arenaRoot.transform.InverseTransformPoint(worldHit);
                expectedLocal.y += fireballEntry.YOffset;
                Assert.That(Vector3.Distance(fx.transform.localPosition, expectedLocal), Is.LessThan(1e-4f));

                GameObject loopFx = pool.AttachLoop(VfxEventType.FrostStatusLoop, unitDummy.transform, 0.4f);
                Assert.IsNotNull(loopFx);
                Assert.AreEqual(unitDummy.transform, loopFx.transform.parent);
                Assert.AreEqual(2, pool.ActiveCount);

                // Advance beyond FallbackLifetime so both recycle cleanly without destroying pooled GameObjects.
                pool.Step(1.2f);
                pool.Step(1.2f);
                Assert.AreEqual(0, pool.ActiveCount, "Expired VFX must recycle cleanly to pool.");
                Assert.IsTrue(fx != null && !fx.activeSelf, "Pooled one-shot VFX must be inactive, not destroyed.");
                Assert.IsTrue(loopFx != null && !loopFx.activeSelf, "Pooled loop VFX must be inactive, not destroyed.");
                Assert.AreEqual(arenaRoot.transform, loopFx.transform.parent, "Returned loop VFX must re-parent under Arena Root.");

                // Steady-state zero-GC check
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 20; i++)
                {
                    pool.PlayAtWorldPos(VfxEventType.RangedHit, worldHit);
                    pool.Step(0.55f);
                    pool.Step(0.55f);
                }
                long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                Assert.Zero(allocated, "Steady-state ToyVfxPool spawn & recycle must allocate 0 GC bytes.");

                pool.ResetAll();
                Assert.AreEqual(0, pool.ActiveCount);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(arenaRoot);
            }
        }
    }
}

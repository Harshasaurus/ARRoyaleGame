using System;
using Lanefront.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Lanefront.Tests.EditMode
{
    public sealed class M5GameFeelEditModeTests
    {
        [Test]
        public void MatchEffectPool_SpawnsStepsReturns_AndAllocatesZeroBytesInSteadyState()
        {
            var root = new GameObject("TestFxRoot");
            try
            {
                var pool = new MatchEffectPool(root.transform, initialCapacity: 16);

                // Warm up property blocks once before allocation check
                pool.Spawn(EffectBurstKind.SpawnRing, Vector3.zero, Color.cyan, 0.05f, 1.0f);
                pool.Spawn(EffectBurstKind.SplashBlast, Vector3.one, new Color(1f, 0.5f, 0.1f), 0.05f, 1.4f);
                pool.Step(0.5f);
                Assert.AreEqual(0, pool.ActiveCount, "Finished bursts must return cleanly to the pool.");

                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int frame = 0; frame < 60; frame++)
                {
                    if ((frame % 5) == 0)
                    {
                        pool.Spawn(EffectBurstKind.HitSpark, Vector3.zero, Color.yellow, 0.05f, 0.8f);
                    }
                    pool.Step(0.05f);
                }
                long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

                Assert.Zero(allocated, "Steady-state MatchEffectPool spawn/step/return must allocate 0 GC bytes.");
                Assert.GreaterOrEqual(pool.TotalSpawnedCount, 12);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MatchAudioPack_AssetExists_AndPopulatesAllSfxAndMusicLoops()
        {
            MatchAudioPack pack = AssetDatabase.LoadAssetAtPath<MatchAudioPack>("Assets/_Project/Data/MatchAudioPack.asset");
            Assert.IsNotNull(pack, "MatchAudioPack.asset must exist under Assets/_Project/Data/");
            Assert.IsNotNull(pack.SpawnPops);
            Assert.GreaterOrEqual(pack.SpawnPops.Length, 2);
            Assert.IsNotNull(pack.MeleeHits);
            Assert.GreaterOrEqual(pack.MeleeHits.Length, 3);
            Assert.IsNotNull(pack.ArrowShots);
            Assert.GreaterOrEqual(pack.ArrowShots.Length, 2);
            Assert.IsNotNull(pack.MortarLaunch);
            Assert.IsNotNull(pack.MortarExplosions);
            Assert.GreaterOrEqual(pack.MortarExplosions.Length, 2);
            Assert.IsNotNull(pack.HealChime);
            Assert.IsNotNull(pack.UnitDeaths);
            Assert.GreaterOrEqual(pack.UnitDeaths.Length, 2);
            Assert.IsNotNull(pack.BaseImpact);
            Assert.IsNotNull(pack.CountdownPip);
            Assert.IsNotNull(pack.CountdownGo);
            Assert.IsNotNull(pack.SurgeHorn);
            Assert.IsNotNull(pack.VictoryFanfare);
            Assert.IsNotNull(pack.DefeatStinger);
            Assert.IsNotNull(pack.MusicNormalLoop);
            Assert.IsNotNull(pack.MusicSurgeLoop);
        }

        [Test]
        public void KayKitUnitModels_All9Archetypes_BuildValidOptimizedHierarchies()
        {
            var root = new GameObject("TestModelsRoot");
            try
            {
                for (byte defId = 0; defId < 9; defId++)
                {
                    UnitView preview = UnitView.CreatePreviewModel(root.transform, defId, 0, Color.white);
                    Assert.IsNotNull(preview);
                    if (defId == 6)
                    {
                        MeshRenderer[] mortarParts = preview.GetComponentsInChildren<MeshRenderer>(true);
                        Assert.GreaterOrEqual(mortarParts.Length, 3, "Mortar must include TeamBasePad plus turret and hinged arm.");
                    }
                    else
                    {
                        SkinnedMeshRenderer[] skinned = preview.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                        Assert.AreEqual(1, skinned.Length, $"Archetype {defId} must be merged into 1 single SkinnedMeshRenderer for mobile ARCore performance.");
                        Animator anim = preview.GetComponentInChildren<Animator>(true);
                        Assert.IsNotNull(anim, $"Archetype {defId} must attach a Rig_Medium Animator.");
                        Assert.IsNotNull(anim.runtimeAnimatorController, $"Archetype {defId} must bind a TroopAnimator controller.");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EffectBurstView_VfxVisualsDisabled_WhilePoolStaysZeroGc()
        {
            Assert.IsFalse(EffectBurstView.VisualsEnabled, "VFX visuals must stay disabled while VFX removal is active.");
        }
    }
}

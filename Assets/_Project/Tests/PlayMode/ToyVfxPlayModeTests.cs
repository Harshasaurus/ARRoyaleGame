using System.Collections;
using Lanefront.App;
using Lanefront.Core;
using Lanefront.Net;
using Lanefront.Presentation;
using Lanefront.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Lanefront.Tests.PlayMode
{
    public sealed class ToyVfxPlayModeTests
    {
        [UnityTest]
        public IEnumerator MeleeAndSkyraiderAttacks_TriggerZeroHitVfx_WhileArcherAndTowerCollapseTriggerVfx()
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(AppScenes.MatchFlat);
            while (!op.isDone) yield return null;
            yield return null;

            MatchInstaller installer = Object.FindFirstObjectByType<MatchInstaller>();
            Assert.IsNotNull(installer);
            Assert.IsNotNull(installer.VfxCatalog, "Match_Flat MatchInstaller must have ToyVfxCatalog wired.");
            Assert.IsNotNull(installer.ViewManager);
            ToyVfxPool vfxPool = installer.ViewManager.ToyVfxPool;
            Assert.IsNotNull(vfxPool);

            var localLink = (LocalMatchLink)installer.MatchLink;
            SimWorld world = localLink.Runner.World;
            world.GetPlayer(SimConstants.OwnerA).SetDeckOrder(0, 4, 1, 8, 2, 3, 5, 6);
            world.GetPlayer(SimConstants.OwnerA).Energy = 10f;

            // Fast-forward countdown cleanly
            for (int i = 0; i < 16; i++)
            {
                installer.StepVisualFrame(0.20f);
            }

            // Deploy Footman (slot 0 -> DefId 0), Skyraider (slot 1 -> DefId 4), and Archer (slot 2 -> DefId 1)
            Assert.IsTrue(installer.Presenter.TryDeployAt(0, 0, 5.0f, insideArenaBounds: true));
            Assert.IsTrue(installer.Presenter.TryDeployAt(1, 0, 4.5f, insideArenaBounds: true));
            Assert.IsTrue(installer.Presenter.TryDeployAt(2, 1, 4.5f, insideArenaBounds: true));

            // Step enough frames so ClientReplica + UnitViewManager sync all 3 active UnitViews
            for (int f = 0; f < 10; f++)
            {
                installer.StepVisualFrame(0.05f);
            }

            ushort footmanId = 0;
            ushort skyraiderId = 0;
            ushort archerId = 0;
            for (int i = 0; i < world.Units.ActiveCount; i++)
            {
                int slot = world.Units.ActiveSlots[i];
                if (world.Units.Owner[slot] != SimConstants.OwnerA) continue;
                byte defId = world.Units.DefId[slot];
                if (defId == 0) footmanId = world.Units.UnitId[slot];
                else if (defId == 4) skyraiderId = world.Units.UnitId[slot];
                else if (defId == 1) archerId = world.Units.UnitId[slot];
            }

            Assert.Greater(footmanId, 0);
            Assert.Greater(skyraiderId, 0);
            Assert.Greater(archerId, 0);

            // 1. Trigger Footman (melee) and Skyraider (air) UnitAttacked + Damaged events directly
            int beforeMeleeAirCount = vfxPool.TotalSpawnedCount;
            installer.ViewManager.HandleSimEvent(new MatchEvent(
                MatchEventType.UnitAttacked, 100, SimConstants.OwnerA, 0, 0, 0,
                footmanId, SimConstants.BaseTargetSentinel, 12.5f, 24f));
            installer.ViewManager.HandleSimEvent(new MatchEvent(
                MatchEventType.UnitAttacked, 101, SimConstants.OwnerA, 4, 0, 0,
                skyraiderId, SimConstants.BaseTargetSentinel, 12.5f, 44f));
            installer.ViewManager.HandleSimEvent(new MatchEvent(
                MatchEventType.Damaged, 101, SimConstants.OwnerB, 0, 0, 0,
                SimConstants.BaseTargetSentinel, SimConstants.NoTarget, 12.5f, 44f));

            for (int f = 0; f < 8; f++)
            {
                installer.StepVisualFrame(0.05f);
            }

            Assert.AreEqual(
                beforeMeleeAirCount,
                vfxPool.TotalSpawnedCount,
                "Melee (Footman) and Air (Skyraider) attacks/damage must NOT spawn any hit VFX.");

            // 2. Trigger ground ranged Archer (DefId 1) attack -> Bolt projectile -> TowerHit on arrival
            int beforeArcherCount = vfxPool.TotalSpawnedCount;
            installer.ViewManager.HandleSimEvent(new MatchEvent(
                MatchEventType.UnitAttacked, 102, SimConstants.OwnerA, 1, 1, 0,
                archerId, SimConstants.BaseTargetSentinel, 12.5f, 23.5f));

            for (int f = 0; f < 10; f++)
            {
                installer.StepVisualFrame(0.05f);
            }

            Assert.Greater(
                vfxPool.TotalSpawnedCount,
                beforeArcherCount,
                "Ground ranged (Archer) projectile arrival on tower must trigger TowerHit VFX.");

            // 3. Collapse an enemy side tower and verify TowerCollapse triggers cleanly and ResetAll recycles all VFX
            int beforeCollapseCount = vfxPool.TotalSpawnedCount;
            BaseView[] towers = Object.FindObjectsByType<BaseView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            BaseView targetSideTower = null;
            for (int i = 0; i < towers.Length; i++)
            {
                if (!towers[i].IsKingTower && !towers[i].IsCollapsed)
                {
                    targetSideTower = towers[i];
                    break;
                }
            }
            Assert.IsNotNull(targetSideTower);
            if (targetSideTower.UpdateBase(0f, 1500f, 0.05f, Camera.main != null ? Camera.main.transform : null))
            {
                installer.ViewManager.NotifyTowerCollapsed(targetSideTower);
            }

            Assert.AreEqual(beforeCollapseCount + 1, vfxPool.TotalSpawnedCount, "TowerCollapse must spawn once when tower HP hits 0.");
            Assert.GreaterOrEqual(vfxPool.ActiveCount, 1);

            installer.ViewManager.ResetAll();
            Assert.AreEqual(0, vfxPool.ActiveCount, "ResetAll must return all active ToyVfxPool effects cleanly.");
        }
    }
}

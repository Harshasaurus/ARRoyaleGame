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
            world.GetPlayer(SimConstants.OwnerA).SetDeckOrder(0, 4, 1, 6, 8, 2, 3, 5);
            world.GetPlayer(SimConstants.OwnerA).Energy = 10f;

            // Fast-forward countdown cleanly
            for (int i = 0; i < 16; i++)
            {
                installer.StepVisualFrame(0.20f);
            }

            // Deploy Footman (slot 0 -> DefId 0), Skyraider (slot 1 -> DefId 4), Archer (slot 2 -> DefId 1), and Mortar (slot 3 -> DefId 6)
            Assert.IsTrue(installer.Presenter.TryDeployAt(0, 0, 5.0f, insideArenaBounds: true));
            Assert.IsTrue(installer.Presenter.TryDeployAt(1, 0, 4.5f, insideArenaBounds: true));
            Assert.IsTrue(installer.Presenter.TryDeployAt(2, 1, 4.5f, insideArenaBounds: true));
            for (int i = 0; i < 6; i++)
            {
                world.GetPlayer(SimConstants.OwnerA).Energy = 10f;
                installer.StepVisualFrame(0.20f);
            }
            Assert.IsTrue(installer.Presenter.TryDeployAt(3, 1, 3.5f, insideArenaBounds: true));

            // Step enough frames so ClientReplica + UnitViewManager sync all 4 active UnitViews
            for (int f = 0; f < 10; f++)
            {
                installer.StepVisualFrame(0.05f);
            }

            ushort footmanId = 0;
            ushort skyraiderId = 0;
            ushort archerId = 0;
            ushort mortarId = 0;
            for (int i = 0; i < world.Units.ActiveCount; i++)
            {
                int slot = world.Units.ActiveSlots[i];
                if (world.Units.Owner[slot] != SimConstants.OwnerA) continue;
                byte defId = world.Units.DefId[slot];
                if (defId == 0) footmanId = world.Units.UnitId[slot];
                else if (defId == 4) skyraiderId = world.Units.UnitId[slot];
                else if (defId == 1) archerId = world.Units.UnitId[slot];
                else if (defId == 6) mortarId = world.Units.UnitId[slot];
            }

            Assert.Greater(footmanId, 0);
            Assert.Greater(skyraiderId, 0);
            Assert.Greater(archerId, 0);
            Assert.Greater(mortarId, 0);

            // 1. Trigger Footman (melee), Skyraider (air), and Archer (arrow) attacks -> ZERO hit VFX
            int beforeNoVfxCount = vfxPool.TotalSpawnedCount;
            installer.ViewManager.HandleSimEvent(new MatchEvent(
                MatchEventType.UnitAttacked, 100, SimConstants.OwnerA, 0, 0, 0,
                footmanId, SimConstants.BaseTargetSentinel, 12.5f, 24f));
            installer.ViewManager.HandleSimEvent(new MatchEvent(
                MatchEventType.UnitAttacked, 101, SimConstants.OwnerA, 4, 0, 0,
                skyraiderId, SimConstants.BaseTargetSentinel, 12.5f, 44f));
            installer.ViewManager.HandleSimEvent(new MatchEvent(
                MatchEventType.UnitAttacked, 102, SimConstants.OwnerA, 1, 1, 0,
                archerId, SimConstants.BaseTargetSentinel, 12.5f, 23.5f));
            installer.ViewManager.HandleSimEvent(new MatchEvent(
                MatchEventType.Damaged, 101, SimConstants.OwnerB, 0, 0, 0,
                SimConstants.BaseTargetSentinel, SimConstants.NoTarget, 12.5f, 44f));

            for (int f = 0; f < 8; f++)
            {
                installer.StepVisualFrame(0.05f);
            }

            Assert.AreEqual(
                beforeNoVfxCount,
                vfxPool.TotalSpawnedCount,
                "Melee (Footman), Air (Skyraider), and Archer arrow hits must NOT spawn any hit VFX.");

            // 2. Trigger Mortar (DefId 6, siege splash) attack -> Splash projectile -> TowerHit on arrival
            int beforeMortarCount = vfxPool.TotalSpawnedCount;
            installer.ViewManager.HandleSimEvent(new MatchEvent(
                MatchEventType.UnitAttacked, 103, SimConstants.OwnerA, 6, 1, 0,
                mortarId, SimConstants.BaseTargetSentinel, 12.5f, 70f));

            for (int f = 0; f < 10; f++)
            {
                installer.StepVisualFrame(0.05f);
            }

            Assert.Greater(
                vfxPool.TotalSpawnedCount,
                beforeMortarCount,
                "Mortar siege projectile arrival on tower must trigger TowerHit VFX.");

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

            // 4. Cast Frost and Rage spells and verify persistent circle-of-effect VFX spawn under BattlefieldRoot and expire cleanly
            int beforeSpellsCount = vfxPool.TotalSpawnedCount;
            installer.ViewManager.HandleSimEvent(new MatchEvent(
                MatchEventType.SpellCast, 103, SimConstants.OwnerA, 9, 0, (byte)CardKind.SpellFrost,
                SimConstants.NoTarget, SimConstants.NoTarget, 8.0f, 2.8f));
            installer.ViewManager.HandleSimEvent(new MatchEvent(
                MatchEventType.SpellCast, 104, SimConstants.OwnerA, 10, 1, (byte)CardKind.SpellRage,
                SimConstants.NoTarget, SimConstants.NoTarget, 8.0f, 3.0f));

            // Expect FrostImpact + FrostZoneCircle + RageZoneCircle (3 spawns)
            Assert.AreEqual(beforeSpellsCount + 3, vfxPool.TotalSpawnedCount, "Frost (impact + circle) and Rage (circle) must spawn circle-of-effect VFX.");
            Assert.IsNotNull(FindActiveChildNamed(installer.Mapper.BattlefieldRoot, "PooledVfx_FrostZoneCircle"), "FrostZoneCircle must spawn active under BattlefieldRoot.");
            Assert.IsNotNull(FindActiveChildNamed(installer.Mapper.BattlefieldRoot, "PooledVfx_RageZoneCircle"), "RageZoneCircle must spawn active under BattlefieldRoot.");

            // Step 0.05s: spell circles start fading in smoothly (scale < full steady-state scale)
            installer.StepVisualFrame(0.05f);
            Transform activeFrost = FindActiveChildNamed(installer.Mapper.BattlefieldRoot, "PooledVfx_FrostZoneCircle");
            Transform activeRage = FindActiveChildNamed(installer.Mapper.BattlefieldRoot, "PooledVfx_RageZoneCircle");
            Assert.IsNotNull(activeFrost);
            Assert.IsNotNull(activeRage);
            float initialFrostScale = activeFrost.localScale.x;

            // Step to 2.0s: both circles must reach full steady-state scale and stay active (< 4.0s / 4.5s)
            for (int f = 0; f < 39; f++)
            {
                installer.StepVisualFrame(0.05f);
            }
            Assert.IsTrue(activeFrost.gameObject.activeSelf, "Frost circle must stay active during 4.0s spell.");
            Assert.IsTrue(activeRage.gameObject.activeSelf, "Rage circle must stay active during 4.5s spell.");
            Assert.Greater(activeFrost.localScale.x, initialFrostScale * 1.5f, "Frost circle must smoothly scale up from initial fade-in.");

            // Step to 4.6s (> 4.5s Rage duration, < 6.0s Frost duration): Rage recycles while Frost remains active!
            for (int f = 0; f < 52; f++)
            {
                installer.StepVisualFrame(0.05f);
            }
            Assert.IsTrue(activeFrost.gameObject.activeSelf, "Frost circle must stay active during 6.0s spell.");
            Assert.IsNull(FindActiveChildNamed(installer.Mapper.BattlefieldRoot, "PooledVfx_RageZoneCircle"), "Rage circle must recycle after 4.5s duration.");

            // Step another 2.0s (total 6.6s > 6.0s): Frost circle must smoothly fade out & recycle cleanly
            for (int f = 0; f < 40; f++)
            {
                installer.StepVisualFrame(0.05f);
            }
            Assert.IsNull(FindActiveChildNamed(installer.Mapper.BattlefieldRoot, "PooledVfx_FrostZoneCircle"), "Frost circle must recycle after 6.0s duration.");

            // 5. Cast Fireball (DefId 8) and verify projectile launches near King Tower and lands at drop location
            int beforeFireballCount = vfxPool.TotalSpawnedCount;
            installer.ViewManager.HandleSimEvent(new MatchEvent(
                MatchEventType.SpellCast, 105, SimConstants.OwnerA, 8, 1, (byte)CardKind.SpellFireball,
                SimConstants.NoTarget, SimConstants.NoTarget, 12.0f, 2.6f));
            ProjectileVisual fireballProj = Object.FindFirstObjectByType<ProjectileVisual>();
            Assert.IsNotNull(fireballProj, "Fireball cast must spawn a visible ProjectileVisual.");
            BaseView ownerAKing = null;
            for (int i = 0; i < towers.Length; i++)
            {
                if (towers[i].IsKingTower && towers[i].Owner == SimConstants.OwnerA)
                {
                    ownerAKing = towers[i];
                    break;
                }
            }
            Assert.IsNotNull(ownerAKing);
            Assert.Less(Vector3.Distance(fireballProj.transform.position, ownerAKing.TurretMuzzleWorldPosition), 0.25f, "Fireball must launch from caster King Tower.");

            for (int f = 0; f < 12; f++)
            {
                installer.StepVisualFrame(0.05f);
            }
            Assert.Greater(vfxPool.TotalSpawnedCount, beforeFireballCount, "Fireball arrival must trigger FireballImpact VFX.");

            // 6. Trigger UnitDied and confirm ghost death VFX preserves authored upward (-90, 0, 0) local rotation
            installer.ViewManager.HandleSimEvent(new MatchEvent(
                MatchEventType.UnitDied, 110, SimConstants.OwnerA, 0, 0, 0,
                footmanId, SimConstants.NoTarget, 5.0f, 0f));
            Transform deathVfx = FindActiveChildNamed(installer.Mapper.BattlefieldRoot, "PooledVfx_UnitDeath");
            Assert.IsNotNull(deathVfx, "UnitDeath VFX must spawn active under BattlefieldRoot.");
            Assert.Less(
                Quaternion.Angle(deathVfx.localRotation, Quaternion.Euler(-90f, 0f, 0f)),
                1f,
                $"UnitDeath ghost VFX must preserve authored (-90,0,0) upward rotation instead of resetting to identity (got {deathVfx.localRotation.eulerAngles}).");

            installer.ViewManager.ResetAll();
            Assert.AreEqual(0, vfxPool.ActiveCount, "ResetAll must return all active ToyVfxPool effects cleanly.");
        }

        static Transform FindActiveChildNamed(Transform parent, string childName)
        {
            if (parent == null)
            {
                return null;
            }

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == childName && child.gameObject.activeSelf)
                {
                    return child;
                }
            }

            return null;
        }
    }
}

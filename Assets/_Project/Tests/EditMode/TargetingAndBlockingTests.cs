using NUnit.Framework;
using Lanefront.Sim;

namespace Lanefront.Tests.EditMode
{
    public sealed class TargetingAndBlockingTests
    {
        [Test]
        public void Targeting_HysteresisRequiresMoreThanHalfMeterCloserToSwitch()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            // Archer A (range 4.5) at s=5.0 vs Enemy B at s=8.0 (dist = 3.0).
            int archerSlot = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 1, 1, 5.0f);
            int enemyB = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 0, 1, 8.0f);
            ushort enemyBId = world.Units.UnitId[enemyB];

            world.Step();
            Assert.That(world.Units.TargetId[archerSlot], Is.EqualTo(enemyBId));

            // Spawn closer stationary/deploying enemy C at 7.7 (dist = 2.7; 0.3m closer <= 0.5m hysteresis).
            int enemyC = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 0, 1, 7.7f, skipDeploy: false);
            ushort enemyCId = world.Units.UnitId[enemyC];
            world.Step();
            Assert.That(world.Units.TargetId[archerSlot], Is.EqualTo(enemyBId));

            // Move enemy C to 7.3 (dist = 2.3; 0.7m closer > 0.5m hysteresis) -> switches to C!
            world.Units.PosS[enemyC] = 7.3f;
            world.Step();
            Assert.That(world.Units.TargetId[archerSlot], Is.EqualTo(enemyCId));
        }

        [Test]
        public void Targeting_RespectsAirMaskAndMortarMinRange()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            // Footman (Ground-only) vs Skyraider (Air) in same lane within 0.5m -> ignored by Footman!
            int footman = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 0, 0, 6.0f);
            int skyraider = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 4, 0, 6.3f);
            int mortar = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 6, 1, 5.0f);
            int closeEnemy = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 0, 1, 6.0f); // dist 1.0 < Mortar MinRange 1.5

            world.Step();
            Assert.That(world.Units.TargetId[footman], Is.EqualTo(SimConstants.NoTarget));
            Assert.That(world.Units.TargetId[skyraider], Is.EqualTo(world.Units.UnitId[footman]));
            Assert.That(world.Units.TargetId[mortar], Is.EqualTo(SimConstants.NoTarget));

            // Place another enemy at s=8.0 (dist 3.0 within Mortar [1.5, 4.2]) -> Mortar targets it.
            int midEnemy = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 0, 1, 8.0f);
            SimTestHelper.StepTicks(world, 3);
            Assert.That(world.Units.TargetId[mortar], Is.EqualTo(world.Units.UnitId[midEnemy]));
            Assert.That(world.Units.TargetId[closeEnemy], Is.EqualTo(world.Units.UnitId[mortar]));
        }

        [Test]
        public void Mortar_CannotShootEnemyTowerFromBridge_MustCrossPastBridge()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            // Owner B Left Side Tower sits at s=14.4 with radius 0.75 (edge at 13.65); bridge ends at s=9.1 (center 8.0).
            int mortar = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 6, 0, 8.0f);
            world.Step();

            // At bridge center (8.0) and bridge far edge (9.1), Mortar must keep advancing and NOT target the tower.
            Assert.That(world.Units.TargetId[mortar], Is.EqualTo(SimConstants.NoTarget));
            Assert.That(world.Units.State[mortar], Is.EqualTo(UnitState.Moving));

            world.Units.PosS[mortar] = 9.1f;
            world.Step();
            Assert.That(world.Units.TargetId[mortar], Is.EqualTo(SimConstants.NoTarget));

            // Once Mortar crosses cleanly past the bridge (s=9.5, dist 4.15 <= 4.2), it locks onto the tower.
            SimTestHelper.StepSeconds(world, 0.6f);
            Assert.That(world.Units.PosS[mortar], Is.GreaterThan(9.1f));
            Assert.That(world.Units.TargetId[mortar], Is.EqualTo(SimConstants.BaseTargetSentinel));
        }

        [Test]
        public void Movement_AlliesPassSeamlesslyPastStoppedMortarArcherMenderDeployingAndAttackingMelee()
        {
            // 1) Stopped Mortar (Attacking enemy tower at 9.5) does not block Footman behind it.
            SimWorld mortarWorld = SimTestHelper.CreateRegulationWorld();
            int mortar = SimTestHelper.SpawnDirectUnit(mortarWorld, SimConstants.OwnerA, 6, 0, 9.5f);
            int footmanBehindMortar = SimTestHelper.SpawnDirectUnit(mortarWorld, SimConstants.OwnerA, 0, 0, 8.5f);
            SimTestHelper.StepSeconds(mortarWorld, 1.5f);
            Assert.That(mortarWorld.Units.State[mortar], Is.EqualTo(UnitState.Attacking));
            Assert.That(mortarWorld.Units.PosS[footmanBehindMortar], Is.GreaterThan(mortarWorld.Units.PosS[mortar] + 0.5f));

            // 2) Stopped Archer (Attacking enemy tower at 9.2) does not block Footman behind it.
            SimWorld archerWorld = SimTestHelper.CreateRegulationWorld();
            int archer = SimTestHelper.SpawnDirectUnit(archerWorld, SimConstants.OwnerA, 1, 0, 9.2f);
            int footmanBehindArcher = SimTestHelper.SpawnDirectUnit(archerWorld, SimConstants.OwnerA, 0, 0, 8.2f);
            SimTestHelper.StepSeconds(archerWorld, 1.5f);
            Assert.That(archerWorld.Units.State[archer], Is.EqualTo(UnitState.Attacking));
            Assert.That(archerWorld.Units.PosS[footmanBehindArcher], Is.GreaterThan(archerWorld.Units.PosS[archer] + 0.5f));

            // 3) Halted Mender (HaltWhenEnemyWithin 3.5) does not block Footman behind it.
            SimWorld menderWorld = SimTestHelper.CreateRegulationWorld();
            int mender = SimTestHelper.SpawnDirectUnit(menderWorld, SimConstants.OwnerA, 5, 0, 6.0f);
            SimTestHelper.SpawnDirectUnit(menderWorld, SimConstants.OwnerB, 3, 0, 9.0f, skipDeploy: false);
            int footmanBehindMender = SimTestHelper.SpawnDirectUnit(menderWorld, SimConstants.OwnerA, 0, 0, 5.2f);
            SimTestHelper.StepSeconds(menderWorld, 1.5f);
            Assert.That(menderWorld.Units.PosS[mender], Is.EqualTo(6.0f).Within(1e-4f));
            Assert.That(menderWorld.Units.PosS[footmanBehindMender], Is.GreaterThan(menderWorld.Units.PosS[mender] + 0.5f));

            // 4) Deploying front unit does not stall moving Footman behind it.
            SimWorld deployWorld = SimTestHelper.CreateRegulationWorld();
            int deployingBulwark = SimTestHelper.SpawnDirectUnit(deployWorld, SimConstants.OwnerA, 3, 0, 5.0f, skipDeploy: false);
            int footmanBehindDeploy = SimTestHelper.SpawnDirectUnit(deployWorld, SimConstants.OwnerA, 0, 0, 4.6f);
            SimTestHelper.StepSeconds(deployWorld, 0.8f);
            Assert.That(deployWorld.Units.State[deployingBulwark], Is.EqualTo(UnitState.Deploying));
            Assert.That(deployWorld.Units.PosS[footmanBehindDeploy], Is.GreaterThan(deployWorld.Units.PosS[deployingBulwark] + 0.3f));

            // 5) Attacking melee tank at tower (range 0.9 -> s=12.75) lets shorter-range Swarm (0.6 -> s=13.05) step in and attack.
            SimWorld meleeWorld = SimTestHelper.CreateRegulationWorld();
            int frontBulwark = SimTestHelper.SpawnDirectUnit(meleeWorld, SimConstants.OwnerA, 3, 0, 12.75f);
            int rearSwarm = SimTestHelper.SpawnDirectUnit(meleeWorld, SimConstants.OwnerA, 2, 0, 12.0f);
            SimTestHelper.StepSeconds(meleeWorld, 1.0f);
            Assert.That(meleeWorld.Units.State[frontBulwark], Is.EqualTo(UnitState.Attacking));
            Assert.That(meleeWorld.Units.State[rearSwarm], Is.EqualTo(UnitState.Attacking));
            Assert.That(meleeWorld.Units.PosS[rearSwarm], Is.GreaterThan(meleeWorld.Units.PosS[frontBulwark]));
        }

        [Test]
        public void Blocking_GroundStopsBeforeEnemy_QueuesBehindAlly_FlyerIgnoresBlockers()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            // Lane 0: friendly slow Bulwark (0.8 m/s) in front of fast Footman (1.3 m/s) starting at same s (UnitId tie!).
            int bulwark = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 3, 0, 5.0f);
            int footman = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 0, 0, 5.0f);

            // Lane 1: Skyraider (Air, 1.5 m/s) flying over deploying enemy Bulwark.
            int skyraider = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 4, 1, 5.0f);
            int enemyGround = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 3, 1, 7.0f, skipDeploy: false);

            // Separate world for Mender halt check so 2-lane board stays clean
            SimWorld menderWorld = SimTestHelper.CreateRegulationWorld();
            int mender = SimTestHelper.SpawnDirectUnit(menderWorld, SimConstants.OwnerA, 5, 1, 5.0f);
            SimTestHelper.SpawnDirectUnit(menderWorld, SimConstants.OwnerB, 0, 1, 8.0f, skipDeploy: false);

            SimTestHelper.StepSeconds(world, 2.0f);
            SimTestHelper.StepSeconds(menderWorld, 2.0f);

            // Bulwark stays strictly ahead of Footman with >= 0.5 m spacing.
            float queueGap = world.Units.PosS[bulwark] - world.Units.PosS[footman];
            Assert.That(queueGap, Is.GreaterThanOrEqualTo(0.499f));

            // Mender halted cleanly inside 3.5m range.
            Assert.That(menderWorld.Units.PosS[mender], Is.EqualTo(5.0f).Within(1e-4f));

            // Keep skyraider moving out of range of enemyGround or let enemyGround not block flight:
            Assert.IsTrue(world.Units.Alive[enemyGround]);
            Assert.That(world.Units.PosS[skyraider], Is.GreaterThan(5.0f));
        }

        [Test]
        public void Blocking_EnemyGroundStopsMovementWithin0Point6Meters()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            // Deploy enemy Mender (Targets.None so neither dies immediately, Footman can walk toward it).
            // Wait: Footman attacks Mender once inside 0.8m range; spawn enemy Bulwark deploying at 6.0 and check distance stops >= 0.6.
            int footman = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 0, 0, 4.0f);
            int enemyDeploying = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 3, 0, 5.6f, skipDeploy: false);

            // Step 0.9s (while enemy still Deploying and hasn't moved from 5.6): Footman closes to 5.6 - 0.8 = 4.8 then stops to attack!
            // With Mender/Footman or custom fast walker passing? Wait: EnemyBlockDistance 0.6 stops BEFORE range 0.8? No, Footman range is 0.8 so he stops at 4.8 to attack!
            // Test Swarm (range 0.6) vs deploying enemy at 5.0 -> Swarm walks to 4.4 and stops cleanly >= 0.6m away!
            int swarm = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 2, 1, 3.0f);
            SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 3, 1, 4.2f, skipDeploy: false);

            SimTestHelper.StepSeconds(world, 0.9f);
            Assert.That(4.2f - world.Units.PosS[swarm], Is.GreaterThanOrEqualTo(0.599f));
            Assert.IsTrue(world.Units.Alive[footman]);
            Assert.IsTrue(world.Units.Alive[enemyDeploying]);
        }

        [Test]
        public void Targeting_DefenderTurnsBackToAttackEnemyAtOwnTower_InsteadOfMarchingPast()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            // Enemy Footman (OwnerB) is right at OwnerA's left side tower (s = 3.75).
            int enemyAttacker = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 0, 0, 3.75f);
            ushort enemyId = world.Units.UnitId[enemyAttacker];

            // Player (OwnerA) deploys a Footman slightly ahead of the attacker inside the green deploy zone (s = 5.2).
            int defender = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 0, 0, 5.2f);

            SimTestHelper.StepSeconds(world, 1.5f);

            // Defender must turn back toward s = 3.75 to engage the attacker, never marching past s = 5.2 toward OwnerB's tower.
            Assert.That(world.Units.PosS[defender], Is.LessThan(5.0f),
                "Defender deployed near own tower must turn back to intercept enemy attacking tower.");
            bool engagingOrKilled = !world.Units.Alive[enemyAttacker] || world.Units.TargetId[defender] == enemyId;
            Assert.IsTrue(engagingOrKilled, "Defender must target or eliminate the enemy attacking its tower.");
        }

        [Test]
        public void Movement_MenderHaltsBehindArmyAttackingTower_AndHealsInjuredAllies()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            SimWorld control = SimTestHelper.CreateRegulationWorld();

            // Enemy left SideTower is near 14.4 - 0.75 = 13.65; Bulwark (range 0.9) attacks from ~12.75 with missing HP.
            int bulwark = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 3, 0, 12.75f);
            world.Units.Hp[bulwark] = 600f;
            int mender = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 5, 0, 11.0f);

            int controlBulwark = SimTestHelper.SpawnDirectUnit(control, SimConstants.OwnerA, 3, 0, 12.75f);
            control.Units.Hp[controlBulwark] = 600f;

            SimTestHelper.StepSeconds(world, 2.0f);
            SimTestHelper.StepSeconds(control, 2.0f);

            Assert.That(world.Units.PosS[mender], Is.LessThan(world.Units.PosS[bulwark] - 0.5f),
                "Mender must stop behind allies attacking the enemy tower instead of marching into the tower.");
            Assert.That(world.Units.Hp[bulwark], Is.GreaterThan(control.Units.Hp[controlBulwark] + 40f),
                "Mender must heal damaged allies from behind while they attack the tower.");
        }

        [Test]
        public void Movement_MenderDoesNotFreezeMidLaneBehindSkyraiderOrEnemy_AdvancesToHealDistantAlly()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            SimWorld control = SimTestHelper.CreateRegulationWorld();

            // Mender at s=5.0; friendly damaged Footman at s=8.7 (3.7m > 3.5m HealRange) trading vs enemy ground unit at s=8.4 (3.4m <= HaltWhenEnemyWithin)
            // plus an enemy Skyraider flying overhead at s=6.5.
            int mender = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 5, 0, 5.0f);
            int allyBulwark = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 3, 0, 8.7f);
            allyBulwark = SetupDamagedBulwark(world, allyBulwark, 650f);
            SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 3, 0, 8.4f, skipDeploy: false);
            SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 4, 0, 6.5f);

            int ctrlBulwark = SimTestHelper.SpawnDirectUnit(control, SimConstants.OwnerA, 3, 0, 8.7f);
            ctrlBulwark = SetupDamagedBulwark(control, ctrlBulwark, 650f);
            SimTestHelper.SpawnDirectUnit(control, SimConstants.OwnerB, 3, 0, 8.4f, skipDeploy: false);
            SimTestHelper.SpawnDirectUnit(control, SimConstants.OwnerB, 4, 0, 6.5f);

            SimTestHelper.StepSeconds(world, 3.0f);
            SimTestHelper.StepSeconds(control, 3.0f);

            Assert.That(world.Units.PosS[mender], Is.GreaterThan(5.6f),
                "Mender must advance past mid-lane into heal range instead of stalling behind enemy Skyraider or distant ground combat.");
            Assert.That(world.Units.State[mender], Is.EqualTo(UnitState.Attacking),
                "Mender holding behind fighting allies and healing must switch out of Moving state so walk animation stops.");
            Assert.That(world.Units.Hp[allyBulwark], Is.GreaterThan(control.Units.Hp[ctrlBulwark] + 40f),
                "Mender must reach and heal the injured ally rather than staying stuck out of range.");
        }

        static int SetupDamagedBulwark(SimWorld world, int slot, float hp)
        {
            world.Units.Hp[slot] = hp;
            return slot;
        }
    }
}

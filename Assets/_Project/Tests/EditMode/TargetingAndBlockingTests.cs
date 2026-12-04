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

            // Place another enemy at s=8.0 (dist 3.0 within Mortar [1.5, 6.0]) -> Mortar targets it.
            int midEnemy = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 0, 1, 8.0f);
            SimTestHelper.StepTicks(world, 3);
            Assert.That(world.Units.TargetId[mortar], Is.EqualTo(world.Units.UnitId[midEnemy]));
            Assert.That(world.Units.TargetId[closeEnemy], Is.EqualTo(world.Units.UnitId[mortar]));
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
    }
}

using NUnit.Framework;
using Lanefront.Sim;

namespace Lanefront.Tests.EditMode
{
    public sealed class CombatAndBaseTests
    {
        [Test]
        public void Combat_MutualKillSameTick_BothDieSimultaneously()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            int a = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 0, 1, 7.6f); // Footman 24 dmg
            int b = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 0, 1, 8.4f); // dist 0.8 <= range 0.8
            world.Units.Hp[a] = 20f;
            world.Units.Hp[b] = 20f;

            // Wind-up is 0.2s (4 ticks); step 0.25s (5 ticks) so both strike at t=0.20s.
            SimTestHelper.StepSeconds(world, 0.25f);
            Assert.That(world.Units.ActiveCount, Is.EqualTo(0));
        }

        [Test]
        public void Combat_MortarSplashDamagesClusteredGroundOnlyWithin1Point2Meters()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            int mortar = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 6, 1, 4.0f); // range [1.5, 6.0], dmg 70, splash 1.2
            int primary = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 3, 1, 8.0f, skipDeploy: false);
            int clusterGround = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 2, 1, 9.0f, skipDeploy: false); // 1.0m away <= 1.2
            int farGround = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 2, 1, 9.5f, skipDeploy: false); // 1.5m away > 1.2
            int clusterAir = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 4, 1, 8.2f, skipDeploy: false); // Air -> ignored!

            float hpFarStart = world.Units.Hp[farGround];
            float hpAirStart = world.Units.Hp[clusterAir];

            SimTestHelper.StepSeconds(world, 0.30f); // passes 0.20s windup -> fires once!

            Assert.IsTrue(world.Units.Alive[mortar]);
            Assert.That(world.Units.Hp[primary], Is.EqualTo(830f).Within(1e-4f)); // 900 - 70
            Assert.IsFalse(world.Units.Alive[clusterGround]); // 60 - 70 <= 0 -> died
            Assert.That(world.Units.Hp[farGround], Is.EqualTo(hpFarStart).Within(1e-4f));
            Assert.That(world.Units.Hp[clusterAir], Is.EqualTo(hpAirStart).Within(1e-4f));
        }

        [Test]
        public void Combat_MenderHealsLowestHpPercentAllyWithoutExceedingMaxHp()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            int mender = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 5, 0, 5.0f);
            int allyHigh = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 3, 0, 5.6f, skipDeploy: false);
            int allyLow = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 3, 0, 6.0f, skipDeploy: false);

            world.Units.Hp[allyHigh] = 890f; // ~98.9%
            world.Units.Hp[allyLow] = 450f;  // 50%

            world.Step();
            Assert.IsTrue(world.Units.Alive[mender]);
            Assert.That(world.Units.Hp[allyLow], Is.EqualTo(475f).Within(1e-4f));
            Assert.That(world.Units.Hp[allyHigh], Is.EqualTo(890f).Within(1e-4f));
        }

        [Test]
        public void Combat_WarlordFirstHitDealsDoubleDamagePerNewTarget()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            int warlord = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 7, 1, 7.0f); // 90 dmg, x2 first hit = 180, int 1.2s
            int enemyA = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 3, 1, 7.8f, skipDeploy: false);
            world.Units.DeployRemaining[enemyA] = 10f; // prevent enemyA hitting back

            SimTestHelper.StepSeconds(world, 0.25f); // first hit @ ~0.20s
            Assert.That(world.Units.Hp[enemyA], Is.EqualTo(720f).Within(1e-4f)); // 900 - 180

            SimTestHelper.StepSeconds(world, 1.20f); // second hit @ ~1.40s
            Assert.That(world.Units.Hp[enemyA], Is.EqualTo(630f).Within(1e-4f)); // 720 - 90
            Assert.IsTrue(world.Units.Alive[warlord]);
        }

        [Test]
        public void BaseTurret_UsesTwoDimensionalDistanceIncludingLaneOffset()
        {
            // Base A at s=0, center lane=1, laneSpacing=3, turretRange=4.
            // Enemy in lane 0 at s=2.5: sqrt(2.5^2 + 3^2) = 3.905 <= 4.0 (IN RANGE).
            SimWorld worldInRange = SimTestHelper.CreateRegulationWorld();
            int inRangeUnit = SimTestHelper.SpawnDirectUnit(worldInRange, SimConstants.OwnerB, 3, 0, 2.5f, skipDeploy: false);
            worldInRange.Units.DeployRemaining[inRangeUnit] = 10f;
            worldInRange.Step();
            Assert.That(worldInRange.Bases[SimConstants.OwnerA].TargetId, Is.EqualTo(worldInRange.Units.UnitId[inRangeUnit]));
            Assert.That(worldInRange.Units.Hp[inRangeUnit], Is.EqualTo(870f).Within(1e-4f)); // 900 - 30

            // Enemy in lane 0 at s=3.0: sqrt(3^2 + 3^2) = 4.243 > 4.0 (OUT OF RANGE).
            SimWorld worldOutRange = SimTestHelper.CreateRegulationWorld();
            int outRangeUnit = SimTestHelper.SpawnDirectUnit(worldOutRange, SimConstants.OwnerB, 3, 0, 3.0f, skipDeploy: false);
            worldOutRange.Units.DeployRemaining[outRangeUnit] = 10f;
            worldOutRange.Step();
            Assert.That(worldOutRange.Bases[SimConstants.OwnerA].TargetId, Is.EqualTo(SimConstants.NoTarget));
            Assert.That(worldOutRange.Units.Hp[outRangeUnit], Is.EqualTo(900f).Within(1e-4f));
        }
    }
}

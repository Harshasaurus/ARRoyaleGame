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
            // Base A at (centerLane=0.5 -> x=0, s=0), Left Side Tower A at (lane 0 -> x=-2.5, s=1.6), turretRange=4.
            // Enemy in lane 0 at s=2.5: sqrt(2.5^2 + 2.5^2) = 3.535 <= 4.0 (IN RANGE of BOTH Base A and Left Tower A -> 60 dmg).
            SimWorld worldInRange = SimTestHelper.CreateRegulationWorld();
            worldInRange.Bases[SimConstants.OwnerA].IsAwake = true;
            int inRangeUnit = SimTestHelper.SpawnDirectUnit(worldInRange, SimConstants.OwnerB, 3, 0, 2.5f, skipDeploy: false);
            worldInRange.Units.DeployRemaining[inRangeUnit] = 10f;
            worldInRange.Step();
            Assert.That(worldInRange.Bases[SimConstants.OwnerA].TargetId, Is.EqualTo(worldInRange.Units.UnitId[inRangeUnit]));
            Assert.That(worldInRange.SideTowers[0].TargetId, Is.EqualTo(worldInRange.Units.UnitId[inRangeUnit]));
            Assert.That(worldInRange.Units.Hp[inRangeUnit], Is.EqualTo(840f).Within(1e-4f)); // 900 - 30 (King) - 30 (Left)

            // Enemy in lane 0 at s=3.5: sqrt(3.5^2 + 2.5^2) = 4.301 > 4.0 (OUT OF RANGE of Base A, still IN RANGE of Left Tower A).
            SimWorld worldOutRange = SimTestHelper.CreateRegulationWorld();
            worldOutRange.Bases[SimConstants.OwnerA].IsAwake = true;
            int outRangeUnit = SimTestHelper.SpawnDirectUnit(worldOutRange, SimConstants.OwnerB, 3, 0, 3.5f, skipDeploy: false);
            worldOutRange.Units.DeployRemaining[outRangeUnit] = 10f;
            worldOutRange.Step();
            Assert.That(worldOutRange.Bases[SimConstants.OwnerA].TargetId, Is.EqualTo(SimConstants.NoTarget));
            Assert.That(worldOutRange.SideTowers[0].TargetId, Is.EqualTo(worldOutRange.Units.UnitId[outRangeUnit]));
            Assert.That(worldOutRange.Units.Hp[outRangeUnit], Is.EqualTo(870f).Within(1e-4f)); // 900 - 30 (Left Tower only)
        }

        [Test]
        public void ThreeTowers_SideTowers1500HpFallBeforeKingTower3000HpTakesDamage()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();

            // Verify 3 towers per player: Left (1500), Middle King (3000), Right (1500)
            Assert.That(world.Bases[SimConstants.OwnerA].MaxHp, Is.EqualTo(3000f));
            Assert.That(world.Bases[SimConstants.OwnerB].MaxHp, Is.EqualTo(3000f));
            Assert.That(world.SideTowers[0].MaxHp, Is.EqualTo(1500f));
            Assert.That(world.SideTowers[1].MaxHp, Is.EqualTo(1500f));
            Assert.That(world.SideTowers[2].MaxHp, Is.EqualTo(1500f));
            Assert.That(world.SideTowers[3].MaxHp, Is.EqualTo(1500f));

            // Push Player A Warlord in Left Lane (0) at s=13.0 -> hits Enemy B Left Tower (s=14.4, 1500 HP), NOT King Tower!
            world.SideTowers[2].Hp = 120f;
            SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 7, 0, 13.0f);
            SimTestHelper.StepSeconds(world, 0.30f);

            Assert.That(world.SideTowers[2].Hp, Is.EqualTo(0f));
            Assert.That(world.Bases[SimConstants.OwnerB].Hp, Is.EqualTo(3000f), "Middle King Tower must remain untouched until Side Tower falls.");

            // After Left Tower falls, advancing in Lane 0 targets Enemy B Middle King Tower (3000 HP)
            SimTestHelper.StepSeconds(world, 2.0f);
            Assert.That(world.Bases[SimConstants.OwnerB].Hp, Is.LessThan(3000f));
        }

        [Test]
        public void KingTower_StaysDormantUntilDamagedOrSideTowerCollapsed_AndAwardsCrowns()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            Assert.IsFalse(world.Bases[SimConstants.OwnerA].IsAwake);
            Assert.IsFalse(world.Bases[SimConstants.OwnerB].IsAwake);
            Assert.That(world.GetCrowns(SimConstants.OwnerA), Is.EqualTo(0));

            // Enemy inside King turret range while King sleeps and both Side Towers intact -> King does NOT fire!
            int enemyInRange = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 3, 1, 2.0f, skipDeploy: false);
            world.Units.DeployRemaining[enemyInRange] = 10f;
            world.Step();
            Assert.That(world.Bases[SimConstants.OwnerA].TargetId, Is.EqualTo(SimConstants.NoTarget));

            // Side tower collapse wakes King Tower and awards +1 Crown to attacker B.
            world.SideTowers[0].Hp = 20f;
            SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 0, 0, 2.2f, skipDeploy: true);
            SimTestHelper.StepSeconds(world, 0.35f);

            Assert.That(world.SideTowers[0].Hp, Is.EqualTo(0f));
            Assert.IsTrue(world.Bases[SimConstants.OwnerA].IsAwake);
            Assert.That(world.GetCrowns(SimConstants.OwnerB), Is.EqualTo(1));

            // Destroying King Tower via the open Left Lane (0) awards 3 Crowns immediately.
            world.Bases[SimConstants.OwnerA].Hp = 1f;
            SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 0, 0, 1.0f, skipDeploy: true);
            SimTestHelper.StepSeconds(world, 0.35f);
            Assert.That(world.GetCrowns(SimConstants.OwnerB), Is.EqualTo(3));
        }

        [Test]
        public void SpellCards_FireballFrostAndRage_ApplyBlastSlowAndRage()
        {
            MatchRules baseRules = SimTestHelper.CreateCanonicalRules();
            var cards = new CardStats[11];
            System.Array.Copy(baseRules.Cards, cards, baseRules.Cards.Length);
            cards[8] = new CardStats(8, 4, 255, 1, 0f, CardKind.SpellFireball, 2.6f, 240f, 0f);
            cards[9] = new CardStats(9, 3, 255, 1, 0f, CardKind.SpellFrost, 2.8f, 0.5f, 4.0f);
            cards[10] = new CardStats(10, 2, 255, 1, 0f, CardKind.SpellRage, 3.0f, 1.4f, 4.5f);
            MatchRules rules = new MatchRules(
                baseRules.TickRateHz, baseRules.CountdownSeconds, baseRules.RegulationSeconds, baseRules.SurgeStartSeconds,
                baseRules.SuddenDeathSeconds, baseRules.EnergyMax, baseRules.EnergyStart, baseRules.EnergyRegenNormal,
                baseRules.EnergyRegenSurge, baseRules.LaneCount, baseRules.LaneLength, baseRules.LaneSpacing,
                baseRules.DeployZoneMinA, baseRules.DeployZoneMaxA, baseRules.DeployZoneMinB, baseRules.DeployZoneMaxB,
                baseRules.BaseHp, baseRules.BaseRadius, baseRules.TurretDamage, baseRules.TurretInterval, baseRules.TurretRange,
                baseRules.MaxUnitsPerPlayer, baseRules.MaxUnitsPerPlayerPerLane, baseRules.CommandRateLimitPerSecond,
                baseRules.TargetHysteresis, baseRules.AttackWindUpSeconds, baseRules.EnemyBlockDistance, baseRules.FriendlyQueueSpacing,
                baseRules.Units, cards);

            var world = new SimWorld(in rules);
            world.StartMatch(1u, 2u, skipCountdown: true, deckMaskA: 0x76543210u, deckMaskB: 0x76543210u);
            world.GetPlayer(SimConstants.OwnerA).Energy = 10f;
            world.GetPlayer(SimConstants.OwnerA).SetDeckOrder(8, 9, 10, 0, 1, 2, 3, 4); // Fireball(8), Frost(9), Rage(10)

            int enemyTank = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerB, 3, 1, 12.0f, skipDeploy: false);
            int allyKnight = SimTestHelper.SpawnDirectUnit(world, SimConstants.OwnerA, 0, 1, 10.0f, skipDeploy: false);

            // 1. Cast Fireball (slot 0) anywhere (s = 12.0m on enemy side) -> deals 240 AoE damage to enemyTank
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 1, 12.0f));
            world.Step();
            Assert.That(world.Units.Hp[enemyTank], Is.EqualTo(660f).Within(1e-4f));

            // 2. Cast Frost (slot 1) at s = 12.0m -> refreshes SlowRemaining on enemyTank inside the Frost zone!
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 1, 1, 12.0f));
            world.Step();
            Assert.Greater(world.Units.SlowRemaining[enemyTank], 0.15f);

            // 3. Cast Rage (slot 2) at s = 10.0m -> refreshes RageRemaining on allyKnight inside the Rage zone!
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 2, 1, 10.0f));
            world.Step();
            Assert.Greater(world.Units.RageRemaining[allyKnight], 0.15f);
        }

        [Test]
        public void PocketDeploy_UnlocksForwardZoneOnSideTowerFall()
        {
            SimWorld world = SimTestHelper.CreateRegulationWorld();
            world.GetPlayer(SimConstants.OwnerA).Energy = 10f;
            world.GetDeployZoneBounds(SimConstants.OwnerA, 0, out float minBefore, out float maxBefore);
            Assert.That(minBefore, Is.EqualTo(1.0f));
            Assert.That(maxBefore, Is.EqualTo(6.0f));

            // Dropping at s=9.5 on Lane 0 is rejected while B's Left Tower still stands.
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 0, 9.5f));
            world.Step();
            Assert.That(world.Units.ActiveCount, Is.EqualTo(0));

            // Collapse Enemy B Left Tower (SideTowers[2]) -> Lane 0 extends forward, Right Lane (1) stays locked!
            world.SideTowers[2].Hp = 0f;
            world.GetDeployZoneBounds(SimConstants.OwnerA, 0, out _, out float maxAfterOpen);
            world.GetDeployZoneBounds(SimConstants.OwnerA, 1, out _, out float maxRightLocked);
            Assert.Greater(maxAfterOpen, 9.5f);
            Assert.That(maxRightLocked, Is.EqualTo(6.0f));

            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 0, 9.5f));
            world.Step();
            Assert.That(world.Units.ActiveCount, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void DeployZones_AllowAngledKingConnectorTrailsAndFullPocketReach()
        {
            MatchRules baseRules = SimTestHelper.CreateCanonicalRules();
            MatchRules fullEdgeRules = new MatchRules(
                baseRules.TickRateHz,
                baseRules.CountdownSeconds,
                baseRules.RegulationSeconds,
                baseRules.SurgeStartSeconds,
                baseRules.SuddenDeathSeconds,
                baseRules.EnergyMax,
                baseRules.EnergyStart,
                baseRules.EnergyRegenNormal,
                baseRules.EnergyRegenSurge,
                baseRules.LaneCount,
                baseRules.LaneLength,
                baseRules.LaneSpacing,
                0.0f,
                6.0f,
                10.0f,
                16.0f,
                baseRules.BaseHp,
                baseRules.BaseRadius,
                baseRules.TurretDamage,
                baseRules.TurretInterval,
                baseRules.TurretRange,
                baseRules.MaxUnitsPerPlayer,
                baseRules.MaxUnitsPerPlayerPerLane,
                baseRules.CommandRateLimitPerSecond,
                baseRules.TargetHysteresis,
                baseRules.AttackWindUpSeconds,
                baseRules.EnemyBlockDistance,
                baseRules.FriendlyQueueSpacing,
                baseRules.Units,
                baseRules.Cards);

            SimWorld world = new SimWorld(in fullEdgeRules);
            world.StartMatch(11u, 22u, skipCountdown: true);
            world.GetPlayer(SimConstants.OwnerA).SetDeckOrder(0, 1, 2, 3, 4, 5, 6, 7);
            world.GetPlayer(SimConstants.OwnerB).SetDeckOrder(0, 1, 2, 3, 4, 5, 6, 7);
            world.GetPlayer(SimConstants.OwnerA).Energy = 10f;
            world.GetPlayer(SimConstants.OwnerB).Energy = 10f;

            // Both own angled King-to-SideTower trails (OwnerA s=0.05..1.5, OwnerB s=14.5..15.95) accept deployments.
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 0, 0.25f));
            world.Enqueue(new PlayCardCommand(SimConstants.OwnerB, 0, 1, 15.75f));
            world.Step();
            Assert.That(world.Units.ActiveCount, Is.EqualTo(2));

            // Collapsing Enemy Side Tower opens Pocket Deploy all the way onto North angled connector trail (14.4..15.75).
            world.SideTowers[2].Hp = 0f;
            world.GetDeployZoneBounds(SimConstants.OwnerA, 0, out float minPocket, out float maxPocket);
            Assert.That(minPocket, Is.EqualTo(0.0f));
            Assert.That(maxPocket, Is.GreaterThanOrEqualTo(15.7f));

            world.Enqueue(new PlayCardCommand(SimConstants.OwnerA, 0, 0, 15.5f));
            world.Step();
            Assert.That(world.Units.ActiveCount, Is.EqualTo(3));
        }
    }
}

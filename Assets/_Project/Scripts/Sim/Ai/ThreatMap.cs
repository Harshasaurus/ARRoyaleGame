using System;

namespace Lanefront.Sim.Ai
{
    /// <summary>Preallocated board evaluator computing per-lane threat within 8 sim meters and unit matchup scores.</summary>
    public sealed class ThreatMap
    {
        const float ThreatScanRangeMeters = 8.0f;

        public readonly float[] LaneEnemyThreatNearBase;
        public readonly float[] LaneEnemyTotalPower;
        public readonly float[] LaneAllyTotalPower;
        public readonly int[] BiggestThreatSlot;
        public readonly float[] BiggestThreatScore;

        readonly int _laneCount;

        /// <summary>Allocates reusable threat analysis arrays for the configured lane count.</summary>
        public ThreatMap(int laneCount)
        {
            _laneCount = laneCount > 0 ? laneCount : 3;
            LaneEnemyThreatNearBase = new float[_laneCount];
            LaneEnemyTotalPower = new float[_laneCount];
            LaneAllyTotalPower = new float[_laneCount];
            BiggestThreatSlot = new int[_laneCount];
            BiggestThreatScore = new float[_laneCount];
        }

        /// <summary>Recomputes per-lane enemy threats from observable board state without allocating.</summary>
        public void Evaluate(SimWorld world, byte mySlot)
        {
            for (int l = 0; l < _laneCount; l++)
            {
                LaneEnemyThreatNearBase[l] = 0f;
                LaneEnemyTotalPower[l] = 0f;
                LaneAllyTotalPower[l] = 0f;
                BiggestThreatSlot[l] = -1;
                BiggestThreatScore[l] = 0f;
            }

            MatchRules rules = world.Rules;
            UnitStore units = world.Units;
            float myBaseS = world.Bases[mySlot].PosS;

            for (int i = 0; i < units.ActiveCount; i++)
            {
                int slot = units.ActiveSlots[i];
                byte lane = units.Lane[slot];
                if (lane >= _laneCount)
                {
                    continue;
                }

                if (!rules.TryGetUnit(units.DefId[slot], out UnitStats stats))
                {
                    continue;
                }

                float dps = stats.AttackInterval > 0f ? stats.Damage / stats.AttackInterval : 10f;
                float power = units.Hp[slot] * dps;

                if (units.Owner[slot] == mySlot)
                {
                    LaneAllyTotalPower[lane] += power;
                    continue;
                }

                LaneEnemyTotalPower[lane] += power;
                float distToMyBase = MathF.Abs(units.PosS[slot] - myBaseS);
                if (distToMyBase <= ThreatScanRangeMeters + 1e-4f)
                {
                    LaneEnemyThreatNearBase[lane] += power;
                    if (power > BiggestThreatScore[lane])
                    {
                        BiggestThreatScore[lane] = power;
                        BiggestThreatSlot[lane] = slot;
                    }
                }
            }
        }

        /// <summary>Computes unit efficiency sqrt(totalHP * totalDPS) / cost for offense and card-choice tie breaking.</summary>
        public static float ComputeCardEfficiency(in CardStats card, in UnitStats unit)
        {
            if (card.Cost == 0)
            {
                return 0f;
            }

            float count = card.SpawnCount > 0 ? card.SpawnCount : 1f;
            float totalHp = unit.MaxHp * count;
            float totalDps = (unit.AttackInterval > 0f ? unit.Damage / unit.AttackInterval : 0f) * count;

            return MathF.Sqrt(totalHp * totalDps) / card.Cost;
        }

        /// <summary>Returns canonical GDD Section 4.8 matchup desirability for candidate card against target unit.</summary>
        public static float ScoreCounter(in CardStats card, in UnitStats candidate, in UnitStats enemy, UnitLayer enemyLayer)
        {
            // Cannot counter a flying threat with ground-only attackers or pure passive healers alone.
            bool canHitEnemy = enemyLayer == UnitLayer.Ground
                ? (candidate.Targets & TargetMask.Ground) != 0
                : (candidate.Targets & TargetMask.Air) != 0;

            if (!canHitEnemy)
            {
                return -1000f;
            }

            float score = ComputeCardEfficiency(in card, in candidate);

            // Archetype matchup bonuses based on GDD Section 4.8 counter map:
            // Footman(0) -> Mortar(6), Mender(5); Archer(1) -> Skyraider(4), Bulwark(3);
            // Swarm(2) -> Bulwark(3), Warlord(7); Bulwark(3) -> Footman(0), Archer(1);
            // Skyraider(4) -> Mortar(6), Mender(5); Mortar(6) -> Swarm(2); Warlord(7) -> Bulwark(3), Footman(0).
            if (candidate.Targets == TargetMask.Both && enemyLayer == UnitLayer.Air)
            {
                score += 45f;
            }

            if (candidate.SplashRadius > 0f && enemy.MaxHp < 100f)
            {
                score += 40f;
            }

            if (card.SpawnCount >= 3 && enemy.SplashRadius == 0f && enemy.MaxHp >= 600f)
            {
                score += 38f;
            }

            if (candidate.FirstHitMultiplier > 1f && enemy.MaxHp >= 180f)
            {
                score += 35f;
            }

            if (candidate.MaxHp >= 700f && enemy.Damage <= 40f && enemy.MaxHp <= 250f)
            {
                score += 30f;
            }

            if (candidate.Speed >= 1.2f && enemy.MinRange > 0f)
            {
                score += 32f;
            }

            // Avoid walking expensive single-target melee into splash or high burst unnecessarily.
            if (card.SpawnCount >= 3 && enemy.SplashRadius > 0f)
            {
                score -= 25f;
            }

            return score;
        }
    }
}

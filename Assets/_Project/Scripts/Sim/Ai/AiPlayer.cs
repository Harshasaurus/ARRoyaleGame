using System;
using System.Collections.Generic;

namespace Lanefront.Sim.Ai
{
    /// <summary>Deterministic AI command source observing only board state, bases, and own hand/energy.</summary>
    public sealed class AiPlayer : ICommandSource
    {
        const float DefendThreatThreshold = 1500f;
        const float BankEnergyTarget = 8.0f;

        public byte PlayerSlot { get; }
        public AiDifficulty Difficulty { get; }

        readonly ThreatMap _threatMap;
        readonly int _reactionIntervalTicks;
        int _nextThinkTick;
        int _leadCardId;
        bool _waitingToPlayLeadCard;
        bool _committingPush;
        int _commitLane;

        /// <summary>Constructs a configurable deterministic AI opponent reading only public board state and own hand.</summary>
        public AiPlayer(byte playerSlot, AiDifficulty difficulty, int tickRateHz = 20, int laneCount = 3, int leadCardId = -1)
        {
            PlayerSlot = playerSlot;
            Difficulty = difficulty;
            _threatMap = new ThreatMap(laneCount);

            float reactionDelaySeconds = difficulty switch
            {
                AiDifficulty.Easy => 1.0f,
                AiDifficulty.Normal => 0.5f,
                AiDifficulty.Hard => 0.2f,
                _ => 0.5f
            };

            _reactionIntervalTicks = Math.Max(1, (int)MathF.Round(reactionDelaySeconds * tickRateHz));
            _nextThinkTick = playerSlot; // Slight stagger avoids exact same-tick deterministic tie mirrors.
            _leadCardId = leadCardId;
            _waitingToPlayLeadCard = leadCardId >= 0;
            _committingPush = false;
            _commitLane = -1;
        }

        /// <summary>Resets internal AI timers and optional opening lead card before reusing across matches.</summary>
        public void Reset(int leadCardId = -1)
        {
            _nextThinkTick = PlayerSlot;
            _leadCardId = leadCardId;
            _waitingToPlayLeadCard = leadCardId >= 0;
            _committingPush = false;
            _commitLane = -1;
        }

        /// <summary>Evaluates board threat and emits zero or one card command at the AI reaction cadence.</summary>
        public void CollectCommands(SimWorld world, int tick, List<PlayCardCommand> destination)
        {
            if (world.Phase != MatchPhase.Regulation && world.Phase != MatchPhase.SuddenDeath)
            {
                return;
            }

            if (tick < _nextThinkTick)
            {
                return;
            }

            _nextThinkTick = tick + _reactionIntervalTicks;

            PlayerData self = world.GetPlayer(PlayerSlot);
            MatchRules rules = world.Rules;

            _threatMap.Evaluate(world, PlayerSlot);

            if (TryFindHighestThreatLane(in rules, out int threatLane, out float maxThreat))
            {
                _committingPush = false;
                _commitLane = -1;
                TryDefendLane(world, self, in rules, threatLane, maxThreat, destination);
                return;
            }

            float requiredBank = world.SurgeActive || world.Phase == MatchPhase.SuddenDeath ? 5.0f : BankEnergyTarget;
            if (!_committingPush)
            {
                if (self.Energy + 1e-4f < requiredBank)
                {
                    return;
                }

                _committingPush = true;
                _commitLane = -1;
            }
            else if (self.Energy < 3.0f)
            {
                _committingPush = false;
                _commitLane = -1;
                return;
            }

            if (_waitingToPlayLeadCard && TryIssueLeadCard(world, self, in rules, tick, destination))
            {
                return;
            }

            TryPushWeakestLane(world, self, in rules, tick, destination);
        }

        bool TryIssueLeadCard(SimWorld world, PlayerData self, in MatchRules rules, int tick, List<PlayCardCommand> destination)
        {
            byte leadId = (byte)_leadCardId;
            int foundSlot = -1;
            for (int s = 0; s < SimConstants.HandSize; s++)
            {
                if (self.Hand[s] == leadId)
                {
                    foundSlot = s;
                    break;
                }
            }

            if (foundSlot < 0)
            {
                _waitingToPlayLeadCard = false;
                return false;
            }

            if (!rules.TryGetCard(leadId, out CardStats card) || !rules.TryGetUnit(card.UnitDefId, out UnitStats stats))
            {
                _waitingToPlayLeadCard = false;
                return false;
            }

            // Wait until AI can afford the forced lead card so lead-card balance runs isolate its true opening effect.
            if (self.Energy + 1e-4f < card.Cost)
            {
                return true;
            }

            byte lane = (byte)((PlayerSlot + tick) % rules.LaneCount);
            if (!HasLaneRoom(world, lane, card))
            {
                return false;
            }

            float deployS = ChooseOffensiveDeployS(in rules, in stats, _threatMap.LaneAllyTotalPower[lane] > 0f);
            destination.Add(new PlayCardCommand(PlayerSlot, (byte)foundSlot, lane, deployS));
            _commitLane = lane;
            _waitingToPlayLeadCard = false;
            return true;
        }

        bool TryFindHighestThreatLane(in MatchRules rules, out int bestLane, out float bestThreat)
        {
            bestLane = -1;
            bestThreat = DefendThreatThreshold;

            for (int l = 0; l < rules.LaneCount; l++)
            {
                float threat = _threatMap.LaneEnemyThreatNearBase[l];
                if (threat > bestThreat)
                {
                    bestThreat = threat;
                    bestLane = l;
                }
            }

            return bestLane >= 0;
        }

        void TryDefendLane(
            SimWorld world,
            PlayerData self,
            in MatchRules rules,
            int lane,
            float laneThreat,
            List<PlayCardCommand> destination)
        {
            int enemySlot = _threatMap.BiggestThreatSlot[lane];
            if (enemySlot < 0 || !rules.TryGetUnit(world.Units.DefId[enemySlot], out UnitStats enemyStats))
            {
                return;
            }

            UnitLayer enemyLayer = world.Units.Layer[enemySlot];
            float enemyPosS = world.Units.PosS[enemySlot];

            int bestHandSlot = -1;
            float bestScore = float.MinValue;
            CardStats bestCard = default;
            UnitStats bestStats = default;

            for (int s = 0; s < SimConstants.HandSize; s++)
            {
                byte cardId = self.Hand[s];
                if (!rules.TryGetCard(cardId, out CardStats card) || !rules.TryGetUnit(card.UnitDefId, out UnitStats unit))
                {
                    continue;
                }

                if (self.Energy + 1e-4f < card.Cost || !HasLaneRoom(world, (byte)lane, card))
                {
                    continue;
                }

                float score = ThreatMap.ScoreCounter(in card, in unit, in enemyStats, enemyLayer);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestHandSlot = s;
                    bestCard = card;
                    bestStats = unit;
                }
            }

            if (bestHandSlot < 0 || bestScore <= 0f)
            {
                return;
            }

            // Hard difficulty avoids sacrificing low-HP fragile cards directly into massive losing clusters.
            if (Difficulty == AiDifficulty.Hard)
            {
                float ourPower = bestStats.MaxHp * bestCard.SpawnCount *
                    (bestStats.AttackInterval > 0f ? bestStats.Damage / bestStats.AttackInterval : 5f);
                if (ourPower * 4.0f < laneThreat && self.Energy < 6.0f)
                {
                    return;
                }
            }

            float deployS = ChooseDefensiveDeployS(in rules, in bestStats, enemyPosS);
            destination.Add(new PlayCardCommand(PlayerSlot, (byte)bestHandSlot, (byte)lane, deployS));
        }

        void TryPushWeakestLane(
            SimWorld world,
            PlayerData self,
            in MatchRules rules,
            int tick,
            List<PlayCardCommand> destination)
        {
            int bestLane = _commitLane >= 0 && _commitLane < rules.LaneCount &&
                           world.Units.CountForPlayerInLane(PlayerSlot, (byte)_commitLane) < rules.MaxUnitsPerPlayerPerLane
                ? _commitLane
                : 0;

            if (bestLane == 0 && _commitLane < 0)
            {
                float lowestEnemyScore = float.MaxValue;

                for (int l = 0; l < rules.LaneCount; l++)
                {
                    int lane = (l + tick + PlayerSlot) % rules.LaneCount;
                    float netThreat = _threatMap.LaneEnemyTotalPower[lane] - _threatMap.LaneAllyTotalPower[lane] * 0.25f;
                    if (world.Units.CountForPlayerInLane(PlayerSlot, (byte)lane) >= rules.MaxUnitsPerPlayerPerLane)
                    {
                        continue;
                    }

                    if (netThreat < lowestEnemyScore)
                    {
                        lowestEnemyScore = netThreat;
                        bestLane = lane;
                    }
                }
            }

            _commitLane = bestLane;

            int bestSlot = -1;
            float bestEfficiency = -1f;
            UnitStats bestStats = default;

            for (int s = 0; s < SimConstants.HandSize; s++)
            {
                byte cardId = self.Hand[s];
                if (!rules.TryGetCard(cardId, out CardStats card) || !rules.TryGetUnit(card.UnitDefId, out UnitStats unit))
                {
                    continue;
                }

                if (self.Energy + 1e-4f < card.Cost || !HasLaneRoom(world, (byte)bestLane, card))
                {
                    continue;
                }

                // Avoid blind-leading solo with pure Mender without allies on board; value Mender behind strong frontline.
                float eff;
                if (unit.Targets == TargetMask.None && unit.HealAmount > 0f)
                {
                    if (_threatMap.LaneAllyTotalPower[bestLane] <= 0f)
                    {
                        continue;
                    }

                    eff = _threatMap.LaneAllyTotalPower[bestLane] >= 12000f ? 28f : 12f;
                }
                else
                {
                    eff = ThreatMap.ComputeCardEfficiency(in card, in unit);
                }

                if (eff > bestEfficiency)
                {
                    bestEfficiency = eff;
                    bestSlot = s;
                    bestStats = unit;
                }
            }

            if (bestSlot < 0)
            {
                return;
            }

            float deployS = ChooseOffensiveDeployS(in rules, in bestStats, _threatMap.LaneAllyTotalPower[bestLane] > 0f);
            destination.Add(new PlayCardCommand(PlayerSlot, (byte)bestSlot, (byte)bestLane, deployS));
        }

        bool HasLaneRoom(SimWorld world, byte lane, in CardStats card)
        {
            int count = card.SpawnCount > 0 ? card.SpawnCount : 1;
            return world.Units.CountForPlayer(PlayerSlot) + count <= world.Rules.MaxUnitsPerPlayer &&
                   world.Units.CountForPlayerInLane(PlayerSlot, lane) + count <= world.Rules.MaxUnitsPerPlayerPerLane;
        }

        float ChooseDefensiveDeployS(in MatchRules rules, in UnitStats unit, float enemyPosS)
        {
            float min = PlayerSlot == SimConstants.OwnerA ? rules.DeployZoneMinA : rules.DeployZoneMinB;
            float max = PlayerSlot == SimConstants.OwnerA ? rules.DeployZoneMaxA : rules.DeployZoneMaxB;

            if (unit.Range >= 3.0f || unit.HealAmount > 0f)
            {
                // Place ranged / support defenders near home side of deploy zone so base turret covers them.
                return PlayerSlot == SimConstants.OwnerA ? min + 0.8f : max - 0.8f;
            }

            float clampedEnemy = Math.Clamp(enemyPosS, min, max);
            if (PlayerSlot == SimConstants.OwnerA)
            {
                return Math.Clamp(clampedEnemy - 0.7f, min, max);
            }

            return Math.Clamp(clampedEnemy + 0.7f, min, max);
        }

        float ChooseOffensiveDeployS(in MatchRules rules, in UnitStats unit, bool hasAlliesInLane)
        {
            float min = PlayerSlot == SimConstants.OwnerA ? rules.DeployZoneMinA : rules.DeployZoneMinB;
            float max = PlayerSlot == SimConstants.OwnerA ? rules.DeployZoneMaxA : rules.DeployZoneMaxB;

            if (unit.Range >= 3.0f || unit.HealAmount > 0f)
            {
                return PlayerSlot == SimConstants.OwnerA ? min + 1.2f : max - 1.2f;
            }

            if (!hasAlliesInLane && unit.MaxHp < 500f)
            {
                // Deploy fast/light openers near home edge so heavier tanks/escorts deploy ahead.
                return PlayerSlot == SimConstants.OwnerA ? min + 0.4f : max - 0.4f;
            }

            if (unit.MaxHp >= 500f)
            {
                return PlayerSlot == SimConstants.OwnerA ? max - 0.8f : min + 0.8f;
            }

            return PlayerSlot == SimConstants.OwnerA ? max - 1.5f : min + 1.5f;
        }
    }
}

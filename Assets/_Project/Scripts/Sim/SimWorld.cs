using System;
using Lanefront.Sim.Systems;

namespace Lanefront.Sim
{
    /// <summary>Active temporary spell zone (Frost slow or Rage boost) on the tabletop.</summary>
    public struct SpellZoneData
    {
        public bool Active;
        public byte Owner;
        public CardKind Kind;
        public byte Lane;
        public float PosS;
        public float Radius;
        public float Power;
        public float RemainingSeconds;
    }

    /// <summary>Pure deterministic fixed-step simulation world driving all 9 gameplay systems at 20 Hz.</summary>
    public sealed class SimWorld
    {
        public readonly MatchRules Rules;
        public readonly UnitStore Units;
        public readonly BaseData[] Bases;
        public readonly BaseData[] SideTowers;
        public readonly SpellZoneData[] SpellZones;

        readonly PlayerData[] _players;
        readonly PlayCardCommand[][] _pendingCommands;
        readonly int[] _pendingCounts;
        readonly ISimSystem[] _systems;

        MatchPhase _phaseBeforePause;
        int _combatTicks;
        int _suddenDeathTicks;

        public MatchPhase Phase { get; private set; }
        public PauseReason PauseReason { get; private set; }
        public MatchEndReason EndReason { get; private set; }
        public byte WinnerSlot { get; private set; }
        public int Tick { get; private set; }
        public float CountdownRemaining { get; private set; }
        public float ElapsedMatchSeconds { get; private set; }
        public float SuddenDeathElapsedSeconds { get; private set; }
        public bool SurgeActive { get; private set; }

        /// <summary>Constructs a reusable deterministic simulation world from baked MatchRules.</summary>
        public SimWorld(in MatchRules rules)
        {
            Rules = rules;
            Units = new UnitStore();
            Bases = new BaseData[SimConstants.PlayerCount];
            SideTowers = new BaseData[SimConstants.PlayerCount * 2];
            SpellZones = new SpellZoneData[SimConstants.MaxSpellZones];
            _players = new[]
            {
                new PlayerData(SimConstants.OwnerA, rules.CommandRateLimitPerSecond),
                new PlayerData(SimConstants.OwnerB, rules.CommandRateLimitPerSecond)
            };
            _pendingCommands = new[]
            {
                new PlayCardCommand[SimConstants.CommandQueueCapacity],
                new PlayCardCommand[SimConstants.CommandQueueCapacity]
            };
            _pendingCounts = new int[SimConstants.PlayerCount];

            // Fixed canonical GDD system execution order.
            _systems = new ISimSystem[]
            {
                new CommandSystem(),
                new EnergySystem(),
                new TimerSystem(),
                new TargetingSystem(),
                new CombatSystem(),
                new ApplyDamageSystem(),
                new MovementSystem(),
                new DeathSystem(),
                new MatchRuleSystem()
            };

            Phase = MatchPhase.Lobby;
            WinnerSlot = SimConstants.NoPlayer;
        }

        /// <summary>Resets all world state and starts a new deterministic match from seeded decks.</summary>
        public void StartMatch(uint seedA, uint seedB, bool skipCountdown = false, uint deckMaskA = 0u, uint deckMaskB = 0u)
        {
            Units.Reset();
            _players[SimConstants.OwnerA].Reset(in Rules, seedA, deckMaskA);
            _players[SimConstants.OwnerB].Reset(in Rules, seedB, deckMaskB);
            ClearPendingCommands(SimConstants.OwnerA);
            ClearPendingCommands(SimConstants.OwnerB);

            for (int z = 0; z < SpellZones.Length; z++)
            {
                SpellZones[z] = default;
            }

            Bases[SimConstants.OwnerA] = new BaseData
            {
                Owner = SimConstants.OwnerA,
                Lane = SimConstants.KingLaneSentinel,
                IsAwake = false,
                PosS = 0f,
                Hp = Rules.BaseHp,
                MaxHp = Rules.BaseHp,
                TurretCooldown = 0f,
                TargetId = SimConstants.NoTarget,
                DamageDelta = 0f
            };

            Bases[SimConstants.OwnerB] = new BaseData
            {
                Owner = SimConstants.OwnerB,
                Lane = SimConstants.KingLaneSentinel,
                IsAwake = false,
                PosS = Rules.LaneLength,
                Hp = Rules.BaseHp,
                MaxHp = Rules.BaseHp,
                TurretCooldown = 0f,
                TargetId = SimConstants.NoTarget,
                DamageDelta = 0f
            };

            float sideHp = Rules.BaseHp * SimConstants.SideTowerHpRatio;
            float sideOffset = MathF.Min(SimConstants.SideTowerOffsetS, Rules.LaneLength * 0.25f);
            byte rightLane = (byte)Math.Max(1, Rules.LaneCount - 1);
            InitSideTower(0, SimConstants.OwnerA, 0, sideOffset, sideHp);
            InitSideTower(1, SimConstants.OwnerA, rightLane, sideOffset, sideHp);
            InitSideTower(2, SimConstants.OwnerB, 0, Rules.LaneLength - sideOffset, sideHp);
            InitSideTower(3, SimConstants.OwnerB, rightLane, Rules.LaneLength - sideOffset, sideHp);

            Tick = 0;
            _combatTicks = 0;
            _suddenDeathTicks = 0;
            ElapsedMatchSeconds = 0f;
            SuddenDeathElapsedSeconds = 0f;
            SurgeActive = false;
            PauseReason = PauseReason.None;
            EndReason = MatchEndReason.None;
            WinnerSlot = SimConstants.NoPlayer;

            if (skipCountdown || Rules.CountdownSeconds <= 0f)
            {
                CountdownRemaining = 0f;
                Phase = MatchPhase.Regulation;
            }
            else
            {
                CountdownRemaining = Rules.CountdownSeconds;
                Phase = MatchPhase.Countdown;
            }

            _phaseBeforePause = Phase;
        }

        /// <summary>Returns index in SideTowers for a player's Left (lane 0) or Right (last lane) tower, or -1 if none.</summary>
        public int GetSideTowerIndex(byte owner, byte lane)
        {
            byte rightLane = (byte)Math.Max(1, Rules.LaneCount - 1);
            if (owner >= SimConstants.PlayerCount || (lane != 0 && lane != rightLane))
            {
                return -1;
            }

            return owner * 2 + (lane == rightLane ? 1 : 0);
        }

        /// <summary>Resolves the active enemy structure targeted by an attacker pushing along the specified lane.</summary>
        public bool TryGetActiveLaneTarget(byte attackerOwner, byte lane, out float targetPosS, out float targetRadius, out int sideTowerIdx)
        {
            byte enemyOwner = attackerOwner == SimConstants.OwnerA ? SimConstants.OwnerB : SimConstants.OwnerA;
            sideTowerIdx = GetSideTowerIndex(enemyOwner, lane);
            if (sideTowerIdx >= 0 && SideTowers[sideTowerIdx].Hp > 0f)
            {
                targetPosS = SideTowers[sideTowerIdx].PosS;
                targetRadius = Rules.BaseRadius * SimConstants.SideTowerRadiusScale;
                return true;
            }

            sideTowerIdx = -1;
            targetPosS = Bases[enemyOwner].PosS;
            targetRadius = Rules.BaseRadius;
            return true;
        }

        /// <summary>Computes unit 2D coordinates (worldX, worldS), angling smoothly inward to King Tower (x = 0) after the lane's side tower falls.</summary>
        public void GetUnit2DPos(byte lane, byte owner, float posS, out float worldX, out float worldS)
        {
            float centerLane = (Rules.LaneCount - 1) * 0.5f;
            float laneX = (lane - centerLane) * Rules.LaneSpacing;
            worldX = laneX;
            worldS = posS;

            float sideOffset = MathF.Min(SimConstants.SideTowerOffsetS, Rules.LaneLength * 0.25f);
            float sideRadius = Rules.BaseRadius * SimConstants.SideTowerRadiusScale;
            float kingStopOffset = Rules.BaseRadius;
            if (owner == SimConstants.OwnerA && posS < sideOffset)
            {
                float t = sideOffset > 1e-4f ? Math.Clamp(posS / sideOffset, 0f, 1f) : 1f;
                worldX = laneX * t;
                return;
            }

            if (owner == SimConstants.OwnerB && posS > Rules.LaneLength - sideOffset)
            {
                float t = sideOffset > 1e-4f ? Math.Clamp((Rules.LaneLength - posS) / sideOffset, 0f, 1f) : 1f;
                worldX = laneX * t;
                return;
            }

            byte enemyOwner = owner == SimConstants.OwnerA ? SimConstants.OwnerB : SimConstants.OwnerA;
            int sideIdx = GetSideTowerIndex(enemyOwner, lane);
            if (sideIdx < 0 || SideTowers[sideIdx].Hp > 0f)
            {
                return;
            }

            if (owner == SimConstants.OwnerA)
            {
                float turnStartS = Rules.LaneLength - sideOffset - sideRadius;
                float kingStopS = Rules.LaneLength - kingStopOffset;
                if (posS > turnStartS && kingStopS > turnStartS + 1e-4f)
                {
                    float t = Math.Clamp((posS - turnStartS) / (kingStopS - turnStartS), 0f, 1f);
                    worldX = laneX * (1f - t);
                }
            }
            else
            {
                float turnStartS = sideOffset + sideRadius;
                float kingStopS = kingStopOffset;
                if (posS < turnStartS && turnStartS > kingStopS + 1e-4f)
                {
                    float t = Math.Clamp((turnStartS - posS) / (turnStartS - kingStopS), 0f, 1f);
                    worldX = laneX * (1f - t);
                }
            }
        }

        /// <summary>Computes intact tower count (up to 3) and combined remaining tower HP for tiebreaking.</summary>
        public void GetTowerStandingsScore(byte owner, out int intactTowers, out float totalHp)
        {
            intactTowers = Bases[owner].Hp > 0f ? 1 : 0;
            totalHp = Bases[owner].Hp;

            int baseIdx = owner * 2;
            for (int k = 0; k < 2; k++)
            {
                float hp = SideTowers[baseIdx + k].Hp;
                if (hp > 0f)
                {
                    intactTowers++;
                }
                totalHp += hp;
            }
        }

        void InitSideTower(int idx, byte owner, byte lane, float posS, float maxHp)
        {
            SideTowers[idx] = new BaseData
            {
                Owner = owner,
                Lane = lane,
                IsAwake = true,
                PosS = posS,
                Hp = maxHp,
                MaxHp = maxHp,
                TurretCooldown = 0f,
                TargetId = SimConstants.NoTarget,
                DamageDelta = 0f
            };
        }

        /// <summary>Resolves valid deploy zone [minS, maxS] for playerSlot in lane, expanding forward into open Side Pockets.</summary>
        public void GetDeployZoneBounds(byte playerSlot, byte lane, out float minS, out float maxS)
        {
            if (playerSlot == SimConstants.OwnerA)
            {
                minS = Rules.DeployZoneMinA;
                maxS = Rules.DeployZoneMaxA;
                int enemySide = GetSideTowerIndex(SimConstants.OwnerB, lane);
                if (enemySide >= 0 && SideTowers[enemySide].Hp <= 0f)
                {
                    maxS = MathF.Min(Rules.LaneLength - 0.25f, Rules.DeployZoneMaxA + SimConstants.PocketDeployExtensionS);
                }
            }
            else
            {
                minS = Rules.DeployZoneMinB;
                maxS = Rules.DeployZoneMaxB;
                int enemySide = GetSideTowerIndex(SimConstants.OwnerA, lane);
                if (enemySide >= 0 && SideTowers[enemySide].Hp <= 0f)
                {
                    minS = MathF.Max(0.25f, Rules.DeployZoneMinB - SimConstants.PocketDeployExtensionS);
                }
            }
        }

        /// <summary>Computes Clash-style 0..3 Crowns earned by attackerOwner (3 when King falls, else +1 per fallen Side Tower).</summary>
        public int GetCrowns(byte attackerOwner)
        {
            byte defender = attackerOwner == SimConstants.OwnerA ? SimConstants.OwnerB : SimConstants.OwnerA;
            if (Bases[defender].Hp <= 0f)
            {
                return 3;
            }

            int crowns = 0;
            int baseIdx = defender * 2;
            if (SideTowers[baseIdx].Hp <= 0f) crowns++;
            if (SideTowers[baseIdx + 1].Hp <= 0f) crowns++;
            return crowns;
        }

        /// <summary>Returns the mutable state holder for player slot 0 or 1.</summary>
        public PlayerData GetPlayer(byte playerSlot)
        {
            return _players[playerSlot];
        }

        /// <summary>Queues a card play command for the next Step; silently ignored after MatchPhase.Ended.</summary>
        public void Enqueue(in PlayCardCommand command)
        {
            if (Phase == MatchPhase.Ended || command.PlayerSlot >= SimConstants.PlayerCount)
            {
                return;
            }

            byte slot = command.PlayerSlot;
            int count = _pendingCounts[slot];
            if (count >= SimConstants.CommandQueueCapacity)
            {
                return;
            }

            _pendingCommands[slot][count] = command;
            _pendingCounts[slot] = count + 1;
        }

        /// <summary>Advances the simulation by one fixed tick and forwards events to the sink.</summary>
        public void Step(IEventSink events = null)
        {
            IEventSink sink = events ?? NullEventSink.Instance;

            if (Phase == MatchPhase.Ended)
            {
                ClearPendingCommands(SimConstants.OwnerA);
                ClearPendingCommands(SimConstants.OwnerB);
                return;
            }

            if (Phase == MatchPhase.Paused ||
                Phase == MatchPhase.Lobby ||
                Phase == MatchPhase.Scanning ||
                Phase == MatchPhase.Syncing)
            {
                _systems[0].Execute(this, sink);
                return;
            }

            if (Phase == MatchPhase.Countdown)
            {
                _systems[0].Execute(this, sink);
                _systems[_systems.Length - 1].Execute(this, sink);
                Tick++;
                return;
            }

            for (int i = 0; i < _systems.Length; i++)
            {
                _systems[i].Execute(this, sink);
            }

            Tick++;
        }

        /// <summary>Transitions an active match into Paused while preserving pre-pause phase and simulation state.</summary>
        public void SetPaused(PauseReason reason, IEventSink events = null)
        {
            if (Phase == MatchPhase.Ended || Phase == MatchPhase.Paused)
            {
                return;
            }

            _phaseBeforePause = Phase;
            Phase = MatchPhase.Paused;
            PauseReason = reason;
            (events ?? NullEventSink.Instance).OnEvent(new MatchEvent(
                MatchEventType.PhaseChanged,
                Tick,
                SimConstants.NoPlayer,
                0,
                0,
                (byte)MatchPhase.Paused,
                SimConstants.NoTarget,
                SimConstants.NoTarget,
                0f,
                (float)reason));
        }

        /// <summary>Restores the phase that was active before pausing.</summary>
        public void ResumeFromPause(IEventSink events = null)
        {
            if (Phase != MatchPhase.Paused)
            {
                return;
            }

            Phase = _phaseBeforePause;
            PauseReason = PauseReason.None;
            (events ?? NullEventSink.Instance).OnEvent(new MatchEvent(
                MatchEventType.PhaseChanged,
                Tick,
                SimConstants.NoPlayer,
                0,
                0,
                (byte)Phase,
                SimConstants.NoTarget,
                SimConstants.NoTarget,
                0f,
                0f));
        }

        /// <summary>Immediately ends the match via forfeit or disconnect.</summary>
        public void Forfeit(byte loserSlot, MatchEndReason reason, IEventSink events = null)
        {
            if (Phase == MatchPhase.Ended)
            {
                return;
            }

            byte winner = loserSlot == SimConstants.OwnerA ? SimConstants.OwnerB : SimConstants.OwnerA;
            EndMatch(winner, reason, events ?? NullEventSink.Instance);
        }

        /// <summary>Sets pre-match setup phase explicitly (Lobby, Scanning, Syncing, Countdown).</summary>
        public void SetPhaseForTest(MatchPhase phase)
        {
            Phase = phase;
            if (phase == MatchPhase.SuddenDeath)
            {
                SurgeActive = true;
            }
        }

        internal int GetPendingCommandCount(byte playerSlot)
        {
            return _pendingCounts[playerSlot];
        }

        internal PlayCardCommand GetPendingCommand(byte playerSlot, int index)
        {
            return _pendingCommands[playerSlot][index];
        }

        internal void ClearPendingCommands(byte playerSlot)
        {
            _pendingCounts[playerSlot] = 0;
        }

        internal void StepCountdown(float dt, IEventSink events)
        {
            CountdownRemaining -= dt;
            if (CountdownRemaining <= 1e-5f)
            {
                CountdownRemaining = 0f;
                Phase = MatchPhase.Regulation;
                _combatTicks = 0;
                ElapsedMatchSeconds = 0f;
                events.OnEvent(new MatchEvent(
                    MatchEventType.PhaseChanged,
                    Tick,
                    SimConstants.NoPlayer,
                    0,
                    0,
                    (byte)MatchPhase.Regulation,
                    SimConstants.NoTarget,
                    SimConstants.NoTarget,
                    0f,
                    0f));
            }
        }

        internal void AdvanceRegulationClock(float dt, IEventSink events)
        {
            _combatTicks++;
            ElapsedMatchSeconds = _combatTicks * dt;

            if (!SurgeActive && ElapsedMatchSeconds >= Rules.SurgeStartSeconds - 1e-5f)
            {
                SurgeActive = true;
                events.OnEvent(new MatchEvent(
                    MatchEventType.SurgeStarted,
                    Tick,
                    SimConstants.NoPlayer,
                    0,
                    0,
                    0,
                    SimConstants.NoTarget,
                    SimConstants.NoTarget,
                    0f,
                    ElapsedMatchSeconds));
            }

            if (ElapsedMatchSeconds >= Rules.RegulationSeconds - 1e-5f)
            {
                GetTowerStandingsScore(SimConstants.OwnerA, out int towersA, out float hpA);
                GetTowerStandingsScore(SimConstants.OwnerB, out int towersB, out float hpB);

                if (towersA == towersB && MathF.Abs(hpA - hpB) <= 1e-4f)
                {
                    Phase = MatchPhase.SuddenDeath;
                    SurgeActive = true;
                    _suddenDeathTicks = 0;
                    SuddenDeathElapsedSeconds = 0f;
                    events.OnEvent(new MatchEvent(
                        MatchEventType.PhaseChanged,
                        Tick,
                        SimConstants.NoPlayer,
                        0,
                        0,
                        (byte)MatchPhase.SuddenDeath,
                        SimConstants.NoTarget,
                        SimConstants.NoTarget,
                        0f,
                        0f));
                }
                else
                {
                    byte winner = towersA != towersB
                        ? (towersA > towersB ? SimConstants.OwnerA : SimConstants.OwnerB)
                        : (hpA > hpB ? SimConstants.OwnerA : SimConstants.OwnerB);
                    EndMatch(winner, MatchEndReason.TimeExpired, events);
                }
            }
        }

        internal void AdvanceSuddenDeathClock(float dt, IEventSink events)
        {
            _suddenDeathTicks++;
            SuddenDeathElapsedSeconds = _suddenDeathTicks * dt;
            ElapsedMatchSeconds = Rules.RegulationSeconds + SuddenDeathElapsedSeconds;

            if (SuddenDeathElapsedSeconds >= Rules.SuddenDeathSeconds - 1e-5f)
            {
                EndMatch(SimConstants.NoPlayer, MatchEndReason.SuddenDeathTimeoutDraw, events);
            }
        }

        internal void EndMatch(byte winnerSlot, MatchEndReason reason, IEventSink events)
        {
            Phase = MatchPhase.Ended;
            WinnerSlot = winnerSlot;
            EndReason = reason;
            ClearPendingCommands(SimConstants.OwnerA);
            ClearPendingCommands(SimConstants.OwnerB);

            events.OnEvent(new MatchEvent(
                MatchEventType.PhaseChanged,
                Tick,
                winnerSlot,
                0,
                0,
                (byte)MatchPhase.Ended,
                SimConstants.NoTarget,
                SimConstants.NoTarget,
                0f,
                (float)reason));

            events.OnEvent(new MatchEvent(
                MatchEventType.MatchEnded,
                Tick,
                winnerSlot,
                0,
                0,
                (byte)reason,
                SimConstants.NoTarget,
                SimConstants.NoTarget,
                0f,
                0f));
        }
    }
}

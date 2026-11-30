using System;
using Lanefront.Sim.Systems;

namespace Lanefront.Sim
{
    /// <summary>Pure deterministic fixed-step simulation world driving all 9 gameplay systems at 20 Hz.</summary>
    public sealed class SimWorld
    {
        public readonly MatchRules Rules;
        public readonly UnitStore Units;
        public readonly BaseData[] Bases;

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
        public void StartMatch(uint seedA, uint seedB, bool skipCountdown = false)
        {
            Units.Reset();
            _players[SimConstants.OwnerA].Reset(in Rules, seedA);
            _players[SimConstants.OwnerB].Reset(in Rules, seedB);
            ClearPendingCommands(SimConstants.OwnerA);
            ClearPendingCommands(SimConstants.OwnerB);

            Bases[SimConstants.OwnerA] = new BaseData
            {
                Owner = SimConstants.OwnerA,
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
                PosS = Rules.LaneLength,
                Hp = Rules.BaseHp,
                MaxHp = Rules.BaseHp,
                TurretCooldown = 0f,
                TargetId = SimConstants.NoTarget,
                DamageDelta = 0f
            };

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
                float hpA = Bases[SimConstants.OwnerA].Hp;
                float hpB = Bases[SimConstants.OwnerB].Hp;

                if (MathF.Abs(hpA - hpB) <= 1e-4f)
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
                    byte winner = hpA > hpB ? SimConstants.OwnerA : SimConstants.OwnerB;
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

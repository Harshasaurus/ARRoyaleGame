using System;
using System.Collections.Generic;
using Lanefront.Sim;

namespace Lanefront.Net
{
    /// <summary>Fixed-step 20 Hz simulation driver emitting reliable events and 10 Hz snapshots.</summary>
    public sealed class SimRunner
    {
        const int MaxCatchUpTicksPerFrame = 5;
        const int SnapshotTickInterval = 2; // 20 Hz / 2 = 10 Hz
        const int PlayerStateRefreshIntervalTicks = 20;

        public readonly SimWorld World;

        readonly BufferedEventSink _eventBuffer = new BufferedEventSink(64);
        readonly SnapshotFrame _snapshotScratch = new SnapshotFrame();
        readonly List<PlayCardCommand> _sourceCommandsScratch = new List<PlayCardCommand>(8);

        ICommandSource _opponentSource;
        float _accumulator;
        int _ticksSinceSnapshot;
        int _ticksSincePlayerState;
        byte _observedPlayerSlot;
        float _lastReportedEnergy;
        byte _lastH0, _lastH1, _lastH2, _lastH3, _lastNext;
        bool _hasReportedPlayerState;
        float _lastOppReportedEnergy;
        byte _lastOppH0, _lastOppH1, _lastOppH2, _lastOppH3, _lastOppNext;
        bool _hasReportedOppState;

        public event Action<MatchEvent> EventEmitted;
        public event Action<SnapshotFrame> SnapshotEmitted;
        public event Action<PlayerSnapshotState> PlayerStateEmitted;
        public event Action<PlayerSnapshotState> OpponentPlayerStateEmitted;
        public event Action<PlayCardCommand, int> CommandRecorded;

        /// <summary>Constructs a SimRunner bound to baked MatchRules and an observed local player slot.</summary>
        public SimRunner(in MatchRules rules, byte observedPlayerSlot = SimConstants.OwnerA)
        {
            World = new SimWorld(in rules);
            _observedPlayerSlot = observedPlayerSlot;
        }

        /// <summary>Starts or restarts a deterministic match with optional AI/command source and packed 8-card deck masks.</summary>
        public void StartMatch(uint seedA, uint seedB, bool skipCountdown, ICommandSource opponentSource = null, uint deckMaskA = 0u, uint deckMaskB = 0u)
        {
            _opponentSource = opponentSource;
            _accumulator = 0f;
            _ticksSinceSnapshot = 0;
            _ticksSincePlayerState = 0;
            _hasReportedPlayerState = false;
            _hasReportedOppState = false;

            World.StartMatch(seedA, seedB, skipCountdown, deckMaskA, deckMaskB);
            BroadcastCurrentState();
        }

        /// <summary>Broadcasts the current world snapshot and player hand state to all subscribers.</summary>
        public void BroadcastCurrentState()
        {
            EmitSnapshotNow();
            EmitPlayerStateIfNeeded(force: true);
        }

        /// <summary>Enqueues an external player command for execution on the next fixed tick.</summary>
        public void EnqueueCommand(in PlayCardCommand cmd)
        {
            CommandRecorded?.Invoke(cmd, World.Tick);
            World.Enqueue(in cmd);
        }

        /// <summary>Pauses or resumes the active match and broadcasts state immediately.</summary>
        public void SetPaused(bool pause, PauseReason reason = PauseReason.TrackingLost)
        {
            _eventBuffer.Clear();
            if (pause)
            {
                World.SetPaused(reason, _eventBuffer);
            }
            else
            {
                World.ResumeFromPause(_eventBuffer);
            }

            FlushBufferedEvents();
            EmitSnapshotNow();
        }

        /// <summary>Forfeits the specified player slot and emits MatchEnded immediately.</summary>
        public void Forfeit(byte loserSlot, MatchEndReason reason = MatchEndReason.Quit)
        {
            _eventBuffer.Clear();
            World.Forfeit(loserSlot, reason, _eventBuffer);
            FlushBufferedEvents();
            EmitSnapshotNow();
        }

        /// <summary>Accumulates frame delta time and executes up to 5 fixed 50 ms ticks per frame.</summary>
        public void Tick(float deltaTime)
        {
            if (World.Phase == MatchPhase.Ended)
            {
                return;
            }

            if (World.Phase == MatchPhase.Paused)
            {
                // Drain rejected commands during pause without advancing simulation clock.
                _eventBuffer.Clear();
                World.Step(_eventBuffer);
                if (_eventBuffer.Events.Count > 0)
                {
                    FlushBufferedEvents();
                }

                return;
            }

            float fixedDt = World.Rules.FixedDt;
            if (fixedDt <= 0f)
            {
                return;
            }

            // Clamp large frame stalls (e.g. debugger/scene load) to avoid spiral of catch-up ticks.
            float clampedDelta = deltaTime > 0.25f ? 0.25f : (deltaTime < 0f ? 0f : deltaTime);
            _accumulator += clampedDelta;

            int stepsExecuted = 0;
            while (_accumulator + 1e-6f >= fixedDt && stepsExecuted < MaxCatchUpTicksPerFrame && World.Phase != MatchPhase.Ended)
            {
                _accumulator -= fixedDt;
                ExecuteSingleTick();
                stepsExecuted++;
            }
        }

        void ExecuteSingleTick()
        {
            if (_opponentSource != null)
            {
                _sourceCommandsScratch.Clear();
                _opponentSource.CollectCommands(World, World.Tick, _sourceCommandsScratch);
                for (int i = 0; i < _sourceCommandsScratch.Count; i++)
                {
                    PlayCardCommand aiCmd = _sourceCommandsScratch[i];
                    CommandRecorded?.Invoke(aiCmd, World.Tick);
                    World.Enqueue(in aiCmd);
                }
            }

            MatchPhase phaseBefore = World.Phase;
            bool surgeBefore = World.SurgeActive;

            _eventBuffer.Clear();
            World.Step(_eventBuffer);

            bool playerStateDirty = false;
            for (int i = 0; i < _eventBuffer.Events.Count; i++)
            {
                MatchEventType t = _eventBuffer.Events[i].Type;
                if (t == MatchEventType.CardPlayed || t == MatchEventType.CommandRejected)
                {
                    playerStateDirty = true;
                }
            }

            FlushBufferedEvents();

            _ticksSinceSnapshot++;
            bool phaseOrSurgeChanged = World.Phase != phaseBefore || World.SurgeActive != surgeBefore;
            if (_ticksSinceSnapshot >= SnapshotTickInterval || phaseOrSurgeChanged || World.Phase == MatchPhase.Ended)
            {
                _ticksSinceSnapshot = 0;
                EmitSnapshotNow();
            }

            _ticksSincePlayerState++;
            EmitPlayerStateIfNeeded(force: playerStateDirty || phaseOrSurgeChanged || _ticksSincePlayerState >= PlayerStateRefreshIntervalTicks);
        }

        void FlushBufferedEvents()
        {
            for (int i = 0; i < _eventBuffer.Events.Count; i++)
            {
                EventEmitted?.Invoke(_eventBuffer.Events[i]);
            }
        }

        void EmitSnapshotNow()
        {
            _snapshotScratch.CaptureFrom(World);
            SnapshotEmitted?.Invoke(_snapshotScratch);
        }

        void EmitPlayerStateIfNeeded(bool force)
        {
            PlayerData player = World.GetPlayer(_observedPlayerSlot);
            bool handChanged = !_hasReportedPlayerState ||
                               player.Hand[0] != _lastH0 ||
                               player.Hand[1] != _lastH1 ||
                               player.Hand[2] != _lastH2 ||
                               player.Hand[3] != _lastH3 ||
                               player.NextCardId != _lastNext;
            bool energyFloorChanged = !_hasReportedPlayerState || (int)player.Energy != (int)_lastReportedEnergy;

            if (!force && !handChanged && !energyFloorChanged)
            {
                return;
            }

            _ticksSincePlayerState = 0;
            _hasReportedPlayerState = true;
            _lastReportedEnergy = player.Energy;
            _lastH0 = player.Hand[0];
            _lastH1 = player.Hand[1];
            _lastH2 = player.Hand[2];
            _lastH3 = player.Hand[3];
            _lastNext = player.NextCardId;

            PlayerStateEmitted?.Invoke(PlayerSnapshotState.Capture(player, World.Rules.EnergyMax));

            if (OpponentPlayerStateEmitted != null)
            {
                byte oppSlot = _observedPlayerSlot == SimConstants.OwnerA ? SimConstants.OwnerB : SimConstants.OwnerA;
                PlayerData opp = World.GetPlayer(oppSlot);
                bool oppHandChanged = !_hasReportedOppState ||
                                      opp.Hand[0] != _lastOppH0 ||
                                      opp.Hand[1] != _lastOppH1 ||
                                      opp.Hand[2] != _lastOppH2 ||
                                      opp.Hand[3] != _lastOppH3 ||
                                      opp.NextCardId != _lastOppNext;
                bool oppEnergyFloorChanged = !_hasReportedOppState || (int)opp.Energy != (int)_lastOppReportedEnergy;
                if (force || oppHandChanged || oppEnergyFloorChanged)
                {
                    _hasReportedOppState = true;
                    _lastOppReportedEnergy = opp.Energy;
                    _lastOppH0 = opp.Hand[0];
                    _lastOppH1 = opp.Hand[1];
                    _lastOppH2 = opp.Hand[2];
                    _lastOppH3 = opp.Hand[3];
                    _lastOppNext = opp.NextCardId;
                    OpponentPlayerStateEmitted.Invoke(PlayerSnapshotState.Capture(opp, World.Rules.EnergyMax));
                }
            }
        }
    }
}

using System;
using Lanefront.Sim;

namespace Lanefront.Net
{
    /// <summary>Allocation-free client-side snapshot buffer, 150 ms interpolator, and capped 250 ms extrapolator.</summary>
    public sealed class ClientReplica
    {
        const int BufferCapacity = 8;
        const float InterpolationDelaySeconds = 0.15f;
        const float MaxExtrapolationSeconds = 0.25f;

        readonly SnapshotFrame[] _ring = new SnapshotFrame[BufferCapacity];
        readonly float[] _snapTime = new float[BufferCapacity];
        readonly InterpolatedUnitState[] _interpolatedUnits = new InterpolatedUnitState[SimConstants.MaxUnits];

        // Track reliable spawn/death between 10 Hz snapshots so views spawn/despawn without 100 ms pop-in.
        readonly InterpolatedUnitState[] _pendingSpawns = new InterpolatedUnitState[SimConstants.MaxUnits];
        int _pendingSpawnCount;
        readonly ushort[] _deadFilter = new ushort[SimConstants.MaxUnits];
        int _deadFilterCount;

        int _ringCount;
        int _writeIdx;
        float _localPlaybackTime;
        bool _hasClockAnchor;
        readonly float _fixedDt = 0.05f;
        readonly MatchRules _rules;

        public readonly float LaneLength;
        public MatchPhase Phase { get; private set; } = MatchPhase.Lobby;
        public PauseReason PauseReason { get; private set; }
        public MatchEndReason EndReason { get; private set; }
        public byte WinnerSlot { get; private set; } = SimConstants.NoPlayer;
        public bool SurgeActive { get; private set; }
        public int LatestTick { get; private set; }
        public float ElapsedSeconds { get; private set; }
        public float SuddenDeathElapsedSeconds { get; private set; }
        public float CountdownRemaining { get; private set; }
        public float BaseHpA { get; private set; }
        public float BaseMaxHpA { get; private set; }
        public float BaseHpB { get; private set; }
        public float BaseMaxHpB { get; private set; }
        public float SideTowerMaxHp { get; private set; }
        public float LeftTowerHpA { get; private set; }
        public float RightTowerHpA { get; private set; }
        public float LeftTowerHpB { get; private set; }
        public float RightTowerHpB { get; private set; }
        public bool KingAwakeA { get; private set; }
        public bool KingAwakeB { get; private set; }

        public int CrownsA => BaseHpB <= 0f ? 3 : ((LeftTowerHpB <= 0f ? 1 : 0) + (RightTowerHpB <= 0f ? 1 : 0));
        public int CrownsB => BaseHpA <= 0f ? 3 : ((LeftTowerHpA <= 0f ? 1 : 0) + (RightTowerHpA <= 0f ? 1 : 0));

        public PlayerSnapshotState LatestPlayerState { get; private set; }
        public bool HasPlayerState { get; private set; }
        public int UnitCount { get; private set; }

        /// <summary>Creates a ClientReplica preallocated for zero-GC runtime updates.</summary>
        public ClientReplica(in MatchRules rules)
        {
            _rules = rules;
            LaneLength = rules.LaneLength;
            _fixedDt = rules.FixedDt > 0f ? rules.FixedDt : 0.05f;
            BaseMaxHpA = rules.BaseHp;
            BaseHpA = rules.BaseHp;
            BaseMaxHpB = rules.BaseHp;
            BaseHpB = rules.BaseHp;
            float sideHp = rules.BaseHp * SimConstants.SideTowerHpRatio;
            SideTowerMaxHp = sideHp;
            LeftTowerHpA = sideHp;
            RightTowerHpA = sideHp;
            LeftTowerHpB = sideHp;
            RightTowerHpB = sideHp;

            for (int i = 0; i < BufferCapacity; i++)
            {
                _ring[i] = new SnapshotFrame();
            }
        }

        /// <summary>Clears all buffered snapshots and reliable pending unit tables on match restart.</summary>
        public void Reset()
        {
            _ringCount = 0;
            _writeIdx = 0;
            _localPlaybackTime = 0f;
            _hasClockAnchor = false;
            _pendingSpawnCount = 0;
            _deadFilterCount = 0;
            UnitCount = 0;
            HasPlayerState = false;
            Phase = MatchPhase.Lobby;
            PauseReason = PauseReason.None;
            EndReason = MatchEndReason.None;
            WinnerSlot = SimConstants.NoPlayer;
            SurgeActive = false;
            BaseHpA = BaseMaxHpA;
            BaseHpB = BaseMaxHpB;
            LeftTowerHpA = SideTowerMaxHp;
            RightTowerHpA = SideTowerMaxHp;
            LeftTowerHpB = SideTowerMaxHp;
            RightTowerHpB = SideTowerMaxHp;
            KingAwakeA = false;
            KingAwakeB = false;
        }

        /// <summary>Subscribes directly to events from an IMatchLink instance.</summary>
        public void Attach(IMatchLink link)
        {
            link.SnapshotReceived += OnSnapshotReceived;
            link.PlayerStateReceived += OnPlayerStateReceived;
            link.EventReceived += OnMatchEvent;
        }

        /// <summary>Unsubscribes cleanly from an IMatchLink instance.</summary>
        public void Detach(IMatchLink link)
        {
            if (link == null)
            {
                return;
            }

            link.SnapshotReceived -= OnSnapshotReceived;
            link.PlayerStateReceived -= OnPlayerStateReceived;
            link.EventReceived -= OnMatchEvent;
        }

        /// <summary>Accesses one interpolated unit entry by active render index.</summary>
        public InterpolatedUnitState GetUnit(int index)
        {
            return _interpolatedUnits[index];
        }

        /// <summary>Ingests a host snapshot packet cleanly into the ring buffer.</summary>
        public void OnSnapshotReceived(SnapshotFrame frame)
        {
            float simTime = frame.Tick * _fixedDt;
            int prevLatestIdx = (_writeIdx - 1 + BufferCapacity) % BufferCapacity;
            if (_ringCount > 0 && simTime < _snapTime[prevLatestIdx] - _fixedDt)
            {
                // Rematch / time rewind resets buffer cleanly.
                _ringCount = 0;
                _pendingSpawnCount = 0;
                _deadFilterCount = 0;
                _hasClockAnchor = false;
            }

            _ring[_writeIdx].CopyFrom(frame);
            _snapTime[_writeIdx] = simTime;
            _writeIdx = (_writeIdx + 1) % BufferCapacity;
            if (_ringCount < BufferCapacity)
            {
                _ringCount++;
            }

            if (!_hasClockAnchor)
            {
                _localPlaybackTime = simTime;
                _hasClockAnchor = true;
            }
            else if (simTime - _localPlaybackTime > 0.35f)
            {
                _localPlaybackTime = simTime - InterpolationDelaySeconds;
            }

            LatestTick = frame.Tick;
            ElapsedSeconds = frame.ElapsedSeconds;
            SuddenDeathElapsedSeconds = frame.SuddenDeathElapsedSeconds;
            CountdownRemaining = frame.CountdownRemaining;
            Phase = frame.Phase;
            PauseReason = frame.PauseReason;
            EndReason = frame.EndReason;
            WinnerSlot = frame.WinnerSlot;
            SurgeActive = frame.SurgeActive;
            BaseHpA = frame.BaseHpA;
            BaseMaxHpA = frame.BaseMaxHpA;
            BaseHpB = frame.BaseHpB;
            BaseMaxHpB = frame.BaseMaxHpB;
            SideTowerMaxHp = frame.SideTowerMaxHp > 0f ? frame.SideTowerMaxHp : SideTowerMaxHp;
            LeftTowerHpA = frame.LeftTowerHpA;
            RightTowerHpA = frame.RightTowerHpA;
            LeftTowerHpB = frame.LeftTowerHpB;
            RightTowerHpB = frame.RightTowerHpB;
            KingAwakeA = frame.KingAwakeA;
            KingAwakeB = frame.KingAwakeB;

            // Prune reliable pending spawns already present in this authoritative snapshot.
            for (int p = _pendingSpawnCount - 1; p >= 0; p--)
            {
                ushort uid = _pendingSpawns[p].UnitId;
                if (FindInSnapshot(frame, uid) >= 0)
                {
                    _pendingSpawns[p] = _pendingSpawns[--_pendingSpawnCount];
                }
            }

            // Prune dead-filter entries ONLY once NO buffered snapshot in _ring still contains that unit ID
            // (prevents killed units from flickering back to life when renderTime interpolates across the previous snapshot).
            for (int d = _deadFilterCount - 1; d >= 0; d--)
            {
                ushort deadId = _deadFilter[d];
                bool inAnyBufferedSnapshot = false;
                for (int r = 0; r < _ringCount; r++)
                {
                    if (FindInSnapshot(_ring[r], deadId) >= 0)
                    {
                        inAnyBufferedSnapshot = true;
                        break;
                    }
                }

                if (!inAnyBufferedSnapshot)
                {
                    _deadFilter[d] = _deadFilter[--_deadFilterCount];
                }
            }
        }

        /// <summary>Updates owner-only hand and energy snapshot with local prediction snap.</summary>
        public void OnPlayerStateReceived(PlayerSnapshotState state)
        {
            LatestPlayerState = state;
            HasPlayerState = true;
        }

        /// <summary>Applies immediate reliable spawn, death, and phase metadata between snapshots.</summary>
        public void OnMatchEvent(MatchEvent ev)
        {
            if (ev.Type == MatchEventType.UnitSpawned)
            {
                if (!IsDeadFiltered(ev.UnitId) && _pendingSpawnCount < _pendingSpawns.Length)
                {
                    UnitLayer spawnLayer = _rules.TryGetUnit(ev.CardOrDefId, out UnitStats stats)
                        ? stats.Layer
                        : UnitLayer.Ground;
                    _pendingSpawns[_pendingSpawnCount++] = new InterpolatedUnitState
                    {
                        UnitId = ev.UnitId,
                        DefId = ev.CardOrDefId,
                        Owner = ev.PlayerSlot,
                        Lane = ev.Lane,
                        Layer = spawnLayer,
                        State = UnitState.Deploying,
                        InterpolatedS = ev.PosS,
                        AuthoritativeS = ev.PosS,
                        HpRatio = 1f
                    };
                }
            }
            else if (ev.Type == MatchEventType.UnitDied)
            {
                if (!IsDeadFiltered(ev.UnitId) && _deadFilterCount < _deadFilter.Length)
                {
                    _deadFilter[_deadFilterCount++] = ev.UnitId;
                }

                for (int p = _pendingSpawnCount - 1; p >= 0; p--)
                {
                    if (_pendingSpawns[p].UnitId == ev.UnitId)
                    {
                        _pendingSpawns[p] = _pendingSpawns[--_pendingSpawnCount];
                    }
                }
            }
            else if (ev.Type == MatchEventType.PhaseChanged)
            {
                Phase = (MatchPhase)ev.SubReason;
            }
            else if (ev.Type == MatchEventType.MatchEnded)
            {
                Phase = MatchPhase.Ended;
                WinnerSlot = ev.PlayerSlot;
                EndReason = (MatchEndReason)ev.SubReason;
            }
            else if (ev.Type == MatchEventType.SurgeStarted)
            {
                SurgeActive = true;
            }
        }

        /// <summary>Advances the client interpolation clock and builds the frame's unit array with zero GC allocs.</summary>
        public void AdvanceFrame(float deltaTime)
        {
            if (_ringCount == 0)
            {
                UnitCount = 0;
                return;
            }

            if (Phase == MatchPhase.Regulation || Phase == MatchPhase.SuddenDeath)
            {
                float dt = deltaTime > 0.1f ? 0.1f : (deltaTime < 0f ? 0f : deltaTime);
                _localPlaybackTime += dt;

                int latestIdx = (_writeIdx - 1 + BufferCapacity) % BufferCapacity;
                float latestSimTime = _snapTime[latestIdx];
                float targetMaxClock = latestSimTime + InterpolationDelaySeconds + MaxExtrapolationSeconds;
                if (_localPlaybackTime > targetMaxClock)
                {
                    _localPlaybackTime = targetMaxClock;
                }
            }

            float renderTime = _localPlaybackTime - InterpolationDelaySeconds;
            int latestSlot = (_writeIdx - 1 + BufferCapacity) % BufferCapacity;

            // Locate bracketing snapshots or extrapolate cleanly up to 250 ms.
            int idxA = -1;
            int idxB = -1;
            int oldestSlot = (_writeIdx - _ringCount + BufferCapacity) % BufferCapacity;

            for (int k = 0; k < _ringCount - 1; k++)
            {
                int i0 = (oldestSlot + k) % BufferCapacity;
                int i1 = (oldestSlot + k + 1) % BufferCapacity;
                if (renderTime >= _snapTime[i0] && renderTime <= _snapTime[i1])
                {
                    idxA = i0;
                    idxB = i1;
                    break;
                }
            }

            UnitCount = 0;
            SnapshotFrame latestSnap = _ring[latestSlot];

            if (idxA >= 0)
            {
                InterpolatePair(_ring[idxA], _snapTime[idxA], _ring[idxB], _snapTime[idxB], latestSnap, renderTime);
            }
            else if (renderTime <= _snapTime[oldestSlot] || _ringCount == 1)
            {
                CopySnapshotUninterpolated(_ring[oldestSlot], latestSnap);
            }
            else
            {
                int prevSlot = (_writeIdx - 2 + BufferCapacity) % BufferCapacity;
                float extrapDt = MathF.Min(MaxExtrapolationSeconds, MathF.Max(0f, renderTime - _snapTime[latestSlot]));
                ExtrapolateLatest(_ring[prevSlot], _snapTime[prevSlot], latestSnap, _snapTime[latestSlot], extrapDt);
            }

            // Append pending reliable spawns not yet inside snapshots so 0 ms visual spawn latency is achieved.
            for (int p = 0; p < _pendingSpawnCount && UnitCount < SimConstants.MaxUnits; p++)
            {
                if (!IsDeadFiltered(_pendingSpawns[p].UnitId))
                {
                    _interpolatedUnits[UnitCount++] = _pendingSpawns[p];
                }
            }
        }

        void InterpolatePair(SnapshotFrame snapA, float timeA, SnapshotFrame snapB, float timeB, SnapshotFrame latest, float renderTime)
        {
            float span = timeB - timeA;
            float t = span > 1e-5f ? Math.Clamp((renderTime - timeA) / span, 0f, 1f) : 1f;

            for (int i = 0; i < snapB.Count && UnitCount < SimConstants.MaxUnits; i++)
            {
                SnapshotUnit uB = snapB.Units[i];
                if (IsDeadFiltered(uB.UnitId))
                {
                    continue;
                }

                float sB = SimQuantization.DecodeS(uB.QuantizedS, LaneLength);
                int idxInA = FindInSnapshot(snapA, uB.UnitId);
                float interpS = idxInA >= 0
                    ? Lerp(SimQuantization.DecodeS(snapA.Units[idxInA].QuantizedS, LaneLength), sB, t)
                    : sB;

                int idxLatest = FindInSnapshot(latest, uB.UnitId);
                float authS = idxLatest >= 0
                    ? SimQuantization.DecodeS(latest.Units[idxLatest].QuantizedS, LaneLength)
                    : sB;

                _interpolatedUnits[UnitCount++] = new InterpolatedUnitState
                {
                    UnitId = uB.UnitId,
                    DefId = uB.DefId,
                    Owner = uB.Owner,
                    Lane = uB.Lane,
                    Layer = uB.Layer,
                    State = uB.State,
                    InterpolatedS = Math.Clamp(interpS, 0f, LaneLength),
                    AuthoritativeS = authS,
                    HpRatio = uB.HpRatio / 255f
                };
            }
        }

        void CopySnapshotUninterpolated(SnapshotFrame source, SnapshotFrame latest)
        {
            for (int i = 0; i < source.Count && UnitCount < SimConstants.MaxUnits; i++)
            {
                SnapshotUnit u = source.Units[i];
                if (IsDeadFiltered(u.UnitId))
                {
                    continue;
                }

                float s = SimQuantization.DecodeS(u.QuantizedS, LaneLength);
                int idxLatest = FindInSnapshot(latest, u.UnitId);
                float authS = idxLatest >= 0
                    ? SimQuantization.DecodeS(latest.Units[idxLatest].QuantizedS, LaneLength)
                    : s;

                _interpolatedUnits[UnitCount++] = new InterpolatedUnitState
                {
                    UnitId = u.UnitId,
                    DefId = u.DefId,
                    Owner = u.Owner,
                    Lane = u.Lane,
                    Layer = u.Layer,
                    State = u.State,
                    InterpolatedS = s,
                    AuthoritativeS = authS,
                    HpRatio = u.HpRatio / 255f
                };
            }
        }

        void ExtrapolateLatest(SnapshotFrame prev, float prevTime, SnapshotFrame latest, float latestTime, float extrapDt)
        {
            float span = latestTime - prevTime;
            for (int i = 0; i < latest.Count && UnitCount < SimConstants.MaxUnits; i++)
            {
                SnapshotUnit u = latest.Units[i];
                if (IsDeadFiltered(u.UnitId))
                {
                    continue;
                }

                float sLatest = SimQuantization.DecodeS(u.QuantizedS, LaneLength);
                float interpS = sLatest;
                if (extrapDt > 0f && span > 1e-5f && u.State == UnitState.Moving)
                {
                    int prevIdx = FindInSnapshot(prev, u.UnitId);
                    if (prevIdx >= 0)
                    {
                        float sPrev = SimQuantization.DecodeS(prev.Units[prevIdx].QuantizedS, LaneLength);
                        float velocity = (sLatest - sPrev) / span;
                        interpS = Math.Clamp(sLatest + velocity * extrapDt, 0f, LaneLength);
                    }
                }

                _interpolatedUnits[UnitCount++] = new InterpolatedUnitState
                {
                    UnitId = u.UnitId,
                    DefId = u.DefId,
                    Owner = u.Owner,
                    Lane = u.Lane,
                    Layer = u.Layer,
                    State = u.State,
                    InterpolatedS = interpS,
                    AuthoritativeS = sLatest,
                    HpRatio = u.HpRatio / 255f
                };
            }
        }

        bool IsDeadFiltered(ushort unitId)
        {
            for (int i = 0; i < _deadFilterCount; i++)
            {
                if (_deadFilter[i] == unitId)
                {
                    return true;
                }
            }

            return false;
        }

        static int FindInSnapshot(SnapshotFrame frame, ushort unitId)
        {
            for (int i = 0; i < frame.Count; i++)
            {
                if (frame.Units[i].UnitId == unitId)
                {
                    return i;
                }
            }

            return -1;
        }

        static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }
    }
}

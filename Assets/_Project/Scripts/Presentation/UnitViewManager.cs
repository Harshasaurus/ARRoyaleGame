using System.Collections.Generic;
using Lanefront.Core;
using Lanefront.Data;
using Lanefront.Sim;
using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Manages pre-pooled per-archetype 3D UnitViews, ProjectileVisuals, EffectBursts, and 6 Tower BaseViews.</summary>
    public sealed class UnitViewManager
    {
        const int ArchetypeCount = 9;

        readonly BattlefieldMapper _mapper;
        readonly ObjectPool<UnitView>[] _unitPools = new ObjectPool<UnitView>[ArchetypeCount];
        readonly ObjectPool<ProjectileVisual> _projectilePool;
        readonly MatchEffectPool _effectPool;
        readonly Dictionary<ushort, UnitView> _activeById = new Dictionary<ushort, UnitView>(SimConstants.MaxUnits);
        readonly List<ushort> _activeIds = new List<ushort>(SimConstants.MaxUnits);
        readonly List<UnitView> _dyingViews = new List<UnitView>(16);
        readonly List<ProjectileVisual> _activeProjectiles = new List<ProjectileVisual>(32);

        readonly UnitDefinition[] _unitLookup = new UnitDefinition[16];
        readonly float[] _speedLookup = new float[16];
        readonly float[] _rangeLookup = new float[16];
        readonly float[] _splashLookup = new float[16];
        readonly bool[] _seenIds = new bool[65536];

        readonly BaseView[] _kingTowers = new BaseView[2];
        readonly BaseView[,] _sideTowers = new BaseView[2, 2];
        readonly InterpolatedUnitState[] _frameStates = new InterpolatedUnitState[SimConstants.MaxUnits];
        readonly float[] _framePathX = new float[SimConstants.MaxUnits];
        readonly float[] _frameLateralSim = new float[SimConstants.MaxUnits];
        readonly float[] _frameLongSim = new float[SimConstants.MaxUnits];
        readonly int[] _priorityOrder = new int[SimConstants.MaxUnits];
        readonly Dictionary<ushort, float> _stickyLateralByUnitId = new Dictionary<ushort, float>(SimConstants.MaxUnits);
        readonly Dictionary<ushort, float> _stickyLongByUnitId = new Dictionary<ushort, float>(SimConstants.MaxUnits);
        readonly float _baseRadius;
        MatchAudioController _audio;
        OrbitCameraController _orbitCamera;

        public int ActiveViewCount => _activeIds.Count;
        public int ActiveEffectCount => _effectPool.ActiveCount;
        public int TotalEffectsSpawned => _effectPool.TotalSpawnedCount;

        /// <summary>Returns an active pooled UnitView by simulation unit ID, or null if absent.</summary>
        public UnitView TryGetActiveView(ushort unitId)
        {
            return _activeById.TryGetValue(unitId, out UnitView view) ? view : null;
        }

        /// <summary>Pre-allocates 8 sculpted miniature pools, projectiles, VFX bursts, and lookup tables with 0 B gameplay GC.</summary>
        public UnitViewManager(
            Transform poolRoot,
            BattlefieldMapper mapper,
            MatchConfig config,
            in MatchRules rules,
            BaseView baseA,
            BaseView baseB)
        {
            _mapper = mapper;
            _baseRadius = rules.BaseRadius > 0f ? rules.BaseRadius : 1.0f;
            _kingTowers[0] = baseA;
            _kingTowers[1] = baseB;

            for (int i = 0; i < rules.Units.Length; i++)
            {
                UnitStats u = rules.Units[i];
                if (u.Id < 16)
                {
                    _speedLookup[u.Id] = u.Speed;
                    _rangeLookup[u.Id] = u.Range;
                    _splashLookup[u.Id] = u.SplashRadius;
                }
            }

            if (config != null && config.Cards != null)
            {
                for (int i = 0; i < config.Cards.Length; i++)
                {
                    CardDefinition card = config.Cards[i];
                    if (card != null && card.Unit != null && card.Unit.Id < _unitLookup.Length)
                    {
                        _unitLookup[card.Unit.Id] = card.Unit;
                    }
                }
            }

            for (int d = 0; d < ArchetypeCount; d++)
            {
                byte capturedDef = (byte)d;
                var pool = new ObjectPool<UnitView>(
                    () => UnitView.CreatePoolTemplate(poolRoot, capturedDef),
                    initialCapacity: 10,
                    onReturn: v => v.gameObject.SetActive(false));
                pool.Prewarm(10);
                _unitPools[d] = pool;
            }

            _projectilePool = new ObjectPool<ProjectileVisual>(
                () => ProjectileVisual.CreatePoolTemplate(poolRoot),
                initialCapacity: 32,
                onReturn: p => p.gameObject.SetActive(false));
            _projectilePool.Prewarm(32);

            _effectPool = new MatchEffectPool(poolRoot, initialCapacity: 48);
        }

        /// <summary>Registers the 1500 HP left/right lane guard towers cleanly alongside the middle 3000 HP King towers.</summary>
        public void BindSideTowers(BaseView leftA, BaseView rightA, BaseView leftB, BaseView rightB)
        {
            _sideTowers[0, 0] = leftA;
            _sideTowers[0, 1] = rightA;
            _sideTowers[1, 0] = leftB;
            _sideTowers[1, 1] = rightB;
        }

        /// <summary>Binds optional match audio and camera-shake drivers cleanly for M5 polish.</summary>
        public void BindGameFeelDrivers(MatchAudioController audio, OrbitCameraController orbitCamera)
        {
            _audio = audio;
            _orbitCamera = orbitCamera;
        }

        /// <summary>Returns all active and dying views cleanly to pools on rematch/reset.</summary>
        public void ResetAll()
        {
            for (int i = 0; i < _activeIds.Count; i++)
            {
                if (_activeById.TryGetValue(_activeIds[i], out UnitView view))
                {
                    ReturnUnitToPool(view);
                }
            }

            _activeById.Clear();
            _activeIds.Clear();

            for (int i = 0; i < _dyingViews.Count; i++)
            {
                ReturnUnitToPool(_dyingViews[i]);
            }

            _dyingViews.Clear();

            for (int i = 0; i < _activeProjectiles.Count; i++)
            {
                _projectilePool.Return(_activeProjectiles[i]);
            }

            _activeProjectiles.Clear();
            _stickyLateralByUnitId.Clear();
            _stickyLongByUnitId.Clear();
            _effectPool.ResetAll();
        }

        /// <summary>Drives attack animations, projectiles, pooled VFX bursts, and SFX directly from Sim events.</summary>
        public void HandleSimEvent(in MatchEvent ev)
        {
            Color teamColor = ev.PlayerSlot == SimConstants.OwnerA ? MiniVisualMaterials.TeamAColor : MiniVisualMaterials.TeamBColor;

            if (ev.Type == MatchEventType.UnitSpawned)
            {
                float groundH = _mapper.SampleGroundHeightForLane(ev.Lane, ev.PosS);
                Vector3 spawnPos = _mapper.SimToWorld(ev.Lane, ev.PosS, groundH + 0.04f);
                _effectPool.Spawn(EffectBurstKind.SpawnRing, spawnPos, teamColor, _mapper.RenderScale, 0.85f);
                _audio?.PlaySfx(MatchSfxType.SpawnPop);
            }
            else if (ev.Type == MatchEventType.UnitDied)
            {
                _stickyLateralByUnitId.Remove(ev.UnitId);
                _stickyLongByUnitId.Remove(ev.UnitId);
                if (_activeById.TryGetValue(ev.UnitId, out UnitView dying))
                {
                    _effectPool.Spawn(EffectBurstKind.DeathPoof, dying.transform.position, teamColor, _mapper.RenderScale, 0.9f);
                    _activeById.Remove(ev.UnitId);
                    RemoveActiveId(ev.UnitId);
                    dying.BeginDeath();
                    _dyingViews.Add(dying);
                }
                _audio?.PlaySfx(MatchSfxType.UnitDeath);
            }
            else if (ev.Type == MatchEventType.Damaged)
            {
                if (ev.UnitId == SimConstants.BaseTargetSentinel)
                {
                    BaseView bv = ResolveTowerView(ev.PlayerSlot, ev.Lane);
                    bv?.TriggerHitFlash();
                    Vector3 pos = bv != null ? bv.transform.position + Vector3.up * (0.5f * _mapper.RenderScale) : _mapper.SimToWorld(ev.Lane, ev.PosS, 0.4f);
                    _effectPool.Spawn(EffectBurstKind.BaseImpact, pos, new Color(1f, 0.45f, 0.25f, 0.9f), _mapper.RenderScale, 1.15f);
                    _audio?.PlaySfx(MatchSfxType.BaseImpact);
                    _orbitCamera?.TriggerShake(0.016f, 0.20f);
                }
                else if (_activeById.TryGetValue(ev.UnitId, out UnitView hitUnit))
                {
                    hitUnit.TriggerHitFlash();
                    Vector3 pos = hitUnit.transform.position + Vector3.up * (0.35f * _mapper.RenderScale);
                    _effectPool.Spawn(EffectBurstKind.HitSpark, pos, new Color(1f, 0.92f, 0.55f, 0.95f), _mapper.RenderScale, 0.65f);
                }
            }
            else if (ev.Type == MatchEventType.UnitAttacked)
            {
                SpawnAttackVisual(in ev);
            }
            else if (ev.Type == MatchEventType.UnitHealed)
            {
                if (_activeById.TryGetValue(ev.UnitId, out UnitView mender))
                {
                    mender.TriggerAttackLunge();
                    if (_activeById.TryGetValue(ev.TargetId, out UnitView ally))
                    {
                        ProjectileVisual beam = _projectilePool.Rent();
                        float offsetH = 0.42f * _mapper.RenderScale * UnitView.MiniatureScaleMultiplier;
                        beam.Launch(
                            mender.transform.position + Vector3.up * offsetH,
                            ally.transform.position + Vector3.up * offsetH,
                            new Color(0.28f, 0.96f, 0.56f),
                            _mapper.RenderScale,
                            duration: 0.22f,
                            arcHeight: 0.45f,
                            ProjectileKind.Heal);
                        _activeProjectiles.Add(beam);
                        _audio?.PlaySfx(MatchSfxType.HealChime);
                    }
                }
            }
            else if (ev.Type == MatchEventType.SpellCast)
            {
                Vector3 pos = _mapper.SimToWorld(ev.Lane, ev.PosS, 0.08f);
                if (ev.CardOrDefId == 8)
                {
                    ProjectileVisual meteor = _projectilePool.Rent();
                    Vector3 skyStart = pos + new Vector3(0f, 3.8f * _mapper.RenderScale, -1.6f * _mapper.RenderScale);
                    meteor.Launch(
                        skyStart,
                        pos,
                        new Color(1.0f, 0.42f, 0.08f),
                        _mapper.RenderScale,
                        duration: 0.24f,
                        arcHeight: 0.35f,
                        kind: ProjectileKind.Splash,
                        impactRadiusSim: 2.6f);
                    _activeProjectiles.Add(meteor);
                    _audio?.PlaySfx(MatchSfxType.MortarLaunch);
                }
                else if (ev.CardOrDefId == 9)
                {
                    _effectPool.Spawn(EffectBurstKind.HealBloom, pos, new Color(0.32f, 0.88f, 1.0f, 0.96f), _mapper.RenderScale, 2.8f);
                    _audio?.PlaySfx(MatchSfxType.HealChime);
                }
                else
                {
                    _effectPool.Spawn(EffectBurstKind.SpawnRing, pos, new Color(0.86f, 0.28f, 1.0f, 0.96f), _mapper.RenderScale, 3.0f);
                    _audio?.PlaySfx(MatchSfxType.SurgeHorn);
                }
            }
            else if (ev.Type == MatchEventType.KingWokeUp)
            {
                BaseView king = ResolveTowerView(ev.PlayerSlot, SimConstants.KingLaneSentinel);
                if (king != null)
                {
                    king.SetKingAwake(true);
                    _effectPool.Spawn(EffectBurstKind.SpawnRing, king.transform.position + Vector3.up * (0.4f * _mapper.RenderScale), new Color(1f, 0.84f, 0.22f, 0.95f), _mapper.RenderScale, 1.6f);
                }
                _audio?.PlaySfx(MatchSfxType.SurgeHorn);
            }
            else if (ev.Type == MatchEventType.MatchEnded)
            {
                if (ev.PlayerSlot == SimConstants.OwnerA || ev.PlayerSlot == SimConstants.OwnerB)
                {
                    byte loser = ev.PlayerSlot == SimConstants.OwnerA ? SimConstants.OwnerB : SimConstants.OwnerA;
                    BaseView loserBase = ResolveTowerView(loser, SimConstants.KingLaneSentinel);
                    if (loserBase != null)
                    {
                        _effectPool.Spawn(EffectBurstKind.VictoryFirework, loserBase.transform.position + Vector3.up * (0.6f * _mapper.RenderScale), new Color(1f, 0.85f, 0.25f, 1f), _mapper.RenderScale, 1.5f);
                        _orbitCamera?.TriggerShake(0.032f, 0.35f);
                    }
                }
            }
        }

        /// <summary>Synchronizes pooled UnitViews to the interpolated unit list without heap allocations.</summary>
        public void SyncAndRender(
            int unitCount,
            System.Func<int, InterpolatedUnitState> unitGetter,
            float deltaTime,
            Transform cameraTransform,
            out ushort debugUnitId,
            out float debugAuthS,
            out float debugInterpS,
            out Vector3 debugWorldPos)
        {
            debugUnitId = 0;
            debugAuthS = 0f;
            debugInterpS = 0f;
            debugWorldPos = Vector3.zero;

            int bufferedCount = Mathf.Min(unitCount, _frameStates.Length);
            for (int i = 0; i < bufferedCount; i++)
            {
                _frameStates[i] = unitGetter(i);
                _framePathX[i] = ResolvePathLocalX(_frameStates[i].Owner, _frameStates[i].Lane, _frameStates[i].InterpolatedS);
            }

            ComputeLateralOffsets(bufferedCount, deltaTime);

            for (int i = 0; i < unitCount; i++)
            {
                InterpolatedUnitState state = i < bufferedCount ? _frameStates[i] : unitGetter(i);
                _seenIds[state.UnitId] = true;

                bool freshlyRented = false;
                if (!_activeById.TryGetValue(state.UnitId, out UnitView view))
                {
                    freshlyRented = true;
                    int poolIdx = state.DefId < ArchetypeCount ? state.DefId : 0;
                    view = _unitPools[poolIdx].Rent();
                    Color tint = state.DefId < _unitLookup.Length && _unitLookup[state.DefId] != null
                        ? _unitLookup[state.DefId].TintColor
                        : Color.white;
                    float spd = state.DefId < _speedLookup.Length ? _speedLookup[state.DefId] : 1f;
                    view.Activate(state.UnitId, state.DefId, state.Owner, state.Layer, tint, spd);
                    _activeById[state.UnitId] = view;
                    _activeIds.Add(state.UnitId);
                }

                float pathLocalX = i < bufferedCount ? _framePathX[i] : ResolvePathLocalX(state.Owner, state.Lane, state.InterpolatedS);
                float lateralSim = i < bufferedCount ? _frameLateralSim[i] : 0f;
                float longSim = i < bufferedCount ? _frameLongSim[i] : 0f;
                view.SetPathLocalX(pathLocalX);
                view.SetLateralOffsetSim(lateralSim, freshlyRented);
                view.SetLongitudinalOffsetSim(longSim, freshlyRented);
                view.SetDesiredFacingYaw(ResolveDesiredLocalYaw(view, in state), freshlyRented);
                view.UpdatePresentation(_mapper, in state, deltaTime, cameraTransform);

                if (i == 0)
                {
                    debugUnitId = state.UnitId;
                    debugAuthS = state.AuthoritativeS;
                    debugInterpS = state.InterpolatedS;
                    debugWorldPos = view.transform.position;
                }
            }

            // Retire any active unit missing from current replica state.
            for (int i = _activeIds.Count - 1; i >= 0; i--)
            {
                ushort uid = _activeIds[i];
                if (_seenIds[uid])
                {
                    _seenIds[uid] = false;
                    continue;
                }

                if (_activeById.TryGetValue(uid, out UnitView stale))
                {
                    ReturnUnitToPool(stale);
                    _activeById.Remove(uid);
                }

                _stickyLateralByUnitId.Remove(uid);
                _stickyLongByUnitId.Remove(uid);
                _activeIds.RemoveAt(i);
            }

            // Step dying animations and return finished views to pool.
            InterpolatedUnitState dummy = default;
            for (int i = _dyingViews.Count - 1; i >= 0; i--)
            {
                UnitView dying = _dyingViews[i];
                dying.UpdatePresentation(_mapper, in dummy, deltaTime, cameraTransform);
                if (dying.IsDeathComplete)
                {
                    ReturnUnitToPool(dying);
                    _dyingViews.RemoveAt(i);
                }
            }

            // Step active projectiles and return completed ones to pool with arrival burst VFX/SFX.
            for (int i = _activeProjectiles.Count - 1; i >= 0; i--)
            {
                ProjectileVisual pv = _activeProjectiles[i];
                pv.StepVisual(deltaTime);
                if (pv.IsFinished)
                {
                    if (pv.Kind == ProjectileKind.Splash)
                    {
                        _effectPool.Spawn(EffectBurstKind.SplashBlast, pv.EndPosition, new Color(1f, 0.52f, 0.14f, 0.95f), pv.WorldScale, pv.ImpactRadiusSim);
                        _audio?.PlaySfx(MatchSfxType.MortarExplosion);
                        _orbitCamera?.TriggerShake(0.020f, 0.24f);
                    }
                    else if (pv.Kind == ProjectileKind.Heal)
                    {
                        _effectPool.Spawn(EffectBurstKind.HealBloom, pv.EndPosition, new Color(0.28f, 0.98f, 0.58f, 0.92f), pv.WorldScale, 0.9f);
                    }
                    else
                    {
                        _effectPool.Spawn(EffectBurstKind.HitSpark, pv.EndPosition, pv.ProjectileColor, pv.WorldScale, 0.55f);
                    }

                    _projectilePool.Return(pv);
                    _activeProjectiles.RemoveAt(i);
                }
            }

            _effectPool.Step(deltaTime);
        }

        void SpawnAttackVisual(in MatchEvent ev)
        {
            Vector3 startPos;
            bool isTurret = ev.UnitId == SimConstants.BaseAttackerSentinel;
            float splashR = !isTurret && ev.CardOrDefId < _splashLookup.Length ? _splashLookup[ev.CardOrDefId] : 0f;
            bool isSplash = splashR > 0f;
            bool isRanged = isTurret || (ev.CardOrDefId < _rangeLookup.Length && _rangeLookup[ev.CardOrDefId] > 1.8f);

            BaseView firingTower = null;
            UnitView attacker = null;
            if (isTurret)
            {
                firingTower = ResolveTowerView(ev.PlayerSlot, ev.CardOrDefId);
                startPos = firingTower != null ? firingTower.TurretMuzzleWorldPosition : Vector3.zero;
            }
            else if (_activeById.TryGetValue(ev.UnitId, out attacker))
            {
                attacker.TriggerAttackLunge();
                startPos = attacker.transform.position + Vector3.up * (0.45f * _mapper.RenderScale * UnitView.MiniatureScaleMultiplier);
            }
            else
            {
                return;
            }

            Vector3 endPos;
            if (ev.TargetId == SimConstants.BaseTargetSentinel)
            {
                byte enemyOwner = ev.PlayerSlot == SimConstants.OwnerA ? SimConstants.OwnerB : SimConstants.OwnerA;
                byte targetTowerLane = ev.SubReason == 1 ? SimConstants.KingLaneSentinel : ev.Lane;
                BaseView enemyTower = ResolveTowerView(enemyOwner, targetTowerLane);
                attacker?.SetCombatTarget(0, enemyTower);
                endPos = enemyTower != null
                    ? enemyTower.transform.position + Vector3.up * (0.6f * _mapper.RenderScale)
                    : _mapper.SimToWorld(targetTowerLane, ev.PosS, 0.5f);
            }
            else if (_activeById.TryGetValue(ev.TargetId, out UnitView targetUnit))
            {
                attacker?.SetCombatTarget(ev.TargetId, null);
                endPos = targetUnit.transform.position + Vector3.up * (0.35f * _mapper.RenderScale * UnitView.MiniatureScaleMultiplier);
            }
            else
            {
                attacker?.SetCombatTarget(0, null);
                endPos = _mapper.SimToWorld(ev.Lane, ev.PosS, 0.4f);
            }

            if (!isRanged)
            {
                _audio?.PlaySfx(MatchSfxType.MeleeHit);
                return;
            }

            firingTower?.AimTurretToward(endPos);

            ProjectileVisual pv = _projectilePool.Rent();
            Color col = ev.PlayerSlot == SimConstants.OwnerA ? MiniVisualMaterials.TeamAColor : MiniVisualMaterials.TeamBColor;
            pv.Launch(
                startPos,
                endPos,
                isSplash ? new Color(1f, 0.56f, 0.15f) : Color.Lerp(col, Color.white, 0.4f),
                _mapper.RenderScale,
                duration: isSplash ? 0.34f : 0.18f,
                arcHeight: isSplash ? 2.4f : 0.35f,
                kind: isSplash ? ProjectileKind.Splash : ProjectileKind.Bolt,
                impactRadiusSim: isSplash ? Mathf.Max(0.8f, splashR * 0.75f) : 0.65f);
            _activeProjectiles.Add(pv);

            _audio?.PlaySfx(isSplash ? MatchSfxType.MortarLaunch : MatchSfxType.ArrowShot);
        }

        float ResolveDesiredLocalYaw(UnitView view, in InterpolatedUnitState state)
        {
            Vector3 targetWorldPos;
            bool hasTarget = false;

            if (state.State != UnitState.Attacking)
            {
                if (view.CombatTargetUnitId != 0 || view.CombatTargetTower != null)
                {
                    view.SetCombatTarget(0, null);
                }
            }

            if (state.State == UnitState.Attacking &&
                view.CombatTargetUnitId != 0 &&
                _activeById.TryGetValue(view.CombatTargetUnitId, out UnitView tgtUnit) &&
                tgtUnit != null &&
                !tgtUnit.IsDying)
            {
                targetWorldPos = tgtUnit.GetVisualWorldPosition();
                hasTarget = true;
            }
            else
            {
                if (view.CombatTargetUnitId != 0)
                {
                    view.SetCombatTarget(0, null);
                }

                if (state.State == UnitState.Attacking &&
                    view.CombatTargetTower != null &&
                    !view.CombatTargetTower.IsCollapsed)
                {
                    targetWorldPos = view.CombatTargetTower.transform.position;
                    hasTarget = true;
                }
                else
                {
                    if (view.CombatTargetTower != null)
                    {
                        view.SetCombatTarget(0, null);
                    }

                    BaseView nextTower = ResolveNextOrClosestAliveTower(state.Owner, state.Lane, view.transform.position);
                    if (nextTower != null)
                    {
                        targetWorldPos = nextTower.transform.position;
                        hasTarget = true;
                    }
                    else
                    {
                        targetWorldPos = Vector3.zero;
                    }
                }
            }

            if (!hasTarget)
            {
                return 0f;
            }

            Vector3 upAxis = _mapper.BattlefieldRoot != null ? _mapper.BattlefieldRoot.up : Vector3.up;
            Vector3 delta = Vector3.ProjectOnPlane(targetWorldPos - view.GetVisualWorldPosition(), upAxis);
            if (delta.sqrMagnitude < 1e-4f)
            {
                return 0f;
            }

            Vector3 viewPos = view.transform.position;
            Quaternion teamFacingWorld = _mapper.BattlefieldRoot != null
                ? _mapper.BattlefieldRoot.rotation * (state.Owner == SimConstants.OwnerA ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f))
                : (state.Owner == SimConstants.OwnerA ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f));

            Vector3 localDir = Quaternion.Inverse(teamFacingWorld) * delta;
            if (localDir.sqrMagnitude < 1e-5f)
            {
                return 0f;
            }

            return Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
        }

        BaseView ResolveNextOrClosestAliveTower(byte attackerOwner, byte lane, Vector3 fromWorldPos)
        {
            byte enemyOwner = attackerOwner == SimConstants.OwnerA ? SimConstants.OwnerB : SimConstants.OwnerA;
            BaseView laneTower = lane < 2 ? _sideTowers[enemyOwner, lane] : null;
            if (laneTower != null && !laneTower.IsCollapsed)
            {
                return laneTower;
            }

            BaseView king = _kingTowers[enemyOwner];
            if (king != null && !king.IsCollapsed)
            {
                return king;
            }

            BaseView closest = null;
            float bestDistSq = float.MaxValue;
            for (int l = 0; l < 2; l++)
            {
                BaseView cand = _sideTowers[enemyOwner, l];
                if (cand == null || cand.IsCollapsed)
                {
                    continue;
                }

                float d = (cand.transform.position - fromWorldPos).sqrMagnitude;
                if (d < bestDistSq)
                {
                    bestDistSq = d;
                    closest = cand;
                }
            }

            return closest;
        }

        BaseView ResolveTowerView(byte owner, byte lane)
        {
            if (owner > 1) return null;
            if (lane == SimConstants.KingLaneSentinel) return _kingTowers[owner];
            if (lane < 2) return _sideTowers[owner, lane] ?? _kingTowers[owner];
            if (lane == 2 && _sideTowers[owner, 1] != null) return _sideTowers[owner, 1];
            return _kingTowers[owner];
        }

        float ResolvePathLocalX(byte owner, byte lane, float interpS)
        {
            float centerLane = (_mapper.LaneCount - 1) * 0.5f;
            float laneX = (lane - centerLane) * _mapper.LaneSpacing;
            byte enemyOwner = owner == SimConstants.OwnerA ? SimConstants.OwnerB : SimConstants.OwnerA;
            BaseView enemySide = lane < 2 ? _sideTowers[enemyOwner, lane] : null;
            if (enemySide == null || !enemySide.IsCollapsed)
            {
                return laneX;
            }

            float sideOffset = Mathf.Min(SimConstants.SideTowerOffsetS, _mapper.LaneLength * 0.25f);
            float sideRadius = _baseRadius * SimConstants.SideTowerRadiusScale;
            float kingStopOffset = _baseRadius;
            if (owner == SimConstants.OwnerA)
            {
                float turnStartS = _mapper.LaneLength - sideOffset - sideRadius;
                float kingStopS = _mapper.LaneLength - kingStopOffset;
                if (interpS > turnStartS && kingStopS > turnStartS + 1e-4f)
                {
                    float t = Mathf.Clamp01((interpS - turnStartS) / (kingStopS - turnStartS));
                    return laneX * (1f - t);
                }
            }
            else
            {
                float turnStartS = sideOffset + sideRadius;
                float kingStopS = kingStopOffset;
                if (interpS < turnStartS && turnStartS > kingStopS + 1e-4f)
                {
                    float t = Mathf.Clamp01((turnStartS - interpS) / (turnStartS - kingStopS));
                    return laneX * (1f - t);
                }
            }

            return laneX;
        }

        static float GetUnitVisualRadiusSim(byte defId)
        {
            // Tight minimum visual radii (~0.165..0.300 sim) minimizing gaps while preventing overlap or pushing.
            return defId switch
            {
                2 => 0.165f, // Swarm
                4 => 0.195f, // Skyraider
                1 => 0.200f, // Archer
                5 => 0.205f, // Mender
                0 => 0.215f, // Footman
                8 => 0.225f, // Lancer
                6 => 0.275f, // Mortar
                3 => 0.290f, // Bulwark
                7 => 0.300f, // Warlord
                _ => 0.215f
            };
        }

        void ComputeLateralOffsets(int count, float deltaTime)
        {
            const float MaxHalfSpreadSim = 0.50f; // Keeps troops cleanly inside cobblestone lanes and bridge deck (±0.60 clear)
            const float SteerLookaheadSim = 0.52f;
            const float LateralStepSim = 0.08f;
            const float RankStepSim = 0.42f;
            const int MaxRankRows = 3;

            if (count <= 0)
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                _priorityOrder[i] = i;
                _frameLateralSim[i] = 0f;
                _frameLongSim[i] = 0f;
            }

            // Priority insertion sort: stationary attackers/deployers first (never pushed by trailing units!),
            // then forwardmost movers, tie-broken cleanly by UnitId.
            for (int i = 1; i < count; i++)
            {
                int keyIdx = _priorityOrder[i];
                ref readonly InterpolatedUnitState keyState = ref _frameStates[keyIdx];
                int j = i - 1;
                while (j >= 0)
                {
                    int curIdx = _priorityOrder[j];
                    ref readonly InterpolatedUnitState curState = ref _frameStates[curIdx];
                    if (CompareLateralPriority(in curState, in keyState) <= 0)
                    {
                        break;
                    }
                    _priorityOrder[j + 1] = curIdx;
                    j--;
                }
                _priorityOrder[j + 1] = keyIdx;
            }

            float decayStep = Mathf.Max(0.01f, deltaTime) * 1.6f;

            for (int rank = 0; rank < count; rank++)
            {
                int i = _priorityOrder[rank];
                ref readonly InterpolatedUnitState a = ref _frameStates[i];
                bool aHasPrevLat = _stickyLateralByUnitId.TryGetValue(a.UnitId, out float prevLat);
                bool aHasPrevLong = _stickyLongByUnitId.TryGetValue(a.UnitId, out float prevLong);
                float baseLat = aHasPrevLat ? prevLat : 0f;
                float baseLong = aHasPrevLong ? prevLong : 0f;
                float rA = GetUnitVisualRadiusSim(a.DefId);
                bool aIsMoving = a.State == UnitState.Moving;
                float dirA = a.Owner == SimConstants.OwnerA ? 1f : -1f;

                float teamPassBias = a.Owner == SimConstants.OwnerA ? -1f : 1f;
                float sidePrefSign = Mathf.Abs(baseLat) >= 0.04f ? Mathf.Sign(baseLat) : teamPassBias;
                float relaxedLat = aIsMoving ? Mathf.MoveTowards(baseLat, 0f, decayStep) : baseLat;

                float bestLat = relaxedLat;
                float bestLong = 0f;
                float bestScore = -1e6f;

                int maxSteps = Mathf.RoundToInt(MaxHalfSpreadSim / LateralStepSim);
                int latsPerRow = 2 + (maxSteps * 2 + 1);

                // Search Row 0 (on-s line) first; only step back into Rank 1/2 (-dirA * 0.42 / -0.84) when Row 0 is physically full.
                for (int row = 0; row <= MaxRankRows; row++)
                {
                    float candLong = row == 0 ? 0f : (-dirA * (row * RankStepSim));
                    float candS = a.InterpolatedS + candLong;

                    for (int c = 0; c < latsPerRow; c++)
                    {
                        float candLat;
                        if (c == 0)
                        {
                            candLat = row == 0 ? Mathf.Clamp(baseLat, -MaxHalfSpreadSim, MaxHalfSpreadSim) : 0f;
                        }
                        else if (c == 1)
                        {
                            if (row != 0) continue;
                            candLat = Mathf.Clamp(relaxedLat, -MaxHalfSpreadSim, MaxHalfSpreadSim);
                        }
                        else
                        {
                            int k = c - 2;
                            if (k == 0)
                            {
                                candLat = 0f;
                            }
                            else
                            {
                                int ring = (k + 1) / 2;
                                float sign = (k & 1) == 1 ? sidePrefSign : -sidePrefSign;
                                candLat = Mathf.Clamp(sign * ring * LateralStepSim, -MaxHalfSpreadSim, MaxHalfSpreadSim);
                            }
                        }

                        float candWorldX = _framePathX[i] + candLat;
                        float minNormalizedClearance = 10f;
                        bool blocked = false;
                        float softSteerPenalty = 0f;

                        for (int pRank = 0; pRank < rank; pRank++)
                        {
                            int p = _priorityOrder[pRank];
                            ref readonly InterpolatedUnitState b = ref _frameStates[p];
                            if (b.Layer != a.Layer)
                            {
                                continue;
                            }

                            float rB = GetUnitVisualRadiusSim(b.DefId);
                            float reqDist = rA + rB;
                            float pS = b.InterpolatedS + _frameLongSim[p];
                            float ds = pS - candS;
                            float absDs = Mathf.Abs(ds);
                            if (absDs >= reqDist + SteerLookaheadSim)
                            {
                                continue;
                            }

                            float bWorldX = _framePathX[p] + _frameLateralSim[p];
                            float dx = candWorldX - bWorldX;

                            float realDistSq = dx * dx + absDs * absDs;
                            float reqSq = reqDist * reqDist;
                            if (realDistSq < reqSq)
                            {
                                blocked = true;
                            }

                            float normClear = Mathf.Sqrt(realDistSq) / Mathf.Max(0.1f, reqDist);
                            if (normClear < minNormalizedClearance)
                            {
                                minNormalizedClearance = normClear;
                            }

                            bool bAheadOfA = (ds * dirA) > 0.02f;
                            if (aIsMoving && row == 0)
                            {
                                // Block Row 0 slightly early when another unit occupies the immediate corridor so moving units ease cleanly into Row 1 or side lane before overlapping.
                                float preBuffer = bAheadOfA ? (b.State != UnitState.Moving ? 0.22f : 0.14f) : 0.06f;
                                float effReq = reqDist + preBuffer;
                                if (dx * dx + absDs * absDs < effReq * effReq && Mathf.Abs(dx) < reqDist * 1.05f)
                                {
                                    blocked = true;
                                }

                                if (bAheadOfA && absDs >= reqDist * 0.85f)
                                {
                                    float aheadProx = Mathf.Clamp01(1f - (absDs - reqDist * 0.85f) / SteerLookaheadSim);
                                    float corrOverlap = Mathf.Clamp01(1f - Mathf.Abs(dx) / reqDist);
                                    softSteerPenalty += aheadProx * corrOverlap * 3.5f;
                                }
                            }
                        }

                        float rowPenalty = row * 12.0f + Mathf.Abs(candLong - baseLong) * 0.65f;
                        float movePenalty = Mathf.Abs(candLat - baseLat) * 1.15f;
                        float centerPenalty = Mathf.Abs(candLat) * 0.22f;
                        float flipPenalty = (Mathf.Abs(baseLat) > 0.04f && Mathf.Abs(candLat) > 0.04f && Mathf.Sign(candLat) != Mathf.Sign(baseLat)) ? 0.55f : 0f;
                        float score = (blocked ? -100f + minNormalizedClearance * 40f : 100f) - rowPenalty - movePenalty - centerPenalty - flipPenalty - softSteerPenalty;

                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestLat = candLat;
                            bestLong = candLong;
                        }
                    }

                    // Early exit once Row 0 (or earliest non-crowded rank) finds a genuinely unblocked slot
                    if (bestScore > 50f)
                    {
                        break;
                    }
                }

                _frameLateralSim[i] = bestLat;
                _frameLongSim[i] = bestLong;
                _stickyLateralByUnitId[a.UnitId] = bestLat;
                _stickyLongByUnitId[a.UnitId] = bestLong;
            }
        }

        static int CompareLateralPriority(in InterpolatedUnitState a, in InterpolatedUnitState b)
        {
            // Non-moving (Attacking / Deploying) have higher priority (smaller rank) than Moving units.
            int aMove = a.State == UnitState.Moving ? 1 : 0;
            int bMove = b.State == UnitState.Moving ? 1 : 0;
            if (aMove != bMove)
            {
                return aMove.CompareTo(bMove);
            }

            if (aMove == 1 && a.Owner == b.Owner && a.Lane == b.Lane)
            {
                // Frontmost mover goes first so behind unit yields cleanly around the side
                float aProg = a.Owner == SimConstants.OwnerA ? a.InterpolatedS : -a.InterpolatedS;
                float bProg = b.Owner == SimConstants.OwnerA ? b.InterpolatedS : -b.InterpolatedS;
                if (Mathf.Abs(aProg - bProg) > 0.02f)
                {
                    return bProg.CompareTo(aProg);
                }
            }

            return a.UnitId.CompareTo(b.UnitId);
        }

        void ReturnUnitToPool(UnitView view)
        {
            if (view == null) return;
            int poolIdx = view.DefId < ArchetypeCount ? view.DefId : 0;
            _unitPools[poolIdx].Return(view);
        }

        void RemoveActiveId(ushort id)
        {
            for (int i = 0; i < _activeIds.Count; i++)
            {
                if (_activeIds[i] == id)
                {
                    _activeIds.RemoveAt(i);
                    return;
                }
            }
        }
    }
}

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
            _effectPool.ResetAll();
        }

        /// <summary>Drives attack animations, projectiles, pooled VFX bursts, and SFX directly from Sim events.</summary>
        public void HandleSimEvent(in MatchEvent ev)
        {
            Color teamColor = ev.PlayerSlot == SimConstants.OwnerA ? MiniVisualMaterials.TeamAColor : MiniVisualMaterials.TeamBColor;

            if (ev.Type == MatchEventType.UnitSpawned)
            {
                Vector3 spawnPos = _mapper.SimToWorld(ev.Lane, ev.PosS, 0.04f);
                _effectPool.Spawn(EffectBurstKind.SpawnRing, spawnPos, teamColor, _mapper.RenderScale, 0.85f);
                _audio?.PlaySfx(MatchSfxType.SpawnPop);
            }
            else if (ev.Type == MatchEventType.UnitDied)
            {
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

            for (int i = 0; i < unitCount; i++)
            {
                InterpolatedUnitState state = unitGetter(i);
                _seenIds[state.UnitId] = true;

                if (!_activeById.TryGetValue(state.UnitId, out UnitView view))
                {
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
            if (isTurret)
            {
                firingTower = ResolveTowerView(ev.PlayerSlot, ev.CardOrDefId);
                startPos = firingTower != null ? firingTower.TurretMuzzleWorldPosition : Vector3.zero;
            }
            else if (_activeById.TryGetValue(ev.UnitId, out UnitView attacker))
            {
                attacker.TriggerAttackLunge();
                startPos = attacker.transform.position + Vector3.up * (0.45f * _mapper.RenderScale * UnitView.MiniatureScaleMultiplier);
            }
            else
            {
                return;
            }

            if (!isRanged)
            {
                _audio?.PlaySfx(MatchSfxType.MeleeHit);
                return;
            }

            Vector3 endPos;
            if (ev.TargetId == SimConstants.BaseTargetSentinel)
            {
                byte enemyOwner = ev.PlayerSlot == SimConstants.OwnerA ? SimConstants.OwnerB : SimConstants.OwnerA;
                byte targetTowerLane = ev.SubReason == 1 ? SimConstants.KingLaneSentinel : ev.Lane;
                BaseView enemyTower = ResolveTowerView(enemyOwner, targetTowerLane);
                endPos = enemyTower != null
                    ? enemyTower.transform.position + Vector3.up * (0.6f * _mapper.RenderScale)
                    : _mapper.SimToWorld(targetTowerLane, ev.PosS, 0.5f);
            }
            else if (_activeById.TryGetValue(ev.TargetId, out UnitView targetUnit))
            {
                endPos = targetUnit.transform.position + Vector3.up * (0.35f * _mapper.RenderScale * UnitView.MiniatureScaleMultiplier);
            }
            else
            {
                endPos = _mapper.SimToWorld(ev.Lane, ev.PosS, 0.4f);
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

        BaseView ResolveTowerView(byte owner, byte lane)
        {
            if (owner > 1) return null;
            if (lane == SimConstants.KingLaneSentinel) return _kingTowers[owner];
            if (lane < 2) return _sideTowers[owner, lane] ?? _kingTowers[owner];
            if (lane == 2 && _sideTowers[owner, 1] != null) return _sideTowers[owner, 1];
            return _kingTowers[owner];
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

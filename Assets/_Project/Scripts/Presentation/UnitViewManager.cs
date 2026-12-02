using System.Collections.Generic;
using Lanefront.Core;
using Lanefront.Data;
using Lanefront.Sim;
using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Manages pre-pooled UnitView and ProjectileVisual instances strictly driven by replica state and events.</summary>
    public sealed class UnitViewManager
    {
        readonly BattlefieldMapper _mapper;
        readonly ObjectPool<UnitView> _unitPool;
        readonly ObjectPool<ProjectileVisual> _projectilePool;
        readonly Dictionary<ushort, UnitView> _activeById = new Dictionary<ushort, UnitView>(SimConstants.MaxUnits);
        readonly List<ushort> _activeIds = new List<ushort>(SimConstants.MaxUnits);
        readonly List<UnitView> _dyingViews = new List<UnitView>(16);
        readonly List<ProjectileVisual> _activeProjectiles = new List<ProjectileVisual>(32);

        readonly UnitDefinition[] _unitLookup = new UnitDefinition[16];
        readonly float[] _speedLookup = new float[16];
        readonly float[] _rangeLookup = new float[16];
        readonly float[] _splashLookup = new float[16];
        readonly bool[] _seenIds = new bool[65536];

        BaseView _baseA;
        BaseView _baseB;

        public int ActiveViewCount => _activeIds.Count;

        /// <summary>Returns an active pooled UnitView by simulation unit ID, or null if absent.</summary>
        public UnitView TryGetActiveView(ushort unitId)
        {
            return _activeById.TryGetValue(unitId, out UnitView view) ? view : null;
        }

        /// <summary>Pre-allocates pools and unit metadata lookup tables so gameplay allocates zero GC bytes.</summary>
        public UnitViewManager(
            Transform poolRoot,
            BattlefieldMapper mapper,
            MatchConfig config,
            in MatchRules rules,
            BaseView baseA,
            BaseView baseB)
        {
            _mapper = mapper;
            _baseA = baseA;
            _baseB = baseB;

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

            _unitPool = new ObjectPool<UnitView>(
                () => UnitView.CreatePoolTemplate(poolRoot),
                initialCapacity: 80,
                onReturn: v =>
                {
                    v.gameObject.SetActive(false);
                });
            _unitPool.Prewarm(80);

            _projectilePool = new ObjectPool<ProjectileVisual>(
                () => ProjectileVisual.CreatePoolTemplate(poolRoot),
                initialCapacity: 32,
                onReturn: p =>
                {
                    p.gameObject.SetActive(false);
                });
            _projectilePool.Prewarm(32);
        }

        /// <summary>Returns all active and dying views cleanly to pools on rematch/reset.</summary>
        public void ResetAll()
        {
            for (int i = 0; i < _activeIds.Count; i++)
            {
                if (_activeById.TryGetValue(_activeIds[i], out UnitView view))
                {
                    _unitPool.Return(view);
                }
            }

            _activeById.Clear();
            _activeIds.Clear();

            for (int i = 0; i < _dyingViews.Count; i++)
            {
                _unitPool.Return(_dyingViews[i]);
            }

            _dyingViews.Clear();

            for (int i = 0; i < _activeProjectiles.Count; i++)
            {
                _projectilePool.Return(_activeProjectiles[i]);
            }

            _activeProjectiles.Clear();
        }

        /// <summary>Drives attack animations, projectiles, heals, and hit flashes directly from Sim events.</summary>
        public void HandleSimEvent(in MatchEvent ev)
        {
            if (ev.Type == MatchEventType.UnitDied)
            {
                if (_activeById.TryGetValue(ev.UnitId, out UnitView dying))
                {
                    _activeById.Remove(ev.UnitId);
                    RemoveActiveId(ev.UnitId);
                    dying.BeginDeath();
                    _dyingViews.Add(dying);
                }
            }
            else if (ev.Type == MatchEventType.Damaged)
            {
                if (ev.UnitId == SimConstants.BaseTargetSentinel)
                {
                    BaseView bv = ev.PlayerSlot == SimConstants.OwnerA ? _baseA : _baseB;
                    bv?.TriggerHitFlash();
                }
                else if (_activeById.TryGetValue(ev.UnitId, out UnitView hitUnit))
                {
                    hitUnit.TriggerHitFlash();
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
                            arcHeight: 0.45f);
                        _activeProjectiles.Add(beam);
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
                    view = _unitPool.Rent();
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
                    _unitPool.Return(stale);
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
                    _unitPool.Return(dying);
                    _dyingViews.RemoveAt(i);
                }
            }

            // Step active projectiles and return completed ones to pool.
            for (int i = _activeProjectiles.Count - 1; i >= 0; i--)
            {
                ProjectileVisual pv = _activeProjectiles[i];
                pv.StepVisual(deltaTime);
                if (pv.IsFinished)
                {
                    _projectilePool.Return(pv);
                    _activeProjectiles.RemoveAt(i);
                }
            }
        }

        void SpawnAttackVisual(in MatchEvent ev)
        {
            Vector3 startPos;
            bool isTurret = ev.UnitId == SimConstants.BaseAttackerSentinel;
            bool isSplash = !isTurret && ev.CardOrDefId < _splashLookup.Length && _splashLookup[ev.CardOrDefId] > 0f;
            bool isRanged = isTurret || (ev.CardOrDefId < _rangeLookup.Length && _rangeLookup[ev.CardOrDefId] > 1.8f);

            if (isTurret)
            {
                BaseView baseView = ev.PlayerSlot == SimConstants.OwnerA ? _baseA : _baseB;
                startPos = baseView != null ? baseView.TurretMuzzleWorldPosition : Vector3.zero;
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
                return;
            }

            Vector3 endPos;
            if (ev.TargetId == SimConstants.BaseTargetSentinel)
            {
                BaseView enemyBase = ev.PlayerSlot == SimConstants.OwnerA ? _baseB : _baseA;
                endPos = enemyBase != null ? enemyBase.transform.position + Vector3.up * (0.6f * _mapper.RenderScale) : _mapper.SimToWorld(ev.Lane, ev.PosS, 0.5f);
            }
            else if (_activeById.TryGetValue(ev.TargetId, out UnitView targetUnit))
            {
                endPos = targetUnit.transform.position + Vector3.up * (0.35f * _mapper.RenderScale * UnitView.MiniatureScaleMultiplier);
            }
            else
            {
                endPos = _mapper.SimToWorld(ev.Lane, ev.PosS, 0.4f);
            }

            if (isTurret)
            {
                BaseView baseView = ev.PlayerSlot == SimConstants.OwnerA ? _baseA : _baseB;
                baseView?.AimTurretToward(endPos);
            }

            ProjectileVisual pv = _projectilePool.Rent();
            Color col = ev.PlayerSlot == SimConstants.OwnerA ? MiniVisualMaterials.TeamAColor : MiniVisualMaterials.TeamBColor;
            pv.Launch(
                startPos,
                endPos,
                isSplash ? new Color(1f, 0.56f, 0.15f) : Color.Lerp(col, Color.white, 0.4f),
                _mapper.RenderScale,
                duration: isSplash ? 0.34f : 0.18f,
                arcHeight: isSplash ? 2.4f : 0.35f);
            _activeProjectiles.Add(pv);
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

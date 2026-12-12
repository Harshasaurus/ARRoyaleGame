using Lanefront.Sim;
using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Pooled miniature unit renderer hosting sculpted multi-part 3D models, team PropertyBlocks, and articulated motion.</summary>
    public sealed class UnitView : MonoBehaviour
    {
        const float HitFlashDuration = 0.08f;
        const float AttackLungeDuration = 0.24f;
        const float DeathShrinkDuration = 0.28f;
        const float AirAltitudeSim = 1.52f;
        const float LateralMoveSpeedSim = 5.8f;
        const float LongMoveSpeedSim = 3.2f;
        const float FacingTurnSpeedDeg = 540f;
        public const float MiniatureScaleMultiplier = 0.84f;

        static readonly int MovingParamHash = Animator.StringToHash("Moving");
        static readonly int AttackParamHash = Animator.StringToHash("Attack");
        static readonly int DieParamHash = Animator.StringToHash("Die");
        static readonly Color HitFlashBrightTint = new Color(1.9f, 1.85f, 1.85f, 1f);

        Transform _visualPivot;
        Transform _basePadTransform;
        Transform _shadowDiscTransform;
        Renderer _basePadRenderer;
        HealthBarView _healthBar;
        MaterialPropertyBlock _block;

        UnitRigHandles _rig;
        Renderer[] _flashRenderers;
        Color[] _restColors;

        byte _defId;
        byte _owner;
        UnitLayer _layer;
        Color _baseTint;
        Color _teamColor;
        float _speed;
        float _hitFlashTimer;
        float _attackAnimTimer;
        float _deployElapsed;
        float _walkPhase;
        float _idleTime;
        float _deathTimer;
        bool _isDying;
        float _healthBarHeight = 1.45f;
        float _currentLateralSim;
        float _targetLateralSim;
        float _currentLongSim;
        float _targetLongSim;
        float _pathLocalX;
        bool _useExplicitPathX;
        float _currentYawDeg;
        float _targetYawDeg;
        ushort _combatTargetUnitId;
        BaseView _combatTargetTower;

        public ushort UnitId { get; private set; }
        public byte DefId => _defId;
        public ushort CombatTargetUnitId => _combatTargetUnitId;
        public BaseView CombatTargetTower => _combatTargetTower;
        public bool IsDying => _isDying;
        public bool IsDeathComplete => _isDying && _deathTimer <= 0f;

        /// <summary>Returns the visual world position of the unit including its lane lateral stagger.</summary>
        public Vector3 GetVisualWorldPosition()
        {
            return _visualPivot != null ? _visualPivot.position : transform.position;
        }

        /// <summary>Instantiates a pre-built pooled UnitView template dedicated to archetype defId.</summary>
        public static UnitView CreatePoolTemplate(Transform parent, byte defId = 0)
        {
            var go = new GameObject($"PooledUnitView_Def{defId}");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<UnitView>();
            view.BuildHierarchy(defId, includeHealthBar: true);
            go.SetActive(false);
            return view;
        }

        /// <summary>Instantiates a clean 3D miniature studio preview without health bar/shadow for Editor icon rendering.</summary>
        public static UnitView CreatePreviewModel(Transform parent, byte defId, byte owner, Color unitTint)
        {
            var go = new GameObject($"PreviewModel_Def{defId}");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<UnitView>();
            view._owner = owner;
            view._baseTint = unitTint == default ? Color.white : unitTint;
            view._teamColor = owner == SimConstants.OwnerA ? MiniVisualMaterials.TeamAColor : MiniVisualMaterials.TeamBColor;
            view.BuildHierarchy(defId, includeHealthBar: false);
            if (view._shadowDiscTransform != null)
            {
                view._shadowDiscTransform.gameObject.SetActive(false);
            }
            if (!Application.isPlaying && view._rig.Animator != null && view._rig.Animator.runtimeAnimatorController != null)
            {
                SkinnedMeshRenderer[] skins = view.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < skins.Length; i++)
                {
                    skins[i].updateWhenOffscreen = true;
                }

                AnimationClip[] clips = view._rig.Animator.runtimeAnimatorController.animationClips;
                AnimationClip idleClip = null;
                for (int i = 0; i < clips.Length; i++)
                {
                    if (clips[i] != null && clips[i].name.IndexOf("Idle", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        idleClip = clips[i];
                        break;
                    }
                }
                if (idleClip == null && clips.Length > 0)
                {
                    idleClip = clips[0];
                }
                if (idleClip != null)
                {
                    idleClip.SampleAnimation(view._rig.Animator.gameObject, Mathf.Min(0.25f, idleClip.length * 0.25f));
                }
            }
            return view;
        }

        void BuildHierarchy(byte defId, bool includeHealthBar)
        {
            _defId = defId;
            _block = new MaterialPropertyBlock();
            Material opaqueLit = MiniVisualMaterials.GetSharedOpaqueLit();

            // Soft contact shadow disc keeping miniatures grounded over physical BattleMat printouts
            GameObject shadowGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadowGo.name = "ContactShadow";
            DestroyCollider(shadowGo);
            shadowGo.transform.SetParent(transform, false);
            shadowGo.transform.localPosition = new Vector3(0f, 0.008f, 0f);
            shadowGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadowGo.transform.localScale = new Vector3(0.92f, 0.92f, 1f);
            _shadowDiscTransform = shadowGo.transform;
            Renderer shadowRend = shadowGo.GetComponent<MeshRenderer>();
            shadowRend.sharedMaterial = MiniVisualMaterials.GetSharedTransparent();
            shadowRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            MiniVisualMaterials.SetRendererColor(shadowRend, _block, new Color(0.02f, 0.04f, 0.07f, 0.42f));

            // Team pedestal disc at y=0
            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "TeamBasePad";
            DestroyCollider(pad);
            pad.transform.SetParent(transform, false);
            pad.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            pad.transform.localScale = new Vector3(0.70f, 0.025f, 0.70f);
            _basePadTransform = pad.transform;
            _basePadRenderer = pad.GetComponent<MeshRenderer>();
            _basePadRenderer.sharedMaterial = opaqueLit;

            var pivotGo = new GameObject("VisualPivot");
            pivotGo.transform.SetParent(transform, false);
            _visualPivot = pivotGo.transform;

            Color teamCol = _owner == SimConstants.OwnerB ? MiniVisualMaterials.TeamBColor : MiniVisualMaterials.TeamAColor;
            Color tintCol = _baseTint == default ? Color.white : _baseTint;
            UnitModelBuilder.BuildArchetypeModel(_visualPivot, defId, teamCol, tintCol, _block, out _rig, _owner);

            _basePadTransform.localScale = new Vector3(_rig.BasePadScale, 0.025f, _rig.BasePadScale);
            _healthBarHeight = _rig.HealthBarHeight;

            _flashRenderers = _visualPivot.GetComponentsInChildren<Renderer>(true);
            _restColors = new Color[_flashRenderers.Length];
            for (int i = 0; i < _flashRenderers.Length; i++)
            {
                _flashRenderers[i].GetPropertyBlock(_block);
                _restColors[i] = _block.GetColor(MiniVisualMaterials.BaseColorId);
                if (_restColors[i].a <= 0f)
                {
                    _restColors[i] = Color.white;
                }
            }

            if (includeHealthBar)
            {
                _healthBar = HealthBarView.Create(transform);
            }
        }

        /// <summary>Initializes this pooled instance for a freshly spawned or active unit.</summary>
        public void Activate(ushort unitId, byte defId, byte owner, UnitLayer layer, Color unitTint, float speed)
        {
            UnitId = unitId;
            _defId = defId;
            _owner = owner;
            _layer = layer;
            _baseTint = unitTint;
            _speed = speed;
            _teamColor = owner == SimConstants.OwnerA ? MiniVisualMaterials.TeamAColor : MiniVisualMaterials.TeamBColor;

            _hitFlashTimer = 0f;
            _attackAnimTimer = 0f;
            _deployElapsed = 0f;
            _walkPhase = (unitId % 7) * 0.7f;
            _idleTime = (unitId % 11) * 0.4f;
            _deathTimer = 0f;
            _isDying = false;
            _currentLateralSim = 0f;
            _targetLateralSim = 0f;
            _currentLongSim = 0f;
            _targetLongSim = 0f;
            _pathLocalX = 0f;
            _useExplicitPathX = false;
            _currentYawDeg = 0f;
            _targetYawDeg = 0f;
            _combatTargetUnitId = 0;
            _combatTargetTower = null;

            transform.localScale = Vector3.one;
            _visualPivot.localPosition = Vector3.zero;
            _visualPivot.localRotation = Quaternion.identity;
            _visualPivot.localScale = Vector3.one;
            if (_basePadTransform != null)
            {
                _basePadTransform.localPosition = new Vector3(0f, 0.025f, 0f);
                _basePadTransform.gameObject.SetActive(layer != UnitLayer.Air);
            }
            if (_healthBar != null)
            {
                Vector3 hpPos = _healthBar.transform.localPosition;
                hpPos.x = 0f;
                _healthBar.transform.localPosition = hpPos;
            }

            if (_rig.MortarBlueRoot != null || _rig.MortarRedRoot != null)
            {
                bool useRed = owner == SimConstants.OwnerB && _rig.MortarRedRoot != null;
                if (_rig.MortarBlueRoot != null) _rig.MortarBlueRoot.SetActive(!useRed);
                if (_rig.MortarRedRoot != null) _rig.MortarRedRoot.SetActive(useRed);
                _rig.SpecialPivot = useRed ? _rig.MortarArmRed : _rig.MortarArmBlue;
                if (_rig.SpecialPivot != null)
                {
                    _rig.RestSpecialPos = _rig.SpecialPivot.localPosition;
                    _rig.RestSpecialRot = _rig.SpecialPivot.localRotation;
                }
            }

            ApplyTeamColors(isHitFlash: false);
            _healthBar?.ConfigureTeam(_teamColor);
            gameObject.SetActive(true);

            if (_rig.Animator != null && _rig.Animator.runtimeAnimatorController != null)
            {
                _rig.Animator.Rebind();
                _rig.Animator.ResetTrigger(AttackParamHash);
                _rig.Animator.ResetTrigger(DieParamHash);
                _rig.Animator.SetBool(MovingParamHash, false);
                _rig.Animator.Update(0f);
            }
        }

        /// <summary>Assigns presentation-only arena lateral stagger so clustered units stand/pass side-by-side without phasing.</summary>
        public void SetLateralOffsetSim(float arenaLateralSim, bool snap)
        {
            _targetLateralSim = arenaLateralSim;
            if (snap)
            {
                _currentLateralSim = arenaLateralSim;
            }
        }

        /// <summary>Assigns presentation-only rank pullback offset along the lane when a row is completely full so units form clean 2nd/3rd ranks without overlapping.</summary>
        public void SetLongitudinalOffsetSim(float longitudinalSim, bool snap)
        {
            _targetLongSim = longitudinalSim;
            if (snap)
            {
                _currentLongSim = longitudinalSim;
            }
        }

        /// <summary>Sets battlefield-local X coordinate so troops travel inward diagonally to King Tower after Side Tower falls.</summary>
        public void SetPathLocalX(float pathLocalX)
        {
            _pathLocalX = pathLocalX;
            _useExplicitPathX = true;
        }

        /// <summary>Records the unit or tower most recently attacked by this unit so orientation stays locked until it dies/collapses.</summary>
        public void SetCombatTarget(ushort targetUnitId, BaseView targetTower)
        {
            _combatTargetUnitId = targetUnitId;
            _combatTargetTower = targetTower;
        }

        /// <summary>Sets desired local yaw offset (degrees relative to team forward) so units turn toward active/closest towers or targets.</summary>
        public void SetDesiredFacingYaw(float localYawDeg, bool snap)
        {
            _targetYawDeg = localYawDeg;
            if (snap)
            {
                _currentYawDeg = localYawDeg;
            }
        }

        /// <summary>Triggers 80 ms white hit-flash feedback on damage events.</summary>
        public void TriggerHitFlash()
        {
            _hitFlashTimer = HitFlashDuration;
            ApplyTeamColors(isHitFlash: true);
        }

        /// <summary>Triggers attack lunge animation on attack/heal events.</summary>
        public void TriggerAttackLunge()
        {
            _attackAnimTimer = AttackLungeDuration;
            if (_rig.Animator != null && _rig.Animator.runtimeAnimatorController != null && gameObject.activeInHierarchy)
            {
                _rig.Animator.SetTrigger(AttackParamHash);
            }
        }

        /// <summary>Starts brief dying squash shrink before pool return.</summary>
        public void BeginDeath()
        {
            if (_isDying)
            {
                return;
            }

            _isDying = true;
            _deathTimer = DeathShrinkDuration;
            if (_rig.Animator != null && _rig.Animator.runtimeAnimatorController != null && gameObject.activeInHierarchy)
            {
                _rig.Animator.SetTrigger(DieParamHash);
            }
        }

        /// <summary>Updates world transform, procedural animation, hit-flash, and billboarded health bar.</summary>
        public void UpdatePresentation(
            BattlefieldMapper mapper,
            in InterpolatedUnitState state,
            float deltaTime,
            Transform cameraTransform)
        {
            float unitWorldScale = (mapper != null ? mapper.RenderScale : 0.05f) * MiniatureScaleMultiplier;
            transform.localScale = new Vector3(unitWorldScale, unitWorldScale, unitWorldScale);

            if (_isDying)
            {
                _deathTimer -= deltaTime;
                float t = Mathf.Clamp01(1f - (_deathTimer / DeathShrinkDuration));
                _visualPivot.localScale = new Vector3(1f + t * 0.35f, Mathf.Max(0.05f, 1f - t), 1f + t * 0.35f);
                _healthBar?.UpdateBar(0f, cameraTransform, false, _healthBarHeight);
                return;
            }

            float dtSafe = Mathf.Max(0.01f, deltaTime);
            _currentLateralSim = Mathf.MoveTowards(_currentLateralSim, _targetLateralSim, dtSafe * LateralMoveSpeedSim);
            _currentLongSim = Mathf.MoveTowards(_currentLongSim, _targetLongSim, dtSafe * LongMoveSpeedSim);
            _currentYawDeg = Mathf.MoveTowardsAngle(_currentYawDeg, _targetYawDeg, dtSafe * FacingTurnSpeedDeg);

            float effectiveS = state.InterpolatedS + _currentLongSim;
            float localX = _useExplicitPathX
                ? _pathLocalX
                : (mapper != null ? (state.Lane - (mapper.LaneCount - 1) * 0.5f) * mapper.LaneSpacing : 0f);
            float groundH = mapper != null ? mapper.SampleGroundHeight(localX, effectiveS) : 0f;
            float unitH = _layer == UnitLayer.Air ? AirAltitudeSim : groundH;
            transform.position = mapper != null
                ? mapper.SimPosToWorld(localX, effectiveS, unitH)
                : Vector3.zero;

            // Face toward opponent base (+Z for A, -Z for B) in BattlefieldRoot space.
            Quaternion facingLocal = _owner == SimConstants.OwnerA
                ? Quaternion.identity
                : Quaternion.Euler(0f, 180f, 0f);
            transform.rotation = mapper.BattlefieldRoot != null
                ? mapper.BattlefieldRoot.rotation * facingLocal
                : facingLocal;

            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer -= deltaTime;
                if (_hitFlashTimer <= 0f)
                {
                    ApplyTeamColors(isHitFlash: false);
                }
            }

            float localLateralX = (_owner == SimConstants.OwnerA ? _currentLateralSim : -_currentLateralSim) / MiniatureScaleMultiplier;

            UpdateProceduralMotion(state.State, deltaTime, localLateralX);

            if (_basePadTransform != null && _layer != UnitLayer.Air)
            {
                _basePadTransform.localPosition = new Vector3(localLateralX, 0.025f, 0f);
            }

            if (_shadowDiscTransform != null)
            {
                float shadowLocalY = (groundH + 0.008f - unitH) / MiniatureScaleMultiplier;
                _shadowDiscTransform.localPosition = new Vector3(localLateralX, shadowLocalY, 0f);
                float airShrink = _layer == UnitLayer.Air ? 0.72f : Mathf.Clamp(1f - _visualPivot.localPosition.y * 0.35f, 0.78f, 1.0f);
                _shadowDiscTransform.localScale = new Vector3(0.92f * airShrink, 0.92f * airShrink, 1f);
            }

            bool showHpBar = true;
            if (cameraTransform != null)
            {
                float realDist = Vector3.Distance(transform.position, cameraTransform.position);
                if (realDist > 2.4f)
                {
                    showHpBar = false;
                }
            }

            if (_healthBar != null)
            {
                Vector3 hpPos = _healthBar.transform.localPosition;
                hpPos.x = localLateralX;
                _healthBar.transform.localPosition = hpPos;
                _healthBar.UpdateBar(state.HpRatio, cameraTransform, showHpBar, _healthBarHeight);
            }
        }

        void UpdateProceduralMotion(UnitState state, float deltaTime, float localLateralX)
        {
            _idleTime += deltaTime;
            if (_attackAnimTimer > 0f)
            {
                _attackAnimTimer = Mathf.Max(0f, _attackAnimTimer - deltaTime);
            }

            Vector3 localPos = new Vector3(localLateralX, 0f, 0f);
            Quaternion localRot = Quaternion.identity;
            Vector3 localScale = Vector3.one;

            if (_rig.Animator != null)
            {
                _rig.Animator.SetBool(MovingParamHash, state == UnitState.Moving);
                if (state == UnitState.Deploying)
                {
                    _deployElapsed += deltaTime;
                    float pop = Mathf.Clamp01(_deployElapsed / 0.28f);
                    float overshoot = pop < 1f ? Mathf.Sin(pop * Mathf.PI) * 0.22f : 0f;
                    float s = Mathf.Lerp(0.12f, 1f, pop) + overshoot;
                    localScale = new Vector3(s, s, s);
                    localPos.y = Mathf.Sin(pop * Mathf.PI) * 0.22f;
                }
                else if (_layer == UnitLayer.Air)
                {
                    _walkPhase += deltaTime * (state == UnitState.Moving ? 4.2f : 3.0f);
                    localPos.y = Mathf.Sin(_walkPhase) * 0.12f;
                    float bankRoll = Mathf.Cos(_walkPhase * 0.7f) * (state == UnitState.Moving ? 4.5f : 2.0f);
                    localRot = Quaternion.Euler(0f, 0f, bankRoll);
                }

                _visualPivot.localPosition = localPos;
                _visualPivot.localRotation = Quaternion.Euler(0f, _currentYawDeg, 0f) * localRot;
                _visualPivot.localScale = localScale;
                return;
            }

            if (state == UnitState.Deploying)
            {
                _deployElapsed += deltaTime;
                float pop = Mathf.Clamp01(_deployElapsed / 0.28f);
                float overshoot = pop < 1f ? Mathf.Sin(pop * Mathf.PI) * 0.22f : 0f;
                float s = Mathf.Lerp(0.12f, 1f, pop) + overshoot;
                localScale = new Vector3(s, s, s);
                localPos.y = Mathf.Sin(pop * Mathf.PI) * 0.22f;
            }
            else if (state == UnitState.Moving)
            {
                float speedFreq = _defId == 2 ? 7.8f : (_defId == 8 ? 6.2f : (_defId == 3 || _defId == 7 ? 3.4f : 4.6f));
                _walkPhase += deltaTime * (speedFreq + _speed * 2.1f);
                float bobAmp = _layer == UnitLayer.Air ? 0.16f : (_defId == 2 ? 0.15f : 0.10f);
                float bob = _layer == UnitLayer.Air
                    ? Mathf.Sin(_walkPhase * 0.85f) * bobAmp
                    : Mathf.Abs(Mathf.Sin(_walkPhase)) * bobAmp;
                float sway = Mathf.Sin(_walkPhase * 0.5f) * (_defId == 3 || _defId == 7 ? 3.5f : 6.0f);
                localPos.y = bob;
                localRot = Quaternion.Euler(0f, 0f, sway);
            }
            else if (state == UnitState.Attacking && _layer == UnitLayer.Air)
            {
                _walkPhase += deltaTime * 4.4f;
                localPos.y = Mathf.Sin(_walkPhase) * 0.11f;
            }

            float attackImpulse = 0f;
            if (_attackAnimTimer > 0f)
            {
                float norm = _attackAnimTimer / AttackLungeDuration;
                attackImpulse = Mathf.Sin(norm * Mathf.PI);
                if (_defId == 6 || _defId == 1)
                {
                    localPos.z -= attackImpulse * 0.14f;
                    localRot = Quaternion.Euler(-attackImpulse * 10f, 0f, 0f);
                }
                else
                {
                    localPos.z += attackImpulse * 0.28f;
                    localRot = Quaternion.Euler(attackImpulse * 18f, 0f, 0f);
                }
            }

            _visualPivot.localPosition = localPos;
            _visualPivot.localRotation = Quaternion.Euler(0f, _currentYawDeg, 0f) * localRot;
            _visualPivot.localScale = localScale;

            UpdateArticulatedSubParts(state, attackImpulse);
        }

        void UpdateArticulatedSubParts(UnitState state, float attackImpulse)
        {
            switch (_defId)
            {
                case 4: // Skyraider wing flapping
                {
                    float flapSpeed = state == UnitState.Moving ? 15f : 9.5f;
                    float flap = Mathf.Sin(_idleTime * flapSpeed) * 24f;
                    if (_rig.ArmLeft != null) _rig.ArmLeft.localRotation = _rig.RestArmLeftRot * Quaternion.Euler(0f, 0f, flap);
                    if (_rig.ArmRight != null) _rig.ArmRight.localRotation = _rig.RestArmRightRot * Quaternion.Euler(0f, 0f, -flap);
                    break;
                }

                case 5: // Mender spinning halo crest & staff gesture
                    if (_rig.SpecialPivot != null)
                    {
                        _rig.SpecialPivot.localPosition = _rig.RestSpecialPos + new Vector3(0f, Mathf.Sin(_idleTime * 4.5f) * 0.05f + attackImpulse * 0.10f, 0f);
                        _rig.SpecialPivot.localRotation = Quaternion.Euler(0f, _idleTime * 110f, 0f);
                    }
                    if (_rig.ArmRight != null)
                    {
                        _rig.ArmRight.localRotation = _rig.RestArmRightRot * Quaternion.Euler(attackImpulse * 28f, 0f, 0f);
                    }
                    break;

                case 6: // Mortar catapult throwing arm swing
                    if (_rig.SpecialPivot != null)
                    {
                        _rig.SpecialPivot.localPosition = _rig.RestSpecialPos;
                        _rig.SpecialPivot.localRotation = _rig.RestSpecialRot * Quaternion.Euler(attackImpulse * 38f, 0f, 0f);
                    }
                    break;

                case 0: // Footman broadsword chop & shield brace
                case 7: // Warlord giant double axe cleave
                    if (_rig.ArmLeft != null) _rig.ArmLeft.localRotation = _rig.RestArmLeftRot * Quaternion.Euler(-attackImpulse * 16f, attackImpulse * 12f, 0f);
                    if (_rig.ArmRight != null) _rig.ArmRight.localRotation = _rig.RestArmRightRot * Quaternion.Euler(attackImpulse * (_defId == 7 ? 56f : 42f), 0f, -attackImpulse * 16f);
                    break;

                case 3: // Bulwark tower shield slam & mace swing
                    if (_rig.ArmLeft != null)
                    {
                        _rig.ArmLeft.localPosition = _rig.RestArmLeftPos + new Vector3(0f, 0f, attackImpulse * 0.16f);
                        _rig.ArmLeft.localRotation = _rig.RestArmLeftRot * Quaternion.Euler(attackImpulse * 10f, 0f, 0f);
                    }
                    if (_rig.ArmRight != null) _rig.ArmRight.localRotation = _rig.RestArmRightRot * Quaternion.Euler(attackImpulse * 38f, 0f, 0f);
                    break;

                case 2: // Swarm twin dagger flurry
                    if (_rig.ArmLeft != null) _rig.ArmLeft.localRotation = _rig.RestArmLeftRot * Quaternion.Euler(attackImpulse * 40f, 0f, 0f);
                    if (_rig.ArmRight != null) _rig.ArmRight.localRotation = _rig.RestArmRightRot * Quaternion.Euler(attackImpulse * 40f, 0f, 0f);
                    break;

                case 1: // Archer bow recoil
                    if (_rig.ArmLeft != null) _rig.ArmLeft.localRotation = _rig.RestArmLeftRot * Quaternion.Euler(-attackImpulse * 18f, 0f, 0f);
                    break;

                case 8: // Royal Lancer jousting lance thrust & shield brace
                    if (_rig.ArmLeft != null) _rig.ArmLeft.localRotation = _rig.RestArmLeftRot * Quaternion.Euler(-attackImpulse * 12f, attackImpulse * 18f, 0f);
                    if (_rig.ArmRight != null)
                    {
                        _rig.ArmRight.localPosition = _rig.RestArmRightPos + new Vector3(0f, 0f, attackImpulse * 0.34f);
                        _rig.ArmRight.localRotation = _rig.RestArmRightRot * Quaternion.Euler(attackImpulse * 10f, 0f, 0f);
                    }
                    break;
            }
        }

        void ApplyTeamColors(bool isHitFlash)
        {
            if (_rig.UsesTexturedMaterial)
            {
                Material teamMat = MiniVisualMaterials.GetTroopTeamMaterial(_defId, _owner);
                Color tint = isHitFlash ? HitFlashBrightTint : Color.white;
                if (_flashRenderers != null)
                {
                    for (int i = 0; i < _flashRenderers.Length; i++)
                    {
                        Renderer r = _flashRenderers[i];
                        if (r == null)
                        {
                            continue;
                        }
                        if (r.sharedMaterial != teamMat)
                        {
                            r.sharedMaterial = teamMat;
                        }
                        MiniVisualMaterials.SetRendererColor(r, _block, tint);
                    }
                }
                MiniVisualMaterials.SetRendererColor(_basePadRenderer, _block, _teamColor);
                return;
            }

            if (isHitFlash)
            {
                if (_flashRenderers != null)
                {
                    for (int i = 0; i < _flashRenderers.Length; i++)
                    {
                        MiniVisualMaterials.SetRendererColor(_flashRenderers[i], _block, Color.white);
                    }
                }
                return;
            }

            if (_flashRenderers != null && _restColors != null)
            {
                for (int i = 0; i < _flashRenderers.Length; i++)
                {
                    MiniVisualMaterials.SetRendererColor(_flashRenderers[i], _block, _restColors[i]);
                }
            }

            Color primary = Color.Lerp(_baseTint, _teamColor, 0.42f);
            Color accent = Color.Lerp(_teamColor, Color.white, 0.15f);

            MiniVisualMaterials.SetRendererColor(_basePadRenderer, _block, _teamColor);
            for (int i = 0; i < _rig.PrimaryCount; i++)
            {
                MiniVisualMaterials.SetRendererColor(_rig.PrimaryParts[i], _block, primary);
            }
            for (int i = 0; i < _rig.SecondaryCount; i++)
            {
                MiniVisualMaterials.SetRendererColor(_rig.SecondaryParts[i], _block, accent);
            }
            for (int i = 0; i < _rig.AccentCount; i++)
            {
                MiniVisualMaterials.SetRendererColor(_rig.AccentParts[i], _block, _teamColor);
            }
        }

        static void DestroyCollider(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col == null)
            {
                return;
            }

            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }
    }
}

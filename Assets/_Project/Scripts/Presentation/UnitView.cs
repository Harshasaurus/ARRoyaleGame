using Lanefront.Sim;
using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Pooled miniature unit renderer supporting archetype silhouettes, team PropertyBlocks, and procedural animation.</summary>
    public sealed class UnitView : MonoBehaviour
    {
        const float HitFlashDuration = 0.08f;
        const float AttackLungeDuration = 0.16f;
        const float DeathShrinkDuration = 0.18f;
        const float AirAltitudeSim = 1.6f;
        public const float MiniatureScaleMultiplier = 0.78f;

        readonly Renderer[] _bodyRenderers = new Renderer[4];
        Transform _visualPivot;
        Transform _basePadTransform;
        Transform _shadowDiscTransform;
        Renderer _basePadRenderer;
        HealthBarView _healthBar;
        MaterialPropertyBlock _block;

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
        float _deathTimer;
        bool _isDying;
        float _healthBarHeight = 1.35f;

        public ushort UnitId { get; private set; }
        public bool IsDying => _isDying;
        public bool IsDeathComplete => _isDying && _deathTimer <= 0f;

        /// <summary>Instantiates an unconfigured pooled UnitView shell.</summary>
        public static UnitView CreatePoolTemplate(Transform parent)
        {
            var go = new GameObject("PooledUnitView");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<UnitView>();
            view.BuildHierarchy();
            go.SetActive(false);
            return view;
        }

        void BuildHierarchy()
        {
            _block = new MaterialPropertyBlock();
            Material opaqueLit = MiniVisualMaterials.GetSharedOpaqueLit();

            // Soft contact shadow disc keeping miniatures grounded over physical BattleMat printouts
            GameObject shadowGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadowGo.name = "ContactShadow";
            DestroyImmediateCollider(shadowGo);
            shadowGo.transform.SetParent(transform, false);
            shadowGo.transform.localPosition = new Vector3(0f, 0.008f, 0f);
            shadowGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadowGo.transform.localScale = new Vector3(0.88f, 0.88f, 1f);
            _shadowDiscTransform = shadowGo.transform;
            Renderer shadowRend = shadowGo.GetComponent<MeshRenderer>();
            shadowRend.sharedMaterial = MiniVisualMaterials.GetSharedTransparent();
            shadowRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            MiniVisualMaterials.SetRendererColor(shadowRend, _block, new Color(0.02f, 0.04f, 0.07f, 0.42f));

            // Team pedestal ring/base disc at y=0
            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "TeamBasePad";
            DestroyImmediateCollider(pad);
            pad.transform.SetParent(transform, false);
            pad.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            pad.transform.localScale = new Vector3(0.66f, 0.03f, 0.66f);
            _basePadTransform = pad.transform;
            _basePadRenderer = pad.GetComponent<MeshRenderer>();
            _basePadRenderer.sharedMaterial = opaqueLit;

            var pivotGo = new GameObject("VisualPivot");
            pivotGo.transform.SetParent(transform, false);
            _visualPivot = pivotGo.transform;

            // Create 4 modular primitive limbs/parts whose local transforms reshape per unit archetype on Activate.
            _bodyRenderers[0] = CreatePart("Core", PrimitiveType.Cube, opaqueLit);
            _bodyRenderers[1] = CreatePart("HeadOrTop", PrimitiveType.Sphere, opaqueLit);
            _bodyRenderers[2] = CreatePart("LeftDetail", PrimitiveType.Cube, opaqueLit);
            _bodyRenderers[3] = CreatePart("RightDetail", PrimitiveType.Cube, opaqueLit);

            _healthBar = HealthBarView.Create(transform);
        }

        Renderer CreatePart(string partName, PrimitiveType type, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = partName;
            DestroyImmediateCollider(go);
            go.transform.SetParent(_visualPivot, false);
            Renderer r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return r;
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
            _deathTimer = 0f;
            _isDying = false;

            transform.localScale = Vector3.one;
            _visualPivot.localPosition = Vector3.zero;
            _visualPivot.localRotation = Quaternion.identity;
            _visualPivot.localScale = Vector3.one;

            ConfigureSilhouette(defId);
            ApplyTeamColors(isHitFlash: false);
            _healthBar.ConfigureTeam(_teamColor);
            gameObject.SetActive(true);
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
                _healthBar.UpdateBar(0f, cameraTransform, false, _healthBarHeight);
                return;
            }

            float hoverY = _layer == UnitLayer.Air ? AirAltitudeSim : 0f;
            transform.position = mapper.SimToWorld(state.Lane, state.InterpolatedS, hoverY);

            if (_shadowDiscTransform != null)
            {
                _shadowDiscTransform.localPosition = new Vector3(0f, 0.008f - hoverY, 0f);
            }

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

            UpdateProceduralMotion(state.State, deltaTime);

            bool showHpBar = true;
            if (cameraTransform != null)
            {
                float realDist = Vector3.Distance(transform.position, cameraTransform.position);
                if (realDist > 2.4f)
                {
                    showHpBar = false;
                }
            }

            _healthBar.UpdateBar(state.HpRatio, cameraTransform, showHpBar, _healthBarHeight);
        }

        void UpdateProceduralMotion(UnitState state, float deltaTime)
        {
            if (_attackAnimTimer > 0f)
            {
                _attackAnimTimer -= deltaTime;
            }

            Vector3 localPos = Vector3.zero;
            Quaternion localRot = Quaternion.identity;
            Vector3 localScale = Vector3.one;

            if (state == UnitState.Deploying)
            {
                _deployElapsed += deltaTime;
                float pop = Mathf.Clamp01(_deployElapsed / 0.28f);
                float overshoot = pop < 1f ? Mathf.Sin(pop * Mathf.PI) * 0.18f : 0f;
                float s = Mathf.Lerp(0.15f, 1f, pop) + overshoot;
                localScale = new Vector3(s, s, s);
            }
            else if (state == UnitState.Moving)
            {
                _walkPhase += deltaTime * (4.5f + _speed * 2.2f);
                float bob = _layer == UnitLayer.Air
                    ? Mathf.Sin(_walkPhase * 0.8f) * 0.14f
                    : Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.11f;
                float sway = Mathf.Sin(_walkPhase * 0.5f) * 5.5f;
                localPos.y = bob;
                localRot = Quaternion.Euler(0f, 0f, sway);
            }
            else if (state == UnitState.Attacking)
            {
                if (_layer == UnitLayer.Air)
                {
                    _walkPhase += deltaTime * 3.8f;
                    localPos.y = Mathf.Sin(_walkPhase) * 0.09f;
                }
            }

            if (_attackAnimTimer > 0f)
            {
                float norm = _attackAnimTimer / AttackLungeDuration;
                float impulse = Mathf.Sin(norm * Mathf.PI);
                localPos.z += impulse * 0.24f;
                localRot = Quaternion.Euler(impulse * 16f, 0f, 0f);
            }

            _visualPivot.localPosition = localPos;
            _visualPivot.localRotation = localRot;
            _visualPivot.localScale = localScale;
        }

        void ConfigureSilhouette(byte defId)
        {
            Transform p0 = _bodyRenderers[0].transform;
            Transform p1 = _bodyRenderers[1].transform;
            Transform p2 = _bodyRenderers[2].transform;
            Transform p3 = _bodyRenderers[3].transform;

            _basePadTransform.localScale = new Vector3(0.66f, 0.03f, 0.66f);
            _healthBarHeight = 1.35f;

            switch (defId)
            {
                case 0: // Footman: soldier torso + helmet + shield
                    p0.localPosition = new Vector3(0f, 0.34f, 0f); p0.localScale = new Vector3(0.36f, 0.44f, 0.28f);
                    p1.localPosition = new Vector3(0f, 0.68f, 0f); p1.localScale = new Vector3(0.28f, 0.28f, 0.28f);
                    p2.localPosition = new Vector3(-0.24f, 0.36f, 0.14f); p2.localScale = new Vector3(0.10f, 0.38f, 0.32f);
                    p3.localPosition = new Vector3(0.24f, 0.38f, 0.18f); p3.localScale = new Vector3(0.08f, 0.08f, 0.42f);
                    break;

                case 1: // Archer: slender ranger + hood + forward bow arc
                    p0.localPosition = new Vector3(0f, 0.35f, 0f); p0.localScale = new Vector3(0.28f, 0.46f, 0.24f);
                    p1.localPosition = new Vector3(0f, 0.70f, 0f); p1.localScale = new Vector3(0.25f, 0.26f, 0.25f);
                    p2.localPosition = new Vector3(0.20f, 0.40f, 0.22f); p2.localScale = new Vector3(0.06f, 0.50f, 0.12f);
                    p3.localPosition = new Vector3(-0.18f, 0.36f, -0.10f); p3.localScale = new Vector3(0.10f, 0.32f, 0.10f);
                    break;

                case 2: // Swarm: small nimble beast
                    _basePadTransform.localScale = new Vector3(0.46f, 0.03f, 0.46f);
                    p0.localPosition = new Vector3(0f, 0.20f, 0f); p0.localScale = new Vector3(0.28f, 0.20f, 0.36f);
                    p1.localPosition = new Vector3(0f, 0.34f, 0.16f); p1.localScale = new Vector3(0.20f, 0.18f, 0.20f);
                    p2.localPosition = new Vector3(-0.12f, 0.42f, 0.14f); p2.localScale = new Vector3(0.06f, 0.16f, 0.06f);
                    p3.localPosition = new Vector3(0.12f, 0.42f, 0.14f); p3.localScale = new Vector3(0.06f, 0.16f, 0.06f);
                    _healthBarHeight = 0.85f;
                    break;

                case 3: // Bulwark: heavy armored colossus + massive front shield
                    _basePadTransform.localScale = new Vector3(0.90f, 0.04f, 0.90f);
                    p0.localPosition = new Vector3(0f, 0.45f, -0.04f); p0.localScale = new Vector3(0.62f, 0.68f, 0.46f);
                    p1.localPosition = new Vector3(0f, 0.88f, -0.02f); p1.localScale = new Vector3(0.36f, 0.32f, 0.36f);
                    p2.localPosition = new Vector3(0f, 0.44f, 0.28f); p2.localScale = new Vector3(0.68f, 0.62f, 0.12f);
                    p3.localPosition = new Vector3(0.38f, 0.42f, 0f); p3.localScale = new Vector3(0.18f, 0.42f, 0.24f);
                    _healthBarHeight = 1.65f;
                    break;

                case 4: // Skyraider: sleek winged flyer
                    p0.localPosition = new Vector3(0f, 0.26f, 0f); p0.localScale = new Vector3(0.26f, 0.22f, 0.56f);
                    p1.localPosition = new Vector3(0f, 0.42f, 0.14f); p1.localScale = new Vector3(0.24f, 0.24f, 0.24f);
                    p2.localPosition = new Vector3(-0.42f, 0.28f, -0.04f); p2.localScale = new Vector3(0.56f, 0.06f, 0.26f);
                    p3.localPosition = new Vector3(0.42f, 0.28f, -0.04f); p3.localScale = new Vector3(0.56f, 0.06f, 0.26f);
                    _healthBarHeight = 1.05f;
                    break;

                case 5: // Mender: robed support with glowing halo crest
                    p0.localPosition = new Vector3(0f, 0.34f, 0f); p0.localScale = new Vector3(0.34f, 0.48f, 0.34f);
                    p1.localPosition = new Vector3(0f, 0.68f, 0f); p1.localScale = new Vector3(0.26f, 0.26f, 0.26f);
                    p2.localPosition = new Vector3(0f, 0.94f, 0f); p2.localScale = new Vector3(0.40f, 0.06f, 0.40f);
                    p3.localPosition = new Vector3(0.22f, 0.42f, 0.16f); p3.localScale = new Vector3(0.08f, 0.48f, 0.08f);
                    break;

                case 6: // Mortar: wheeled base + angled barrel
                    p0.localPosition = new Vector3(0f, 0.24f, -0.04f); p0.localScale = new Vector3(0.50f, 0.22f, 0.52f);
                    p1.localPosition = new Vector3(0f, 0.44f, 0.10f); p1.localScale = new Vector3(0.28f, 0.42f, 0.28f);
                    p2.localPosition = new Vector3(-0.30f, 0.18f, 0f); p2.localScale = new Vector3(0.10f, 0.28f, 0.44f);
                    p3.localPosition = new Vector3(0.30f, 0.18f, 0f); p3.localScale = new Vector3(0.10f, 0.28f, 0.44f);
                    break;

                case 7: // Warlord: giant champion + horned shoulders + axe
                default:
                    _basePadTransform.localScale = new Vector3(0.92f, 0.04f, 0.92f);
                    p0.localPosition = new Vector3(0f, 0.48f, 0f); p0.localScale = new Vector3(0.56f, 0.68f, 0.42f);
                    p1.localPosition = new Vector3(0f, 0.96f, 0f); p1.localScale = new Vector3(0.34f, 0.34f, 0.34f);
                    p2.localPosition = new Vector3(-0.38f, 0.64f, 0f); p2.localScale = new Vector3(0.22f, 0.26f, 0.34f);
                    p3.localPosition = new Vector3(0.38f, 0.54f, 0.24f); p3.localScale = new Vector3(0.10f, 0.52f, 0.42f);
                    _healthBarHeight = 1.75f;
                    break;
            }
        }

        void ApplyTeamColors(bool isHitFlash)
        {
            if (isHitFlash)
            {
                for (int i = 0; i < _bodyRenderers.Length; i++)
                {
                    MiniVisualMaterials.SetRendererColor(_bodyRenderers[i], _block, Color.white);
                }

                return;
            }

            Color primary = Color.Lerp(_baseTint, _teamColor, 0.38f);
            Color secondary = Color.Lerp(primary, Color.white, 0.22f);

            MiniVisualMaterials.SetRendererColor(_basePadRenderer, _block, _teamColor);
            MiniVisualMaterials.SetRendererColor(_bodyRenderers[0], _block, primary);
            MiniVisualMaterials.SetRendererColor(_bodyRenderers[1], _block, secondary);
            MiniVisualMaterials.SetRendererColor(_bodyRenderers[2], _block, _teamColor);
            MiniVisualMaterials.SetRendererColor(_bodyRenderers[3], _block, _defId == 5 ? new Color(0.3f, 0.95f, 0.65f) : secondary);
        }

        static void DestroyImmediateCollider(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }
        }
    }
}

using UnityEngine;

namespace Lanefront.Presentation
{
    public enum EffectBurstKind : byte
    {
        SpawnRing = 0,
        HitSpark = 1,
        SplashBlast = 2,
        HealBloom = 3,
        DeathPoof = 4,
        BaseImpact = 5,
        VictoryFirework = 6,
    }

    /// <summary>Pooled zero-allocation VFX burst wrapping mobile-optimized CFXR particle prefabs (with geometric fallback).</summary>
    public sealed class EffectBurstView : MonoBehaviour
    {
        const int ShardCount = 4;
        public static bool VisualsEnabled = false;

        static readonly string[] VfxResourcePaths =
        {
            "Vfx/Vfx_SpawnRing",
            "Vfx/Vfx_HitSpark",
            "Vfx/Vfx_SplashBlast",
            "Vfx/Vfx_HealBloom",
            "Vfx/Vfx_DeathPoof",
            "Vfx/Vfx_BaseImpact",
            "Vfx/Vfx_VictoryFirework",
        };

        static readonly GameObject[] CachedPrefabs = new GameObject[7];
        static readonly bool[] PrefabLookupDone = new bool[7];

        ParticleSystem[] _particleSystems;
        bool _usesCfxr;

        readonly Transform[] _shards = new Transform[ShardCount];
        readonly Renderer[] _shardRenderers = new Renderer[ShardCount];
        Transform _coreTransform;
        Renderer _coreRenderer;
        MaterialPropertyBlock _block;

        EffectBurstKind _kind;
        Color _baseColor;
        float _worldScale;
        float _radiusSim;
        float _duration;
        float _elapsed;
        bool _active;

        public EffectBurstKind Kind => _kind;
        public bool IsFinished => !_active;

        /// <summary>Builds a reusable pooled VFX burst instance for a specific burst archetype.</summary>
        public static EffectBurstView CreatePoolTemplate(Transform parent, EffectBurstKind kind = EffectBurstKind.HitSpark)
        {
            var root = new GameObject($"PooledEffectBurst_{kind}");
            root.transform.SetParent(parent, false);
            var view = root.AddComponent<EffectBurstView>();
            view._kind = kind;

            GameObject prefab = LoadPrefab(kind);
            if (prefab != null)
            {
                view.BuildFromCfxrPrefab(prefab, kind);
            }
            else
            {
                view.BuildFallbackGeometry();
            }

            root.SetActive(false);
            return view;
        }

        static GameObject LoadPrefab(EffectBurstKind kind)
        {
            int idx = (int)kind;
            if (idx < 0 || idx >= CachedPrefabs.Length)
            {
                return null;
            }

            if (!PrefabLookupDone[idx])
            {
                PrefabLookupDone[idx] = true;
                CachedPrefabs[idx] = Resources.Load<GameObject>(VfxResourcePaths[idx]);
            }

            return CachedPrefabs[idx];
        }

        void BuildFromCfxrPrefab(GameObject prefab, EffectBurstKind kind)
        {
            _usesCfxr = true;
            GameObject instance = Instantiate(prefab, transform, false);
            instance.name = "CFXR_Instance";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            // Ensure dynamic point lights remain disabled for mobile ARCore performance
            Light[] lights = instance.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                lights[i].enabled = false;
            }

            float speedMult = kind == EffectBurstKind.VictoryFirework ? 1.15f : 1.55f;
            _particleSystems = instance.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < _particleSystems.Length; i++)
            {
                ParticleSystem.MainModule main = _particleSystems[i].main;
                main.playOnAwake = false;
                main.stopAction = ParticleSystemStopAction.None;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.simulationSpeed = Mathf.Max(main.simulationSpeed, speedMult);
            }
        }

        void BuildFallbackGeometry()
        {
            _usesCfxr = false;
            _block = new MaterialPropertyBlock();
            Material transparent = MiniVisualMaterials.GetSharedTransparent();

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            core.name = "BurstCore";
            DestroyCollider(core);
            core.transform.SetParent(transform, false);
            core.transform.localRotation = Quaternion.identity;
            _coreTransform = core.transform;
            _coreRenderer = core.GetComponent<MeshRenderer>();
            _coreRenderer.sharedMaterial = transparent;
            _coreRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            for (int i = 0; i < ShardCount; i++)
            {
                GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                shard.name = $"Shard_{i}";
                DestroyCollider(shard);
                shard.transform.SetParent(transform, false);
                _shards[i] = shard.transform;
                Renderer sr = shard.GetComponent<MeshRenderer>();
                sr.sharedMaterial = transparent;
                sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _shardRenderers[i] = sr;
            }
        }

        /// <summary>Triggers this pooled burst in world space without allocating memory.</summary>
        public void Trigger(EffectBurstKind kind, Vector3 worldPos, Color color, float renderScale, float radiusSim = 1.0f)
        {
            _kind = kind;
            _baseColor = color;
            _worldScale = Mathf.Max(0.01f, renderScale);
            _radiusSim = Mathf.Max(0.35f, radiusSim);
            _elapsed = 0f;
            _active = true;

            _duration = kind switch
            {
                EffectBurstKind.SplashBlast => 0.42f,
                EffectBurstKind.VictoryFirework => 0.72f,
                EffectBurstKind.BaseImpact => 0.44f,
                EffectBurstKind.SpawnRing => 0.36f,
                EffectBurstKind.HealBloom => 0.40f,
                EffectBurstKind.DeathPoof => 0.36f,
                _ => 0.28f,
            };

            transform.position = worldPos;
            transform.rotation = Quaternion.identity;

            if (!VisualsEnabled)
            {
                gameObject.SetActive(false);
                return;
            }

            if (_usesCfxr)
            {
                float cfxrSize = kind switch
                {
                    EffectBurstKind.SplashBlast => 0.13f * _radiusSim,
                    EffectBurstKind.BaseImpact => 0.16f * _radiusSim,
                    EffectBurstKind.VictoryFirework => 0.36f,
                    EffectBurstKind.SpawnRing => 0.18f * _radiusSim,
                    EffectBurstKind.HealBloom => 0.19f,
                    EffectBurstKind.DeathPoof => 0.18f,
                    _ => 0.14f,
                };
                float s = _worldScale * cfxrSize;
                transform.localScale = new Vector3(s, s, s);
                gameObject.SetActive(true);
                ReplayCfxrParticles();
            }
            else
            {
                transform.localScale = Vector3.one;
                StepVisual(0f);
                gameObject.SetActive(true);
            }
        }

        /// <summary>Immediately stops particle emission cleanly when returning early to pool.</summary>
        public void StopAndClear()
        {
            _active = false;
            if (_usesCfxr && _particleSystems != null)
            {
                for (int i = 0; i < _particleSystems.Length; i++)
                {
                    _particleSystems[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
        }

        void ReplayCfxrParticles()
        {
            if (_particleSystems == null)
            {
                return;
            }

            for (int i = 0; i < _particleSystems.Length; i++)
            {
                ParticleSystem ps = _particleSystems[i];
                ps.Clear(false);
                ps.Play(false);
            }
        }

        /// <summary>Advances burst lifetime (and primitive animation if using fallback) with zero allocations.</summary>
        public void StepVisual(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            _elapsed += deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);

            if (VisualsEnabled && !_usesCfxr)
            {
                StepFallbackGeometry(t);
            }

            if (t >= 1f && deltaTime > 0f)
            {
                StopAndClear();
                gameObject.SetActive(false);
            }
        }

        void StepFallbackGeometry(float t)
        {
            float easeOut = 1f - (1f - t) * (1f - t);
            float alphaFade = (1f - t) * (1f - t);

            Color c = _baseColor;
            c.a = Mathf.Clamp01(_baseColor.a * alphaFade);

            switch (_kind)
            {
                case EffectBurstKind.SpawnRing:
                {
                    float ringXZ = Mathf.Lerp(0.28f, 1.05f, easeOut) * _worldScale * _radiusSim;
                    float colY = Mathf.Lerp(0.85f, 0.04f, easeOut) * _worldScale;
                    _coreTransform.localScale = new Vector3(ringXZ, colY, ringXZ);
                    _coreTransform.localPosition = new Vector3(0f, colY * 0.5f, 0f);
                    UpdateShards(easeOut, spreadSim: 0.75f * _radiusSim, heightSim: 0.8f, shardSize: 0.12f, c);
                    break;
                }

                case EffectBurstKind.SplashBlast:
                case EffectBurstKind.BaseImpact:
                {
                    float blastXZ = Mathf.Lerp(0.35f, 1.95f * _radiusSim, easeOut) * _worldScale;
                    float blastY = Mathf.Lerp(0.45f, 0.05f, t) * _worldScale;
                    _coreTransform.localScale = new Vector3(blastXZ, blastY, blastXZ);
                    _coreTransform.localPosition = new Vector3(0f, blastY * 0.6f, 0f);
                    UpdateShards(easeOut, spreadSim: 1.45f * _radiusSim, heightSim: 1.55f, shardSize: 0.18f, c);
                    break;
                }

                case EffectBurstKind.HealBloom:
                {
                    float haloXZ = Mathf.Lerp(0.32f, 1.25f, easeOut) * _worldScale;
                    float haloY = Mathf.Lerp(0.08f, 0.72f, easeOut) * _worldScale;
                    _coreTransform.localScale = new Vector3(haloXZ, 0.06f * _worldScale, haloXZ);
                    _coreTransform.localPosition = new Vector3(0f, haloY, 0f);
                    UpdateShards(easeOut, spreadSim: 0.55f, heightSim: 1.25f, shardSize: 0.11f, c);
                    break;
                }

                case EffectBurstKind.VictoryFirework:
                {
                    float burstXZ = Mathf.Lerp(0.4f, 2.2f, easeOut) * _worldScale;
                    _coreTransform.localScale = new Vector3(burstXZ, 0.12f * _worldScale, burstXZ);
                    _coreTransform.localPosition = new Vector3(0f, 0.4f * _worldScale, 0f);
                    UpdateShards(easeOut, spreadSim: 1.85f, heightSim: 2.6f, shardSize: 0.22f, c);
                    break;
                }

                case EffectBurstKind.DeathPoof:
                {
                    float poofXZ = Mathf.Lerp(0.28f, 1.15f, easeOut) * _worldScale;
                    _coreTransform.localScale = new Vector3(poofXZ, 0.12f * _worldScale, poofXZ);
                    _coreTransform.localPosition = new Vector3(0f, 0.16f * _worldScale, 0f);
                    UpdateShards(easeOut, spreadSim: 0.95f, heightSim: 1.05f, shardSize: 0.14f, c);
                    break;
                }

                case EffectBurstKind.HitSpark:
                default:
                {
                    float sparkXZ = Mathf.Lerp(0.22f, 0.62f, easeOut) * _worldScale;
                    _coreTransform.localScale = new Vector3(sparkXZ, 0.08f * _worldScale, sparkXZ);
                    _coreTransform.localPosition = Vector3.zero;
                    UpdateShards(easeOut, spreadSim: 0.65f, heightSim: 0.65f, shardSize: 0.10f, c);
                    break;
                }
            }

            MiniVisualMaterials.SetRendererColor(_coreRenderer, _block, c);
        }

        void UpdateShards(float t, float spreadSim, float heightSim, float shardSize, Color color)
        {
            float arcY = Mathf.Sin(t * Mathf.PI) * heightSim * _worldScale;
            float radial = t * spreadSim * _worldScale;
            float s = Mathf.Max(0.02f, shardSize * (1f - t * 0.65f) * _worldScale);

            for (int i = 0; i < ShardCount; i++)
            {
                float dx = (i & 1) == 0 ? (i == 0 ? 1f : -1f) : 0f;
                float dz = (i & 1) == 1 ? (i == 1 ? 1f : -1f) : 0f;
                // Diagonal 45-deg pattern for clean radial symmetry
                float diagX = (dx - dz) * 0.7071f;
                float diagZ = (dx + dz) * 0.7071f;

                _shards[i].localPosition = new Vector3(diagX * radial, arcY + 0.08f * _worldScale, diagZ * radial);
                _shards[i].localRotation = Quaternion.Euler(t * 220f, i * 90f + t * 140f, t * 180f);
                _shards[i].localScale = new Vector3(s, s, s);
                MiniVisualMaterials.SetRendererColor(_shardRenderers[i], _block, color);
            }
        }

        static void DestroyCollider(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(col);
            }
            else
            {
                DestroyImmediate(col);
            }
        }
    }
}

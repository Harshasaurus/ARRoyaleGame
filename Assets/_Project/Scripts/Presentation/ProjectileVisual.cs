using UnityEngine;

namespace Lanefront.Presentation
{
    public enum ProjectileKind : byte
    {
        Bolt = 0,
        Splash = 1,
        Heal = 2,
    }

    /// <summary>Pooled cosmetic projectile or heal orb with velocity-tangent orientation and impact metadata.</summary>
    public sealed class ProjectileVisual : MonoBehaviour
    {
        Renderer _renderer;
        MaterialPropertyBlock _block;
        Vector3 _start;
        Vector3 _end;
        Color _color;
        float _duration;
        float _elapsed;
        float _arcHeight;
        float _worldScale;
        float _impactRadiusSim;
        bool _active;

        public ProjectileKind Kind { get; private set; }
        public Vector3 EndPosition => _end;
        public Color ProjectileColor => _color;
        public float WorldScale => _worldScale;
        public float ImpactRadiusSim => _impactRadiusSim;
        public bool TargetIsTower { get; private set; }
        public bool TriggerVfxOnArrival { get; private set; }
        public bool IsFireballSpell { get; private set; }
        public byte CasterSlot { get; private set; }
        public bool IsFinished => !_active;

        /// <summary>Creates a pooled projectile shell template.</summary>
        public static ProjectileVisual CreatePoolTemplate(Transform parent)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "PooledProjectile";
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            go.transform.SetParent(parent, false);
            var pv = go.AddComponent<ProjectileVisual>();
            pv._block = new MaterialPropertyBlock();
            pv._renderer = go.GetComponent<MeshRenderer>();
            pv._renderer.sharedMaterial = MiniVisualMaterials.GetSharedUnlit();
            go.SetActive(false);
            return pv;
        }

        /// <summary>Launches the projectile visually between two world points with elongated directional scaling.</summary>
        public void Launch(
            Vector3 start,
            Vector3 end,
            Color color,
            float worldScale,
            float duration,
            float arcHeight,
            ProjectileKind kind = ProjectileKind.Bolt,
            float impactRadiusSim = 0.8f,
            bool targetIsTower = false,
            bool triggerVfxOnArrival = false,
            bool isFireballSpell = false,
            byte casterSlot = 0)
        {
            _start = start;
            _end = end;
            _color = color;
            _worldScale = Mathf.Max(0.01f, worldScale);
            _duration = Mathf.Max(0.06f, duration);
            _elapsed = 0f;
            _arcHeight = arcHeight * _worldScale;
            Kind = kind;
            _impactRadiusSim = impactRadiusSim;
            TargetIsTower = targetIsTower;
            TriggerVfxOnArrival = triggerVfxOnArrival;
            IsFireballSpell = isFireballSpell;
            CasterSlot = casterSlot;
            _active = true;

            transform.position = start;
            transform.localScale = kind == ProjectileKind.Splash
                ? Vector3.one * (0.38f * _worldScale)
                : new Vector3(0.20f * _worldScale, 0.20f * _worldScale, 0.44f * _worldScale);

            Vector3 dir = end - start;
            if (dir.sqrMagnitude > 1e-5f)
            {
                transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }

            MiniVisualMaterials.SetRendererColor(_renderer, _block, color);
            gameObject.SetActive(true);
        }

        /// <summary>Advances the visual arc, aligns along instantaneous velocity tangent, and marks IsFinished on arrival.</summary>
        public void StepVisual(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            Vector3 prevPos = transform.position;
            _elapsed += deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);
            Vector3 pos = Vector3.Lerp(_start, _end, t);
            if (_arcHeight > 0f)
            {
                pos.y += Mathf.Sin(t * Mathf.PI) * _arcHeight;
            }

            Vector3 delta = pos - prevPos;
            if (delta.sqrMagnitude > 1e-7f && Kind != ProjectileKind.Splash)
            {
                transform.rotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
            }
            else if (Kind == ProjectileKind.Splash)
            {
                transform.Rotate(360f * deltaTime, 240f * deltaTime, 0f, Space.Self);
            }

            transform.position = pos;
            if (t >= 1f)
            {
                _active = false;
                gameObject.SetActive(false);
            }
        }
    }
}

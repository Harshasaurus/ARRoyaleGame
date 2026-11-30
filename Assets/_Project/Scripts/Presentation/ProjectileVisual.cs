using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Pooled cosmetic projectile or heal orb driven strictly by simulation attack/heal events.</summary>
    public sealed class ProjectileVisual : MonoBehaviour
    {
        Renderer _renderer;
        MaterialPropertyBlock _block;
        Vector3 _start;
        Vector3 _end;
        float _duration;
        float _elapsed;
        float _arcHeight;
        bool _active;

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

        /// <summary>Launches the projectile visually between two world points.</summary>
        public void Launch(Vector3 start, Vector3 end, Color color, float worldScale, float duration, float arcHeight)
        {
            _start = start;
            _end = end;
            _duration = Mathf.Max(0.06f, duration);
            _elapsed = 0f;
            _arcHeight = arcHeight * worldScale;
            _active = true;

            transform.position = start;
            transform.localScale = Vector3.one * (0.28f * worldScale);
            MiniVisualMaterials.SetRendererColor(_renderer, _block, color);
            gameObject.SetActive(true);
        }

        /// <summary>Advances the visual arc and marks IsFinished once complete.</summary>
        public void StepVisual(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            _elapsed += deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);
            Vector3 pos = Vector3.Lerp(_start, _end, t);
            if (_arcHeight > 0f)
            {
                pos.y += Mathf.Sin(t * Mathf.PI) * _arcHeight;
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

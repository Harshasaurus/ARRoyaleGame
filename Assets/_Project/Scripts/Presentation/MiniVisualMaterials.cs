using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Shared URP Lit / Unlit material helpers and PropertyBlock color IDs keeping SRP Batcher happy.</summary>
    public static class MiniVisualMaterials
    {
        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        public static readonly int ColorId = Shader.PropertyToID("_Color");

        static Material _sharedOpaqueLit;
        static Material _sharedGrassLit;
        static Material _sharedUnlit;
        static Material _sharedTransparent;

        public static readonly Color TeamAColor = new Color(0.180f, 0.490f, 1.000f, 1f); // #2E7DFF
        public static readonly Color TeamBColor = new Color(0.910f, 0.271f, 0.235f, 1f); // #E8453C
        public static readonly Color WoodColor = new Color(0.585f, 0.376f, 0.204f, 1f);  // #956034
        public static readonly Color StoneColor = new Color(0.765f, 0.725f, 0.635f, 1f); // #C3B9A2
        public static readonly Color GrassColor = new Color(0.478f, 0.745f, 0.286f, 1f); // #7ABE49
        public static readonly Color RiverColor = new Color(0.212f, 0.745f, 0.902f, 1f); // #36BEE6

        /// <summary>Returns shared GPU-instanced URP Lit material without duplicating materials per object.</summary>
        public static Material GetSharedOpaqueLit()
        {
            if (_sharedOpaqueLit != null)
            {
                return _sharedOpaqueLit;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            _sharedOpaqueLit = new Material(shader)
            {
                name = "Shared_MiniatureLit_Opaque",
                enableInstancing = true
            };
            _sharedOpaqueLit.SetFloat("_Smoothness", 0.28f);
            return _sharedOpaqueLit;
        }

        /// <summary>Returns shared checkered turf URP Lit material giving tabletop arenas mowed Clash-style grid squares.</summary>
        public static Material GetSharedCheckeredGrassLit()
        {
            if (_sharedGrassLit != null)
            {
                return _sharedGrassLit;
            }

            Material baseMat = GetSharedOpaqueLit();
            _sharedGrassLit = new Material(baseMat)
            {
                name = "Shared_MiniatureLit_CheckeredGrass",
                enableInstancing = true
            };

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            };
            Color32 lightTile = new Color32(255, 255, 255, 255);
            Color32 darkTile = new Color32(216, 224, 212, 255);
            tex.SetPixels32(new[] { lightTile, darkTile, darkTile, lightTile });
            tex.Apply(false, true);

            _sharedGrassLit.mainTexture = tex;
            _sharedGrassLit.mainTextureScale = new Vector2(5f, 8f);
            if (_sharedGrassLit.HasProperty("_BaseMap"))
            {
                _sharedGrassLit.SetTexture("_BaseMap", tex);
                _sharedGrassLit.SetTextureScale("_BaseMap", new Vector2(5f, 8f));
            }
            return _sharedGrassLit;
        }

        /// <summary>Returns shared URP Unlit material suitable for crisp UI quads and health bars.</summary>
        public static Material GetSharedUnlit()
        {
            if (_sharedUnlit != null)
            {
                return _sharedUnlit;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            _sharedUnlit = new Material(shader)
            {
                name = "Shared_Miniature_Unlit",
                enableInstancing = true
            };
            return _sharedUnlit;
        }

        /// <summary>Returns shared transparent URP Unlit material for zone highlights and ghost previews.</summary>
        public static Material GetSharedTransparent()
        {
            if (_sharedTransparent != null)
            {
                return _sharedTransparent;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            _sharedTransparent = new Material(shader)
            {
                name = "Shared_Miniature_Transparent",
                enableInstancing = true
            };
            _sharedTransparent.SetFloat("_Surface", 1f);
            _sharedTransparent.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _sharedTransparent.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _sharedTransparent.SetInt("_ZWrite", 0);
            _sharedTransparent.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _sharedTransparent.renderQueue = 3000;
            return _sharedTransparent;
        }

        /// <summary>Applies color via PropertyBlock without allocating a new material instance.</summary>
        public static void SetRendererColor(Renderer r, MaterialPropertyBlock block, Color color)
        {
            if (r == null)
            {
                return;
            }

            r.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            block.SetColor(ColorId, color);
            r.SetPropertyBlock(block);
        }
    }
}

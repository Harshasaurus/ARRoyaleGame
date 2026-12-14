using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Lanefront.App.Editor
{
    /// <summary>Auto-imports generated Chibi Toybox UI icons, backgrounds, and 9-slice primitives with exact sprite borders.</summary>
    public sealed class ARRoyaleSpriteImporter : AssetPostprocessor
    {
        const string UiSpritesRoot = "Assets/UI/Sprites/";

        // Vector4(left, bottom, right, top) matching Tools/prepare_ui_assets.py pixel padding
        static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
        {
            { "panel_cream_9slice", new Vector4(44f, 52f, 44f, 44f) },
            { "slot_inset_9slice", new Vector4(34f, 34f, 34f, 34f) },
            { "ticket_dashed_9slice", new Vector4(36f, 36f, 36f, 36f) },
            { "btn_blue_9slice", new Vector4(42f, 52f, 42f, 42f) },
            { "btn_green_9slice", new Vector4(42f, 52f, 42f, 42f) },
            { "btn_gold_9slice", new Vector4(42f, 52f, 42f, 42f) },
            { "btn_cream_9slice", new Vector4(42f, 50f, 42f, 42f) },
            { "btn_red_9slice", new Vector4(42f, 52f, 42f, 42f) },
            { "ribbon_red_9slice", new Vector4(110f, 26f, 110f, 26f) },
            { "ribbon_blue_9slice", new Vector4(110f, 26f, 110f, 26f) },
            { "pill_track_9slice", new Vector4(41f, 22f, 41f, 22f) },
            { "pill_badge_9slice", new Vector4(41f, 22f, 41f, 22f) },
            { "slider_fill_blue_9slice", new Vector4(30f, 14f, 30f, 14f) },
            { "elixir_pip", new Vector4(20f, 20f, 20f, 20f) },
            { "elixir_pip_candy", new Vector4(24f, 26f, 24f, 24f) },
            { "elixir_track_9slice", new Vector4(26f, 18f, 26f, 18f) },
            { "hp_bar_fill", new Vector4(41f, 22f, 41f, 22f) },
            { "scoreboard_silver_9slice", new Vector4(36f, 36f, 36f, 36f) },
        };

        void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath) || !assetPath.Replace('\\', '/').StartsWith(UiSpritesRoot))
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.sRGBTexture = true;

            string key = Path.GetFileNameWithoutExtension(assetPath);
            if (Borders.TryGetValue(key, out Vector4 border))
            {
                importer.spriteBorder = border;
            }
        }

        [MenuItem("ARRoyale/UI/Verify Phase 1 Assets")]
        public static void VerifyAssetsMenu()
        {
            VerifyAssetsCore(exitWhenDone: false);
        }

        /// <summary>Headless Unity CLI verification entrypoint for Phase 1 UI assets.</summary>
        public static void VerifyAssetsBatch()
        {
            VerifyAssetsCore(exitWhenDone: true);
        }

        static void VerifyAssetsCore(bool exitWhenDone)
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            int iconCount = AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/UI/Sprites/Icons" }).Length;
            int primCount = AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/UI/Sprites/Primitives" }).Length;
            Sprite bg = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/Backgrounds/bg_kingdom.png");
            Sprite panel = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/Primitives/panel_cream_9slice.png");

            bool ok = bg != null && iconCount >= 32 && primCount >= 15 && panel != null && panel.border.x > 0f;
            Debug.Log($"[ARRoyaleSpriteImporter] bg={(bg != null)}, icons={iconCount}, primitives={primCount}, panelBorder={(panel != null ? panel.border.ToString() : "null")}");

            if (exitWhenDone)
            {
                EditorApplication.Exit(ok ? 0 : 1);
            }
        }
    }
}

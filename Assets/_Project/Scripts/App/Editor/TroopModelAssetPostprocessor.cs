using UnityEditor;
using UnityEngine;

namespace Lanefront.App.Editor
{
    /// <summary>Configures mobile-optimized Generic rigs, animation looping, and 256x256 palette textures for KayKit troops.</summary>
    public sealed class TroopModelAssetPostprocessor : AssetPostprocessor
    {
        const string TroopFolderPrefix = "Assets/_Project/Resources/TroopModels/";
        const string AnimFolderPrefix = "Assets/_Project/Art/Troops/Animations/";
        const string TextureFolderPrefix = "Assets/_Project/Resources/TroopTextures/";
        const string ArenaFolderPrefix = "Assets/_Project/Resources/Arena/";

        void OnPreprocessModel()
        {
            if (assetPath == null)
            {
                return;
            }

            ModelImporter importer = assetImporter as ModelImporter;
            if (importer == null)
            {
                return;
            }

            if (assetPath.StartsWith(TroopFolderPrefix))
            {
                bool isMortarStatic = assetPath.Contains("Troop_6_Mortar");
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.isReadable = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.importBlendShapes = false;
                importer.importVisibility = false;
                importer.meshCompression = ModelImporterMeshCompression.Medium;
                importer.importAnimation = false;

                if (isMortarStatic)
                {
                    importer.animationType = ModelImporterAnimationType.None;
                    importer.useFileScale = false;
                }
                else
                {
                    importer.animationType = ModelImporterAnimationType.Generic;
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                }
            }
            else if (assetPath.StartsWith(AnimFolderPrefix))
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.isReadable = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.importBlendShapes = false;
                importer.importVisibility = false;
                importer.meshCompression = ModelImporterMeshCompression.Medium;
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                importer.animationCompression = ModelImporterAnimationCompression.Optimal;
            }
            else if (assetPath.StartsWith(ArenaFolderPrefix))
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                // Keep readable so ArenaBoardView combines static tiles/props into <5 GPU draw calls across platforms, then discards temp instances.
                importer.isReadable = true;
                importer.importCameras = false;
                importer.importLights = false;
                importer.importBlendShapes = false;
                importer.importVisibility = false;
                importer.meshCompression = ModelImporterMeshCompression.Medium;
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
            }
        }

        void OnPreprocessAnimation()
        {
            if (assetPath == null || !assetPath.StartsWith(AnimFolderPrefix))
            {
                return;
            }

            ModelImporter importer = assetImporter as ModelImporter;
            if (importer == null)
            {
                return;
            }

            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0)
            {
                return;
            }

            for (int i = 0; i < clips.Length; i++)
            {
                string n = clips[i].name;
                bool shouldLoop = n.Contains("Idle")
                                  || n.Contains("Running")
                                  || n.Contains("Walking")
                                  || n.Contains("Loop");
                clips[i].loopTime = shouldLoop;
                clips[i].lockRootRotation = true;
                clips[i].lockRootHeightY = true;
                clips[i].lockRootPositionXZ = true;
                clips[i].keepOriginalOrientation = true;
                clips[i].keepOriginalPositionY = true;
                clips[i].keepOriginalPositionXZ = true;
            }

            importer.clipAnimations = clips;
        }

        void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            if (assetPath == null || !assetPath.StartsWith(AnimFolderPrefix) || clip == null)
            {
                return;
            }

            // Strip any scale curves from custom Blender animation FBXs (e.g. 100x cm scale) so UnitModelBuilder controls troop size cleanly.
            if (!assetPath.Contains("Skyraider_Flight"))
            {
                return;
            }

            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
            for (int i = 0; i < bindings.Length; i++)
            {
                EditorCurveBinding b = bindings[i];
                if (b.propertyName != null && b.propertyName.StartsWith("m_LocalScale", System.StringComparison.Ordinal))
                {
                    AnimationUtility.SetEditorCurve(clip, b, null);
                }
            }
        }

        void OnPreprocessTexture()
        {
            if (assetPath == null)
            {
                return;
            }

            bool isTroopTex = assetPath.StartsWith(TextureFolderPrefix);
            bool isArenaTex = assetPath.StartsWith(ArenaFolderPrefix);
            if (!isTroopTex && !isArenaTex)
            {
                return;
            }

            TextureImporter ti = assetImporter as TextureImporter;
            if (ti == null)
            {
                return;
            }

            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = isArenaTex ? 512 : 256;
            ti.textureCompression = TextureImporterCompression.Compressed;
        }
    }
}

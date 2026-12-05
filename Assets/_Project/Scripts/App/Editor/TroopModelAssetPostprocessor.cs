using UnityEditor;

namespace Lanefront.App.Editor
{
    /// <summary>Keeps procedural Clash-style Blender troop FBX imports lightweight and material-free so runtime uses MiniVisualMaterials + MaterialPropertyBlock.</summary>
    public sealed class TroopModelAssetPostprocessor : AssetPostprocessor
    {
        const string TroopFolderPrefix = "Assets/_Project/Resources/TroopModels/";

        void OnPreprocessModel()
        {
            if (assetPath == null || !assetPath.StartsWith(TroopFolderPrefix))
            {
                return;
            }

            ModelImporter importer = assetImporter as ModelImporter;
            if (importer == null)
            {
                return;
            }

            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.isReadable = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
        }
    }
}

using System;
using UnityEditor;
using UnityEngine;

namespace NH44.Editor
{
    /// <summary>
    /// Enforces NH44 technical import standards for models and textures imported from Blender.
    /// Does not overwrite manually customized prefabs.
    /// </summary>
    public sealed class Nh44AssetPostprocessor : AssetPostprocessor
    {
        private const int DefaultMaxTextureSize = 2048;

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Art/", StringComparison.OrdinalIgnoreCase))
                return;

            var importer = assetImporter as ModelImporter;
            if (importer == null) return;

            importer.globalScale = 1.0f;
            importer.useFileUnits = true;
            importer.importBlendShapes = true;
            importer.importVisibility = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.isReadable = assetPath.Contains("_ReadWrite", StringComparison.OrdinalIgnoreCase);
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.addCollider = assetPath.Contains("_Col", StringComparison.OrdinalIgnoreCase);
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Art/", StringComparison.OrdinalIgnoreCase))
                return;

            var importer = assetImporter as TextureImporter;
            if (importer == null) return;

            if (importer.maxTextureSize > DefaultMaxTextureSize)
                importer.maxTextureSize = DefaultMaxTextureSize;

            if (assetPath.EndsWith("_N.png", StringComparison.OrdinalIgnoreCase) ||
                assetPath.EndsWith("_Normal.png", StringComparison.OrdinalIgnoreCase))
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
            }
            else if (assetPath.EndsWith("_ORM.png", StringComparison.OrdinalIgnoreCase) ||
                     assetPath.EndsWith("_AO.png", StringComparison.OrdinalIgnoreCase) ||
                     assetPath.EndsWith("_Rough.png", StringComparison.OrdinalIgnoreCase) ||
                     assetPath.EndsWith("_Metal.png", StringComparison.OrdinalIgnoreCase))
            {
                importer.sRGBTexture = false;
            }
        }
    }
}

using System.IO;
using UnityEditor;
using UnityEngine;

namespace ContinentGuardian.Editor
{
    public sealed class GuardianSceneArtImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/GuardianSceneArt/")) return;
            TextureImporter importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.isReadable = true;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 4096;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
        }

        [MenuItem("Tools/Continent Guardian/Validate Scene Art")]
        public static void Validate()
        {
            foreach (string name in GuardianSceneArt.RequiredAssets)
            {
                string path = "Assets/Resources/GuardianSceneArt/" + name + ".png";
                if (!File.Exists(path)) throw new System.InvalidOperationException("Missing scene art: " + path);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (texture == null || importer == null || !importer.isReadable || importer.mipmapEnabled)
                    throw new System.InvalidOperationException("Invalid scene art import: " + path);
            }
            Debug.Log("[Continent Guardian] Scene art: all 10 source layers validated.");
        }
    }
}

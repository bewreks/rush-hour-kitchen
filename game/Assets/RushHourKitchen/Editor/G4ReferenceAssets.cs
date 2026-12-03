using System;
using UnityEditor;
using UnityEngine;

namespace RHK.Editor
{
    public static class G4ReferenceAssets
    {
        [MenuItem("Rush Hour Kitchen/G4/Import approved UI reference art")]
        public static void Configure()
        {
            AssetDatabase.Refresh();
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/RushHourKitchen/UI/Resources/UIReference" });
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.isReadable = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }
            if (guids.Length != 10) throw new InvalidOperationException("Expected exactly ten approved UI reference textures.");
            Debug.Log("G4_REFERENCE_ART_READY " + guids.Length);
        }
    }
}

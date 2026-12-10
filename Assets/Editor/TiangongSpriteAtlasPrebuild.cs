using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace Tiangong.Editor
{
    /// <summary>
    /// Prebuild SpriteAtlas V2 pipeline (strictly separating SpriteAtlasAsset editor authoring from runtime SpriteAtlas):
    /// - Forces EditorSettings.spritePackerMode = SpriteAtlasV2 and verifies read-back != Disabled.
    /// - Packs Assets/Art/runtime and Assets/Art/design-kit into included SpriteAtlasV2 assets for draw-call batching.
    /// </summary>
    public sealed class TiangongSpriteAtlasPrebuild : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            EnsureAtlases();
        }

        public static void EnsureAtlases()
        {
            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;
            var actualMode = EditorSettings.spritePackerMode;
            if (actualMode == SpritePackerMode.Disabled)
            {
                Debug.LogWarning("[SpriteAtlas] EditorSettings.spritePackerMode read back as Disabled.");
                return;
            }

            BuildFolderAtlas("Assets/Art/runtime", "Assets/Atlases/TiangongRuntime.spriteatlasv2");
            BuildFolderAtlas("Assets/Art/design-kit", "Assets/Atlases/TiangongDesignKit.spriteatlasv2");
            AssetDatabase.SaveAssets();
            Debug.Log($"[SpriteAtlas] Verified SpritePackerMode={actualMode} and built runtime/UI atlases.");
        }

        private static void BuildFolderAtlas(string spriteFolder, string atlasPath)
        {
            if (!AssetDatabase.IsValidFolder(spriteFolder)) return;

            string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { spriteFolder });
            var sprites = new List<Object>(guids.Length);
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!path.StartsWith("Assets/") || path.Contains("/Packages/")) continue;
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sp != null) sprites.Add(sp);
            }
            if (sprites.Count == 0) return;

            string dir = Path.GetDirectoryName(atlasPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            SpriteAtlasAsset atlasAsset = null;
            if (File.Exists(atlasPath))
            {
                atlasAsset = SpriteAtlasAsset.Load(atlasPath);
                var existingAtlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
                if (atlasAsset != null && existingAtlas != null)
                {
                    var oldPackables = existingAtlas.GetPackables();
                    if (oldPackables != null && oldPackables.Length > 0)
                    {
                        atlasAsset.Remove(oldPackables);
                    }
                }
            }
            if (atlasAsset == null)
            {
                atlasAsset = new SpriteAtlasAsset();
            }

            atlasAsset.Add(sprites.ToArray());
            SpriteAtlasAsset.Save(atlasAsset, atlasPath);
            AssetDatabase.ImportAsset(atlasPath);

            var importer = AssetImporter.GetAtPath(atlasPath) as SpriteAtlasImporter;
            if (importer == null) return;

            importer.includeInBuild = true;
            var tex = importer.textureSettings;
            tex.filterMode = FilterMode.Bilinear;
            tex.generateMipMaps = false;
            importer.textureSettings = tex;

            var pack = importer.packingSettings;
            pack.padding = 2;
            pack.enableTightPacking = false;
            pack.enableRotation = false;
            pack.enableAlphaDilation = false;
            importer.packingSettings = pack;

            importer.SetPlatformSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 2048,
                format = TextureImporterFormat.ASTC_6x6
            });
            importer.SetPlatformSettings(new TextureImporterPlatformSettings
            {
                name = "iPhone",
                overridden = true,
                maxTextureSize = 2048,
                format = TextureImporterFormat.ASTC_6x6
            });
            importer.SetPlatformSettings(new TextureImporterPlatformSettings
            {
                name = "WebGL",
                overridden = true,
                maxTextureSize = 2048,
                compressionQuality = 50
            });
            importer.SaveAndReimport();
        }
    }
}

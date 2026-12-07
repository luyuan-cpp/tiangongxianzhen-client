using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Tiangong.Editor
{
    /// <summary>
    /// Automatic Unity importer for Assets/Art/:
    /// - Sets Sprite import mode with exact 9-slice borders from design-kit-handoff (Left, Bottom, Right, Top).
    /// - Configures ASTC mobile & WebGL compression profiles for optimal minigame memory footprint.
    /// </summary>
    public sealed class TiangongArtAssetPostprocessor : AssetPostprocessor
    {
        // Exact pixel borders (Left, Bottom, Right, Top) from art/design-kit/DESIGN_KIT_SPEC.md
        private static readonly Dictionary<string, Vector4> DesignKitNineSliceBorders = new Dictionary<string, Vector4>
        {
            { "window_frame.png", new Vector4(97, 74, 97, 99) },
            { "button_primary.png", new Vector4(66, 30, 66, 30) },
            { "button_primary-over.png", new Vector4(66, 30, 66, 30) },
            { "button_primary-down.png", new Vector4(66, 30, 66, 30) },
            { "button_primary-disabled.png", new Vector4(66, 30, 66, 30) },
            { "button_secondary.png", new Vector4(30, 27, 30, 27) },
            { "button_secondary-over.png", new Vector4(30, 27, 30, 27) },
            { "button_secondary-down.png", new Vector4(30, 27, 30, 27) },
            { "button_secondary-disabled.png", new Vector4(30, 27, 30, 27) },
            { "stat_field.png", new Vector4(12, 12, 12, 12) },
            { "stat_field-over.png", new Vector4(12, 12, 12, 12) },
            { "stat_field-down.png", new Vector4(12, 12, 12, 12) },
            { "stat_field-disabled.png", new Vector4(12, 12, 12, 12) },
            { "tab_horizontal.png", new Vector4(27, 24, 27, 24) },
            { "tab_horizontal-over.png", new Vector4(27, 24, 27, 24) },
            { "tab_horizontal-down.png", new Vector4(27, 24, 27, 24) },
            { "tab_horizontal-disabled.png", new Vector4(27, 24, 27, 24) }
        };

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Art/")) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.spritePixelsPerUnit = assetPath.Contains("/runtime/") ? 32f : 100f;

            string fileName = Path.GetFileName(assetPath);
            if (assetPath.Contains("/design-kit/") && DesignKitNineSliceBorders.TryGetValue(fileName, out Vector4 border))
            {
                importer.spriteBorder = border;
            }

            // Cross-platform compression (ASTC 6x6 for Android/iOS, clean cap for WebGL)
            var androidSettings = importer.GetPlatformTextureSettings("Android");
            androidSettings.overridden = true;
            androidSettings.maxTextureSize = 1024;
            androidSettings.format = TextureImporterFormat.ASTC_6x6;
            importer.SetPlatformTextureSettings(androidSettings);

            var iosSettings = importer.GetPlatformTextureSettings("iPhone");
            iosSettings.overridden = true;
            iosSettings.maxTextureSize = 1024;
            iosSettings.format = TextureImporterFormat.ASTC_6x6;
            importer.SetPlatformTextureSettings(iosSettings);

            var webglSettings = importer.GetPlatformTextureSettings("WebGL");
            webglSettings.overridden = true;
            webglSettings.maxTextureSize = 1024;
            webglSettings.compressionQuality = 50;
            importer.SetPlatformTextureSettings(webglSettings);
        }
    }
}

#if UNITY_EDITOR
using System;
using UnityEditor;
using Unity.VectorGraphics.Editor;

namespace GlassGuide.Editor
{
    /// <summary>Keeps bundled Heroicons imported as UI Toolkit vector images.</summary>
    internal sealed class HeroiconsImporter : AssetPostprocessor
    {
        private const string IconsFolder = "Assets/GlassGuide/UI/Icons/Heroicons/";

        private void OnPreprocessAsset()
        {
            if (!assetPath.StartsWith(IconsFolder, StringComparison.OrdinalIgnoreCase) ||
                !assetPath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (assetImporter is SVGImporter importer && importer.SvgType != SVGType.VectorImage)
            {
                importer.SvgType = SVGType.VectorImage;
            }
        }
    }
}
#endif

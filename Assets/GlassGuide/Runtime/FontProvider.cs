using TMPro;
using UnityEngine;

namespace GlassGuide
{
    /// <summary>
    /// Supplies the single TMP font asset used by every UI label.
    /// <para>
    /// A project-specific font can override the default by placing a
    /// TMP_FontAsset named <c>GlassGuideFont</c> in a Resources folder. Otherwise
    /// this uses the bundled Liberation Sans SDF asset, which has full Latin
    /// coverage. Type sizes, weights and line spacing come from UiTheme roles.
    /// </para>
    /// </summary>
    public static class FontProvider
    {
        private const string CustomFontResourceName = "GlassGuideFont";
        private const string LatinFontResourceName = "Fonts & Materials/LiberationSans SDF";
        private const string LatinFallbackResourceName = "Fonts & Materials/LiberationSans SDF - Fallback";

        private static TMP_FontAsset _font;

        public static TMP_FontAsset GetFont()
        {
            if (_font != null)
            {
                return _font;
            }

            _font = Resources.Load<TMP_FontAsset>(CustomFontResourceName);
            if (_font != null)
            {
                Debug.Log("[GlassGuide] Using custom bundled TMP font: " + _font.name);
                return _font;
            }

            _font = Resources.Load<TMP_FontAsset>(LatinFontResourceName);
            if (_font != null)
            {
                Debug.Log("[GlassGuide] Using bundled Latin TMP font: " + _font.name);
                return _font;
            }

            _font = Resources.Load<TMP_FontAsset>(LatinFallbackResourceName);
            if (_font != null)
            {
                Debug.Log("[GlassGuide] Using bundled Latin fallback TMP font: " + _font.name);
                return _font;
            }

#if UNITY_EDITOR
            Debug.LogWarning("[GlassGuide] No GlassGuideFont or LiberationSans SDF asset was found. " +
                             "UI text will be missing until a TMP font asset is placed in Resources.");
#endif
            return null;
        }

        /// <summary>
        /// Call this once at startup to cache the font asset and surface a clear
        /// error if neither the custom nor the bundled Latin font is available.
        /// </summary>
        public static void EnsureFontLoaded()
        {
            if (GetFont() == null)
            {
                Debug.LogError("[GlassGuide] FontProvider.GetFont() returned null. UI text will be missing.");
            }
        }
    }
}

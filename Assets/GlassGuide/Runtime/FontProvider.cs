using TMPro;
using UnityEngine;

namespace GlassGuide
{
    /// <summary>
    /// Provides the TMP_FontAsset used for all UI text.
    /// <para>
    /// A bundled .ttf font that supports Latin and Cyrillic must be placed at
    /// Assets/GlassGuide/Fonts/ (e.g. NotoSans-Regular.ttf).  Import it into Unity,
    /// enable "Include Font Data", then the font will be available at
    /// Resources/GlassGuideFont.json (created by TMP) or referenced via
    /// Resources.Load<TMP_FontAsset>("GlassGuideFont").  If the font is missing,
    /// the default TMP fallback font is returned so the app does not silently
    /// break on devices.
    /// </para>
    /// </summary>
    public static class FontProvider
    {
        private static TMP_FontAsset _font;

        // The JSON file that TMP generates when a .ttf is imported with "Include Font Data".
        // Unity puts it under Assets/Resources/ automatically if the .ttf is in a Resources folder,
        // or we can StreamingAssets/Resources fallback below.
        private const string FontResourceName = "GlassGuideFont";

        public static TMP_FontAsset GetFont()
        {
            if (_font != null)
            {
                return _font;
            }

            // Try loading from Resources folder first (populated by TMP import).
            _font = Resources.Load<TMP_FontAsset>(FontResourceName);
            if (_font != null)
            {
                Debug.Log("[GlassGuide] Using bundled TMP_FontAsset from Resources: " + _font.name);
                return _font;
            }

            // If not found in Resources, try StreamingAssets fallback (editor only check).
            // In a build, StreamingAssets is not searchable by name via Resources.Load,
            // so we fall back to the default TMP font below.
#if UNITY_EDITOR
            // Editor fallback: try to locate the .ttf and ask TMP to generate the asset.
            // End-user builds should have the asset pre-generated.
            Debug.LogWarning("[GlassGuide] TMP_FontAsset not found in Resources. " +
                "Ensure a .ttf with Latin+Cyrillic support is at Assets/GlassGuide/Fonts/ " +
                "and imported with 'Include Font Data' enabled, then TMP will generate " +
                "Assets/Resources/GlassGuideFont.json automatically.");
#endif

            // Fall back to the default Unity TMP font that ships with the package.
            // This has limited glyph coverage (no Cyrillic), but the app remains functional.
            _font = (TMP_FontAsset)Resources.Load("Arial");
            if (_font != null)
            {
                Debug.Log("[GlassGuide] Falling back to default TMP font (Arial). " +
                    "Bulgarian text may not render correctly; add a Noto Sans or Roboto .ttf for full support.");
            }
            else
            {
                Debug.LogError("[GlassGuide] No fallback TMP font found. UI text will be missing.");
            }

            return _font;
        }

        /// <summary>
        /// Call this once at startup (e.g. from Bootstrap.Awake or a dedicated init coroutine)
        /// to ensure the font asset is loaded and cached.  If the bundled font is missing,
        /// this method can prompt the user or log a clear error.
        /// </summary>
        public static void EnsureFontLoaded()
        {
            TMP_FontAsset f = GetFont();
            if (f == null)
            {
                Debug.LogError("[GlassGuide] FontProvider.GetFont() returned null despite fallback logic.");
            }
        }
    }
}
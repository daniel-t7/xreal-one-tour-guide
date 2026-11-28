using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace GlassGuide
{
    /// <summary>
    /// Creates one dynamic TMP font asset that can render Cyrillic and Latin text.
    /// TMP Essential Resources still need to be present for the TMP shader.
    /// </summary>
    public static class FontProvider
    {
        private static TMP_FontAsset _font;

        public static TMP_FontAsset GetFont()
        {
            if (_font != null)
            {
                return _font;
            }

            Font source = null;
            try
            {
                source = Font.CreateDynamicFontFromOSFont(
                    new[] { "Roboto", "Noto Sans", "Arial", "Liberation Sans" },
                    64);
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("[GlassGuide] OS font lookup failed: " + exception.Message);
            }

            if (source == null)
            {
                source = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            if (source == null)
            {
                Debug.LogError("[GlassGuide] No usable font was found for TMP.");
                return null;
            }

            _font = TMP_FontAsset.CreateFontAsset(
                source,
                90,
                9,
                GlyphRenderMode.SDFAA,
                1024,
                1024,
                AtlasPopulationMode.Dynamic,
                true);

            if (_font != null)
            {
                _font.name = "GlassGuide Dynamic Font";
            }
            else
            {
                Debug.LogError("[GlassGuide] TMP_FontAsset creation failed.");
            }

            return _font;
        }
    }
}

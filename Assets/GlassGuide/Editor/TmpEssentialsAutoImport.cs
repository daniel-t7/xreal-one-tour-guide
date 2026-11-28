using System.IO;
using UnityEditor;
using UnityEngine;

namespace GlassGuide.Editor
{
    /// <summary>
    /// Automatically imports the TMP Essential Resources package when the project opens
    /// if TMP Settings don't exist yet. This ensures the TMP shaders, default font, and
    /// settings are available for runtime font creation.
    /// </summary>
    [InitializeOnLoad]
    public static class TmpEssentialsAutoImport
    {
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string EssentialsPackagePath = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";

        static TmpEssentialsAutoImport()
        {
            EditorApplication.delayCall += ImportIfNeeded;
        }

        private static void ImportIfNeeded()
        {
            if (File.Exists(TmpSettingsPath))
            {
                return;
            }

            if (!File.Exists(EssentialsPackagePath))
            {
                Debug.LogWarning("[GlassGuide] TMP Essential Resources package not found at " + EssentialsPackagePath);
                return;
            }

            Debug.Log("[GlassGuide] Importing TextMeshPro Essential Resources...");
#pragma warning disable CS0618 // AssetDatabase.ImportPackage is flagged obsolete in Unity 6 final; suppress while AssetPackage.Package.Import remains unavailable
            AssetDatabase.ImportPackage(EssentialsPackagePath, false);
#pragma warning restore CS0618
        }
    }
}
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlassGuide.Editor
{
    /// <summary>
    /// The only supported way to produce an APK. Uses Unity's BuildPipeline,
    /// never Gradle directly under Library/Bee.
    /// </summary>
    public static class BuildScript
    {
        private const string BuildInfoPath = "Assets/GlassGuide/Runtime/BuildInfo.cs";

        [MenuItem("GlassGuide/Build Android APK")]
        public static void BuildAndroidAPK()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            if (string.IsNullOrWhiteSpace(projectRoot))
            {
                Debug.LogError("[BuildScript] Could not resolve the Unity project root.");
                return;
            }

            EnsurePackageBuildMetadata();

            string[] scenes = EditorBuildSettings.scenes
                .Where(scene => scene != null && scene.enabled)
                .Select(scene => scene.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                Debug.LogError("[BuildScript] No enabled scenes in EditorBuildSettings. Nothing was built.");
                return;
            }

            EnsureBootstrapInEnabledScenes(scenes);

            string previousBundleVersion = PlayerSettings.bundleVersion;
            int previousVersionCode = PlayerSettings.Android.bundleVersionCode;

            ConfigureAndroidPlayer();

            int versionCode = previousVersionCode + 1;
            PlayerSettings.Android.bundleVersionCode = versionCode;
            PlayerSettings.bundleVersion = "0.1." + versionCode.ToString(CultureInfo.InvariantCulture);

            DateTime buildTimeUtc = DateTime.UtcNow;
            string timestampUtc = buildTimeUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            string buildId = Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant();
            string fingerprint = "v" + PlayerSettings.bundleVersion + " · " + buildId + " · " + timestampUtc;
            WriteBuildInfo(PlayerSettings.bundleVersion, buildId, timestampUtc);

            string fileName = "GlassGuide_v" + PlayerSettings.bundleVersion.Replace('.', '-') + "_" +
                               buildTimeUtc.ToString("yyyyMMdd_HHmm", CultureInfo.InvariantCulture) + ".apk";
            string outputPath = Path.GetFullPath(Path.Combine(projectRoot, "Builds", fileName));
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                targetGroup = BuildTargetGroup.Android,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            Debug.Log("[BuildScript] Unity BuildPipeline starting. Fingerprint: " + fingerprint);
            Debug.Log("[BuildScript] APK target: " + outputPath);
            Debug.Log("[BuildScript] Do not run Gradle directly against Library/Bee; it does not recompile C#.");

            BuildReport report = BuildPipeline.BuildPlayer(options);

            if (report == null || report.summary.result != BuildResult.Succeeded)
            {
                string errors = report == null
                    ? "no report returned"
                    : report.summary.totalErrors + " errors, " + report.summary.totalWarnings + " warnings";
                Debug.LogError("[BuildScript] Unity build FAILED: " + errors + ". No success claim is valid.");

                if (report != null)
                {
                    foreach (var step in report.steps)
                    {
                        foreach (var message in step.messages)
                        {
                            Debug.Log(message.type + ": " + message.content);
                        }
                    }
                }

                // A failed build must not leave a fingerprint that looks built.
                PlayerSettings.bundleVersion = previousBundleVersion;
                PlayerSettings.Android.bundleVersionCode = previousVersionCode;
                WriteBuildInfo("0.1.0", "UNBUILT", "1970-01-01T00:00:00Z");
                return;
            }

            if (!File.Exists(outputPath))
            {
                Debug.LogError("[BuildScript] BuildPipeline reported success but APK is missing: " + outputPath);
                return;
            }

            FileInfo info = new FileInfo(outputPath);
            DeleteOldApks(projectRoot, outputPath);
            Debug.Log("[BuildScript] VERIFIED Unity APK: " + outputPath +
                      " (" + (info.Length / 1048576f).ToString("0.0", CultureInfo.InvariantCulture) + " MB)");
            Debug.Log("[BuildScript] Install this file only: " + fingerprint);
            Debug.Log("[BuildScript] APKs now in Builds/: " +
                      string.Join(", ", Directory.GetFiles(Path.Combine(projectRoot, "Builds"), "GlassGuide*.apk", SearchOption.TopDirectoryOnly)
                          .Select(Path.GetFileName)));
        }

        [MenuItem("GlassGuide/Build Android APK (command line helper)")]
        [UnityEngine.Scripting.Preserve]
        public static void BuildAPKFromCommandLine()
        {
            BuildAndroidAPK();
        }

        private static void ConfigureAndroidPlayer()
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.splitApplicationBinary = false;

            // Reflection keeps this compatible with Unity versions that moved
            // these settings between EditorUserBuildSettings and PlayerSettings.
            SetBoolProperty(typeof(EditorUserBuildSettings), "buildAppBundle", false);
            SetBoolProperty(typeof(PlayerSettings.Android), "useCustomMainGradleTemplate", true);

            DiagnosticLogClearIfAvailable();
        }

        /// <summary>
        /// com.unity.uitoolkitextensions v1.0.0 ships an Editor asmdef without
        /// "includePlatforms": ["Editor"], so its UnityEditor-dependent scripts
        /// are pulled into the player build and fail to compile. Patch the
        /// resolved package copy before BuildPipeline compiles scripts.
        /// </summary>
        private static void EnsurePackageBuildMetadata()
        {
            const string packageAssetPath = "Packages/com.unity.uitoolkitextensions";
            const string asmdefAssetPath =
                packageAssetPath + "/Editor/UnityUIToolkitExtensions.Editor.asmdef";

            UnityEditor.PackageManager.PackageInfo info =
                UnityEditor.PackageManager.PackageInfo.FindForAssetPath(packageAssetPath);
            if (info == null)
            {
                return;
            }

            string asmdefPath = Path.Combine(info.resolvedPath,
                "Editor", "UnityUIToolkitExtensions.Editor.asmdef");
            if (!File.Exists(asmdefPath))
            {
                return;
            }

            string json = File.ReadAllText(asmdefPath);
            if (json.Contains("\"includePlatforms\": [\"Editor\"]") ||
                json.Contains("\"includePlatforms\":[\"Editor\"]"))
            {
                return;
            }

            string patched = json
                .Replace("\"includePlatforms\": []", "\"includePlatforms\": [\"Editor\"]")
                .Replace("\"includePlatforms\":[],", "\"includePlatforms\":[\"Editor\"],");

            if (patched == json)
            {
                Debug.LogWarning("[BuildScript] Could not patch " + asmdefAssetPath +
                                 "; the Editor asmdef format is unknown.");
                return;
            }

            File.WriteAllText(asmdefPath, patched, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(asmdefAssetPath, ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[BuildScript] Patched " + asmdefAssetPath + " to compile Editor-only.");
        }

        private static void DiagnosticLogClearIfAvailable()
        {
            // Runtime log is in-memory only; nothing to clear across a build.
        }

        private static void SetBoolProperty(Type type, string propertyName, bool value)
        {
            PropertyInfo property = type.GetProperty(propertyName, BindingFlags.Public | BindingFlags.Static);
            if (property == null || !property.CanWrite)
            {
                Debug.LogWarning("[BuildScript] Property " + type.Name + "." + propertyName + " was not available.");
                return;
            }

            property.SetValue(null, value, null);
        }

        private static void DeleteOldApks(string projectRoot, string keepApkPath)
        {
            string buildsPath = Path.Combine(projectRoot, "Builds");
            if (!Directory.Exists(buildsPath))
            {
                Directory.CreateDirectory(buildsPath);
                return;
            }

            string[] oldApks = Directory.GetFiles(buildsPath, "GlassGuide*.apk", SearchOption.TopDirectoryOnly);
            foreach (string apk in oldApks)
            {
                if (string.Equals(Path.GetFullPath(apk), Path.GetFullPath(keepApkPath),
                    StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                try
                {
                    File.Delete(apk);
                    Debug.Log("[BuildScript] Deleted old APK: " + Path.GetFileName(apk));
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[BuildScript] Could not delete " + apk + ": " + exception.Message);
                }
            }
        }

        private static void EnsureBootstrapInEnabledScenes(string[] scenePaths)
        {
            foreach (string scenePath in scenePaths)
            {
                Scene scene = SceneManager.GetSceneByPath(scenePath);
                bool openedForBuild = !scene.IsValid() || !scene.isLoaded;
                if (openedForBuild)
                {
                    scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                }

                bool hasBootstrap = scene.GetRootGameObjects()
                    .Any(root => root.GetComponent<Bootstrap>() != null);
                if (!hasBootstrap)
                {
                    GameObject bootstrapRoot = new GameObject("GlassGuide Bootstrap");
                    SceneManager.MoveGameObjectToScene(bootstrapRoot, scene);
                    bootstrapRoot.AddComponent<Bootstrap>();
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene))
                    {
                        throw new BuildFailedException(
                            "Could not save GlassGuide bootstrap into build scene: " + scenePath);
                    }
                    Debug.Log("[BuildScript] Added missing GlassGuide Bootstrap to " + scenePath);
                }

                if (openedForBuild)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static void WriteBuildInfo(string version, string buildId, string timestampUtc)
        {
            StringBuilder content = new StringBuilder();
            content.AppendLine("namespace GlassGuide");
            content.AppendLine("{");
            content.AppendLine("    /// <summary>Generated by BuildScript. Do not edit by hand.</summary>");
            content.AppendLine("    public static class BuildInfo");
            content.AppendLine("    {");
            content.AppendLine("        public const string Version = \"" + version + "\";");
            content.AppendLine("        public const string BuildId = \"" + buildId + "\";");
            content.AppendLine("        public const string TimestampUtc = \"" + timestampUtc + "\";");
            content.AppendLine();
            content.AppendLine("        public static string Fingerprint => \"v\" + Version + \" · \" + BuildId + \" · \" + TimestampUtc;");
            content.AppendLine("    }");
            content.AppendLine("}");

            File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", BuildInfoPath)),
                content.ToString(), new UTF8Encoding(false));

            AssetDatabase.ImportAsset(BuildInfoPath, ImportAssetOptions.ForceSynchronousImport);
        }
    }
}

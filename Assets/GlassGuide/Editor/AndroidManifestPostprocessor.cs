using System.IO;
using System.Xml;
using UnityEditor;
using UnityEditor.Android;
using UnityEngine;

namespace GlassGuide.Editor
{
    /// <summary>
    /// Injects required permissions and queries into the Android Gradle manifest:
    /// - ACCESS_FINE_LOCATION / ACCESS_COARSE_LOCATION for GPS.
    /// - <queries> for the Android 11+ TTS service so TextToSpeech can resolve.
    /// </summary>
    public class AndroidManifestPostprocessor : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 1;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifestPath = Path.Combine(path, "src/main/AndroidManifest.xml");
            if (!File.Exists(manifestPath))
            {
                Debug.LogWarning("[GlassGuide] AndroidManifest.xml not found at " + manifestPath);
                return;
            }

            XmlDocument doc = new XmlDocument();
            doc.Load(manifestPath);

            XmlNamespaceManager ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("android", "http://schemas.android.com/apk/res/android");

            XmlElement manifest = doc.DocumentElement;
            if (manifest == null)
            {
                return;
            }

            // Ensure location permissions are present.
            AddPermissionIfMissing(doc, manifest, ns, "android.permission.ACCESS_FINE_LOCATION");
            AddPermissionIfMissing(doc, manifest, ns, "android.permission.ACCESS_COARSE_LOCATION");

            // Ensure TTS service query is present for Android 11+ (API 30).
            AddTtsQueryIfMissing(doc, manifest, ns);

            doc.Save(manifestPath);
            Debug.Log("[GlassGuide] AndroidManifest.xml updated with location permissions and TTS query.");
        }

        private static void AddPermissionIfMissing(
            XmlDocument doc,
            XmlElement manifest,
            XmlNamespaceManager ns,
            string permissionName)
        {
            string xpath = string.Format("uses-permission[@android:name='{0}']", permissionName);
            if (manifest.SelectSingleNode(xpath, ns) != null)
            {
                return;
            }

            XmlElement perm = doc.CreateElement("uses-permission", "http://schemas.android.com/apk/res/android");
            perm.SetAttribute("name", "http://schemas.android.com/apk/res/android", permissionName);
            manifest.AppendChild(perm);
        }

        private static void AddTtsQueryIfMissing(
            XmlDocument doc,
            XmlElement manifest,
            XmlNamespaceManager ns)
        {
            // Check if a queries block already exists.
            XmlNode queries = manifest.SelectSingleNode("queries", ns);
            if (queries == null)
            {
                queries = doc.CreateElement("queries");
                manifest.AppendChild(queries);
            }

            // Look for an existing intent that matches the TTS service.
            string ttsAction = "android.speech.tts.TextToSpeech";
            string xpath = string.Format("intent/action[@android:name='{0}']", ttsAction);
            if (queries.SelectSingleNode(xpath, ns) != null)
            {
                return;
            }

            XmlElement intent = doc.CreateElement("intent");
            XmlElement action = doc.CreateElement("action");
            action.SetAttribute("name", "http://schemas.android.com/apk/res/android", ttsAction);
            intent.AppendChild(action);
            queries.AppendChild(intent);
        }
    }
}
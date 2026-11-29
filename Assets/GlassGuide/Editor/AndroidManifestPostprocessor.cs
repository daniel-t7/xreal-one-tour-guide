using System;
using System.IO;
using System.IO.Compression;
using System.Text;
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

            EnsureUniqueXrealLoaderNamespace(path);
        }

        private static void EnsureUniqueXrealLoaderNamespace(string gradleUnityLibraryPath)
        {
            string aarPath = Path.Combine(gradleUnityLibraryPath, "libs/nr_loader.aar");
            if (!File.Exists(aarPath))
            {
                return;
            }

            byte[] oldBytes = Encoding.UTF8.GetBytes("package=\"nrsdk.pack\" >");
            byte[] newBytes = Encoding.UTF8.GetBytes("package=\"nrsdk.pack.loader\" >");
            byte[] rewrittenAar = null;
            bool changed = false;

            using (MemoryStream msIn = new MemoryStream(File.ReadAllBytes(aarPath)))
            using (ZipArchive zin = new ZipArchive(msIn, ZipArchiveMode.Read))
            {
                using (MemoryStream msOut = new MemoryStream())
                {
                    // leaveOpen lets us read the completed archive after zout
                    // writes its central directory/zero header. Writing while
                    // zout is still open produces a truncated "zip END header".
                    using (ZipArchive zout = new ZipArchive(msOut, ZipArchiveMode.Create, true))
                    {
                        foreach (ZipArchiveEntry entry in zin.Entries)
                        {
                            byte[] data;
                            using (MemoryStream entryStream = new MemoryStream())
                            using (Stream s = entry.Open())
                            {
                                s.CopyTo(entryStream);
                                data = entryStream.ToArray();
                            }

                            if (entry.FullName == "AndroidManifest.xml")
                            {
                                int idx = FindSubArray(data, oldBytes);
                                if (idx >= 0)
                                {
                                    byte[] newData = new byte[data.Length + newBytes.Length - oldBytes.Length];
                                    Buffer.BlockCopy(data, 0, newData, 0, idx);
                                    Buffer.BlockCopy(newBytes, 0, newData, idx, newBytes.Length);
                                    Buffer.BlockCopy(data, idx + oldBytes.Length, newData, idx + newBytes.Length, data.Length - idx - oldBytes.Length);
                                    data = newData;
                                    changed = true;
                                }
                            }

                            ZipArchiveEntry newEntry = zout.CreateEntry(entry.FullName);
                            using (Stream os = newEntry.Open())
                            {
                                os.Write(data, 0, data.Length);
                            }
                        }
                    }

                    if (changed)
                    {
                        rewrittenAar = msOut.ToArray();
                    }
                }
            }

            if (rewrittenAar != null)
            {
                File.WriteAllBytes(aarPath, rewrittenAar);
                Debug.Log("[GlassGuide] Updated nr_loader.aar manifest package to 'nrsdk.pack.loader' for AGP 9 compatibility.");
            }
        }

        private static int FindSubArray(byte[] haystack, byte[] needle)
        {
            for (int i = 0; i <= haystack.Length - needle.Length; i++)
            {
                bool match = true;
                for (int j = 0; j < needle.Length; j++)
                {
                    if (haystack[i + j] != needle[j]) { match = false; break; }
                }
                if (match) return i;
            }
            return -1;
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

            XmlElement perm = doc.CreateElement("uses-permission");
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
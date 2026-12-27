using System.IO;
using UnityEditor.Android;
using UnityEngine;

namespace InfiniteRoad.EditorTools
{
    // AndroidManifestPatch adds one entry to the app's Android manifest during every Android build.
    //
    // Why: since Android 11, an app can only find the phone's text-to-speech engine (used for the spoken facts,
    // see Speech.cs) if its manifest says it wants to talk to one. Without this the voice stays silent.
    //
    // How: Unity calls OnPostGenerateGradleAndroidProject after writing the Android project and before building it.
    // The <queries> block is put into Unity's own manifest, so all of Unity's settings (activity, orientation ...)
    // stay exactly as Unity made them.
    public class AndroidManifestPatch : IPostGenerateGradleAndroidProject
    {
        // The block that lets the app see text-to-speech engines
        private const string QueriesBlock =
            "  <queries>\n" +
            "    <intent>\n" +
            "      <action android:name=\"android.intent.action.TTS_SERVICE\" />\n" +
            "    </intent>\n" +
            "  </queries>\n";

        // A word that only appears once the block is in (so it is never added twice)
        private const string AlreadyThere = "android.intent.action.TTS_SERVICE";

        // Run order among other build steps (0 = the usual)
        public int callbackOrder => 0;

        // Unity calls this with the path of the generated "unityLibrary" Android project
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifestPath))
            {
                // Unity changed its project layout: the build still works, only the voice may stay silent
                Debug.LogWarning("Bharat Darshan: Android manifest not found at " + manifestPath + "; spoken facts may not work.");
                return;
            }

            string manifest = File.ReadAllText(manifestPath);
            if (manifest.Contains(AlreadyThere)) return;

            int applicationStart = manifest.IndexOf("<application", System.StringComparison.Ordinal);
            if (applicationStart < 0)
            {
                Debug.LogWarning("Bharat Darshan: no <application> in the Android manifest; spoken facts may not work.");
                return;
            }

            // The <queries> block goes just before <application>, inside <manifest>
            File.WriteAllText(manifestPath, manifest.Insert(applicationStart, QueriesBlock.TrimStart(' ') + "  "));
        }
    }
}

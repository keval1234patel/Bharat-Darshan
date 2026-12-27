using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace InfiniteRoad.EditorTools
{
    // AndroidBuilder makes an installable Android app (.apk) of the game.
    // Use the menu "Bharat Darshan > Build Android APK", or the command line
    // (-buildTarget Android -executeMethod InfiniteRoad.EditorTools.AndroidBuilder.BuildFromCommandLine).
    // The app is signed with Unity's debug key, which is fine for installing on your own phone.
    // (Publishing on Google Play needs your own upload key and an .aab file instead.)
    public static class AndroidBuilder
    {
        // The name shown under the app icon on the phone
        public const string AppName = "Bharat Darshan";

        // The app's unique ID on Android. It must never change once the app is published,
        // otherwise phones see it as a different app.
        private const string ApplicationId = "com.infiniterun.game";

        // Where the finished .apk is saved (outside Assets, so Unity does not import it)
        public const string ApkPath = "Builds/Android/BharatDarshan.apk";

        // Version shown to players, and the internal number that must go up with every release
        private const string VersionName = "0.8.0";   // animals, day and night, voice, badges, waiting at splits
        private const int VersionCode = 8;

        // Menu item: builds the Android app and shows the file
        [MenuItem("Bharat Darshan/Build Android APK", priority = 20)]
        public static void BuildMenu()
        {
            if (BuildApk())
            {
                EditorUtility.RevealInFinder(Path.GetFullPath(ApkPath));
            }
        }

        // Used from the command line: builds the app, then closes Unity with 0 (success) or 1 (failure)
        public static void BuildFromCommandLine()
        {
            try
            {
                EditorApplication.Exit(BuildApk() ? 0 : 1);
            }
            catch (Exception exception)
            {
                // Missing Android tools, disk full and so on: log it so it shows in the log file
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        // Applies the Android settings and builds the .apk. Returns true when it worked.
        public static bool BuildApk()
        {
            ConfigureAndroidSettings();

            // Only the game scene goes into the app
            if (!File.Exists(GameBuilder.ScenePath))
            {
                // The scene is created by "Bharat Darshan > Build Game"; without it there is nothing to play
                Debug.LogError("Bharat Darshan: scene not found at " + GameBuilder.ScenePath + ". Run 'Bharat Darshan > Build Game' first.");
                return false;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(ApkPath));
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { GameBuilder.ScenePath },
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("Bharat Darshan: Android build failed (" + summary.result + ", " + summary.totalErrors + " errors).");
                return false;
            }

            Debug.Log("Bharat Darshan: Android build succeeded: " + Path.GetFullPath(ApkPath) +
                      " (" + (summary.totalSize / (1024 * 1024)) + " MB)");
            return true;
        }

        // All the Android-specific player settings
        private static void ConfigureAndroidSettings()
        {
            NamedBuildTarget android = NamedBuildTarget.Android;

            PlayerSettings.productName = AppName;
            IconGenerator.Apply(); // the Bharat Darshan launcher icon (painted in code)

            // No engine logo at start-up: the phone shows the app icon while it opens, then the game's own
            // start-up screen shows the icon and the name (GameUI.Splash)
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color32(0x20, 0x21, 0x24, 0xFF); // the game's dark colour
            PlayerSettings.SetApplicationIdentifier(android, ApplicationId);
            PlayerSettings.bundleVersion = VersionName;
            PlayerSettings.Android.bundleVersionCode = VersionCode;

            // Modern phones (like the Pixel 7a) only run 64-bit apps, and 64-bit needs IL2CPP
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            // The game is designed to be held upright
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

            // Build a plain .apk (not a Play Store bundle) so it can be installed directly
            EditorUserBuildSettings.buildAppBundle = false;

            // The UI is created in code while the game runs, so no scene file refers to the UI shader
            // and Unity leaves it out of the build (the UI then shows up bright magenta). Force it in.
            EnsureShaderAlwaysIncluded("UI/Default");
            EnsureShaderAlwaysIncluded("Sprites/Default"); // the stars and moon of the night sky (DayNightCycle)
        }

        // Adds a shader to "Always Included Shaders" (Project Settings > Graphics) if it is not there yet
        public static void EnsureShaderAlwaysIncluded(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                // Should never happen for built-in shaders; warn instead of stopping the build
                Debug.LogWarning("Bharat Darshan: shader '" + shaderName + "' not found, cannot add it to the build.");
                return;
            }

            UnityEngine.Object graphicsSettings = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("ProjectSettings/GraphicsSettings.asset");
            SerializedObject serialized = new SerializedObject(graphicsSettings);
            SerializedProperty list = serialized.FindProperty("m_AlwaysIncludedShaders");

            // Already in the list: nothing to do
            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) return;
            }

            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
    }
}

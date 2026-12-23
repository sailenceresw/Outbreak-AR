using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Command-line Android build:
// Unity.exe -batchmode -quit -projectPath . -buildTarget Android -executeMethod BuildAndroid.Build
public static class BuildAndroid
{
    const string OutputPath = "Builds/Android/OutbreakAR.apk";
    const string TestersPath = "Builds/Android/OutbreakAR-testers.apk";
    const int PlayTarget = 36;
    const string BundlePath = "Builds/Android/OutbreakAR.aab";

    [MenuItem("Build/Android APK")]
    public static void Build()
    {
        Run(OutputPath, false);
    }

    // for testers: pretend ads and a pretend shop, so every offer can be tried. No money moves.
    [MenuItem("Build/Android APK, test ads and shop")]
    public static void BuildForTesters()
    {
        Run(TestersPath, false, "OUTBREAK_TEST_MONEY");
    }

    // the Play Store takes an Android App Bundle, not an APK
    // Unity.exe -batchmode -quit -projectPath . -buildTarget Android -executeMethod BuildAndroid.BuildBundle
    [MenuItem("Build/Android App Bundle (Play Store)")]
    public static void BuildBundle()
    {
        // Google Play takes nothing below Android 16 since 31 August 2026. Unity offers to install that SDK if it's
        // missing. Builds for your own phone keep the project's setting.
        AndroidSdkVersions before = PlayerSettings.Android.targetSdkVersion;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)PlayTarget;
        try
        {
            Run(BundlePath, true);
        }
        finally
        {
            PlayerSettings.Android.targetSdkVersion = before;
        }
    }

    static void Run(string outputPath, bool appBundle, params string[] defines)
    {
        EditorUserBuildSettings.buildAppBundle = appBundle;

        // keep the zombie materials on the full Lit shader; safe to run every build
        ZombieMaterialUpgrade.Upgrade();
        // the PT-9M pistol's HDRP and Standard materials, moved to URP Lit with the pack's own maps
        PistolMaterialUpgrade.Upgrade();
        // the Mixamo animation set, retargeted onto every zombie model
        ZombieAnimatorBuilder.Build();
        // the Mixamo characters' skin textures, wired to editable materials
        MixamoCharacterSetup.Run();

        string[] scenes = EditorBuildSettings.scenes
            .Where(scene => scene.enabled)
            .Select(scene => scene.path)
            .ToArray();

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outputPath,
            target = BuildTarget.Android,
            options = BuildOptions.None,
            extraScriptingDefines = defines,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;
        Debug.Log("Android build " + summary.result + ": " + summary.outputPath +
                  " (" + summary.totalErrors + " errors, " + summary.totalSize / (1024 * 1024) + " MB)");

        if (Application.isBatchMode)
        {
            EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}

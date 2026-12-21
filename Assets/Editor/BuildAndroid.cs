using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Command-line Android build:
// Unity.exe -batchmode -quit -projectPath . -buildTarget Android -executeMethod BuildAndroid.Build
public static class BuildAndroid
{
    const string OutputPath = "Builds/Android/OutbreakAR.apk";
    const string BundlePath = "Builds/Android/OutbreakAR.aab";

    [MenuItem("Build/Android APK")]
    public static void Build()
    {
        Run(OutputPath, false);
    }

    // the Play Store takes an Android App Bundle, not an APK
    // Unity.exe -batchmode -quit -projectPath . -buildTarget Android -executeMethod BuildAndroid.BuildBundle
    [MenuItem("Build/Android App Bundle (Play Store)")]
    public static void BuildBundle()
    {
        Run(BundlePath, true);
    }

    static void Run(string outputPath, bool appBundle)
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

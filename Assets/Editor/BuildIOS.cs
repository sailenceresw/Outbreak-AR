using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// iOS build: Unity writes an Xcode project, and Xcode on a Mac signs it and sends it to the device
// or App Store Connect. Needs Unity's iOS Build Support module.
// Unity -batchmode -quit -projectPath . -buildTarget iOS -executeMethod BuildIOS.Build
public static class BuildIOS
{
    const string OutputPath = "Builds/iOS";

    [MenuItem("Build/iOS Xcode Project")]
    public static void Build()
    {
        // same asset preparation as the Android build, so both platforms ship identical zombies
        ZombieMaterialUpgrade.Upgrade();
        PistolMaterialUpgrade.Upgrade();
        ZombieAnimatorBuilder.Build();
        MixamoCharacterSetup.Run();

        // ARKit needs a real device and a camera; the simulator has neither
        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
        PlayerSettings.iOS.requiresPersistentWiFi = false;
        // one build number for both stores, raised in Outbreak > Store setup
        PlayerSettings.iOS.buildNumber = PlayerSettings.Android.bundleVersionCode.ToString();

        string[] scenes = EditorBuildSettings.scenes
            .Where(scene => scene.enabled)
            .Select(scene => scene.path)
            .ToArray();

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = OutputPath,
            target = BuildTarget.iOS,
            options = BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;
        Debug.Log("iOS build " + summary.result + ": " + summary.outputPath + " (" + summary.totalErrors + " errors)" +
                  (summary.result == BuildResult.Succeeded ? ". Open Unity-iPhone.xcodeproj in Xcode to sign and run." : ""));

        if (Application.isBatchMode)
        {
            EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}

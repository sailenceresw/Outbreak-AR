using System;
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
    const string BundlePath = "Builds/Android/OutbreakAR.aab";

    [MenuItem("Build/Android APK")]
    public static void Build()
    {
        Finish(Run(OutputPath, false));
    }

    // for testers: pretend ads and a pretend shop, so every offer can be tried. No money moves.
    [MenuItem("Build/Android APK, test ads and shop")]
    public static void BuildForTesters()
    {
        Finish(Run(TestersPath, false, "OUTBREAK_TEST_MONEY"));
    }

    // the Play Store takes an Android App Bundle, not an APK
    // Unity.exe -batchmode -quit -projectPath . -buildTarget Android -executeMethod BuildAndroid.BuildBundle
    [MenuItem("Build/Android App Bundle (Play Store)")]
    public static void BuildBundle()
    {
        Finish(RunSigned());
    }

    static bool RunSigned()
    {
        SigningBefore before = new SigningBefore();
        try
        {
            SignFromEnvironment();
            string problem = ReleaseSigning.Problem(PlayerSettings.Android.useCustomKeystore, PlayerSettings.Android.keystoreName,
                PlayerSettings.Android.keystorePass, PlayerSettings.Android.keyaliasName, PlayerSettings.Android.keyaliasPass);
            if (problem != null)
            {
                Debug.LogError("BuildAndroid: no bundle made. " + problem);
                if (!Application.isBatchMode) EditorUtility.DisplayDialog("The Play Store needs a signed bundle", problem, "OK");
                return false;
            }
            return Run(BundlePath, true);
        }
        finally
        {
            before.PutBack();
        }
    }

    // a build machine has nobody to type passwords: it passes them in OUTBREAK_KEYSTORE, OUTBREAK_KEYSTORE_PASS,
    // OUTBREAK_KEY_ALIAS and OUTBREAK_KEY_PASS. Without the first one, what is set in the editor is used.
    static void SignFromEnvironment()
    {
        string keystore = Environment.GetEnvironmentVariable("OUTBREAK_KEYSTORE");
        if (string.IsNullOrEmpty(keystore)) return;
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = keystore;
        PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("OUTBREAK_KEYSTORE_PASS");
        PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("OUTBREAK_KEY_ALIAS");
        PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("OUTBREAK_KEY_PASS");
    }

    // so a build machine's keystore path is never left behind in the project's settings
    class SigningBefore
    {
        readonly bool own = PlayerSettings.Android.useCustomKeystore;
        readonly string keystore = PlayerSettings.Android.keystoreName, alias = PlayerSettings.Android.keyaliasName;
        readonly string keystorePass = PlayerSettings.Android.keystorePass, aliasPass = PlayerSettings.Android.keyaliasPass;

        public void PutBack()
        {
            PlayerSettings.Android.useCustomKeystore = own;
            PlayerSettings.Android.keystoreName = keystore;
            PlayerSettings.Android.keystorePass = keystorePass;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keyaliasPass = aliasPass;
        }
    }

    static bool Run(string outputPath, bool appBundle, params string[] defines)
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
        return summary.result == BuildResult.Succeeded;
    }

    // last of all, because this closes Unity on a build machine
    static void Finish(bool succeeded)
    {
        if (Application.isBatchMode) EditorApplication.Exit(succeeded ? 0 : 1);
    }
}

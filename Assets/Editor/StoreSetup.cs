using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.PackageManager;
using UnityEngine;

// Outbreak > Store setup: everything that has to be installed, filled in or signed before the game can earn money
// and report crashes, what is still missing, and a button for each step that a button can do.
public class StoreSetup : EditorWindow
{
    const string ManifestPath = "Packages/manifest.json";
    const string Purchasing = "com.unity.purchasing", Notifications = "com.unity.mobile.notifications", Ads = "com.google.ads.mobile";
    const string FirebaseDefine = "OUTBREAK_FIREBASE";
    const string Registry =
        "\n  \"scopedRegistries\": [\n    {\n      \"name\": \"OpenUPM\",\n      \"url\": \"https://package.openupm.com\",\n      \"scopes\": [\n        \"com.google\"\n      ]\n    }\n  ],";

    Vector2 scroll;
    int left;

    [MenuItem("Outbreak/Store setup")]
    static void Open()
    {
        GetWindow<StoreSetup>("Store setup").minSize = new Vector2(460f, 420f);
    }

    // Firebase usually arrives as loose files rather than a package, so nothing announces it: look for it after
    // every compile, and let its adapter compile only while both parts are there
    [InitializeOnLoadMethod]
    static void FindFirebase()
    {
        bool found = HasType("Firebase.Analytics.FirebaseAnalytics") && HasType("Firebase.Crashlytics.Crashlytics");
        foreach (NamedBuildTarget target in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS })
        {
            string[] defines = PlayerSettings.GetScriptingDefineSymbols(target).Split(';').Where(d => d.Length > 0).ToArray();
            if (defines.Contains(FirebaseDefine) == found) continue;
            defines = found ? defines.Append(FirebaseDefine).ToArray() : defines.Where(d => d != FirebaseDefine).ToArray();
            PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", defines));
        }
    }

    static bool HasType(string name) => AppDomain.CurrentDomain.GetAssemblies().Any(assembly => assembly.GetType(name) != null);

    void OnGUI()
    {
        string manifest = File.ReadAllText(ManifestPath);
        left = 0;
        scroll = EditorGUILayout.BeginScrollView(scroll);

        Title("Shop");
        Step("In-App Purchasing installed", manifest.Contains(Purchasing), "Install", () => Client.Add(Purchasing));
        Note("Then create these in Play Console and App Store Connect, spelled exactly like this:");
        foreach (ProductInfo product in Products.All)
            EditorGUILayout.SelectableLabel(product.id + "    " + (product.kept ? "one-time, kept" : "one-time, consumable"), GUILayout.Height(17f));

        Title("Ads");
        bool registry = manifest.Contains("package.openupm.com"), ads = manifest.Contains(Ads);
        Step("Google's packages can be found", registry, "Add OpenUPM", AddRegistry);
        Step("Google Mobile Ads installed", ads, registry ? "Install" : null, () => Client.Add(Ads));
        Step("AdMob app ID for Android filled in (the build stops without it)", HasAdMobId("Android"), ads ? "Open" : null, () => EditorApplication.ExecuteMenuItem("Assets/Google Mobile Ads/Settings..."));
        Step("AdMob app ID for iPhone filled in", HasAdMobId("IOS"), ads ? "Open" : null, () => EditorApplication.ExecuteMenuItem("Assets/Google Mobile Ads/Settings..."));
        Step("Your own ad units in AdUnits.cs (test ads until then)", AdUnits.Rewarded.Length > 0 && AdUnits.FullScreen.Length > 0, "Open", () => OpenScript("AdUnits"));

        Title("Crash reports and play data");
        bool firebase = HasType("Firebase.Crashlytics.Crashlytics") && HasType("Firebase.Analytics.FirebaseAnalytics");
        Step("Firebase Analytics and Crashlytics imported", firebase, "Download", () => Application.OpenURL("https://firebase.google.com/docs/unity/setup"));
        Step("google-services.json in Assets", AssetDatabase.FindAssets("google-services").Any(guid => AssetDatabase.GUIDToAssetPath(guid).EndsWith("google-services.json")), "Get it", () => Application.OpenURL("https://console.firebase.google.com"));

        Step("GoogleService-Info.plist in Assets, for iPhone", AssetDatabase.FindAssets("GoogleService-Info").Any(guid => AssetDatabase.GUIDToAssetPath(guid).EndsWith(".plist")), "Get it", () => Application.OpenURL("https://console.firebase.google.com"));

        Title("Reminder");
        Step("Mobile Notifications installed", manifest.Contains(Notifications), "Install", () => Client.Add(Notifications));

        Title("Google Play");
        Step("Signed with your own keystore", PlayerSettings.Android.useCustomKeystore, "Open", () => SettingsService.OpenProjectSettings("Project/Player"));
        Step("Targets Android 16 (API 36)", (int)PlayerSettings.Android.targetSdkVersion >= 36, null, null);
        Note("Version " + PlayerSettings.bundleVersion + ", build " + PlayerSettings.Android.bundleVersionCode + ". Every upload needs a higher build number.");
        if (GUILayout.Button("Raise the build number", GUILayout.Width(180f))) PlayerSettings.Android.bundleVersionCode++;
        Note("Needs a web address for docs/privacy-policy.md, and a closed test with 12 people for 14 days if the developer account is personal and newer than 13 November 2023.");

        Title("App Store");
        Step("iOS Build Support installed in Unity Hub", BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS), null, null);
        Step("Apple team ID filled in", PlayerSettings.iOS.appleDeveloperTeamID.Length > 0, "Open", () => SettingsService.OpenProjectSettings("Project/Player"));
        Note("Build > iOS Xcode Project uses the build number above. Open the result in Xcode 26 or newer on a Mac to sign and upload it.");

        Title("Store pages");
        Note("docs/publishing.md has the texts for both pages, what each form asks, and whose permission is still needed for pictures, sounds and maps.");

        EditorGUILayout.Space(12f);
        EditorGUILayout.HelpBox(left == 0 ? "Everything here is done. Build > Android App Bundle (Play Store) and Build > iOS Xcode Project make what gets uploaded."
            : left + " left. The game runs without any of them; whatever is missing stays hidden.", left == 0 ? MessageType.Info : MessageType.Warning);
        EditorGUILayout.EndScrollView();
    }

    static void Title(string text)
    {
        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
    }

    static void Note(string text) => EditorGUILayout.LabelField(text, EditorStyles.wordWrappedMiniLabel);

    void Step(string text, bool done, string button, Action act)
    {
        if (!done) left++;
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField((done ? "✓  " : "✗  ") + text, EditorStyles.wordWrappedLabel);
        if (!done && button != null && GUILayout.Button(button, GUILayout.Width(110f))) act();
        EditorGUILayout.EndHorizontal();
    }

    static void AddRegistry()
    {
        string manifest = File.ReadAllText(ManifestPath);
        if (manifest.Contains("\"scopedRegistries\""))
        {
            Debug.LogError("StoreSetup: this project already has a registry. Add OpenUPM by hand in Project Settings > Package Manager: https://package.openupm.com, scope com.google");
            return;
        }
        int open = manifest.IndexOf('{');
        File.WriteAllText(ManifestPath, manifest.Insert(open + 1, Registry));
        Client.Resolve();
    }

    static bool HasAdMobId(string phone)
    {
        const string settings = "Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset";
        return File.Exists(settings) && Regex.IsMatch(File.ReadAllText(settings), "adMob" + phone + "AppId: ca-app-pub-");
    }

    static void OpenScript(string name)
    {
        string guid = AssetDatabase.FindAssets(name + " t:MonoScript").FirstOrDefault();
        if (guid != null) AssetDatabase.OpenAsset(AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid)));
    }
}

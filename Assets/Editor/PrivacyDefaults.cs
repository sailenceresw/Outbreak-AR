using System;
using System.IO;
using System.Linq;
using System.Xml;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Callbacks;
using UnityEngine;

// Firebase starts collecting as soon as an app opens unless the app itself says otherwise. This says so in every
// build, and FirebaseReports switches it on once the player has agreed. Harmless without Firebase.
public class PrivacyDefaults : IPostGenerateGradleAndroidProject
{
    const string Android = "http://schemas.android.com/apk/res/android";
    static readonly string[] AndroidOff = { "firebase_analytics_collection_enabled", "firebase_crashlytics_collection_enabled" };
    static readonly string[] AppleOff = { "FIREBASE_ANALYTICS_COLLECTION_ENABLED", "FirebaseCrashlyticsCollectionEnabled" };

    const string TrackingKey = "NSUserTrackingUsageDescription";
    const string TrackingReason = "Lets the ads you see be chosen for you. The game is the same if you say no.";
    static bool HasAds => AppDomain.CurrentDomain.GetAssemblies().Any(assembly => assembly.GetType("GoogleMobileAds.Api.MobileAds") != null);

    public int callbackOrder => 100;

    // path: the unityLibrary module of the exported project
    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string file = Path.Combine(path, "src/main/AndroidManifest.xml");
        if (!File.Exists(file))
        {
            Debug.LogError("PrivacyDefaults: no manifest at " + file + ", so Firebase would collect before asking");
            return;
        }
        XmlDocument manifest = new XmlDocument();
        manifest.Load(file);
        XmlNode application = manifest.SelectSingleNode("/manifest/application");
        if (application == null) application = manifest.DocumentElement.AppendChild(manifest.CreateElement("application"));
        foreach (string name in AndroidOff)
        {
            XmlElement entry = manifest.CreateElement("meta-data");
            entry.SetAttribute("name", Android, name);
            entry.SetAttribute("value", Android, "false");
            application.AppendChild(entry);
        }
        manifest.Save(file);
    }

    [PostProcessBuild(100)]
    static void OnPostprocessBuild(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS) return;
        string file = Path.Combine(path, "Info.plist");
        string plist = File.ReadAllText(file);
        int end = plist.LastIndexOf("</dict>");
        foreach (string name in AppleOff)
            if (!plist.Contains(name)) plist = plist.Insert(end, "  <key>" + name + "</key>\n  <false/>\n");
        // iOS closes an app that asks to track without saying why, and Google's ads ask
        if (HasAds && !plist.Contains(TrackingKey))
            plist = plist.Insert(plist.LastIndexOf("</dict>"), "  <key>" + TrackingKey + "</key>\n  <string>" + TrackingReason + "</string>\n");
        File.WriteAllText(file, plist);
    }
}

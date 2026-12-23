using System.Collections.Generic;
using Firebase;
using Firebase.Analytics;
using Firebase.Crashlytics;
using Firebase.Extensions;
using UnityEngine;
using UnityEngine.Scripting;

// the game never names this assembly, so the build has to be told to keep it
[assembly: AlwaysLinkAssembly]

// Firebase Analytics and Crashlytics. Compiled only when both are in the project (Editor/StoreSetup.cs looks for them).
// Collection is switched off in the built app (Editor/PrivacyDefaults.cs) and on here, once the player has agreed.
[Preserve]
public class FirebaseReports : IReports
{
    enum State { Off, Starting, On, Broken }

    State state;
    bool allowed;
    readonly List<KeyValuePair<string, object[]>> waiting = new List<KeyValuePair<string, object[]>>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void SignIn()
    {
        KitServices.Reports = new FirebaseReports();
    }

    public void Allow(bool value)
    {
        allowed = value;
        if (state == State.On) Apply();
        if (!allowed) waiting.Clear();
        if (!allowed || state != State.Off) return;
        state = State.Starting;
        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled || task.Result != DependencyStatus.Available)
            {
                state = State.Broken;
                waiting.Clear();
                Debug.LogWarning("FirebaseReports: Firebase can't run on this phone");
                return;
            }
            state = State.On;
            Apply();
            foreach (var e in waiting) Send(e.Key, e.Value);
            waiting.Clear();
        });
    }

    void Apply()
    {
        FirebaseAnalytics.SetAnalyticsCollectionEnabled(allowed);
        Crashlytics.IsCrashlyticsCollectionEnabled = allowed;
        Crashlytics.ReportUncaughtExceptionsAsFatal = allowed;
    }

    public void Event(string name, object[] details)
    {
        if (!allowed || state == State.Broken) return;
        if (state == State.On) Send(name, details);
        else waiting.Add(new KeyValuePair<string, object[]>(name, details));
    }

    static void Send(string name, object[] details)
    {
        Parameter[] parameters = new Parameter[details.Length / 2];
        for (int i = 0; i < parameters.Length; i++)
        {
            string key = (string)details[i * 2];
            object value = details[i * 2 + 1];
            // the last of each is on any crash report too
            Crashlytics.SetCustomKey(key, value.ToString());
            parameters[i] = value is int whole ? new Parameter(key, (long)whole)
                : value is bool yes ? new Parameter(key, yes ? 1L : 0L)
                : value is float real ? new Parameter(key, (double)real)
                : new Parameter(key, value.ToString());
        }
        FirebaseAnalytics.LogEvent(name, parameters);
        // the steps that led to a crash
        Crashlytics.Log(name);
    }
}

using System.Collections.Generic;
using UnityEngine;

// Where players stop, how long things take and what crashes, sent only by players who said yes. Until they have
// been asked, what happens is kept in memory; "no" throws it away, and it never leaves the phone.
// Names and numbers of the game only: nothing here may say who somebody is, where they are or what their room
// looks like.
public static class Track
{
    enum Answer { NotAsked, Yes, No }

    const string Key = "Track_Answer";
    const int MostWaiting = 60;

    static readonly List<KeyValuePair<string, object[]>> waiting = new List<KeyValuePair<string, object[]>>();

    static Answer Current => (Answer)PlayerPrefs.GetInt(Key, 0);
    public static bool Possible => KitServices.Reports != null;
    public static bool Allowed => Current == Answer.Yes;
    public static bool ShouldAsk => Possible && Current == Answer.NotAsked;

    // as the game starts
    public static void Begin()
    {
        if (Possible && Allowed) KitServices.Reports.Allow(true);
    }

    public static void Allow(bool allowed)
    {
        PlayerPrefs.SetInt(Key, (int)(allowed ? Answer.Yes : Answer.No));
        PlayerPrefs.Save();
        if (Possible)
        {
            KitServices.Reports.Allow(allowed);
            if (allowed) foreach (var e in waiting) KitServices.Reports.Event(e.Key, e.Value);
        }
        waiting.Clear();
    }

    // details: a name and its value, then the next name and its value
    public static void Event(string name, params object[] details)
    {
        if (!Possible || Current == Answer.No) return;
        if (Allowed) KitServices.Reports.Event(name, details);
        else if (waiting.Count < MostWaiting) waiting.Add(new KeyValuePair<string, object[]>(name, details));
    }

    // for the tests: as if the game had just started
    public static void Forget() => waiting.Clear();
}

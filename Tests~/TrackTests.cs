using System.Collections.Generic;
using UnityEngine;

// Nothing leaves the phone without a yes.
public static class TrackTests
{
    class FakeReports : IReports
    {
        public bool allowed;
        public readonly List<string> sent = new List<string>();
        public void Allow(bool value) => allowed = value;
        public void Event(string name, object[] details)
        {
            Assert.True(details.Length % 2 == 0, name + ": every detail has a name and a value");
            sent.Add(name);
        }
    }

    static FakeReports Fresh()
    {
        PlayerPrefs.DeleteAll();
        Track.Forget();
        var reports = new FakeReports();
        KitServices.Reports = reports;
        Track.Begin();
        return reports;
    }

    public static void TestNothingIsSentBeforeAnAnswer()
    {
        FakeReports reports = Fresh();
        Track.Event("scan_start");
        Track.Event("first_kill", "seconds", 20);
        Assert.True(reports.sent.Count == 0 && !reports.allowed && Track.ShouldAsk, "held back");
        Track.Allow(true);
        Assert.True(reports.sent.Count == 2 && reports.sent[0] == "scan_start", "and sent in order after a yes");
        Track.Event("level_end");
        Assert.Equal(3, reports.sent.Count, "then straight away");
        KitServices.Reports = null;
    }

    public static void TestNoMeansNo()
    {
        FakeReports reports = Fresh();
        Track.Event("scan_start");
        Track.Allow(false);
        Track.Event("level_end");
        Assert.True(reports.sent.Count == 0 && !reports.allowed && !Track.ShouldAsk, "nothing, and not asked again");
        Track.Allow(true);
        Assert.Equal(0, reports.sent.Count, "a later yes doesn't bring back what was thrown away");
        KitServices.Reports = null;
    }

    public static void TestWithoutTheKitNobodyIsAsked()
    {
        PlayerPrefs.DeleteAll();
        KitServices.Reports = null;
        Track.Event("scan_start");
        Assert.True(!Track.ShouldAsk && !Track.Possible, "there is nothing to ask about");
    }
}

// The rhythm of a fight: pressure that builds and lets go, a rush that has to be earned, and stars that add up.
public static class ThrillTests
{
    const float Frame = 1f / 60f;

    public static void TestPressureComesInWaves()
    {
        var pace = new PaceDirector();
        int rushes = 0;
        float peak = 0f, rest = 0f;
        for (float time = 0f; time < 300f; time += Frame)
        {
            if (pace.Tick(Frame, 0.5f)) rushes++;
            if (pace.Pace == Pace.Peak) peak += Frame;
            if (pace.Pace == Pace.Rest) rest += Frame;
        }
        Assert.True(rushes >= 4 && rushes <= 7, "a rush about once a minute, not " + rushes + " in five");
        Assert.True(peak < 100f && rest > 35f, "with room to breathe: " + peak + " s of rush, " + rest + " s of rest");
    }

    static float UntilRush(float health)
    {
        var pace = new PaceDirector();
        for (float time = 0f; time < 600f; time += Frame) if (pace.Tick(Frame, health)) return time;
        return 999f;
    }

    public static void TestItReadsThePlayer()
    {
        Assert.True(UntilRush(1f) < UntilRush(0.5f), "sooner for someone who is doing well");
        Assert.Equal(999f, UntilRush(0.2f), "never on someone who can hardly stand");
        var pace = new PaceDirector();
        while (!pace.Tick(Frame, 1f)) { }
        pace.Tick(Frame, 0.2f);
        Assert.True(pace.Pace == Pace.Rest && pace.SpawnGap > 2f, "a rush lets go when they're nearly dead");
    }

    public static void TestBloodRushIsEarnedByQuickKills()
    {
        var rush = new BloodRush();
        int kills = 0;
        while (!rush.Active && kills < 50)
        {
            kills++;
            rush.Kill(System.Math.Min(kills, 5));
            for (float time = 0f; time < 2f; time += Frame) rush.Tick(Frame);
            if (rush.Active) break;
        }
        Assert.True(kills >= 4 && kills <= 7, "about half a dozen quick kills, not " + kills);

        var slow = new BloodRush();
        for (int i = 0; i < 40; i++)
        {
            slow.Kill(1);
            for (float time = 0f; time < 8f; time += Frame) slow.Tick(Frame);
        }
        Assert.True(!slow.Active, "waiting for them one by one doesn't do it");
    }

    public static void TestBloodRushEnds()
    {
        var rush = new BloodRush();
        while (!rush.Kill(5)) { }
        float lasted = 0f;
        while (!rush.Tick(Frame) && lasted < 60f)
        {
            lasted += Frame;
            Assert.True(!rush.Kill(5) && !rush.Headshot(), "kills don't start another inside it");
        }
        Assert.True(lasted > BloodRush.Seconds - 0.2f && lasted < BloodRush.Seconds + 0.2f && rush.Amount == 0f, "over after " + lasted + " s, and from nothing again");
    }

    public static void TestStarsAddUpOverTries()
    {
        UnityEngine.PlayerPrefs.DeleteAll();
        Assert.Equal(1, LevelStars.Finish(3, 0.1f, 0.1f), "clearing it is one");
        Assert.Equal("finish with half your health", LevelStars.Next(3), "and says what's next");
        Assert.Equal(1, LevelStars.Finish(3, 0.1f, 0.9f), "good aim is another");
        Assert.Equal(1, LevelStars.Finish(3, 0.5f, 0.1f), "health the third, even with worse aim");
        Assert.Equal(0, LevelStars.Finish(3, 1f, 1f), "none is paid twice");
        Assert.True(LevelStars.Count(3) == 3 && LevelStars.Next(3) == null && LevelStars.Total == 3 && LevelStars.Count(4) == 0, "three, on that level only");
        UnityEngine.PlayerPrefs.DeleteAll();
    }
}

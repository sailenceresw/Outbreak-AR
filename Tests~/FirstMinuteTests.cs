// The first minute on somebody's own phone: how soon it starts, and whether it runs.
public static class FirstMinuteTests
{
    public static void TestAGlanceIsEnoughToStart()
    {
        Assert.True(!QuickScan.Ready(true, 1, 5f), "one direction could be the ceiling");
        Assert.True(QuickScan.Ready(true, QuickScan.Directions, 3f), "a glance around and the floor");
        Assert.True(!QuickScan.Ready(false, 12, 6f), "it waits for a floor");
        Assert.True(QuickScan.Ready(false, 5, 13f), "but not for ever");
        Assert.True(QuickScan.Progress(true, 12) > 0.99f && QuickScan.Progress(false, 0) < 0.01f, "and says how far it is");
    }

    static bool Run(QualityGovernor governor, float fps, float seconds)
    {
        bool stepped = false;
        for (float time = 0f; time < seconds; time += 1f / fps) stepped |= governor.Tick(1f / fps);
        return stepped;
    }

    public static void TestAFastPhoneIsLeftAlone()
    {
        var governor = new QualityGovernor(0);
        Assert.True(!Run(governor, 60f, 120f) && !Run(governor, 52f, 120f), "smooth enough");
        for (int i = 0; i < 200; i++) governor.Tick(0.4f);
        Assert.Equal(0, governor.Step, "loading hitches aren't a slow phone");
    }

    public static void TestASlowPhoneIsHelpedAndThenLeftInPeace()
    {
        var governor = new QualityGovernor(0);
        Assert.True(!Run(governor, 35f, 6f), "one bad spell isn't enough");
        Assert.True(Run(governor, 35f, 4f) && governor.Step == 1, "but a slow fight is");
        Assert.True(Run(governor, 35f, 10f), "still slow, so lighter again");
        Assert.True(!Run(governor, 20f, 60f) && governor.Step == QualityGovernor.Lightest, "and no further");
    }

    // a kind of zombie is met when the story introduces it, not before
    public static void TestNoKindArrivesBeforeItsStory()
    {
        for (int i = 0; i < LevelCatalog.Count; i++)
        {
            LevelDefinition level = LevelCatalog.Get(i);
            string where = "level " + (i + 1) + " has ";
            Assert.True(level.bruteChance == 0f || i >= LevelCatalog.FirstBrutes, where + "brutes too soon");
            Assert.True(level.spitterChance == 0f || i >= LevelCatalog.FirstSpitters, where + "spitters too soon");
            Assert.True(level.riotChance == 0f || i >= LevelCatalog.FirstRiot, where + "riot police too soon");
            Assert.True(level.bloaterChance == 0f || i >= LevelCatalog.FirstBloaters, where + "bloaters too soon");
            Assert.True(level.screamerChance == 0f || i >= LevelCatalog.FirstScreamers, where + "screamers too soon");
        }
        Assert.True(LevelCatalog.Get(LevelCatalog.FirstSpitters).story.Contains("spit acid"), "spitters come with the line about them");
        Assert.True(LevelCatalog.Get(LevelCatalog.FirstRiot).story.Contains("riot police"), "so do riot police");
        Assert.True(LevelCatalog.Get(LevelCatalog.FirstBloaters).story.Contains("swollen"), "and bloaters");
        Assert.True(LevelCatalog.Get(LevelCatalog.FirstScreamers).story.Contains("scream"), "and screamers");
    }

    // how much is asked of a new player at once
    public static void TestTheFirstLevelsClimbGently()
    {
        for (int i = 1; i < 4; i++)
        {
            LevelDefinition before = LevelCatalog.Get(i - 1), level = LevelCatalog.Get(i);
            Assert.True(level.maxAlive <= before.maxAlive + 1, "level " + (i + 1) + " adds more than one at a time");
            Assert.True(level.maxAlive <= 4, "level " + (i + 1) + " crowds a beginner");
        }
        Assert.True(LevelCatalog.Get(2).surviveSeconds <= 45f, "the first survival level is short");
    }
}

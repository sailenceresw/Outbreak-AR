// Rules every campaign level has to follow, whatever the story or tuning.
public static class LevelCatalogTests
{
    public static void TestCampaignHasLevels()
    {
        Assert.True(LevelCatalog.Count >= 4, "campaign needs at least one chapter of levels");
    }

    public static void TestEveryLevelHasStoryText()
    {
        for (int i = 0; i < LevelCatalog.Count; i++)
        {
            LevelDefinition level = LevelCatalog.Get(i);
            Assert.True(!string.IsNullOrWhiteSpace(level.chapter), "level " + (i + 1) + " has no chapter");
            Assert.True(!string.IsNullOrWhiteSpace(level.title), "level " + (i + 1) + " has no title");
            Assert.True(!string.IsNullOrWhiteSpace(level.story), "level " + (i + 1) + " has no story");
        }
    }

    public static void TestObjectivesCanBeCompleted()
    {
        for (int i = 0; i < LevelCatalog.Count; i++)
        {
            LevelDefinition level = LevelCatalog.Get(i);
            string where = "level " + (i + 1) + " (" + level.title + ")";
            Assert.True(level.objective != LevelObjective.Endless && level.objective != LevelObjective.Hunt,
                where + " uses a non-campaign objective");
            if (level.objective == LevelObjective.Survive)
                Assert.True(level.surviveSeconds > 0f, where + " is a survival level with no timer");
            else
                Assert.True(level.zombieCount > 0, where + " has no zombies to fight");
            Assert.True(level.maxAlive >= 1, where + " allows no zombies on screen");
            Assert.True(level.speedMultiplier > 0f, where + " has zombies that can't move");
            Assert.True(level.spawnInterval.x > 0f && level.spawnInterval.x <= level.spawnInterval.y,
                where + " has a broken spawn interval");
        }
    }

    // SpawnManager stacks these chances as thresholds, so past 1 some types could never spawn
    public static void TestSpawnChancesFitInOne()
    {
        for (int i = 0; i < LevelCatalog.Count; i++)
        {
            LevelDefinition l = LevelCatalog.Get(i);
            float sum = l.runnerChance + l.bruteChance + l.spitterChance + l.crawlerChance
                + l.riotChance + l.bloaterChance + l.screamerChance;
            Assert.True(sum <= 1.0001f, "level " + (i + 1) + " spawn chances add up to " + sum);
        }
    }

    public static void TestCampaignEndsOnABoss()
    {
        int last = LevelCatalog.Count - 1;
        Assert.Equal(LevelObjective.Boss, LevelCatalog.Get(last).objective, "last level must be the boss fight");
    }

    // Dinesh is the boss of one level only, and the first story's ending plays after it
    public static void TestDineshIsOneBossLevel()
    {
        Assert.Equal(LevelObjective.Boss, LevelCatalog.Get(LevelCatalog.DineshLevel).objective, "Dinesh's level must be a boss fight");
        for (int i = 0; i < LevelCatalog.Count; i++)
            Assert.Equal(i == LevelCatalog.DineshLevel, LevelCatalog.IsFinalBoss(i), "only Dinesh's level spawns Dinesh, checked level " + (i + 1));
    }

    // a boss level with its own boss says what to do about it
    public static void TestNamedBossesHaveAGoal()
    {
        for (int i = 0; i < LevelCatalog.Count; i++)
        {
            LevelDefinition l = LevelCatalog.Get(i);
            if (string.IsNullOrEmpty(l.bossName)) continue;
            Assert.Equal(LevelObjective.Boss, l.objective, "level " + (i + 1) + " names a boss but isn't a boss fight");
            Assert.True(!string.IsNullOrEmpty(l.bossGoal), "level " + (i + 1) + " names a boss with no goal");
            Assert.True(i != LevelCatalog.DineshLevel, "Dinesh's level can't have another boss");
        }
    }

    // chapters must come in order, or the HUD and scene loading show the wrong chapter
    public static void TestChaptersAreContiguous()
    {
        var seen = new System.Collections.Generic.HashSet<string>();
        string current = null;
        for (int i = 0; i < LevelCatalog.Count; i++)
        {
            string chapter = LevelCatalog.Get(i).chapter;
            if (chapter == current) continue;
            Assert.True(seen.Add(chapter), "chapter '" + chapter + "' comes back at level " + (i + 1));
            current = chapter;
        }
    }

    public static void TestScenesNeverGoBackwards()
    {
        for (int i = 1; i < LevelCatalog.Count; i++)
            Assert.True(LevelCatalog.SceneForLevel(i) >= LevelCatalog.SceneForLevel(i - 1),
                "level " + (i + 1) + " loads an earlier scene than level " + i);
    }

    public static void TestGetClampsOutOfRange()
    {
        Assert.Equal(LevelCatalog.Get(0), LevelCatalog.Get(-5), "negative index should give the first level");
        Assert.Equal(LevelCatalog.Get(LevelCatalog.Count - 1), LevelCatalog.Get(999), "large index should give the last level");
    }
}

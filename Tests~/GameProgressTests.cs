// Save data: unlocks only move forward and scores only go up.
public static class GameProgressTests
{
    public static void TestNewPlayerStartsAtLevelOne()
    {
        Assert.Equal(0, GameProgress.UnlockedLevel, "fresh save should start at level 1");
        Assert.Equal(0, GameProgress.HighScore, "fresh save has no high score");
    }

    public static void TestUnlockOnlyMovesForward()
    {
        GameProgress.Unlock(3);
        GameProgress.Unlock(1);
        Assert.Equal(3, GameProgress.UnlockedLevel, "unlocking an earlier level must not lock later ones");
    }

    public static void TestUnlockIgnoresLevelsPastTheEnd()
    {
        GameProgress.Unlock(LevelCatalog.Count + 10);
        Assert.Equal(0, GameProgress.UnlockedLevel, "can't unlock a level that doesn't exist");
    }

    // finished the first story before Chapter 6 came out: its first level opens
    public static void TestNewChapterOpensForThoseWhoBeatDinesh()
    {
        GameProgress.Unlock(LevelCatalog.DineshLevel);
        GameProgress.OpenNewChapter(false);
        Assert.Equal(LevelCatalog.DineshLevel, GameProgress.UnlockedLevel, "not beaten yet: stays on Dinesh");
        GameProgress.OpenNewChapter(true);
        Assert.Equal(LevelCatalog.DineshLevel + 1, GameProgress.UnlockedLevel, "beaten: the next chapter opens");
    }

    public static void TestHighScoreOnlyGoesUp()
    {
        Assert.True(GameProgress.SubmitHighScore(500), "first score is a new high score");
        Assert.True(!GameProgress.SubmitHighScore(200), "a lower score is not a high score");
        Assert.Equal(500, GameProgress.HighScore, "high score kept");
    }

    public static void TestLevelBestIsPerLevel()
    {
        GameProgress.SubmitLevelScore(2, 900);
        GameProgress.SubmitLevelScore(2, 100);
        Assert.Equal(900, GameProgress.LevelBest(2), "level best keeps the higher score");
        Assert.Equal(0, GameProgress.LevelBest(3), "other levels are untouched");
    }
}

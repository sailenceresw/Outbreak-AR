// The story told over the radio during fights: every campaign level has lines, in order, and every
// story item has a model name and something said when it's found.
public static class FightLinesTests
{
    static readonly string[] Speakers = { "MIRA", "ASHA", "SURAJ", "DINESH", "BROADCAST" };
    static readonly string[] Items = { "Keycard", "AcidSample", "Diary" };

    public static void TestEveryCampaignLevelHasRadioLines()
    {
        Assert.Equal(LevelCatalog.Count, FightLines.Levels.Length, "one list of radio lines per level");
        for (int i = 0; i < FightLines.Levels.Length; i++)
        {
            Assert.True(FightLines.Levels[i] != null && FightLines.Levels[i].Length >= 2, "level " + (i + 1) + " has at least two lines");
        }
    }

    public static void TestLinesComeInOrderDuringTheFight()
    {
        for (int i = 0; i < FightLines.Levels.Length; i++)
        {
            float last = 0f;
            foreach (RadioBeat beat in FightLines.Levels[i])
            {
                Assert.True(beat.at > last && beat.at < 1f, "level " + (i + 1) + ": lines strictly in order, before the end");
                Assert.True(System.Array.IndexOf(Speakers, beat.speaker) >= 0, "known speaker " + beat.speaker);
                Assert.True(!string.IsNullOrEmpty(beat.line) && beat.line.Length <= 100, "level " + (i + 1) + ": a line short enough to read in a fight");
                last = beat.at;
            }
        }
    }

    public static void TestStoryItemsAreKnownAndAnswered()
    {
        int found = 0;
        foreach (RadioBeat[] level in FightLines.Levels)
        {
            foreach (RadioBeat beat in level)
            {
                if (beat.item == null) continue;
                found++;
                Assert.True(System.Array.IndexOf(Items, beat.item) >= 0, "item has a model: " + beat.item);
                Assert.True(FightLines.ItemName(beat.item) != beat.item, "item has a display name: " + beat.item);
                Assert.True(!string.IsNullOrEmpty(beat.foundLine) && System.Array.IndexOf(Speakers, beat.foundSpeaker) >= 0, "something is said when " + beat.item + " is found");
            }
        }
        Assert.Equal(Items.Length, found, "each story item turns up once");
    }

    public static void TestOutOfRangeLevelHasNoLines()
    {
        Assert.True(FightLines.ForLevel(-1) == null && FightLines.ForLevel(FightLines.Levels.Length) == null, "no lines outside the campaign");
    }
}

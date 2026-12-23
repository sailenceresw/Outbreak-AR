using System;
using System.Collections.Generic;

// The lines that answer what the player does: always someone to speak, and never someone who can't.
public static class LiveLinesTests
{
    static readonly Predicate<Because> Nothing = _ => false;

    public static void TestEveryMomentHasAVoiceOnEveryLevel()
    {
        foreach (Moment moment in Enum.GetValues(typeof(Moment)))
            for (int level = 0; level < 24; level++)
                Assert.True(LiveLines.Pick(moment, level, Nothing, new int[LiveLines.All.Length]) >= 0, moment + " on level " + (level + 1));
    }

    public static void TestNobodySpeaksFromWhereTheyArent()
    {
        foreach (LiveLine line in LiveLines.All)
        {
            // two lines of the radio strip
            Assert.True(line.line.Length <= 95, "too long to read in a fight: " + line.line);
            if (line.speaker == "KAMALA") Assert.True(line.because == Because.OpenedDoor && line.from >= 1 && line.to <= 7, "she's only here if let in: " + line.line);
            if (line.speaker == "ASHA") Assert.True(line.from >= 1, "not on the channel yet: " + line.line);
            if (line.speaker == "SURAJ") Assert.True(line.from >= 4 && line.to <= 9 || line.from >= 20, "behind his door: " + line.line);
            if (line.because == Because.SavedLila || line.because == Because.LostLila) Assert.True(line.from >= 6, "not decided yet: " + line.line);
            if (line.because == Because.ToldMira || line.because == Because.LiedToMira) Assert.True(line.from >= 10, "not decided yet: " + line.line);
        }
    }

    public static void TestLinesAboutThePlayerComeFirstAndThenTakeTurns()
    {
        var said = new int[LiveLines.All.Length];
        var heard = new List<int>();
        for (int i = 0; i < 3; i++)
        {
            int pick = LiveLines.Pick(Moment.Hurt, 5, because => because == Because.OpenedDoor, said);
            said[pick]++;
            heard.Add(pick);
        }
        Assert.Equal("KAMALA", LiveLines.All[heard[0]].speaker, "the one about their choice");
        Assert.True(heard[0] != heard[1] && heard[1] != heard[2] && heard[0] != heard[2], "no repeats while there's something new");
    }

    public static void TestThePauseIsNoticedInOrder()
    {
        LiveLine line;
        Assert.True(!LiveLines.Pause(0, 0, out line), "not on the first level");
        Assert.True(LiveLines.Pause(0, 1, out line), "from the second");
        Assert.True(!LiveLines.Pause(1, 1, out line), "the next waits for the story");
        Assert.True(LiveLines.Pause(LiveLines.PauseLines - 1, 23, out line), "all of it by the end");
        Assert.True(!LiveLines.Pause(LiveLines.PauseLines, 23, out line), "and then no more");
    }
}

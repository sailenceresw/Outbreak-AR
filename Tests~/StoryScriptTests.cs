using System;
using System.Collections.Generic;

public static class StoryScriptTests
{
    static IEnumerable<StoryScene> EveryScene()
    {
        for (int level = 0; level < LevelCatalog.Count; level++)
        {
            yield return StoryScript.Opening(level);
            StoryScene closing = StoryScript.Closing(level);
            if (closing != null) yield return closing;
        }
        yield return StoryScript.Ending();
        yield return StoryScript.FinalEnding();
    }

    public static void TestEveryLevelIsStaged()
    {
        Assert.Equal(LevelCatalog.Count, StoryScript.Count, "levels and staged scenes");
    }

    public static void TestEveryLineHasItsOwnRecording()
    {
        HashSet<string> voices = new HashSet<string>();
        foreach (StoryScene scene in EveryScene())
        {
            foreach (StoryLine line in scene.lines)
                Assert.True(!string.IsNullOrEmpty(line.voice) && voices.Add(line.voice), "recording name missing or used twice: " + line.voice);
        }
        Assert.True(voices.Contains("01a1") && voices.Contains("20b1") && voices.Contains("213"), "recordings are not named by level, half and line");
        // the first story's ending keeps the names of its recordings however many levels follow
        Assert.True(StoryScript.Ending().lines[0].voice == "211", "the first ending's recordings must stay 211 to 213");
    }

    public static void TestEverySceneHasLinesAndKnownPeople()
    {
        foreach (StoryScene scene in EveryScene())
        {
            Assert.True(scene.lines.Count > 0, "a scene has nothing to say");
            foreach (StoryLine line in scene.lines)
            {
                Assert.True(line.text.Length > 0, "an empty subtitle");
                Assert.True(!line.text.StartsWith("\"") && !line.text.EndsWith("\""), "quote marks left in: " + line.text);
            }
            foreach (string person in scene.cast)
                Assert.True(Array.IndexOf(StoryScript.Characters, person) >= 0, "nobody called " + person);
        }
    }

    // a scene with people in it should be about at least one of them speaking or being told something
    public static void TestEverySpeakerIsSomeoneOrTheBroadcast()
    {
        foreach (StoryScene scene in EveryScene())
        {
            foreach (StoryLine line in scene.lines)
            {
                if (line.speaker.Length == 0 || line.speaker == "EMERGENCY BROADCAST") continue;
                Assert.True(StoryScript.CharacterFor(line.speaker) != null, "who is " + line.speaker + "?");
            }
        }
    }

    public static void TestASilenceInterruptsNobodyAndRenamesNothing()
    {
        StoryScene scene = StoryScript.Custom(StoryPlace.Roof, "hush", "MIRA: \"One.\n[silence]\nTwo.\"", false, false, StoryScript.Mira);
        Assert.Equal(3, scene.lines.Count, "two lines and the silence between them");
        Assert.True(scene.lines[1].silence && scene.lines[1].text.Length == 0, "nothing is written on screen");
        Assert.Equal("MIRA", scene.lines[2].speaker, "she carries on after it");
        Assert.Equal("hush2", scene.lines[2].voice, "her second recording is still the second");
    }

    public static void TestSpeechCarriesOnOverLines()
    {
        List<StoryLine> lines = StoryScript.Parse("ASHA: \"One.\nTwo.\"\nThe radio dies.\nMIRA, your sister: \"Three.\"");
        Assert.Equal(4, lines.Count, "subtitles in the example");
        Assert.Equal("ASHA", lines[0].speaker, "who starts");
        Assert.Equal("One.", lines[0].text, "first words");
        Assert.Equal("ASHA", lines[1].speaker, "who carries on");
        Assert.Equal("Two.", lines[1].text, "second words");
        Assert.Equal(string.Empty, lines[2].speaker, "the narrator has no name");
        Assert.Equal("MIRA", lines[3].speaker, "who speaks last");
        Assert.Equal("MIRA, your sister", lines[3].label, "the name on screen");
    }

    public static void TestVoicesFindTheirOwners()
    {
        Assert.Equal(StoryScript.Asha, StoryScript.CharacterFor("RADIO"), "the first radio call");
        Assert.Equal(StoryScript.Mira, StoryScript.CharacterFor("MIRA"), "Mira by her name");
        Assert.True(StoryScript.CharacterFor(string.Empty) == null, "the narrator isn't a person");
        Assert.True(StoryScript.CharacterFor("EMERGENCY BROADCAST") == null, "the broadcast isn't a person");
    }
}

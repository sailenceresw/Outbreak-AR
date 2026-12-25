using System;
using System.Collections.Generic;

// Every way through the story: each choice is asked once, changes something, and leads somewhere.
public static class StoryChoicesTests
{
    static readonly ChoiceId[] Ids = (ChoiceId[])Enum.GetValues(typeof(ChoiceId));

    // calls the check with every combination of answers made
    static void EveryPath(Action<string> check)
    {
        for (int path = 0; path < 1 << Ids.Length; path++)
        {
            UnityEngine.PlayerPrefs.DeleteAll();
            string name = "path";
            for (int i = 0; i < Ids.Length; i++)
            {
                bool first = (path >> i & 1) == 0;
                StoryChoices.Make(Ids[i], first);
                name += " " + Ids[i] + (first ? "1" : "2");
            }
            check(name);
        }
        UnityEngine.PlayerPrefs.DeleteAll();
    }

    static void CheckScene(StoryScene scene, HashSet<string> recordings)
    {
        Assert.True(scene.lines.Count > 0, "a scene has nothing to say");
        Assert.True(!scene.lines[0].silence && !scene.lines[scene.lines.Count - 1].silence, "a silence needs a line on both sides");
        foreach (StoryLine line in scene.lines)
        {
            if (line.silence) continue;
            Assert.True(line.text.Length > 0 && line.text.Length <= 105, "a subtitle that fits: " + line.text);
            Assert.True(line.speaker != "HALDEN" && line.speaker.Length > 0 ? StoryScript.CharacterFor(line.speaker) != null : true, "who is " + line.speaker + "?");
            if (recordings != null) Assert.True(recordings.Add(line.voice), "recording name used twice: " + line.voice);
        }
        foreach (string person in scene.cast)
        {
            Assert.True(Array.IndexOf(StoryScript.Characters, person) >= 0, "nobody called " + person);
            // everyone standing in the street is one of the dead
            Assert.True(scene.place != StoryPlace.Street || person == StoryScript.Dinesh, person + " can't be alive in the street");
        }
    }

    public static void TestEveryChoiceIsAskedOnceAndAnswered()
    {
        Assert.Equal(Ids.Length, StoryChoices.All.Length, "every choice has its moment");
        HashSet<string> recordings = new HashSet<string>();
        HashSet<int> levels = new HashSet<int>();
        foreach (StoryChoice choice in StoryChoices.All)
        {
            Assert.True(choice.afterLevel < LevelCatalog.Count && levels.Add(choice.afterLevel), "one choice after a level");
            Assert.True(StoryChoices.AfterLevel(choice.afterLevel) == choice, "found by its level");
            foreach (string text in new[] { choice.first, choice.firstNote, choice.second, choice.secondNote })
                Assert.True(!string.IsNullOrEmpty(text) && text.Length <= 40, "a button that fits: " + text);
            CheckScene(choice.scene, recordings);
            if (choice.firstAnswer != null) CheckScene(choice.firstAnswer, recordings);
            if (choice.secondAnswer != null) CheckScene(choice.secondAnswer, recordings);
        }
    }

    public static void TestEveryEndingCanBeReached()
    {
        HashSet<StoryEnding> reached = new HashSet<StoryEnding>();
        EveryPath(name =>
        {
            StoryEnding ending = StoryChoices.Resolve();
            reached.Add(ending);
            CheckScene(StoryChoices.Scene(ending, "Manish"), null);
        });
        Assert.Equal(StoryChoices.EndingCount, reached.Count, "all endings");
        Assert.Equal(StoryChoices.EndingCount, Enum.GetValues(typeof(StoryEnding)).Length, "endings counted");
    }

    // the question is only asked when the player isn't there to answer it
    public static void TestSomeoneAsksWhereThePlayerIs()
    {
        HashSet<string> recordings = new HashSet<string>();
        foreach (StoryEnding ending in Enum.GetValues(typeof(StoryEnding)))
        {
            StoryScene asked = StoryChoices.Unanswered(ending);
            Assert.Equal(ending == StoryEnding.Donor || ending == StoryEnding.Property, asked != null, ending + ": asked only when they're gone");
            if (asked == null) continue;
            CheckScene(asked, recordings);
            Assert.True(asked.lines.Exists(line => line.silence), ending + ": and nobody answers");
        }
    }

    public static void TestTheDoorIsRememberedAtTheEnd()
    {
        UnityEngine.PlayerPrefs.DeleteAll();
        StoryChoices.Make(ChoiceId.Suraj, false);
        StoryChoices.Make(ChoiceId.Blood, false);
        StoryChoices.Make(ChoiceId.Knock, true);
        string let = StoryChoices.Scene(StoryChoices.Resolve(), "You").lines[3].text;
        StoryChoices.Make(ChoiceId.Knock, false);
        string left = StoryChoices.Scene(StoryChoices.Resolve(), "You").lines[3].text;
        Assert.True(let == "Come in. Slowly." && left == "I can see your feet under the door.", "Mira does as you did: " + let + " / " + left);
        UnityEngine.PlayerPrefs.DeleteAll();
    }

    public static void TestFightsStayPlayableOnEveryPath()
    {
        EveryPath(name =>
        {
            for (int i = 0; i < LevelCatalog.Count; i++)
            {
                LevelDefinition before = LevelCatalog.Get(i);
                int count = before.zombieCount, ammo = before.bonusAmmo;
                float riot = before.riotChance;
                LevelDefinition level = StoryChoices.Adjust(i, before);
                float chances = level.runnerChance + level.bruteChance + level.spitterChance + level.crawlerChance + level.riotChance + level.bloaterChance + level.screamerChance;
                Assert.True(chances <= 0.951f, name + ": level " + (i + 1) + " leaves room for walkers");
                Assert.True(level.zombieCount >= count && level.bonusAmmo >= ammo, name + ": nothing taken away");
                Assert.True(before.zombieCount == count && before.riotChance == riot && before.bonusAmmo == ammo, "the catalog is left alone");

                float last = 0f;
                foreach (RadioBeat beat in StoryChoices.Beats(i, FightLines.ForLevel(i)))
                {
                    Assert.True(beat.at > last && beat.at < 1f && beat.line.Length <= 100, name + ": level " + (i + 1) + " radio in order and short: " + beat.line);
                    last = beat.at;
                }
            }
        });
    }

    // nobody is in two places: dead and visiting, or resting and counting stairs
    public static void TestThePathsDontContradictThemselves()
    {
        EveryPath(name =>
        {
            int visits = 0;
            for (int i = 0; i < LevelCatalog.Count; i++)
            {
                if (!StoryChoices.Visitor(i, out Fallen who, out _)) continue;
                if (who.name == "Kamala") visits++;
                Assert.True(StoryChoices.Farewell(who.name, out string speaker, out _), name + ": someone says goodbye to " + who.name);
                Assert.True(speaker != "KAMALA" || StoryChoices.ExtraHealing(i) > 0f, name + ": Kamala speaks only from the kitchen");
            }
            Assert.Equal(1, visits, name + ": Kamala comes back exactly once");
            Assert.True(!(StoryChoices.Visitor(2, out _, out _) && StoryChoices.ExtraHealing(3) > 0f), name + ": not while she's in the kitchen");
            Assert.Equal(StoryChoices.ReachedDinesh, StoryChoices.Aftermath(LevelCatalog.DineshLevel) != null, name + ": Dinesh speaks only if he lives");
            Assert.True(StoryChoices.Resolve() != StoryEnding.EveryoneHome || StoryChoices.ReachedDinesh, name + ": he can't climb to the roof dead");
        });
    }

    public static void TestPlayersPastTheChoicesAreFine()
    {
        UnityEngine.PlayerPrefs.DeleteAll();
        for (int i = 0; i < LevelCatalog.Count; i++)
        {
            Assert.True(!StoryChoices.Visitor(i, out _, out _) && StoryChoices.Note(i) == null && StoryChoices.Aftermath(i) == null && StoryChoices.Opening(i) == null, "nothing refers to a choice never made");
            Assert.Equal(1, StoryChoices.BitesSurvived(i), "one bite");
        }
        Assert.Equal(StoryEnding.Home, StoryChoices.Resolve(), "a gentle ending without choices");
    }

    public static void TestPeopleRememberWithoutSpoilers()
    {
        UnityEngine.PlayerPrefs.DeleteAll();
        foreach (StoryChoices.Person person in StoryChoices.People("Manish", 0)) Assert.True(!person.changed, person.name + " hasn't been touched yet");
        EveryPath(name =>
        {
            foreach (StoryChoices.Person person in StoryChoices.People("Manish", LevelCatalog.Count - 1))
                Assert.True(person.changed && person.state.Length > 0 && person.state.Length <= 75, name + ": " + person.name + " remembers, briefly: " + person.state);
        });
        StoryChoices.Make(ChoiceId.Dinesh, false);
        foreach (StoryChoices.Person person in StoryChoices.People("Manish", LevelCatalog.DineshLevel))
            Assert.True(person.name != "Dinesh" || !person.changed, "Dinesh's fate waits for the fight");
        UnityEngine.PlayerPrefs.DeleteAll();
    }

    public static void TestEndingsAreCollected()
    {
        UnityEngine.PlayerPrefs.DeleteAll();
        Assert.Equal(0, StoryChoices.FoundCount, "none yet");
        StoryChoices.MarkFound(StoryEnding.Home);
        StoryChoices.MarkFound(StoryEnding.Home);
        Assert.True(StoryChoices.FoundCount == 1 && StoryChoices.Found(StoryEnding.Home) && !StoryChoices.Found(StoryEnding.Donor), "one, once");
        UnityEngine.PlayerPrefs.DeleteAll();
    }
}

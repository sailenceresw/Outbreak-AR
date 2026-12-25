using System.Collections.Generic;

public enum StoryPlace { Street, RadioRoom, ScienceLab, Corridor, Roof, LabB7, Helicopter }

public struct StoryLine
{
    // who says it, in capitals; empty for the narrator
    public string speaker;
    // the name as written over the subtitle: "MIRA, your little sister"
    public string label;
    public string text;
    // its recording in Resources/StoryVoices: 05a2 is level 5, opening, second line
    public string voice;
    // nobody speaks: the picture stays on whoever should have answered
    public bool silence;
}

// One scene: where it happens, who is standing there and what is said.
public class StoryScene
{
    public StoryPlace place;
    public string[] cast;
    public List<StoryLine> lines;
    // bad news: people talk and listen with their heads down
    public bool sad;
    // sunrise instead of night
    public bool dawn;
    // something is in there with them
    public bool monster;
    // people running for their lives, or barricading themselves in
    public bool panic;
    // the dead are running too, with nobody left ahead of them
    public bool rush;
    // plays under the scene, from Resources/StorySounds; null when the place is quiet
    public string Sound => !panic && !rush ? null : place == StoryPlace.Street ? "Street" : "Siege";
}

// Where each level's opening and closing scene plays and who is in it. The words stay in LevelCatalog;
// this only stages them. A voice whose owner isn't in the cast is heard over the radio.
public static class StoryScript
{
    public const string Mira = "Mira", Suraj = "Suraj", Asha = "Asha", Dinesh = "Dinesh", Kamala = "Kamala";
    // on a row of its own in a scene's text: a question left hanging
    public const string Silence = "[silence]";
    public static readonly string[] Characters = { Mira, Suraj, Asha, Dinesh, Kamala };

    struct Staging
    {
        public StoryPlace place;
        public string[] cast;
        public bool sad, dawn, monster, panic, rush;
        public Staging(StoryPlace place, params string[] cast)
        {
            this.place = place;
            this.cast = cast;
            sad = dawn = monster = panic = rush = false;
        }
        public Staging Sad() { sad = true; return this; }
        public Staging Dawn() { dawn = true; return this; }
        public Staging Monster() { monster = true; return this; }
        public Staging Panic() { panic = true; return this; }
        public Staging Rush() { rush = true; return this; }
    }

    // in level order: opening, closing
    static readonly Staging[,] Stagings =
    {
        // Chapter 1
        { new Staging(StoryPlace.Street).Panic(), new Staging(StoryPlace.ScienceLab, Mira, Suraj).Panic() },
        { new Staging(StoryPlace.Street).Panic(), new Staging(StoryPlace.RadioRoom, Asha) },
        { new Staging(StoryPlace.RadioRoom, Asha), new Staging(StoryPlace.RadioRoom, Asha) },
        { new Staging(StoryPlace.RadioRoom, Asha), new Staging(StoryPlace.LabB7) },
        // Chapter 2
        { new Staging(StoryPlace.Corridor, Mira).Panic(), new Staging(StoryPlace.Roof, Mira, Suraj).Panic() },
        { new Staging(StoryPlace.Corridor, Mira, Suraj).Panic(), new Staging(StoryPlace.Roof, Mira).Sad() },
        { new Staging(StoryPlace.RadioRoom, Asha), new Staging(StoryPlace.ScienceLab, Mira).Sad() },
        { new Staging(StoryPlace.RadioRoom, Asha), new Staging(StoryPlace.Roof, Mira, Suraj) },
        // Chapter 3
        { new Staging(StoryPlace.RadioRoom, Asha), new Staging(StoryPlace.Roof, Mira, Suraj) },
        { new Staging(StoryPlace.Street).Panic(), new Staging(StoryPlace.RadioRoom, Asha).Sad() },
        { new Staging(StoryPlace.Corridor, Mira, Suraj).Panic(), new Staging(StoryPlace.Corridor, Mira).Sad() },
        { new Staging(StoryPlace.Roof, Mira), new Staging(StoryPlace.Helicopter, Mira).Dawn() },
        // Chapter 4
        { new Staging(StoryPlace.Street).Rush(), new Staging(StoryPlace.RadioRoom, Asha) },
        { new Staging(StoryPlace.LabB7, Dinesh, Asha), new Staging(StoryPlace.LabB7, Dinesh, Asha).Sad() },
        { new Staging(StoryPlace.RadioRoom, Asha), new Staging(StoryPlace.RadioRoom, Asha) },
        { new Staging(StoryPlace.LabB7).Monster(), new Staging(StoryPlace.LabB7) },
        // Chapter 5
        { new Staging(StoryPlace.Street).Panic(), new Staging(StoryPlace.RadioRoom, Mira, Asha) },
        { new Staging(StoryPlace.RadioRoom, Mira), new Staging(StoryPlace.RadioRoom, Asha, Mira).Sad() },
        { new Staging(StoryPlace.Street).Rush(), new Staging(StoryPlace.Street, Dinesh) },
        { new Staging(StoryPlace.Street, Dinesh), new Staging(StoryPlace.RadioRoom, Asha) },
        // Chapter 6
        { new Staging(StoryPlace.RadioRoom, Asha), new Staging(StoryPlace.RadioRoom, Suraj, Asha) },
        { new Staging(StoryPlace.Street).Panic(), new Staging(StoryPlace.RadioRoom, Suraj) },
        { new Staging(StoryPlace.Corridor, Mira).Panic(), new Staging(StoryPlace.RadioRoom, Asha) },
        { new Staging(StoryPlace.Helicopter, Asha, Mira), new Staging(StoryPlace.Roof, Asha).Dawn() },
    };

    public static int Count => Stagings.GetLength(0);

    public static StoryScene Opening(int level) => Build(level, 0, LevelCatalog.Get(level).story);

    // null when the level ends without a message
    public static StoryScene Closing(int level)
    {
        string outro = LevelCatalog.Get(level).outro;
        return string.IsNullOrEmpty(outro) ? null : Build(level, 1, outro);
    }

    // after Dinesh's level: everyone who made it, on the school roof at sunrise. Its recordings are 211 to 213.
    public static StoryScene Ending()
    {
        return Stage(new Staging(StoryPlace.Roof, Mira, Suraj, Asha).Dawn(), LevelCatalog.Ending, (LevelCatalog.DineshLevel + 2).ToString("00"));
    }

    // after the last level: the three of them in the quiet radio room (recordings 251 to 253)
    public static StoryScene FinalEnding()
    {
        return Stage(new Staging(StoryPlace.RadioRoom, Mira, Suraj, Asha), LevelCatalog.FinalEnding, (LevelCatalog.Count + 1).ToString("00"));
    }

    // a scene outside the levels' own: the choices, their answers and the endings. Its recordings would be the
    // id and the line's number: "knock1"
    public static StoryScene Custom(StoryPlace place, string id, string text, bool sad, bool dawn, params string[] cast)
    {
        Staging staging = new Staging(place, cast);
        if (sad) staging = staging.Sad();
        if (dawn) staging = staging.Dawn();
        return Stage(staging, text, id);
    }

    static StoryScene Build(int level, int half, string text)
    {
        // a level added later without staging still gets a scene
        Staging staging = level < Count ? Stagings[level, half] : new Staging(StoryPlace.Street);
        return Stage(staging, text, (level + 1).ToString("00") + (half == 0 ? "a" : "b"));
    }

    static StoryScene Stage(Staging staging, string text, string id)
    {
        List<StoryLine> lines = Parse(text);
        // silences aren't counted, so adding one never renames a recording
        int spoken = 0;
        for (int i = 0; i < lines.Count; i++)
        {
            StoryLine line = lines[i];
            if (line.silence) continue;
            line.voice = id + ++spoken;
            lines[i] = line;
        }
        return new StoryScene
        {
            place = staging.place, cast = staging.cast, lines = lines,
            sad = staging.sad, dawn = staging.dawn, monster = staging.monster,
            panic = staging.panic, rush = staging.rush,
        };
    }

    // "ASHA: \"One.\nTwo.\"" becomes two subtitles, both Asha's; text outside quotes is the narrator's
    public static List<StoryLine> Parse(string text)
    {
        List<StoryLine> lines = new List<StoryLine>();
        string speaker = string.Empty, label = string.Empty;
        bool quoting = false;
        foreach (string row in text.Split('\n'))
        {
            string words = row.Trim();
            if (words == Silence)
            {
                // whoever was talking may carry on after it
                lines.Add(new StoryLine { speaker = string.Empty, label = string.Empty, text = string.Empty, voice = string.Empty, silence = true });
                continue;
            }
            if (!quoting)
            {
                speaker = label = string.Empty;
                int colon = words.IndexOf(':');
                // a name is all capitals up to the colon or the comma before it: MIRA, your little sister:
                string name = colon > 0 ? words.Substring(0, colon) : string.Empty;
                int comma = name.IndexOf(',');
                if (comma > 0) name = name.Substring(0, comma);
                if (name.Length > 1 && name == name.ToUpperInvariant())
                {
                    speaker = name;
                    label = words.Substring(0, colon);
                    words = words.Substring(colon + 1).Trim();
                    if (words.StartsWith("\""))
                    {
                        quoting = true;
                        words = words.Substring(1);
                    }
                }
            }
            if (quoting && words.EndsWith("\""))
            {
                quoting = false;
                words = words.Substring(0, words.Length - 1);
            }
            if (words.Length > 0) lines.Add(new StoryLine { speaker = speaker, label = label, text = words });
        }
        return lines;
    }

    // which character a subtitle's name belongs to; null for the narrator and the broadcast
    public static string CharacterFor(string speaker)
    {
        // Asha's first call comes in before anyone knows who she is
        if (speaker == "RADIO") return Asha;
        foreach (string character in Characters)
        {
            if (string.Equals(character, speaker, System.StringComparison.OrdinalIgnoreCase)) return character;
        }
        return null;
    }
}

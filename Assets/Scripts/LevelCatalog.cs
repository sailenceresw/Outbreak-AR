using UnityEngine;

public enum LevelObjective { Eliminate, Survive, Boss, Endless, Hunt }

[System.Serializable]
public class LevelDefinition
{
    public string chapter;
    public string title;
    public string story;
    // radio message after the level is cleared: what happened, and a hook for the next one
    public string outro;
    public LevelObjective objective;
    // Eliminate: zombies to kill. Boss: escorts spawned alongside the boss. Survive: unused
    public int zombieCount;
    public float surviveSeconds;
    public float speedMultiplier = 1f;
    public int maxAlive = 4;
    public Vector2 spawnInterval = new Vector2(2f, 4f);
    // chance a spawn is a runner / brute instead of a walker
    public float runnerChance;
    public float bruteChance;
    // acid throwers that hang back; the player dodges by moving
    public float spitterChance;
    // fast, low crawlers you have to aim down at
    public float crawlerChance;
    // periodic bursts of zombies with a siren warning
    public bool hordeEvents;
    public int bonusAmmo;
}

public static class LevelCatalog
{
    public static readonly LevelDefinition[] Levels =
    {
        // ---------- Chapter 1: Outbreak ----------
        new LevelDefinition
        {
            chapter = "Chapter 1: Hollow Fever", title = "First Contact",
            story = "EMERGENCY BROADCAST: Halden trial patients have escaped. Stay indoors.\nToo late. Something is already in your home.",
            outro = "RADIO: \"Anyone? I'm Dr Asha Rai, Halden Biotech. The fever doesn't kill people.\nIt wakes them up after they die.\"",
            objective = LevelObjective.Eliminate, zombieCount = 6,
            maxAlive = 3, spawnInterval = new Vector2(3f, 4.5f), bonusAmmo = 0,
        },
        new LevelDefinition
        {
            chapter = "Chapter 1: Hollow Fever", title = "They're Fast Now",
            story = "ASHA: \"The newly turned are fast. The fever burns hottest in the first hours.\nDon't let them flank you.\"",
            outro = "ASHA: \"You're still alive. Good. I can build a cure,\nbut I need time, and I need you on my map.\"",
            objective = LevelObjective.Eliminate, zombieCount = 10,
            maxAlive = 4, runnerChance = 0.35f, crawlerChance = 0.1f, bonusAmmo = 10,
        },
        new LevelDefinition
        {
            chapter = "Chapter 1: Hollow Fever", title = "Hold the Line",
            story = "ASHA: \"Keep your radio on while I trace your signal.\nHold out until I lock on.\"",
            outro = "ASHA: \"Got you. Your home is on my map.\nBad news: the dead can hear the signal too.\"",
            objective = LevelObjective.Survive, surviveSeconds = 60f,
            maxAlive = 5, spawnInterval = new Vector2(1.8f, 3f),
            runnerChance = 0.3f, bruteChance = 0.1f, spitterChance = 0.1f, crawlerChance = 0.1f, bonusAmmo = 15,
        },
        new LevelDefinition
        {
            chapter = "Chapter 1: Hollow Fever", title = "The Brute",
            story = "ASHA: \"That's Halden's security chief. The fever made him huge.\nIt will take more than one bullet.\"",
            outro = "ASHA: \"His keycard opens Lab B7. Patient Zero was never moved out of the lab.\nSomething down there is still alive.\"",
            objective = LevelObjective.Boss, zombieCount = 6,
            maxAlive = 4, runnerChance = 0.3f, bonusAmmo = 20,
        },

        // ---------- Chapter 2: Nightfall ----------
        new LevelDefinition
        {
            chapter = "Chapter 2: The Cure", title = "Nightfall",
            story = "ASHA: \"The power grid is gone and they hunt in the dark.\nWhen the siren goes, a horde is coming.\"",
            outro = "ASHA: \"The first cure batch failed. It slows the fever down but doesn't stop it.\nI need the original strain.\"",
            objective = LevelObjective.Eliminate, zombieCount = 14, speedMultiplier = 1.15f,
            maxAlive = 5, runnerChance = 0.35f, bruteChance = 0.1f, spitterChance = 0.12f, crawlerChance = 0.12f, hordeEvents = true, bonusAmmo = 5,
        },
        new LevelDefinition
        {
            chapter = "Chapter 2: The Cure", title = "Surrounded",
            story = "ASHA: \"I'm boosting your signal to draw the horde away from the survivor camps.\nYou're the bait. I'm sorry.\"",
            outro = "ASHA: \"The camps got out. Thanks to you.\nBut something big is following your signal now.\"",
            objective = LevelObjective.Survive, surviveSeconds = 75f, speedMultiplier = 1.2f,
            maxAlive = 7, spawnInterval = new Vector2(1.2f, 2.2f),
            runnerChance = 0.4f, bruteChance = 0.15f, spitterChance = 0.15f, crawlerChance = 0.15f, hordeEvents = true, bonusAmmo = 15,
        },
        new LevelDefinition
        {
            chapter = "Chapter 2: The Cure", title = "No Way Out",
            story = "ASHA: \"It's Patient Zero. It's coming to you, and it's bringing everything.\nEvery bullet counts.\"",
            outro = "ASHA: \"Daniel Okafor. Halden's first volunteer. He signed up to walk again.\nHis blood is the only cure we have.\"",
            objective = LevelObjective.Eliminate, zombieCount = 18, speedMultiplier = 1.3f,
            maxAlive = 6, spawnInterval = new Vector2(1.2f, 2.5f),
            runnerChance = 0.4f, bruteChance = 0.2f, spitterChance = 0.18f, crawlerChance = 0.15f, hordeEvents = true, bonusAmmo = 15,
        },
        new LevelDefinition
        {
            chapter = "Chapter 2: The Cure", title = "The Abomination",
            story = "ASHA: \"Put Patient Zero down and I'll get a team to take a sample.\nEnd this. Now.\"",
            outro = "ASHA: \"Sample secured. The antidote works.\"",
            objective = LevelObjective.Boss, zombieCount = 10, speedMultiplier = 1.2f,
            maxAlive = 5, runnerChance = 0.4f, bruteChance = 0.15f, spitterChance = 0.12f, bonusAmmo = 30,
        },
    };

    // first level of each chapter scene, in build order
    static readonly int[] ChapterFirstLevels = { 0, 4 };

    // the shotgun becomes available from this level on
    public const int ShotgunUnlockLevel = 1;

    public static int Count => Levels.Length;

    public static int SceneForLevel(int index)
    {
        int scene = 0;
        for (int i = 0; i < ChapterFirstLevels.Length; i++)
        {
            if (index >= ChapterFirstLevels[i]) scene = i;
        }
        return scene;
    }

    public static LevelDefinition Get(int index)
    {
        return Levels[Mathf.Clamp(index, 0, Levels.Length - 1)];
    }

    // the boss of chapter 1 is a big brute, the final boss is the abomination
    public static bool IsFinalBoss(int index)
    {
        return index == Levels.Length - 1;
    }
}

// Progress saved on the device between sessions.
public static class GameProgress
{
    const string UnlockedKey = "UnlockedLevel";
    const string HighScoreKey = "HighScore";
    const string LevelBestKey = "LevelBest_";

    // highest level index the player may start from
    public static int UnlockedLevel => Mathf.Clamp(PlayerPrefs.GetInt(UnlockedKey, 0), 0, LevelCatalog.Count - 1);

    public static int HighScore => PlayerPrefs.GetInt(HighScoreKey, 0);

    public static void Unlock(int levelIndex)
    {
        if (levelIndex <= UnlockedLevel || levelIndex >= LevelCatalog.Count) return;
        PlayerPrefs.SetInt(UnlockedKey, levelIndex);
        PlayerPrefs.Save();
    }

    // returns true when this is a new overall high score
    public static bool SubmitHighScore(int score)
    {
        if (score <= HighScore) return false;
        PlayerPrefs.SetInt(HighScoreKey, score);
        PlayerPrefs.Save();
        return true;
    }

    public static int LevelBest(int levelIndex)
    {
        return PlayerPrefs.GetInt(LevelBestKey + levelIndex, 0);
    }

    public static void SubmitLevelScore(int levelIndex, int levelScore)
    {
        if (levelScore <= LevelBest(levelIndex)) return;
        PlayerPrefs.SetInt(LevelBestKey + levelIndex, levelScore);
        PlayerPrefs.Save();
    }
}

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
    // the later kinds: armoured riot police, bursting bloaters, and screamers that call the horde
    public float riotChance;
    public float bloaterChance;
    public float screamerChance;
    // periodic bursts of zombies with a siren warning
    public bool hordeEvents;
    public int bonusAmmo;
    // a boss level's own boss: its name over the health bar and the goal shown at the top;
    // it wears riot armour. Empty for the Brute King and Dinesh.
    public string bossName;
    public string bossGoal;

    public LevelDefinition Copy() => (LevelDefinition)MemberwiseClone();

    // the chances stack, so past 1 some kinds could never spawn: shrink them all alike, leaving a few walkers
    public void FitChances()
    {
        float total = runnerChance + bruteChance + spitterChance + crawlerChance + riotChance + bloaterChance + screamerChance;
        if (total <= 0.95f) return;
        float fit = 0.95f / total;
        runnerChance *= fit;
        bruteChance *= fit;
        spitterChance *= fit;
        crawlerChance *= fit;
        riotChance *= fit;
        bloaterChance *= fit;
        screamerChance *= fit;
    }
}

public static class LevelCatalog
{
    public static readonly LevelDefinition[] Levels =
    {
        // ---------- Chapter 1: Hollow Fever ----------
        new LevelDefinition
        {
            chapter = "Chapter 1: Hollow Fever", title = "First Contact",
            story = "EMERGENCY BROADCAST: Halden trial patients have escaped. Stay indoors.\nToo late. Something is already in your home.",
            outro = "MIRA, your little sister: \"They're in the school. Jun barricaded us in the science lab.\nPlease come. Please.\"",
            objective = LevelObjective.Eliminate, zombieCount = 6,
            maxAlive = 3, spawnInterval = new Vector2(3f, 4.5f), bonusAmmo = 0,
        },
        new LevelDefinition
        {
            chapter = "Chapter 1: Hollow Fever", title = "They're Fast Now",
            story = "The newly turned are fast. Your phone keeps buzzing.\nStay alive. Mira needs you alive.",
            outro = "RADIO: \"I'm Dr Asha Rai, Halden Biotech. The fever doesn't kill people.\nIt wakes them up after they die. Do not go outside.\"",
            objective = LevelObjective.Eliminate, zombieCount = 10,
            maxAlive = 4, runnerChance = 0.35f, crawlerChance = 0.1f, bonusAmmo = 10,
        },
        new LevelDefinition
        {
            chapter = "Chapter 1: Hollow Fever", title = "Hold the Line",
            story = "ASHA: \"Keep your radio on while I trace your signal.\nHold out until I lock on.\"",
            outro = "ASHA: \"Got you, and I found Mira's phone at Halden Academy.\nBad news: the dead can hear your signal too.\"",
            objective = LevelObjective.Survive, surviveSeconds = 60f,
            maxAlive = 5, spawnInterval = new Vector2(1.8f, 3f), runnerChance = 0.3f, bruteChance = 0.1f, spitterChance = 0.1f, crawlerChance = 0.1f, bonusAmmo = 15,
        },
        new LevelDefinition
        {
            chapter = "Chapter 1: Hollow Fever", title = "The Brute",
            story = "ASHA: \"That's Halden's security chief. The fever made him huge.\nIt will take more than one bullet.\"",
            outro = "ASHA: \"His keycard opens Lab B7, under the school. That's where the trial ran.\nThat's where this started.\"",
            objective = LevelObjective.Boss, zombieCount = 6,
            maxAlive = 4, runnerChance = 0.3f, bonusAmmo = 20,
        },

        // ---------- Chapter 2: Halden Academy ----------
        new LevelDefinition
        {
            chapter = "Chapter 2: Halden Academy", title = "The Loudest Room",
            story = "MIRA: \"There are hundreds in the corridors. Jun says they follow noise.\"\nASHA: \"Then we give them a louder one. Your signal.\"",
            outro = "MIRA: \"It worked! They're leaving the corridor and Jun got us to the roof.\nSuraj says you're the coolest person he's never met.\"",
            objective = LevelObjective.Eliminate, zombieCount = 12, speedMultiplier = 1.1f,
            maxAlive = 5, runnerChance = 0.35f, bruteChance = 0.08f, spitterChance = 0.08f, crawlerChance = 0.1f, hordeEvents = true, bonusAmmo = 5,
        },
        new LevelDefinition
        {
            chapter = "Chapter 2: Halden Academy", title = "Roll Call",
            story = "MIRA: \"Twelve of us made it out of class.\nEvery minute you hold them, we move up one more floor.\"",
            outro = "MIRA: \"Eleven. Lila went back for her brother and didn't come out.\nI'm OK. I'm not OK.\"",
            objective = LevelObjective.Survive, surviveSeconds = 70f, speedMultiplier = 1.15f,
            maxAlive = 6, spawnInterval = new Vector2(1.4f, 2.4f), runnerChance = 0.4f, bruteChance = 0.1f, spitterChance = 0.12f, crawlerChance = 0.12f, hordeEvents = true, bonusAmmo = 15,
        },
        new LevelDefinition
        {
            chapter = "Chapter 2: Halden Academy", title = "Karki Sir",
            story = "ASHA: \"Mira says a teacher started this. Dinesh Karki, chemistry.\nHe was my trial's first volunteer.\"",
            outro = "MIRA: \"Karki Sir let us eat lunch in his lab. He used a wheelchair.\nYesterday I saw him walking.\"",
            objective = LevelObjective.Eliminate, zombieCount = 16, speedMultiplier = 1.2f,
            maxAlive = 6, spawnInterval = new Vector2(1.3f, 2.5f), runnerChance = 0.4f, bruteChance = 0.15f, spitterChance = 0.12f, crawlerChance = 0.15f, hordeEvents = true, bonusAmmo = 15,
        },
        new LevelDefinition
        {
            chapter = "Chapter 2: Halden Academy", title = "The Stairwell",
            story = "ASHA: \"Something huge is climbing the stairwell toward the kids.\nDraw it to you. Now.\"",
            outro = "ASHA: \"It turned toward your signal. The kids are safe on the roof.\nHelicopters can't fly at night. They have to last until dawn.\"",
            objective = LevelObjective.Boss, zombieCount = 8, speedMultiplier = 1.15f,
            maxAlive = 5, runnerChance = 0.4f, bruteChance = 0.1f, spitterChance = 0.1f, bonusAmmo = 25,
        },

        // ---------- Chapter 3: Nightfall ----------
        new LevelDefinition
        {
            chapter = "Chapter 3: Nightfall", title = "Lights Out",
            story = "ASHA: \"The grid is down, and they hunt better in the dark.\nListen for them. Listen for the siren.\"",
            outro = "MIRA: \"Suraj got scratched on the stairs. He says it's nothing.\nHe keeps laughing. He's sweating a lot.\"",
            objective = LevelObjective.Eliminate, zombieCount = 18, speedMultiplier = 1.2f,
            maxAlive = 6, spawnInterval = new Vector2(1.2f, 2.4f), runnerChance = 0.4f, bruteChance = 0.12f, spitterChance = 0.15f, crawlerChance = 0.15f, hordeEvents = true, bonusAmmo = 10,
        },
        new LevelDefinition
        {
            chapter = "Chapter 3: Nightfall", title = "Green Rain",
            story = "ASHA: \"Something new: the fever makes some of them spit acid.\nWhen you see green, move.\"",
            outro = "ASHA: \"I need blood from an early case to test a cure.\nMira, I'm so sorry. I mean Suraj.\"",
            objective = LevelObjective.Survive, surviveSeconds = 80f, speedMultiplier = 1.2f,
            maxAlive = 7, spawnInterval = new Vector2(1.2f, 2.2f), runnerChance = 0.3f, bruteChance = 0.1f, spitterChance = 0.3f, crawlerChance = 0.12f, hordeEvents = true, bonusAmmo = 15,
        },
        new LevelDefinition
        {
            chapter = "Chapter 3: Nightfall", title = "Suraj",
            story = "MIRA: \"Suraj is holding the door so we can reach the gym roof.\nHe said to tell you to keep shooting. So keep shooting.\"",
            outro = "MIRA: \"He made me take his blood sample before he locked himself in.\nHe drew a smiley face on the tube.\"",
            objective = LevelObjective.Eliminate, zombieCount = 20, speedMultiplier = 1.25f,
            maxAlive = 7, spawnInterval = new Vector2(1.1f, 2.2f), runnerChance = 0.33f, bruteChance = 0.12f, spitterChance = 0.15f, crawlerChance = 0.3f, hordeEvents = true, bonusAmmo = 15,
        },
        new LevelDefinition
        {
            chapter = "Chapter 3: Nightfall", title = "First Light",
            story = "ASHA: \"Sunrise in ninety seconds. The helicopters are already in the air.\nHold everything off until first light.\"",
            outro = "MIRA: \"We're in the air! I can see your street from up here.\nI can see all of them walking toward your house.\"",
            objective = LevelObjective.Survive, surviveSeconds = 90f, speedMultiplier = 1.3f,
            maxAlive = 8, spawnInterval = new Vector2(1f, 2f), runnerChance = 0.42f, bruteChance = 0.15f, spitterChance = 0.18f, crawlerChance = 0.15f, hordeEvents = true, bonusAmmo = 20,
        },

        // ---------- Chapter 4: The Cure ----------
        new LevelDefinition
        {
            chapter = "Chapter 4: The Cure", title = "Siege",
            story = "ASHA: \"Every infected in the district is following your signal.\nThe kids are safe. Now you're the one who needs saving.\"",
            outro = "ASHA: \"Suraj's sample held the fever back for six hours, then failed.\nI need the original strain. I need Dinesh.\"",
            objective = LevelObjective.Eliminate, zombieCount = 22, speedMultiplier = 1.3f,
            maxAlive = 7, spawnInterval = new Vector2(1f, 2f), runnerChance = 0.42f, bruteChance = 0.15f, spitterChance = 0.18f, crawlerChance = 0.15f, hordeEvents = true, bonusAmmo = 15,
        },
        new LevelDefinition
        {
            chapter = "Chapter 4: The Cure", title = "Day Nine",
            story = "ASHA: \"I found Dinesh's trial diary. Listen while you fight.\"\nDINESH: \"Day 9. My legs moved today. Asha cried. So did I.\"",
            outro = "DINESH: \"Day 14. The fever won't break. If I change, keep me away from the school.\"\nASHA: \"He knew. And I kept the trial going.\"",
            objective = LevelObjective.Survive, surviveSeconds = 90f, speedMultiplier = 1.3f,
            maxAlive = 8, spawnInterval = new Vector2(1f, 1.9f), runnerChance = 0.36f, bruteChance = 0.18f, spitterChance = 0.18f, crawlerChance = 0.18f, hordeEvents = true, bonusAmmo = 20,
        },
        new LevelDefinition
        {
            chapter = "Chapter 4: The Cure", title = "It's Learning",
            story = "ASHA: \"They're changing faster now. Brutes in every wave.\nThe fever is learning.\"",
            outro = "ASHA: \"I've told the army everything about Halden. They'll arrest me after this.\nFine. Just let me finish the cure first.\"",
            objective = LevelObjective.Eliminate, zombieCount = 24, speedMultiplier = 1.35f,
            maxAlive = 8, spawnInterval = new Vector2(1f, 1.9f), runnerChance = 0.3f, bruteChance = 0.3f, spitterChance = 0.15f, crawlerChance = 0.15f, hordeEvents = true, bonusAmmo = 20,
        },
        new LevelDefinition
        {
            chapter = "Chapter 4: The Cure", title = "The Warden",
            story = "ASHA: \"Halden's head of security guarded Lab B7. Now he's the biggest one yet.\nIt will take everything you have.\"",
            outro = "ASHA: \"Dinesh's tracker is moving. He's left the lab.\nHe's coming to your house. He's coming for the noise.\"",
            objective = LevelObjective.Boss, zombieCount = 10, speedMultiplier = 1.3f,
            maxAlive = 6, runnerChance = 0.45f, bruteChance = 0.15f, spitterChance = 0.15f, bonusAmmo = 30,
        },

        // ---------- Chapter 5: Patient Zero ----------
        new LevelDefinition
        {
            chapter = "Chapter 5: Patient Zero", title = "Everything Comes",
            story = "ASHA: \"He's pulling the whole city behind him like a tide.\nThin them out before he gets to you.\"",
            outro = "MIRA: \"Asha patched me into the radio.\nI'm not leaving you on your own this time.\"",
            objective = LevelObjective.Eliminate, zombieCount = 26, speedMultiplier = 1.35f,
            maxAlive = 8, spawnInterval = new Vector2(0.9f, 1.8f), runnerChance = 0.34f, bruteChance = 0.2f, spitterChance = 0.18f, crawlerChance = 0.18f, hordeEvents = true, bonusAmmo = 20,
        },
        new LevelDefinition
        {
            chapter = "Chapter 5: Patient Zero", title = "Don't Look Down",
            story = "MIRA: \"Remember teaching me to ride a bike? You kept saying don't look down.\nDon't look down.\"",
            outro = "ASHA: \"Dinesh is two streets away. Mira, don't listen to the next part.\nHe isn't a person any more. Don't hesitate.\"",
            objective = LevelObjective.Survive, surviveSeconds = 100f, speedMultiplier = 1.4f,
            maxAlive = 8, spawnInterval = new Vector2(0.9f, 1.7f), runnerChance = 0.32f, bruteChance = 0.2f, spitterChance = 0.2f, crawlerChance = 0.18f, hordeEvents = true, bonusAmmo = 25,
        },
        new LevelDefinition
        {
            chapter = "Chapter 5: Patient Zero", title = "Last Supplies",
            story = "ASHA: \"The army dropped everything we have on your roof.\nOne more wave between you and him.\"",
            outro = "MIRA: \"He's at your door. He's still wearing his lab coat.\nI'm sorry, Karki Sir.\"",
            objective = LevelObjective.Eliminate, zombieCount = 30, speedMultiplier = 1.4f,
            maxAlive = 8, spawnInterval = new Vector2(0.9f, 1.7f), runnerChance = 0.3f, bruteChance = 0.22f, spitterChance = 0.2f, crawlerChance = 0.18f, hordeEvents = true, bonusAmmo = 40,
        },
        new LevelDefinition
        {
            chapter = "Chapter 5: Patient Zero", title = "Patient Zero",
            story = "ASHA: \"Put Dinesh to rest. A team is standing by for the sample.\nHe asked for this on Day 14. Let him go.\"",
            outro = "ASHA: \"Sample secured. The antidote works.\"",
            objective = LevelObjective.Boss, zombieCount = 12, speedMultiplier = 1.3f,
            maxAlive = 6, runnerChance = 0.45f, bruteChance = 0.2f, spitterChance = 0.15f, bonusAmmo = 30,
        },
        // ---------- Chapter 6: The Seven Trials ----------
        // each level brings in one of the later kinds: riot police, bloaters, screamers, then their commander
        new LevelDefinition
        {
            chapter = "Chapter 6: The Seven Trials", title = "Trial Two",
            story = "ASHA: \"Halden's second trial was on the city's riot police.\nTheir vests still stop bullets. Their visors cracked long ago.\"",
            outro = "SURAJ: \"Asha says I'm too weak to help. I say I'm the only one who's had the cure.\nShe said fine. Then she gave me the radio and a very long list.\"",
            objective = LevelObjective.Eliminate, zombieCount = 26, speedMultiplier = 1.35f,
            maxAlive = 8, spawnInterval = new Vector2(0.9f, 1.8f), runnerChance = 0.3f, bruteChance = 0.1f, spitterChance = 0.12f, crawlerChance = 0.12f,
            riotChance = 0.28f, hordeEvents = true, bonusAmmo = 25,
        },
        new LevelDefinition
        {
            chapter = "Chapter 6: The Seven Trials", title = "Swollen",
            story = "ASHA: \"Trial Three promised to clean the blood. It filled them with acid instead.\nWhen a swollen one falls, don't be standing next to it.\"",
            outro = "SURAJ: \"Found Trial Four in Asha's files. Voice therapy, for singers.\nI really don't like where this is going.\"",
            objective = LevelObjective.Survive, surviveSeconds = 100f, speedMultiplier = 1.35f,
            maxAlive = 8, spawnInterval = new Vector2(0.9f, 1.8f), runnerChance = 0.3f, bruteChance = 0.1f, spitterChance = 0.1f, crawlerChance = 0.12f,
            bloaterChance = 0.26f, riotChance = 0.08f, hordeEvents = true, bonusAmmo = 25,
        },
        new LevelDefinition
        {
            chapter = "Chapter 6: The Seven Trials", title = "The Choir",
            story = "MIRA: \"Some of them scream now, and everything nearby comes running.\nShoot the screamers first. Please.\"",
            outro = "ASHA: \"Every trial was tested in Halden Tower, downtown.\nThe last samples are on the top floor. So is their commander.\"",
            objective = LevelObjective.Eliminate, zombieCount = 30, speedMultiplier = 1.4f,
            maxAlive = 8, spawnInterval = new Vector2(0.9f, 1.7f), runnerChance = 0.3f, bruteChance = 0.12f, spitterChance = 0.12f, crawlerChance = 0.12f,
            screamerChance = 0.2f, bloaterChance = 0.1f, riotChance = 0.1f, hordeEvents = true, bonusAmmo = 30,
        },
        new LevelDefinition
        {
            chapter = "Chapter 6: The Seven Trials", title = "The Commander",
            story = "ASHA: \"The riot squad's commander volunteered first, like Dinesh did.\nHis armour is thicker than his men's. Aim for the head.\"",
            outro = "ASHA: \"That's the last of the samples. All seven trials end tonight.\nGo home. Sleep. You've earned it.\"",
            objective = LevelObjective.Boss, zombieCount = 12, speedMultiplier = 1.35f,
            maxAlive = 6, runnerChance = 0.35f, bruteChance = 0.15f, riotChance = 0.2f, bloaterChance = 0.1f, bonusAmmo = 35,
            bossName = "THE COMMANDER", bossGoal = "Take down the Commander",
        },
    };

    // Dinesh's level: the end of the first story, and the boss that is Dinesh himself
    public const int DineshLevel = 19;

    // the later kinds join as the story goes on: bloaters from level 4, screamers from 7, riot police from 10
    static LevelCatalog()
    {
        for (int i = 0; i < Levels.Length; i++)
        {
            LevelDefinition level = Levels[i];
            // a level that already has more of a kind keeps it
            if (i >= 3) level.bloaterChance = Mathf.Max(level.bloaterChance, Mathf.Min(0.05f + (i - 3) * 0.003f, 0.08f));
            if (i >= 6) level.screamerChance = Mathf.Max(level.screamerChance, Mathf.Min(0.04f + (i - 6) * 0.002f, 0.06f));
            if (i >= 9) level.riotChance = Mathf.Max(level.riotChance, Mathf.Min(0.06f + (i - 9) * 0.004f, 0.1f));
            level.FitChances();
        }
    }

    // first level of each chapter scene, in build order
    static readonly int[] ChapterFirstLevels = { 0, 4 };

    // the shotgun becomes available from this level on
    public const int ShotgunUnlockLevel = 1;

    // everyone together after Dinesh's level, and the hook for Chapter 6
    public const string Ending =
        "MIRA: \"Suraj got the first dose. He's awake and already making jokes.\"\n" +
        "SURAJ: \"So you're the one who kept shooting. Coolest person I've never met.\"\n" +
        "ASHA: \"One more thing. Halden ran seven trials, not one.\"";

    // after the last level, when every trial is over
    public const string FinalEnding =
        "MIRA: \"The radio's been quiet for an hour. I keep checking it's switched on.\"\n" +
        "SURAJ: \"Quiet is boring. I miss the screaming. Kidding. Mostly.\"\n" +
        "ASHA: \"Halden is closed. Tomorrow I tell the court everything. Tonight, we sleep.\"";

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

    // Dinesh Karki is the boss of his level; the other boss levels have the Brute King or their own boss
    public static bool IsFinalBoss(int index)
    {
        return index == DineshLevel;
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

    // those who beat Dinesh before Chapter 6 existed go straight on to it
    public static void OpenNewChapter(bool beatDinesh)
    {
        if (beatDinesh && UnlockedLevel == LevelCatalog.DineshLevel) Unlock(LevelCatalog.DineshLevel + 1);
    }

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

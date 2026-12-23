using UnityEngine;

// Lets the people in the story notice the fight. FightStory plays the lines every player hears; this adds the
// ones that depend on what this player just did, what they chose before and how they behaved on the first night.
// It never talks over the story, and never says two things close together.
public class LivingStory : GameSystem
{
    const float Rest = 24f;
    const float HurtBelow = 0.28f, StreakAt = 8;
    const float QuietAfter = 11f;
    const string SaidKey = "Live_", PauseKey = "Live_Pauses";

    readonly int[] said = new int[LiveLines.All.Length];
    // each kind of moment once a level
    readonly bool[] used = new bool[System.Enum.GetValues(typeof(Moment)).Length];
    float restUntil, lastEvent;
    bool pauseSaid, returning, playing;

    bool Telling => Flow.IsPlaying && playing;

    protected override void OnBind()
    {
        for (int i = 0; i < said.Length; i++) said[i] = PlayerPrefs.GetInt(SaidKey + i, 0);
        Flow.LevelPrepared += retry => returning = retry;
        Flow.LevelStarted += () =>
        {
            LevelDefinition level = Flow.Level;
            playing = level != null && Flow.Encounter == null && level.objective != LevelObjective.Endless && level.objective != LevelObjective.Hunt;
            System.Array.Clear(used, 0, used.Length);
            pauseSaid = false;
            lastEvent = Time.time;
            restUntil = Time.time + (returning ? 5f : 12f);
        };
        Spawner.ZombieKilled += _ => lastEvent = Time.time;
    }

    void Update()
    {
        if (!Telling || Time.time < restUntil || Game.Infection.Bitten || Spawner.BossAlive) return;

        if (returning)
        {
            returning = false;
            Tell(Moment.Return);
        }
        else if (Player.Current > 0f && Player.Current < Player.Max * HurtBelow) Tell(Moment.Hurt);
        else if (Flow.Combo >= StreakAt) Tell(Moment.Streak);
        else if (Spawner.Alive.Count == 1 && Flow.Progress > 0.8f && Flow.Level.objective == LevelObjective.Eliminate) Tell(Moment.LastOne);
        else if (Time.time - lastEvent > QuietAfter && Spawner.Alive.Count <= 1) Tell(Moment.Quiet);
    }

    void Tell(Moment moment)
    {
        if (used[(int)moment]) return;
        int pick = LiveLines.Pick(moment, Flow.CurrentLevelIndex, IsTrue, said);
        if (pick < 0)
        {
            used[(int)moment] = true;
            return;
        }
        // the story is talking: the moment may still be there when it has finished
        LiveLine line = LiveLines.All[pick];
        if (!Game.Story.TrySay(line.speaker, line.line)) return;
        used[(int)moment] = true;
        PlayerPrefs.SetInt(SaidKey + pick, ++said[pick]);
        restUntil = Time.time + Rest;
    }

    // one of the dead reached the player and stopped
    public void OnPaused(ZombieController zombie)
    {
        lastEvent = Time.time;
        // everything goes quiet with it
        GameAudio.Play(GameAudio.Heartbeat, 0.8f, 0.7f);
        if (!Telling || pauseSaid) return;
        int heard = PlayerPrefs.GetInt(PauseKey, 0);
        if (!LiveLines.Pause(heard, Flow.CurrentLevelIndex, out LiveLine line) || !Game.Story.TrySay(line.speaker, line.line)) return;
        pauseSaid = true;
        PlayerPrefs.SetInt(PauseKey, heard + 1);
        restUntil = Time.time + Rest;
    }

    static bool IsTrue(Because because)
    {
        switch (because)
        {
            case Because.OpenedDoor: return StoryChoices.OpenedDoor;
            case Because.ShutDoor: return StoryChoices.ShutDoor;
            case Because.SavedLila: return StoryChoices.SavedLila;
            case Because.LostLila: return StoryChoices.Made(ChoiceId.Lila) && !StoryChoices.SavedLila;
            case Because.ToldMira: return StoryChoices.ToldMira;
            case Because.LiedToMira: return StoryChoices.Second(ChoiceId.Suraj);
            case Because.Ghost: return NightOne.Done && NightOne.Nature == Nature.Ghost;
            case Because.Fighter: return NightOne.Done && NightOne.Nature == Nature.Fighter;
            default: return true;
        }
    }
}

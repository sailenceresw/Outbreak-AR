using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using GameState = GameControllerScript.GameState;

// The run from start to end: scanning, level intros, objectives, level complete, victory, death and retry.
// Owns the game state, the current level and the run's score and stats.
public class LevelFlowManager : GameSystem
{
    const float ComboWindow = 2.5f;
    const int MaxCombo = 5;

    public event System.Action<GameState> StateChanged;
    // a level is being set up (true on a retry); its fight hasn't started yet
    public event System.Action<bool> LevelPrepared;
    // the level intro is over and zombies start rising
    public event System.Action LevelStarted;

    GameState state = GameState.Intro;
    public GameState State => state;
    public bool IsPlaying => state == GameState.Playing;

    public int CurrentLevelIndex { get; private set; }
    public LevelDefinition Level { get; private set; }
    // the current fight is a map site rather than a campaign level
    public SiteEncounter Encounter { get; private set; }

    public int Score { get; private set; }
    public int Combo { get; private set; }
    public int ZombiesKilled { get; private set; }
    public int RunKills { get; private set; }
    public int ShotsFired { get; private set; }
    public int ShotsHit { get; private set; }

    int startLevelIndex;
    // getting up again is offered once per attempt
    bool gotUp;
    bool levelChosen;
    int levelStartScore;
    int levelStartShots, levelStartHits;
    // stars just earned, for the banner
    int newStars;
    float surviveTimeLeft;
    // sparing a boss: how long the player has held fire, and its health then
    float heldFire, sparedHealth;
    const float SpareBelow = 0.3f, HoldFireSeconds = 5f;
    float lastKillTime;
    Coroutine timeRoutine;

    protected override void OnBind()
    {
        Spawner.ZombieKilled += OnZombieKilled;
        Capture.ZombieCaptured += OnZombieCaptured;
        // shot or trapped, the first one is dealt with
        Spawner.ZombieKilled += OnFirstKill;
        Capture.ZombieCaptured += OnFirstKill;
        Player.Died += OnPlayerDied;
    }

    public void SetState(GameState value)
    {
        if (state == value) return;
        state = value;
        StateChanged?.Invoke(value);
    }

    // reads how the scene was entered and sets up the run; returns true when the greeting is skipped
    public bool Setup()
    {
        SceneFlow.StartRequest request = Scenes.ConsumeStartRequest(Game.firstLevel);
        Encounter = request.encounter;
        startLevelIndex = request.startLevel;

        if (request.continuingChapter)
        {
            Scenes.RestoreCarriedRun(startLevelIndex);
        }
        else
        {
            ResetLoadout(startLevelIndex);
        }

        // the greeting only plays on a fresh start, later visits go straight to scanning
        bool skipGreeting = request.fromLevelSelect || request.continuingChapter;
        levelChosen = skipGreeting;

        Player.Refill();
        ZombiesKilled = 0;
        Level = LevelCatalog.Get(startLevelIndex);
        SetState(skipGreeting ? GameState.Scanning : GameState.Intro);
        return skipGreeting;
    }

    // starting loadout and stats for a fresh run from the given level
    void ResetLoadout(int levelIndex)
    {
        // the shop may have changed what's equipped since the last run
        Weapons.LoadEquipped();
        RunPerks.Reset();
        Score = 0;
        Weapons.ResetLoadout(levelIndex);
        RunKills = ShotsFired = ShotsHit = 0;
    }

    public void RestoreRun(int score, int kills, int shotsFired, int shotsHit)
    {
        Score = score;
        RunKills = kills;
        ShotsFired = shotsFired;
        ShotsHit = shotsHit;
    }

    // ---------- Starting a run ----------

    // Nobody has played here yet. They see a zombie first and find out why second: a glance around the room is enough
    // to start, one walker comes, and the opening scene plays once it's down.
    public bool FirstTime => Encounter == null && !Game.Night.Pending && GameProgress.UnlockedLevel == 0 && !TutorialCoach.Done;
    // only the first walker may come until the scene has been told
    public bool FirstTaste { get; private set; }
    // a scene in the middle of a fight, which goes on afterwards
    public bool Interlude { get; private set; }
    bool openingOwed;
    // for the play report: how long people take over the scan and the first fight, and each level
    float scanStarted, levelStarted;

    void OnFirstKill(ZombieController _)
    {
        if (!FirstTaste || Interlude) return;
        Track.Event("first_kill", "seconds", Since(scanStarted));
        StartCoroutine(TellOpening());
    }

    static int Since(float then) => Mathf.RoundToInt(Time.realtimeSinceStartup - then);

    // level: what the player sees, counted from 1; 0 for a fight outside the story
    void ReportEnd(bool won)
    {
        Track.Event("level_end", "level", Encounter == null ? CurrentLevelIndex + 1 : 0, "won", won, "seconds", Since(levelStarted),
            "progress", Mathf.RoundToInt(Progress * 100f), "health", Mathf.RoundToInt(100f * Player.Current / Mathf.Max(Player.Max, 1f)));
    }

    IEnumerator TellOpening()
    {
        Interlude = true;
        // long enough to see it fall
        yield return new WaitForSeconds(1.8f);
        if (IsPlaying)
        {
            SetState(GameState.LevelIntro);
            yield return PlayStory(StoryScript.Opening(0), "1. " + Level.title, "CONTINUE");
            openingOwed = false;
            FirstTaste = false;
            SetState(GameState.Playing);
            ShowMessage("MORE ARE COMING", 1.6f, UIStyle.Blood);
        }
        FirstTaste = false;
        Interlude = false;
    }

    // the greeting's continue button: on to scanning the room
    public void EnterScanning()
    {
        SetState(GameState.Scanning);
        scanStarted = Time.realtimeSinceStartup;
        Track.Event("scan_start", "first", FirstTime);
        SetActiveSafe(Game.greetingPrompt, false);
        SetActiveSafe(Game.scanPrompt, true);
        UI.SetPlanesVisible(true);
    }

    // the scan prompt's start button
    public void OnStartPressed()
    {
        if (state != GameState.Intro && state != GameState.Scanning) return;
        Track.Event("scan_done", "seconds", Since(scanStarted), "floor", ARWorld.HasRealFloor);
        SetActiveSafe(Game.scanPrompt, false);
        // the first night only needed the room
        if (Game.Night.Pending)
        {
            Game.Night.Begin();
            return;
        }

        // returning players pick where to start; first-timers go straight in
        Canvas canvas = Game.playerHealthText != null ? Game.playerHealthText.canvas : null;
        if (!levelChosen && GameProgress.UnlockedLevel > 0 && canvas != null)
        {
            levelChosen = true;
            LevelSelectMenu.Show(canvas.rootCanvas, Game.playerHealthText, OnLevelSelected, () =>
            {
                // backed out: back to the scan prompt, which asks again next time
                levelChosen = false;
                SetActiveSafe(Game.scanPrompt, true);
            });
            return;
        }

        StartRun(startLevelIndex);
    }

    void OnLevelSelected(int index)
    {
        if (Scenes.OpenLevelInItsScene(index)) return;

        startLevelIndex = index;
        ResetLoadout(index);
        StartRun(index);
    }

    // a level picked from home: scan the room next, then fight
    public void ChooseLevel(int index)
    {
        if (Scenes.OpenLevelInItsScene(index)) return;

        startLevelIndex = index;
        ResetLoadout(index);
        levelChosen = true;
        UI.HideHomeScreen();
        EnterScanning();
    }

    // a story scene over the paused level, until the player moves on
    IEnumerator PlayStory(StoryScene scene, string title, string button)
    {
        TMP_Text template = Game.playerHealthText;
        if (template == null || scene == null) yield break;

        bool watched = false;
        StoryPlayer.Show(template, scene, Level.chapter, title, button, () => watched = true);
        while (!watched) yield return null;
    }

    // three upgrades to choose from; the fight waits for the player's pick
    IEnumerator ChoosePerk()
    {
        TMP_Text template = Game.playerHealthText;
        Canvas canvas = template != null ? template.canvas : null;
        System.Collections.Generic.List<PerkId> offer = RunPerks.Offer(Player.Current < Player.Max * 0.75f, n => Random.Range(0, n));
        if (canvas == null || offer.Count == 0) yield break;

        GameState before = state;
        bool picked = false;
        PerkPicker.Show(canvas.rootCanvas, template, offer, id =>
        {
            RunPerks.Take(id);
            if (id == PerkId.PatchUp) Player.Heal(RunPerks.NextValue(id));
            ShowMessage(RunPerks.Get(id).name.ToUpper(), 1.5f, UIStyle.Gold);
            picked = true;
        });
        // dying to acid already in the air takes the cards away again
        while (!picked && state == before) yield return null;
        PerkPicker.CloseOpen();
    }

    void StartRun(int index)
    {
        SetActiveSafe(Game.gun, true);
        SetActiveSafe(Game.shootButton, true);
        Weapons.RefreshCrosshair();
        StartCoroutine(BeginLevel(index, false));
    }

    // ---------- Levels ----------

    IEnumerator BeginLevel(int index, bool isRetry)
    {
        CurrentLevelIndex = index;
        Level = Encounter != null ? Encounter.level : StoryChoices.Adjust(index, LevelCatalog.Get(index));
        gotUp = false;
        heldFire = 0f;
        sparedHealth = float.MaxValue;
        SetState(GameState.LevelIntro);
        Interlude = false;
        FirstTaste = FirstTime && index == 0 && !isRetry;
        if (FirstTaste) openingOwed = true;
        UI.SetPlanesVisible(false);
        // the HUD is hidden on the scan screen; it has to be live before the level banner starts
        if (Hud != null) Hud.SetVisible(true);

        bool newWeapon = Weapons.PrepareForLevel(index, isRetry, startLevelIndex, Level.bonusAmmo);
        UI.ShowCombatButtons(Weapons.HeavyUnlocked);
        if (Encounter == null) GameProgress.Unlock(index);

        // shop items kick in at the start of a level (not on a retry, so they aren't wasted twice)
        string itemNote = isRetry ? string.Empty : Weapons.UseLevelStartItems();

        levelStartScore = Score;
        levelStartShots = ShotsFired;
        levelStartHits = ShotsHit;
        Weapons.SnapshotLevelStart();

        ZombiesKilled = 0;
        surviveTimeLeft = Level.surviveSeconds;
        // Endless always starts (and restarts) on wave 1
        if (Level.objective == LevelObjective.Endless)
        {
            Wave = 1;
            waveBreak = false;
            RunPerks.Reset();
            GameModes.ApplyWave(Level, Wave);
        }
        LevelPrepared?.Invoke(isRetry);

        // the story waits for the player; a retry has already read it
        bool storyPage = Encounter == null && !FirstTaste && (!isRetry || openingOwed && index == 0);
        openingOwed = openingOwed && !storyPage;
        if (storyPage) yield return PlayStory(StoryChoices.Opening(index) ?? StoryScript.Opening(index), (index + 1) + ". " + Level.title, "START LEVEL");

        // what an earlier choice does to this fight
        string because = Encounter == null ? StoryChoices.Note(index) : null;
        if (because != null) itemNote += "\n<color=#66E6FF>" + because + "</color>";

        if (Hud != null)
        {
            Hud.SetCrosshairVisible(true);
            Hud.HideBoss();
            Hud.SetObjective(string.Empty);
            Hud.ShowBanner(Encounter != null ? Level.title.ToUpper() : "LEVEL " + (index + 1) + ": " + Level.title.ToUpper(),
                "<color=#9A9A9A>" + Level.chapter + "</color>" + (storyPage || FirstTaste ? string.Empty : "\n" + Level.story) +
                "\n\n<color=#FFC832>" + ObjectiveDescription() + "</color>" +
                (newWeapon ? "\n<color=#FF8C32>NEW WEAPON: " + Weapons.Heavy.name.ToUpper() + "  -  tap SWAP</color>" : "") +
                itemNote, FirstTaste ? 1.4f : 3.5f);
        }
        GameAudio.Play(GameAudio.Impact, 0.9f);
        if (newWeapon) GameAudio.Play(GameAudio.PowerUp, 0.7f, 0.8f);

        yield return new WaitForSeconds(FirstTaste ? 1.6f : 4.2f);

        levelStarted = Time.realtimeSinceStartup;
        Track.Event("level_start", "level", Encounter == null ? index + 1 : 0, "retry", isRetry);
        SetState(GameState.Playing);
        LevelStarted?.Invoke();
        ShowMessage("GO!", 1f);
    }

    string ObjectiveDescription()
    {
        switch (Level.objective)
        {
            case LevelObjective.Survive:
                return "Survive for " + Mathf.RoundToInt(Level.surviveSeconds) + " seconds";
            case LevelObjective.Boss:
                if (Encounter != null) return "Destroy the nest's guardian";
                if (!string.IsNullOrEmpty(Level.bossGoal)) return Level.bossGoal;
                return LevelCatalog.IsFinalBoss(CurrentLevelIndex) ? "Put Dinesh Karki to rest" : "Defeat the Brute King";
            case LevelObjective.Endless:
                return "Survive as many waves as you can";
            case LevelObjective.Hunt:
                return "Find and kill " + Level.zombieCount + " hidden zombies";
            default:
                return "Eliminate " + Level.zombieCount + " zombies";
        }
    }

    // how far through the level the player is, 0 to 1: kills, time survived, or the boss worn down
    public float Progress
    {
        get
        {
            if (Level == null) return 0f;
            switch (Level.objective)
            {
                case LevelObjective.Survive:
                    return Level.surviveSeconds > 0f ? Mathf.Clamp01(1f - surviveTimeLeft / Level.surviveSeconds) : 0f;
                case LevelObjective.Boss:
                    ZombieController boss = Spawner.Boss;
                    if (Spawner.BossSpawned && boss != null)
                    {
                        return 0.4f + 0.6f * Mathf.Clamp01(1f - boss.zombieHealth / Mathf.Max(1f, boss.MaxHealth));
                    }
                    return Level.zombieCount > 0 ? 0.4f * Mathf.Clamp01((float)ZombiesKilled / Level.zombieCount) : 0f;
                default:
                    return Level.zombieCount > 0 ? Mathf.Clamp01((float)ZombiesKilled / Level.zombieCount) : 0f;
            }
        }
    }

    public void TickObjective()
    {
        string objective;
        switch (Level.objective)
        {
            case LevelObjective.Endless:
                if (waveBreak)
                {
                    objective = "WAVE " + (Wave + 1) + " INCOMING";
                    break;
                }
                objective = "WAVE " + Wave + "   LEFT " + Mathf.Max(Level.zombieCount - ZombiesKilled, 0);
                if (ZombiesKilled >= Level.zombieCount) StartCoroutine(NextWave());
                break;

            case LevelObjective.Hunt:
                objective = "HUNT   " + Mathf.Max(Level.zombieCount - ZombiesKilled, 0) + " LEFT";
                if (ZombiesKilled >= Level.zombieCount)
                {
                    CompleteLevel();
                    return;
                }
                break;

            case LevelObjective.Survive:
                surviveTimeLeft -= Time.deltaTime;
                int seconds = Mathf.CeilToInt(Mathf.Max(surviveTimeLeft, 0f));
                string time = (seconds / 60) + ":" + (seconds % 60).ToString("00");
                objective = seconds <= 10 ? "SURVIVE  <color=#FF4040>" + time + "</color>" : "SURVIVE  " + time;
                if (surviveTimeLeft <= 0f)
                {
                    CompleteLevel();
                    return;
                }
                break;

            case LevelObjective.Boss:
                objective = "DEFEAT THE BOSS";
                if (Spawner.BossSpawned)
                {
                    ZombieController boss = Spawner.Boss;
                    if (boss == null || boss.IsDead)
                    {
                        if (Encounter == null && StoryChoices.SparingBoss(CurrentLevelIndex))
                        {
                            // meant to stop, and didn't: the story goes on from what happened, not from what was meant
                            StoryChoices.Make(ChoiceId.Dinesh, true);
                            ShowMessage("You didn't stop in time", 2.5f, UIStyle.Dim);
                        }
                        CompleteLevel();
                        return;
                    }
                    if (Encounter == null && StoryChoices.SparingBoss(CurrentLevelIndex) && boss.HealthFraction <= SpareBelow)
                    {
                        // he stands there, listening; any hit starts the wait again
                        boss.Stun(0.5f);
                        heldFire = boss.zombieHealth < sparedHealth ? 0f : heldFire + Time.deltaTime;
                        sparedHealth = boss.zombieHealth;
                        if (heldFire >= HoldFireSeconds)
                        {
                            Spawner.SpareBoss();
                            CompleteLevel();
                            return;
                        }
                        objective = "<color=#66E6FF>HE'S LISTENING. DON'T SHOOT HIM  " + Mathf.CeilToInt(HoldFireSeconds - heldFire) + "</color>";
                    }
                    if (Hud != null) Hud.SetBoss(boss.DisplayName + (boss.IsEnraged ? "  [ENRAGED]" : ""), boss.zombieHealth / boss.MaxHealth);
                }
                break;

            default:
                objective = "ZOMBIES LEFT: " + Mathf.Max(Level.zombieCount - ZombiesKilled, 0);
                if (ZombiesKilled >= Level.zombieCount)
                {
                    CompleteLevel();
                    return;
                }
                break;
        }

        if (Hud != null) Hud.SetObjective(objective + Pickups.PowerUpStatus());
    }

    // ---------- Endless waves ----------

    public int Wave { get; private set; }
    bool waveBreak;

    // a short breather, then the next, harder wave
    IEnumerator NextWave()
    {
        waveBreak = true;
        int cleared = Wave;
        Progression.AwardXP(15 * cleared);
        Player.Heal(20f);
        GameAudio.Play(GameAudio.Fanfare, 0.6f, 1.15f);
        if (Hud != null) Hud.ShowBanner("WAVE " + cleared + " CLEARED", "+20 health\n<color=#FFC832>Wave " + (cleared + 1) + " in " +
            Mathf.RoundToInt(GameModes.WaveBreakSeconds) + " seconds</color>", 3f);

        // the break is counted from the pick
        yield return new WaitForSeconds(1.5f);
        if (!IsPlaying) yield break;
        yield return ChoosePerk();
        if (!IsPlaying) yield break;

        Wave = cleared + 1;
        GameModes.ApplyWave(Level, Wave);
        ZombiesKilled = 0;
        Spawner.StartWave(GameModes.WaveBreakSeconds);

        yield return new WaitForSeconds(GameModes.WaveBreakSeconds);
        if (!IsPlaying) yield break;
        waveBreak = false;
        GameAudio.Play(GameAudio.Siren, 0.4f, 1.1f);
        ShowMessage("WAVE " + Wave, 1.5f, new Color(1f, 0.35f, 0.25f));
    }

    void CompleteLevel()
    {
        ReportEnd(true);
        SetState(GameState.LevelComplete);
        StartCoroutine(LevelCompleteSequence());
    }

    IEnumerator LevelCompleteSequence()
    {
        // the final kill plays out in slow motion
        PlayTimeEffect(0.3f, 1.3f);

        if (Encounter != null)
        {
            yield return SiteClearedSequence();
            yield break;
        }

        Spawner.CollapseAll();

        int healthBonus = AwardLevelRewards();

        float bannerSeconds = ShowLevelClearedBanner(healthBonus);
        yield return new WaitForSeconds(bannerSeconds + 0.8f);
        yield return PlayStory(StoryScript.Closing(CurrentLevelIndex), Level.title, "CONTINUE");

        yield return TakeTurn();
        if (Track.ShouldAsk && Game.playerHealthText != null)
        {
            bool answered = false;
            ShareDataPrompt.Show(Game.playerHealthText.canvas.rootCanvas, Game.playerHealthText, () => answered = true);
            while (!answered) yield return null;
        }
        int next = CurrentLevelIndex + 1;
        // the first story ends with Dinesh, then Chapter 6 picks up its last line
        if (CurrentLevelIndex == LevelCatalog.DineshLevel && next < LevelCatalog.Count)
        {
            yield return PlayStory(StoryScript.Ending(), "The antidote is real", "CONTINUE");
        }
        if (next < LevelCatalog.Count)
        {
            bool ready = false;
            Earning.Between(() => ready = true);
            while (!ready) yield return null;
            Earning.BeginAds();
        }
        if (next < LevelCatalog.Count) yield return ChoosePerk();
        // the last chapter scene plays on through every remaining level of the campaign
        bool lastScene = !Scenes.HasNextChapterScene;
        if (next < LevelCatalog.Count && (next <= Game.lastLevel || lastScene))
        {
            Player.Heal(Game.healBetweenLevels + StoryChoices.ExtraHealing(CurrentLevelIndex));
            yield return BeginLevel(next, false);
        }
        else if (next < LevelCatalog.Count && Scenes.HasNextChapterScene)
        {
            // next chapter lives in the next scene
            Scenes.CarryRunToNextChapter();
            GameProgress.SubmitHighScore(Score);
            if (Hud != null) Hud.ShowBanner("CHAPTER COMPLETE", "Next: Halden Academy. Mira is counting on you...", 0f);
            yield return new WaitForSeconds(2.5f);
            yield return Scenes.LoadNextChapter();
        }
        else
        {
            yield return Victory();
        }
    }

    // what an earlier choice led to, then the next one to make
    IEnumerator TakeTurn()
    {
        yield return PlayStory(StoryChoices.Aftermath(CurrentLevelIndex), Level.title, "CONTINUE");

        StoryChoice choice = StoryChoices.AfterLevel(CurrentLevelIndex);
        if (choice == null || Game.playerHealthText == null) yield break;
        bool answered = false, first = false;
        StoryPlayer.Ask(Game.playerHealthText, choice, Level.chapter, pick =>
        {
            first = pick;
            answered = true;
        });
        while (!answered) yield return null;
        StoryChoices.Make(choice.id, first);
        yield return PlayStory(first ? choice.firstAnswer : choice.secondAnswer, first ? choice.first : choice.second, "CONTINUE");
    }

    // "LEVEL CLEARED" (or "CHAPTER COMPLETE") with the bonus; returns how long it stays up
    float ShowLevelClearedBanner(int healthBonus)
    {
        const float seconds = 3.6f;
        if (Hud == null) return seconds;

        // the story's chapters don't line up with scenes, so a chapter can end mid-scene
        int following = CurrentLevelIndex + 1;
        bool chapterEnds = following < LevelCatalog.Count && LevelCatalog.Get(following).chapter != Level.chapter;

        Hud.HideBoss();
        Hud.SetObjective(string.Empty);
        Hud.ShowBanner(chapterEnds ? "CHAPTER COMPLETE" : "LEVEL CLEARED",
            "Score  " + Score.ToString("N0") + "   <color=#9A9A9A>health bonus " + healthBonus + "</color>" + StarLine() +
            "\n<color=#78C2F2>" + NextUnlock.Line() + "</color>", seconds);
        return seconds;
    }

    // how many stars this level has now, and what the next one takes
    string StarLine()
    {
        string next = LevelStars.Next(CurrentLevelIndex);
        return "\n<color=#FFC832>" + LevelStars.Count(CurrentLevelIndex) + " of " + LevelStars.PerLevel + " stars" +
            (newStars > 0 ? "  +" + newStars * LevelStars.SupplyPerStar + " SP" : string.Empty) + "</color>" +
            (next != null ? "   <color=#9A9A9A>Next star: " + next + "</color>" : string.Empty);
    }

    // how near it was, when it was near; dying two zombies from the end is a reason to try again
    string SoClose()
    {
        if (Progress < 0.6f) return string.Empty;
        switch (Level.objective)
        {
            case LevelObjective.Survive:
                return "   <color=#FFC832>" + Mathf.CeilToInt(Mathf.Max(surviveTimeLeft, 1f)) + " seconds from the end</color>";
            case LevelObjective.Boss:
                return Spawner.BossAlive ? "   <color=#FFC832>The boss had " + Mathf.CeilToInt(Spawner.Boss.HealthFraction * 100f) + "% left</color>" : string.Empty;
            case LevelObjective.Endless:
                return string.Empty;
            default:
                int left = Mathf.Max(Level.zombieCount - ZombiesKilled, 1);
                return "   <color=#FFC832>" + (left == 1 ? "One zombie" : left + " zombies") + " from the end</color>";
        }
    }

    // score, unlocks, missions, stats and XP for a cleared campaign level; returns the health bonus
    int AwardLevelRewards()
    {
        int healthBonus = Mathf.RoundToInt(Player.Current) * 10;
        AddScore(healthBonus);
        GameAudio.Play(GameAudio.Fanfare, 0.8f);

        GameProgress.SubmitLevelScore(CurrentLevelIndex, Score - levelStartScore);
        GameProgress.Unlock(CurrentLevelIndex + 1);
        AdRules.FightFinished();
        int shots = ShotsFired - levelStartShots;
        newStars = LevelStars.Finish(CurrentLevelIndex, Player.Current / Mathf.Max(Player.Max, 1f), shots > 0 ? (ShotsHit - levelStartHits) / (float)shots : 1f);
        PlayerProfile.AddSupply(newStars * LevelStars.SupplyPerStar);

        MissionSystem.Report(MissionType.ClearLevels);
        LifetimeStats.Add(Stat.LevelsCleared);
        if (Player.Current >= Player.Max * 0.5f) MissionSystem.Report(MissionType.StrongFinish);
        Progression.AwardXP(50 + 10 * CurrentLevelIndex);
        return healthBonus;
    }

    IEnumerator SiteClearedSequence()
    {
        Spawner.CollapseAll();
        GameAudio.Play(GameAudio.Fanfare, 0.9f);

        bool hunt = Level.objective == LevelObjective.Hunt;
        if (!string.IsNullOrEmpty(Encounter.siteId))
        {
            MapSites.MarkCleared(Encounter.siteId);
            MissionSystem.Report(MissionType.ClearSites);
            LifetimeStats.Add(Stat.SitesCleared);
        }
        if (Encounter.nest) LifetimeStats.Add(Stat.NestsDestroyed);
        if (hunt) LifetimeStats.Add(Stat.HuntsCompleted);
        int supply = Products.Bonus(Encounter.rewardSupply);
        PlayerProfile.AddSupply(supply);
        AdRules.FightFinished();
        if (Encounter.rewardTraps > 0) Inventory.Add(ItemId.Trap, Encounter.rewardTraps);
        bool weekly = Encounter.eventStage > 0;
        string eventLine = weekly ? WinEvent() : string.Empty;
        Progression.AwardXP(Encounter.rewardXP);
        GameProgress.SubmitHighScore(Score);

        yield return new WaitForSecondsRealtime(1.3f);

        SetState(GameState.Won);
        if (Hud != null)
        {
            Hud.HideBoss();
            Hud.SetObjective(string.Empty);
            Hud.SetCrosshairVisible(false);
            Hud.ShowBanner(weekly ? "EVENT FIGHT WON" : Encounter.nest ? "NEST DESTROYED" : hunt ? "HUNT COMPLETE" : "SITE CLEARED",
                "<color=#FFC832>+" + supply + " SP</color>   <color=#5AB4FF>+" + Encounter.rewardXP + " XP</color>" +
                (Encounter.rewardTraps > 0 ? "\n<color=#66E6FF>+" + Encounter.rewardTraps + " traps</color>" : string.Empty) +
                eventLine +
                "\n\n<size=80%><color=#999999>Tap HOME to return</color></size>", 0f);
            if (weekly) Hud.SetShare(ShareChallenge.EventMessage(Level.title, Score, RunKills));
            OfferDouble(supply);
        }
    }

    // the supply a won fight paid, once more for an ad
    void OfferDouble(int supply)
    {
        // Pro already has its share on top
        if (!Products.HasPro && Earning.RewardReady)
        {
            Hud.SetOffer(Earning.RewardLabel("DOUBLE THE SUPPLY"), () => Earning.Reward(() =>
            {
                PlayerProfile.AddSupply(supply);
                GameAudio.Play(GameAudio.PowerUp, 0.8f);
                ShowMessage("+" + supply + " SP", 2f, UIStyle.Gold);
            }, "double_supply"));
        }
    }

    // counts a won event fight; returns the marks it brought and whatever they reached, for the banner
    string WinEvent()
    {
        EventWin win = WeeklyEvents.Win(Encounter.eventWeek, Encounter.eventStage, System.DateTime.Now);
        Track.Event("event_won", "event", WeeklyEvents.InWeek(Encounter.eventWeek).id, "stage", Encounter.eventStage, "first_today", win.firstToday);
        string line = "\n<color=#95CC4D>+" + win.marks + (win.marks == 1 ? " mark" : " marks") + (win.firstToday ? ", first win today" : string.Empty) + "</color>";
        return win.prizes.Count == 0 ? line : line + "\n<color=#FFC832>Prize: " + string.Join(", ", win.prizes) + "</color>";
    }

    IEnumerator Victory()
    {
        SetState(GameState.Won);
        LifetimeStats.Add(Stat.CampaignWins);
        bool newHighScore = GameProgress.SubmitHighScore(Score);
        StoryEnding ending = StoryChoices.Resolve();
        StoryChoices.MarkFound(ending);
        yield return PlayStory(StoryChoices.Scene(ending, PlayerProfile.StoryName), StoryChoices.Name(ending), "CONTINUE");
        // the quiet night in the radio room only follows when everyone lived to see it
        if (ending == StoryEnding.EveryoneHome) yield return PlayStory(StoryScript.FinalEnding(), "The trials are over", "CONTINUE");
        if (Hud != null)
        {
            Hud.SetCrosshairVisible(false);
            Hud.ShowBanner(StoryChoices.Name(ending).ToUpper(),
                "<color=#66E6FF>" + StoryChoices.FoundCount + " of " + StoryChoices.EndingCount + " endings found</color>\nFinal score  " + Score.ToString("N0") +
                (newHighScore ? "\n<color=#FFC832>NEW HIGH SCORE!</color>" : "\nBest  " + GameProgress.HighScore.ToString("N0")) +
                "\n<color=#BBBBBB>" + RunKills + " kills   " + AccuracyPercent() + "% accuracy</color>", 0f);
            Hud.SetShare(ShareChallenge.Message(ShareChallenge.Mode.Campaign, CurrentLevelIndex + 1, Score, RunKills, true));
        }
        GameAudio.Play(GameAudio.Fanfare, 1f, 0.8f);

        yield return new WaitForSeconds(3.5f);

        if (Game.youWonPrompt != null)
        {
            yield return Scenes.Fade(0f, 1f);
            SetActiveSafe(Game.gun, false);
            if (Hud != null) Hud.HideBanner();
            Game.youWonPrompt.SetActive(true);
            yield return Scenes.Fade(1f, 0f);
        }
    }

    void OnPlayerDied()
    {
        if (!Game.Infection.CanTurn)
        {
            Lose(false);
            return;
        }
        StartCoroutine(TurnThenLose());
    }

    // in the story you don't just die: you see what you become, and then how the run went
    IEnumerator TurnThenLose()
    {
        StopTimeEffect();
        SetState(GameState.Turned);
        yield return Game.Infection.PlayTurned();
        Lose(true);
    }

    void StopTimeEffect()
    {
        if (timeRoutine != null) StopCoroutine(timeRoutine);
        timeRoutine = null;
        Time.timeScale = 1f;
    }

    void Lose(bool turned)
    {
        ReportEnd(false);
        SetState(GameState.Lost);
        LifetimeStats.Add(Stat.Deaths);
        AdRules.FightFinished();
        StopTimeEffect();
        bool newHighScore = GameProgress.SubmitHighScore(Score);
        SetActiveSafe(Game.youLostPrompt, true);
        if (Hud != null)
        {
            // hidden while the player was one of them; the results need it on to fade in
            Hud.SetVisible(true);
            Hud.HideBoss();
            Hud.HideBanner();
            Hud.SetCrosshairVisible(false);
            Hud.SetObjective(string.Empty);
            // the results card replaces the prompt's own text, which is hard to read over the camera
            SetPromptTextVisible(Game.youLostPrompt, false);
            string fell = "Fell on level " + (CurrentLevelIndex + 1) + ": " + Level.title;
            if (Level.objective == LevelObjective.Endless)
            {
                // an Endless run is over when you die; it goes on the board of best runs
                int place = EndlessScores.Submit(Wave, Score);
                fell = "Reached <color=#FFC832>wave " + Wave + "</color>" +
                    (place == 1 ? "   <color=#FFC832>BEST RUN!</color>" : place > 0 ? "   <color=#BBBBBB>#" + place + " of your runs</color>" : string.Empty);
                Achievements.Check();
            }
            else if (Encounter != null)
            {
                fell = "Fell at " + Level.title;
            }
            if (Level.objective != LevelObjective.Endless) fell += SoClose();
            if (turned)
            {
                fell = "Turned on level " + (CurrentLevelIndex + 1) + ": " + Level.title + SoClose() + "\n<size=80%><color=#FFC832>" +
                    (Game.Infection.Ending == TurnedEnding.GaveIn ? "You fed. You'll be stronger when you meet yourself."
                        : "You're still out there. Next time, you'll meet yourself.") + "</color></size>";
            }
            else fell += "\n<size=80%><color=#78C2F2>" + NextUnlock.Line() + "</color></size>";
            Hud.ShowResults(turned ? "YOU TURNED" : "YOU DIED", new Color(0.93f, 0.17f, 0.11f), fell,
                new GameHUD.ResultStat("Kills", RunKills.ToString("N0")),
                new GameHUD.ResultStat("Accuracy", AccuracyPercent() + "%"),
                new GameHUD.ResultStat("Score", Score.ToString("N0")),
                newHighScore ? new GameHUD.ResultStat("New best!", GameProgress.HighScore.ToString("N0"), true)
                    : new GameHUD.ResultStat("Your best", GameProgress.HighScore.ToString("N0")));

            bool endless = Level.objective == LevelObjective.Endless;
            // an Endless run is already on the board, so it stays over
            if (!gotUp && !endless && Earning.RewardReady)
                Hud.SetOffer(Earning.RewardLabel("GET UP AGAIN"), () => Earning.Reward(GetUpAgain, "get_up"));
            Hud.SetShare(ShareChallenge.Message(
                endless ? ShareChallenge.Mode.Endless : ShareChallenge.Mode.Campaign,
                endless ? Wave : CurrentLevelIndex + 1, Score, RunKills, false, turned));
        }
    }

    // back into the same fight where it was lost, with some health and room to breathe
    void GetUpAgain()
    {
        // the ad may have been watched to the end after the player already chose something else
        if (state != GameState.Lost || gotUp) return;
        gotUp = true;
        SetActiveSafe(Game.youLostPrompt, false);
        SetActiveSafe(Game.gun, true);
        SetActiveSafe(Game.shootButton, true);
        UI.ShowCombatButtons(Weapons.HeavyUnlocked);
        if (Hud != null)
        {
            Hud.HideResults();
            Hud.SetCrosshairVisible(true);
        }
        Player.SetHealth(0.6f);
        // they never turned after all
        if (Encounter == null) FallenSelf.ClearOwn();
        SetState(GameState.Playing);
        Spawner.ResumeAll();
        Pickups.ActivatePowerUp(PowerUpType.Shockwave);
        ShowMessage("ON YOUR FEET!", 1.5f, UIStyle.Toxic);
    }

    // retry the current level in place, so the player doesn't have to rescan the room
    public void RetryLevel()
    {
        // also used from the pause menu mid-fight, so stop the level intro and horde routines
        StopAllCoroutines();
        PerkPicker.CloseOpen();
        Spawner.ClearForRetry();
        Pickups.ClearAll();

        Time.timeScale = 1f;
        Score = levelStartScore;
        Weapons.RestoreForRetry();
        Player.Refill();
        Combo = 0;

        SetActiveSafe(Game.youLostPrompt, false);
        SetActiveSafe(Game.gun, true);
        SetActiveSafe(Game.shootButton, true);
        if (Hud != null) Hud.HideResults();
        StartCoroutine(BeginLevel(CurrentLevelIndex, true));
    }

    int AccuracyPercent()
    {
        return ShotsFired > 0 ? Mathf.RoundToInt(100f * ShotsHit / ShotsFired) : 0;
    }

    // hide a prompt's labels but keep its buttons (and their labels) visible
    static void SetPromptTextVisible(GameObject prompt, bool visible)
    {
        if (prompt == null) return;
        foreach (TMP_Text text in prompt.GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.GetComponentInParent<Button>() == null) text.enabled = visible;
        }
        foreach (Text text in prompt.GetComponentsInChildren<Text>(true))
        {
            if (text.GetComponentInParent<Button>() == null) text.enabled = visible;
        }
    }

    // ---------- Score and kills ----------

    public void AddScore(int amount)
    {
        Score += amount;
    }

    public void RecordShot(bool hitZombie)
    {
        ShotsFired++;
        Game.Thrill.OnShot();
        LifetimeStats.Add(Stat.ShotsFired, 1, false);
        if (hitZombie)
        {
            ShotsHit++;
            LifetimeStats.Add(Stat.ShotsHit, 1, false);
        }
    }

    public void TickCombo()
    {
        if (Combo > 0 && Time.time - lastKillTime > ComboWindow) Combo = 0;
    }

    void OnZombieKilled(ZombieController zombie)
    {
        if (!IsPlaying) return;

        ZombiesKilled++;
        RunKills++;
        LifetimeStats.Add(Stat.Kills, 1, false);
        if (zombie.IsBoss) LifetimeStats.Add(Stat.BossesKilled);
        if (Weapons.CurrentDamageSource == DamageSource.Grenade) LifetimeStats.Add(Stat.GrenadeKills, 1, false);

        Combo = Time.time - lastKillTime <= ComboWindow ? Mathf.Min(Combo + 1, MaxCombo) : 1;
        lastKillTime = Time.time;
        AddScore(zombie.ScoreValue * Combo * (Game.Thrill.Rushing ? 2 : 1));
        if (Combo >= 3) ShowMessage(Combo + "x COMBO!", 1.5f, new Color(1f, 0.55f, 0.15f));

        MissionSystem.Report(MissionType.KillZombies);
        if (zombie.Type == ZombieType.Runner) MissionSystem.Report(MissionType.KillRunners);
        if (zombie.Type == ZombieType.Brute || zombie.IsBoss) MissionSystem.Report(MissionType.KillBrutes);
        if (Weapons.CurrentDamageSource == DamageSource.Grenade) MissionSystem.Report(MissionType.GrenadeKills);
        if (Weapons.CurrentDamageSource == DamageSource.Gun
            && (Weapons.ActiveWeapon.id == WeaponId.Shotgun || Weapons.ActiveWeapon.id == WeaponId.AutoShotgun))
        {
            MissionSystem.Report(MissionType.ShotgunKills);
        }
        MissionSystem.ReportBest(MissionType.ReachCombo, Combo);
        Progression.AwardXP(zombie.ScoreValue / 10);

        // a hair of hit-stop sells every kill
        PlayTimeEffect(0.05f, zombie.IsBoss ? 0.25f : 0.05f);
    }

    // a catch takes the zombie out of the fight just like a kill
    void OnZombieCaptured(ZombieController zombie)
    {
        if (!IsPlaying) return;
        ZombiesKilled++;
        AddScore(zombie.ScoreValue * 2);
    }

    // ---------- Time effects ----------

    // hit-stop and slow motion; never fights the pause menu for the time scale
    public void PlayTimeEffect(float timeScale, float realSeconds)
    {
        if (PauseMenu.IsOpen) return;
        if (timeRoutine != null) StopCoroutine(timeRoutine);
        timeRoutine = StartCoroutine(TimeEffect(timeScale, realSeconds));
    }

    IEnumerator TimeEffect(float timeScale, float realSeconds)
    {
        Time.timeScale = timeScale;
        yield return new WaitForSecondsRealtime(realSeconds);
        if (!PauseMenu.IsOpen) Time.timeScale = 1f;
        timeRoutine = null;
    }
}

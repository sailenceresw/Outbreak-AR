using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Zombies rising around the player: the steady trickle, horde rushes, the boss and its minions.
// Owns the list of zombies still standing.
public class SpawnManager : GameSystem
{
    // a zombie died (raised for every death; handlers check whether a fight is on)
    public event System.Action<ZombieController> ZombieKilled;

    // how long a spawn spot is marked before the zombie rises
    const float SpawnWarningSeconds = 1.5f;

    readonly List<ZombieController> aliveZombies = new List<ZombieController>();
    int zombiesSpawned;
    // marked spots whose zombie hasn't risen yet; they count toward the alive cap
    int pendingSpawns;
    // no spawning until then (the break between Endless waves)
    float pausedUntil;

    // the zombies placed for a hunt, until they're found
    readonly List<ZombieController> hidden = new List<ZombieController>();
    public List<ZombieController> Hidden => hidden;
    ZombieController boss;
    bool bossSpawned;
    float bossSpawnTime;
    float nextSpawnTime;
    float nextHordeTime;
    Coroutine hordeRoutine;
    // which way they come from
    readonly SpawnFront front = new SpawnFront();
    static readonly System.Func<float> Roll = () => Random.value;

    public List<ZombieController> Alive => aliveZombies;
    public ZombieController Boss => boss;
    public bool BossSpawned => bossSpawned;
    public bool BossAlive => boss != null && !boss.IsDead;
    public bool HordeActive { get; private set; }

    protected override void OnBind()
    {
        Flow.LevelPrepared += _ => ResetForLevel();
        Flow.LevelStarted += StartTimers;
        Flow.StateChanged += state =>
        {
            if (state == GameControllerScript.GameState.Lost) CelebrateAll();
        };
        Capture.ZombieCaptured += zombie => aliveZombies.Remove(zombie);
    }

    void ResetForLevel()
    {
        zombiesSpawned = 0;
        pendingSpawns = 0;
        pausedUntil = 0f;
        hidden.Clear();
        boss = null;
        bossSpawned = false;
        if (hordeRoutine != null) StopCoroutine(hordeRoutine);
        HordeActive = false;
    }

    void StartTimers()
    {
        nextSpawnTime = Time.time + 0.5f;
        nextHordeTime = Time.time + Random.Range(40f, 55f);
        bossSpawnTime = Time.time + 1f;
        front.Begin(FacingAngle() * Mathf.Rad2Deg, GameSettings.WholeRoom);
        if (Flow.Level.objective == LevelObjective.Hunt) PlaceHunt();
    }

    // ---------- Endless waves ----------

    // a fresh wave: the level's numbers have been raised; spawning resumes after the break
    public void StartWave(float breakSeconds)
    {
        zombiesSpawned = 0;
        pausedUntil = Time.time + breakSeconds;
        nextHordeTime = Mathf.Max(nextHordeTime, pausedUntil + Random.Range(10f, 18f));
    }

    // ---------- Hunt ----------

    // the hunted zombies, idle at spots around the room out of view, as far apart as the room allows
    void PlaceHunt()
    {
        hidden.Clear();
        int count = Flow.Level.zombieCount;
        for (int i = 0; i < count; i++)
        {
            Vector3 spot = HidingSpot();
            ZombieController zombie = SpawnZombie(RollZombieType(), spot, true, true);
            if (zombie != null) hidden.Add(zombie);
        }
    }

    Vector3 HidingSpot()
    {
        Vector3 best = HiddenSpawnPoint();
        float bestGap = -1f;
        // a few candidates; keep the one furthest from the zombies already hidden
        for (int i = 0; i < 6; i++)
        {
            Vector3 candidate = HiddenSpawnPoint();
            float gap = float.MaxValue;
            foreach (ZombieController other in hidden)
            {
                if (other != null) gap = Mathf.Min(gap, Vector3.Distance(other.transform.position, candidate));
            }
            if (gap > bestGap)
            {
                bestGap = gap;
                best = candidate;
            }
        }
        return best;
    }

    // ---------- Noise and pressure ----------

    // gunfire and blasts draw in zombies that haven't noticed the player yet
    public void MakeNoise(Vector3 source, float radius)
    {
        foreach (ZombieController zombie in aliveZombies)
        {
            if (zombie != null) zombie.HearNoise(source, radius);
        }
    }

    // zombies come a few at a time; only noise, or walking right up to one, ignores this
    public bool CanSendAnotherHunter
    {
        get
        {
            int hunters = 0;
            foreach (ZombieController zombie in aliveZombies)
            {
                if (zombie != null && zombie.IsHunting) hunters++;
            }
            return hunters < 2 + Flow.CurrentLevelIndex / 5;
        }
    }

    // on timed levels the dead are drawn to the player's signal, so they come sooner
    float RollPatience()
    {
        float seconds = Random.Range(14f, 24f);
        return Flow.Level.objective == LevelObjective.Survive ? seconds * 0.5f : seconds;
    }

    public void PruneDead()
    {
        aliveZombies.RemoveAll(z => z == null);
    }

    public void Tick()
    {
        UpdateSpawning();
        UpdateHorde();
    }

    void UpdateSpawning()
    {
        LevelDefinition level = Flow.Level;
        if (level.objective == LevelObjective.Boss && !bossSpawned)
        {
            if (Time.time >= bossSpawnTime) SpawnBoss();
            return;
        }
        // a hunt's zombies are all placed at the start; nothing new rises
        if (level.objective == LevelObjective.Hunt) return;

        if (Time.time < nextSpawnTime || Time.time < pausedUntil) return;
        if (Flow.FirstTaste && zombiesSpawned > 0) return;
        int maxAlive = level.maxAlive + Game.Thrill.ExtraAlive + (boss != null && !boss.IsDead ? 1 : 0);
        if (aliveZombies.Count + pendingSpawns >= maxAlive) return;
        if (level.objective != LevelObjective.Survive && zombiesSpawned >= level.zombieCount) return;

        // early levels spawn in front so new players see what's attacking them; later ones rise just out of
        // view and walk in, a group at a time from one side. The spot is marked first either way.
        StartCoroutine(SpawnWithWarning(RollZombieType(), FrontSpawnPoint()));
        zombiesSpawned++;
        nextSpawnTime = Time.time + Random.Range(level.spawnInterval.x, level.spawnInterval.y) * Game.Thrill.SpawnGap;
    }

    // where the camera faces on the floor plane, in radians (matching RingPosition's angle)
    float FacingAngle()
    {
        if (MainCamera == null) return 0f;
        Vector3 forward = MainCamera.transform.forward;
        return Mathf.Atan2(forward.z, forward.x);
    }

    // half the screen's width as an angle, plus a margin so zombies rise just out of sight
    float OutOfViewAngle()
    {
        float horizontalFov = Camera.VerticalToHorizontalFieldOfView(MainCamera.fieldOfView, MainCamera.aspect);
        return Mathf.Min(horizontalFov * 0.5f + 15f, 150f);
    }

    float HalfView => MainCamera != null
        ? Camera.VerticalToHorizontalFieldOfView(MainCamera.fieldOfView, MainCamera.aspect) * 0.5f : 32f;

    // a spot on real floor on the side this group is coming from, closer in if the room is small
    Vector3 FrontSpawnPoint()
    {
        // how many the level has out already, whichever side they came from
        int up = aliveZombies.Count + pendingSpawns;
        float angle = front.Next(Flow.CurrentLevelIndex, FacingAngle() * Mathf.Rad2Deg, HalfView, up, Roll);
        Vector3 first = Vector3.zero;
        for (int i = 0; i < 24; i++)
        {
            float near = i < 12 ? Game.spawnDistanceRange.x : 1.8f;
            float nudge = i == 0 ? 0f : Random.Range(-SpawnFront.Spread, SpawnFront.Spread);
            Vector3 point = RingPosition((angle + nudge) * Mathf.Deg2Rad, Random.Range(near, Game.spawnDistanceRange.y));
            if (i == 0) first = point;
            if (ARWorld.IsOverFloor(point) && !ARWorld.IsBlocked(point)) return point;
        }
        return first;
    }

    // a spot on real floor anywhere out of view, for zombies that hide and wait.
    // Prefers mapped floor and tries closer in if the room is small; falls back to the plain ring.
    Vector3 HiddenSpawnPoint()
    {
        if (MainCamera == null) return RingPosition(Random.Range(0f, Mathf.PI * 2f));

        float facing = FacingAngle();
        float hidden = OutOfViewAngle();
        Vector3 first = Vector3.zero;
        for (int i = 0; i < 24; i++)
        {
            float offset = (Random.value < 0.5f ? -1f : 1f) * Random.Range(hidden, 180f);
            // later tries come closer, for rooms smaller than the spawn ring
            float near = i < 12 ? Game.spawnDistanceRange.x : 1.8f;
            Vector3 point = RingPosition(facing + offset * Mathf.Deg2Rad, Random.Range(near, Game.spawnDistanceRange.y));
            if (i == 0) first = point;
            if (ARWorld.IsOverFloor(point)) return point;
        }
        return first;
    }

    // blood seeps up and a groan comes from the spot, then the zombie claws out of the floor there
    IEnumerator SpawnWithWarning(ZombieType type, Vector3 position)
    {
        pendingSpawns++;
        Vector3 floor = new Vector3(position.x, ARWorld.FloorY, position.z);
        GameFX.BloodPool(floor, 0.55f);
        GameFX.Dust(floor, 0.6f);
        AudioClip groan = GroanClip();
        if (groan != null) GameAudio.PlayAt(groan, floor, 0.9f, Random.Range(0.7f, 0.85f));

        yield return new WaitForSeconds(SpawnWarningSeconds);
        pendingSpawns = Mathf.Max(pendingSpawns - 1, 0);
        // already counted toward the level when it was queued
        if (!Flow.IsPlaying) yield break;
        ZombieController zombie = SpawnZombie(type, position, false);
        // the very first one comes straight for the player instead of wandering
        if (zombie != null) zombie.SetPatience(Flow.FirstTaste ? 0.5f : RollPatience());
    }

    public AudioClip GroanClip()
    {
        AudioSource source = Game.zombiePrefab != null ? Game.zombiePrefab.GetComponent<AudioSource>() : null;
        return source != null ? source.clip : null;
    }

    ZombieType RollZombieType()
    {
        LevelDefinition level = Flow.Level;
        // each chance takes its own slice of the roll; whatever's left is a walker
        float roll = Random.value;
        float threshold = level.bruteChance;
        if (roll < threshold) return ZombieType.Brute;
        threshold += level.riotChance;
        if (roll < threshold) return ZombieType.Riot;
        threshold += level.bloaterChance;
        if (roll < threshold) return ZombieType.Bloater;
        threshold += level.screamerChance;
        if (roll < threshold) return ZombieType.Screamer;
        threshold += level.spitterChance;
        if (roll < threshold) return ZombieType.Spitter;
        threshold += level.crawlerChance;
        if (roll < threshold) return ZombieController.HasMixamoAnimations ? ZombieType.Crawler : ZombieType.Walker;
        threshold += level.runnerChance;
        if (roll < threshold) return ZombieType.Runner;
        return ZombieType.Walker;
    }

    Vector3 RingPosition(float angle)
    {
        return RingPosition(angle, Random.Range(Game.spawnDistanceRange.x, Game.spawnDistanceRange.y));
    }

    Vector3 RingPosition(float angle, float distance)
    {
        Vector3 cameraPosition = MainCamera != null ? MainCamera.transform.position : Vector3.zero;
        return cameraPosition + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
    }

    ZombieController SpawnZombie(ZombieType type, Vector3 position, bool countsTowardLevel, bool dormant = false)
    {
        if (Game.zombiePrefab == null || MainCamera == null) return null;

        Vector3 toCamera = MainCamera.transform.position - position;
        toCamera.y = 0f;
        GameObject zombieObject = Instantiate(Game.zombiePrefab, position,
            toCamera.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(toCamera) : Quaternion.identity);

        ZombieController zombie = zombieObject.GetComponent<ZombieController>();
        if (zombie == null) return null;
        if (dormant) zombie.MakeDormant();

        // the realistic Mixamo characters when present, otherwise the original pack's variants
        GameObject model = ZombieController.RealisticModelFor(type);
        if (model == null)
        {
            if (type == ZombieType.Runner) model = Game.runnerModel;
            else if (type == ZombieType.Brute || type == ZombieType.Boss) model = Game.bruteModel;
        }
        SiteEncounter encounter = Flow.Encounter;
        bool finalBoss = type == ZombieType.Boss && encounter == null && LevelCatalog.IsFinalBoss(Flow.CurrentLevelIndex);
        if (finalBoss && ZombieController.FinalBossModel != null) model = ZombieController.FinalBossModel;
        zombie.Configure(type, Flow.Level.speedMultiplier, model, finalBoss);

        // rare glowing mutants of the catchable kinds; map sites are where they gather
        float chance = encounter != null ? encounter.mutantChance : Game.mutantChance;
        if (ZombieDex.Get(type).catchable && Random.value < chance) zombie.MakeMutant();
        // the first one ever met gets a warning and a tip
        DexEntry entry = ZombieDex.Get(type);
        if (ZombieDex.Seen(type) == 0 && entry.type == type && entry.tip.Length > 0 && Hud != null)
        {
            Hud.ShowBanner("NEW: " + entry.name.ToUpper(), entry.tip, 2.5f);
        }
        ZombieDex.RecordSeen(type);

        aliveZombies.Add(zombie);
        if (countsTowardLevel) zombiesSpawned++;
        return zombie;
    }

    // one of the level's own zombies, sooner than it was due and from out of view; its spot is marked like any other
    public void ComeFromBehind()
    {
        if (Flow.Level.objective != LevelObjective.Survive && zombiesSpawned >= Flow.Level.zombieCount) return;
        StartCoroutine(SpawnWithWarning(ZombieType.Walker, FrontSpawnPoint()));
        zombiesSpawned++;
    }

    // someone who turned earlier, walking in with their name over their head
    public ZombieController SpawnFallen(Fallen fallen)
    {
        ZombieController zombie = SpawnZombie(fallen.gaveIn ? ZombieType.Runner : ZombieType.Walker, FrontSpawnPoint(), false);
        if (zombie == null) return null;
        zombie.MakeFallen(fallen, Game.playerHealthText != null ? Game.playerHealthText.font : null);
        zombie.Alert();
        return zombie;
    }

    void SpawnBoss()
    {
        bossSpawned = true;

        // rise right in front of the player for maximum drama
        Vector3 forward = MainCamera.transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        Vector3 position = MainCamera.transform.position + forward.normalized * 5f;

        boss = SpawnZombie(ZombieType.Boss, position, false);
        // a level's own boss (the riot commander) in riot armour
        LevelDefinition level = Flow.Level;
        if (boss != null && Flow.Encounter == null && !string.IsNullOrEmpty(level.bossName)) boss.MakeArmouredBoss(level.bossName);
        if (Hud != null)
        {
            Hud.Shake(14f);
            bool dinesh = Flow.Encounter == null && LevelCatalog.IsFinalBoss(Flow.CurrentLevelIndex);
            Hud.ShowBanner(boss != null ? boss.DisplayName : "BOSS", dinesh ? "Patient Zero. Let him go." : "It's here.", 2f);
        }
        nextSpawnTime = Time.time + 4f;
    }

    // called by the boss to call in reinforcements
    public void SummonMinions(Vector3 center, int count)
    {
        if (!Flow.IsPlaying) return;

        ShowMessage("It's calling the horde!");
        for (int i = 0; i < count; i++)
        {
            Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(1.2f, 2f);
            ZombieController minion = SpawnZombie(Random.value < 0.5f ? ZombieType.Runner : ZombieType.Walker,
                center + new Vector3(offset.x, 0f, offset.y), false);
            if (minion != null) minion.Alert();
        }
    }

    public void OnBossEnraged(ZombieController enragedBoss)
    {
        if (Hud != null)
        {
            Hud.Shake(16f);
            Hud.ShowBanner("IT'S ENRAGED!", "Keep firing!", 1.5f);
        }
    }

    void UpdateHorde()
    {
        LevelDefinition level = Flow.Level;
        if (!level.hordeEvents || HordeActive || Time.time < nextHordeTime) return;
        if (CountsDown(level) && zombiesSpawned >= level.zombieCount) return;

        nextHordeTime = Time.time + Random.Range(55f, 75f);
        hordeRoutine = StartCoroutine(HordeRush());
    }

    // levels with a fixed number of zombies to kill (an Endless wave counts like one)
    static bool CountsDown(LevelDefinition level)
    {
        return level.objective == LevelObjective.Eliminate || level.objective == LevelObjective.Endless;
    }

    // siren, then a pack of zombies charges from one direction
    IEnumerator HordeRush()
    {
        HordeActive = true;
        GameAudio.Play(GameAudio.Siren, 0.6f);
        if (Hud != null)
        {
            Hud.ShowBanner("HORDE INCOMING!", "Brace yourself", 1.5f);
            Hud.Shake(6f);
        }

        yield return new WaitForSeconds(2.5f);

        LevelDefinition level = Flow.Level;
        // the pack charges in on the side the others are coming from: a rush, not an ambush from behind
        float angle = front.Next(Flow.CurrentLevelIndex, FacingAngle() * Mathf.Rad2Deg, HalfView, aliveZombies.Count + pendingSpawns, Roll) * Mathf.Deg2Rad;
        int count = 4 + Flow.CurrentLevelIndex / 3;
        if (CountsDown(level))
        {
            count = Mathf.Min(count, level.zombieCount - zombiesSpawned);
        }

        for (int i = 0; i < count && Flow.IsPlaying; i++)
        {
            ZombieType type = Random.value < 0.5f ? ZombieType.Runner : ZombieType.Walker;
            ZombieController charger = SpawnZombie(type, RingPosition(angle + Random.Range(-0.25f, 0.25f)), true);
            if (charger != null) charger.Alert();
            yield return new WaitForSeconds(0.3f);
        }

        yield return new WaitForSeconds(6f);
        HordeActive = false;
    }

    public void OnZombieKilled(ZombieController zombie)
    {
        aliveZombies.Remove(zombie);
        ZombieKilled?.Invoke(zombie);
    }

    // a boss the player let live stays on his feet, does nothing more, and is gone before the next fight
    public void SpareBoss()
    {
        if (boss == null) return;
        aliveZombies.Remove(boss);
        boss.Celebrate();
        Destroy(boss.gameObject, 3f);
    }

    // whatever is still standing collapses with the level
    public void CollapseAll()
    {
        foreach (ZombieController zombie in aliveZombies.ToArray())
        {
            if (zombie != null) zombie.Collapse();
        }
        aliveZombies.Clear();
    }

    void CelebrateAll()
    {
        foreach (ZombieController zombie in aliveZombies)
        {
            if (zombie != null) zombie.Celebrate();
        }
    }

    // the player got up again: back to it
    public void ResumeAll()
    {
        foreach (ZombieController zombie in aliveZombies)
        {
            if (zombie != null) zombie.Resume();
        }
    }

    // a retry starts the level over in place: stop the horde and clear the floor
    public void ClearForRetry()
    {
        StopAllCoroutines();
        HordeActive = false;
        pendingSpawns = 0;
        foreach (ZombieController zombie in aliveZombies)
        {
            if (zombie != null) Destroy(zombie.gameObject);
        }
        aliveZombies.Clear();
    }
}

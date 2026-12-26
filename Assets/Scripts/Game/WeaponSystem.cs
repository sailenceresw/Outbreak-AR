using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

// what dealt the damage that's being applied right now, so kills can count toward missions
public enum DamageSource { Other, Gun, Grenade }

// The two equipped guns and grenades: ammo, firing, hit detection, aim and the gun model's recoil and sway.
public class WeaponSystem : GameSystem
{
    public int AmmoCount { get; private set; }
    public int ShellCount { get; private set; }
    public int GrenadeCount { get; private set; }
    // which of the two equipped guns is in the player's hands
    public WeaponSlot CurrentSlot { get; private set; } = WeaponSlot.Sidearm;
    // the heavy slot opens on the shotgun's campaign level
    public bool HeavyUnlocked { get; private set; }
    public DamageSource CurrentDamageSource { get; private set; }
    // the zombie under the crosshair, which a trap is thrown at
    public ZombieController AimedZombie { get; private set; }

    WeaponDefinition sidearm;
    WeaponDefinition heavy;
    public WeaponDefinition Sidearm => sidearm;
    public WeaponDefinition Heavy => heavy;
    public WeaponDefinition ActiveWeapon => CurrentSlot == WeaponSlot.Heavy ? heavy : sidearm;
    public bool HoldingHeavy => CurrentSlot == WeaponSlot.Heavy;

    readonly Magazine sidearmMagazine = new Magazine();
    readonly Magazine heavyMagazine = new Magazine();
    Magazine ActiveMagazine => HoldingHeavy ? heavyMagazine : sidearmMagazine;
    // every round carried for the active gun, loaded ones included
    public int ActiveRounds => HoldingHeavy ? ShellCount : AmmoCount;
    public int LoadedRounds => ActiveMagazine.Loaded;
    public bool Reloading => ActiveMagazine.Reloading;
    // how far the reload has got, 0 to 1
    public float ReloadProgress => Reloading ? ActiveMagazine.Progress(Time.time) : 0f;
    public bool CanReload => !Reloading && LoadedRounds < Mathf.Min(ActiveWeapon.magazineSize, ActiveRounds);

    // sighted in: the gun comes up to the eye, tighter and harder on the head but slower to fire
    public bool Aiming { get; private set; }
    // where on the screen the gun points; a slide of the thumb moves it off the middle
    public ThumbAim Thumb { get; } = new ThumbAim();
    AimPad pad;
    // the gun itself slides a little towards where it points (metres at the edge of the screen)
    const float SlideSide = 0.045f, SlideUp = 0.03f;
    const float AimSpread = 0.4f;
    const float AimHeadshotBonus = 1.3f;
    const float AimFireInterval = 1.15f;
    // the sights sit just under the crosshair (metres in front of the camera)
    const float SightGap = 0.012f;
    float aimBlend;
    Vector3 aimOffset;
    bool aimOffsetKnown;
    Vector3 gunRestPosition;

    // hits since the last one that stunned (Shock Rounds)
    int shockHits;
    bool blasting;
    const float BlastRadius = 1.6f;

    AudioSource gunAudioSource;
    Transform gunTransform;
    Quaternion gunRestRotation;
    bool triggerHeld;
    float nextFireTime;
    float nextGrenadeTime;
    float lastShotTime = -100f;
    public bool JustFired => Time.time - lastShotTime < 0.15f;
    float nextReserveRoundTime;

    // ammo when the level began, restored on a retry
    int levelStartAmmo;
    int levelStartShells;

    // how the gun rides in the hands, and where the view was when it was last worked out
    readonly GunMotion motion = new GunMotion();
    Quaternion lastViewRotation;
    Vector3 lastViewPosition;
    bool viewKnown;
    // tracking that finds its place again throws the view across the room; nobody turns or walks this far in a frame
    const float LargestTurn = 45f, LargestStep = 0.4f;
    // the gun turns towards a zombie this near the crosshair (degrees), fully once it's closer than the second
    const float LeanFrom = 14f, LeanFully = 5f;
    const float LeanRange = 12f, MostLean = 14f, MostThumbLean = 32f;

    // the scene's pistol model, hidden while another gun's model is held
    Renderer[] sceneGunRenderers = new Renderer[0];
    bool[] sceneGunRendererWasOn = new bool[0];
    readonly Dictionary<WeaponId, GameObject> heldModels = new Dictionary<WeaponId, GameObject>();
    readonly Dictionary<WeaponId, Vector3> heldMuzzles = new Dictionary<WeaponId, Vector3>();
    WeaponId? shownWeapon;

    // how far each kind of noise carries to zombies that haven't noticed the player (metres)
    const float SidearmNoise = 2.5f;
    const float HeavyNoise = 4.5f;
    const float SilentNoise = 0.6f;
    float nextArmourHint;
    const float GrenadeNoise = 6f;

    protected override void OnBind()
    {
        if (Game.gun != null)
        {
            gunAudioSource = Game.gun.GetComponent<AudioSource>();
            gunTransform = Game.gun.transform;
            gunRestRotation = gunTransform.localRotation;
            gunRestPosition = gunTransform.localPosition;
            sceneGunRenderers = Game.gun.GetComponentsInChildren<Renderer>(true);
            sceneGunRendererWasOn = new bool[sceneGunRenderers.Length];
            for (int i = 0; i < sceneGunRenderers.Length; i++) sceneGunRendererWasOn[i] = sceneGunRenderers[i].enabled;
        }
        Flow.StateChanged += state =>
        {
            if (state == GameControllerScript.GameState.Lost || state == GameControllerScript.GameState.Turned) triggerHeld = false;
            if (state != GameControllerScript.GameState.Playing) SetAiming(false);
        };
        Spawner.ZombieKilled += OnZombieKilled;
        pad = AimPad.Create(this);
    }

    // ---------- Thumb aim ----------

    // sights are lined up with the middle of the picture, so a braced gun always points there
    bool ThumbFree => GameSettings.ThumbAim && !Aiming && Flow.IsPlaying && !PauseMenu.IsOpen;

    // the line a shot takes: through the crosshair, wherever it is
    Ray AimRay() => MainCamera.ViewportPointToRay(new Vector3(0.5f + Thumb.Side * 0.5f, 0.5f + Thumb.Up * 0.5f, 0f));

    public void SlideAim(float across, float up)
    {
        if (ThumbFree) Thumb.Slide(across, up);
    }

    // a tap on a zombie shoots at it there and then
    public void TapShoot(float side, float up)
    {
        if (!ThumbFree || MainCamera == null || !Thumb.PointAt(side, up)) return;
        if (Hud != null) Hud.SetAimPoint(Thumb.Side, Thumb.Up);
        Shoot();
    }

    void TickThumb(float turned)
    {
        if (!ThumbFree) Thumb.Centre();
        Thumb.Tick(Time.deltaTime, ThumbFree && pad != null && pad.Held, turned);
        if (pad != null) pad.SetActive(ThumbFree);
        if (Hud != null) Hud.SetAimPoint(Thumb.Side, Thumb.Up);
    }

    // ---------- Loadout ----------

    public void LoadEquipped()
    {
        // the shop may have changed the finish too
        shownWeapon = null;
        sidearm = Arsenal.Equipped(WeaponSlot.Sidearm);
        heavy = Arsenal.Equipped(WeaponSlot.Heavy);
    }

    public static int StartingAmmo(WeaponDefinition weapon)
    {
        return Mathf.RoundToInt(weapon.startAmmo * Arsenal.AmmoMultiplier(weapon.id));
    }

    // starting loadout for a fresh run from the given level
    public void ResetLoadout(int levelIndex)
    {
        AmmoCount = StartingAmmo(sidearm) + 5 * Mathf.Max(levelIndex - Game.firstLevel, 0) + PlayerProfile.BonusStartingAmmo;
        // the heavy weapon is announced on its unlock level, later starts already have it
        HeavyUnlocked = levelIndex > LevelCatalog.ShotgunUnlockLevel;
        ShellCount = HeavyUnlocked ? StartingAmmo(heavy) : 0;
        GrenadeCount = 0;
        CurrentSlot = WeaponSlot.Sidearm;
    }

    // the loadout carried over from the previous chapter's scene
    public void RestoreCarried(int ammo, int shells, int grenades, int startLevel)
    {
        AmmoCount = Mathf.Max(ammo, StartingAmmo(sidearm));
        ShellCount = shells;
        GrenadeCount = grenades;
        HeavyUnlocked = startLevel > LevelCatalog.ShotgunUnlockLevel;
    }

    // ammo and grenades as a level begins; returns true when the heavy weapon unlocks on this level
    public bool PrepareForLevel(int index, bool isRetry, int startLevelIndex, int bonusAmmo)
    {
        if (!isRetry && bonusAmmo > 0 && index != startLevelIndex)
        {
            AmmoCount += bonusAmmo;
        }

        bool newWeapon = false;
        if (!HeavyUnlocked && index >= LevelCatalog.ShotgunUnlockLevel)
        {
            HeavyUnlocked = true;
            ShellCount += StartingAmmo(heavy);
            newWeapon = true;
        }
        GrenadeCount = Mathf.Max(GrenadeCount, Game.grenadesPerLevel + PlayerProfile.BonusGrenades);
        return newWeapon;
    }

    public void SnapshotLevelStart()
    {
        levelStartAmmo = AmmoCount;
        levelStartShells = ShellCount;
        // every level starts with both guns loaded
        sidearmMagazine.Fill(sidearm.magazineSize, AmmoCount);
        heavyMagazine.Fill(heavy.magazineSize, ShellCount);
        shockHits = 0;
    }

    public void RestoreForRetry()
    {
        triggerHeld = false;
        AmmoCount = Mathf.Max(levelStartAmmo, StartingAmmo(sidearm));
        ShellCount = HeavyUnlocked ? Mathf.Max(levelStartShells, StartingAmmo(heavy) / 2) : 0;
    }

    // consumes shop items that act at the start of a level; returns a line for the level banner
    public string UseLevelStartItems()
    {
        string note = string.Empty;
        if (Inventory.Use(ItemId.GrenadePack))
        {
            GrenadeCount = Mathf.Min(GrenadeCount + 2, Game.maxGrenades + 2);
            note += "\n<color=#9BE36A>Grenade Pack: +2 grenades</color>";
        }
        if (Inventory.Use(ItemId.AmmoCache))
        {
            AmmoCount *= 2;
            ShellCount *= 2;
            note += "\n<color=#9BE36A>Ammo Cache: double ammo</color>";
        }
        return note;
    }

    // amount comes from the crate prefab; each gun refills by its own crate size instead
    public void AddAmmo(int amount)
    {
        int rounds = Mathf.RoundToInt(sidearm.ammoPerCrate * Arsenal.AmmoMultiplier(sidearm.id));
        AmmoCount += rounds;
        GameAudio.Play(GameAudio.Pickup, 0.7f);
        MissionSystem.Report(MissionType.CollectPickups);

        string message = "+" + rounds + " ammo";
        if (HeavyUnlocked)
        {
            int heavyRounds = Mathf.RoundToInt(heavy.ammoPerCrate * Arsenal.AmmoMultiplier(heavy.id));
            ShellCount += heavyRounds;
            message += "  +" + heavyRounds + " " + heavy.ammoName.ToLower();
        }
        if (GrenadeCount < Game.maxGrenades)
        {
            GrenadeCount++;
            message += "  +1 grenade";
        }
        ShowMessage(message);
    }

    public void AddGrenade()
    {
        if (GrenadeCount < Game.maxGrenades) GrenadeCount++;
        GameAudio.Play(GameAudio.Pickup, 0.7f, 0.9f);
        MissionSystem.Report(MissionType.CollectPickups);
        ShowMessage("+1 GRENADE  (" + GrenadeCount + ")", 1.8f);
    }

    // below the cap, a reserve round trickles in so the player is never defenceless
    public void TickReserveAmmo()
    {
        if (AmmoCount >= Game.reserveAmmoCap)
        {
            nextReserveRoundTime = Time.time + Game.reserveAmmoInterval;
            return;
        }
        if (Time.time < nextReserveRoundTime) return;

        // with nothing left to load, the round goes straight into the gun
        if (sidearmMagazine.Loaded == AmmoCount && !sidearmMagazine.Reloading) sidearmMagazine.Chamber();
        AmmoCount++;
        nextReserveRoundTime = Time.time + Game.reserveAmmoInterval;
    }

    // ---------- Reloading ----------

    // the RELOAD button
    public void Reload()
    {
        if (Flow.IsPlaying && CanReload) StartReload();
    }

    void StartReload()
    {
        WeaponDefinition weapon = ActiveWeapon;
        float seconds = weapon.reloadSeconds / (1f + RunPerks.Value(PerkId.FastHands) / 100f);
        if (!ActiveMagazine.StartReload(Time.time, seconds, weapon.magazineSize, ActiveRounds)) return;
        SetAiming(false);
        GameAudio.Play(GameAudio.DryFire, 0.8f, 0.7f);
    }

    // finishes reloads, and starts one by itself when the gun runs empty
    public void TickReload()
    {
        if (ActiveMagazine.Tick(Time.time, ActiveWeapon.magazineSize, ActiveRounds))
        {
            GameAudio.Play(GameAudio.DryFire, 0.9f, 1.3f);
        }
        else if (LoadedRounds <= 0 && ActiveRounds > 0 && !Pickups.RapidFireActive)
        {
            StartReload();
        }
    }

    // ---------- Firing ----------

    // automatic guns keep firing while the trigger is held
    public void TickAutoFire()
    {
        if (triggerHeld && Flow.IsPlaying && ActiveWeapon.automatic && !PauseMenu.IsOpen) Shoot();
    }

    public void Shoot()
    {
        if (!Flow.IsPlaying || MainCamera == null) return;
        if (Time.time < nextFireTime) return;

        WeaponDefinition weapon = ActiveWeapon;
        bool heavyShot = HoldingHeavy;
        bool rapidFire = Pickups.RapidFireActive;
        float interval = weapon.fireInterval * Arsenal.FireIntervalMultiplier(weapon.id);
        if (Aiming) interval *= AimFireInterval;
        nextFireTime = Time.time + (rapidFire ? interval * 0.5f : interval);

        Transform cameraTransform = MainCamera.transform;
        Ray ray = AimRay();

        if ((heavyShot ? ShellCount : AmmoCount) <= 0 && !rapidFire)
        {
            if (heavyShot)
            {
                SwapToSidearm("Out of " + weapon.ammoName.ToLower() + "! " + sidearm.name + " ready");
                return;
            }
            // dry fire can still grab a pickup, otherwise the player could soft-lock with no ammo
            if (CastShot(ray, weapon.range, out RaycastHit pickupHit))
            {
                PickupManager.TryCollect(pickupHit.collider);
            }
            GameAudio.Play(GameAudio.DryFire, 0.8f);
            ShowMessage("Out of ammo! Reserve rounds incoming");
            triggerHeld = false;
            return;
        }

        // rapid fire rounds are free and never wait for a reload
        if (!rapidFire)
        {
            if (ActiveMagazine.Loaded <= 0)
            {
                StartReload();
                return;
            }
            // shooting what's still loaded beats finishing a reload
            ActiveMagazine.Cancel();
            ActiveMagazine.Spend();
            if (heavyShot) ShellCount--;
            else AmmoCount--;
        }

        if (gunAudioSource != null && gunAudioSource.clip != null)
        {
            // one gunshot clip, pitched and levelled per gun
            gunAudioSource.pitch = weapon.silent ? Random.Range(0.95f, 1.05f)
                : weapon.soundPitch * Random.Range(0.95f, 1.05f) * (rapidFire ? 1.1f : 1f);
            gunAudioSource.PlayOneShot(weapon.silent ? GameAudio.Twang : gunAudioSource.clip, weapon.silent ? 0.8f : weapon.soundVolume);
        }
        bool big = weapon.pellets > 1 || weapon.damage >= 100f;
        Vector3 muzzle = gunTransform == null ? cameraTransform.position + cameraTransform.forward * 0.4f
            : heldMuzzles.TryGetValue(weapon.id, out Vector3 muzzleLocal) ? gunTransform.TransformPoint(muzzleLocal)
            : gunTransform.position + cameraTransform.forward * 0.25f;
        if (!weapon.silent)
        {
            GameFX.MuzzleFlash(muzzle, cameraTransform.forward, big);
            GameFX.FlashLight(muzzle, new Color(1f, 0.75f, 0.4f), big ? 5f : 3f, big ? 4f : 3f, 0.06f);
            GameFX.ShellCasing(muzzle - cameraTransform.forward * 0.15f + cameraTransform.right * 0.03f,
                cameraTransform.right, cameraTransform.up, weapon.id == WeaponId.Shotgun || weapon.id == WeaponId.AutoShotgun);
        }

        lastShotTime = Time.time;
        bool hitZombie = FireWeapon(weapon, muzzle, ray);
        // after the flash and the tracers, which start where the barrel was when the shot left it
        motion.Kick(weapon.recoilAngle, Random.Range(-1f, 1f));
        if (weapon.shake > 0f && Hud != null) Hud.Shake(weapon.shake);

        Flow.RecordShot(hitZombie);
        Spawner.MakeNoise(cameraTransform.position, weapon.silent ? SilentNoise : heavyShot ? HeavyNoise : SidearmNoise);

        // don't leave the player holding an empty heavy weapon
        if (heavyShot && !rapidFire && ShellCount <= 0) SwapToSidearm("Out of " + weapon.ammoName.ToLower() + "! " + sidearm.name + " ready");
    }

    void SwapToSidearm(string message)
    {
        heavyMagazine.Cancel();
        CurrentSlot = WeaponSlot.Sidearm;
        nextFireTime = Mathf.Max(nextFireTime, Time.time + 0.25f);
        GameAudio.Play(GameAudio.DryFire, 0.9f, 1.2f);
        RefreshCrosshair();
        ShowMessage(message, 1.5f, new Color(1f, 0.6f, 0.1f));
    }

    // hitscan so fast bullets can't tunnel through zombies; the bullet prefab is only a tracer.
    // Every gun is a cone of pellets (one pellet for most); damage per zombie is added up and applied once.
    bool FireWeapon(WeaponDefinition weapon, Vector3 muzzle, Ray ray)
    {
        Dictionary<ZombieController, float> damageByZombie = new Dictionary<ZombieController, float>();
        Dictionary<ZombieController, Vector3> hitPoints = new Dictionary<ZombieController, Vector3>();
        HashSet<ZombieController> headshots = new HashSet<ZombieController>();
        float spread = Mathf.Tan(weapon.spreadAngle * (Aiming ? AimSpread : 1f) * Mathf.Deg2Rad);
        int pierceCount = weapon.pierceCount + Mathf.RoundToInt(RunPerks.Value(PerkId.PiercingRounds));
        float damagePerPellet = weapon.damage * Arsenal.DamageMultiplier(weapon.id) * Pickups.DamageBoost;

        for (int i = 0; i < weapon.pellets; i++)
        {
            Vector3 direction = spread > 0f ? (ray.direction + Random.insideUnitSphere * spread).normalized : ray.direction;
            Ray pellet = new Ray(ray.origin, direction);
            Vector3 endPoint = pellet.GetPoint(weapon.range);

            if (pierceCount > 0)
            {
                endPoint = FirePiercing(weapon, pellet, pierceCount, damagePerPellet, damageByZombie, hitPoints, headshots);
            }
            else if (CastShot(pellet, weapon.range, out RaycastHit hit))
            {
                endPoint = hit.point;
                ZombieController zombie = hit.collider.GetComponentInParent<ZombieController>();
                if (zombie != null && !zombie.IsDead)
                {
                    AccumulateZombieDamage(weapon, zombie, hit, direction, damagePerPellet,
                        damageByZombie, hitPoints, headshots);
                }
                else if (zombie == null) HandleWorldHit(hit.collider);
            }

            // a few tracers sell a spread without spawning one per pellet
            if (weapon.pellets == 1 || i % 3 == 0) SpawnTracer(muzzle, endPoint);
        }

        foreach (KeyValuePair<ZombieController, float> entry in damageByZombie)
        {
            // one of the others may have blown it up already (Blast Kills)
            if (entry.Key == null || entry.Key.IsDead) continue;
            ApplyHit(entry.Key, entry.Value, hitPoints[entry.Key], ray.direction, headshots.Contains(entry.Key));
        }
        return damageByZombie.Count > 0;
    }

    // a shot that goes through its first targets and stops at the last one it can, or at anything solid;
    // returns where it stopped
    Vector3 FirePiercing(WeaponDefinition weapon, Ray pellet, int pierceCount, float damagePerPellet,
        Dictionary<ZombieController, float> damageByZombie, Dictionary<ZombieController, Vector3> hitPoints,
        HashSet<ZombieController> headshots)
    {
        Vector3 endPoint = pellet.GetPoint(weapon.range);
        HashSet<ZombieController> hitWithPellet = new HashSet<ZombieController>();
        foreach (RaycastHit hit in CastShotHits(pellet, weapon.range))
        {
            if (gunTransform != null && hit.collider.transform.IsChildOf(gunTransform)) continue;
            if (hit.collider.CompareTag("Bullet")) continue;
            endPoint = hit.point;

            ZombieController zombie = hit.collider.GetComponentInParent<ZombieController>();
            if (zombie == null)
            {
                if (hitWithPellet.Count == 0) HandleWorldHit(hit.collider);
                break;
            }
            if (zombie.IsDead) break;
            if (!hitWithPellet.Add(zombie)) continue;
            AccumulateZombieDamage(weapon, zombie, hit, pellet.direction, damagePerPellet,
                damageByZombie, hitPoints, headshots);
            if (hitWithPellet.Count > pierceCount) break;
        }
        return endPoint;
    }

    void AccumulateZombieDamage(WeaponDefinition weapon, ZombieController zombie, RaycastHit hit, Vector3 direction,
        float damagePerPellet, Dictionary<ZombieController, float> damageByZombie,
        Dictionary<ZombieController, Vector3> hitPoints, HashSet<ZombieController> headshots)
    {
        bool headshot = zombie.IsHeadshot(hit.point);
        float falloff = Mathf.Lerp(1f, 0.4f, Mathf.InverseLerp(weapon.falloffStart, weapon.range, hit.distance));
        float headshotDamage = weapon.headshotMultiplier * (Aiming ? AimHeadshotBonus : 1f) * (1f + RunPerks.Value(PerkId.Headhunter) / 100f);
        float damage = damagePerPellet * falloff * (headshot ? headshotDamage : 1f);

        damageByZombie.TryGetValue(zombie, out float total);
        damageByZombie[zombie] = total + damage;
        hitPoints[zombie] = hit.point;
        if (headshot) headshots.Add(zombie);
    }

    void HandleWorldHit(Collider collider)
    {
        AcidGlob glob = collider.GetComponent<AcidGlob>();
        if (glob != null)
        {
            glob.Pop();
            Flow.AddScore(50);
            ShowMessage("ACID SHOT DOWN!", 1f, new Color(0.55f, 1f, 0.2f));
        }
        else
        {
            PickupManager.TryCollect(collider);
        }
    }

    void ApplyHit(ZombieController zombie, float damage, Vector3 point, Vector3 direction, bool headshot)
    {
        // a riot vest takes most of a body shot, with a spark and a clank, until it breaks
        float soaked = zombie.SoakShot(damage, headshot);
        if (soaked > 0f)
        {
            damage -= soaked;
            GameFX.Sparkle(point, new Color(1f, 0.85f, 0.5f));
            GameAudio.Play(GameAudio.DryFire, 0.7f, 0.6f);
            if (!zombie.HasArmour) ShowMessage("ARMOUR BROKEN!", 1.2f, new Color(0.7f, 0.85f, 1f));
            else if (Time.time >= nextArmourHint)
            {
                nextArmourHint = Time.time + 5f;
                ShowMessage("Armoured! Aim for the head", 1.2f, new Color(0.7f, 0.85f, 1f));
            }
        }
        CurrentDamageSource = DamageSource.Gun;
        zombie.AddWound(point, direction);
        bool killed = zombie.TakeDamage(damage, direction);
        CurrentDamageSource = DamageSource.Other;
        if (!killed) ShockHit(zombie, point);
        if (headshot && Flow.IsPlaying)
        {
            MissionSystem.Report(MissionType.Headshots);
            if (killed)
            {
                Progression.AwardXP(5);
                LifetimeStats.Add(Stat.HeadshotKills);
                Game.Thrill.OnHeadshotKill();
            }
        }

        GameFX.Blood(point, -direction + Vector3.up * 0.3f, headshot);
        // splashes reach the floor under the zombie
        if (Random.value < 0.5f)
        {
            Vector2 offset = Random.insideUnitCircle * 0.3f;
            GameFX.BloodPool(zombie.transform.position + new Vector3(offset.x, 0f, offset.y), 0.35f);
        }
        if (killed && headshot)
        {
            zombie.Decapitate();
            if (Hud != null) Hud.Shake(6f);
            if (PostFX.Instance != null) PostFX.Instance.Jolt(0.35f);
            Flow.PlayTimeEffect(0.05f, 0.09f);
        }
        GameAudio.Play(killed ? GameAudio.KillMarker : GameAudio.HitMarker, 0.5f);
        if (Hud != null)
        {
            Hud.HitMarker(killed, headshot);
            Hud.ShowDamageNumber(point, damage, headshot, killed);
        }

        if (headshot)
        {
            if (killed) Flow.AddScore(50 * Mathf.Max(Flow.Combo, 1));
            ShowMessage(killed ? "HEADSHOT!" : "Headshot!", 1.2f, new Color(1f, 0.85f, 0.15f));
        }
    }

    // ---------- Perks ----------

    // Shock Rounds: every few hits one stuns
    void ShockHit(ZombieController zombie, Vector3 point)
    {
        int every = Mathf.RoundToInt(RunPerks.Value(PerkId.ShockRounds));
        if (every <= 0 || ++shockHits < every) return;
        shockHits = 0;
        zombie.Stun(zombie.IsBoss ? 0.5f : 1.8f);
        GameFX.Sparkle(point, new Color(0.45f, 0.8f, 1f));
        ShowMessage("SHOCKED!", 0.8f, new Color(0.45f, 0.8f, 1f));
    }

    void OnZombieKilled(ZombieController zombie)
    {
        if (!Flow.IsPlaying) return;
        AmmoCount += Mathf.RoundToInt(RunPerks.Value(PerkId.Scavenger));

        // Blast Kills: one kill can take others with it, but those don't blast in turn
        float blast = RunPerks.Value(PerkId.BlastKills);
        if (blast <= 0f || blasting) return;
        blasting = true;
        Vector3 center = zombie.transform.position;
        GameFX.Shockwave(center, new Color(1f, 0.5f, 0.15f));
        foreach (ZombieController other in Spawner.Alive.ToArray())
        {
            if (other == null || other.IsDead) continue;
            Vector3 offset = other.transform.position - center;
            offset.y = 0f;
            if (offset.magnitude <= BlastRadius) other.TakeDamage(blast, offset.normalized);
        }
        blasting = false;
    }

    public void SwitchWeapon()
    {
        if (!HeavyUnlocked) return;
        GameControllerScript.GameState state = Flow.State;
        if (state != GameControllerScript.GameState.Playing && state != GameControllerScript.GameState.LevelIntro) return;

        ActiveMagazine.Cancel();
        CurrentSlot = HoldingHeavy ? WeaponSlot.Sidearm : WeaponSlot.Heavy;
        nextFireTime = Time.time + 0.25f;

        // a heavy clack for the big gun, a light click for the sidearm
        GameAudio.Play(GameAudio.DryFire, 0.9f, HoldingHeavy ? 0.6f : 1.2f);
        RefreshCrosshair();
        motion.Draw();
        ShowMessage(ActiveWeapon.name.ToUpper(), 1f);
    }

    // a wide ring for guns that spray
    public void RefreshCrosshair()
    {
        if (Hud != null) Hud.SetCrosshairWide(!Aiming && (ActiveWeapon.pellets > 1 || ActiveWeapon.spreadAngle >= 2f));
    }

    // hold-to-fire for automatic guns: the FIRE button reports press and release
    public void AddTriggerHold(GameObject shootButton)
    {
        if (shootButton == null) return;
        EventTrigger trigger = shootButton.GetComponent<EventTrigger>();
        if (trigger == null) trigger = shootButton.AddComponent<EventTrigger>();
        AddTrigger(trigger, EventTriggerType.PointerDown, () => triggerHeld = true);
        AddTrigger(trigger, EventTriggerType.PointerUp, () => triggerHeld = false);
        AddTrigger(trigger, EventTriggerType.PointerExit, () => triggerHeld = triggerHeld && GameSettings.ThumbAim);
        // sliding on from the button steers the burst
        EventTrigger.Entry slide = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
        slide.callback.AddListener(data => AimPad.Slide(this, (PointerEventData)data));
        trigger.triggers.Add(slide);
    }

    static void AddTrigger(EventTrigger trigger, EventTriggerType type, System.Action action)
    {
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(_ => action());
        trigger.triggers.Add(entry);
    }

    // ---------- Grenades ----------

    public void ThrowGrenade()
    {
        if (!Flow.IsPlaying || MainCamera == null) return;
        if (Time.time < nextGrenadeTime) return;
        if (GrenadeCount <= 0)
        {
            GameAudio.Play(GameAudio.DryFire, 0.8f, 0.8f);
            ShowMessage("No grenades! Ammo crates carry one");
            return;
        }

        GrenadeCount--;
        nextGrenadeTime = Time.time + 1f;

        Transform cameraTransform = MainCamera.transform;
        Vector3 from = cameraTransform.position + cameraTransform.forward * 0.3f - cameraTransform.up * 0.1f;
        GameAudio.Play(GameAudio.Throw, 0.8f);
        Grenade.Throw(from, GrenadeTarget(cameraTransform.position, AimRay().direction), Game.grenadeFlightTime, ExplodeGrenade);
    }

    // where the line through the crosshair meets the floor, kept within throwing range
    Vector3 GrenadeTarget(Vector3 eye, Vector3 aim)
    {
        Vector3 floor = FloorUnderPlayer();
        Vector3 flatForward = aim;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude < 0.0001f) flatForward = Vector3.forward;
        flatForward.Normalize();

        Vector2 throwRange = Game.grenadeThrowRange;
        float distance = throwRange.y * 0.55f;
        // only aim at the floor when looking down at it; looking level or up lobs it a fixed distance
        if (aim.y < -0.05f)
        {
            float rayDistance = (floor.y - eye.y) / aim.y;
            Vector3 hit = eye + aim * rayDistance;
            Vector3 offset = hit - floor;
            offset.y = 0f;
            distance = offset.magnitude;
        }
        distance = Mathf.Clamp(distance, throwRange.x, throwRange.y);
        return floor + flatForward * distance;
    }

    // the gunshot every gun plays, pitched per gun; the sentry turret borrows it
    public AudioClip GunshotClip => gunAudioSource != null ? gunAudioSource.clip : null;

    // a grenade-sized blast that isn't a thrown grenade (mines, the decoy)
    public void Explode(Vector3 center) => ExplodeGrenade(center);

    void ExplodeGrenade(Vector3 center)
    {
        GameFX.Explosion(center);
        GameAudio.Play(GameAudio.Explosion, 1f, Random.Range(0.9f, 1.05f));
        Spawner.MakeNoise(center, GrenadeNoise);

        if (MainCamera != null && Hud != null)
        {
            // closer blasts shake harder
            float playerDistance = Vector3.Distance(FloorUnderPlayer(), center);
            Hud.Shake(Mathf.Lerp(18f, 6f, Mathf.InverseLerp(1.5f, 8f, playerDistance)));
            if (PostFX.Instance != null) PostFX.Instance.Jolt(Mathf.Lerp(0.9f, 0.35f, Mathf.InverseLerp(1.5f, 8f, playerDistance)));
        }
        if (!Flow.IsPlaying) return;

        float grenadeRadius = Game.grenadeRadius;
        int kills = 0;
        foreach (ZombieController zombie in Spawner.Alive.ToArray())
        {
            if (zombie == null || zombie.IsDead) continue;
            Vector3 offset = zombie.transform.position - center;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance > grenadeRadius) continue;

            float falloff = Mathf.Lerp(1f, 0.35f, distance / grenadeRadius);
            float damage = Game.grenadeDamage * falloff * (zombie.IsBoss ? 0.6f : 1f) * Pickups.DamageBoost;
            Vector3 direction = distance > 0.01f ? offset / distance : Vector3.forward;
            CurrentDamageSource = DamageSource.Grenade;
            bool killed = zombie.TakeDamage(damage, direction);
            CurrentDamageSource = DamageSource.Other;
            if (killed) kills++;

            Vector3 chest = zombie.transform.position + Vector3.up * 1.2f * zombie.transform.localScale.y;
            GameFX.Blood(chest, direction + Vector3.up * 0.5f, false);
            if (Hud != null) Hud.ShowDamageNumber(chest, damage, false, killed);
        }

        if (kills >= 2)
        {
            MissionSystem.Report(MissionType.GrenadeMultiKill);
            Flow.AddScore(150 * (kills - 1));
            ShowMessage(kills >= 4 ? "MASSACRE! x" + kills : "MULTI KILL x" + kills, 1.8f, new Color(1f, 0.55f, 0.15f));
            GameAudio.Play(GameAudio.KillMarker, 0.8f, 0.8f);
        }
    }

    // ---------- Aim ----------

    // the AIM button: tap to bring the gun up, tap again to lower it
    public void ToggleAim()
    {
        if (!Flow.IsPlaying) return;
        // raising the gun during a reload waits for the reload
        if (!Aiming && Reloading) return;
        SetAiming(!Aiming);
        GameAudio.Play(GameAudio.DryFire, 0.5f, Aiming ? 1.5f : 1.2f);
    }

    void SetAiming(bool aiming)
    {
        if (Aiming == aiming) return;
        Aiming = aiming;
        RefreshCrosshair();
    }

    // how far the gun moves (in its parent's space) to put its sights on the crosshair
    Vector3 AimOffset()
    {
        if (aimOffsetKnown || MainCamera == null || gunTransform == null) return aimOffset;
        Vector3 position = gunTransform.localPosition;
        Quaternion rotation = gunTransform.localRotation;
        gunTransform.localPosition = gunRestPosition;
        gunTransform.localRotation = gunRestRotation;

        Transform view = MainCamera.transform;
        Vector3 min = Vector3.one * float.MaxValue;
        Vector3 max = Vector3.one * float.MinValue;
        bool any = false;
        foreach (Renderer part in gunTransform.GetComponentsInChildren<Renderer>())
        {
            if (!part.enabled || part is ParticleSystemRenderer) continue;
            Bounds bounds = part.localBounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 seen = view.InverseTransformPoint(part.transform.TransformPoint(corner));
                min = Vector3.Min(min, seen);
                max = Vector3.Max(max, seen);
            }
            any = true;
        }
        gunTransform.localPosition = position;
        gunTransform.localRotation = rotation;
        if (!any) return aimOffset;

        Vector3 move = view.TransformVector(new Vector3(-(min.x + max.x) * 0.5f, -max.y - SightGap, 0f));
        aimOffset = gunTransform.parent != null ? gunTransform.parent.InverseTransformVector(move) : move;
        aimOffsetKnown = true;
        return aimOffset;
    }

    // turn the crosshair red when it's over a zombie
    public void UpdateAim()
    {
        if (Hud == null) return;
        bool onTarget = false;
        AimedZombie = null;
        if (Flow.IsPlaying && MainCamera != null)
        {
            // traps reach further than a shotgun, so look the full distance and check gun range separately
            Ray ray = AimRay();
            if (CastShot(ray, 30f, out RaycastHit hit))
            {
                ZombieController zombie = hit.collider.GetComponentInParent<ZombieController>();
                if (zombie != null && !zombie.IsDead)
                {
                    AimedZombie = zombie;
                    onTarget = hit.distance <= ActiveWeapon.range;
                }
            }
        }
        Hud.SetAimOnTarget(onTarget);
    }

    // reused by every cast: the crosshair casts each frame
    readonly RaycastHit[] castHits = new RaycastHit[64];

    // nearest hit along the shot, ignoring the gun model and tracers
    bool CastShot(Ray ray, float distance, out RaycastHit closest)
    {
        closest = default;
        float closestDistance = float.MaxValue;
        int count = Physics.SphereCastNonAlloc(ray, Game.shotRadius, castHits, distance, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = castHits[i];
            if (hit.distance >= closestDistance) continue;
            if (gunTransform != null && hit.collider.transform.IsChildOf(gunTransform)) continue;
            if (hit.collider.CompareTag("Bullet")) continue;
            closest = hit;
            closestDistance = hit.distance;
        }
        return closestDistance < float.MaxValue;
    }

    RaycastHit[] CastShotHits(Ray ray, float distance)
    {
        RaycastHit[] hits = Physics.SphereCastAll(ray, Game.shotRadius, distance, ~0, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        return hits;
    }

    // only a streak from the barrel to where the shot landed
    void SpawnTracer(Vector3 start, Vector3 endPoint)
    {
        if (Game.bulletPrefab == null) return;

        Vector3 direction = endPoint - start;
        if (direction.sqrMagnitude < 0.0001f) return;
        GameObject bullet = Instantiate(Game.bulletPrefab, start, Quaternion.LookRotation(direction));

        // damage is applied by the raycast, so the tracer must not trigger anything
        foreach (Collider c in bullet.GetComponentsInChildren<Collider>()) c.enabled = false;

        float bulletSpeed = Game.bulletSpeed;
        Rigidbody body = bullet.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.useGravity = false;
            body.linearVelocity = direction.normalized * bulletSpeed;
        }
        Destroy(bullet, Mathf.Min(direction.magnitude / bulletSpeed, 3f));
    }

    // ---------- Gun model ----------

    // the model in the player's hands follows whichever gun is active
    void ShowHeldModel()
    {
        if (sidearm == null) return;
        WeaponId id = ActiveWeapon.id;
        if (shownWeapon == id) return;
        shownWeapon = id;
        aimOffsetKnown = false;

        if (WeaponModels.HasOwnModel(id) && !heldModels.ContainsKey(id))
        {
            heldModels[id] = WeaponModels.Create(id, gunTransform, out Vector3 muzzleLocal);
            if (heldModels[id] != null) heldMuzzles[id] = muzzleLocal;
        }

        bool ownModel = heldModels.TryGetValue(id, out GameObject shown) && shown != null;
        for (int i = 0; i < sceneGunRenderers.Length; i++)
        {
            if (sceneGunRenderers[i] != null) sceneGunRenderers[i].enabled = !ownModel && sceneGunRendererWasOn[i];
        }
        foreach (KeyValuePair<WeaponId, GameObject> model in heldModels)
        {
            if (model.Value != null) model.Value.SetActive(model.Key == id);
        }
        GunFinish.Dress(ownModel ? shown.GetComponentsInChildren<Renderer>(true) : sceneGunRenderers);
    }

    public void UpdateGunMotion()
    {
        if (gunTransform == null || MainCamera == null) return;
        ShowHeldModel();
        // paused: the gun stays as it was
        if (Time.deltaTime <= 0f) return;

        Transform view = MainCamera.transform;
        aimBlend = Mathf.MoveTowards(aimBlend, Aiming ? 1f : 0f, Time.deltaTime * 7f);
        float steady = Mathf.SmoothStep(0f, 1f, aimBlend);

        GunMotion.Frame frame = ViewMovement(view);
        frame.steady = steady;
        TickThumb(Mathf.Sqrt(frame.turnYaw * frame.turnYaw + frame.turnPitch * frame.turnPitch));
        Lean(view, ref frame);
        motion.Advance(Time.deltaTime, frame);

        // the muzzle dips and rolls while the magazine is changed
        float dip = Reloading ? Mathf.Sin(ActiveMagazine.Progress(Time.time) * Mathf.PI) : 0f;

        // the motion is measured along the view; the gun's own axes and its parent's can point anywhere
        Transform parent = gunTransform.parent;
        Quaternion viewInParent = parent != null ? Quaternion.Inverse(parent.rotation) * view.rotation : view.rotation;
        Vector3 shift = view.TransformVector(new Vector3(motion.Right + Thumb.Side * SlideSide, motion.Up + Thumb.Up * SlideUp - dip * 0.05f, motion.Forward));
        if (parent != null) shift = parent.InverseTransformVector(shift);
        Vector3 aimed = aimBlend > 0f ? AimOffset() * steady : Vector3.zero;
        gunTransform.localPosition = gunRestPosition + aimed + shift;

        Quaternion turn = Quaternion.Euler(motion.Pitch + dip * 28f, motion.Yaw, motion.Roll + dip * 22f);
        gunTransform.localRotation = viewInParent * turn * Quaternion.Inverse(viewInParent) * gunRestRotation;
    }

    // how far the phone turned and moved since the last frame, as the player sees it
    GunMotion.Frame ViewMovement(Transform view)
    {
        GunMotion.Frame frame = default;
        if (viewKnown)
        {
            Vector3 ahead = Quaternion.Inverse(lastViewRotation) * view.forward;
            Vector3 moved = view.InverseTransformDirection(view.position - lastViewPosition);
            if (Vector3.Angle(ahead, Vector3.forward) < LargestTurn && moved.magnitude < LargestStep)
            {
                frame.turnYaw = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
                frame.turnPitch = -Mathf.Asin(Mathf.Clamp(ahead.y, -1f, 1f)) * Mathf.Rad2Deg;
                frame.moveRight = moved.x;
                frame.moveForward = moved.z;
            }
        }
        lastViewRotation = view.rotation;
        lastViewPosition = view.position;
        viewKnown = true;
        return frame;
    }

    // points the barrel at the zombie nearest the crosshair. Only the model turns: shots still go to the crosshair.
    void Lean(Transform view, ref GunMotion.Frame frame)
    {
        if (!Flow.IsPlaying || Reloading) return;
        Vector3 aim = AimRay().direction;
        bool offCentre = Mathf.Abs(Thumb.Side) + Mathf.Abs(Thumb.Up) > 0.02f;
        float closest = LeanFrom;
        // with nothing near the crosshair a gun aimed by thumb points along its line; a level one rests
        Vector3 target = view.position + aim * 6f;
        foreach (ZombieController zombie in Spawner.Alive)
        {
            // a gun that pointed at a hiding zombie would give it away
            if (zombie == null || zombie.IsDead || zombie.IsDormant) continue;
            Vector3 chest = zombie.transform.position + Vector3.up * 1.1f * zombie.transform.localScale.y;
            Vector3 toChest = chest - view.position;
            if (toChest.sqrMagnitude > LeanRange * LeanRange) continue;
            float off = Vector3.Angle(aim, toChest);
            if (off >= closest) continue;
            closest = off;
            target = chest;
        }
        if (closest >= LeanFrom && !offCentre) return;

        // from where the gun is held, beside and below the eye, to the target
        Vector3 rest = gunTransform.parent != null ? gunTransform.parent.TransformPoint(gunRestPosition) : gunRestPosition;
        Vector3 direction = view.InverseTransformDirection(target - rest);
        if (direction.z < 0.3f) return;
        float weight = offCentre ? 1f : Mathf.InverseLerp(LeanFrom, LeanFully, closest);
        // round to wherever the thumb can reach
        float most = offCentre ? MostThumbLean : MostLean;
        float flat = Mathf.Sqrt(direction.x * direction.x + direction.z * direction.z);
        frame.leanYaw = Mathf.Clamp(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, -most, most) * weight;
        frame.leanPitch = Mathf.Clamp(-Mathf.Atan2(direction.y, flat) * Mathf.Rad2Deg, -most, most) * weight;
    }
}

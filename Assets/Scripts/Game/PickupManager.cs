using System.Collections.Generic;
using UnityEngine;

// Supply drops during a fight, power-ups dropped by zombies, and the timed power-up effects.
public class PickupManager : GameSystem
{
    readonly List<GameObject> spawnedPickups = new List<GameObject>();
    GameObject activeAmmoPickup;
    float nextPickupTime;

    float rapidFireUntil;
    float hollowPointsUntil;
    float cryoUntil;

    // rapid fire rounds are free and twice as fast
    public bool RapidFireActive => Time.time < rapidFireUntil;
    public bool CryoActive => Time.time < cryoUntil;
    // hollow points double all damage
    public float DamageBoost => Time.time < hollowPointsUntil ? 2f : 1f;
    // zombies move and attack slower while the cryo pulse is active
    public float ZombieTimeScale => CryoActive ? 0.3f : 1f;

    protected override void OnBind()
    {
        Flow.LevelPrepared += _ => rapidFireUntil = hollowPointsUntil = cryoUntil = 0f;
        Flow.LevelStarted += () => nextPickupTime = Time.time + Game.pickupSpawnInterval;
        Spawner.ZombieKilled += DropPowerUp;
        Spawner.ZombieKilled += DropSalvage;
        SalvagePickup.Preload();
        SupplyDrop.Preload();
    }

    public void Tick()
    {
        // supplies are in the room (SearchSystem). A crate is the way out for a player who runs low with nowhere left
        // to look: a bare room, or one that's been turned over
        bool outOfAmmo = Weapons.AmmoCount <= Game.lowAmmoThreshold && activeAmmoPickup == null;
        if (Game.Search.AnythingLeft) return;
        if (!outOfAmmo && Time.time < nextPickupTime) return;
        nextPickupTime = Time.time + Game.pickupSpawnInterval;

        GameObject ammoPrefab = Game.ammoPickupPrefab;
        GameObject healthPrefab = Game.healthPickupPrefab;
        bool needsAmmo = outOfAmmo || Weapons.AmmoCount <= Game.lowAmmoThreshold;
        bool needsHealth = Player.Current < Player.Max * 0.5f;
        GameObject prefab = needsAmmo ? ammoPrefab
            : needsHealth ? healthPrefab
            : (Random.value < 0.5f ? ammoPrefab : healthPrefab);
        if (prefab == null) return;

        GameObject pickup = SpawnPickup(prefab);
        if (prefab == ammoPrefab) activeAmmoPickup = pickup;
    }

    GameObject SpawnPickup(GameObject prefab)
    {
        // in front of the player, standing on floor ARCore has mapped, so it's easy to find and real
        bool ammo = prefab == Game.ammoPickupPrefab;
        Vector3 position = SupplyDrop.FindSpot(MainCamera.transform, out Vector3 facing);
        GameObject pickup = SupplyDrop.Spawn(prefab, ammo, position, facing);
        TimedObjectDestructor destructor = pickup.AddComponent<TimedObjectDestructor>();
        destructor.time = Game.pickupLifetime;
        spawnedPickups.RemoveAll(p => p == null);
        spawnedPickups.Add(pickup);

        GameFX.Sparkle(position + Vector3.up * 0.2f, Color.white);
        ShowMessage(ammo ? "Supply drop: ammo crate!" : "Supply drop: med kit!");
        return pickup;
    }

    void DropPowerUp(ZombieController zombie)
    {
        if (!Flow.IsPlaying) return;

        bool big = zombie.Type == ZombieType.Brute || zombie.Type == ZombieType.Riot;
        float dropChance = big ? Game.bruteDropChance : Game.powerUpDropChance;
        if (!zombie.IsBoss && Random.value < dropChance)
        {
            PowerUpType type = (PowerUpType)Random.Range(0, 4);
            PowerUpPickup powerUp = PowerUpPickup.Spawn(type, new Vector3(zombie.transform.position.x, ARWorld.FloorY + PowerUpPickup.Hover, zombie.transform.position.z));
            spawnedPickups.Add(powerUp.gameObject);
            ShowMessage(PowerUpPickup.DisplayName(type) + " dropped!");
        }
    }

    // now and then the dead leave something useful for the workbench; brutes more often
    void DropSalvage(ZombieController zombie)
    {
        if (!Flow.IsPlaying || zombie.IsBoss) return;
        float chance = zombie.Type == ZombieType.Brute ? 0.55f : 0.2f;
        if (Random.value >= chance) return;

        Vector3 floor = zombie.transform.position;
        floor.y = ARWorld.FloorY;
        // beside the body, not under it
        Vector2 aside = Random.insideUnitCircle.normalized * 0.35f;
        floor += new Vector3(aside.x, 0f, aside.y);
        SalvagePickup piece = SalvagePickup.Spawn(Salvage.Roll(Random.value), floor);
        spawnedPickups.Add(piece.gameObject);
    }

    public void CollectSalvage(SalvageType type)
    {
        Salvage.Add(type, 1);
        GameAudio.Play(GameAudio.Pickup, 0.7f, 1.25f);
        MissionSystem.Report(MissionType.CollectPickups);
        // the first time, say what it's for
        const string HintKey = "SalvageHintShown";
        if (PlayerPrefs.GetInt(HintKey, 0) == 0)
        {
            PlayerPrefs.SetInt(HintKey, 1);
            PlayerPrefs.Save();
            ShowMessage("+1 " + Salvage.Name(type).ToUpper() + "\nCraft with it: SHOP & CRAFT > WORKBENCH", 3.5f);
        }
        else ShowMessage("+1 " + Salvage.Name(type).ToUpper() + "  (" + Salvage.Count(type) + ")");
    }

    public void ActivatePowerUp(PowerUpType type)
    {
        GameAudio.Play(GameAudio.PowerUp, 0.8f);
        ShowMessage(PowerUpPickup.DisplayName(type) + "!", 2f);
        MissionSystem.Report(MissionType.CollectPickups);

        switch (type)
        {
            case PowerUpType.RapidFire:
                rapidFireUntil = Time.time + 8f;
                break;
            case PowerUpType.HollowPoints:
                hollowPointsUntil = Time.time + 10f;
                break;
            case PowerUpType.CryoPulse:
                cryoUntil = Time.time + 8f;
                GameFX.Shockwave(FloorUnderPlayer(), PowerUpPickup.TypeColor(type));
                break;
            case PowerUpType.Shockwave:
                Vector3 center = FloorUnderPlayer();
                GameFX.Shockwave(center, PowerUpPickup.TypeColor(type));
                GameAudio.Play(GameAudio.Impact, 1f, 1.3f);
                if (Hud != null) Hud.Shake(12f);
                foreach (ZombieController zombie in Spawner.Alive.ToArray())
                {
                    if (zombie == null) continue;
                    Vector3 offset = zombie.transform.position - center;
                    offset.y = 0f;
                    if (offset.magnitude <= 5f) zombie.TakeDamage(zombie.IsBoss ? 200f : 250f, offset.normalized);
                }
                break;
        }
    }

    // without the orb's fanfare: the blood rush brings its own
    public void StartRapidFire(float seconds)
    {
        rapidFireUntil = Mathf.Max(rapidFireUntil, Time.time + seconds);
    }

    // the active power-ups and their seconds left, for under the objective
    public string PowerUpStatus()
    {
        string status = string.Empty;
        status += TimerLabel(PowerUpType.RapidFire, rapidFireUntil);
        status += TimerLabel(PowerUpType.HollowPoints, hollowPointsUntil);
        status += TimerLabel(PowerUpType.CryoPulse, cryoUntil);
        return status;
    }

    static string TimerLabel(PowerUpType type, float until)
    {
        float left = until - Time.time;
        if (left <= 0f) return string.Empty;
        string hex = ColorUtility.ToHtmlStringRGB(PowerUpPickup.TypeColor(type));
        return "\n<color=#" + hex + ">" + PowerUpPickup.DisplayName(type) + " " + Mathf.CeilToInt(left) + "s</color>";
    }

    public void ClearAll()
    {
        foreach (GameObject pickup in spawnedPickups)
        {
            if (pickup != null) Destroy(pickup);
        }
        spawnedPickups.Clear();
    }

    // a shot or tap that lands on a pickup collects it
    public static bool TryCollect(Collider other)
    {
        PowerUpPickup powerUp = other.GetComponentInParent<PowerUpPickup>();
        if (powerUp != null)
        {
            powerUp.Collect();
            return true;
        }
        StoryItem story = other.GetComponentInParent<StoryItem>();
        if (story != null)
        {
            story.Collect();
            return true;
        }
        SalvagePickup salvage = other.GetComponentInParent<SalvagePickup>();
        if (salvage != null)
        {
            salvage.Collect();
            return true;
        }
        IncreaseAmmoScript ammo = other.GetComponentInParent<IncreaseAmmoScript>();
        if (ammo != null)
        {
            ammo.Collect();
            return true;
        }
        IncreaseHealthScript health = other.GetComponentInParent<IncreaseHealthScript>();
        if (health != null)
        {
            health.Collect();
            return true;
        }
        return false;
    }
}

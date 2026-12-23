using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The gadgets the player sets down in a fight (GadgetSystem places them). Their models come from
// Tools~/Blender/gadgets.py, in Resources/Gadgets; each one tidies itself away when it is spent.

// A scrap-built sentry gun: turns to the nearest zombie in range and fires until its belt runs out.
public class SentryTurret : MonoBehaviour
{
    const float Range = 7f;
    const float ShotInterval = 0.3f;
    const float ShotDamage = 22f;
    const int Rounds = 80;
    const float Lifetime = 35f;
    const float TurnSpeed = 320f;
    // the gun's height above the floor, and its muzzle in front of the turning point
    const float PivotHeight = 0.38f;
    static readonly Vector3 MuzzleLocal = new Vector3(0f, 0.055f, 0.42f);

    Transform pivot;
    ZombieController target;
    float nextShot;
    float nextLook;
    float endTime;
    int roundsLeft = Rounds;
    AudioClip shot;

    public static SentryTurret Place(Vector3 floor, Quaternion facing, AudioClip shot)
    {
        GameObject root = new GameObject("Sentry Turret");
        root.transform.SetPositionAndRotation(floor, facing);
        SentryTurret turret = root.AddComponent<SentryTurret>();
        turret.shot = shot;

        GameObject legs = GameFX.NewModel("Gadgets/TurretBase");
        if (legs != null)
        {
            legs.transform.SetParent(root.transform, false);
            legs.transform.localPosition = Vector3.up * 0.188f;
        }
        turret.pivot = new GameObject("Pivot").transform;
        turret.pivot.SetParent(root.transform, false);
        turret.pivot.localPosition = Vector3.up * PivotHeight;
        GameObject gun = GameFX.NewModel("Gadgets/TurretHead");
        if (gun != null)
        {
            gun.transform.SetParent(turret.pivot, false);
            // the model is centred on its middle; put its yoke on the turning point
            gun.transform.localPosition = new Vector3(0f, 0.065f, 0.16f);
        }
        return turret;
    }

    void Start()
    {
        endTime = Time.time + Lifetime;
        GameFX.Dust(transform.position, 0.6f);
        GameAudio.PlayAt(GameAudio.Footstep, transform.position, 1f, 0.6f);
    }

    void Update()
    {
        GameControllerScript game = GameControllerScript.Instance;
        if (game == null || !game.IsPlaying) return;
        if (Time.time >= endTime || roundsLeft <= 0)
        {
            StartCoroutine(Shutdown());
            enabled = false;
            return;
        }

        if (Time.time >= nextLook)
        {
            nextLook = Time.time + 0.2f;
            target = Nearest(game);
        }
        if (target == null || target.IsDead) return;

        Vector3 aim = target.transform.position - pivot.position;
        aim.y = 0f;
        if (aim.sqrMagnitude < 0.0001f) return;
        Quaternion want = Quaternion.LookRotation(aim);
        pivot.rotation = Quaternion.RotateTowards(pivot.rotation, want, TurnSpeed * Time.deltaTime);
        if (Quaternion.Angle(pivot.rotation, want) < 8f && Time.time >= nextShot) Fire(aim.normalized);
    }

    ZombieController Nearest(GameControllerScript game)
    {
        ZombieController best = null;
        float bestDistance = Range;
        foreach (ZombieController zombie in game.Spawner.Alive)
        {
            if (zombie == null || zombie.IsDead || zombie.IsDormant) continue;
            Vector3 offset = zombie.transform.position - transform.position;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = zombie;
            }
        }
        return best;
    }

    void Fire(Vector3 direction)
    {
        nextShot = Time.time + ShotInterval;
        roundsLeft--;
        Vector3 muzzle = pivot.TransformPoint(MuzzleLocal);
        GameFX.MuzzleFlash(muzzle, direction);
        GameAudio.PlayAt(shot, muzzle, 0.45f, Random.Range(1.35f, 1.5f));

        float damage = ShotDamage - target.SoakShot(ShotDamage, false);
        Vector3 chest = target.transform.position + Vector3.up * 1.2f * target.transform.localScale.y;
        target.TakeDamage(damage, direction);
        GameFX.Blood(chest, -direction + Vector3.up * 0.3f, false);
    }

    // out of ammo or time: a fizz of sparks, then it folds down into the floor
    IEnumerator Shutdown()
    {
        GameFX.Sparkle(pivot.position, new Color(1f, 0.8f, 0.4f));
        GameAudio.PlayAt(GameAudio.DryFire, pivot.position, 1f, 0.7f);
        yield return new WaitForSeconds(1f);
        Vector3 start = transform.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime)
        {
            transform.position = start + Vector3.down * t * 0.5f;
            yield return null;
        }
        Destroy(gameObject);
    }
}

// A proximity mine: arms after a moment, then goes off like a grenade when a zombie steps close.
public class ProximityMine : MonoBehaviour
{
    const float ArmSeconds = 1.5f;
    const float TriggerDistance = 0.9f;
    float armedAt;
    float nextBlink;
    bool spent;

    public static ProximityMine Place(Vector3 floor, Quaternion facing)
    {
        GameObject root = new GameObject("Proximity Mine");
        root.transform.SetPositionAndRotation(floor, facing);
        GameObject model = GameFX.NewModel("Gadgets/Mine");
        if (model != null)
        {
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.up * 0.036f;
        }
        return root.AddComponent<ProximityMine>();
    }

    void Start()
    {
        armedAt = Time.time + ArmSeconds;
        GameAudio.PlayAt(GameAudio.DryFire, transform.position, 0.8f, 1.4f);
    }

    void Update()
    {
        GameControllerScript game = GameControllerScript.Instance;
        if (spent || game == null || !game.IsPlaying || Time.time < armedAt) return;

        // a red blink so the player can see it is live
        if (Time.time >= nextBlink)
        {
            nextBlink = Time.time + 1.2f;
            GameFX.FlashLight(transform.position + Vector3.up * 0.1f, new Color(1f, 0.1f, 0.05f), 1.2f, 0.6f, 0.12f);
        }

        foreach (ZombieController zombie in game.Spawner.Alive)
        {
            if (zombie == null || zombie.IsDead || zombie.IsDormant) continue;
            Vector3 offset = zombie.transform.position - transform.position;
            offset.y = 0f;
            if (offset.magnitude > TriggerDistance) continue;
            spent = true;
            game.Weapons.Explode(transform.position);
            Destroy(gameObject);
            return;
        }
    }
}

// An alarm clock taped to a gas canister: thrown out, it rings and draws every zombie that hears it,
// then blows up among them.
public class NoiseDecoy : MonoBehaviour
{
    const float FlightSeconds = 0.6f;
    const float FuseSeconds = 7f;
    const float LureRadius = 9f;

    Vector3 from, to;
    float landedAt = -1f;
    float nextRing;

    public static NoiseDecoy Throw(Vector3 from, Vector3 floorTarget)
    {
        GameObject root = new GameObject("Noise Decoy");
        root.transform.position = from;
        GameObject model = GameFX.NewModel("Gadgets/Decoy");
        if (model != null)
        {
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.up * 0.097f;
        }
        NoiseDecoy decoy = root.AddComponent<NoiseDecoy>();
        decoy.from = from;
        decoy.to = floorTarget;
        return decoy;
    }

    IEnumerator Start()
    {
        GameAudio.Play(GameAudio.Throw, 0.7f, 1.1f);
        // a short lob onto the floor
        for (float t = 0f; t < FlightSeconds; t += Time.deltaTime)
        {
            float k = t / FlightSeconds;
            transform.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.6f;
            transform.rotation = Quaternion.Euler(0f, k * 540f, 0f);
            yield return null;
        }
        transform.position = to;
        landedAt = Time.time;
        ZombieController.SetLure(to, LureRadius);
    }

    void Update()
    {
        if (landedAt < 0f) return;
        GameControllerScript game = GameControllerScript.Instance;
        if (game == null || !game.IsPlaying)
        {
            ZombieController.ClearLure(to);
            Destroy(gameObject);
            return;
        }

        if (Time.time >= nextRing)
        {
            nextRing = Time.time + 0.75f;
            GameAudio.PlayAt(GameAudio.Ring, transform.position + Vector3.up * 0.15f, 1f);
            game.Spawner.MakeNoise(transform.position, LureRadius);
            GameFX.FlashLight(transform.position + Vector3.up * 0.15f, new Color(1f, 0.15f, 0.1f), 1.5f, 0.8f, 0.15f);
        }
        // a little shake as it rings
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, Mathf.Sin(Time.time * 60f) * 4f);

        if (Time.time >= landedAt + FuseSeconds)
        {
            ZombieController.ClearLure(to);
            game.Weapons.Explode(transform.position);
            Destroy(gameObject);
        }
    }

    void OnDestroy()
    {
        ZombieController.ClearLure(to);
    }
}

// A coil of barbed wire: zombies walking through it slow to a crawl and get cut.
public class BarbedWire : MonoBehaviour
{
    const float Lifetime = 45f;
    const float SlowFactor = 0.35f;
    const float CutDamage = 5f;
    // half its length and depth on the floor
    static readonly Vector2 HalfSize = new Vector2(0.6f, 0.28f);

    static readonly List<BarbedWire> placed = new List<BarbedWire>();
    float endTime;
    float nextCut;

    public static BarbedWire Place(Vector3 floor, Quaternion facing)
    {
        GameObject root = new GameObject("Barbed Wire");
        root.transform.SetPositionAndRotation(floor, facing);
        GameObject model = GameFX.NewModel("Gadgets/Wire");
        if (model != null)
        {
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.up * 0.218f;
        }
        return root.AddComponent<BarbedWire>();
    }

    // how much slower a zombie standing here moves (1 when it isn't in any wire)
    public static float SpeedAt(Vector3 position)
    {
        foreach (BarbedWire wire in placed)
        {
            if (wire != null && wire.Contains(position)) return SlowFactor;
        }
        return 1f;
    }

    bool Contains(Vector3 position)
    {
        Vector3 local = transform.InverseTransformPoint(position);
        return Mathf.Abs(local.x) <= HalfSize.x && Mathf.Abs(local.z) <= HalfSize.y;
    }

    void OnEnable() => placed.Add(this);
    void OnDisable() => placed.Remove(this);

    void Start()
    {
        endTime = Time.time + Lifetime;
        GameAudio.PlayAt(GameAudio.Footstep, transform.position, 1f, 0.8f);
    }

    void Update()
    {
        GameControllerScript game = GameControllerScript.Instance;
        if (game == null || !game.IsPlaying) return;
        if (Time.time >= endTime)
        {
            Destroy(gameObject);
            return;
        }
        if (Time.time < nextCut) return;
        nextCut = Time.time + 0.5f;
        foreach (ZombieController zombie in game.Spawner.Alive.ToArray())
        {
            if (zombie == null || zombie.IsDead || !Contains(zombie.transform.position)) continue;
            zombie.TakeDamage(CutDamage, -zombie.transform.forward);
            if (Random.value < 0.4f) GameFX.Blood(zombie.transform.position + Vector3.up * 0.4f, Vector3.up, false);
        }
    }
}

using System.Collections;
using UnityEngine;

// The later kinds of zombie, and the Blender gear they wear (Tools~/Blender/zombie_gear.py):
//   Riot     - police in a helmet and stab vest. The vest soaks most of a body shot until it breaks off;
//              the visor is cracked, so headshots and explosions get through.
//   Bloater  - swollen with acid. It bursts when it dies, hurting the player and other zombies close by.
//   Screamer - stops and shrieks for the horde. Shooting it mid-scream cuts the call off.
public partial class ZombieController
{
    // Riot: how much the vest can soak before it breaks, and how much of a body shot it takes
    const float VestStrength = 260f;
    const float VestSoak = 0.75f;
    float armourLeft;
    GameObject vest;

    // Bloater
    const float BurstRadius = 2.2f;
    const float BurstPlayerDamage = 22f;
    const float BurstZombieDamage = 130f;
    GameObject sac;

    // Screamer
    const float ScreamRange = 6f;
    const float ScreamSeconds = 1.3f;
    bool screaming;
    bool screamCut;
    int screamsLeft;
    float nextScreamTime;

    public bool HasArmour => armourLeft > 0f;
    public bool IsScreaming => screaming;

    // ---------- Gear ----------

    // puts a kind's gear on a zombie model; also used by the editor for the Zombie-dex portraits.
    // Call it while the model is still in its rest pose (right after it is made), so the gear lines up.
    // Returns the pieces in order: Riot (helmet, vest), Bloater (sac); empty for the others.
    public static GameObject[] Dress(ZombieType type, Transform zombie)
    {
        Animator animator = zombie.GetComponentInChildren<Animator>();
        float size = zombie.lossyScale.y;
        switch (type)
        {
            case ZombieType.Riot:
                return new[]
                {
                    Wear("RiotHelmet", zombie, animator, HumanBodyBones.Head, "head", new Vector3(0f, 0.15f, 0.01f), size * 1.35f),
                    Wear("RiotVest", zombie, animator, HumanBodyBones.Chest, "spine1", new Vector3(0f, 0.04f, 0f), size * 1.08f),
                };
            case ZombieType.Bloater:
                return new[] { Wear("BloaterSac", zombie, animator, HumanBodyBones.Spine, "spine", new Vector3(0f, 0.1f, 0.06f), size * 1.2f) };
            default:
                return new GameObject[0];
        }
    }

    // a piece of gear fixed to a bone so it moves with the body. The offset is in the zombie's own space
    // (x right, y up, z forward), in metres for a full-size zombie, and size scales the model as made in
    // Blender; null when the bone or model is missing.
    static GameObject Wear(string model, Transform zombie, Animator animator, HumanBodyBones humanBone, string boneName,
        Vector3 offset, float size)
    {
        Transform bone = null;
        if (animator != null && animator.isHuman) bone = animator.GetBoneTransform(humanBone);
        if (bone == null)
        {
            // models without a humanoid rig: the first bone whose name ends with the plain name (mixamorig:Spine1)
            foreach (Transform t in zombie.GetComponentsInChildren<Transform>())
            {
                string name = t.name.ToLower();
                if (name.EndsWith(boneName) || name.EndsWith(":" + boneName)) { bone = t; break; }
            }
        }
        if (bone == null) return null;

        GameObject gear = GameFX.NewModel("ZombieGear/" + model);
        if (gear == null) return null;
        gear.transform.SetPositionAndRotation(bone.position + zombie.rotation * offset * size, zombie.rotation);
        gear.transform.localScale = Vector3.one * size;
        gear.transform.SetParent(bone, true);
        foreach (Transform t in gear.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = zombie.gameObject.layer;
        return gear;
    }

    // set up a later kind after Configure has sized and tinted it
    void DressForType()
    {
        GameObject[] gear = Dress(Type, transform);
        switch (Type)
        {
            case ZombieType.Riot:
                armourLeft = VestStrength;
                vest = gear.Length > 1 ? gear[1] : null;
                break;
            case ZombieType.Bloater:
                sac = gear.Length > 0 ? gear[0] : null;
                break;
            case ZombieType.Screamer:
                screamsLeft = 2;
                nextScreamTime = Time.time + Random.Range(2f, 4f);
                break;
        }
    }

    // ---------- Riot ----------

    // a boss in riot gear with a much stronger vest (Chapter 6's commander); call right after Configure
    public void MakeArmouredBoss(string name)
    {
        DisplayName = name;
        GameObject[] gear = Dress(ZombieType.Riot, transform);
        vest = gear.Length > 1 ? gear[1] : null;
        armourLeft = VestStrength * 3f;
        baseTint = new Color(0.78f, 0.8f, 0.9f, 1f);
        SetTint(baseTint);
    }

    // how much of a gun's hit the vest takes; headshots go through the cracked visor
    public float SoakShot(float damage, bool headshot)
    {
        if (armourLeft <= 0f || headshot || isDead) return 0f;
        float soaked = Mathf.Min(damage * VestSoak, armourLeft);
        armourLeft -= soaked;
        if (armourLeft <= 0f) StartCoroutine(DropVest());
        return soaked;
    }

    // the broken vest slides off and lies at the zombie's feet until the body goes
    IEnumerator DropVest()
    {
        if (vest == null) yield break;
        GameObject dropped = vest;
        vest = null;
        dropped.transform.SetParent(transform, true);
        Vector3 start = dropped.transform.position;
        Quaternion startRotation = dropped.transform.rotation;
        Vector3 end = new Vector3(start.x, transform.position.y + 0.06f * transform.localScale.y, start.z) + transform.forward * 0.25f;
        Quaternion endRotation = Quaternion.LookRotation(Vector3.up, transform.forward);
        for (float t = 0f; t < 0.45f; t += Time.deltaTime)
        {
            if (dropped == null) yield break;
            float k = t / 0.45f;
            dropped.transform.SetPositionAndRotation(Vector3.Lerp(start, end, k * k), Quaternion.Slerp(startRotation, endRotation, k));
            yield return null;
        }
        if (dropped != null) dropped.transform.SetPositionAndRotation(end, endRotation);
    }

    // ---------- Bloater ----------

    // the acid sac bursts: splash, a sickly flash, and damage to everything close
    void Burst()
    {
        float size = transform.localScale.y;
        Vector3 centre = transform.position + Vector3.up * 1.05f * size;
        if (sac != null) Destroy(sac);

        Color acid = new Color(0.62f, 0.95f, 0.18f, 1f);
        GameFX.Burst(centre, Vector3.up, acid, 60, 4.5f, 0.07f, 0.9f, 1.4f, 180f);
        GameFX.Burst(centre, Vector3.up, new Color(0.32f, 0.42f, 0.1f, 0.7f), 24, 1.1f, 0.6f, 1.6f, -0.1f, 180f);
        GameFX.Shockwave(transform.position + Vector3.up * 0.05f, acid);
        GameFX.FlashLight(centre, acid, 5f, 4f, 0.25f);
        GameAudio.PlayAt(GameAudio.Explosion, centre, 0.7f, 1.5f);
        GameAudio.PlayAt(GameAudio.AcidSplash, centre, 1f);

        GameControllerScript game = GameControllerScript.Instance;
        if (game == null || !game.IsPlaying || mainCamera == null) return;

        Vector3 player = mainCamera.transform.position - transform.position;
        player.y = 0f;
        float playerDistance = player.magnitude;
        if (playerDistance < BurstRadius)
        {
            game.DamagePlayer(BurstPlayerDamage * Mathf.Lerp(1f, 0.4f, playerDistance / BurstRadius));
            if (game.UI != null)
            {
                game.UI.ShowMessage("ACID BURST! Shoot bloaters from further away", 2f, acid);
                if (game.UI.Hud != null) game.UI.Hud.Shake(10f);
            }
        }
        else if (playerDistance < 5f && game.UI != null && game.UI.Hud != null)
        {
            game.UI.Hud.Shake(4f);
        }

        // zombies caught in it take the acid too, and other bloaters go up in turn
        foreach (ZombieController other in game.Spawner.Alive.ToArray())
        {
            if (other == null || other == this || other.IsDead) continue;
            Vector3 offset = other.transform.position - transform.position;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance > BurstRadius) continue;
            float damage = BurstZombieDamage * Mathf.Lerp(1f, 0.5f, distance / BurstRadius) * (other.IsBoss ? 0.5f : 1f);
            other.TakeDamage(damage, distance > 0.01f ? offset / distance : transform.forward);
        }
    }

    // ---------- Screamer ----------

    void UpdateScreamer(GameControllerScript game)
    {
        if (screaming || screamsLeft <= 0 || Time.time < nextScreamTime || Time.time < staggerUntil || game == null) return;
        Vector3 toPlayer = mainCamera.transform.position - transform.position;
        toPlayer.y = 0f;
        if (toPlayer.magnitude > ScreamRange) return;
        StartCoroutine(ScreamForHelp(game));
    }

    IEnumerator ScreamForHelp(GameControllerScript game)
    {
        screaming = true;
        screamCut = false;
        screamsLeft--;
        attackReadyTime = -1f;
        currentAnimState = null;
        PlayAnim(ScreamState);
        Groan(1.7f);
        GameAudio.PlayAt(GameAudio.Shriek, transform.position + Vector3.up * 1.6f * transform.localScale.y, 1f);
        if (game.UI != null) game.UI.ShowMessage("SCREAMER! Shoot it before it calls the horde", 1.5f, new Color(0.85f, 0.6f, 1f));

        for (float t = 0f; t < ScreamSeconds; t += Time.deltaTime)
        {
            if (isDead) yield break;
            if (screamCut) break;
            FaceCamera();
            yield return null;
        }

        if (screamCut)
        {
            // shot mid-scream: it chokes, and tries again later
            nextScreamTime = Time.time + 6f;
            screamsLeft++;
            if (game.UI != null) game.UI.ShowMessage("Scream cut off!", 1f, new Color(0.85f, 0.6f, 1f));
        }
        else
        {
            nextScreamTime = Time.time + 14f;
            if (game.IsPlaying) game.SummonMinions(transform.position, 2);
        }
        currentAnimState = null;
        screaming = false;
    }
}

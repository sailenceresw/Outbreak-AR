using System.Collections.Generic;
using UnityEngine;

// Supplies come from the player's own room. Real things (ThingSpotter), tables and other raised surfaces can each be
// searched once a level: stand by one, keep it in view, and wait while the dead get closer. Now and then something was
// already in there. Bandages found this way are wound by standing still, so healing costs a quiet moment as well.
public class SearchSystem : GameSystem
{
    class Spot
    {
        public ThingKind kind;
        public Vector3 position;
        public float reach;
        public bool searched;
        public ParticleSystem glow;
        // raised surfaces have no name of their own until the model gives them one
        public bool named;
    }

    const float NearEnough = 1.15f, LookingAt = 38f;
    const float LookEvery = 0.75f, SameSpot = 0.8f;
    const int GlowsAtOnce = 4;
    const float GlowWithin = 5f;
    const float SearchNoise = 3.2f;
    const int MostBandages = 3;
    const float ZombieTooNear = 2.3f;
    const float QuietAfter = 1.2f;
    const string HintKey = "SearchHintShown", BandageHintKey = "BandageHintShown";
    static readonly Color Glow = new Color(1f, 0.8f, 0.35f);

    readonly List<Spot> spots = new List<Spot>();
    readonly List<Vector4> surfaces = new List<Vector4>();
    readonly BandageHold hold = new BandageHold();
    Spot current;
    float progress, nextLook, lastHealth, lastDisturbed, personSaid = -100f;
    int noisesLeft;

    public int Bandages { get; private set; }

    // whether there is still somewhere to look, so a crate only has to come when there isn't
    public bool AnythingLeft
    {
        get
        {
            foreach (Spot spot in spots) if (!spot.searched) return true;
            return false;
        }
    }

    protected override void OnBind()
    {
        Flow.LevelStarted += BeginLevel;
        Flow.StateChanged += state =>
        {
            if (state == GameControllerScript.GameState.Playing) return;
            Stop();
            foreach (Spot spot in spots) SetGlow(spot, false);
        };
    }

    // the spotter is made after the systems are bound
    public void Listen(ThingSpotter spotter)
    {
        if (spotter == null) return;
        spotter.Found += (thing, _) => Add(thing.kind, new Vector3(thing.x, thing.y, thing.z), thing.reach, true);
        spotter.PersonSeen += OnPerson;
    }

    void BeginLevel()
    {
        foreach (Spot spot in spots) spot.searched = false;
        Bandages = Mathf.Max(Bandages, 1);
        // nothing jumps out in the first fight
        noisesLeft = Flow.CurrentLevelIndex == 0 ? 0 : 1 + (Flow.CurrentLevelIndex / 6);
        lastHealth = Player.Current;
        lastDisturbed = Time.time;
        progress = 0f;
        current = null;
    }

    void Add(ThingKind kind, Vector3 position, float reach, bool named)
    {
        foreach (Spot spot in spots)
        {
            Vector3 gap = spot.position - position;
            gap.y = 0f;
            if (gap.magnitude > SameSpot) continue;
            // the same table, now that the model knows what it is
            if (!spot.named && named)
            {
                spot.kind = kind;
                spot.named = true;
            }
            return;
        }
        spots.Add(new Spot { kind = kind, position = position, reach = Mathf.Clamp(reach, 0.2f, 1f), named = named });
    }

    // a real person walked in: worth a line, because the dead are being shot at
    void OnPerson()
    {
        if (!Flow.IsPlaying || Time.time - personSaid < 60f || Hud == null) return;
        personSaid = Time.time;
        Hud.ShowBanner("SOMEONE'S HERE", "A living person. Lower the phone and check on them.", 2.2f);
    }

    public void Tick()
    {
        if (MainCamera == null) return;
        if (Player.Current < lastHealth - 0.01f || Weapons.JustFired) lastDisturbed = Time.time;
        lastHealth = Player.Current;

        if (Time.time >= nextLook)
        {
            nextLook = Time.time + LookEvery;
            ARWorld.RaisedSurfaces(surfaces);
            foreach (Vector4 surface in surfaces) Add(ThingKind.Table, surface, surface.w, false);
            ShowNearestGlows();
        }
        // searching comes first: both are done standing still
        if (!Search()) Bandage();
    }

    // ---------- Searching ----------

    bool Search()
    {
        Spot spot = SpotInReach();
        if (spot != current)
        {
            current = spot;
            progress = 0f;
            if (spot != null) Hint(HintKey, "Search your real room.\nStay close and keep it in view");
        }
        if (spot == null) return false;
        if (progress <= 0f)
        {
            // rummaging can be heard
            Spawner.MakeNoise(spot.position, SearchNoise);
            GameAudio.PlayAt(GameAudio.Footstep, spot.position, 0.7f, 0.6f);
        }
        progress += Time.deltaTime / SearchLoot.Seconds;
        if (Hud != null) Hud.SetTask("SEARCHING" + (spot.named ? " THE " + Things.Name(spot.kind) : string.Empty), progress);
        if (progress < 1f) return true;

        spot.searched = true;
        SetGlow(spot, false);
        current = null;
        progress = 0f;
        Give(spot);
        return true;
    }

    Spot SpotInReach()
    {
        Transform eye = MainCamera.transform;
        Spot best = null;
        float nearest = float.MaxValue;
        foreach (Spot spot in spots)
        {
            if (spot.searched) continue;
            Vector3 to = spot.position - eye.position;
            float flat = new Vector2(to.x, to.z).magnitude;
            if (flat > NearEnough + spot.reach || flat >= nearest) continue;
            if (Vector3.Angle(eye.forward, to) > LookingAt) continue;
            nearest = flat;
            best = spot;
        }
        return best;
    }

    void Give(Spot spot)
    {
        bool lowAmmo = Weapons.AmmoCount <= Game.lowAmmoThreshold;
        bool hurt = Player.Current < Player.Max * 0.5f && Bandages == 0;
        LootKind loot = SearchLoot.Roll(spot.kind, lowAmmo, hurt, noisesLeft > 0, () => Random.value);
        if (loot == LootKind.Bandage && Bandages >= MostBandages) loot = LootKind.Cloth;
        switch (loot)
        {
            case LootKind.Ammo:
                // tells the player itself, by gun
                Weapons.AddAmmo(0);
                break;
            case LootKind.Bandage:
                Bandages++;
                GameAudio.Play(GameAudio.Pickup, 0.7f, 1.1f);
                ShowMessage("+1 BANDAGE  (" + Bandages + ")", 1.8f, UIStyle.Toxic);
                break;
            case LootKind.Scrap: Pickups.CollectSalvage(SalvageType.Scrap); break;
            case LootKind.Cloth: Pickups.CollectSalvage(SalvageType.Cloth); break;
            case LootKind.Chemicals: Pickups.CollectSalvage(SalvageType.Chemicals); break;
            case LootKind.Wire: Pickups.CollectSalvage(SalvageType.Wire); break;
            case LootKind.Grenade: Weapons.AddGrenade(); break;
            case LootKind.Noise:
                noisesLeft--;
                GameAudio.PlayAt(GameAudio.Shriek, spot.position, 0.9f, 0.8f);
                if (Hud != null) Hud.Shake(10f);
                ShowMessage("IT MOVED.\n<size=70%>Something heard you</size>", 1.8f, new Color(1f, 0.35f, 0.25f));
                Spawner.ComeFromBehind();
                break;
            default:
                ShowMessage("Nothing left in there", 1.2f);
                break;
        }
        if (loot != LootKind.Nothing) GameFX.Sparkle(spot.position, Glow);
    }

    // ---------- Bandage ----------

    void Bandage()
    {
        bool hurt = Bandages > 0 && Player.Current < Player.Max * BandageHold.WorthBelow;
        if (hurt && Player.Current < Player.Max * 0.5f) Hint(BandageHintKey, "Hurt? Find a quiet moment\nand stand still to use a bandage");
        bool disturbed = Time.time - lastDisturbed < QuietAfter || ZombieNear();
        float speed = ThingSpotter.Instance != null ? ThingSpotter.Instance.WalkSpeed : 0f;
        bool done = hold.Tick(Time.deltaTime, speed, disturbed, hurt);
        if (Hud != null) Hud.SetTask(hold.Winding ? "BANDAGING. STAY STILL" : null, hold.Progress);
        if (!done) return;
        Bandages--;
        Player.Heal(BandageHold.Heals);
        lastHealth = Player.Current;
        GameAudio.Play(GameAudio.Pickup, 0.7f, 0.9f);
        ShowMessage("+" + Mathf.RoundToInt(BandageHold.Heals) + " HEALTH\n<size=70%>" + (Bandages > 0 ? Bandages + " bandage" + (Bandages > 1 ? "s" : "") + " left" : "That was the last one") + "</size>", 1.8f, UIStyle.Toxic);
    }

    bool ZombieNear()
    {
        foreach (ZombieController zombie in Spawner.Alive)
        {
            if (zombie == null || zombie.IsDead || zombie.IsDormant) continue;
            Vector3 gap = zombie.transform.position - MainCamera.transform.position;
            gap.y = 0f;
            if (gap.magnitude < ZombieTooNear) return true;
        }
        return false;
    }

    void Stop()
    {
        current = null;
        progress = 0f;
        hold.Tick(0f, 0f, true, false);
        if (Hud != null) Hud.SetTask(null, 0f);
    }

    // ---------- Showing where ----------

    void ShowNearestGlows()
    {
        Vector3 eye = MainCamera.transform.position;
        spots.Sort((a, b) => (a.position - eye).sqrMagnitude.CompareTo((b.position - eye).sqrMagnitude));
        int shown = 0;
        foreach (Spot spot in spots)
        {
            bool show = !spot.searched && shown < GlowsAtOnce && Vector3.Distance(spot.position, eye) < GlowWithin;
            SetGlow(spot, show);
            if (show) shown++;
        }
    }

    void SetGlow(Spot spot, bool on)
    {
        if (on && spot.glow == null)
        {
            GameObject holder = new GameObject("SearchGlow");
            holder.transform.position = spot.position;
            spot.glow = GameFX.Aura(holder.transform, Glow);
        }
        if (spot.glow == null) return;
        if (on && !spot.glow.isPlaying) spot.glow.Play();
        else if (!on && spot.glow.isPlaying) spot.glow.Stop();
    }

    void Hint(string key, string text)
    {
        if (PlayerPrefs.GetInt(key, 0) == 1) return;
        PlayerPrefs.SetInt(key, 1);
        SaveQueue.Request();
        ShowMessage(text, 3.5f);
    }
}

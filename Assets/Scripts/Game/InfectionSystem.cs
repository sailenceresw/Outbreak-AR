using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Dying in the story isn't the end of you. Health at zero is a bite: a minute to reach the antidote. Too late,
// and the player turns and sees through the zombie's eyes (TurnedView). What they became then walks into a later
// fight, and so can a friend's, sent as a challenge code. The bite and turning are for campaign levels only.
public class InfectionSystem : GameSystem
{
    // the vial has to be walked to at first; after this it can be shot, in case the room is in the way
    const float WalkOnlySeconds = 25f;
    const float BittenHealth = 0.5f, CuredHealth = 0.6f;
    // how far into a level the fallen turn up
    const float VisitorAt = 0.25f, OwnAt = 0.45f, FriendAt = 0.65f;
    const int FallenSupply = 100;
    static readonly Color VialGlow = new Color(0.3f, 0.95f, 1f);

    readonly InfectionClock clock = new InfectionClock();
    // the first bite of an attempt gives a chance, and a second one if Asha left another dose; the next turns you
    int bites;
    bool shootingHinted;
    float bittenAt;
    float nextBeat;
    StoryItem vial;

    RectTransform panel;
    TMP_Text label;
    Image bar;
    RectTransform arrow;

    ZombieController fallenZombie;
    // whose zombie it is, and which have come already this attempt
    enum Kind { Own, Friend, Visitor }
    Kind fallenKind;
    bool ownMet, friendMet, visitorMet;

    bool InStory => Flow.Encounter == null && Flow.Level != null
        && Flow.Level.objective != LevelObjective.Endless && Flow.Level.objective != LevelObjective.Hunt;

    public bool Bitten => clock.Running;

    // death here is followed by the zombie's side of it
    public bool CanTurn => InStory;
    public TurnedEnding Ending { get; private set; }

    protected override void OnBind()
    {
        Flow.LevelPrepared += _ =>
        {
            Stop();
            bites = 0;
            ownMet = friendMet = visitorMet = false;
            fallenZombie = null;
        };
        Flow.StateChanged += state =>
        {
            if (state != GameControllerScript.GameState.Playing) Stop();
        };
        Spawner.ZombieKilled += OnFallenDown;
        Capture.ZombieCaptured += OnFallenDown;
    }

    // ---------- Bitten ----------

    // health just reached zero; true when it's a bite and the fight goes on
    public bool Bite()
    {
        // bitten again before the antidote is the end of it
        if (!InStory || clock.Running || bites >= StoryChoices.BitesSurvived(Flow.CurrentLevelIndex)) return false;
        bites++;
        shootingHinted = false;
        bittenAt = Time.time;
        nextBeat = 0f;
        clock.Bite();
        Player.SetHealth(BittenHealth);
        // room to breathe and turn around
        Pickups.ActivatePowerUp(PowerUpType.Shockwave);
        PlaceVial();
        ShowPanel(true);
        if (Hud != null)
        {
            Hud.ScreenBlood(4);
            Hud.ShowBanner("YOU'RE BITTEN", "One minute until you turn.\n<color=#66E6FF>Turn around. Find the antidote.</color>", 2.5f);
        }
        if (PostFX.Instance != null) PostFX.Instance.Jolt(1f);
        GameAudio.Play(GameAudio.Impact, 1f, 0.7f);
        Game.Story.SayNow("ASHA", "You're bitten. There's a vial in the room with you. Get to it before the fever does.");
        return true;
    }

    // behind the player, so it has to be looked for
    void PlaceVial()
    {
        Transform eye = MainCamera.transform;
        Vector3 spot = SupplyDrop.FindSpot(eye.position, -eye.forward, 1.6f, 2.8f, out Vector3 facing);
        vial = StoryItem.Spawn("AcidSample", spot, facing, _ => Cure(), VialGlow);
        vial.ShotsCountFrom = Time.time + WalkOnlySeconds;
    }

    void Cure()
    {
        vial = null;
        if (!clock.Running) return;
        Stop();
        Player.SetHealth(CuredHealth);
        GameAudio.Play(GameAudio.PowerUp, 0.9f, 0.8f);
        ShowMessage("CURED\n<size=70%>Still you</size>", 2f, VialGlow);
        Game.Story.SayNow("ASHA", "Your fever's dropping. I only had one dose. Don't let them near you again.");
    }

    void Stop()
    {
        clock.Stop();
        ShowPanel(false);
        if (vial != null) Destroy(vial.gameObject);
        vial = null;
        if (PostFX.Instance != null) PostFX.Instance.SetInfection(0f);
    }

    // during fights only
    public void Tick()
    {
        MeetFallen();
        if (!clock.Running) return;

        if (clock.Tick(Time.deltaTime))
        {
            Player.Turn();
            return;
        }

        if (PostFX.Instance != null) PostFX.Instance.SetInfection(clock.Progress);
        if (Time.time >= nextBeat)
        {
            nextBeat = Time.time + Mathf.Lerp(1.2f, 0.45f, clock.Progress);
            GameAudio.Play(GameAudio.Heartbeat, Mathf.Lerp(0.5f, 1f, clock.Progress), Mathf.Lerp(1f, 0.8f, clock.Progress));
        }
        if (!shootingHinted && Time.time - bittenAt > WalkOnlySeconds)
        {
            shootingHinted = true;
            ShowMessage("Can't reach the antidote? Shoot it.", 2.5f, VialGlow);
        }
        RefreshPanel();
    }

    void ShowPanel(bool shown)
    {
        if (shown && panel == null) BuildPanel();
        if (panel != null) panel.gameObject.SetActive(shown);
    }

    void BuildPanel()
    {
        TMP_Text template = Game.playerHealthText;
        if (template == null || Hud == null) return;
        panel = BuildPanel(Hud.transform, template, out label, out bar, out arrow);
    }

    // just above the ammo at the bottom middle, where both thumbs leave it clear
    public static RectTransform BuildPanel(Transform parent, TMP_Text template, out TMP_Text label, out Image bar, out RectTransform arrow)
    {
        RectTransform panel = UIKit.Card(parent, "Infection", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), UIStyle.Panel, UIStyle.Blood);
        panel.pivot = new Vector2(0.5f, 0f);
        panel.anchoredPosition = new Vector2(0f, GameHUD.GunBoxBottom + GameHUD.GunBoxHeight + 14f);
        panel.sizeDelta = new Vector2(430f, 92f);
        label = UIKit.Text(panel, template, string.Empty, 30f, TextAlignmentOptions.MidlineLeft, new Vector2(0.05f, 0.34f), new Vector2(0.83f, 0.96f));
        label.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(label, 18f);
        bar = UIKit.Bar(panel, new Vector2(0.05f, 0.14f), new Vector2(0.95f, 0.26f), UIStyle.Blood);

        GameObject pointer = new GameObject("Arrow", typeof(RectTransform));
        arrow = (RectTransform)pointer.transform;
        arrow.SetParent(panel, false);
        arrow.anchorMin = arrow.anchorMax = new Vector2(0.9f, 0.63f);
        arrow.sizeDelta = new Vector2(40f, 40f);
        Image image = pointer.AddComponent<Image>();
        image.sprite = GameFX.ArrowSprite;
        image.color = VialGlow;
        image.raycastTarget = false;
        return panel;
    }

    void RefreshPanel()
    {
        if (panel == null) return;
        bar.fillAmount = 1f - clock.Progress;
        string distance = string.Empty;
        if (vial != null)
        {
            Vector3 to = vial.transform.position - MainCamera.transform.position;
            to.y = 0f;
            Vector3 ahead = MainCamera.transform.forward;
            ahead.y = 0f;
            // up is straight ahead, and it turns the way the player has to
            arrow.localRotation = Quaternion.Euler(0f, 0f, -Vector3.SignedAngle(ahead, to, Vector3.up));
            distance = "   <color=#66E6FF>ANTIDOTE  " + to.magnitude.ToString("0.0") + " m</color>";
        }
        label.text = "<color=#FF5040>" + Mathf.CeilToInt(clock.Left) + "s</color>" + distance;
    }

    // ---------- Turned ----------

    // the zombie's side of the death; the results come after it
    public IEnumerator PlayTurned()
    {
        Ending = TurnedEnding.Skipped;
        TMP_Text template = Game.playerHealthText;
        if (template != null && MainCamera != null)
        {
            TurnedView view = TurnedView.Show(template, MainCamera);
            while (!view.Finished) yield return null;
            Ending = view.Ending;
            Destroy(view.gameObject);
        }
        FallenSelf.SaveOwn(new Fallen
        {
            name = PlayerProfile.Name, level = Flow.CurrentLevelIndex + 1, gaveIn = Ending == TurnedEnding.GaveIn
        });
    }

    // ---------- The fallen come back ----------

    void MeetFallen()
    {
        // one at a time, and never on top of a boss or a bite
        if (fallenZombie != null || clock.Running || Flow.Encounter != null || Spawner.BossAlive) return;
        float progress = Flow.Progress;
        if (!visitorMet && progress >= VisitorAt && progress < 1f)
        {
            visitorMet = true;
            // someone from the story, because of what the player did
            if (InStory && StoryChoices.Visitor(Flow.CurrentLevelIndex, out Fallen known, out string line)) Meet(known, Kind.Visitor, "IT'S " + known.name.ToUpper(), line);
        }
        else if (!ownMet && progress >= OwnAt && progress < 1f)
        {
            ownMet = true;
            if (FallenSelf.TryOwn(out Fallen own)) 
            {
                Meet(own, Kind.Own, "IT'S YOU", "The you that turned on level " + own.level + (own.gaveIn ? ". It has fed." : ". It remembers this place."));
            }
        }
        else if (!friendMet && progress >= FriendAt && progress < 1f)
        {
            friendMet = true;
            if (FallenSelf.TryFriend(out Fallen friend)) 
            {
                Meet(friend, Kind.Friend, friend.name.ToUpper(), "Your friend turned on level " + friend.level + ". They found your home.");
            }
        }
    }

    void Meet(Fallen fallen, Kind kind, string title, string line)
    {
        fallenZombie = Spawner.SpawnFallen(fallen);
        if (fallenZombie == null) return;
        fallenKind = kind;
        GameAudio.Play(GameAudio.Impact, 0.9f, 0.6f);
        if (Hud != null) Hud.ShowBanner(title, line, 2.8f);
    }

    void OnFallenDown(ZombieController zombie)
    {
        if (fallenZombie == null || zombie != fallenZombie) return;
        fallenZombie = null;
        if (fallenKind == Kind.Friend) FallenSelf.ClearFriend();
        else if (fallenKind == Kind.Own) FallenSelf.ClearOwn();
        PlayerProfile.AddSupply(FallenSupply);
        Weapons.AddAmmo(Game.lowAmmoThreshold * 2);
        if (fallenKind == Kind.Visitor && StoryChoices.Farewell(zombie.DisplayName, out string speaker, out string line)) Game.Story.TrySay(speaker, line);
        ShowMessage((fallenKind == Kind.Own ? "YOU CAN REST NOW" : fallenKind == Kind.Friend ? "YOUR FRIEND CAN REST" : zombie.DisplayName.ToUpper() + " CAN REST NOW") + "\n<size=70%>+" + FallenSupply + " SP and their ammo</size>", 2.5f, UIStyle.Gold);
    }
}

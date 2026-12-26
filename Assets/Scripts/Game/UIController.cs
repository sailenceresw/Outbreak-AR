using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using TMPro;
using GameState = GameControllerScript.GameState;

// Everything the player sees and hears around the fight: the HUD, the runtime buttons, the home,
// pause and menu screens, callouts, the floor grid, and the tension (heartbeat, danger grade, music).
public class UIController : GameSystem
{
    public new GameHUD Hud { get; private set; }
    public GameObject TrapButton => trapButton;
    public GameObject GrenadeButton => grenadeButton;

    HomeScreen homeScreen;
    // the gun that isn't in the hands, tapped to switch to it
    GameObject swapButton;
    TMP_Text swapButtonLabel;
    // a second FIRE for the left hand
    GameObject leftFireButton;
    GameObject grenadeButton;
    TMP_Text grenadeCount;
    CanvasGroup grenadeFade;
    GameObject reloadButton;
    CanvasGroup reloadFade;
    Image reloadRing;
    GameObject aimButton;
    Image aimBackground;
    GameObject trapButton;
    TMP_Text trapCount;
    CanvasGroup trapFade;
    // sets down the chosen gadget; its small arrow picks the next one
    GameObject gadgetButton;
    TMP_Text gadgetCount;
    TMP_Text gadgetLabel;
    Image gadgetIcon;
    CanvasGroup gadgetFade;
    ItemId shownGadget = (ItemId)(-1);
    int shownGadgetCount = -1;
    GameObject missionsButton;
    TMP_Text missionsButtonLabel;
    // pause during fights, home after a run
    GameObject pauseButton;
    GameObject homeButton;

    // detected floor planes are drawn while scanning and hidden during fights
    ARPlaneManager planeManager;
    bool planesVisible = true;
    readonly List<Renderer> planeRenderers = new List<Renderer>();

    // feedback
    float infoMessageUntil;
    float nextHeartbeatTime;
    float baseMusicVolume = 0.7f;
    static readonly List<ZombieController> noZombies = new List<ZombieController>();
    readonly List<ZombieController> awakeZombies = new List<ZombieController>();
    int shownScore = -1;
    int shownCombo = -1;
    // what the ammo panel and buttons last showed; their text is only rebuilt when it changes
    WeaponDefinition shownAmmoWeapon;
    int shownRounds = -1;
    int shownLoaded = -1;
    WeaponDefinition shownOtherWeapon;
    int shownOtherRounds = -1;
    bool shownRapidFire;
    Color shownRoundsColor;
    int shownGrenades = -1;
    int shownTraps = -1;

    protected override void OnBind()
    {
        if (Game.musicSource != null)
        {
            baseMusicVolume = Game.musicSource.volume;
        }
        planeManager = FindObjectOfType<ARPlaneManager>();

        Progression.XPChanged += () =>
        {
            if (Hud != null) Hud.SetXP(PlayerProfile.Level, PlayerProfile.LevelProgress);
        };
        Flow.StateChanged += OnStateChanged;
    }

    // the fight's buttons go away when a run ends
    void OnStateChanged(GameState state)
    {
        if (state != GameState.Won && state != GameState.Lost && state != GameState.Turned) return;
        SetActiveSafe(Game.shootButton, false);
        SetActiveSafe(leftFireButton, false);
        SetActiveSafe(swapButton, false);
        SetActiveSafe(grenadeButton, false);
        SetActiveSafe(trapButton, false);
        SetActiveSafe(gadgetButton, false);
        SetActiveSafe(reloadButton, false);
        SetActiveSafe(aimButton, false);
        if (state == GameState.Lost || state == GameState.Turned) SetActiveSafe(Game.gun, false);
    }

    // ---------- Setup ----------

    // the runtime buttons, the scene's prompts and the HUD; called once when the scene starts
    public void CreateHud(bool skipGreeting)
    {
        Canvas scene = SceneCanvas;
        if (scene != null) ScreenLayout.Apply(scene.rootCanvas.GetComponent<CanvasScaler>());
        // before anything is copied from it, so every label in the game gets the same font
        UIStyle.ApplyFont(Game.playerHealthText);
        PlaceShootButton();
        CreateSwapButton();
        CreateLeftFireButton();
        CreateGrenadeButton();
        CreateTrapButton();
        CreateGadgetButton();
        CreateReloadButton();
        CreateAimButton();
        CreateMissionsButton();
        SetActiveSafe(Game.shootButton, false);
        // the home screen replaces the template's greeting panel
        SetActiveSafe(Game.greetingPrompt, false);
        SetActiveSafe(Game.scanPrompt, skipGreeting);
        Weapons.AddTriggerHold(Game.shootButton);
        Weapons.AddTriggerHold(leftFireButton);
        SetActiveSafe(Game.youLostPrompt, false);
        SetActiveSafe(Game.youWonPrompt, false);
        SetActiveSafe(Game.gun, false);

        if (Game.infoText == null) CreateInfoText();
        TMP_Text playerHealthText = Game.playerHealthText;
        if (playerHealthText != null && playerHealthText.canvas != null)
        {
            Hud = GameHUD.Create(playerHealthText.canvas.rootCanvas, playerHealthText);
            Hud.SetCrosshairVisible(false);

            // the HUD's health and ammo panels replace the scene's plain labels; the labels stay
            // in place because the HUD and level select clone them for their font
            playerHealthText.text = string.Empty;
            if (Game.ammoCountText != null) Game.ammoCountText.text = string.Empty;
        }
    }

    // styling and the screens on top of the HUD; called once after the AR look is attached
    public void FinishSetup(bool skipGreeting)
    {
        UnifyFonts();
        StyleSceneButtons();
        CreatePauseButton();
        CreateHomeButton();
        AddButtonIcons();

        // achievement banners over every screen; anything already earned pays out now
        Canvas canvas = SceneCanvas;
        if (canvas != null) AchievementToast.Attach(canvas.rootCanvas, Game.playerHealthText);
        Achievements.Listen();
        if (!skipGreeting) ShowHomeScreen();
    }

    // a constant low drone and wind under the music; horror lives in the quiet moments
    public void StartAmbience()
    {
        AudioSource ambience = gameObject.AddComponent<AudioSource>();
        ambience.clip = GameAudio.Ambience;
        ambience.loop = true;
        ambience.spatialBlend = 0f;
        ambience.volume = 0.35f;
        ambience.Play();
    }

    public void ShowCombatButtons(bool heavyUnlocked)
    {
        SetActiveSafe(swapButton, heavyUnlocked);
        if (Hud != null) Hud.SetTwoGuns(heavyUnlocked);
        SetActiveSafe(grenadeButton, true);
        SetActiveSafe(trapButton, true);
        SetActiveSafe(gadgetButton, true);
        SetActiveSafe(reloadButton, true);
        SetActiveSafe(aimButton, true);
    }

    // ---------- Per frame ----------

    // which screen's buttons are showing, and the back button during fights
    public void Tick()
    {
        GameState state = Flow.State;
        bool missionBoardOpen = Progression.MissionBoardOpen;

        SetActiveSafe(leftFireButton, Game.shootButton != null && Game.shootButton.activeSelf);

        // the HUD belongs to fights; the home and scan screens stay clean, and a zombie has no use for it
        if (Hud != null) Hud.SetVisible(state != GameState.Intro && state != GameState.Scanning && state != GameState.Turned && state != GameState.Night);

        // the home screen has its own missions button; this one is for the end-of-run screens
        bool runOver = state == GameState.Lost || state == GameState.Won;
        SetActiveSafe(missionsButton, runOver && !missionBoardOpen);

        // pause during fights, home once the run is over
        bool inFight = state == GameState.Playing || state == GameState.LevelIntro;
        SetActiveSafe(pauseButton, inFight && !PauseMenu.IsOpen);
        SetActiveSafe(homeButton, (state == GameState.Lost || state == GameState.Won || state == GameState.Scanning) && !missionBoardOpen);
        if (inFight && !PauseMenu.IsOpen && !missionBoardOpen && PauseMenu.ClosedFrame != Time.frameCount
            && PauseMenu.BackPressed()) OpenPauseMenu();
    }

    public void LateTick()
    {
        // new planes keep being detected mid-fight, so re-hide every frame while hidden
        if (!planesVisible) ApplyPlaneVisibility();
    }

    // heartbeat, red vignette and music that react to danger
    public void UpdateTension()
    {
        GameState state = Flow.State;
        bool playing = state == GameState.Playing;
        float health = Player.Current;
        float maxHealth = Player.Max;
        float lowHealth = playing ? 1f - health / (maxHealth * 0.35f) : 0f;
        if (PostFX.Instance != null) PostFX.Instance.SetDanger(Mathf.Clamp01(1f - health / (maxHealth * 0.5f)) * (playing ? 1f : 0f));
        if (Hud != null)
        {
            Hud.SetLowHealth(lowHealth);
            if (playing)
            {
                // hidden hunt zombies stay off the threat arrows; the radar is the only clue
                awakeZombies.Clear();
                foreach (ZombieController zombie in Spawner.Alive) if (zombie != null && !zombie.IsDormant) awakeZombies.Add(zombie);
                Hud.UpdateThreats(awakeZombies, MainCamera);
                Hud.UpdateMap(awakeZombies, MainCamera);
            }
            else
            {
                Hud.UpdateThreats(noZombies, MainCamera);
                Hud.UpdateMap(noZombies, MainCamera);
            }
        }

        if (lowHealth > 0f && Time.time >= nextHeartbeatTime)
        {
            GameAudio.Play(GameAudio.Heartbeat, 0.9f);
            nextHeartbeatTime = Time.time + Mathf.Lerp(1.1f, 0.5f, lowHealth);
        }

        AudioSource musicSource = Game.musicSource;
        if (musicSource != null)
        {
            bool bossAlive = Spawner.BossAlive;
            bool hordeActive = Spawner.HordeActive;
            float targetPitch = state == GameState.Lost || state == GameState.Turned ? 0.6f
                : bossAlive ? 1.12f
                : Game.Thrill.Rushing ? 1.14f
                : hordeActive || Game.Thrill.Peaking ? 1.06f
                : Pickups.CryoActive ? 0.85f
                : 1f;
            float targetVolume = state == GameState.Night ? 0f
                : state == GameState.Lost || state == GameState.Turned ? baseMusicVolume * 0.5f
                : bossAlive || hordeActive ? Mathf.Min(baseMusicVolume * 1.3f, 1f)
                : baseMusicVolume;
            // people are talking
            if (StoryPlayer.Playing) targetVolume *= 0.3f;
            musicSource.pitch = Mathf.MoveTowards(musicSource.pitch, targetPitch, Time.deltaTime * 0.3f);
            musicSource.volume = Mathf.MoveTowards(musicSource.volume, targetVolume, Time.deltaTime * 0.5f);
        }
    }

    public void RefreshHud()
    {
        WeaponDefinition weapon = Weapons.ActiveWeapon;
        bool rapidFire = Pickups.RapidFireActive;
        bool heavyShot = Weapons.HoldingHeavy;
        int rounds = Weapons.ActiveRounds;
        int loaded = Weapons.LoadedRounds;
        // "low" scales with how much the gun usually carries
        int lowThreshold = heavyShot ? Mathf.Max(2, Weapons.Heavy.startAmmo / 4) : Game.lowAmmoThreshold;
        Color roundsColor = rapidFire ? new Color(1f, 0.85f, 0.1f)
            : rounds <= 0 ? new Color(1f, 0.25f, 0.2f)
            : rounds <= lowThreshold ? new Color(1f, 0.6f, 0.1f)
            : Color.white;

        float health = Player.Current;
        float maxHealth = Player.Max;
        if (Hud != null)
        {
            Hud.SetHealth(health, maxHealth);
            if (weapon != shownAmmoWeapon || rounds != shownRounds || loaded != shownLoaded || rapidFire != shownRapidFire
                || roundsColor != shownRoundsColor)
            {
                shownAmmoWeapon = weapon;
                shownRounds = rounds;
                shownLoaded = loaded;
                shownRapidFire = rapidFire;
                shownRoundsColor = roundsColor;
                // loaded rounds large, what's left to reload with small after them
                string countLabel = rapidFire ? "RAPID" : loaded + "<size=55%><color=#BBBBBB> / " + Mathf.Max(rounds - loaded, 0) + "</color></size>";
                Hud.SetAmmo(weapon.name.ToUpper(), countLabel, roundsColor);
            }
        }
        else
        {
            // no HUD: fall back to the scene's plain labels
            if (Game.ammoCountText != null)
            {
                Game.ammoCountText.text = weapon.ammoName + ": " + (rapidFire ? "RAPID" : rounds.ToString());
                Game.ammoCountText.color = roundsColor;
            }
            if (Game.playerHealthText != null)
            {
                Game.playerHealthText.text = "Health: " + Mathf.CeilToInt(health);
                Game.playerHealthText.color = Color.Lerp(Color.red, Color.white, health / (maxHealth * 0.5f));
            }
        }

        if (missionsButtonLabel != null && missionsButton != null && missionsButton.activeSelf)
        {
            int ready = MissionSystem.UnclaimedCount;
            missionsButtonLabel.text = ready > 0 ? "MISSIONS  (" + ready + ")" : "MISSIONS";
        }

        if (swapButtonLabel != null && swapButton.activeSelf)
        {
            WeaponDefinition other = heavyShot ? Weapons.Sidearm : Weapons.Heavy;
            int otherRounds = heavyShot ? Weapons.AmmoCount : Weapons.ShellCount;
            if (other != shownOtherWeapon || otherRounds != shownOtherRounds)
            {
                shownOtherWeapon = other;
                shownOtherRounds = otherRounds;
                swapButtonLabel.text = ShortGunName(other) + "\n<size=150%>" + otherRounds + "</size>";
            }
        }
        if (reloadRing != null && reloadButton.activeSelf)
        {
            float progress = Weapons.ReloadProgress;
            if (reloadRing.fillAmount != progress) reloadRing.fillAmount = progress;
            float alpha = Weapons.CanReload || Weapons.Reloading ? 1f : 0.5f;
            if (reloadFade.alpha != alpha) reloadFade.alpha = alpha;
        }
        if (aimBackground != null && aimButton.activeSelf)
        {
            Color color = Weapons.Aiming ? AimOn : AimIdle;
            if (aimBackground.color != color) aimBackground.color = color;
        }

        if (grenadeCount != null)
        {
            int grenades = Weapons.GrenadeCount;
            if (grenades != shownGrenades)
            {
                shownGrenades = grenades;
                grenadeCount.text = grenades.ToString();
                grenadeFade.alpha = grenades > 0 ? 1f : 0.5f;
            }
        }
        if (gadgetCount != null && gadgetButton.activeSelf)
        {
            ItemId gadget = Game.Gadgets.Selected;
            int held = Inventory.Count(gadget);
            if (gadget != shownGadget || held != shownGadgetCount)
            {
                shownGadget = gadget;
                shownGadgetCount = held;
                gadgetCount.text = held.ToString();
                gadgetFade.alpha = held > 0 ? 1f : 0.5f;
                if (gadgetLabel != null) gadgetLabel.text = GadgetSystem.ShortName(gadget);
                if (gadgetIcon != null) gadgetIcon.sprite = UIStyle.Icon(gadget.ToString());
            }
        }
        if (trapCount != null && trapButton.activeSelf)
        {
            int traps = Inventory.Count(ItemId.Trap);
            if (traps != shownTraps)
            {
                shownTraps = traps;
                trapCount.text = traps.ToString();
                trapFade.alpha = traps > 0 ? 1f : 0.5f;
            }
        }

        if (Game.infoText != null && Time.time >= infoMessageUntil)
        {
            Game.infoText.text = string.Empty;
        }

        int score = Flow.Score;
        int combo = Flow.Combo;
        if (Hud != null && (score != shownScore || combo != shownCombo))
        {
            shownScore = score;
            shownCombo = combo;
            Hud.SetScore(score, combo);
        }
    }

    // ---------- Callouts ----------

    public new void ShowMessage(string message, float duration = 1.5f)
    {
        ShowMessage(message, duration, Color.white);
    }

    public new void ShowMessage(string message, float duration, Color color)
    {
        if (Hud != null)
        {
            Hud.Callout(message, color, duration);
            return;
        }
        TMP_Text infoText = Game.infoText;
        if (infoText == null) return;
        infoText.text = message;
        infoMessageUntil = Time.time + duration;
    }

    void CreateInfoText()
    {
        TMP_Text playerHealthText = Game.playerHealthText;
        if (playerHealthText == null) return;

        // clone the health label so the new line matches the existing HUD style
        TMP_Text infoText = Instantiate(playerHealthText, playerHealthText.transform.parent);
        infoText.name = "InfoText";
        RectTransform rect = infoText.rectTransform;
        rect.anchoredPosition -= new Vector2(0f, rect.rect.height + 10f);
        infoText.text = string.Empty;
        Game.infoText = infoText;
    }

    // ---------- Floor grid ----------

    public void SetPlanesVisible(bool visible)
    {
        planesVisible = visible;
        ApplyPlaneVisibility();
    }

    void ApplyPlaneVisibility()
    {
        if (planeManager == null) return;
        foreach (ARPlane plane in planeManager.trackables)
        {
            plane.GetComponentsInChildren(true, planeRenderers);
            foreach (Renderer r in planeRenderers) r.enabled = planesVisible;
        }
    }

    // ---------- Home screen and menus ----------

    Canvas SceneCanvas => Game.playerHealthText != null ? Game.playerHealthText.canvas : null;

    void ShowHomeScreen()
    {
        Canvas canvas = SceneCanvas;
        if (canvas == null) return;

        Flow.SetState(GameState.Intro);
        SetActiveSafe(Game.scanPrompt, false);
        // the floor grid belongs to the scan step, not the menu
        SetPlanesVisible(false);
        if (homeScreen == null)
        {
            homeScreen = HomeScreen.Show(canvas.rootCanvas, Game.playerHealthText,
                () => Flow.ChooseLevel(GameProgress.UnlockedLevel), OpenMap, ShowLevelPicker,
                Progression.OpenMissionBoard, OpenShop, OpenDex,
                () => Scenes.StartEncounter(GameModes.Endless()), () => Scenes.StartEncounter(GameModes.Hunt()), OpenStore, Game.Night.Choose, OpenEvent);
        }
        homeScreen.SetVisible(true);
        if (DailyScreen.Due && dailyShown != System.DateTime.Today)
        {
            // once: whoever closes it without taking the gift isn't asked twice
            dailyShown = System.DateTime.Today;
            DailyScreen.Show(canvas.rootCanvas, Game.playerHealthText, Progression.AwardXP, RefreshHomeScreen);
        }
    }

    static System.DateTime dailyShown;

    public void HideHomeScreen()
    {
        if (homeScreen != null) homeScreen.SetVisible(false);
    }

    public void RefreshHomeScreen()
    {
        if (homeScreen != null) homeScreen.Refresh();
    }

    void ShowLevelPicker()
    {
        Canvas canvas = SceneCanvas;
        if (canvas == null) return;
        LevelSelectMenu.Show(canvas.rootCanvas, Game.playerHealthText, Flow.ChooseLevel);
    }

    void OpenMap()
    {
        Canvas canvas = SceneCanvas;
        if (canvas == null) return;
        MapScreen.Show(canvas.rootCanvas, Game.playerHealthText, Scenes.StartEncounter, RefreshHomeScreen);
    }

    void OpenEvent()
    {
        Canvas canvas = SceneCanvas;
        if (canvas == null) return;
        EventScreen.Show(canvas.rootCanvas, Game.playerHealthText, stage => Scenes.StartEncounter(GameModes.Event(stage)));
    }

    void OpenDex()
    {
        Canvas canvas = SceneCanvas;
        if (canvas == null) return;
        DexMenu.Show(canvas.rootCanvas, Game.playerHealthText, null);
    }

    void OpenShop() => OpenShop(false);
    void OpenStore() => OpenShop(true);

    void OpenShop(bool store)
    {
        Canvas canvas = SceneCanvas;
        if (canvas == null) return;
        ShopMenu.Show(canvas.rootCanvas, Game.playerHealthText, () =>
        {
            Weapons.LoadEquipped();
            RefreshHomeScreen();
        }, store);
    }

    public void OpenPauseMenu()
    {
        Canvas canvas = SceneCanvas;
        if (canvas == null || PauseMenu.IsOpen) return;

        GameAudio.Play(GameAudio.DryFire, 0.6f, 0.9f);
        PauseMenu.Show(canvas.rootCanvas, Game.playerHealthText, "Level " + (Flow.CurrentLevelIndex + 1) + ": " + Flow.Level.title,
            null, Flow.RetryLevel, Progression.OpenMissionBoard, Scenes.GoHome);
    }

    // the scene's fonts didn't survive the Unity 6 upgrade (garbled glyphs); use the HUD's font everywhere
    void UnifyFonts()
    {
        TMP_Text playerHealthText = Game.playerHealthText;
        if (playerHealthText == null || playerHealthText.font == null) return;
        TMP_FontAsset font = playerHealthText.font;
        foreach (TMP_Text text in playerHealthText.canvas.rootCanvas.GetComponentsInChildren<TMP_Text>(true))
        {
            // titles keep their own
            if (!UIStyle.IsGameFont(text.font)) text.font = font;
        }
    }

    // ---------- Buttons ----------

    // in the top right corner during fights
    void CreatePauseButton()
    {
        RectTransform parent = CanvasRoot();
        if (parent == null) return;
        Button button = UIStyle.NewButton(parent, Game.playerHealthText, "II", UIStyle.Steel, 30f, OpenPauseMenu);
        RectTransform rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
        rect.sizeDelta = new Vector2(76f, 76f);
        rect.anchoredPosition = new Vector2(-ScreenLayout.SideMargin, -18f);
        pauseButton = button.gameObject;
        pauseButton.SetActive(false);
    }

    // above the missions button on the death and victory screens
    void CreateHomeButton()
    {
        RectTransform parent = CanvasRoot();
        if (parent == null) return;
        Button button = UIStyle.NewButton(parent, Game.playerHealthText, "HOME", UIStyle.Steel, 30f, () =>
        {
            // only a win may bring an ad: not the scan screen, and not a defeat
            if (Flow.State == GameState.Won) Earning.Between(Scenes.GoHome);
            else Scenes.GoHome();
        });
        RectTransform rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
        // HOME, the share button and MISSIONS fit side by side even on a 4:3 tablet
        rect.sizeDelta = new Vector2(260f, 90f);
        rect.anchoredPosition = new Vector2(-360f, 40f);
        homeButton = button.gameObject;
        homeButton.SetActive(false);
    }

    RectTransform CanvasRoot()
    {
        Canvas canvas = SceneCanvas;
        return canvas != null ? (RectTransform)canvas.rootCanvas.transform : null;
    }

    // the scene's scan text is black, which disappears over a dark room, and only mentions the floor
    void StyleScanText()
    {
        if (Game.scanPrompt == null) return;
        foreach (TMP_Text text in Game.scanPrompt.GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.GetComponentInParent<Button>(true) != null) continue;
            text.color = Color.white;
            text.fontStyle |= FontStyles.Bold;
            text.text = Flow.FirstTime ? "Look slowly left and right, and show it your floor."
                : "Turn all the way round, slowly: floor, then walls.\nGreen on the ring means that side is mapped.";
        }
        ScanGuide.Attach(Game.scanPrompt, Game.playerHealthText);
    }

    // replace the template's flat ellipse buttons and black bands with the game's style
    void StyleSceneButtons()
    {
        StyleFightButtons();
        StyleButtonObject(missionsButton, UIStyle.Steel);
        StyleScanText();

        foreach (GameObject prompt in new[] { Game.greetingPrompt, Game.scanPrompt, Game.youLostPrompt, Game.youWonPrompt })
        {
            if (prompt == null) continue;
            // START, RESTART: the one thing to do on these screens
            foreach (Button button in prompt.GetComponentsInChildren<Button>(true)) UIStyle.Primary(button, UIStyle.Blood);
            foreach (Image image in prompt.GetComponentsInChildren<Image>(true))
            {
                // dark backing panels, not the buttons we just styled
                if (image.GetComponentInParent<Button>() != null) continue;
                if (image.color.a > 0.5f && image.color.maxColorComponent < 0.2f)
                {
                    image.color = new Color(0.04f, 0.05f, 0.04f, 0.85f);
                }
            }
        }
    }

    static readonly Color AimIdle = new Color(0.25f, 0.19f, 0.04f, 0.55f);
    static readonly Color AimOn = new Color(0.8f, 0.58f, 0.1f, 0.85f);

    // round and see-through, so the fight shows between the thumbs
    void StyleFightButtons()
    {
        Color cyan = UIStyle.XP;
        StyleRound(Game.shootButton, UIStyle.Blood, "Ammo", "FIRE");
        StyleRound(leftFireButton, UIStyle.Blood, "Ammo", "FIRE");
        StyleRound(aimButton, UIStyle.Gold, "Fire", "AIM");
        StyleRound(reloadButton, Color.white, "Swap", "RELOAD");
        StyleRound(grenadeButton, UIStyle.Toxic, "Grenade", "GRENADE");
        StyleRound(trapButton, cyan, "Trap", "TRAP");
        StyleRound(gadgetButton, UIStyle.Gold, Game.Gadgets.Selected.ToString(), GadgetSystem.ShortName(Game.Gadgets.Selected));
        if (Game.shootButton != null)
        {
            TMP_Text label = Game.shootButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.fontSize = 28f;
        }
        if (aimButton != null)
        {
            aimBackground = aimButton.GetComponent<Image>();
            if (aimBackground != null) aimBackground.color = AimIdle;
        }
        if (grenadeButton != null)
        {
            grenadeCount = UIStyle.AddCount(grenadeButton.GetComponent<Button>(), UIStyle.Toxic);
            grenadeFade = grenadeButton.AddComponent<CanvasGroup>();
        }
        if (trapButton != null)
        {
            trapCount = UIStyle.AddCount(trapButton.GetComponent<Button>(), cyan);
            trapFade = trapButton.AddComponent<CanvasGroup>();
        }
        if (gadgetButton != null)
        {
            gadgetCount = UIStyle.AddCount(gadgetButton.GetComponent<Button>(), UIStyle.Gold);
            gadgetFade = gadgetButton.AddComponent<CanvasGroup>();
            gadgetLabel = gadgetButton.GetComponentInChildren<TMP_Text>(true);
            Transform icon = gadgetButton.transform.Find("Icon");
            gadgetIcon = icon != null ? icon.GetComponent<Image>() : null;
            AddGadgetCycle(gadgetButton.transform);
        }
        if (reloadButton != null)
        {
            // fills around the button while the gun reloads
            reloadRing = UIStyle.AddRoundPart(reloadButton.GetComponent<Button>(), "Progress", UIStyle.CircleOutline,
                new Vector2(-0.05f, -0.05f), new Vector2(1.05f, 1.05f));
            reloadRing.type = Image.Type.Filled;
            reloadRing.fillMethod = Image.FillMethod.Radial360;
            reloadRing.fillOrigin = (int)Image.Origin360.Top;
            reloadRing.color = UIStyle.Gold;
            reloadRing.fillAmount = 0f;
            reloadFade = reloadButton.AddComponent<CanvasGroup>();
        }
        if (swapButton != null)
        {
            UIStyle.StyleButton(swapButton.GetComponent<Button>(), UIStyle.Steel);
            swapButton.GetComponent<Image>().color = new Color(UIStyle.Ink.r, UIStyle.Ink.g, UIStyle.Ink.b, 0.6f);
        }
        if (swapButtonLabel != null)
        {
            swapButtonLabel.enableAutoSizing = false;
            swapButtonLabel.font = Game.playerHealthText != null ? Game.playerHealthText.font : swapButtonLabel.font;
            swapButtonLabel.fontSize = 19f;
            swapButtonLabel.characterSpacing = 0f;
            swapButtonLabel.alignment = TextAlignmentOptions.Center;
            swapButtonLabel.textWrappingMode = TextWrappingModes.NoWrap;
            swapButtonLabel.overflowMode = TextOverflowModes.Truncate;
        }
    }

    // "Pump Shotgun" is too long for the small box: its last word is enough beside the full name in the gun box
    static string ShortGunName(WeaponDefinition weapon) => weapon.name.Substring(weapon.name.LastIndexOf(' ') + 1);

    static void StyleRound(GameObject target, Color accent, string icon, string label)
    {
        if (target != null) UIStyle.StyleRound(target.GetComponent<Button>(), accent, icon, label);
    }

    // icons on the gun box and the end-of-run buttons
    void AddButtonIcons()
    {
        AddIconTo(swapButton, "Swap");
        AddIconTo(missionsButton, "Missions");
        AddIconTo(homeButton, "Home");
        if (pauseButton != null)
        {
            // the pause button is the icon alone
            TMP_Text label = pauseButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = string.Empty;
            AddIconTo(pauseButton, "Pause");
        }
    }

    static void AddIconTo(GameObject target, string icon)
    {
        if (target == null) return;
        UIStyle.AddIcon(target.GetComponent<Button>(), icon);
    }

    static void StyleButtonObject(GameObject target, Color accent)
    {
        if (target == null) return;
        UIStyle.StyleButton(target.GetComponent<Button>(), accent);
    }

    // bottom-centre on menu screens; shows how many missions are ready to claim
    void CreateMissionsButton()
    {
        missionsButton = CloneShootButton("MissionsButton", Progression.OpenMissionBoard, new Vector2(0.5f, 0f),
            new Vector2(360f, 40f), new Vector2(260f, 90f), "MISSIONS", out missionsButtonLabel);
        if (missionsButton != null)
        {
            Image background = missionsButton.GetComponent<Image>();
            if (background != null) background.color = new Color(1f, 0.75f, 0.15f, background.color.a);
        }
    }

    // under the right thumb; where every round button sits is in ControlLayout, and the player can move them
    void PlaceShootButton()
    {
        if (Game.shootButton == null) return;
        ControlLayout.Place(ControlLayout.Fire, (RectTransform)Game.shootButton.transform);
    }

    GameObject NewRoundButton(string name, UnityEngine.Events.UnityAction onClick, string layoutKey)
    {
        GameObject button = CloneShootButton(name, onClick, Vector2.zero, Vector2.zero, Vector2.zero, string.Empty, out _);
        if (button != null) ControlLayout.Place(layoutKey, (RectTransform)button.transform);
        return button;
    }

    // for shooting with the left hand while the right one aims or throws
    void CreateLeftFireButton()
    {
        leftFireButton = NewRoundButton("LeftFireButton", Weapons.Shoot, ControlLayout.LeftFire);
    }

    // beside the gun in the hands, over the health bar
    void CreateSwapButton()
    {
        swapButton = CloneShootButton("SwapWeaponButton", Weapons.SwitchWeapon, new Vector2(0.5f, 0f),
            new Vector2(140f, GameHUD.GunBoxBottom), new Vector2(200f, GameHUD.GunBoxHeight), string.Empty, out swapButtonLabel);
    }

    void CreateGrenadeButton()
    {
        grenadeButton = NewRoundButton("GrenadeButton", Weapons.ThrowGrenade, ControlLayout.Grenade);
    }

    // throws a containment trap at the zombie under the crosshair
    void CreateTrapButton()
    {
        trapButton = NewRoundButton("TrapButton", Capture.ThrowTrap, ControlLayout.Trap);
    }

    // the turret, mine, decoy or wire the player has chosen
    void CreateGadgetButton()
    {
        gadgetButton = NewRoundButton("GadgetButton", Game.Gadgets.Deploy, ControlLayout.Gadget);
    }

    // a small arrow on the gadget button's top-left edge (the count sits top-right) that moves on to the next gadget
    void AddGadgetCycle(Transform button)
    {
        GameObject cycle = new GameObject("NextGadget", typeof(RectTransform));
        RectTransform rect = cycle.GetComponent<RectTransform>();
        rect.SetParent(button, false);
        rect.anchorMin = new Vector2(-0.12f, 0.72f);
        rect.anchorMax = new Vector2(0.28f, 1.12f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image background = cycle.AddComponent<Image>();
        background.sprite = UIStyle.Circle;
        background.color = new Color(0.2f, 0.15f, 0.03f, 0.9f);
        Button press = cycle.AddComponent<Button>();
        press.targetGraphic = background;
        press.onClick.AddListener(() => { Game.Gadgets.Cycle(); shownGadget = (ItemId)(-1); });

        GameObject arrow = new GameObject("Arrow", typeof(RectTransform));
        RectTransform arrowRect = arrow.GetComponent<RectTransform>();
        arrowRect.SetParent(rect, false);
        arrowRect.anchorMin = new Vector2(0.2f, 0.2f);
        arrowRect.anchorMax = new Vector2(0.8f, 0.8f);
        arrowRect.offsetMin = arrowRect.offsetMax = Vector2.zero;
        Image arrowImage = arrow.AddComponent<Image>();
        arrowImage.sprite = UIStyle.Icon("Swap");
        arrowImage.preserveAspect = true;
        arrowImage.raycastTarget = false;
        arrowImage.color = UIStyle.Gold;
    }

    void CreateReloadButton()
    {
        reloadButton = NewRoundButton("ReloadButton", Weapons.Reload, ControlLayout.Reload);
    }

    void CreateAimButton()
    {
        aimButton = NewRoundButton("AimButton", Weapons.ToggleAim, ControlLayout.Aim);
    }

    // extra buttons are cloned from the shoot button so they match the scene's style
    GameObject CloneShootButton(string name, UnityEngine.Events.UnityAction onClick, Vector2 corner,
        Vector2 position, Vector2 size, string text, out TMP_Text label)
    {
        label = null;
        GameObject shootButton = Game.shootButton;
        if (shootButton == null) return null;

        GameObject clone = Instantiate(shootButton, shootButton.transform.parent);
        clone.name = name;

        Button button = clone.GetComponent<Button>();
        if (button != null)
        {
            // drop the cloned ShootBullet binding
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(onClick);
        }

        RectTransform rect = clone.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = corner;
        rect.pivot = corner;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        label = clone.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = text;

        clone.SetActive(false);
        return clone;
    }
}

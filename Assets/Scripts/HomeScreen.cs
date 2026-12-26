using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Title screen over the burning street: the horde and the title on the left, the next level and PLAY under the
// right thumb with the other modes above it, and a dock of menus along the bottom left.
public class HomeScreen : MonoBehaviour
{
    TMP_Text template;
    TMP_Text nameText;
    TMP_Text rankText;
    TMP_Text pointsText;
    TMP_Text chapterText;
    TMP_Text nextText;
    TMP_Text storyText;
    TMP_Text endlessNote;
    TMP_Text dexNote;
    TMP_Text missionsBadge;
    RectTransform avatarFrame;
    Action onStore, onNight, onEvent;
    GameObject eventBanner;
    TMP_Text eventName, eventNote;
    Image eventIcon;
    TMP_Text supplyText;
    GameObject proButton, crateBadge;
    Image xpFill;
    RectTransform root;
    RectTransform page;
    GameObject settingsPanel;

    const float IdleAfterSeconds = 2f;
    float lastTouchTime;

    void OnEnable()
    {
        lastTouchTime = Time.unscaledTime;
    }

    void Update()
    {
        if (Input.touchCount > 0 || Input.GetMouseButton(0)) lastTouchTime = Time.unscaledTime;
        GameSettings.SetMenuIdle(Time.unscaledTime - lastTouchTime > IdleAfterSeconds);
        // the phone's back button closes the settings like BACK does
        if (settingsPanel != null && PauseMenu.BackPressed()) Destroy(settingsPanel);
    }

    void OnDisable()
    {
        GameSettings.SetMenuIdle(false);
    }

    public static HomeScreen Show(Canvas canvas, TMP_Text template, Action onPlay, Action onMap,
        Action onLevels, Action onMissions, Action onShop, Action onDex, Action onEndless, Action onHunt, Action onStore = null, Action onNight = null, Action onEvent = null)
    {
        GameObject panel = new GameObject("HomeScreen", typeof(RectTransform));
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.SetParent(canvas.transform, false);
        Stretch(rect, Vector2.zero, Vector2.one);
        rect.SetAsLastSibling();

        HomeScreen home = panel.AddComponent<HomeScreen>();
        home.template = template;
        home.root = rect;
        home.onStore = onStore;
        home.onNight = onNight;
        home.onEvent = onEvent;
        home.Build(onPlay, onMap, onLevels, onMissions, onShop, onDex, onEndless, onHunt);
        home.Refresh();
        return home;
    }

    // where the picture ends and the menu begins, as a fraction of the width
    const float Split = 0.6f;
    const float Edge = ScreenLayout.SideMargin, Bottom = 30f;

    void Build(Action onPlay, Action onMap, Action onLevels, Action onMissions, Action onShop, Action onDex, Action onEndless, Action onHunt)
    {
        BuildPicture();

        // everything above the picture rises into place together
        page = UIKit.Rect(root, "Page", Vector2.zero, Vector2.one);
        TMP_Text title = UIKit.Heading(page, template, "OUTBREAK", 128f, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(Split, 1f));
        title.rectTransform.offsetMin = new Vector2(Edge, -190f);
        title.rectTransform.offsetMax = new Vector2(0f, -10f);
        UIKit.AutoSize(title, 60f);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.color = new Color(0.93f, 0.17f, 0.11f);
        title.characterSpacing = 1f;
        StyleLogo(title);
        TMP_Text subtitle = UIKit.Text(page, template, "The dead are in your room.", 30f, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(Split, 1f));
        subtitle.rectTransform.offsetMin = new Vector2(Edge + 4f, -232f);
        subtitle.rectTransform.offsetMax = new Vector2(0f, -194f);

        BuildProfile();
        BuildSupply();
        BuildNextLevel(onPlay, onMap, onEndless, onHunt);
        BuildDock(onLevels, onMissions, onShop, onDex);
        BuildEvent();
        UIEnter.Play(gameObject, page);
    }

    // a burning street at night (rendered in Blender by Tools~/Blender/backdrop.py) with the horde walking at the
    // player; without the street the camera shows through, darkened so the menu reads
    void BuildPicture()
    {
        bool backdrop = UIStyle.AddBackdrop(root, 1f) != null;
        RawImage shade = NewShade(Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, backdrop ? 0.5f : 0.55f), backdrop ? 0.05f : 0.35f);
        shade.raycastTarget = true;

        // key art rendered from the game's zombies, close enough that the dock covers their knees
        Sprite hordeArt = Resources.Load<Sprite>("Art/HomeHorde");
        if (hordeArt != null)
        {
            Image art = UIKit.Picture(root, hordeArt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Color(1f, 0.93f, 0.86f, 1f));
            art.name = "KeyArt";
            RectTransform rect = art.rectTransform;
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(850f, 850f * hordeArt.rect.height / hordeArt.rect.width);
            rect.anchoredPosition = new Vector2(0f, 64f);
        }
        // dark on the right for the menu, along the bottom for the dock and a little behind the title
        NewFade(new Vector2(0.3f, 0f), Vector2.one, 0.93f, false);
        NewFade(Vector2.zero, new Vector2(1f, 0.42f), 0.95f, true);
    }

    // top right: who's playing, how far they are, and what they can spend; opens the profile
    void BuildProfile()
    {
        RectTransform card = UIKit.Card(page, "SurvivorCard", new Vector2(Split, 1f), Vector2.one, UIStyle.Panel, UIStyle.Line);
        card.offsetMin = new Vector2(0f, -130f);
        card.offsetMax = new Vector2(-Edge - 104f, -26f);
        Image face = card.GetComponent<Image>();
        face.raycastTarget = true;
        Button open = card.gameObject.AddComponent<Button>();
        open.targetGraphic = face;
        open.onClick.AddListener(OpenProfile);
        card.gameObject.AddComponent<UIPress>();

        avatarFrame = UIKit.Rect(card, "Avatar", new Vector2(0.035f, 0.12f), new Vector2(0.205f, 0.88f));
        nameText = UIKit.Heading(card, template, string.Empty, 32f, TextAlignmentOptions.MidlineLeft, new Vector2(0.24f, 0.5f), new Vector2(0.7f, 0.95f));
        nameText.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(nameText, 20f);
        rankText = UIKit.Text(card, template, string.Empty, 22f, TextAlignmentOptions.MidlineLeft, new Vector2(0.24f, 0.22f), new Vector2(0.62f, 0.52f));
        rankText.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(rankText, 13f);
        rankText.color = UIStyle.Dim;
        xpFill = UIKit.Bar(card, new Vector2(0.24f, 0.12f), new Vector2(0.96f, 0.19f), UIStyle.XP);
        pointsText = UIKit.Text(card, template, string.Empty, 30f, TextAlignmentOptions.MidlineRight, new Vector2(0.64f, 0.24f), new Vector2(0.96f, 0.95f));
        pointsText.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(pointsText, 16f);
        pointsText.lineSpacing = -14f;

        Button settings = NewButton(page, string.Empty, UIStyle.Steel, ShowSettings, "Settings");
        RectTransform rect = (RectTransform)settings.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.sizeDelta = new Vector2(90f, 104f);
        rect.anchoredPosition = new Vector2(-Edge, -26f);
    }

    // left of the profile: what the player can spend, a + for more, and PRO while they don't have it
    void BuildSupply()
    {
        // on a squarer screen the title needs the whole row, so these go under it
        bool wide = root.rect.width > 1400f;
        RectTransform row = UIKit.Rect(page, "Supply", new Vector2(wide ? Split : 0f, 1f), new Vector2(wide ? Split : 0f, 1f));
        row.pivot = new Vector2(wide ? 1f : 0f, 1f);
        row.sizeDelta = new Vector2(400f, 64f);
        row.anchoredPosition = wide ? new Vector2(-24f, -26f) : new Vector2(Edge, -252f);

        RectTransform chip = UIKit.Card(row, "Chip", new Vector2(wide ? 0.32f : 0f, 0f), new Vector2(wide ? 1f : 0.68f, 1f), UIStyle.Panel, UIStyle.Gold);
        UIKit.Picture(chip, UIStyle.Icon("Cache"), new Vector2(0.06f, 0.18f), new Vector2(0.24f, 0.82f), UIStyle.Gold);
        supplyText = UIKit.Heading(chip, template, string.Empty, 32f, TextAlignmentOptions.Midline, new Vector2(0.24f, 0f), new Vector2(0.76f, 1f));
        supplyText.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(supplyText, 18f);
        if (Earning.HasAnything && onStore != null)
        {
            Button more = NewButton(chip, "+", UIStyle.Gold, onStore, null);
            UIStyle.Primary(more, UIStyle.Gold);
            more.GetComponentInChildren<TMP_Text>().fontSize = 40f;
            UIKit.Stretch((RectTransform)more.transform, new Vector2(0.77f, 0f), Vector2.one);
        }
        if (!Earning.HasShop || onStore == null) return;
        Button pro = NewButton(row, "PRO", UIStyle.Gold, onStore, null);
        pro.GetComponentInChildren<TMP_Text>().fontSize = 30f;
        UIStyle.AddSheen(pro);
        UIKit.Stretch((RectTransform)pro.transform, new Vector2(wide ? 0f : 0.72f, 0f), new Vector2(wide ? 0.28f : 1f, 1f));
        proButton = pro.gameObject;
    }

    // right: the briefing for the next level, the other ways to play, and PLAY under the thumb
    void BuildNextLevel(Action onPlay, Action onMap, Action onEndless, Action onHunt)
    {
        chapterText = SideText(26f, 610f, 576f, false);
        chapterText.color = UIStyle.Gold;
        nextText = SideText(70f, 578f, 486f, true);
        nextText.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(nextText, 32f);
        storyText = SideText(25f, 482f, 392f, false);
        UIKit.AutoSize(storyText, 18f);
        storyText.color = UIStyle.Dim;

        RectTransform modes = UIKit.Rect(page, "Modes", new Vector2(Split, 0f), new Vector2(1f, 0f));
        modes.offsetMin = new Vector2(0f, Bottom + 150f + 16f);
        modes.offsetMax = new Vector2(-Edge, Bottom + 150f + 16f + 172f);
        AddMode(modes, 0, "NIGHT 1", NightOne.Done ? Instinct.Name(NightOne.Nature) : "No gun. Your room", "Home", UIStyle.Blood, onNight);
        AddMode(modes, 1, "MAP", "Walk to outbreaks", "Map", UIStyle.Toxic, onMap);
        endlessNote = AddMode(modes, 2, "ENDLESS", string.Empty, "Shockwave", UIStyle.Gold, onEndless);
        AddMode(modes, 3, "HUNT", "Find the hidden", "Radar", UIStyle.XP, onHunt);

        Button play = NewButton(page, "PLAY", UIStyle.Blood, onPlay, "Play");
        play.GetComponentInChildren<TMP_Text>().fontSize = 66f;
        UIStyle.Primary(play, UIStyle.Blood);
        UIStyle.AddSheen(play);
        RectTransform rect = (RectTransform)play.transform;
        rect.anchorMin = new Vector2(Split, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.offsetMin = new Vector2(0f, Bottom);
        rect.offsetMax = new Vector2(-Edge, Bottom + 150f);
    }

    // a line of the briefing, between two heights above the bottom edge
    TMP_Text SideText(float size, float top, float bottom, bool heading)
    {
        Vector2 min = new Vector2(Split, 0f), max = new Vector2(1f, 0f);
        TMP_Text text = heading
            ? UIKit.Heading(page, template, string.Empty, size, TextAlignmentOptions.TopLeft, min, max)
            : UIKit.Text(page, template, string.Empty, size, TextAlignmentOptions.TopLeft, min, max);
        text.rectTransform.offsetMin = new Vector2(2f, bottom);
        text.rectTransform.offsetMax = new Vector2(-Edge, top);
        return text;
    }

    TMP_Text AddMode(RectTransform row, int index, string label, string note, string icon, Color accent, Action onClick)
    {
        Button button = NewButton(row, string.Empty, accent, onClick, null);
        button.name = label;
        UIKit.PlaceInGrid((RectTransform)button.transform, index, 4, 1, 1f, 12f);
        UIKit.Picture(button.transform, UIStyle.Icon(icon), new Vector2(0.1f, 0.46f), new Vector2(0.9f, 0.9f), accent);
        TMP_Text name = UIKit.Heading((RectTransform)button.transform, template, label, 26f, TextAlignmentOptions.Center, new Vector2(0.04f, 0.23f), new Vector2(0.96f, 0.46f));
        name.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(name, 15f);
        TMP_Text detail = UIKit.Text((RectTransform)button.transform, template, note, 21f, TextAlignmentOptions.Center, new Vector2(0.04f, 0.06f), new Vector2(0.96f, 0.24f));
        detail.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(detail, 13f);
        detail.color = UIStyle.Dim;
        // on a tablet the tiles are too narrow for a second line anyone could read
        detail.gameObject.SetActive(root.rect.width > 1400f);
        return detail;
    }

    // bottom left: every other menu in one strip
    void BuildDock(Action onLevels, Action onMissions, Action onShop, Action onDex)
    {
        RectTransform dock = UIKit.Card(page, "Dock", Vector2.zero, new Vector2(Split - 0.03f, 0f), UIStyle.Panel, UIStyle.Line);
        dock.offsetMin = new Vector2(Edge, Bottom);
        dock.offsetMax = new Vector2(0f, Bottom + 150f);
        AddTab(dock, 0, "LEVELS", "Levels", onLevels);
        AddTab(dock, 1, "STORY", "Story", OpenStory);
        RectTransform missions = AddTab(dock, 2, "MISSIONS", "Missions", onMissions);
        RectTransform shop = AddTab(dock, 3, "SHOP", "Shop", onShop);
        dexNote = AddTab(dock, 4, "ZOMBIES", "Dex", onDex).GetComponentInChildren<TMP_Text>();

        // how many finished missions are waiting to be claimed
        RectTransform badge = UIKit.Rect(missions, "Badge", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
        badge.sizeDelta = new Vector2(36f, 36f);
        badge.anchoredPosition = new Vector2(40f, -30f);
        Image disc = badge.gameObject.AddComponent<Image>();
        disc.sprite = UIStyle.Circle;
        disc.color = UIStyle.Gold;
        disc.raycastTarget = false;
        missionsBadge = UIKit.Heading(badge, template, string.Empty, 22f, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
        missionsBadge.color = UIStyle.Ink;

        // a free crate is waiting in the store, or something on the pass
        RectTransform free = UIKit.Card(shop, "Free", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), UIStyle.Toxic, Color.clear);
        free.sizeDelta = new Vector2(66f, 32f);
        free.anchoredPosition = new Vector2(48f, -26f);
        UIKit.Heading(free, template, "FREE", 20f, TextAlignmentOptions.Center, Vector2.zero, Vector2.one).color = UIStyle.Ink;
        crateBadge = free.gameObject;
    }

    // over the dock: this week's event, and how long it's here for
    void BuildEvent()
    {
        Button banner = NewButton(page, string.Empty, UIStyle.Blood, onEvent, null);
        banner.name = "Event";
        RectTransform rect = (RectTransform)banner.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = new Vector2(Split - 0.03f, 0f);
        rect.offsetMin = new Vector2(Edge, Bottom + 150f + 14f);
        rect.offsetMax = new Vector2(0f, Bottom + 150f + 14f + 96f);
        eventIcon = UIKit.Picture(rect, null, new Vector2(0.02f, 0.16f), new Vector2(0.12f, 0.84f), UIStyle.Blood);
        eventName = UIKit.Heading(rect, template, string.Empty, 34f, TextAlignmentOptions.BottomLeft, new Vector2(0.14f, 0.46f), new Vector2(0.97f, 0.94f));
        eventNote = UIKit.Text(rect, template, string.Empty, 24f, TextAlignmentOptions.TopLeft, new Vector2(0.14f, 0.08f), new Vector2(0.97f, 0.46f));
        foreach (TMP_Text text in new[] { eventName, eventNote })
        {
            text.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.AutoSize(text, 14f);
        }
        eventNote.color = UIStyle.Dim;
        eventBanner = banner.gameObject;
    }

    void RefreshEvent()
    {
        eventBanner.SetActive(onEvent != null && WeeklyEvents.Open);
        DateTime now = DateTime.Now;
        WeeklyEvent of = WeeklyEvents.On(now);
        eventIcon.sprite = UIStyle.Icon(of.icon);
        eventIcon.enabled = eventIcon.sprite != null;
        eventName.text = of.name.ToUpper() + "   <size=70%><color=#FFB540>" + WeeklyEvents.TimeLeft(now) + "</color></size>";
        eventNote.text = of.line + ".  " + (WeeklyEvents.Finished(now) ? "Every prize won"
            : WeeklyEvents.Marks(now) + " / " + WeeklyEvents.LastMark + " marks" + (WeeklyEvents.BonusReady(now) ? ", +" + WeeklyEvents.DailyBonus + " today" : string.Empty));
    }

    const int Tabs = 5;

    RectTransform AddTab(RectTransform dock, int index, string label, string icon, Action onClick)
    {
        RectTransform tab = UIKit.Rect(dock, label, new Vector2(index / (float)Tabs, 0f), new Vector2((index + 1f) / Tabs, 1f));
        // clear, but it takes the press for the whole cell
        Image face = UIKit.Fill(tab.gameObject, Color.clear);
        Button button = tab.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.onClick.AddListener(() =>
        {
            GameAudio.Play(GameAudio.Pickup, 0.5f, 0.9f);
            onClick?.Invoke();
        });
        tab.gameObject.AddComponent<UIPress>();

        UIKit.Picture(tab, UIStyle.Icon(icon), new Vector2(0.2f, 0.42f), new Vector2(0.8f, 0.86f), UIStyle.Bone);
        TMP_Text name = UIKit.Heading(tab, template, label, 24f, TextAlignmentOptions.Center, new Vector2(0.04f, 0.1f), new Vector2(0.96f, 0.38f));
        name.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(name, 14f);
        if (index > 0)
        {
            RectTransform line = UIKit.Rect(dock, "Line", new Vector2(index / (float)Tabs, 0.2f), new Vector2(index / (float)Tabs, 0.8f));
            line.sizeDelta = new Vector2(2f, 0f);
            UIKit.Fill(line.gameObject, UIStyle.Line).raycastTarget = false;
        }
        return tab;
    }

    // a dark outline, so the red holds against the fire
    static void StyleLogo(TMP_Text title)
    {
        title.outlineWidth = 0.12f;
        title.outlineColor = new Color32(12, 2, 0, 255);
    }

    public void Refresh()
    {
        RefreshEvent();
        int level = PlayerProfile.Level;
        nameText.text = PlayerProfile.Name.ToUpper();
        rankText.text = "<color=#78C2F2>Level " + level + "</color>  " + PlayerProfile.Title(level);
        foreach (Transform child in avatarFrame) Destroy(child.gameObject);
        UIKit.Avatar(avatarFrame, ProfileMenu.AvatarPath(PlayerProfile.Avatar), Vector2.zero, Vector2.one);
        xpFill.fillAmount = PlayerProfile.LevelProgress;
        int streak = PlayerProfile.Streak;
        pointsText.text = Products.HasPro ? "<color=#FFB540>PRO</color>" : streak > 0 ? "<size=80%><color=#B0A99D>Day " + streak + "</color></size>" : string.Empty;
        supplyText.text = PlayerProfile.SupplyPoints.ToString("N0");
        if (proButton != null) proButton.SetActive(!Products.HasPro);
        crateBadge.SetActive(NightPass.ReadyCount > 0 || Earning.RewardReady && AdRules.CratesLeft(DateTime.Now) > 0);

        int next = GameProgress.UnlockedLevel;
        LevelDefinition definition = LevelCatalog.Get(next);
        chapterText.text = "Level " + (next + 1) + "   <color=#B0A99D>" + definition.chapter + "</color>";
        nextText.text = definition.title.ToUpper();
        storyText.text = definition.story;

        int ready = MissionSystem.UnclaimedCount;
        missionsBadge.text = ready.ToString();
        missionsBadge.transform.parent.gameObject.SetActive(ready > 0);
        dexNote.text = "ZOMBIES <color=#B0A99D>" + ZombieDex.SpeciesCaught + "/" + ZombieDex.CatchableSpecies + "</color>";
        int bestWave = EndlessScores.BestWave;
        endlessNote.text = bestWave > 0 ? "Best: wave " + bestWave : "How long can you last?";
    }

    void OpenProfile()
    {
        GameAudio.Play(GameAudio.Pickup, 0.5f, 0.9f);
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas != null) ProfileMenu.Show(canvas.rootCanvas, template, Refresh);
    }

    void OpenStory()
    {
        GameAudio.Play(GameAudio.Pickup, 0.5f, 0.9f);
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas != null) StoryBoard.Show(canvas.rootCanvas, template);
    }

    public void SetVisible(bool visible)
    {
        gameObject.SetActive(visible);
        if (visible)
        {
            transform.SetAsLastSibling();
            Refresh();
        }
    }

    // ---------- Settings ----------

    void ShowSettings()
    {
        if (settingsPanel != null) Destroy(settingsPanel);
        RectTransform panel = UIKit.Screen(GetComponentInParent<Canvas>().rootCanvas, "Settings");
        settingsPanel = panel.gameObject;
        RectTransform cardRect = UIKit.Header(panel, template, "SETTINGS", () => Destroy(settingsPanel), out _);

        // up to eleven of them, depending on which kits are installed
        bool ads = MoneyServices.Ads != null && MoneyServices.Ads.HasPrivacyChoices;
        int count = 8 + (Earning.HasShop ? 1 : 0) + (ads ? 1 : 0) + (Track.Possible ? 1 : 0);
        SettingRows rows = new SettingRows(cardRect, template, Mathf.Max(5, (count + 1) / 2));
        rows.Switch("Sound", "Sound", "Music, zombies and guns", () => GameSettings.Sound, on => GameSettings.Sound = on);
        rows.Switch("Vibration", "Vibration", "Felt when you're hit", () => GameSettings.Vibration, on =>
        {
            GameSettings.Vibration = on;
#if UNITY_ANDROID || UNITY_IOS
            if (on) Handheld.Vibrate();
#endif
        });
        rows.Switch("Graphics", "High graphics", "Sharper, and warms the phone more", () => GameSettings.HighQuality,
            on => GameSettings.Quality = on ? GraphicsQuality.High : GraphicsQuality.Low);
        rows.Switch("Walk", "Smooth camera", "60 fps view if your phone has it. Next fight", () => GameSettings.SmoothCamera, on => GameSettings.SmoothCamera = on);
        rows.Switch("Profile", "Relaxed hold", "Tilt the phone down, the view stays level", () => GameSettings.RelaxedHold, on => GameSettings.RelaxedHold = on);
        rows.Switch("Home", "Ruined room", "Your room drawn as ruins", () => GameSettings.RuinedRoom, on => GameSettings.RuinedRoom = on);
        // the tips run again on the next fight on level 1
        rows.Switch("Tutorial", "Tutorial", "Tips on level 1", () => !TutorialCoach.Done, on => TutorialCoach.Done = !on);
        if (Earning.HasShop)
        {
            rows.Action("Shop", "Restore purchases", "After a new phone or a reinstall", "RESTORE", UIStyle.Steel, note =>
            {
                note("Looking...");
                MoneyServices.Purchases.Restore(worked =>
                {
                    if (note != null) note(worked ? "Done. Anything you own is back" : "The shop couldn't be reached");
                    Refresh();
                });
            });
        }
        if (Track.Possible) rows.Switch("Missions", "Play report", "Crashes and levels. Never who you are", () => Track.Allowed, Track.Allow);
        if (ads)
            rows.Action("Profile", "Ad choices", "What ads may use about you", "CHANGE", UIStyle.Steel, _ => MoneyServices.Ads.ShowPrivacyChoices());
        bool sure = false;
        rows.Action("Outbreak", "Reset progress", "Erases this phone's save. Purchases stay", "ERASE", UIStyle.Blood, note =>
        {
            // two taps so it can't happen by accident
            if (!sure)
            {
                sure = true;
                note("<color=#FF6A55>Tap again to erase everything</color>");
                return;
            }
            Products.KeepThrough(PlayerPrefs.DeleteAll);
            GameSettings.Apply();
            Refresh();
            Destroy(settingsPanel);
        });
    }

    // ---------- Builders ----------

    Button NewButton(RectTransform parent, string label, Color accent, Action onClick, string icon)
    {
        Button button = UIStyle.NewButton(parent, template, label, accent, 24f, () =>
        {
            GameAudio.Play(GameAudio.Pickup, 0.5f, 0.9f);
            onClick?.Invoke();
        });
        if (icon != null) UIStyle.AddIcon(button, icon);
        return button;
    }

    static Texture2D acrossTexture, upTexture;

    // darkness coming in from clear: from the left edge of the box to the right, or from its top to the bottom
    void NewFade(Vector2 min, Vector2 max, float strength, bool down)
    {
        Texture2D texture = down ? upTexture : acrossTexture;
        if (texture == null)
        {
            texture = new Texture2D(down ? 1 : 64, down ? 64 : 1, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            Color ink = UIStyle.Ink;
            for (int i = 0; i < 64; i++)
            {
                // pixels run from the bottom up
                float t = Mathf.Clamp01((down ? 63 - i : i) / 46f);
                texture.SetPixel(down ? 0 : i, down ? i : 0, new Color(ink.r, ink.g, ink.b, t * t * (3f - 2f * t)));
            }
            texture.Apply();
            if (down) upTexture = texture;
            else acrossTexture = texture;
        }
        RawImage image = UIKit.Rect(root, "Fade", min, max).gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.color = new Color(1f, 1f, 1f, strength);
        image.raycastTarget = false;
    }

    RawImage NewShade(Vector2 min, Vector2 max, Color color, float flatDim)
    {
        GameObject go = new GameObject("Shade", typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(root, false);
        Stretch(rect, min, max);
        RawImage image = go.AddComponent<RawImage>();
        image.texture = GameFX.VignetteTexture;
        image.color = color;
        // a flat dim under the vignette
        Image flat = new GameObject("Dim", typeof(RectTransform)).AddComponent<Image>();
        flat.rectTransform.SetParent(rect, false);
        Stretch(flat.rectTransform, Vector2.zero, Vector2.one);
        flat.sprite = GameFX.WhiteSprite;
        flat.color = new Color(0f, 0f, 0f, flatDim);
        flat.raycastTarget = false;
        return image;
    }

    static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}

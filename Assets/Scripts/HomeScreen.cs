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
        Action onLevels, Action onMissions, Action onShop, Action onDex, Action onEndless, Action onHunt)
    {
        GameObject panel = new GameObject("HomeScreen", typeof(RectTransform));
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.SetParent(canvas.transform, false);
        Stretch(rect, Vector2.zero, Vector2.one);
        rect.SetAsLastSibling();

        HomeScreen home = panel.AddComponent<HomeScreen>();
        home.template = template;
        home.root = rect;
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
        BuildNextLevel(onPlay, onMap, onEndless, onHunt);
        BuildDock(onLevels, onMissions, onShop, onDex);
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
        AddMode(modes, 0, "WORLD MAP", "Walk to outbreaks", "Map", UIStyle.Toxic, onMap);
        endlessNote = AddMode(modes, 1, "ENDLESS", string.Empty, "Shockwave", UIStyle.Gold, onEndless);
        AddMode(modes, 2, "HUNT", "Find the hidden", "Radar", UIStyle.XP, onHunt);

        Button play = NewButton(page, "PLAY", UIStyle.Blood, onPlay, "Play");
        play.GetComponentInChildren<TMP_Text>().fontSize = 66f;
        UIStyle.Primary(play, UIStyle.Blood);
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
        UIKit.PlaceInGrid((RectTransform)button.transform, index, 3, 1);
        UIKit.Picture(button.transform, UIStyle.Icon(icon), new Vector2(0.1f, 0.46f), new Vector2(0.9f, 0.9f), accent);
        TMP_Text name = UIKit.Heading((RectTransform)button.transform, template, label, 26f, TextAlignmentOptions.Center, new Vector2(0.04f, 0.23f), new Vector2(0.96f, 0.46f));
        name.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(name, 15f);
        TMP_Text detail = UIKit.Text((RectTransform)button.transform, template, note, 21f, TextAlignmentOptions.Center, new Vector2(0.04f, 0.06f), new Vector2(0.96f, 0.24f));
        detail.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(detail, 13f);
        detail.color = UIStyle.Dim;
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
        AddTab(dock, 3, "SHOP", "Shop", onShop);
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
        int level = PlayerProfile.Level;
        nameText.text = PlayerProfile.Name.ToUpper();
        rankText.text = "<color=#78C2F2>Level " + level + "</color>  " + PlayerProfile.Title(level);
        foreach (Transform child in avatarFrame) Destroy(child.gameObject);
        UIKit.Avatar(avatarFrame, ProfileMenu.AvatarPath(PlayerProfile.Avatar), Vector2.zero, Vector2.one);
        xpFill.fillAmount = PlayerProfile.LevelProgress;
        int streak = PlayerProfile.Streak;
        pointsText.text = "<color=#FFB540>" + PlayerProfile.SupplyPoints.ToString("N0") + " SP</color>\n<size=70%><color=#B0A99D>" +
            (streak > 0 ? "Day " + streak + " in a row" : "Welcome") + "</color></size>";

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

        Button sound = null, vibration = null, graphics = null, reset = null;
        bool confirmReset = false;
        sound = CardButton(cardRect, SoundLabel(), UIStyle.Steel, 0, () =>
        {
            GameSettings.Sound = !GameSettings.Sound;
            sound.GetComponentInChildren<TMP_Text>().text = SoundLabel();
        });
        UIStyle.AddIcon(sound, "Sound");
        graphics = CardButton(cardRect, GraphicsLabel(), UIStyle.Steel, 1, () =>
        {
            GameSettings.Quality = GameSettings.HighQuality ? GraphicsQuality.Low : GraphicsQuality.High;
            graphics.GetComponentInChildren<TMP_Text>().text = GraphicsLabel();
        });
        UIStyle.AddIcon(graphics, "Graphics");
        Button room = null;
        room = CardButton(cardRect, RoomLabel(), UIStyle.Steel, 2, () =>
        {
            GameSettings.RuinedRoom = !GameSettings.RuinedRoom;
            room.GetComponentInChildren<TMP_Text>().text = RoomLabel();
        });
        UIStyle.AddIcon(room, "Home");
        vibration = CardButton(cardRect, VibrationLabel(), UIStyle.Steel, 3, () =>
        {
            GameSettings.Vibration = !GameSettings.Vibration;
            vibration.GetComponentInChildren<TMP_Text>().text = VibrationLabel();
#if UNITY_ANDROID || UNITY_IOS
            if (GameSettings.Vibration) Handheld.Vibrate();
#endif
        });
        UIStyle.AddIcon(vibration, "Vibration");
        Button tutorial = null;
        tutorial = CardButton(cardRect, SettingLabel("TUTORIAL", TutorialCoach.Done ? "Tap to play it again" : "On"), UIStyle.Steel, 4, () =>
        {
            // the tips run again on the next fight on level 1
            TutorialCoach.Done = false;
            tutorial.GetComponentInChildren<TMP_Text>().text = SettingLabel("TUTORIAL", "On: play level 1");
        });
        UIStyle.AddIcon(tutorial, "Tutorial");
        reset = CardButton(cardRect, SettingLabel("RESET PROGRESS", "Erase this phone's save"), UIStyle.Blood, 5, () =>
        {
            // two taps so it can't happen by accident
            if (!confirmReset)
            {
                confirmReset = true;
                reset.GetComponentInChildren<TMP_Text>().text = SettingLabel("RESET PROGRESS", "<color=#FF6A55>Tap again to erase everything</color>");
                return;
            }
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
            GameSettings.Apply();
            Refresh();
            Destroy(settingsPanel);
        });
    }

    // the name small, what it's set to large under it
    static string SettingLabel(string name, string value) => "<size=66%><color=#B0A99D>" + name + "</color></size>\n" + value;
    static string SoundLabel() => SettingLabel("SOUND", GameSettings.Sound ? "On" : "Off");
    static string RoomLabel() => SettingLabel("MY ROOM", GameSettings.RuinedRoom ? "Ruined" : "As it is");
    static string GraphicsLabel() => SettingLabel("GRAPHICS", GameSettings.HighQuality ? "High: sharper" : "Low: smoother");
    static string VibrationLabel() => SettingLabel("VIBRATION", GameSettings.Vibration ? "On" : "Off");

    // six tiles, three to a row
    Button CardButton(RectTransform card, string label, Color accent, int index, Action onClick)
    {
        Button button = UIStyle.NewButton(card, template, label, accent, 34f, onClick);
        UIKit.PlaceInGrid((RectTransform)button.transform, index, 3, 2);
        TMP_Text text = button.GetComponentInChildren<TMP_Text>();
        text.font = template.font;
        text.richText = true;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.margin = new Vector4(28f, 0f, 12f, 0f);
        UIKit.AutoSize(text, 20f);
        return button;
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

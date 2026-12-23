using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// The survivor's profile: name, avatar, rank and level, and lifetime stats. Built at runtime.
public class ProfileMenu : MonoBehaviour
{
    TMP_Text template;
    Action onClosed;
    RectTransform body;
    TMP_Text status;
    RectTransform content;
    TouchScreenKeyboard keyboard;
    // the keyboard is open for a friend's code, not for the name
    bool typingCode;
    string note;

    public static ProfileMenu Show(Canvas canvas, TMP_Text template, Action onClosed)
    {
        RectTransform rect = UIKit.Screen(canvas, "ProfileMenu");
        ProfileMenu menu = rect.gameObject.AddComponent<ProfileMenu>();
        menu.template = template;
        menu.onClosed = onClosed;
        menu.body = UIKit.Header(rect, template, "PROFILE", menu.Close, out menu.status);
        menu.Rebuild();
        return menu;
    }

    void Update()
    {
        if (keyboard != null)
        {
            if (keyboard.status == TouchScreenKeyboard.Status.Done)
            {
                if (typingCode) note = TakeCode(keyboard.text);
                else PlayerProfile.Name = keyboard.text;
                keyboard = null;
                Rebuild();
            }
            else if (keyboard.status != TouchScreenKeyboard.Status.Visible)
            {
                keyboard = null;
            }
            return;
        }
        if (PauseMenu.BackPressed()) Close();
    }

    void Rebuild()
    {
        if (content != null) Destroy(content.gameObject);
        content = UIKit.Rect(body, "Content", Vector2.zero, Vector2.one);
        status.text = note ?? PlayerProfile.SupplyPoints.ToString("N0") + " supply points";

        BuildHeader();
        BuildAvatarPicker();
        BuildStats();

        Button achievements = UIStyle.NewButton(content, template,
            "ACHIEVEMENTS\n<color=#FFB540>" + Achievements.UnlockedCount + " / " + Achievements.All.Length + "</color>", UIStyle.Gold, 26f, () =>
            {
                Canvas canvas = GetComponentInParent<Canvas>();
                if (canvas != null) AchievementsMenu.Show(canvas.rootCanvas, template, Rebuild);
            });
        UIKit.Stretch((RectTransform)achievements.transform, Vector2.zero, new Vector2(LeftSide * 0.49f, 0.16f));
        UIStyle.AddIcon(achievements, "Achievements", UIStyle.Gold);

        bool waiting = FallenSelf.TryFriend(out Fallen friend);
        Button code = UIStyle.NewButton(content, template,
            "FRIEND'S CODE\n<color=#B0A99D>" + (waiting ? friend.name + " is coming" : "Meet their zombie") + "</color>", UIStyle.Blood, 26f, EnterCode);
        UIKit.Stretch((RectTransform)code.transform, new Vector2(LeftSide * 0.51f, 0f), new Vector2(LeftSide, 0.16f));
        UIStyle.AddIcon(code, "Outbreak", UIStyle.Blood);
    }

    // how much of the width the player's own half takes; the stats have the rest
    const float LeftSide = 0.47f;

    // ---------- Header ----------

    void BuildHeader()
    {
        RectTransform card = UIKit.Card(content, "Header", new Vector2(0f, 0.7f), new Vector2(LeftSide, 1f), UIStyle.PanelLight, UIStyle.Line);
        UIKit.Avatar(card, AvatarPath(PlayerProfile.Avatar), new Vector2(0.035f, 0.1f), new Vector2(0.275f, 0.9f));

        int level = PlayerProfile.Level;
        TMP_Text name = UIKit.Heading(card, template, PlayerProfile.Name.ToUpper(), 48f, TextAlignmentOptions.MidlineLeft, new Vector2(0.31f, 0.52f), new Vector2(0.77f, 0.94f));
        name.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(name, 22f);

        Button edit = UIStyle.NewButton(card, template, "EDIT", UIStyle.Steel, 24f, EditName);
        UIKit.Stretch((RectTransform)edit.transform, new Vector2(0.8f, 0.52f), new Vector2(0.97f, 0.9f));

        TMP_Text rank = UIKit.Text(card, template, "<color=#78C2F2>Level " + level + "</color>   " + PlayerProfile.Title(level) + (Products.HasPro ? "   <color=#FFB540>PRO</color>" : string.Empty),
            28f, TextAlignmentOptions.MidlineLeft, new Vector2(0.31f, 0.27f), new Vector2(0.97f, 0.52f));
        rank.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(rank, 18f);
        UIKit.Bar(card, new Vector2(0.31f, 0.13f), new Vector2(0.97f, 0.19f), UIStyle.XP).fillAmount = PlayerProfile.LevelProgress;
    }

    void EditName()
    {
        if (!TouchScreenKeyboard.isSupported) return;
        typingCode = false;
        keyboard = TouchScreenKeyboard.Open(PlayerProfile.Name, TouchScreenKeyboardType.Default, false, false, false, false,
            "Survivor name", PlayerProfile.MaxNameLength);
    }

    // ---------- A friend's code ----------

    void EnterCode()
    {
        if (!TouchScreenKeyboard.isSupported) return;
        typingCode = true;
        // already copied from the message? then it only needs confirming
        string copied = GUIUtility.systemCopyBuffer;
        if (!ShareChallenge.TryReadFallen(copied, out _)) copied = string.Empty;
        keyboard = TouchScreenKeyboard.Open(copied, TouchScreenKeyboardType.Default, false, false, false, false, "OAR-XXXXXXXX", 0);
    }

    // what to say about it at the top of the screen
    static string TakeCode(string text)
    {
        if (!ShareChallenge.TryReadFallen(text, out Fallen friend))
        {
            GameAudio.Play(GameAudio.DryFire, 0.7f);
            return "That code doesn't work. Check it and try again.";
        }
        FallenSelf.SaveFriend(friend);
        GameAudio.Play(GameAudio.PowerUp, 0.7f, 0.7f);
        return friend.name + " will find you in your next fight";
    }

    // ---------- Avatar ----------

    // guns the player owns, zombies they've seen, and mutants they've caught
    static List<string> UnlockedAvatars()
    {
        List<string> avatars = new List<string>();
        foreach (WeaponDefinition weapon in Arsenal.All)
        {
            if (Arsenal.Owns(weapon.id)) avatars.Add("WeaponIcons/" + weapon.id);
        }
        foreach (DexEntry entry in ZombieDex.Entries)
        {
            if (ZombieDex.Seen(entry.type) > 0 || ZombieDex.Caught(entry.type) > 0) avatars.Add("DexPortraits/" + entry.type);
            if (ZombieDex.MutantsCaught(entry.type) > 0) avatars.Add("DexPortraits/" + entry.type + "_Mutant");
        }
        return avatars;
    }

    void BuildAvatarPicker()
    {
        RectTransform area = UIKit.Rect(content, "Avatars", new Vector2(0f, 0.19f), new Vector2(LeftSide, 0.67f));
        TMP_Text heading = UIKit.Text(area, template, "Picture   <size=85%><color=#B0A99D>Own guns and find zombies to unlock more</color></size>",
            26f, TextAlignmentOptions.MidlineLeft, new Vector2(0f, 0.84f), Vector2.one);
        heading.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(heading, 16f);

        RectTransform grid = UIKit.Rect(area, "Grid", Vector2.zero, new Vector2(1f, 0.82f));
        List<string> avatars = UnlockedAvatars();
        const int perRow = 6;
        string current = PlayerProfile.Avatar;
        for (int i = 0; i < avatars.Count && i < perRow * 2; i++)
        {
            string avatar = avatars[i];
            Button button = UIStyle.NewButton(grid, template, string.Empty, avatar == current ? UIStyle.Gold : UIStyle.Steel, 20f, () =>
            {
                GameAudio.Play(GameAudio.Pickup, 0.6f, 1.2f);
                PlayerProfile.Avatar = avatar;
                Rebuild();
            });
            UIKit.PlaceInGrid((RectTransform)button.transform, i, perRow, 2, 1f, 10f);
            if (avatar == current) UIStyle.AddRim(button.transform, UIStyle.Gold);
            UIKit.Avatar(button.transform, AvatarPath(avatar), new Vector2(0.07f, 0.07f), new Vector2(0.93f, 0.93f));
        }
    }

    // two guns share another's picture
    public static string AvatarPath(string path)
    {
        if (path == "WeaponIcons/DMR") return "WeaponIcons/Rifle";
        if (path == "WeaponIcons/AutoShotgun") return "WeaponIcons/Shotgun";
        return path;
    }

    // ---------- Stats ----------

    void BuildStats()
    {
        float km = LifetimeStats.Get(Stat.DistanceWalked) / 1000f;
        (string label, string value)[] stats =
        {
            ("Zombies killed", LifetimeStats.Get(Stat.Kills).ToString("N0")),
            ("Headshot kills", LifetimeStats.Get(Stat.HeadshotKills).ToString("N0")),
            ("Zombies caught", LifetimeStats.Get(Stat.Catches).ToString("N0")),
            ("Mutants caught", LifetimeStats.Get(Stat.MutantsCaught).ToString("N0")),
            ("Accuracy", LifetimeStats.AccuracyPercent + "%"),
            ("Best score", GameProgress.HighScore.ToString("N0")),
            ("Levels cleared", LifetimeStats.Get(Stat.LevelsCleared).ToString("N0")),
            ("Bosses killed", LifetimeStats.Get(Stat.BossesKilled).ToString("N0")),
            ("Sites cleared", LifetimeStats.Get(Stat.SitesCleared).ToString("N0")),
            ("Nests destroyed", LifetimeStats.Get(Stat.NestsDestroyed).ToString("N0")),
            ("Distance walked", km.ToString("0.0") + " km"),
            ("Time in fights", LifetimeStats.TimePlayedLabel),
            ("Endless best", EndlessScores.BestWave > 0 ? "Wave " + EndlessScores.BestWave + "  ·  " + EndlessScores.Top[0].score.ToString("N0") : "-"),
            ("Hunts completed", LifetimeStats.Get(Stat.HuntsCompleted).ToString("N0")),
        };

        // one quiet table instead of a box for every number
        RectTransform table = UIKit.Card(content, "Stats", new Vector2(LeftSide + 0.02f, 0f), Vector2.one, UIStyle.PanelLight, UIStyle.Line);
        const int columns = 2;
        int rows = Mathf.CeilToInt(stats.Length / (float)columns);
        for (int i = 0; i < stats.Length; i++)
        {
            RectTransform cell = UIKit.Rect(table, stats[i].label, Vector2.zero, Vector2.one);
            UIKit.PlaceInGrid(cell, i, columns, rows, 1f, 0f);
            TMP_Text value = UIKit.Heading(cell, template, stats[i].value, 36f, TextAlignmentOptions.BottomLeft, new Vector2(0.07f, 0.4f), new Vector2(0.96f, 0.95f));
            value.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.AutoSize(value, 18f);
            TMP_Text label = UIKit.Text(cell, template, stats[i].label, 23f, TextAlignmentOptions.TopLeft, new Vector2(0.07f, 0.06f), new Vector2(0.96f, 0.42f));
            label.color = UIStyle.Dim;
            UIKit.AutoSize(label, 15f);
            if (i / columns == rows - 1) continue;
            RectTransform line = UIKit.Rect(cell, "Line", new Vector2(0.07f, 0f), new Vector2(0.95f, 0f));
            line.offsetMax = new Vector2(0f, 1.5f);
            UIKit.Fill(line.gameObject, UIStyle.Track).raycastTarget = false;
        }
    }

    // ---------- Shared ----------

    void Close()
    {
        GameAudio.Play(GameAudio.DryFire, 0.6f, 1.2f);
        Action closed = onClosed;
        Destroy(gameObject);
        closed?.Invoke();
    }
}

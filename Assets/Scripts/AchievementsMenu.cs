using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Every achievement in a scrolling list: unlocked ones in gold, the rest with a progress bar. Built at runtime.
public class AchievementsMenu : MonoBehaviour
{
    const float RowHeight = 156f;
    // two to a row, or one on a squarer screen
    int columns;

    TMP_Text template;
    Action onClosed;

    public static AchievementsMenu Show(Canvas canvas, TMP_Text template, Action onClosed)
    {
        RectTransform root = UIKit.Screen(canvas, "AchievementsMenu");
        AchievementsMenu menu = root.gameObject.AddComponent<AchievementsMenu>();
        menu.template = template;
        menu.onClosed = onClosed;
        menu.Build(root);
        return menu;
    }

    void Update()
    {
        if (PauseMenu.BackPressed()) Close();
    }

    void Build(RectTransform root)
    {
        RectTransform body = UIKit.Header(root, template, "ACHIEVEMENTS", Close, out TMP_Text status);
        status.text = Achievements.UnlockedCount + " of " + Achievements.All.Length + " unlocked";

        // scrolling list: viewport (masked) > content (grows with rows)
        RectTransform viewport = UIKit.Rect(body, "Viewport", Vector2.zero, Vector2.one);
        columns = viewport.rect.width < 1200f ? 1 : 2;
        Image viewportImage = viewport.gameObject.AddComponent<Image>();
        viewportImage.color = new Color(0f, 0f, 0f, 0.01f);
        viewport.gameObject.AddComponent<RectMask2D>();

        RectTransform content = UIKit.Rect(viewport, "Content", Vector2.zero, Vector2.one);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        Achievement[] all = Achievements.All;
        content.sizeDelta = new Vector2(0f, Mathf.CeilToInt(all.Length / (float)columns) * RowHeight);
        content.anchoredPosition = Vector2.zero;

        ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 30f;

        // unlocked first, then closest to done
        Achievement[] sorted = (Achievement[])all.Clone();
        Array.Sort(sorted, (a, b) =>
        {
            if (a.Unlocked != b.Unlocked) return a.Unlocked ? -1 : 1;
            return (b.Progress / (float)b.target).CompareTo(a.Progress / (float)a.target);
        });
        for (int i = 0; i < sorted.Length; i++) AddRow(content, sorted[i], i);
    }

    void AddRow(RectTransform content, Achievement achievement, int index)
    {
        bool unlocked = achievement.Unlocked;
        int column = index % columns, line = index / columns;
        RectTransform row = UIKit.Card(content, achievement.id, new Vector2(column / (float)columns, 1f), new Vector2((column + 1f) / columns, 1f),
            unlocked ? UIStyle.PanelLight : UIStyle.Panel, unlocked ? new Color(UIStyle.Gold.r, UIStyle.Gold.g, UIStyle.Gold.b, 0.45f) : UIStyle.Line);
        row.offsetMin = new Vector2(column > 0 ? 8f : 0f, -(line + 1) * RowHeight + 16f);
        row.offsetMax = new Vector2(column < columns - 1 ? -8f : 0f, -line * RowHeight);

        UIKit.Picture(row, UIStyle.Icon("Achievements"), new Vector2(0.03f, 0.18f), new Vector2(0.15f, 0.82f), unlocked ? UIStyle.Gold : new Color(1f, 1f, 1f, 0.2f));
        const float left = 0.18f;
        TMP_Text name = UIKit.Text(row, template, achievement.name, 32f, TextAlignmentOptions.MidlineLeft, new Vector2(left, 0.62f), new Vector2(0.97f, 0.94f));
        name.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(name, 18f);

        TMP_Text description = UIKit.Text(row, template, achievement.description + "   <color=#FFB540>" + Achievements.RewardLabel(achievement) + "</color>",
            24f, TextAlignmentOptions.MidlineLeft, new Vector2(left, 0.34f), new Vector2(0.97f, 0.63f));
        description.color = UIStyle.Dim;
        UIKit.AutoSize(description, 15f);

        // progress bar and count, or a word once it's done
        if (unlocked)
        {
            TMP_Text done = UIKit.Text(row, template, "Unlocked", 22f, TextAlignmentOptions.MidlineLeft, new Vector2(left, 0.08f), new Vector2(0.97f, 0.34f));
            done.color = UIStyle.Toxic;
            return;
        }
        UIKit.Bar(row, new Vector2(left, 0.17f), new Vector2(0.7f, 0.24f), UIStyle.Gold).fillAmount = achievement.Progress / (float)achievement.target;
        UIKit.Text(row, template, achievement.Progress.ToString("N0") + " / " + achievement.target.ToString("N0"), 22f, TextAlignmentOptions.MidlineRight,
            new Vector2(0.7f, 0.06f), new Vector2(0.97f, 0.35f));
    }

    void Close()
    {
        GameAudio.Play(GameAudio.DryFire, 0.6f, 1.2f);
        Action closed = onClosed;
        Destroy(gameObject);
        closed?.Invoke();
    }
}

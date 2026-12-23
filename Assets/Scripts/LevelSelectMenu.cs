using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Full-screen level picker built at runtime. One column for each chapter, with its name on top.
public class LevelSelectMenu : MonoBehaviour
{
    // levels in a chapter
    const int LevelsPerColumn = 4;

    Action<int> onSelect;
    // backed out without picking a level
    Action onClosed;

    public static LevelSelectMenu Show(Canvas canvas, TMP_Text textTemplate, Action<int> onSelect, Action onClosed = null)
    {
        // the home menu sits right behind the list
        RectTransform rect = UIKit.Screen(canvas, "LevelSelectMenu");
        LevelSelectMenu menu = rect.gameObject.AddComponent<LevelSelectMenu>();
        menu.onSelect = onSelect;
        menu.onClosed = onClosed;
        menu.Build(rect, textTemplate);
        return menu;
    }

    void Update()
    {
        // the phone's back button closes the picker like BACK does
        if (PauseMenu.BackPressed()) Close();
    }

    void Build(RectTransform root, TMP_Text template)
    {
        RectTransform body = UIKit.Header(root, template, "CAMPAIGN", Close, out TMP_Text status);
        status.text = LevelStars.Total + " / " + LevelCatalog.Count * LevelStars.PerLevel + " stars   <color=#B0A99D>High score " + GameProgress.HighScore.ToString("N0") + "</color>";

        int unlocked = GameProgress.UnlockedLevel;
        int chapters = Mathf.CeilToInt(LevelCatalog.Count / (float)LevelsPerColumn);
        const float headingHeight = 0.13f;
        for (int chapter = 0; chapter < chapters; chapter++)
        {
            int first = chapter * LevelsPerColumn;
            bool open = first <= unlocked;
            RectTransform column = UIKit.Rect(body, "Chapter " + (chapter + 1), Vector2.zero, Vector2.one);
            UIKit.PlaceInGrid(column, chapter, chapters, 1, 1f, 14f);

            // "Chapter 3: Nightfall" becomes a small number over the name
            string[] parts = LevelCatalog.Get(first).chapter.Split(new[] { ": " }, 2, StringSplitOptions.None);
            TMP_Text heading = UIKit.Text(column, template, "<size=80%><color=#B0A99D>" + parts[0] + "</color></size>\n" + parts[parts.Length - 1],
                27f, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f - headingHeight), Vector2.one);
            heading.textWrappingMode = TextWrappingModes.NoWrap;
            heading.lineSpacing = -12f;
            UIKit.AutoSize(heading, 17f);
            if (!open) heading.color = UIStyle.Dim;

            RectTransform cells = UIKit.Rect(column, "Levels", Vector2.zero, new Vector2(1f, 1f - headingHeight));
            for (int row = 0; row < LevelsPerColumn && first + row < LevelCatalog.Count; row++)
            {
                AddLevel(cells, template, first + row, row, unlocked);
            }
        }
    }

    // cleared levels are quiet, the next one is the red one, locked ones are only a number
    void AddLevel(RectTransform parent, TMP_Text template, int index, int row, int unlockedLevel)
    {
        LevelDefinition level = LevelCatalog.Get(index);
        bool unlocked = index <= unlockedLevel, next = index == unlockedLevel;
        bool boss = level.objective == LevelObjective.Boss;

        Button button = UIStyle.NewButton(parent, template, string.Empty, UIStyle.Steel, 20f, () => Select(index));
        button.name = "Level " + (index + 1);
        RectTransform rect = (RectTransform)button.transform;
        UIKit.PlaceInGrid(rect, row, 1, LevelsPerColumn, 1f, 14f);
        if (next) UIStyle.Primary(button, UIStyle.Blood);
        button.interactable = unlocked;

        TMP_Text number = UIKit.Heading(rect, template, (index + 1).ToString(), 44f, TextAlignmentOptions.MidlineLeft, new Vector2(0.07f, 0.5f), new Vector2(0.5f, 0.98f));
        if (boss)
        {
            // a skull marks the levels that end a chapter
            Color skull = !unlocked ? UIStyle.Line : next ? Color.white : UIStyle.Gold;
            UIKit.Picture(rect, UIStyle.Icon("Nest"), new Vector2(0.68f, 0.56f), new Vector2(0.95f, 0.92f), skull);
        }
        if (!unlocked)
        {
            number.color = new Color(UIStyle.Bone.r, UIStyle.Bone.g, UIStyle.Bone.b, 0.34f);
            TMP_Text locked = UIKit.Text(rect, template, "Locked", 21f, TextAlignmentOptions.MidlineLeft, new Vector2(0.07f, 0.08f), new Vector2(0.95f, 0.36f));
            locked.color = number.color;
            return;
        }

        TMP_Text title = UIKit.Text(rect, template, level.title, 26f, TextAlignmentOptions.MidlineLeft, new Vector2(0.07f, 0.3f), new Vector2(0.96f, 0.54f));
        title.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(title, 16f);
        string objective = level.objective == LevelObjective.Survive ? "Survive" : boss ? "Boss" : "Eliminate";
        int best = GameProgress.LevelBest(index);
        TMP_Text detail = UIKit.Text(rect, template, best > 0 ? "Best " + best.ToString("N0") : objective, 21f,
            TextAlignmentOptions.MidlineLeft, new Vector2(0.07f, 0.07f), new Vector2(0.58f, 0.31f));
        detail.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(detail, 15f);
        detail.color = next ? new Color(1f, 1f, 1f, 0.85f) : UIStyle.Dim;

        int stars = LevelStars.Count(index);
        for (int i = 0; i < LevelStars.PerLevel; i++)
        {
            float left = 0.6f + i * 0.125f;
            UIKit.Picture(rect, UIStyle.Star, new Vector2(left, 0.07f), new Vector2(left + 0.12f, 0.33f), i < stars ? UIStyle.Gold : new Color(1f, 1f, 1f, next ? 0.3f : 0.14f));
        }
    }

    void Select(int index)
    {
        GameAudio.Play(GameAudio.Pickup, 0.6f);
        Action<int> callback = onSelect;
        Destroy(gameObject);
        callback?.Invoke(index);
    }

    void Close()
    {
        GameAudio.Play(GameAudio.DryFire, 0.6f, 1.1f);
        Action callback = onClosed;
        Destroy(gameObject);
        callback?.Invoke();
    }
}

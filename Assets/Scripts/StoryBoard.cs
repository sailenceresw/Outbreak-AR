using UnityEngine;
using UnityEngine.UI;
using TMPro;

// "Your story": the people in it and what became of them because of the player, the endings found so far, and
// the way to every scene already seen.
public class StoryBoard : MonoBehaviour
{
    const float Split = 0.62f;

    static StoryBoard open;

    public static void Show(Canvas canvas, TMP_Text template)
    {
        if (open != null) Destroy(open.gameObject);
        RectTransform root = UIKit.Screen(canvas, "StoryBoard");
        open = root.gameObject.AddComponent<StoryBoard>();
        RectTransform body = UIKit.Header(root, template, "YOUR STORY", open.Close, out TMP_Text status);
        status.text = StoryChoices.FoundCount + " / " + StoryChoices.EndingCount + " endings";
        open.BuildPeople(body, template);
        open.BuildEndings(body, template);
    }

    void BuildPeople(RectTransform body, TMP_Text template)
    {
        StoryChoices.Person[] people = StoryChoices.People(PlayerProfile.StoryName, GameProgress.UnlockedLevel);
        RectTransform area = UIKit.Rect(body, "People", Vector2.zero, new Vector2(Split, 1f));
        const int columns = 2;
        int rows = (people.Length + columns - 1) / columns;
        for (int i = 0; i < people.Length; i++)
        {
            bool changed = people[i].changed;
            RectTransform card = UIKit.Card(area, people[i].name, Vector2.zero, Vector2.one, UIStyle.PanelLight, changed ? UIStyle.Gold : UIStyle.Line);
            UIKit.PlaceInGrid(card, i, columns, rows, 1f, 12f);
            TMP_Text name = UIKit.Heading(card, template, people[i].name.ToUpper(), 36f, TextAlignmentOptions.MidlineLeft, new Vector2(0.06f, 0.6f), new Vector2(0.94f, 0.93f));
            name.textWrappingMode = TextWrappingModes.NoWrap;
            if (changed) name.color = UIStyle.Gold;
            UIKit.AutoSize(name, 20f);
            TMP_Text state = UIKit.Text(card, template, people[i].state, 26f, TextAlignmentOptions.TopLeft, new Vector2(0.06f, 0.08f), new Vector2(0.95f, 0.6f));
            UIKit.AutoSize(state, 17f);
        }

        // the last place in the grid
        Button scenes = UIStyle.NewButton(area, template, "WATCH SCENES", UIStyle.Steel, 30f, () => StoryPlayer.ShowJournal(template));
        UIKit.PlaceInGrid((RectTransform)scenes.transform, people.Length, columns, (people.Length + columns) / columns, 1f, 12f);
        UIStyle.AddIcon(scenes, "Story");
    }

    void BuildEndings(RectTransform body, TMP_Text template)
    {
        RectTransform card = UIKit.Card(body, "Endings", new Vector2(Split + 0.015f, 0f), Vector2.one, UIStyle.PanelLight, UIStyle.Line);
        UIKit.Heading(card, template, "ENDINGS", 36f, TextAlignmentOptions.MidlineLeft, new Vector2(0.06f, 0.87f), new Vector2(0.94f, 0.98f));
        for (int i = 0; i < StoryChoices.EndingCount; i++)
        {
            StoryEnding ending = (StoryEnding)i;
            bool found = StoryChoices.Found(ending);
            float top = 0.86f - i * 0.142f;
            TMP_Text name = UIKit.Text(card, template, found ? StoryChoices.Name(ending) : "Not found yet", 29f, TextAlignmentOptions.BottomLeft,
                new Vector2(0.06f, top - 0.07f), new Vector2(0.95f, top));
            name.color = found ? UIStyle.Gold : UIStyle.Bone;
            UIKit.AutoSize(name, 18f);
            TMP_Text hint = UIKit.Text(card, template, found ? "Found" : StoryChoices.Hint(ending), 23f, TextAlignmentOptions.TopLeft,
                new Vector2(0.06f, top - 0.125f), new Vector2(0.95f, top - 0.07f));
            hint.color = UIStyle.Dim;
            UIKit.AutoSize(hint, 15f);
        }
        TMP_Text note = UIKit.Text(card, template, "Clear a level again to choose differently.", 22f, TextAlignmentOptions.Left, new Vector2(0.06f, 0.02f), new Vector2(0.95f, 0.12f));
        note.color = UIStyle.Dim;
        UIKit.AutoSize(note, 15f);
    }

    void Update()
    {
        if (!StoryPlayer.Playing && PauseMenu.BackPressed()) Close();
    }

    void Close()
    {
        GameAudio.Play(GameAudio.DryFire, 0.6f, 1.2f);
        Destroy(gameObject);
    }
}

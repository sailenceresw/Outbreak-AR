using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Asks once, after the first level, whether the game may report how it went. Both answers are the same size and
// colour, and the settings can change it later.
public class ShareDataPrompt : MonoBehaviour
{
    public static void Show(Canvas canvas, TMP_Text template, Action done)
    {
        RectTransform root = UIKit.Screen(canvas, "ShareData");
        root.gameObject.AddComponent<ShareDataPrompt>();
        RectTransform card = UIKit.Card(root, "Card", new Vector2(0.16f, 0.14f), new Vector2(0.84f, 0.86f), UIStyle.PanelLight, UIStyle.Line);
        UIStyle.AddTick(card, UIStyle.Gold);
        TMP_Text title = UIKit.Heading(card, template, "HELP FIX THE GAME?", 52f, TextAlignmentOptions.Center, new Vector2(0.05f, 0.78f), new Vector2(0.95f, 0.94f));
        UIKit.AutoSize(title, 28f);
        TMP_Text words = UIKit.Text(card, template,
            "Outbreak can report crashes, how smoothly it runs and which levels you reach.\n\n" +
            "<color=#B0A99D>Never your name, your camera picture, your room or where you are. You can change this in the settings.</color>",
            32f, TextAlignmentOptions.Center, new Vector2(0.07f, 0.3f), new Vector2(0.93f, 0.76f));
        UIKit.AutoSize(words, 18f);
        AddAnswer(root, card, template, "NO THANKS", 0.06f, false, done);
        AddAnswer(root, card, template, "YES, REPORT", 0.51f, true, done);
    }

    static void AddAnswer(RectTransform root, RectTransform card, TMP_Text template, string label, float left, bool answer, Action done)
    {
        Button button = UIStyle.NewButton(card, template, label, UIStyle.Steel, 34f, () =>
        {
            Track.Allow(answer);
            Destroy(root.gameObject);
            done();
        });
        UIKit.Stretch((RectTransform)button.transform, new Vector2(left, 0.07f), new Vector2(left + 0.43f, 0.25f));
    }
}

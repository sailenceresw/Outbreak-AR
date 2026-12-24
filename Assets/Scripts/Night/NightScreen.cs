using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Everything drawn over the room during a night: one line of words at a time, two answers when a question is
// asked, and black. No score, no health, no map.
public class NightScreen : MonoBehaviour
{
    TMP_Text template, words, note, title;
    Image black, held;
    GameObject answers, leaveButton;
    Image clock;
    float wordsUntil, blackTarget;
    // how fast the black comes and goes
    float blackSpeed = 1f;

    public bool Tapped { get; private set; }
    public bool Black => black.color.a >= 0.99f;

    public static NightScreen Create(TMP_Text template, Action onLeave)
    {
        RectTransform root = UIKit.Rect(template.canvas.rootCanvas.transform, "Night", Vector2.zero, Vector2.one);
        root.SetAsLastSibling();
        NightScreen screen = root.gameObject.AddComponent<NightScreen>();
        screen.Build(root, template, onLeave);
        return screen;
    }

    void Build(RectTransform root, TMP_Text from, Action onLeave)
    {
        template = from;
        // the whole screen can be tapped, for marking the door and moving on
        Image touch = UIKit.Fill(UIKit.Rect(root, "Touch", Vector2.zero, Vector2.one).gameObject, Color.clear);
        Button tap = touch.gameObject.AddComponent<Button>();
        tap.transition = Selectable.Transition.None;
        tap.onClick.AddListener(() => Tapped = true);

        black = UIKit.Fill(UIKit.Rect(root, "Black", Vector2.zero, Vector2.one).gameObject, Color.black);
        black.raycastTarget = false;

        // how still the player is: a thin line that closes in from both sides as they hold their breath
        RectTransform line = UIKit.Rect(root, "Still", new Vector2(0.3f, 0.14f), new Vector2(0.7f, 0.147f));
        held = UIKit.Fill(line.gameObject, UIStyle.Bone);
        held.raycastTarget = false;
        held.enabled = false;

        title = UIKit.Heading(root, from, string.Empty, 84f, TextAlignmentOptions.Center, new Vector2(0.05f, 0.5f), new Vector2(0.95f, 0.72f));
        words = UIKit.Text(root, from, string.Empty, 40f, TextAlignmentOptions.Center, new Vector2(0.12f, 0.17f), new Vector2(0.88f, 0.34f));
        UIKit.AutoSize(words, 24f);
        note = UIKit.Text(root, from, string.Empty, 27f, TextAlignmentOptions.Center, new Vector2(0.15f, 0.36f), new Vector2(0.85f, 0.5f));
        note.color = UIStyle.Dim;

        Button leave = UIStyle.NewButton(root, from, "LEAVE", UIStyle.Steel, 22f, onLeave);
        leaveButton = leave.gameObject;
        UIKit.Stretch((RectTransform)leave.transform, new Vector2(0.87f, 0.9f), new Vector2(0.965f, 0.97f));
    }

    void Update()
    {
        float alpha = Mathf.MoveTowards(black.color.a, blackTarget, Time.unscaledDeltaTime * blackSpeed);
        black.color = new Color(0f, 0f, 0f, alpha);
        float shown = Time.unscaledTime < wordsUntil ? 1f : 0f;
        words.alpha = Mathf.MoveTowards(words.alpha, shown, Time.unscaledDeltaTime * 3f);
    }

    void LateUpdate()
    {
        Tapped = false;
    }

    // speaker empty: the player's own thoughts
    public void Say(string speaker, string line, float seconds)
    {
        words.text = speaker.Length == 0 ? "<i>" + line + "</i>" : "<size=62%><color=#FFB540>" + speaker + "</color></size>\n" + line;
        wordsUntil = Time.unscaledTime + seconds;
    }

    public void Card(string heading, string under)
    {
        title.text = heading;
        note.text = under;
    }

    public void FadeTo(bool toBlack, float seconds)
    {
        blackTarget = toBlack ? 1f : 0f;
        blackSpeed = 1f / Mathf.Max(seconds, 0.01f);
    }

    // 0 hides it, 1 is a whole breath held
    public void ShowStillness(float amount)
    {
        held.enabled = amount > 0f;
        held.rectTransform.localScale = new Vector3(Mathf.Clamp01(amount), 1f, 1f);
    }

    // two answers and, when there is one, a clock running down under them
    public void Ask(string first, string second, bool timed, Action<bool> picked)
    {
        RectTransform row = UIKit.Rect(transform, "Answers", new Vector2(0.06f, 0.04f), new Vector2(0.94f, 0.16f));
        answers = row.gameObject;
        Answer(row, first, 0f, () => picked(true));
        Answer(row, second, 0.51f, () => picked(false));
        clock = timed ? UIKit.Bar(row, new Vector2(0f, -0.14f), new Vector2(1f, -0.08f), UIStyle.Blood) : null;
    }

    void Answer(RectTransform row, string label, float left, Action picked)
    {
        Button button = UIStyle.NewButton(row, template, label, UIStyle.Gold, 38f, () =>
        {
            EndQuestion();
            picked();
        });
        UIKit.Stretch((RectTransform)button.transform, new Vector2(left, 0f), new Vector2(left + 0.49f, 1f));
    }

    // the phone ringing in the player's hand, and one way to make it stop
    public void Ringing(string who, Action decline)
    {
        RectTransform row = UIKit.Rect(transform, "Call", new Vector2(0.28f, 0.04f), new Vector2(0.72f, 0.16f));
        answers = row.gameObject;
        Button button = UIStyle.NewButton(row, template, "DECLINE " + who, UIStyle.Blood, 36f, () =>
        {
            EndQuestion();
            decline();
        });
        UIStyle.Primary(button, UIStyle.Blood);
        UIKit.Stretch((RectTransform)button.transform, Vector2.zero, Vector2.one);
        clock = UIKit.Bar(row, new Vector2(0f, -0.14f), new Vector2(1f, -0.08f), UIStyle.Blood);
    }

    public void SetClock(float left)
    {
        if (clock != null) clock.fillAmount = left;
    }

    public void EndQuestion()
    {
        if (answers != null) Destroy(answers);
        answers = null;
        clock = null;
    }

    // the end of the night, with a way to pass it on and a way out
    public void End(string share, Action onDone)
    {
        leaveButton.SetActive(false);
        RectTransform row = UIKit.Rect(transform, "End", new Vector2(0.2f, 0.06f), new Vector2(0.8f, 0.18f));
        Button tell = UIStyle.NewButton(row, template, "DARE A FRIEND", UIStyle.Steel, 32f, () => ShareChallenge.Send(share));
        UIKit.Stretch((RectTransform)tell.transform, Vector2.zero, new Vector2(0.49f, 1f));
        Button done = UIStyle.NewButton(row, template, "CONTINUE", UIStyle.Blood, 36f, onDone);
        UIStyle.Primary(done, UIStyle.Blood);
        UIKit.Stretch((RectTransform)done.transform, new Vector2(0.51f, 0f), Vector2.one);
    }
}

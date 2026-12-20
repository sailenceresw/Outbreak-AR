using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// A full-screen page of story that stays up until the player taps on: before a level, the radio
// message after it, and the journal opened from home.
public class StoryCard : MonoBehaviour
{
    const float LettersPerSecond = 45f;

    TMP_Text body;
    Action onNext;
    Action onClose;
    float shown;

    // onClose adds a CLOSE button beside the main one (the journal); without it the only way is on
    public static StoryCard Show(Canvas canvas, TMP_Text template, string header, string title, string text,
        string button, Action onNext, Action onClose = null)
    {
        GameObject panel = new GameObject("StoryCard", typeof(RectTransform));
        RectTransform root = panel.GetComponent<RectTransform>();
        root.SetParent(canvas.transform, false);
        Stretch(root, Vector2.zero, Vector2.one);
        root.SetAsLastSibling();

        Image dim = panel.AddComponent<Image>();
        dim.sprite = GameFX.WhiteSprite;
        dim.color = new Color(0.02f, 0.02f, 0.02f, 1f);

        StoryCard card = panel.AddComponent<StoryCard>();
        card.onNext = onNext;
        card.onClose = onClose;

        TMP_Text headerText = NewText(template, root, header.ToUpper(), 22f, UIStyle.Gold, new Vector2(0.06f, 0.8f), new Vector2(0.94f, 0.85f));
        headerText.characterSpacing = 4f;
        NewText(template, root, title.ToUpper(), 42f, UIStyle.Blood, new Vector2(0.06f, 0.69f), new Vector2(0.94f, 0.8f));
        card.body = NewText(template, root, text, 30f, Color.white, new Vector2(0.09f, 0.26f), new Vector2(0.91f, 0.67f));
        card.body.lineSpacing = 12f;
        card.body.maxVisibleCharacters = 0;

        bool both = onClose != null;
        Button next = UIStyle.NewButton(root, template, button, UIStyle.Toxic, 28f, card.Next);
        Stretch((RectTransform)next.transform, new Vector2(both ? 0.52f : 0.2f, 0.1f), new Vector2(both ? 0.92f : 0.8f, 0.18f));
        if (both)
        {
            Button close = UIStyle.NewButton(root, template, "CLOSE", UIStyle.Steel, 28f, card.Close);
            Stretch((RectTransform)close.transform, new Vector2(0.08f, 0.1f), new Vector2(0.48f, 0.18f));
        }
        return card;
    }

    // ---------- Journal ----------

    // every story page reached so far, from the first; a cleared level also has its radio message
    public static void ShowJournal(Canvas canvas, TMP_Text template, int page = 0)
    {
        int level = page / 2;
        bool isOutro = page % 2 == 1;
        int lastPage = LastJournalPage;
        if (page > lastPage) return;

        LevelDefinition definition = LevelCatalog.Get(level);
        bool hasMore = page < lastPage;
        Show(canvas, template, definition.chapter,
            isOutro ? "Radio message" : (level + 1) + ". " + definition.title,
            isOutro ? definition.outro : definition.story,
            hasMore ? "NEXT" : "DONE",
            () => { if (hasMore) ShowJournal(canvas, template, page + 1); },
            () => { });
    }

    // the story of the newest unlocked level; its radio message waits until it's cleared
    static int LastJournalPage => Mathf.Min(GameProgress.UnlockedLevel, LevelCatalog.Count - 1) * 2;

    // ---------- Page ----------

    void Update()
    {
        shown += Time.unscaledDeltaTime * LettersPerSecond;
        body.maxVisibleCharacters = Mathf.FloorToInt(shown);
        if (onClose != null && PauseMenu.BackPressed()) Close();
    }

    void Next()
    {
        // the first tap finishes the text, the next one moves on
        if (shown < body.textInfo.characterCount)
        {
            shown = body.textInfo.characterCount;
            return;
        }
        Finish(onNext);
    }

    void Close()
    {
        Finish(onClose);
    }

    void Finish(Action callback)
    {
        GameAudio.Play(GameAudio.Pickup, 0.5f, 0.9f);
        Destroy(gameObject);
        callback?.Invoke();
    }

    static TMP_Text NewText(TMP_Text template, RectTransform parent, string value, float size, Color color, Vector2 min, Vector2 max)
    {
        TMP_Text text = Instantiate(template, parent, false);
        text.name = "Label";
        foreach (Transform child in text.transform) Destroy(child.gameObject);
        Stretch(text.rectTransform, min, max);
        text.text = value;
        text.fontSize = size;
        // long pages shrink to fit instead of running into the buttons
        text.enableAutoSizing = true;
        text.fontSizeMin = 16f;
        text.fontSizeMax = size;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.richText = true;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        return text;
    }

    static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}

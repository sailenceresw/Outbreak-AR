using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// The banner that slides down from the top when an achievement unlocks, over any screen.
// Several unlocking together queue up and show one after another.
public class AchievementToast : MonoBehaviour
{
    static AchievementToast instance;
    readonly Queue<Achievement> queue = new Queue<Achievement>();
    Canvas canvas;
    TMP_Text template;
    bool showing;

    // hooks the banner to achievements; call once per scene with the canvas and a text to copy the font from
    public static void Attach(Canvas canvas, TMP_Text template)
    {
        if (instance != null) Destroy(instance.gameObject);
        GameObject go = new GameObject("AchievementToast");
        instance = go.AddComponent<AchievementToast>();
        instance.canvas = canvas;
        instance.template = template;
        Achievements.Unlocked += instance.Enqueue;
    }

    void OnDestroy()
    {
        Achievements.Unlocked -= Enqueue;
        if (instance == this) instance = null;
    }

    void Enqueue(Achievement achievement)
    {
        queue.Enqueue(achievement);
        if (!showing) StartCoroutine(ShowQueue());
    }

    IEnumerator ShowQueue()
    {
        showing = true;
        while (queue.Count > 0)
        {
            yield return Show(queue.Dequeue());
        }
        showing = false;
    }

    IEnumerator Show(Achievement achievement)
    {
        if (canvas == null || template == null) yield break;

        GameObject go = new GameObject("Toast", typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(canvas.transform, false);
        rect.SetAsLastSibling();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(680f, 128f);
        UIStyle.AddPanel(go, UIStyle.Panel).raycastTarget = false;
        UIStyle.AddRim(rect, UIStyle.Gold);

        UIKit.Picture(rect, UIStyle.Icon("Achievements"), new Vector2(0.03f, 0.14f), new Vector2(0.17f, 0.86f), UIStyle.Gold);
        Label(rect, "Achievement unlocked", 22f, new Vector2(0.2f, 0.66f), new Vector2(0.97f, 0.93f), UIStyle.Gold);
        Label(rect, achievement.name, 38f, new Vector2(0.2f, 0.32f), new Vector2(0.97f, 0.7f), UIStyle.Bone);
        Label(rect, achievement.description + "   <color=#FFB540>" + Achievements.RewardLabel(achievement) + "</color>", 22f,
            new Vector2(0.2f, 0.07f), new Vector2(0.97f, 0.34f), UIStyle.Dim);

        GameAudio.Play(GameAudio.Fanfare, 0.8f, 1.2f);

        // slide down, hold, slide back up; on real time so a hit-stop or pause doesn't stall it
        float hidden = 170f, shown = -24f;
        for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
        {
            rect.anchoredPosition = new Vector2(0f, Mathf.Lerp(hidden, shown, Mathf.SmoothStep(0f, 1f, t / 0.35f)));
            yield return null;
        }
        rect.anchoredPosition = new Vector2(0f, shown);
        yield return new WaitForSecondsRealtime(3f);
        for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
        {
            rect.anchoredPosition = new Vector2(0f, Mathf.Lerp(shown, hidden, Mathf.SmoothStep(0f, 1f, t / 0.35f)));
            yield return null;
        }
        Destroy(go);
    }

    void Label(RectTransform parent, string value, float size, Vector2 min, Vector2 max, Color color)
    {
        TMP_Text text = UIKit.Text(parent, template, value, size, TextAlignmentOptions.MidlineLeft, min, max);
        text.color = color;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(text, 15f);
    }
}

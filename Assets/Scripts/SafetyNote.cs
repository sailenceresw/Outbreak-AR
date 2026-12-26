using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Before the first scan each time the game is opened: look round the real room, because soon it won't look like one.
// It waits for a tap, and the scan waits for it.
public class SafetyNote : MonoBehaviour
{
    // over the scan screen and the fight's buttons, under story scenes and pop-ups
    const int Order = 30;
    static bool shown;

    public static bool IsOpen { get; private set; }

    public static void ShowOnce(TMP_Text template)
    {
        if (shown || template == null) return;
        shown = true;
        GameObject holder = new GameObject("SafetyNote", typeof(RectTransform));
        Canvas canvas = holder.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = Order;
        CanvasScaler scaler = holder.AddComponent<CanvasScaler>();
        ScreenLayout.Apply(scaler);
        holder.AddComponent<GraphicRaycaster>();
        holder.AddComponent<SafetyNote>().Build((RectTransform)holder.transform, template);
    }

    void OnEnable() => IsOpen = true;
    void OnDisable() => IsOpen = false;

    void Build(RectTransform root, TMP_Text template)
    {
        // see-through, so the room can be looked at while reading, and solid to touches
        RectTransform shade = UIKit.Rect(root, "Shade", Vector2.zero, Vector2.one);
        UIKit.Fill(shade.gameObject, new Color(0f, 0f, 0f, 0.72f)).raycastTarget = true;

        TMP_Text title = UIKit.Heading(shade, template, "LOOK ROUND YOUR REAL ROOM", 54f, TextAlignmentOptions.Center,
            new Vector2(0.08f, 0.74f), new Vector2(0.92f, 0.92f));
        title.color = UIStyle.Gold;
        UIKit.AutoSize(title, 32f);
        TMP_Text body = UIKit.Text(shade, template,
            "Your room is about to turn. Real furniture, stairs and people will be harder to see.\n\n" +
            "Clear the floor. Stay off roads and stairs, and away from water.\n" +
            "Look up from the phone before you walk. Keep children and pets clear.",
            32f, TextAlignmentOptions.Center, new Vector2(0.1f, 0.34f), new Vector2(0.9f, 0.73f));
        UIKit.AutoSize(body, 20f);

        Button ready = UIStyle.NewButton(shade, template, "MY SPACE IS CLEAR", UIStyle.Toxic, 32f, () => Destroy(gameObject));
        RectTransform rect = (RectTransform)ready.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.2f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(460f, 96f);
        rect.anchoredPosition = Vector2.zero;
    }
}

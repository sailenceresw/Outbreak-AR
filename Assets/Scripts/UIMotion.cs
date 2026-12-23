using UnityEngine;
using UnityEngine.EventSystems;

// A button that gives a little under the thumb and springs back, so a press is felt before anything loads.
public class UIPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    const float Down = 0.95f;
    float target = 1f;

    public void OnPointerDown(PointerEventData data) => target = Down;
    public void OnPointerUp(PointerEventData data) => target = 1f;
    public void OnPointerExit(PointerEventData data) => target = 1f;

    void OnDisable()
    {
        target = 1f;
        transform.localScale = Vector3.one;
    }

    void Update()
    {
        float scale = transform.localScale.x;
        if (scale == target) return;
        // real time, so buttons still answer while the game is paused
        transform.localScale = Vector3.one * Mathf.MoveTowards(scale, target, Time.unscaledDeltaTime * 0.9f);
    }
}

// A streak of light crossing its button now and then.
public class UISheen : MonoBehaviour
{
    const float Every = 4.5f, Seconds = 0.9f;

    public RectTransform streak;
    float age = Every - 1f;

    void Update()
    {
        age += Time.unscaledDeltaTime;
        if (age >= Every) age -= Every;
        Rect box = ((RectTransform)transform).rect;
        float width = box.height * 1.6f;
        streak.sizeDelta = new Vector2(width, box.height);
        float t = age / Seconds;
        streak.gameObject.SetActive(t < 1f);
        streak.anchoredPosition = new Vector2(Mathf.Lerp(-1f, 1f, t) * (box.width + width) * 0.5f, 0f);
    }
}

// Fades a whole screen in as it opens, while its contents rise a few units into place.
public class UIEnter : MonoBehaviour
{
    const float Seconds = 0.18f;
    const float Rise = 22f;

    // screens still moving; the editor's screen pictures wait for this to reach zero
    public static int Playing { get; private set; }

    CanvasGroup group;
    RectTransform content;
    float age;
    bool playing;

    // content is the part that moves; the background only fades
    public static void Play(GameObject screen, RectTransform content)
    {
        UIEnter enter = screen.AddComponent<UIEnter>();
        enter.content = content;
        enter.group = screen.GetComponent<CanvasGroup>();
        if (enter.group == null) enter.group = screen.AddComponent<CanvasGroup>();
        enter.Begin();
    }

    void OnEnable()
    {
        if (group != null) Begin();
    }

    void OnDisable()
    {
        End();
    }

    void Begin()
    {
        if (!playing) Playing++;
        playing = true;
        age = 0f;
        Pose(0f);
    }

    void Update()
    {
        if (!playing) return;
        // a slow frame while the screen loads must not skip the whole move
        age += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (age >= Seconds) End();
        else Pose(age / Seconds);
    }

    void End()
    {
        if (!playing) return;
        playing = false;
        Playing--;
        Pose(1f);
    }

    void Pose(float t)
    {
        // quick at first, settling at the end
        float eased = 1f - (1f - t) * (1f - t);
        group.alpha = eased;
        if (content != null) content.anchoredPosition = new Vector2(0f, -Rise * (1f - eased));
    }
}

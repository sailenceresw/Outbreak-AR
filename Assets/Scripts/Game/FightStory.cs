using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The story carries on during a fight, not only between levels. As the fight goes on, Mira, Asha and the
// others talk over the radio (English subtitles at the top of the screen), and in some levels a story item
// turns up on the floor: Ramesh's keycard, an acid specimen, a page of Dinesh's diary. Picking it up moves
// the story on. Campaign levels only; map sites and endless waves have none.
public class FightStory : GameSystem
{
    const float LineSeconds = 5.5f;
    // two lines never come closer together than this, so each can be read
    const float Gap = 7f;
    const float ReminderSeconds = 15f;
    const int ItemScore = 250;

    RadioBeat[] beats;
    int next;
    float nextAllowed;
    readonly Queue<KeyValuePair<string, string>> waiting = new Queue<KeyValuePair<string, string>>();

    StoryItem activeItem;
    RadioBeat activeBeat;
    float remindAt;

    RectTransform panel;
    CanvasGroup fade;
    TMP_Text text;
    float showUntil;

    protected override void OnBind()
    {
        Flow.LevelStarted += OnLevelStarted;
        Flow.StateChanged += state =>
        {
            if (state == GameControllerScript.GameState.Playing || Flow.Interlude) return;
            beats = null;
            waiting.Clear();
            if (activeItem != null) Destroy(activeItem.gameObject);
            activeItem = null;
            if (fade != null) fade.alpha = 0f;
        };
    }

    void OnLevelStarted()
    {
        beats = null;
        next = 0;
        waiting.Clear();
        LevelDefinition level = Flow.Level;
        if (level == null || Flow.Encounter != null) return;
        if (level.objective == LevelObjective.Endless || level.objective == LevelObjective.Hunt) return;
        beats = StoryChoices.Beats(Flow.CurrentLevelIndex, FightLines.ForLevel(Flow.CurrentLevelIndex));
        // the first line waits a moment, so it doesn't land on top of the level banner
        nextAllowed = Time.time + 4f;
        if (Flow.CurrentLevelIndex == 0) Say("MIRA", FightLines.FirstCall);
    }

    void Update()
    {
        if (fade != null)
        {
            float target = Time.time < showUntil ? 1f : 0f;
            fade.alpha = Mathf.MoveTowards(fade.alpha, target, Time.unscaledDeltaTime * 4f);
        }
        // nobody calls before the opening scene has said who they are
        if (beats == null || !Flow.IsPlaying || Flow.FirstTaste) return;

        float progress = Flow.Progress;
        if (next < beats.Length && progress >= beats[next].at)
        {
            RadioBeat beat = beats[next++];
            Say(beat.speaker, beat.line);
            if (!string.IsNullOrEmpty(beat.item)) DropItem(beat);
        }

        if (activeItem != null && Time.time >= remindAt)
        {
            remindAt = Time.time + ReminderSeconds;
            Say(activeBeat.speaker, "The " + StoryItem.Name(activeBeat.item).ToLower() + "! It's glowing on the floor. Walk to it or shoot it.");
        }

        if (waiting.Count > 0 && Time.time >= nextAllowed)
        {
            KeyValuePair<string, string> line = waiting.Dequeue();
            Show(line.Key, line.Value);
        }
    }

    void Say(string speaker, string line)
    {
        waiting.Enqueue(new KeyValuePair<string, string>(speaker, line));
    }

    // ahead of anything still waiting: it can't wait
    public void SayNow(string speaker, string line)
    {
        waiting.Clear();
        Show(speaker, line);
    }

    // something about what just happened; dropped if the story has more to say, because it won't be true later
    public bool TrySay(string speaker, string line)
    {
        if (!Flow.IsPlaying || waiting.Count > 0 || Time.time < nextAllowed) return false;
        Show(speaker, line);
        return true;
    }

    void DropItem(RadioBeat beat)
    {
        if (activeItem != null) Destroy(activeItem.gameObject);
        Vector3 spot = SupplyDrop.FindSpot(MainCamera.transform, out Vector3 facing);
        activeItem = StoryItem.Spawn(beat.item, spot, facing, Collected);
        activeBeat = beat;
        remindAt = Time.time + ReminderSeconds + Gap;
    }

    public void Collected(StoryItem item)
    {
        if (item != activeItem) return;
        activeItem = null;
        GameAudio.Play(GameAudio.PowerUp, 0.7f);
        Flow.AddScore(ItemScore);
        StoryItem.MarkFound(item.key);
        MissionSystem.Report(MissionType.CollectPickups);
        ShowMessage(StoryItem.Name(item.key).ToUpper() + " FOUND  +" + ItemScore, 2f, UIStyle.Gold);
        // what they say about it comes straight away, ahead of anything still waiting
        nextAllowed = Time.time + 1.2f;
        Queue<KeyValuePair<string, string>> rest = new Queue<KeyValuePair<string, string>>(waiting);
        waiting.Clear();
        waiting.Enqueue(new KeyValuePair<string, string>(activeBeat.foundSpeaker, activeBeat.foundLine));
        foreach (KeyValuePair<string, string> line in rest) waiting.Enqueue(line);
    }

    static Color SpeakerColor(string speaker)
    {
        switch (speaker)
        {
            case "MIRA": return new Color(1f, 0.55f, 0.75f);
            case "ASHA": return new Color(0.4f, 0.9f, 1f);
            case "SURAJ": return new Color(1f, 0.7f, 0.3f);
            case "KAMALA": return new Color(0.75f, 0.9f, 0.6f);
            case "DINESH": return new Color(0.95f, 0.9f, 0.6f);
            default: return new Color(1f, 0.4f, 0.35f);
        }
    }

    void Show(string speaker, string line)
    {
        if (!BuildPanel()) return;
        nextAllowed = Time.time + Gap;
        showUntil = Time.time + LineSeconds;
        string who = speaker == "BROADCAST" ? "EMERGENCY BROADCAST" : speaker == "DINESH" ? "DINESH'S DIARY"
            // she's in the next room, not on the radio
            : speaker == "KAMALA" || Game.Partner.IsHere(speaker) ? speaker : speaker + "  (RADIO)";
        text.text = "<color=#" + ColorUtility.ToHtmlStringRGB(SpeakerColor(speaker)) + "><size=19><b>" + who + "</b></size></color>\n" + line;
        GameAudio.Play(GameAudio.Radio, 0.55f);
    }

    // a dark strip near the top of the screen, clear of the crosshair and both thumbs
    bool BuildPanel()
    {
        if (panel != null) return true;
        TMP_Text template = Game.playerHealthText;
        if (template == null) return false;
        Canvas canvas = template.canvas.rootCanvas;

        GameObject strip = new GameObject("Radio", typeof(RectTransform));
        panel = (RectTransform)strip.transform;
        panel.SetParent(canvas.transform, false);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 1f);
        panel.pivot = new Vector2(0.5f, 1f);
        // below the boss bar and the HEADSHOT call-outs, above the crosshair
        panel.anchoredPosition = new Vector2(0f, -196f);
        panel.sizeDelta = new Vector2(820f, 84f);
        Image back = strip.AddComponent<Image>();
        back.sprite = UIStyle.Rounded;
        back.type = Image.Type.Sliced;
        back.color = new Color(0.02f, 0.03f, 0.03f, 0.72f);
        back.raycastTarget = false;
        fade = strip.AddComponent<CanvasGroup>();
        fade.alpha = 0f;
        fade.blocksRaycasts = false;
        fade.interactable = false;

        text = Instantiate(template, panel, false);
        foreach (Transform child in text.transform) Destroy(child.gameObject);
        text.gameObject.SetActive(true);
        text.name = "Radio Line";
        RectTransform rect = text.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(20f, 6f);
        rect.offsetMax = new Vector2(-20f, -6f);
        text.enableAutoSizing = true;
        text.fontSizeMin = 16f;
        text.fontSizeMax = 24f;
        text.richText = true;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;
        return true;
    }
}

// A story item lying on the floor during a fight. Walk up to it or shoot it to pick it up.
public class StoryItem : MonoBehaviour
{
    const float Scale = 2.2f;
    static readonly Color DefaultGlow = new Color(1f, 0.85f, 0.35f);

    public string key;
    public float collectDistance = 0.9f;
    // until then it has to be walked to, and shots at it do nothing
    public float ShotsCountFrom { get; set; }
    System.Action<StoryItem> onCollected;
    Color glow;
    Camera mainCamera;
    bool collected;

    public static string Name(string key) => FightLines.ItemName(key);

    static string FoundKey(string key) => "StoryItem_" + key;
    public static bool IsFound(string key) => PlayerPrefs.GetInt(FoundKey(key), 0) == 1;

    public static void MarkFound(string key)
    {
        PlayerPrefs.SetInt(FoundKey(key), 1);
        PlayerPrefs.Save();
    }

    public static StoryItem Spawn(string key, Vector3 floor, Vector3 facing, System.Action<StoryItem> onCollected, Color? color = null)
    {
        GameObject model = Resources.Load<GameObject>("StoryItems/" + key);
        GameObject root = new GameObject("Story " + key);
        root.transform.position = floor;
        root.transform.rotation = Quaternion.LookRotation(-facing) * Quaternion.Euler(0f, Random.Range(-30f, 30f), 0f);

        GameObject item = model != null ? Instantiate(model, root.transform) : GameFX.Solid(GameObject.CreatePrimitive(PrimitiveType.Cube));
        if (model == null)
        {
            item.transform.SetParent(root.transform, false);
            item.transform.localScale = Vector3.one * 0.12f;
        }
        else
        {
            item.transform.localPosition = Vector3.zero;
            item.transform.localRotation = model.transform.localRotation;
            item.transform.localScale = model.transform.localScale * Scale;
        }
        foreach (Collider old in item.GetComponentsInChildren<Collider>()) Destroy(old);

        Bounds bounds = new Bounds(floor, Vector3.zero);
        bool first = true;
        foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>())
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (first) bounds = renderer.bounds;
            else bounds.Encapsulate(renderer.bounds);
            first = false;
        }
        // flat on the floor, whatever the model's pivot
        float lift = floor.y - bounds.min.y;
        item.transform.position += Vector3.up * lift;
        bounds.center += Vector3.up * lift;

        // a generous trigger, as these are small: shots find it, zombies walk through it
        BoxCollider box = root.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = root.transform.InverseTransformPoint(bounds.center) + Vector3.up * 0.1f;
        Vector3 size = root.transform.InverseTransformVector(bounds.size);
        box.size = new Vector3(Mathf.Max(Mathf.Abs(size.x) * 1.6f, 0.3f), Mathf.Max(Mathf.Abs(size.y) * 1.6f, 0.35f), Mathf.Max(Mathf.Abs(size.z) * 1.6f, 0.3f));
        Rigidbody body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        Color glow = color ?? DefaultGlow;
        GameFX.Aura(root.transform, glow);
        GameFX.Sparkle(floor + Vector3.up * 0.2f, glow);
        root.AddComponent<FloorSnap>();

        StoryItem pickup = root.AddComponent<StoryItem>();
        pickup.key = key;
        pickup.onCollected = onCollected;
        pickup.glow = glow;
        return pickup;
    }

    void Start()
    {
        mainCamera = Camera.main;
    }

    void Update()
    {
        if (mainCamera == null) return;
        Vector3 offset = mainCamera.transform.position - transform.position;
        offset.y = 0f;
        if (offset.magnitude <= collectDistance) Take();
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Bullet"))
        {
            Destroy(other.gameObject);
            Collect();
        }
    }

    // shot
    public void Collect()
    {
        if (Time.time >= ShotsCountFrom) Take();
    }

    void Take()
    {
        GameControllerScript game = GameControllerScript.Instance;
        if (collected || game == null || !game.IsPlaying) return;
        collected = true;
        GameFX.Sparkle(transform.position + Vector3.up * 0.15f, glow);
        onCollected?.Invoke(this);
        Destroy(gameObject);
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using TMPro;

// Plays one story scene over the whole screen: the 3D stage, the subtitles, and the ways on. A line stays
// until it's been read or the player taps; the last one waits for the button.
public class StoryPlayer : MonoBehaviour
{
    const float LettersPerSecond = 32f;
    const float FadeSeconds = 0.45f;

    StoryScene scene;
    StoryStage stage;
    Action onNext, onClose;
    int line = -1;
    float shown, waited;
    float fade = 1f;
    bool leaving;
    Action leaveTo;

    CanvasGroup titles;
    TMP_Text nameText, words;
    Image black;
    GameObject nextButton, skipButton;
    readonly List<Canvas> hidden = new List<Canvas>();
    Camera arCamera;
    int arCullingMask;
    bool arPostProcessing;

    // onClose adds a CLOSE button beside the main one, for the journal
    public static StoryPlayer Show(TMP_Text template, StoryScene scene, string header, string title, string button,
        Action onNext, Action onClose = null)
    {
        GameObject root = new GameObject("StoryPlayer", typeof(RectTransform));
        StoryPlayer player = root.AddComponent<StoryPlayer>();
        player.scene = scene;
        player.onNext = onNext;
        player.onClose = onClose;
        player.HideGame();
        player.stage = StoryStage.Create(scene);
        player.BuildScreen(template, header, title, button);
        return player;
    }

    // ---------- Journal ----------

    // every scene reached so far, from the first; a cleared level also has its closing one
    public static void ShowJournal(TMP_Text template, int page = 0)
    {
        // the closing scene of the newest unlocked level waits until it's cleared
        int last = Mathf.Min(GameProgress.UnlockedLevel, LevelCatalog.Count - 1) * 2;
        int level = page / 2;
        StoryScene scene = page % 2 == 0 ? StoryScript.Opening(level) : StoryScript.Closing(level);
        LevelDefinition definition = LevelCatalog.Get(level);
        bool more = page < last;
        Show(template, scene, definition.chapter, (level + 1) + ". " + definition.title, more ? "NEXT" : "DONE",
            () => { if (more) ShowJournal(template, page + 1); }, () => { });
    }

    // ---------- Screen ----------

    // the fight's buttons and the camera picture make way until the scene is over
    void HideGame()
    {
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
        {
            if (!canvas.isRootCanvas || !canvas.enabled || canvas.renderMode == RenderMode.WorldSpace) continue;
            if (canvas.GetComponent<StoryPlayer>() != null) continue;
            canvas.enabled = false;
            hidden.Add(canvas);
        }
        arCamera = Camera.main;
        if (arCamera == null) return;
        arCullingMask = arCamera.cullingMask;
        arCamera.cullingMask = 0;
        UniversalAdditionalCameraData data = arCamera.GetUniversalAdditionalCameraData();
        arPostProcessing = data.renderPostProcessing;
        data.renderPostProcessing = false;
    }

    void BuildScreen(TMP_Text template, string header, string title, string button)
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        // the same units as the game's own canvas
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(800f, 600f);
        scaler.matchWidthOrHeight = 0f;
        gameObject.AddComponent<GraphicRaycaster>();
        RectTransform root = (RectTransform)transform;

        // the whole screen moves the story on
        Image touch = NewImage(root, "Touch", Vector2.zero, Vector2.one, Color.clear);
        touch.raycastTarget = true;
        Button tap = touch.gameObject.AddComponent<Button>();
        tap.transition = Selectable.Transition.None;
        tap.onClick.AddListener(Tap);

        // film bars, with a soft edge under the picture for the subtitles
        NewImage(root, "Top", new Vector2(0f, 0.93f), Vector2.one, Color.black);
        NewImage(root, "Bottom", Vector2.zero, new Vector2(1f, 0.2f), Color.black);
        Image soft = NewImage(root, "Soft", new Vector2(0f, 0.2f), new Vector2(1f, 0.42f), Color.white);
        soft.sprite = FadeSprite;

        RectTransform titleArea = NewImage(root, "Titles", new Vector2(0f, 0.8f), new Vector2(1f, 0.93f), Color.clear).rectTransform;
        titles = titleArea.gameObject.AddComponent<CanvasGroup>();
        TMP_Text headerText = NewText(template, titleArea, header.ToUpper(), 22f, UIStyle.Gold, new Vector2(0.06f, 0.6f), new Vector2(0.94f, 0.92f));
        headerText.characterSpacing = 4f;
        NewText(template, titleArea, title.ToUpper(), 40f, Color.white, new Vector2(0.06f, 0.05f), new Vector2(0.94f, 0.62f));

        nameText = NewText(template, root, string.Empty, 26f, UIStyle.Gold, new Vector2(0.07f, 0.285f), new Vector2(0.93f, 0.32f));
        nameText.fontStyle = FontStyles.Bold;
        words = NewText(template, root, string.Empty, 32f, Color.white, new Vector2(0.07f, 0.165f), new Vector2(0.93f, 0.285f));
        words.alignment = TextAlignmentOptions.Top;

        bool both = onClose != null;
        Button next = UIStyle.NewButton(root, template, button, UIStyle.Toxic, 28f, () => Leave(onNext));
        Stretch((RectTransform)next.transform, new Vector2(both ? 0.52f : 0.2f, 0.06f), new Vector2(both ? 0.92f : 0.8f, 0.13f));
        nextButton = next.gameObject;
        if (both)
        {
            Button close = UIStyle.NewButton(root, template, "CLOSE", UIStyle.Steel, 28f, () => Leave(onClose));
            Stretch((RectTransform)close.transform, new Vector2(0.08f, 0.06f), new Vector2(0.48f, 0.13f));
        }
        else
        {
            nextButton.SetActive(false);
            Button skip = UIStyle.NewButton(root, template, "SKIP", UIStyle.Steel, 22f, () => Leave(onNext));
            Stretch((RectTransform)skip.transform, new Vector2(0.74f, 0.06f), new Vector2(0.94f, 0.11f));
            skipButton = skip.gameObject;
        }

        black = NewImage(root, "Black", Vector2.zero, Vector2.one, Color.black);
    }

    // ---------- Playing ----------

    void Update()
    {
        // a scene that loads slowly shouldn't lose its first seconds
        float step = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        fade = Mathf.MoveTowards(fade, leaving ? 1f : 0f, step / FadeSeconds);
        black.color = new Color(0f, 0f, 0f, fade);
        if (leaving)
        {
            if (fade >= 1f) Finish();
            return;
        }
        if (line < 0)
        {
            if (fade <= 0.3f) NextLine();
            return;
        }
        if (onClose != null && PauseMenu.BackPressed()) Leave(onClose);

        shown += step * LettersPerSecond;
        words.maxVisibleCharacters = Mathf.FloorToInt(shown);
        int length = words.textInfo.characterCount;
        if (shown < length) return;

        if (waited == 0f) stage.CloseMouths();
        waited += step;
        // the title goes once the first line has been said
        if (line > 0) titles.alpha = Mathf.MoveTowards(titles.alpha, 0f, step * 2f);
        if (line < scene.lines.Count - 1)
        {
            if (waited > 1.3f + length * 0.022f) NextLine();
        }
        else if (!nextButton.activeSelf)
        {
            nextButton.SetActive(true);
            if (skipButton != null) skipButton.SetActive(false);
        }
    }

    void Tap()
    {
        if (leaving || line < 0) return;
        // the first tap finishes the line, the next one moves on
        if (shown < words.textInfo.characterCount) shown = words.textInfo.characterCount;
        else if (line < scene.lines.Count - 1) NextLine();
    }

    void NextLine()
    {
        line++;
        shown = waited = 0f;
        if (line >= scene.lines.Count) return;

        StoryLine said = scene.lines[line];
        string character = StoryScript.CharacterFor(said.speaker);
        bool here = stage.Frame(character);
        bool narrator = said.speaker.Length == 0;
        nameText.text = narrator ? string.Empty : said.label + (character == null || here ? string.Empty : "  <size=70%><color=#9A9A9A>ON THE RADIO</color></size>");
        nameText.color = NameColor(character);
        words.fontStyle = narrator ? FontStyles.Italic : FontStyles.Normal;
        words.text = said.text;
        words.maxVisibleCharacters = 0;
        words.ForceMeshUpdate();
        // the click of a radio opening
        if (!narrator && !here) GameAudio.Play(GameAudio.DryFire, 0.35f, 1.4f);
    }

    static Color NameColor(string character)
    {
        switch (character)
        {
            case StoryScript.Mira: return UIStyle.XP;
            case StoryScript.Tobi: return UIStyle.Gold;
            case StoryScript.Asha: return UIStyle.Toxic;
            case StoryScript.Daniel: return new Color(0.95f, 0.45f, 0.4f);
            default: return new Color(0.85f, 0.85f, 0.85f);
        }
    }

    // ---------- Leaving ----------

    void Leave(Action then)
    {
        if (leaving) return;
        GameAudio.Play(GameAudio.Pickup, 0.5f, 0.9f);
        leaving = true;
        leaveTo = then;
    }

    void Finish()
    {
        Destroy(gameObject);
        enabled = false;
        ShowGame();
        leaveTo?.Invoke();
    }

    void ShowGame()
    {
        if (stage != null)
        {
            // off at once: it would light the next scene's first frame
            stage.gameObject.SetActive(false);
            Destroy(stage.gameObject);
        }
        stage = null;
        foreach (Canvas canvas in hidden) if (canvas != null) canvas.enabled = true;
        hidden.Clear();
        if (arCamera != null)
        {
            arCamera.cullingMask = arCullingMask;
            arCamera.GetUniversalAdditionalCameraData().renderPostProcessing = arPostProcessing;
            arCamera = null;
        }
        // the fight needs the memory more than the next scene does
        StoryActor.Forget();
        Resources.UnloadUnusedAssets();
    }

    void OnDestroy()
    {
        if (stage != null || hidden.Count > 0 || arCamera != null) ShowGame();
    }

    // ---------- Pieces ----------

    static Sprite fadeSprite;

    // black at the bottom, clear at the top
    static Sprite FadeSprite
    {
        get
        {
            if (fadeSprite != null) return fadeSprite;
            const int height = 32;
            Texture2D texture = new Texture2D(1, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < height; y++) texture.SetPixel(0, y, new Color(0f, 0f, 0f, Mathf.SmoothStep(1f, 0f, y / (height - 1f))));
            texture.Apply();
            fadeSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, height), new Vector2(0.5f, 0.5f));
            return fadeSprite;
        }
    }

    static Image NewImage(RectTransform parent, string name, Vector2 min, Vector2 max, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Stretch(rect, min, max);
        Image image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static TMP_Text NewText(TMP_Text template, RectTransform parent, string value, float size, Color color, Vector2 min, Vector2 max)
    {
        TMP_Text text = Instantiate(template, parent, false);
        text.name = "Label";
        text.gameObject.SetActive(true);
        foreach (Transform child in text.transform) Destroy(child.gameObject);
        Stretch(text.rectTransform, min, max);
        text.text = value;
        text.fontSize = size;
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

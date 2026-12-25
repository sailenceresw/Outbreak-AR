using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Plays one story scene over the whole screen: the 3D stage, the subtitles, and the ways on. A line stays
// until it's been read or the player taps; the last one waits for the button.
public class StoryPlayer : MonoBehaviour
{
    const float LettersPerSecond = 32f;
    const float FadeSeconds = 0.45f;
    // how long a question hangs with nobody answering it
    const float SilenceSeconds = 2.6f;

    StoryScene scene;
    StoryStage stage;
    Action onNext, onClose;
    // a scene that ends in a question: its two answers, and where the pick goes
    StoryChoice choice;
    Action<bool> onChosen;
    GameObject answers;
    int line = -1;
    float shown, waited;
    // the Nepali recording of this line; the subtitle keeps pace with it
    AudioSource voice;
    AudioHighPassFilter thin;
    AudioLowPassFilter dull;
    float pace = LettersPerSecond;
    // screams and running feet, or fists on a door; it drops under the voices
    AudioSource background;
    const float BackgroundLoud = 0.75f, BackgroundUnder = 0.3f;
    readonly float[] wave = new float[256];
    static StoryPlayer playing;
    public static bool Playing => playing != null;
    float fade = 1f;
    bool leaving;
    Action leaveTo;

    CanvasGroup titles;
    TMP_Text nameText, words;
    Image black;
    GameObject nextButton, skipButton;
    readonly List<Canvas> hidden = new List<Canvas>();
    Camera arCamera;

    // plays the choice's scene and waits for an answer; true for the first one
    public static void Ask(TMP_Text template, StoryChoice choice, string header, Action<bool> onChosen)
    {
        Show(template, choice.scene, header, choice.title, string.Empty, null, null, choice, onChosen);
    }

    // onClose adds a CLOSE button beside the main one, for the journal
    public static StoryPlayer Show(TMP_Text template, StoryScene scene, string header, string title, string button,
        Action onNext, Action onClose = null, StoryChoice choice = null, Action<bool> onChosen = null)
    {
        // one scene at a time: a scene already showing closes first, or the two would draw over each other
        if (playing != null)
        {
            StoryPlayer old = playing;
            playing = null;
            old.ShowGame();
            old.gameObject.SetActive(false);
            Destroy(old.gameObject);
        }
        GameObject root = new GameObject("StoryPlayer", typeof(RectTransform));
        StoryPlayer player = root.AddComponent<StoryPlayer>();
        player.scene = scene;
        player.onNext = onNext;
        player.onClose = onClose;
        player.choice = choice;
        player.onChosen = onChosen;
        playing = player;
        player.HideGame();
        player.AddVoice();
        player.AddBackground();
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

    // the fight's buttons and the camera picture make way until the scene is over; AR tracking goes on
    void HideGame()
    {
        GameSettings.SetStoryPlaying(true);
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
        {
            if (!canvas.isRootCanvas || !canvas.enabled || canvas.renderMode == RenderMode.WorldSpace) continue;
            if (canvas.GetComponent<StoryPlayer>() != null) continue;
            canvas.enabled = false;
            hidden.Add(canvas);
        }
        arCamera = Camera.main;
        if (arCamera != null) arCamera.enabled = false;
    }

    void BuildScreen(TMP_Text template, string header, string title, string button)
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        // TextMesh Pro reads each letter's size from these; the scene's canvas passes them too
        canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
        ScreenLayout.Apply(gameObject.AddComponent<CanvasScaler>());
        gameObject.AddComponent<GraphicRaycaster>();
        RectTransform root = (RectTransform)transform;

        // the whole screen moves the story on
        Image touch = NewImage(root, "Touch", Vector2.zero, Vector2.one, Color.clear);
        touch.raycastTarget = true;
        Button tap = touch.gameObject.AddComponent<Button>();
        tap.transition = Selectable.Transition.None;
        tap.onClick.AddListener(Tap);

        // film bars, with a soft edge under the picture for the subtitles
        NewImage(root, "Top", new Vector2(0f, StoryStage.PictureTop), Vector2.one, Color.black);
        NewImage(root, "Bottom", Vector2.zero, new Vector2(1f, StoryStage.PictureBottom), Color.black);
        Image soft = NewImage(root, "Soft", new Vector2(0f, StoryStage.PictureBottom), new Vector2(1f, 0.4f), Color.white);
        soft.sprite = FadeSprite;

        RectTransform titleArea = NewImage(root, "Titles", new Vector2(0f, 0.77f), new Vector2(1f, StoryStage.PictureTop), Color.clear).rectTransform;
        titles = titleArea.gameObject.AddComponent<CanvasGroup>();
        TMP_Text headerText = NewText(template, titleArea, header.ToUpper(), 22f, UIStyle.Gold, new Vector2(0.06f, 0.6f), new Vector2(0.94f, 0.92f));
        headerText.characterSpacing = 4f;
        NewText(template, titleArea, title.ToUpper(), 40f, Color.white, new Vector2(0.06f, 0.05f), new Vector2(0.94f, 0.62f));

        nameText = NewText(template, root, string.Empty, 26f, UIStyle.Gold, new Vector2(0.05f, 0.175f), new Vector2(0.71f, 0.235f));
        nameText.fontStyle = FontStyles.Bold;
        words = NewText(template, root, string.Empty, 32f, Color.white, new Vector2(0.05f, 0.03f), new Vector2(0.71f, 0.17f));
        words.alignment = TextAlignmentOptions.Top;

        bool both = onClose != null;
        Button next = UIStyle.NewButton(root, template, button, UIStyle.Toxic, 28f, () => Leave(onNext));
        Stretch((RectTransform)next.transform, new Vector2(both ? 0.85f : 0.76f, 0.06f), new Vector2(0.96f, 0.19f));
        nextButton = next.gameObject;
        if (both)
        {
            Button close = UIStyle.NewButton(root, template, "CLOSE", UIStyle.Steel, 28f, () => Leave(onClose));
            Stretch((RectTransform)close.transform, new Vector2(0.73f, 0.06f), new Vector2(0.84f, 0.19f));
        }
        else
        {
            nextButton.SetActive(false);
            Button skip = UIStyle.NewButton(root, template, "SKIP", UIStyle.Steel, 22f, () =>
            {
                // the talking can be skipped, the question can't
                if (choice != null) JumpToLastLine();
                else Leave(onNext);
            });
            Stretch((RectTransform)skip.transform, new Vector2(0.85f, 0.07f), new Vector2(0.96f, 0.18f));
            skipButton = skip.gameObject;
        }
        if (choice != null) BuildAnswers(root, template);

        black = NewImage(root, "Black", Vector2.zero, Vector2.one, Color.black);
    }

    // side by side across the lower part of the picture, over the subtitle that asks
    void BuildAnswers(RectTransform root, TMP_Text template)
    {
        RectTransform row = UIKit.Rect(root, "Answers", new Vector2(0.06f, StoryStage.PictureBottom + 0.02f), new Vector2(0.94f, StoryStage.PictureBottom + 0.2f));
        answers = row.gameObject;
        Answer(row, template, choice.first, choice.firstNote, true, 0f);
        Answer(row, template, choice.second, choice.secondNote, false, 0.51f);
        answers.SetActive(false);
    }

    void Answer(RectTransform row, TMP_Text template, string label, string note, bool first, float left)
    {
        // neither looks like the right one
        Button button = UIStyle.NewButton(row, template, label + "\n<size=70%><color=#B0A99D>" + note + "</color></size>", UIStyle.Gold, 34f, () =>
        {
            if (leaving) return;
            GameAudio.Play(GameAudio.Impact, 0.6f, 1.1f);
            Leave(() => onChosen?.Invoke(first));
        });
        UIKit.Stretch((RectTransform)button.transform, new Vector2(left, 0f), new Vector2(left + 0.49f, 1f));
    }

    void JumpToLastLine()
    {
        if (leaving || line < 0) return;
        if (line < scene.lines.Count - 1)
        {
            line = scene.lines.Count - 2;
            NextLine();
        }
        voice.Stop();
        shown = words.textInfo.characterCount;
    }

    // ---------- Playing ----------

    void Update()
    {
        // a scene that loads slowly shouldn't lose its first seconds
        float step = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        fade = Mathf.MoveTowards(fade, leaving ? 1f : 0f, step / FadeSeconds);
        black.color = new Color(0f, 0f, 0f, fade);
        if (background != null)
        {
            // a silence is silent
            bool hushed = line >= 0 && line < scene.lines.Count && scene.lines[line].silence;
            float loud = hushed ? 0f : (voice.isPlaying ? BackgroundUnder : BackgroundLoud) * (1f - fade);
            background.volume = Mathf.MoveTowards(background.volume, loud, step * (leaving ? 4f : 1.5f));
        }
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

        bool speaking = voice.isPlaying;
        if (speaking) stage.Voice(Loudness());
        shown += step * pace;
        words.maxVisibleCharacters = Mathf.FloorToInt(shown);
        int length = words.textInfo.characterCount;
        if (shown < length || speaking) return;

        if (waited == 0f) stage.CloseMouths();
        waited += step;
        // the title goes once the first line has been said
        if (line > 0) titles.alpha = Mathf.MoveTowards(titles.alpha, 0f, step * 2f);
        if (line < scene.lines.Count - 1)
        {
            if (waited > (scene.lines[line].silence ? SilenceSeconds : voice.clip != null ? 0.6f : 1.3f + length * 0.022f)) NextLine();
        }
        else if (choice != null)
        {
            // a breath first, so a tap meant for the last line isn't taken for an answer
            if (waited > 0.6f && !answers.activeSelf)
            {
                answers.SetActive(true);
                skipButton.SetActive(false);
            }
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
        // the first tap shows the whole line, the next one moves on
        if (shown < words.textInfo.characterCount) shown = words.textInfo.characterCount;
        else if (line < scene.lines.Count - 1) NextLine();
    }

    void NextLine()
    {
        line++;
        shown = waited = 0f;
        if (line >= scene.lines.Count) return;

        StoryLine said = scene.lines[line];
        if (said.silence)
        {
            stage.Hold(line > 0 ? StoryScript.CharacterFor(scene.lines[line - 1].speaker) : null);
            nameText.text = words.text = string.Empty;
            words.ForceMeshUpdate();
            voice.Stop();
            voice.clip = null;
            return;
        }
        string character = StoryScript.CharacterFor(said.speaker);
        bool here = stage.Frame(character);
        bool narrator = said.speaker.Length == 0;
        nameText.text = narrator ? string.Empty : said.label + (character == null || here ? string.Empty : "  <size=70%><color=#9A9A9A>ON THE RADIO</color></size>");
        nameText.color = NameColor(character);
        words.fontStyle = narrator ? FontStyles.Italic : FontStyles.Normal;
        words.text = said.text;
        words.maxVisibleCharacters = 0;
        words.ForceMeshUpdate();
        Speak(said, !narrator && !here);
        // the click of a radio opening
        if (!narrator && !here) GameAudio.Play(GameAudio.DryFire, 0.35f, 1.4f);
    }

    void AddBackground()
    {
        AudioClip clip = scene.Sound == null ? null : Resources.Load<AudioClip>("StorySounds/" + scene.Sound);
        if (clip == null) return;
        background = gameObject.AddComponent<AudioSource>();
        background.clip = clip;
        background.loop = true;
        background.spatialBlend = 0f;
        background.volume = 0f;
        background.Play();
    }

    void AddVoice()
    {
        // on an object of its own: the radio's filters change every sound of the object they are on
        GameObject speaker = new GameObject("Voice");
        speaker.transform.SetParent(transform, false);
        voice = speaker.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;
        thin = speaker.AddComponent<AudioHighPassFilter>();
        thin.cutoffFrequency = 550f;
        dull = speaker.AddComponent<AudioLowPassFilter>();
        dull.cutoffFrequency = 3000f;
    }

    void Speak(StoryLine said, bool radio)
    {
        voice.Stop();
        voice.clip = Resources.Load<AudioClip>("StoryVoices/" + said.voice);
        pace = LettersPerSecond;
        stage.Voice(1f);
        if (voice.clip == null) return;
        thin.enabled = dull.enabled = radio;
        // all the words are up a little before the voice is done
        pace = words.textInfo.characterCount / Mathf.Max(voice.clip.length * 0.8f, 0.5f);
        voice.Play();
    }

    float Loudness()
    {
        voice.GetOutputData(wave, 0);
        float sum = 0f;
        foreach (float sample in wave) sum += sample * sample;
        return Mathf.Clamp01(Mathf.Sqrt(sum / wave.Length) * 5f);
    }

    static Color NameColor(string character)
    {
        switch (character)
        {
            case StoryScript.Mira: return UIStyle.XP;
            case StoryScript.Suraj: return UIStyle.Gold;
            case StoryScript.Asha: return UIStyle.Toxic;
            case StoryScript.Dinesh: return new Color(0.95f, 0.45f, 0.4f);
            case StoryScript.Kamala: return new Color(0.75f, 0.9f, 0.6f);
            default: return new Color(0.85f, 0.85f, 0.85f);
        }
    }

    // ---------- Leaving ----------

    void Leave(Action then)
    {
        if (leaving) return;
        GameAudio.Play(GameAudio.Pickup, 0.5f, 0.9f);
        leaving = true;
        voice.Stop();
        leaveTo = then;
    }

    void Finish()
    {
        Destroy(gameObject);
        enabled = false;
        playing = null;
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
        if (arCamera != null) arCamera.enabled = true;
        arCamera = null;
        GameSettings.SetStoryPlaying(false);
        // the fight needs the memory more than the next scene does
        StoryActor.Forget();
        Resources.UnloadUnusedAssets();
    }

    void OnDestroy()
    {
        if (playing == this) playing = null;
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

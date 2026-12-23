using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Through the eyes of what the player has become. The room is red and the sound is far away. Someone has come to
// help, and hunger climbs: tap HOLD ON to keep yourself back until they get out, or give in.
public class TurnedView : MonoBehaviour
{
    // the first time tells it in full; after that it's quicker
    const float FirstSeconds = 30f, AgainSeconds = 18f;
    const string SeenKey = "Turned_Seen";
    const float PersonDistance = 2.6f;
    const float MuffledHertz = 900f;

    // when each comes up, as a part of the scene. Your own thoughts have no speaker.
    static readonly (float at, string speaker, string line)[] Lines =
    {
        (0.02f, "", "You didn't die."),
        (0.17f, "", "They walk past you now. You're one of them."),
        (0.32f, "", "Someone came to help you."),
        (0.48f, "MIRA", "Hello? I can hear you breathing. Say something!"),
        (0.66f, "", "You're so hungry."),
        (0.8f, "MIRA", "If you're still in there, don't hurt anyone. That isn't you."),
    };

    public bool Finished { get; private set; }
    public TurnedEnding Ending { get; private set; }

    readonly Hunger hunger = new Hunger();
    Camera eye;
    TMP_Text caption, hint;
    Image bar, black;
    RawImage veins;
    CanvasGroup controls;
    GameObject stage;
    StoryActor person;
    AudioLowPassFilter muffle;
    bool addedMuffle, skipped;
    float nextBeat;

    public static TurnedView Show(TMP_Text template, Camera camera)
    {
        RectTransform root = UIKit.Rect(template.canvas.rootCanvas.transform, "Turned", Vector2.zero, Vector2.one);
        root.SetAsLastSibling();
        TurnedView view = root.gameObject.AddComponent<TurnedView>();
        view.eye = camera;
        view.Build(root, template);
        view.StartCoroutine(view.Play());
        return view;
    }

    void Build(RectTransform root, TMP_Text template)
    {
        RectTransform dark = UIKit.Rect(root, "Veins", Vector2.zero, Vector2.one);
        veins = dark.gameObject.AddComponent<RawImage>();
        veins.texture = GameFX.VignetteTexture;
        veins.color = new Color(0.35f, 0f, 0f, 0.9f);
        veins.raycastTarget = false;

        caption = UIKit.Text(root, template, string.Empty, 40f, TextAlignmentOptions.Center, new Vector2(0.14f, 0.7f), new Vector2(0.86f, 0.9f));
        UIKit.AutoSize(caption, 24f);

        RectTransform box = UIKit.Rect(root, "Controls", Vector2.zero, Vector2.one);
        controls = box.gameObject.AddComponent<CanvasGroup>();
        controls.alpha = 0f;
        controls.interactable = controls.blocksRaycasts = false;
        hint = UIKit.Text(box, template, "HUNGER", 26f, TextAlignmentOptions.Center, new Vector2(0.3f, 0.265f), new Vector2(0.7f, 0.32f));
        hint.color = UIStyle.Dim;
        bar = UIKit.Bar(box, new Vector2(0.3f, 0.235f), new Vector2(0.7f, 0.258f), UIStyle.Blood);

        Button hold = UIStyle.NewButton(box, template, "HOLD ON", UIStyle.Steel, 44f, () =>
        {
            hunger.HoldOn();
            GameAudio.Play(GameAudio.Heartbeat, 0.5f, 1.3f);
        });
        UIKit.Stretch((RectTransform)hold.transform, new Vector2(0.62f, 0.05f), new Vector2(0.95f, 0.2f));
        Button give = UIStyle.NewButton(box, template, "GIVE IN", UIStyle.Blood, 30f, hunger.GiveIn);
        UIKit.Stretch((RectTransform)give.transform, new Vector2(0.05f, 0.05f), new Vector2(0.24f, 0.17f));

        RectTransform cover = UIKit.Rect(root, "Black", Vector2.zero, Vector2.one);
        black = UIKit.Fill(cover.gameObject, Color.black);
        black.raycastTarget = false;

        // over the black, so there is a way out from the first moment
        Button skip = UIStyle.NewButton(root, template, "SKIP", UIStyle.Steel, 24f, () => skipped = true);
        UIKit.Stretch((RectTransform)skip.transform, new Vector2(0.86f, 0.9f), new Vector2(0.96f, 0.97f));
    }

    IEnumerator Play()
    {
        if (PostFX.Instance != null) PostFX.Instance.SetTurned(true);
        Muffle(true);
        GameAudio.Play(GameAudio.Impact, 1f, 0.5f);

        bool first = PlayerPrefs.GetInt(SeenKey, 0) == 0;
        float length = first ? FirstSeconds : AgainSeconds;
        int next = 0;
        Ending = TurnedEnding.HeldOn;
        for (float time = 0f; time < length && !skipped; time += Time.unscaledDeltaTime)
        {
            float progress = time / length;
            black.color = new Color(0f, 0f, 0f, 1f - Mathf.Clamp01((time - 1.5f) / 2.5f));
            if (next < Lines.Length && progress >= Lines[next].at) Say(Lines[next].speaker, Lines[next++].line);

            if (progress >= 0.3f)
            {
                if (stage == null) BringPerson();
                controls.interactable = controls.blocksRaycasts = true;
                controls.alpha = Mathf.MoveTowards(controls.alpha, 1f, Time.unscaledDeltaTime * 2f);
                hunger.Tick(Time.unscaledDeltaTime, (progress - 0.3f) / 0.7f, Closeness());
                bar.fillAmount = hunger.Level;
                if (hunger.Full)
                {
                    Ending = TurnedEnding.GaveIn;
                    break;
                }
            }
            Pulse();
            yield return null;
        }

        controls.interactable = controls.blocksRaycasts = false;
        controls.alpha = 0f;
        if (skipped) Ending = TurnedEnding.Skipped;
        else
        {
            PlayerPrefs.SetInt(SeenKey, 1);
            PlayerPrefs.Save();
            yield return End();
        }
        Finished = true;
    }

    IEnumerator End()
    {
        if (Ending == TurnedEnding.GaveIn)
        {
            // over in a moment, and most of it heard
            GameAudio.Play(GameAudio.Shriek, 1f, 0.8f);
            GameAudio.Play(GameAudio.Impact, 1f, 0.8f);
            if (PostFX.Instance != null) PostFX.Instance.Jolt(1f);
            Say("", "You won't remember their face.");
        }
        else
        {
            if (person != null)
            {
                Vector3 away = person.transform.position - eye.transform.position;
                away.y = 0f;
                person.RunAway(person.transform.localPosition + away.normalized * 5f);
            }
            Say("", "You held on. They got out alive.");
        }

        float fade = Ending == TurnedEnding.GaveIn ? 0.25f : 2.5f;
        for (float time = 0f; time < 3.5f && !skipped; time += Time.unscaledDeltaTime)
        {
            black.color = new Color(0f, 0f, 0f, 0.92f * Mathf.Clamp01(time / fade));
            // the last words stay readable over the black
            caption.transform.SetAsLastSibling();
            yield return null;
        }
    }

    // a neighbour, standing in the room in front of the player
    void BringPerson()
    {
        stage = new GameObject("Turned Stage");
        Vector3 ahead = eye.transform.forward;
        ahead.y = 0f;
        if (ahead.sqrMagnitude < 0.01f) ahead = Vector3.forward;
        ahead.Normalize();
        Vector3 spot = eye.transform.position + ahead * PersonDistance;
        spot.y = ARWorld.FloorY;

        // the story's people are lit by their own set of lamps; here, plain room light will do
        Shader.SetGlobalVector("_StoryFog", Vector4.zero);
        Shader.SetGlobalVector("_StorySky", new Vector4(0.85f, 0.85f, 0.85f, 1f));
        Shader.SetGlobalVector("_StoryGround", new Vector4(0.4f, 0.4f, 0.4f, 1f));
        Shader.SetGlobalVectorArray("_StoryLightPosition", new Vector4[4]);
        Shader.SetGlobalVectorArray("_StoryLightColor", new Vector4[4]);
        Shader.SetGlobalVectorArray("_StoryFeet", new Vector4[4]);

        float turn = Quaternion.LookRotation(-ahead).eulerAngles.y;
        person = StoryActor.Civilian(Random.Range(0, StoryActor.Townspeople), stage.transform, spot, turn, "idle_nervous_01",
            Resources.Load<Shader>("Shaders/StoryLit"));
        GameFX.Dust(spot, 0.4f);
    }

    // 0 where they first stood, 1 within arm's reach
    float Closeness()
    {
        if (person == null) return 0f;
        Vector3 gap = person.transform.position - eye.transform.position;
        gap.y = 0f;
        return Mathf.InverseLerp(PersonDistance, 0.7f, gap.magnitude);
    }

    void Say(string speaker, string line)
    {
        bool radio = speaker.Length > 0;
        caption.text = radio ? "<size=65%><color=#FF8CBF>" + speaker + "  (RADIO)</color></size>\n" + line : line;
        if (radio) GameAudio.Play(GameAudio.Radio, 0.5f, 0.8f);
    }

    void Pulse()
    {
        float beat = Mathf.Lerp(1.5f, 0.45f, hunger.Level);
        if (Time.unscaledTime >= nextBeat)
        {
            nextBeat = Time.unscaledTime + beat;
            GameAudio.Play(GameAudio.Heartbeat, 1f, 0.7f);
        }
        float left = Mathf.Clamp01((nextBeat - Time.unscaledTime) / beat);
        veins.color = new Color(0.35f + 0.2f * hunger.Level, 0f, 0f, 0.7f + 0.3f * left);
    }

    void Muffle(bool on)
    {
        if (on)
        {
            AudioListener listener = FindFirstObjectByType<AudioListener>();
            if (listener == null) return;
            muffle = listener.GetComponent<AudioLowPassFilter>();
            addedMuffle = muffle == null;
            if (addedMuffle) muffle = listener.gameObject.AddComponent<AudioLowPassFilter>();
            muffle.cutoffFrequency = MuffledHertz;
        }
        else if (addedMuffle && muffle != null) Destroy(muffle);
    }

    // however it ends, leaving the scene halfway included, the room goes back to normal
    void OnDestroy()
    {
        Muffle(false);
        if (stage != null) Destroy(stage);
        if (PostFX.Instance != null) PostFX.Instance.SetTurned(false);
    }
}

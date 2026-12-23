using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// The first night of the story. A power cut, something breathing behind the wall, one of the dead in the room, and
// a neighbour at the door. There is no weapon in it and nothing to kill: the player has only their own body to
// survive with, holding still, getting low and moving slowly in their real room.
public class NightOne : GameSystem
{
    const string DoneKey = "Night1_Done", NatureKey = "Night1_Nature";
    const float QuietSeconds = 14f;
    // held still for this long in all, and the breath behind the wall moves on
    const float BreathSeconds = 9f;
    const float InsideSeconds = 48f, GlassAt = 26f;
    const float KnockSeconds = 8f;
    // the head has to come down this far to count as crouching
    const float CrouchDrop = 0.35f;
    // how far in front of the body a phone is held, from the turning point between the shoulders
    const float ArmLength = 0.35f;

    public static bool Done => PlayerPrefs.GetInt(DoneKey, 0) == 1;
    public static Nature Nature => (Nature)PlayerPrefs.GetInt(NatureKey, 0);

    // picked on the home screen; the night begins once the room is scanned
    public bool Pending { get; private set; }
    public bool Running { get; private set; }

    NightScreen screen;
    Transform eye;
    Vector3 lastBody, door, centre;
    float speed, standingHeight;
    float stillTime, dangerTime;
    int hunts;
    bool caught;
    Stalker stalker;
    GameObject visitor;

    public void Choose()
    {
        Pending = true;
        UI.HideHomeScreen();
        Flow.EnterScanning();
    }

    public void Begin()
    {
        Pending = false;
        Running = true;
        eye = MainCamera.transform;
        lastBody = Body();
        Flow.SetState(GameControllerScript.GameState.Night);
        UI.SetPlanesVisible(false);
        screen = NightScreen.Create(Game.playerHealthText, Leave);
        StartCoroutine(Play());
    }

    void Leave()
    {
        StopAllCoroutines();
        LightsUp();
        Scenes.GoHome();
    }

    // ---------- The player's body ----------

    bool Still => speed <= StalkerMind.StillSpeed;
    bool Crouched => eye.position.y < standingHeight - CrouchDrop;

    void Update()
    {
        if (!Running) return;
        // smoothed over about a third of a second: tracking jitters, and hands do too
        Vector3 body = Body();
        float now = (body - lastBody).magnitude / Mathf.Max(Time.deltaTime, 0.001f);
        lastBody = body;
        // tracking finding its place again isn't a step
        if (now < 4f) speed = Mathf.Lerp(speed, now, 1f - Mathf.Exp(-Time.deltaTime * 3.5f));
    }

    // where the player stands rather than where the phone is. The phone is held out in front, so turning on the spot
    // to look at the thing swings it round at a walking pace while the feet stay still. Turning to watch it is allowed;
    // stepping, swaying and walking still count.
    Vector3 Body()
    {
        Vector3 ahead = Vector3.ProjectOnPlane(eye.forward, Vector3.up);
        // looking straight down, the top of the phone points the way the player faces
        if (ahead.sqrMagnitude < 0.04f) ahead = Vector3.ProjectOnPlane(eye.up, Vector3.up);
        return eye.position - ahead.normalized * ArmLength;
    }

    // ---------- The night ----------

    IEnumerator Play()
    {
        screen.FadeTo(true, 0.01f);
        screen.Card("NIGHT ONE", "Headphones on. Clear some floor, and never walk without looking.");
        yield return Wait(5f);
        screen.Card(string.Empty, string.Empty);
        screen.FadeTo(false, 2f);

        yield return Call();
        yield return Dark();
        yield return Breath();
        yield return Inside();
        yield return Knock();
    }

    // Mira, on an ordinary evening. Marking the door is part of the conversation.
    IEnumerator Call()
    {
        GameAudio.Play(GameAudio.Ring, 0.5f);
        yield return Wait(1.6f);
        yield return Line("MIRA", "Still at school. Exams. Did you eat, or is it night shift again?", 4.5f);
        yield return Line("MIRA", "Fine, don't tell me. Did you lock our door this time?", 4f);
        screen.Say(string.Empty, "Point at your real door and tap.", 600f);
        while (!screen.Tapped) yield return null;
        MarkDoor();
        standingHeight = eye.position.y;
        centre = new Vector3(eye.position.x, ARWorld.FloorY, eye.position.z);
        GameAudio.PlayAt(GameAudio.DryFire, door, 1f, 0.5f);
        yield return Line("MIRA", "Good. Because there's somebody outside the", 3f);
        GameAudio.Play(GameAudio.Radio, 0.5f, 0.6f);
        yield return Wait(1.2f);
    }

    // where they look, on the wall if the scan found one, otherwise a room's width away
    void MarkDoor()
    {
        Vector3 way = eye.forward;
        way.y = 0f;
        way = way.sqrMagnitude < 0.01f ? Vector3.forward : way.normalized;
        float away = 2.8f;
        if (Physics.Raycast(eye.position, way, out RaycastHit wall, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && wall.distance > 1.2f) away = wall.distance;
        door = eye.position + way * away;
        door.y = ARWorld.FloorY;
    }

    // two quiet minutes would be too long on a phone; this is as long as it can be with nothing happening
    IEnumerator Dark()
    {
        GameAudio.Play(GameAudio.Impact, 0.9f, 0.45f);
        if (PostFX.Instance != null) PostFX.Instance.SetDark(true);
        yield return Wait(3.5f);
        screen.Say(string.Empty, "Power cut. It happens.", 3.5f);
        yield return Wait(QuietSeconds * 0.5f);
        // on the stairs, coming up
        for (int i = 0; i < 6; i++)
        {
            GameAudio.PlayAt(GameAudio.Footstep, door + Vector3.up * 0.2f, 0.35f + i * 0.08f, 0.55f);
            yield return Wait(i % 2 == 0 ? 0.7f : 1.15f);
        }
        yield return Wait(2f);
    }

    // It moves along the wall from one side of the head to the other. It only goes once the player has held still
    // for long enough in all; every flinch stops it where it is.
    IEnumerator Breath()
    {
        GameObject mouth = new GameObject("Breath");
        AudioSource source = mouth.AddComponent<AudioSource>();
        GameAudio.Make3D(source);
        source.clip = GameAudio.Breath;
        source.loop = true;
        source.volume = 0f;
        source.Play();
        screen.Say(string.Empty, "Hold still.", 4f);

        Vector3 toDoor = (door - centre).normalized;
        float held = 0f, startled = 0f;
        while (held < BreathSeconds)
        {
            dangerTime += Time.deltaTime;
            startled -= Time.deltaTime;
            if (Still && startled <= 0f)
            {
                held += Time.deltaTime;
                stillTime += Time.deltaTime;
            }
            else if (!Still && startled <= 0f && held > 0.5f)
            {
                // it heard that
                startled = 1.6f;
                held = Mathf.Max(0f, held - 1.5f);
                GameAudio.PlayAt(GameAudio.Impact, mouth.transform.position, 0.7f, 1.5f);
                Buzz();
            }
            float along = Mathf.Lerp(-75f, 75f, held / BreathSeconds);
            mouth.transform.position = eye.position + Quaternion.Euler(0f, along, 0f) * toDoor * 1.9f;
            source.volume = Mathf.MoveTowards(source.volume, startled > 0f ? 0f : 0.9f, Time.deltaTime * 1.5f);
            screen.ShowStillness(1f - held / BreathSeconds);
            yield return null;
        }
        screen.ShowStillness(0f);
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            source.volume = Mathf.Lerp(0.9f, 0f, t / 1.5f);
            yield return null;
        }
        Destroy(mouth);
        yield return Line(string.Empty, "It's gone.", 2.5f);
        yield return Wait(2.5f);
    }

    // the same thing, on this side of the wall
    IEnumerator Inside()
    {
        while (true)
        {
            caught = false;
            Vector3 behind = eye.forward;
            behind.y = 0f;
            behind = behind.sqrMagnitude < 0.01f ? Vector3.forward : behind.normalized;
            Vector3 spot = eye.position - behind * 2.6f;
            spot.y = ARWorld.FloorY;
            // with its back to the player, so whoever turns round sees it first
            stalker = Stalker.Enter(eye, spot, -behind, centre, door, Spawner.GroanClip());
            if (stalker == null) yield break;
            GameAudio.PlayAt(GameAudio.Footstep, spot, 0.8f, 0.5f);
            screen.Say(string.Empty, hunts == 0 ? "Behind you. Turn slowly." : "Again. Slower. Get low.", 4f);

            bool dropped = false;
            for (float time = 0f; time < InsideSeconds || !stalker.Gone; time += Time.deltaTime)
            {
                Live();
                if (stalker.Mind.Mood == Mood.Attack)
                {
                    caught = true;
                    break;
                }
                if (!dropped && time > GlassAt)
                {
                    dropped = true;
                    // the kitchen, wherever that is: past the door
                    Vector3 glass = Vector3.Lerp(centre, door, 0.85f);
                    GameAudio.PlayAt(GameAudio.Glass, glass, 1f);
                    stalker.Hear(glass);
                    screen.Say(string.Empty, "It follows sound.", 3.5f);
                }
                // it goes only when it has lost interest, never in the middle of a hunt
                if (time > InsideSeconds && (stalker.Mind.Mood == Mood.Wander || stalker.Mind.Mood == Mood.Lured || stalker.Mind.Mood == Mood.Listen)) stalker.SendAway();
                yield return null;
            }
            hunts += stalker.TimesHunting;
            Destroy(stalker.gameObject, caught ? 0.4f : 0f);
            if (!caught) break;

            GameAudio.Play(GameAudio.Shriek, 1f, 0.7f);
            Buzz();
            screen.FadeTo(true, 0.15f);
            yield return Wait(2.5f);
            screen.Card(string.Empty, "Moving is louder than you think.");
            yield return Wait(3f);
            screen.Card(string.Empty, string.Empty);
            screen.FadeTo(false, 1.5f);
        }
        GameAudio.PlayAt(GameAudio.DryFire, door, 0.8f, 0.4f);
        yield return Wait(4f);
    }

    float nextBeat;
    bool reliefSeen;

    // one frame of sharing the room with it
    void Live()
    {
        stalker.Live(speed, Crouched);
        Mood mood = stalker.Mind.Mood;
        bool danger = mood == Mood.Hunt || mood == Mood.Listen || mood == Mood.Relief;
        if (danger)
        {
            dangerTime += Time.deltaTime;
            if (Still) stillTime += Time.deltaTime;
        }
        // the heart keeps time with how sure it is
        float fear = Mathf.Max(stalker.Mind.Suspicion, mood == Mood.Hunt ? 1f : 0f);
        if (Time.time >= nextBeat && fear > 0.1f)
        {
            nextBeat = Time.time + Mathf.Lerp(1.3f, 0.42f, fear);
            GameAudio.Play(GameAudio.Heartbeat, 0.4f + 0.6f * fear, 0.9f);
            if (fear > 0.8f) Buzz();
        }
        if (PostFX.Instance != null) PostFX.Instance.SetDanger(fear * 0.8f);
        if (mood == Mood.Relief && !reliefSeen)
        {
            reliefSeen = true;
            screen.Say(string.Empty, "Don't. Move.", ReliefWords);
        }
    }

    const float ReliefWords = StalkerMind.ReliefSeconds;

    IEnumerator Knock()
    {
        if (PostFX.Instance != null) PostFX.Instance.SetDanger(0f);
        Vector3 hand = door + Vector3.up * 1.2f;
        yield return Knocks(hand, 3);
        yield return Wait(0.55f);
        yield return Knocks(hand, 2);
        yield return Wait(1.5f);
        yield return Line("KAMALA, from next door", "Please. It's Kamala, from next door. Open up.", 4f);
        yield return Line("KAMALA", "They got my husband. I can hear them on the stairs.", 4f);

        bool answered = false, open = false;
        screen.Ask("OPEN THE DOOR", "KEEP IT SHUT", true, first =>
        {
            open = first;
            answered = true;
        });
        // doing nothing is also an answer
        float step = 0f;
        for (float left = KnockSeconds; left > 0f && !answered; left -= Time.deltaTime)
        {
            screen.SetClock(left / KnockSeconds);
            step -= Time.deltaTime;
            if (step <= 0f)
            {
                step = Mathf.Lerp(0.3f, 0.9f, left / KnockSeconds);
                GameAudio.PlayAt(GameAudio.Footstep, door + Vector3.up * 0.2f, Mathf.Lerp(1f, 0.4f, left / KnockSeconds), 0.6f);
            }
            yield return null;
        }
        screen.EndQuestion();
        StoryChoices.Make(ChoiceId.Knock, open);

        if (open) yield return LetIn();
        else yield return KeptOut(hand);
        yield return Finish(open);
    }

    IEnumerator LetIn()
    {
        GameAudio.PlayAt(GameAudio.DryFire, door, 1f, 0.45f);
        screen.FadeTo(true, 0.3f);
        yield return Wait(1f);
        Vector3 way = centre - door;
        way.y = 0f;
        // inside the room, an arm's length from the door
        Vector3 spot = door + way.normalized * Mathf.Min(0.9f, way.magnitude * 0.4f);
        visitor = new GameObject("Visitor");
        StoryLight.PlainRoom();
        float turn = Quaternion.LookRotation(way).eulerAngles.y;
        StoryActor kamala = StoryActor.Person(StoryScript.Kamala, visitor.transform, spot, turn, StoryPose.Stand, true, false, Resources.Load<Shader>("Shaders/StoryLit"));
        screen.FadeTo(false, 1f);
        yield return Wait(1.5f);
        if (kamala != null) kamala.Talk();
        yield return Line("KAMALA", "Thank you. Breathe. You're shaking.", 4f);
        yield return Line("KAMALA", "I was a nurse. Let me look at you.", 4f);
        if (kamala != null) kamala.Rest();
        yield return Wait(1f);
        yield return Line(string.Empty, "She looks at your arm, not your face.", 4f);
        yield return Line(string.Empty, "Her left sleeve is wet.", 4f);
    }

    IEnumerator KeptOut(Vector3 hand)
    {
        yield return Wait(1.5f);
        yield return Knocks(hand, 3);
        yield return Wait(4f);
        yield return Line("KAMALA", "I can see your feet under the door.", 4.5f);
        yield return Wait(3f);
        GameAudio.PlayAt(GameAudio.Shriek, door + Vector3.up, 0.5f, 0.6f);
        yield return Wait(2.5f);
    }

    IEnumerator Finish(bool open)
    {
        screen.FadeTo(true, 2.5f);
        yield return Wait(3f);
        GameAudio.Play(GameAudio.Ring, 0.4f);
        yield return Wait(2f);
        yield return Line(string.Empty, "Mira isn't answering.", 3.5f);

        Nature nature = Instinct.Read(dangerTime > 0f ? stillTime / dangerTime : 1f, open, hunts);
        Track.Event("night_end", "opened", open, "nature", nature.ToString(), "hunted", hunts);
        PlayerPrefs.SetInt(DoneKey, 1);
        PlayerPrefs.SetInt(NatureKey, (int)nature);
        PlayerPrefs.Save();
        LightsUp();
        GameAudio.Play(GameAudio.Impact, 0.8f, 0.5f);
        screen.Card(Instinct.Name(nature).ToUpper(), Instinct.Line(nature));
        screen.End("Someone knocked on my door last night, in my real room. I " + (open ? "opened it." : "kept it shut.") + " What would you do?\n" + ShareChallenge.GameLink, Leave);
    }

    // ---------- Pieces ----------

    IEnumerator Knocks(Vector3 where, int count)
    {
        for (int i = 0; i < count; i++)
        {
            GameAudio.PlayAt(GameAudio.Knock, where, 1f, Random.Range(0.96f, 1.04f));
            yield return Wait(0.42f);
        }
    }

    IEnumerator Line(string speaker, string words, float seconds)
    {
        screen.Say(speaker, words, seconds);
        yield return Wait(seconds + 0.4f);
    }

    static WaitForSeconds Wait(float seconds) => new WaitForSeconds(seconds);

    static void Buzz()
    {
#if UNITY_ANDROID || UNITY_IOS
        if (GameSettings.Vibration) Handheld.Vibrate();
#endif
    }

    static void LightsUp()
    {
        if (PostFX.Instance == null) return;
        PostFX.Instance.SetDark(false);
        PostFX.Instance.SetDanger(0f);
    }
}

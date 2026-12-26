using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The first night of the story. A power cut, the street screaming outside, something breathing behind the wall, two
// of the dead in the room, a phone that rings at the worst moment, and a neighbour at the door. There is no weapon in
// it and nothing to kill: the player has only their own body to survive with, holding still, getting low and moving
// slowly in their real room. Every line is spoken in Nepali; the words on screen stay English.
public class NightOne : GameSystem
{
    const string DoneKey = "Night1_Done", NatureKey = "Night1_Nature";
    const float QuietSeconds = 14f;
    // held still for this long in all, and the breath behind the wall moves on
    const float BreathSeconds = 9f;
    const float InsideSeconds = 62f, PhoneAt = 13f, GlassAt = 26f, SecondAt = 31f;
    // how long the phone can ring before they stop wondering what the noise is
    const float RingSeconds = 3.5f;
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
    readonly List<Stalker> stalkers = new List<Stalker>();
    GameObject visitor, phoneBell;
    AudioSource outside;
    float outsideLoud;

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
        if (outside != null) outside.volume = Mathf.MoveTowards(outside.volume, outsideLoud, Time.deltaTime * 0.2f);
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
        yield return Line("MIRA", "Still at school. Exams. Did you eat, or is it night shift again?", 4.5f, "n1m1", Heard.Phone);
        yield return Line("MIRA", "Fine, don't tell me. Did you lock our door this time?", 4f, "n1m2", Heard.Phone);
        screen.Say(string.Empty, "Point at your real door and tap.", 600f);
        while (!screen.Tapped) yield return null;
        MarkDoor();
        standingHeight = eye.position.y;
        centre = new Vector3(eye.position.x, ARWorld.FloorY, eye.position.z);
        GameAudio.PlayAt(GameAudio.DryFire, door, 1f, 0.5f);
        // the line goes dead in the middle of it
        AudioSource cut = Voice("n1m3", Heard.Phone, default);
        screen.Say("MIRA", "Good. Because there's somebody outside the", 3.6f);
        yield return Wait(cut != null ? cut.clip.length * 0.82f : 3.4f);
        if (cut != null) Destroy(cut.gameObject);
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
        yield return Line(string.Empty, "Power cut. It happens.", 3.5f, "n1n1");
        // then the street, through the window: it is happening everywhere at once
        Outside();
        outsideLoud = 0.6f;
        yield return Wait(QuietSeconds * 0.5f);
        outsideLoud = 0.25f;
        // on the stairs, coming up
        for (int i = 0; i < 6; i++)
        {
            GameAudio.PlayAt(GameAudio.Footstep, door + Vector3.up * 0.2f, 0.35f + i * 0.08f, 0.55f);
            yield return Wait(i % 2 == 0 ? 0.7f : 1.15f);
        }
        yield return Wait(2f);
    }

    // the screaming in the street, on the far side of the room from the door
    void Outside()
    {
        AudioClip clip = Resources.Load<AudioClip>("StorySounds/Street");
        if (clip == null) return;
        Vector3 away = centre - door;
        away.y = 0f;
        away = away.sqrMagnitude < 0.01f ? Vector3.back : away.normalized;
        GameObject window = new GameObject("Outside");
        window.transform.position = centre + away * 4f + Vector3.up * 1.5f;
        outside = window.AddComponent<AudioSource>();
        GameAudio.Make3D(outside);
        outside.spread = 120f;
        // through glass and brick only the low part of a scream arrives
        window.AddComponent<AudioLowPassFilter>().cutoffFrequency = 1100f;
        outside.clip = clip;
        outside.loop = true;
        outside.volume = 0f;
        outside.Play();
    }

    // It moves along the wall from one side of the head to the other. It only goes once the player has held still
    // for long enough in all; every flinch stops it where it is.
    IEnumerator Breath()
    {
        outsideLoud = 0.08f;
        GameObject mouth = new GameObject("Breath");
        AudioSource source = mouth.AddComponent<AudioSource>();
        GameAudio.Make3D(source);
        source.clip = GameAudio.Breath;
        source.loop = true;
        source.volume = 0f;
        source.Play();
        Whisper("Hold still.", 4f, "n1n2");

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
        yield return Line(string.Empty, "It's gone.", 2.5f, "n1n3");
        yield return Wait(2.5f);
    }

    // the same thing, on this side of the wall. Then the phone, and then another one.
    IEnumerator Inside()
    {
        outsideLoud = 0.12f;
        bool rang = false;
        while (true)
        {
            caught = false;
            Vector3 behind = eye.forward;
            behind.y = 0f;
            behind = behind.sqrMagnitude < 0.01f ? Vector3.forward : behind.normalized;
            Vector3 spot = eye.position - behind * 2.6f;
            spot.y = ARWorld.FloorY;
            // with its back to the player, so whoever turns round sees it first
            Stalker first = Stalker.Enter(eye, spot, -behind, centre, door, Spawner.GroanClip());
            if (first == null) yield break;
            stalkers.Add(first);
            GameAudio.PlayAt(GameAudio.Footstep, spot, 0.8f, 0.5f);
            if (hunts == 0) Whisper("Behind you. Turn slowly.", 4f, "n1n4");
            else Whisper("Again. Slower. Get low.", 4f, "n1n5");

            bool dropped = false, second = false;
            Coroutine phone = null;
            for (float time = 0f; time < InsideSeconds || stalkers.Count > 0; time += Time.deltaTime)
            {
                Live();
                if (caught) break;
                // Mira, calling back. Only the once: a second time would be a trick, not a night.
                if (!rang && time > PhoneAt)
                {
                    rang = true;
                    phone = StartCoroutine(Phone());
                }
                if (!dropped && time > GlassAt)
                {
                    dropped = true;
                    // the kitchen, wherever that is: past the door
                    Vector3 glass = Vector3.Lerp(centre, door, 0.85f);
                    GameAudio.PlayAt(GameAudio.Glass, glass, 1f);
                    foreach (Stalker one in stalkers) one.Hear(glass);
                    Whisper("It follows sound.", 3.5f, "n1n6");
                }
                if (!second && time > SecondAt)
                {
                    second = true;
                    Another();
                }
                // they go only when they have lost interest, never in the middle of a hunt
                if (time > InsideSeconds)
                {
                    foreach (Stalker one in stalkers)
                        if (one.Mind.Mood == Mood.Wander || one.Mind.Mood == Mood.Lured || one.Mind.Mood == Mood.Listen) one.SendAway();
                    stalkers.RemoveAll(one =>
                    {
                        if (!one.Gone) return false;
                        hunts += one.TimesHunting;
                        Destroy(one.gameObject);
                        return true;
                    });
                }
                yield return null;
            }
            if (!caught) break;

            if (phone != null) StopCoroutine(phone);
            HangUp();
            foreach (Stalker one in stalkers)
            {
                hunts += one.TimesHunting;
                Destroy(one.gameObject, 0.4f);
            }
            stalkers.Clear();
            GameAudio.Play(GameAudio.Shriek, 1f, 0.7f);
            Buzz();
            screen.FadeTo(true, 0.15f);
            yield return Wait(2.5f);
            screen.Card(string.Empty, "Moving is louder than you think.");
            Voice("n1n10", Heard.Mind, default);
            yield return Wait(3.5f);
            screen.Card(string.Empty, string.Empty);
            screen.FadeTo(false, 1.5f);
        }
        GameAudio.PlayAt(GameAudio.DryFire, door, 0.8f, 0.4f);
        yield return Wait(4f);
    }

    // the second one comes in through the door the first one is being drawn to
    void Another()
    {
        Vector3 inward = centre - door;
        inward.y = 0f;
        inward = inward.sqrMagnitude < 0.01f ? Vector3.back : inward.normalized;
        Vector3 spot = door + inward * 0.4f;
        spot.y = ARWorld.FloorY;
        GameAudio.PlayAt(GameAudio.DryFire, door, 0.9f, 0.35f);
        Stalker two = Stalker.Enter(eye, spot, inward, centre, door, Spawner.GroanClip(), ZombieType.Runner);
        if (two == null) return;
        stalkers.Add(two);
        GameAudio.PlayAt(GameAudio.Footstep, spot, 0.9f, 0.6f);
        Whisper("There are two.", 3f, "n1n8");
    }

    // ringing, loud, in the player's hand, with two of them in the room
    IEnumerator Phone()
    {
        bool declined = false;
        phoneBell = new GameObject("Phone");
        AudioSource ring = phoneBell.AddComponent<AudioSource>();
        ring.spatialBlend = 0f;
        ring.clip = GameAudio.Ring;
        ring.loop = true;
        ring.volume = 0.9f;
        ring.Play();
        Buzz();
        Whisper("Cut it. Now!", 2.5f, "n1n9");
        screen.Ringing("MIRA", () => declined = true);
        float next = 0f;
        for (float rung = 0f; !declined && rung < RingSeconds * 2f; rung += Time.deltaTime)
        {
            screen.SetClock(1f - rung / RingSeconds);
            next -= Time.deltaTime;
            if (next <= 0f)
            {
                next = 1f;
                foreach (Stalker one in stalkers)
                {
                    // at first they only come to see what the noise is; let it ring and they know
                    if (rung < RingSeconds) one.Hear(BesidePlayer(one));
                    else one.Alarm();
                }
            }
            yield return null;
        }
        HangUp();
        yield return Wait(1.5f);
        screen.Say("MIRA, message", declined ? "Why did you cut me? Call me back." : "Pick up. Please pick up.", 4f);
    }

    void HangUp()
    {
        screen.EndQuestion();
        if (phoneBell != null) Destroy(phoneBell);
        phoneBell = null;
    }

    // where the noise draws one of them: right up to the player, but not into them
    Vector3 BesidePlayer(Stalker one)
    {
        Vector3 from = one.transform.position - eye.position;
        from.y = 0f;
        from = from.sqrMagnitude < 0.01f ? Vector3.forward : from.normalized;
        Vector3 stop = eye.position + from * 1.1f;
        stop.y = ARWorld.FloorY;
        return stop;
    }

    float nextBeat;
    bool reliefSeen;

    // one frame of sharing the room with them
    void Live()
    {
        float fear = 0f;
        bool danger = false;
        foreach (Stalker one in stalkers)
        {
            one.Live(speed, Crouched);
            Mood mood = one.Mind.Mood;
            if (mood == Mood.Attack) caught = true;
            danger |= mood == Mood.Hunt || mood == Mood.Listen || mood == Mood.Relief;
            fear = Mathf.Max(fear, Mathf.Max(one.Mind.Suspicion, mood == Mood.Hunt ? 1f : 0f));
            if (mood == Mood.Relief && !reliefSeen)
            {
                reliefSeen = true;
                Whisper("Don't. Move.", ReliefWords, "n1n7");
            }
        }
        if (danger)
        {
            dangerTime += Time.deltaTime;
            if (Still) stillTime += Time.deltaTime;
        }
        // the heart keeps time with how sure they are
        if (Time.time >= nextBeat && fear > 0.1f)
        {
            nextBeat = Time.time + Mathf.Lerp(1.3f, 0.42f, fear);
            GameAudio.Play(GameAudio.Heartbeat, 0.4f + 0.6f * fear, 0.9f);
            if (fear > 0.8f) Buzz();
        }
        if (PostFX.Instance != null) PostFX.Instance.SetDanger(fear * 0.8f);
    }

    const float ReliefWords = StalkerMind.ReliefSeconds;

    IEnumerator Knock()
    {
        outsideLoud = 0f;
        if (PostFX.Instance != null) PostFX.Instance.SetDanger(0f);
        Vector3 hand = door + Vector3.up * 1.2f;
        yield return Knocks(hand, 3);
        yield return Wait(0.55f);
        yield return Knocks(hand, 2);
        yield return Wait(1.5f);
        yield return Line("KAMALA, from next door", "Please. It's Kamala, from next door. Open up.", 4f, "n1k1", Heard.Door, hand);
        yield return Line("KAMALA", "They got my husband. I can hear them on the stairs.", 4f, "n1k2", Heard.Door, hand);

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
        Vector3 mouth = spot + Vector3.up * 1.55f;
        visitor = new GameObject("Visitor");
        StoryLight.PlainRoom();
        float turn = Quaternion.LookRotation(way).eulerAngles.y;
        StoryActor kamala = StoryActor.Person(StoryScript.Kamala, visitor.transform, spot, turn, StoryPose.Stand, true, false, Resources.Load<Shader>("Shaders/StoryLit"));
        screen.FadeTo(false, 1f);
        yield return Wait(1.5f);
        if (kamala != null) kamala.Talk();
        yield return Line("KAMALA", "Thank you. Breathe. You're shaking.", 4f, "n1k3", Heard.Room, mouth);
        yield return Line("KAMALA", "I was a nurse. Let me look at you.", 4f, "n1k4", Heard.Room, mouth);
        if (kamala != null) kamala.Rest();
        yield return Wait(1f);
        yield return Line(string.Empty, "She looks at your arm, not your face.", 4f, "n1n11");
        yield return Line(string.Empty, "Her left sleeve is wet.", 4f, "n1n12");
    }

    IEnumerator KeptOut(Vector3 hand)
    {
        yield return Wait(1.5f);
        yield return Knocks(hand, 3);
        yield return Wait(4f);
        yield return Line("KAMALA", "I can see your feet under the door.", 4.5f, "n1k5", Heard.Door, hand);
        yield return Wait(2f);
        GameAudio.PlayAt(GameAudio.Shriek, door + Vector3.up, 0.5f, 0.6f);
        yield return Wait(1.5f);
        yield return Siege(hand);
    }

    // then the rest of them find the door, and it holds, just
    IEnumerator Siege(Vector3 hand)
    {
        AudioClip clip = Resources.Load<AudioClip>("StorySounds/Siege");
        GameObject held = new GameObject("Siege");
        held.transform.position = hand;
        AudioSource crowd = held.AddComponent<AudioSource>();
        GameAudio.Make3D(crowd);
        crowd.minDistance = 2f;
        held.AddComponent<AudioLowPassFilter>().cutoffFrequency = 2200f;
        crowd.clip = clip;
        crowd.loop = true;
        crowd.volume = 0f;
        if (clip != null) crowd.Play();
        for (float time = 0f, bang = 0f; time < 8f; time += Time.deltaTime)
        {
            crowd.volume = Mathf.Min(1f, time / 1.5f);
            bang -= Time.deltaTime;
            if (bang <= 0f)
            {
                bang = Random.Range(0.5f, 1.3f);
                GameAudio.PlayAt(GameAudio.Knock, hand + Random.insideUnitSphere * 0.3f, 1f, Random.Range(0.6f, 0.8f));
                if (Random.value < 0.5f) Buzz();
            }
            yield return null;
        }
        for (float time = 0f; time < 3f; time += Time.deltaTime)
        {
            crowd.volume = 1f - time / 3f;
            yield return null;
        }
        Destroy(held);
        yield return Wait(1.5f);
    }

    IEnumerator Finish(bool open)
    {
        screen.FadeTo(true, 2.5f);
        yield return Wait(3f);
        GameAudio.Play(GameAudio.Ring, 0.4f);
        yield return Wait(2f);
        yield return Line(string.Empty, "Mira isn't answering.", 3.5f, "n1n13");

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

    // how a voice reaches the player: their own head, down the phone, through the door, or from someone in the room
    enum Heard { Mind, Phone, Door, Room }

    // the words stay up for as long as they are spoken, and the night waits for them
    IEnumerator Line(string speaker, string words, float seconds, string voice = null, Heard heard = Heard.Mind, Vector3 at = default)
    {
        AudioSource said = Voice(voice, heard, at);
        float shown = said != null ? Mathf.Max(seconds, said.clip.length + 0.3f) : seconds;
        screen.Say(speaker, words, shown);
        yield return Wait(shown + 0.4f);
    }

    // a thought, over whatever else is happening
    void Whisper(string words, float seconds, string voice)
    {
        AudioSource said = Voice(voice, Heard.Mind, default);
        screen.Say(string.Empty, words, said != null ? Mathf.Max(seconds, said.clip.length + 0.3f) : seconds);
    }

    // the Nepali recording of a line, from StoryVoices; null when there isn't one yet
    AudioSource Voice(string id, Heard heard, Vector3 at)
    {
        AudioClip clip = string.IsNullOrEmpty(id) ? null : Resources.Load<AudioClip>("StoryVoices/" + id);
        if (clip == null) return null;
        GameObject holder = new GameObject("Voice " + id);
        AudioSource source = holder.AddComponent<AudioSource>();
        source.playOnAwake = false;
        if (heard == Heard.Door || heard == Heard.Room)
        {
            holder.transform.position = at;
            GameAudio.Make3D(source);
            source.minDistance = 2.5f;
        }
        else source.spatialBlend = 0f;
        if (heard == Heard.Phone)
        {
            holder.AddComponent<AudioHighPassFilter>().cutoffFrequency = 550f;
            holder.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3000f;
        }
        // a door between them takes the top off a voice
        if (heard == Heard.Door) holder.AddComponent<AudioLowPassFilter>().cutoffFrequency = 1700f;
        source.clip = clip;
        source.volume = heard == Heard.Mind ? 0.85f : 1f;
        source.Play();
        Destroy(holder, clip.length + 0.2f);
        return source;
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

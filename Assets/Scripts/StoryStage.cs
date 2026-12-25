using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The film set for one story scene: its camera, lights and people, on a set built by StorySets. It stands
// far below the scanned room, so neither can be seen from the other. The set's local axes: the camera
// looks along +z, people face -z.
public class StoryStage : MonoBehaviour
{
    // an unused layer; the story camera films only this
    const int Layer = 30;
    static readonly Vector3 Place = new Vector3(0f, -300f, 0f);
    // the part of the screen's height between the film bars
    public const float PictureBottom = 0.24f, PictureTop = 0.94f;

    public struct Lamp
    {
        public Vector3 position;
        public float reach;
        public Color color;
        // 0 steady, 1 a tube on its way out, 2 fire, 3 the red and blue of a siren, 4 an alarm light
        public int flicker;
    }

    // where someone in the cast stands
    public struct Mark
    {
        public Vector3 position;
        public float turn;
        public StoryPose pose;
    }

    Shader shader;
    Camera view;
    StorySets set;
    readonly List<StoryActor> people = new List<StoryActor>();
    readonly List<StoryActor> dead = new List<StoryActor>();
    readonly List<StoryActor> crowd = new List<StoryActor>();
    // everyone, for the shadows at their feet
    readonly List<StoryActor> all = new List<StoryActor>();
    System.Comparison<StoryActor> byDepth;
    readonly Lamp[] lamps = new Lamp[4];
    readonly Vector4[] lampPositions = new Vector4[4], lampColors = new Vector4[4], feet = new Vector4[4];

    // the shot on now: from, looking at, and how it drifts
    Vector3 shotFrom, shotAt, shotDrift, wideFrom, wideAt, wideDrift;
    Vector3 cutFrom, cutAt, cutDrift;
    bool hasCut;
    float shotAge, shake;
    int shots;
    StoryActor closeOn;
    bool closeOnSpeaker;

    public Camera View => view;

    public static StoryStage Create(StoryScene scene)
    {
        GameObject root = new GameObject("StoryStage");
        root.transform.position = Place;
        StoryStage stage = root.AddComponent<StoryStage>();
        stage.shader = Resources.Load<Shader>("Shaders/StoryLit");
        stage.Build(scene);
        return stage;
    }

    void Build(StoryScene scene)
    {
        GameObject cameraObject = new GameObject("StoryCamera");
        cameraObject.transform.SetParent(transform, false);
        view = cameraObject.AddComponent<Camera>();
        view.cullingMask = 1 << Layer;
        view.clearFlags = CameraClearFlags.SolidColor;
        view.nearClipPlane = 0.1f;
        view.farClipPlane = 90f;
        // of the strip between the bars, which is about three times as wide as it is tall
        view.fieldOfView = 30f;
        view.allowHDR = false;
        view.depth = 50f;
        UniversalAdditionalCameraData data = view.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;
        data.renderShadows = false;
        data.requiresDepthTexture = false;
        data.requiresColorTexture = false;
        data.allowXRRendering = false;

        set = new StorySets(this, shader, scene);
        Mark[] marks = set.Build();

        bool infected = scene.place == StoryPlace.Street;
        for (int i = 0; i < scene.cast.Length && i < marks.Length; i++)
        {
            StoryActor actor = StoryActor.Person(scene.cast[i], transform, marks[i].position, marks[i].turn, marks[i].pose, scene.sad, infected, shader);
            if (actor == null) continue;
            people.Add(actor);
            if (scene.panic && scene.place == StoryPlace.Corridor) actor.RunIn(5.5f);
        }
        all.AddRange(people);
        all.AddRange(dead);
        all.AddRange(crowd);
        foreach (Transform part in GetComponentsInChildren<Transform>(true)) part.gameObject.layer = Layer;
        Light();
        FitLens();
        Frame(null);
    }

    // ---------- Set dressing, called by StorySets ----------

    public void Atmosphere(Color fog, float density, Color sky, Color ground)
    {
        view.backgroundColor = fog;
        Shader.SetGlobalVector("_StoryFog", new Vector4(fog.r, fog.g, fog.b, density));
        Shader.SetGlobalVector("_StorySky", sky);
        Shader.SetGlobalVector("_StoryGround", ground);
    }

    public void Lamps(params Lamp[] scenery)
    {
        for (int i = 0; i < lamps.Length && i < scenery.Length; i++) lamps[i] = scenery[i];
    }

    public void Corpse(ZombieType type, Vector3 position, float turn, float scale, string state, bool shuffling)
    {
        StoryActor zombie = StoryActor.Zombie(type, transform, position, turn, scale, state, shuffling, shader);
        if (zombie != null) dead.Add(zombie);
    }

    // one of the dead at a run
    public void Chaser(ZombieType type, float scale, Vector3 from, Vector3 to, float speed, float start)
    {
        StoryActor zombie = StoryActor.Zombie(type, transform, from, 180f, scale, "Z_Run_InPlace", false, shader);
        if (zombie == null) return;
        zombie.Run(from, to, speed, start, true);
        dead.Add(zombie);
    }

    // someone from the town, running for their life
    public void Fleeing(int who, string clip, Vector3 from, Vector3 to, float speed, float start, bool comesBack)
    {
        StoryActor person = StoryActor.Civilian(who, transform, from, 180f, clip, shader);
        if (person == null) return;
        person.Run(from, to, speed, start, comesBack);
        crowd.Add(person);
    }

    // someone from the town who stays where they are
    public void Bystander(int who, string clip, Vector3 position, float turn)
    {
        StoryActor person = StoryActor.Civilian(who, transform, position, turn, clip, shader);
        if (person != null) crowd.Add(person);
    }

    // where the camera cuts to for the second line when nobody is there to say it
    public void Cut(Vector3 from, Vector3 at, Vector3 drift)
    {
        hasCut = true;
        cutFrom = from;
        cutAt = at;
        cutDrift = drift;
    }

    // the shot that shows the whole place
    public void Wide(Vector3 from, Vector3 at, Vector3 drift, float shaking = 0f)
    {
        wideFrom = from;
        wideAt = at;
        wideDrift = drift;
        shake = shaking;
    }

    // ---------- Camera ----------

    // Films a line: close on whoever says it when they're here, or on someone hearing it over the radio.
    // The first shot is the place itself, held for the first line. True when the speaker is in the scene.
    public bool Frame(string character)
    {
        StoryActor speaker = character == null ? null : people.Find(person => person.Character == character);
        foreach (StoryActor person in people)
        {
            if (person == speaker) person.Talk();
            else person.Rest();
        }

        StoryActor subject = speaker != null ? speaker : people.Count > 0 ? people[shots % people.Count] : null;
        closeOn = shots > 1 ? subject : null;
        closeOnSpeaker = speaker != null;
        if (shots == 0) StartShot(wideFrom, wideAt, wideDrift);
        else if (hasCut && subject == null && shots == 2) StartShot(cutFrom, cutAt, cutDrift);
        Reframe();
        shots++;
        return speaker != null;
    }

    // nobody speaks: stay on someone who was asked and isn't answering, or on the shot there already is
    public void Hold(string asked)
    {
        foreach (StoryActor person in people) person.Rest();
        StoryActor listener = asked == null ? null : people.Find(person => person.Character != asked);
        if (listener == null) return;
        closeOn = listener;
        closeOnSpeaker = false;
        Reframe();
        shots++;
    }

    // points a close-up at where the face is now
    public void Reframe()
    {
        if (closeOn != null) CloseUp(closeOn, closeOnSpeaker);
    }

    void CloseUp(StoryActor subject, bool speaking)
    {
        Vector3 face = transform.InverseTransformPoint(subject.Face);
        // from in front of them, a little to one side and then the other
        float side = shots % 2 == 0 ? 17f : -15f;
        // someone infected gets no closer than this; they'll do the rest
        float distance = subject.Infected ? 2.6f : speaking ? 1.15f : 1.5f;
        Vector3 forward = subject.transform.localRotation * Vector3.forward;
        // the other side when somebody stands in the way
        if (Clearance(subject, face, Quaternion.Euler(0f, side, 0f) * forward * distance) < 0.4f
            && Clearance(subject, face, Quaternion.Euler(0f, -side, 0f) * forward * distance) > 0.4f) side = -side;
        Vector3 toward = Quaternion.Euler(0f, side, 0f) * forward;
        // aim at the chin, which leaves a little air over the head
        StartShot(face + toward * distance + Vector3.up * 0.03f, face + Vector3.down * (0.07f * distance), -toward * 0.02f);
    }

    // how near anyone else comes to the line between a face and a camera this far in front of it
    float Clearance(StoryActor subject, Vector3 face, Vector3 toCamera)
    {
        float nearest = float.MaxValue;
        foreach (StoryActor person in people)
        {
            if (person == subject) continue;
            Vector3 other = transform.InverseTransformPoint(person.Face) - face;
            other.y = 0f;
            float along = Mathf.Clamp01(Vector3.Dot(other, toCamera) / toCamera.sqrMagnitude);
            nearest = Mathf.Min(nearest, (other - toCamera * along).magnitude);
        }
        return nearest;
    }

    // how loud the voice is right now, 0 to 1; mouths open with it
    public void Voice(float loudness)
    {
        foreach (StoryActor person in people) person.Loudness = loudness;
    }

    public void CloseMouths()
    {
        foreach (StoryActor person in people) person.CloseMouth();
    }

    void StartShot(Vector3 from, Vector3 at, Vector3 drift)
    {
        shotFrom = from;
        shotAt = at;
        shotDrift = drift;
        shotAge = 0f;
        MoveCamera();
    }

    // draws only what shows between the film bars, with a sliver under each so rounding can't leave a gap
    void FitLens()
    {
        view.rect = new Rect(0f, PictureBottom - 0.004f, 1f, PictureTop - PictureBottom + 0.008f);
    }

    void LateUpdate()
    {
        shotAge += Time.unscaledDeltaTime;
        MoveCamera();
        Light();
    }

    void MoveCamera()
    {
        // the drift slows to a stop, so a shot can wait for the player as long as it likes
        Vector3 from = shotFrom + shotDrift * (10f * (1f - Mathf.Exp(-shotAge * 0.1f)));
        // held by hand, never quite still
        float now = Time.unscaledTime;
        float sway = 0.012f + shake * 0.016f;
        float speed = 0.5f + shake * 2.5f;
        Vector3 hand = new Vector3(Mathf.PerlinNoise(now * speed, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, now * speed) - 0.5f, 0f) * sway;
        view.transform.localPosition = from + hand;
        view.transform.LookAt(transform.TransformPoint(shotAt + hand * 0.5f));
    }

    // ---------- Light ----------

    void Light()
    {
        float now = Time.unscaledTime;
        for (int i = 0; i < lamps.Length; i++)
        {
            float power = 1f;
            Color color = lamps[i].color;
            if (lamps[i].flicker == 1) power = Mathf.PerlinNoise(now * 9f, i * 3.1f) > 0.32f ? 1f : 0.35f;
            else if (lamps[i].flicker == 2) power = 0.75f + 0.5f * Mathf.PerlinNoise(now * 6f, i * 3.1f);
            // both turn about once a second, slow enough not to be a strobe
            else if (lamps[i].flicker == 3)
            {
                float turn = Mathf.Sin(now * 6f);
                power = 0.25f + 0.75f * Mathf.Abs(turn);
                color = turn > 0f ? new Color(color.r, color.g * 0.2f, color.b * 0.15f) : new Color(color.r * 0.1f, color.g * 0.35f, color.b);
            }
            else if (lamps[i].flicker == 4) power = 0.6f + 0.4f * Mathf.Sin(now * 5f);
            Vector3 position = transform.TransformPoint(lamps[i].position);
            lampPositions[i] = new Vector4(position.x, position.y, position.z, 1f / Mathf.Max(lamps[i].reach, 0.01f));
            lampColors[i] = (Vector4)color * power;
        }
        for (int i = 0; i < feet.Length; i++)
        {
            StoryActor stander = Nearest(i);
            Vector3 position = stander != null ? stander.transform.position : Vector3.down * 1000f;
            feet[i] = new Vector4(position.x, position.y, position.z, 0.6f);
        }
        Shader.SetGlobalVectorArray("_StoryLightPosition", lampPositions);
        Shader.SetGlobalVectorArray("_StoryLightColor", lampColors);
        Shader.SetGlobalVectorArray("_StoryFeet", feet);
    }

    // the i-th nearest to the camera of everyone still in the scene; the shader has room for four
    StoryActor Nearest(int i)
    {
        byDepth ??= (a, b) => Depth(a).CompareTo(Depth(b));
        if (i == 0) all.Sort(byDepth);
        return i < all.Count && all[i].isActiveAndEnabled ? all[i] : null;
    }

    float Depth(StoryActor actor)
    {
        if (!actor.isActiveAndEnabled) return float.MaxValue;
        float ahead = actor.transform.localPosition.z - view.transform.localPosition.z;
        // those behind the camera don't need one
        return ahead < -0.5f ? 1000f - ahead : ahead;
    }

    void OnDestroy()
    {
        set?.Dispose();
    }
}

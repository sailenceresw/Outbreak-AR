using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public enum StoryPose { Stand, Crouch, Sit }

// Someone in a story scene. People are Microsoft Rocketbox characters from Resources/StoryCharacters,
// moved by the clips in Resources/StoryAnimations; the men's and women's clips fit their own skeletons.
// The dead are the game's own zombies.
public class StoryActor : MonoBehaviour
{
    const float BlendSeconds = 0.4f;
    const float ShuffleSpeed = 0.35f;
    // how near the camera the dead come before they stop, on the set's z axis
    const float ShuffleTo = 1.9f;

    static readonly Dictionary<string, Object> loaded = new Dictionary<string, Object>();
    static readonly string[] MouthShapes = { "AA_VI_10_aa", "AA_VI_13_O", "AA_VI_11_E" };
    static readonly string[] EyeShapes = { "AK_09_EyeBlinkLeft", "AK_10_EyeBlinkRight" };
    static readonly Color DeadSkin = new Color(0.76f, 0.84f, 0.7f);

    struct FaceShape
    {
        public SkinnedMeshRenderer skin;
        public int index;
        public float phase;
    }

    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    readonly Dictionary<AnimationClip, int> inputs = new Dictionary<AnimationClip, int>();
    readonly List<float> weights = new List<float>();
    readonly List<FaceShape> mouth = new List<FaceShape>();
    readonly List<FaceShape> eyes = new List<FaceShape>();
    int current = -1;
    Transform hips, head;
    Vector3 hipsStart;
    StoryPose pose;
    bool sad, shuffling, walks, talking;
    // someone running through the shot: from here to there, and round again
    bool running, returns;
    // running to their place in the scene, and for how long yet the run is still blending out
    bool arriving;
    bool jogging;
    float settling;
    Vector3 runFrom, runTo;
    float runSpeed, covered;
    float openness, nextBlink;

    public string Character { get; private set; }
    // of the voice speaking their line; 1 when there is no recording to follow
    public float Loudness { get; set; } = 1f;
    // a person who has turned
    public bool Infected => walks;

    // where a close-up should look
    public Vector3 Face => head != null ? head.position + Vector3.up * 0.07f : transform.position + Vector3.up * 1.6f;

    // ---------- People ----------

    // model, how tall next to the original, and whose clips and textures it uses
    static bool Casting(string character, out string gender, out float scale)
    {
        gender = character == StoryScript.Mira || character == StoryScript.Asha || character == StoryScript.Kamala ? "f_" : "m_";
        // the two teenagers are a little shorter than the adults they were modelled as
        scale = character == StoryScript.Mira ? 0.92f : character == StoryScript.Suraj ? 0.96f : 1f;
        return System.Array.IndexOf(StoryScript.Characters, character) >= 0;
    }

    // null when the character isn't in the game's files
    public static StoryActor Person(string character, Transform parent, Vector3 position, float turn, StoryPose pose,
        bool sad, bool infected, Shader shader)
    {
        // Kamala is played by one of the townspeople
        GameObject model = Load<GameObject>("StoryCharacters/" + (character == StoryScript.Kamala ? "Town1" : character));
        if (model == null || !Casting(character, out string gender, out float scale)) return null;

        StoryActor actor = Spawn(model, parent, position, turn, scale);
        actor.Character = character;
        actor.pose = pose;
        actor.sad = sad;
        foreach (Renderer renderer in actor.GetComponentsInChildren<Renderer>())
        {
            Material[] materials = renderer.materials;
            foreach (Material material in materials) actor.Dress(material, shader, infected);
        }
        actor.hips = actor.transform.Find("Bip01");
        actor.head = FindDeep(actor.transform, "Bip01 Head");
        if (actor.hips != null) actor.hipsStart = actor.hips.localPosition;
        actor.FindFace();
        actor.StartClips(gender);

        actor.shuffling = actor.walks = infected;
        if (infected) actor.Act("m_walk_bruised", "m_idle_nervous_01");
        else actor.Rest();
        return actor;
    }

    // someone from the town, with no lines: Rocketbox people in Resources/StoryCharacters, women first
    public const int Townspeople = 4;

    public static StoryActor Civilian(int who, Transform parent, Vector3 position, float turn, string clip, Shader shader)
    {
        who %= Townspeople;
        GameObject model = Load<GameObject>("StoryCharacters/Town" + (who + 1));
        if (model == null) return null;
        StoryActor actor = Spawn(model, parent, position, turn, 1f);
        actor.Character = string.Empty;
        foreach (Renderer renderer in actor.GetComponentsInChildren<Renderer>())
        {
            Material[] materials = renderer.materials;
            foreach (Material material in materials) actor.Dress(material, shader, false);
        }
        actor.hips = actor.transform.Find("Bip01");
        actor.head = FindDeep(actor.transform, "Bip01 Head");
        if (actor.hips != null) actor.hipsStart = actor.hips.localPosition;
        string clips = who < Townspeople / 2 ? "f_" : "m_";
        actor.StartClips(clips);
        actor.Act(clips + clip, clips + "idle_nervous_01");
        return actor;
    }

    // Runs from one place on the set to another. The start is how far along the way they are when the scene
    // opens, in metres, and can be negative; those who return start over once they're past the camera.
    public void Run(Vector3 from, Vector3 to, float speed, float start, bool comesBack)
    {
        running = true;
        returns = comesBack;
        runFrom = from;
        runTo = to;
        runSpeed = speed;
        covered = start;
        transform.localRotation = Quaternion.LookRotation(to - from);
        KeepRunning(0f);
    }

    // comes running to where they stand, from this many metres behind it
    public void RunIn(float distance)
    {
        Vector3 place = transform.localPosition;
        arriving = true;
        Act(gender + "run_fast_01");
        Run(place - transform.localRotation * Vector3.forward * distance, place, 4.7f, 0f, false);
    }

    // turns and runs, and is gone at the end of it
    public void RunAway(Vector3 to)
    {
        Act(gender + "run_fast_01");
        Run(transform.localPosition, to, 4f, 0f, false);
    }

    void KeepRunning(float step)
    {
        float length = Vector3.Distance(runFrom, runTo);
        covered += runSpeed * step;
        if (covered > length)
        {
            if (arriving)
            {
                running = arriving = false;
                settling = BlendSeconds;
                transform.localPosition = runTo;
                if (talking) Talk();
                else Rest();
                return;
            }
            if (!returns)
            {
                gameObject.SetActive(false);
                return;
            }
            covered -= length;
        }
        transform.localPosition = Vector3.LerpUnclamped(runFrom, runTo, covered / length);
    }

    static StoryActor Spawn(GameObject model, Transform parent, Vector3 position, float turn, float scale)
    {
        GameObject body = Instantiate(model, parent, false);
        body.transform.localPosition = position;
        body.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
        body.transform.localScale = model.transform.localScale * scale;
        foreach (Renderer renderer in body.GetComponentsInChildren<Renderer>())
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (renderer is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
        }
        return body.AddComponent<StoryActor>();
    }

    // Rocketbox materials are named after their pictures: f012_head wears f012_head_color and f012_head_normal
    void Dress(Material material, Shader shader, bool infected)
    {
        string name = material.name.Replace(" (Instance)", string.Empty);
        Texture2D color = Load<Texture2D>("StoryCharacters/Textures/" + name + "_color");
        Texture2D bump = Load<Texture2D>("StoryCharacters/Textures/" + name + "_normal");
        // hair and lashes are flat cards whose shape is in the picture's alpha
        bool cards = name.EndsWith("_opacity");
        Relight(material, shader, color, bump, cards, infected ? DeadSkin : Color.white);
    }

    static void Relight(Material material, Shader shader, Texture color, Texture bump, bool cutout, Color tint)
    {
        material.shader = shader;
        material.SetTexture("_BaseMap", color);
        material.SetTextureScale("_BaseMap", Vector2.one);
        material.SetTextureOffset("_BaseMap", Vector2.zero);
        material.SetColor("_BaseColor", tint);
        if (bump != null) material.SetTexture("_BumpMap", bump);
        material.SetFloat("_BumpScale", bump != null ? 1f : 0f);
        material.SetFloat("_Planar", 0f);
        material.SetFloat("_Glow", 0f);
        material.SetFloat("_Shine", cutout ? 0.05f : 0.1f);
        material.SetFloat("_Cutoff", 0.35f);
        // only hair and torn clothes: a surface that can have holes can't hide what's behind it early
        if (cutout) material.EnableKeyword("_ALPHATEST_ON");
        else material.DisableKeyword("_ALPHATEST_ON");
        material.SetFloat("_Cull", cutout ? 0f : 2f);
        material.renderQueue = -1;
    }

    // ---------- The dead ----------

    // one of the game's zombies; shuffling ones come slowly forward
    public static StoryActor Zombie(ZombieType type, Transform parent, Vector3 position, float turn, float scale,
        string state, bool shuffling, Shader shader)
    {
        GameObject model = ZombieController.RealisticModelFor(type);
        if (model == null) return null;

        StoryActor actor = Spawn(model, parent, position, turn, scale);
        actor.Character = string.Empty;
        actor.shuffling = shuffling;
        foreach (Renderer renderer in actor.GetComponentsInChildren<Renderer>())
        {
            Material[] materials = renderer.materials;
            foreach (Material material in materials)
            {
                bool cutout = material.IsKeywordEnabled("_ALPHATEST_ON");
                Texture color = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : null;
                Texture bump = material.HasProperty("_BumpMap") ? material.GetTexture("_BumpMap") : null;
                Relight(material, shader, color, bump, cutout, Color.white);
            }
        }

        Animator animator = actor.GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.runtimeAnimatorController = Load<RuntimeAnimatorController>("ZombieMixamo");
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (animator.isHuman) actor.head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (animator.runtimeAnimatorController != null && animator.HasState(0, Animator.StringToHash(state)))
                animator.Play(state, 0, Random.value);
        }
        return actor;
    }

    // ---------- Acting ----------

    string gender;

    void StartClips(string clipGender)
    {
        gender = clipGender;
        Animator animator = GetComponent<Animator>();
        if (animator == null) animator = gameObject.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        graph = PlayableGraph.Create("Story " + Character);
        graph.SetTimeUpdateMode(DirectorUpdateMode.UnscaledGameTime);
        mixer = AnimationMixerPlayable.Create(graph, 0);
        AnimationPlayableOutput.Create(graph, "Body", animator).SetSourcePlayable(mixer);
        graph.Play();
    }

    // standing quietly, or listening
    public void Rest()
    {
        talking = false;
        if (walks || arriving) return;
        if (pose == StoryPose.Crouch) Act(gender + "crouch_idle", gender + "idle_nervous_01");
        else if (pose == StoryPose.Sit) Act(gender + "sit_chair_idle_neutral_01", gender + "sit_chair_idle_look_around");
        else if (sad) Act(gender + "gestic_listen_sad_01", gender + "gestic_listen_neutral_01", gender + "idle_neutral_01");
        // the kids can't keep still; Asha can
        else if (Character == StoryScript.Asha) Act(gender + "idle_neutral_01");
        else Act(gender + "idle_nervous_01", gender + "idle_neutral_01");
    }

    public void Talk()
    {
        talking = true;
        if (walks || arriving) return;
        if (pose == StoryPose.Crouch) Act(gender + "crouch_gestic", gender + "crouch_idle");
        else if (pose == StoryPose.Sit) Act(gender + "sit_chair_gestic_thoughtful", gender + "sit_chair_idle_look_around");
        else if (sad) Act(gender + "gestic_talk_sad_01");
        else if (Character == StoryScript.Asha) Act(gender + "gestic_talk_self-assured_01", gender + "gestic_talk_neutral_01");
        else if (Character == StoryScript.Mira) Act(gender + "gestic_talk_nervous_01", gender + "gestic_talk_neutral_01");
        else Act(gender + "gestic_talk_relaxed_01", gender + "idle_neutral_01");
    }

    // the words are all out; the body can finish its gesture
    public void CloseMouth()
    {
        talking = false;
    }

    // on the move in a fight, or back to standing; whoever calls it moves the body along
    public void Jog(bool on)
    {
        jogging = on;
        if (on) Act(gender + "run_neutral_01", gender + "run_fast_01");
        else
        {
            settling = BlendSeconds;
            Rest();
        }
    }

    // blends over to the first of these clips that exists
    void Act(params string[] names)
    {
        if (!graph.IsValid()) return;
        AnimationClip clip = null;
        foreach (string name in names)
        {
            clip = Clip(name);
            if (clip != null) break;
        }
        if (clip == null) return;

        if (!inputs.TryGetValue(clip, out int input))
        {
            input = mixer.GetInputCount();
            mixer.SetInputCount(input + 1);
            AnimationClipPlayable playable = AnimationClipPlayable.Create(graph, clip);
            // two people with the same clip shouldn't move in step
            playable.SetTime(Random.value * clip.length);
            graph.Connect(playable, 0, mixer, input);
            inputs[clip] = input;
            weights.Add(current < 0 ? 1f : 0f);
            mixer.SetInputWeight(input, weights[input]);
        }
        current = input;
    }

    static AnimationClip Clip(string name)
    {
        return Load<AnimationClip>("StoryAnimations/" + name);
    }

    void Update()
    {
        float step = Time.unscaledDeltaTime;
        if (graph.IsValid())
        {
            float total = 0f;
            for (int i = 0; i < weights.Count; i++)
            {
                weights[i] = Mathf.MoveTowards(weights[i], i == current ? 1f : 0f, step / BlendSeconds);
                total += weights[i];
            }
            for (int i = 0; i < weights.Count; i++) mixer.SetInputWeight(i, total > 0f ? weights[i] / total : 0f);
        }
        if (shuffling && transform.localPosition.z > ShuffleTo) transform.position += transform.forward * (ShuffleSpeed * step);
        else if (shuffling) Arrive();
        settling -= step;
        if (running) KeepRunning(step);
        MoveFace(step);
    }

    void Arrive()
    {
        shuffling = false;
        if (graph.IsValid()) Act("m_idle_nervous_01");
        else GetComponentInChildren<Animator>()?.CrossFadeInFixedTime("Idle", 0.4f);
    }

    // a walk clip carries the body away from its feet's object; this keeps it over them
    void LateUpdate()
    {
        if ((!walks && !running && !jogging && settling <= 0f) || hips == null) return;
        Vector3 place = hips.localPosition;
        hips.localPosition = new Vector3(hipsStart.x, place.y, hipsStart.z);
    }

    // jumps to a moment of whatever it's doing, for pictures taken outside a running game
    public void Pose(float time)
    {
        if (running) KeepRunning(time);
        if (graph.IsValid())
        {
            for (int i = 0; i < weights.Count; i++) mixer.SetInputWeight(i, i == current ? 1f : 0f);
            if (current >= 0) mixer.GetInput(current).SetTime(time);
            if (gameObject.activeSelf) graph.Evaluate();
            LateUpdate();
        }
        else
        {
            Animator animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.isActiveAndEnabled) animator.Update(time);
        }
    }

    // ---------- Face ----------

    void FindFace()
    {
        foreach (SkinnedMeshRenderer skin in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            Mesh mesh = skin.sharedMesh;
            for (int i = 0; mesh != null && i < mesh.blendShapeCount; i++)
            {
                string name = mesh.GetBlendShapeName(i);
                for (int m = 0; m < MouthShapes.Length; m++)
                {
                    if (name.EndsWith(MouthShapes[m])) mouth.Add(new FaceShape { skin = skin, index = i, phase = m * 7.3f });
                }
                foreach (string eye in EyeShapes)
                {
                    if (name.EndsWith(eye)) eyes.Add(new FaceShape { skin = skin, index = i });
                }
            }
        }
        nextBlink = Time.unscaledTime + Random.Range(0.5f, 3f);
    }

    void MoveFace(float step)
    {
        if (mouth.Count == 0) return;
        openness = Mathf.MoveTowards(openness, talking ? Loudness : 0f, step * 12f);
        float now = Time.unscaledTime;
        foreach (FaceShape shape in mouth)
        {
            // three mouth shapes swelling out of step read as speech
            float swell = Mathf.Max(0f, Mathf.PerlinNoise(now * 7f + shape.phase, shape.phase) - 0.3f) * 1.4f;
            shape.skin.SetBlendShapeWeight(shape.index, openness * swell * 75f);
        }

        const float blinkSeconds = 0.16f;
        if (now > nextBlink + blinkSeconds) nextBlink = now + Random.Range(1.5f, 4.5f);
        float shut = now < nextBlink ? 0f : Mathf.Sin((now - nextBlink) / blinkSeconds * Mathf.PI);
        foreach (FaceShape shape in eyes) shape.skin.SetBlendShapeWeight(shape.index, shut * 100f);
    }

    // ---------- Helpers ----------

    static T Load<T>(string path) where T : Object
    {
        if (!loaded.TryGetValue(path, out Object asset) || asset == null) loaded[path] = asset = Resources.Load<T>(path);
        return asset as T;
    }

    // lets go of the people's models and pictures, which a fight doesn't need
    public static void Forget()
    {
        loaded.Clear();
    }

    static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform part in parent.GetComponentsInChildren<Transform>()) if (part.name == name) return part;
        return null;
    }

    void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material material in renderer.sharedMaterials) if (material != null) Destroy(material);
        }
    }
}

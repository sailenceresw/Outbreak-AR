using UnityEngine;

// One of the dead, loose in the player's room on the first night. It can't be hurt and carries no health: it
// wanders, listens, searches and hunts as its StalkerMind decides. Kept apart from ZombieController, which is
// built to be shot at.
public class Stalker : MonoBehaviour
{
    const float WanderSpeed = 0.42f, HuntSpeed = 0.75f;
    const float TurnPerSecond = 150f;
    // it passes this close to the player on purpose, and no closer
    const float PassingDistance = 1.25f;

    public readonly StalkerMind Mind = new StalkerMind();
    public int TimesHunting { get; private set; }

    Transform eye;
    Animator animator;
    AudioSource breath;
    Vector3 centre, goal, lure, exit;
    Mood lastMood;
    string state;
    float pauseUntil;

    public Vector3 Head => transform.position + Vector3.up * 1.6f;
    public float DistanceToPlayer => Flat(eye.position - transform.position).magnitude;

    // null when the zombie models are missing
    public static Stalker Enter(Transform eye, Vector3 floor, Vector3 facing, Vector3 centre, Vector3 exit, AudioClip groan, ZombieType kind = ZombieType.Walker)
    {
        GameObject model = ZombieController.RealisticModelFor(kind);
        if (model == null) return null;
        GameObject body = Instantiate(model, floor, Quaternion.LookRotation(facing));
        body.name = "Stalker";
        Stalker stalker = body.AddComponent<Stalker>();
        stalker.eye = eye;
        stalker.centre = centre;
        stalker.exit = exit;
        stalker.lastMood = Mood.Wander;
        stalker.animator = body.GetComponentInChildren<Animator>();
        if (stalker.animator != null)
        {
            stalker.animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("ZombieMixamo");
            stalker.animator.applyRootMotion = false;
        }
        stalker.breath = body.AddComponent<AudioSource>();
        GameAudio.Make3D(stalker.breath);
        stalker.breath.clip = groan != null ? groan : GameAudio.Breath;
        stalker.breath.loop = true;
        stalker.breath.volume = 0.5f;
        stalker.breath.pitch = 0.6f;
        stalker.breath.Play();
        stalker.goal = stalker.NextStop();
        return stalker;
    }

    public void Hear(Vector3 where)
    {
        lure = where;
        Mind.Hear();
    }

    public void SendAway() => Mind.SendAway();
    public void Alarm() => Mind.Alarm();

    // is it gone through the door yet
    public bool Gone => Mind.Mood == Mood.Leave && Flat(exit - transform.position).magnitude < 0.4f;

    // called every frame by the night, with how the player is standing
    public void Live(float playerSpeed, bool crouched)
    {
        Vector3 toPlayer = Flat(eye.position - transform.position);
        Mind.Tick(Time.deltaTime, new Senses
        {
            distance = toPlayer.magnitude,
            speed = playerSpeed,
            crouched = crouched,
            covered = Covered(),
            facing = Vector3.Angle(transform.forward, toPlayer) < 55f,
        });
        if (Mind.Mood != lastMood) MoodChanged();
        Move(toPlayer);
        // the sound says how much danger this is before the eyes do
        breath.pitch = Mathf.MoveTowards(breath.pitch, Mind.Mood == Mood.Hunt ? 0.95f : Mind.Mood == Mood.Relief ? 0.4f : 0.6f, Time.deltaTime);
        breath.volume = Mathf.MoveTowards(breath.volume, Mind.Mood == Mood.Relief ? 0.15f : Mind.Mood == Mood.Hunt ? 0.9f : 0.5f, Time.deltaTime);
    }

    void MoodChanged()
    {
        // letting go of the player, it drifts off to the door
        if (Mind.Mood == Mood.Lured && lastMood == Mood.Relief) lure = exit;
        lastMood = Mind.Mood;
        if (Mind.Mood == Mood.Hunt)
        {
            TimesHunting++;
            GameAudio.PlayAt(GameAudio.Shriek, Head, 0.7f, 0.8f);
        }
        else if (Mind.Mood == Mood.Wander || Mind.Mood == Mood.Search) goal = NextStop();
    }

    void Move(Vector3 toPlayer)
    {
        switch (Mind.Mood)
        {
            case Mood.Listen:
                // the head comes round slowly; nothing in the room is louder
                Turn(toPlayer, 0.35f);
                Animate("Idle");
                break;
            case Mood.Hunt:
                Walk(transform.position + toPlayer, HuntSpeed, 0.8f);
                break;
            case Mood.Relief:
            case Mood.Attack:
                Turn(toPlayer, 1f);
                Animate("Idle");
                break;
            case Mood.Lured:
                if (!Walk(lure, WanderSpeed, 0.5f)) Animate("Idle");
                break;
            case Mood.Leave:
                Walk(exit, WanderSpeed * 1.3f, 0.2f);
                break;
            default:
                if (Time.time < pauseUntil) Animate("Idle");
                else if (!Walk(goal, WanderSpeed, 0.25f))
                {
                    pauseUntil = Time.time + Random.Range(1.2f, 3f);
                    goal = NextStop();
                }
                break;
        }
    }

    // false once it has arrived
    bool Walk(Vector3 to, float speed, float near)
    {
        Vector3 way = Flat(to - transform.position);
        if (way.magnitude <= near) return false;
        Turn(way, 1f);
        // it goes where it looks, so turns are wide and heavy
        float ahead = Mathf.Clamp01(Vector3.Dot(transform.forward, way.normalized));
        Vector3 place = transform.position + transform.forward * (speed * ahead * Time.deltaTime);
        place.y = ARWorld.FloorY;
        transform.position = place;
        Animate("Z_Walk_InPlace");
        return true;
    }

    void Turn(Vector3 way, float haste)
    {
        if (way.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), TurnPerSecond * haste * Time.deltaTime);
    }

    // round the room, brushing past the player now and then
    Vector3 NextStop()
    {
        Vector3 player = new Vector3(eye.position.x, 0f, eye.position.z);
        for (int i = 0; i < 12; i++)
        {
            bool past = Random.value < 0.4f;
            Vector2 way = Random.insideUnitCircle.normalized * (past ? PassingDistance : Random.Range(1.6f, 2.8f));
            Vector3 stop = (past ? player : centre) + new Vector3(way.x, 0f, way.y);
            if (Flat(stop - player).magnitude >= PassingDistance - 0.05f && ARWorld.IsOverFloor(stop)) return stop;
        }
        return centre + Flat(centre - player).normalized * 1.8f;
    }

    // something from the scanned room between its eyes and the player
    bool Covered()
    {
        return Physics.Linecast(Head, eye.position, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && !hit.transform.IsChildOf(transform) && hit.distance < Vector3.Distance(Head, eye.position) - 0.25f;
    }

    void Animate(string name)
    {
        if (animator == null || state == name || !animator.HasState(0, Animator.StringToHash(name))) return;
        state = name;
        animator.CrossFadeInFixedTime(name, 0.35f);
    }

    static Vector3 Flat(Vector3 way)
    {
        way.y = 0f;
        return way;
    }
}

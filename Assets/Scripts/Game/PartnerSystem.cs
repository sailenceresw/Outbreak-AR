using UnityEngine;

// Someone stands with the player in their own room: walks on the real floor, keeps out of the line of fire, calls out
// zombies the player can't see by the real thing they're beside, and once a level binds a bad wound. Who it is
// depends on whether the player opened the door on the first night (PartnerMind).
public class PartnerSystem : GameSystem
{
    const float JogSpeed = 1.9f, TurnSpeed = 260f, Arrived = 0.12f;
    const float ThinkEvery = 0.3f;
    // the phone's view swings about in a fight; they wait for it to settle before moving
    const float BotheredFor = 0.8f;
    const float WarnWithin = 5.5f, BesideThing = 1.1f;
    const float BindBelow = 0.35f, BindsTo = 40f;
    const float ZombieRoom = 1.2f;

    StoryActor actor;
    string who;
    Vector3 goal;
    bool moving, bound, greeted;
    float nextThink, bothered, nextWarning;
    int warnings;

    // whether this person is in the room and not on the radio
    public bool IsHere(string speaker) => actor != null && who == speaker;

    protected override void OnBind()
    {
        Flow.LevelStarted += Arrive;
        Flow.StateChanged += state =>
        {
            if (state != GameControllerScript.GameState.Playing && !Flow.Interlude) Leave();
        };
    }

    void Arrive()
    {
        Leave();
        LevelObjective objective = Flow.Level.objective;
        // map sites are someone else's street, and a hunt is played alone in the quiet
        if (Flow.Encounter != null || objective == LevelObjective.Hunt || MainCamera == null) return;
        int level = objective == LevelObjective.Endless ? GameProgress.UnlockedLevel : Flow.CurrentLevelIndex;
        who = PartnerMind.Who(level, StoryChoices.OpenedDoor, LevelCatalog.DineshLevel + 1);
        if (who == null || !FindPlace(1f, out Vector3 place)) return;

        // the story's people are lit by their own lamps; here, plain room light will do
        StoryLight.PlainRoom();
        Vector3 toPlayer = Flat(MainCamera.transform.position - place);
        actor = StoryActor.Person(who == PartnerMind.Suraj ? StoryScript.Suraj : StoryScript.Kamala, null, place,
            Quaternion.LookRotation(toPlayer).eulerAngles.y, StoryPose.Stand, false, false, Resources.Load<Shader>("Shaders/StoryLit"));
        goal = place;
        moving = bound = greeted = false;
        warnings = 0;
        nextWarning = Time.time + 6f;
    }

    void Leave()
    {
        if (actor != null) Destroy(actor.gameObject);
        actor = null;
    }

    public void Tick()
    {
        if (actor == null || MainCamera == null) return;
        if (!greeted) Greet();
        if (Time.time >= nextThink)
        {
            nextThink = Time.time + ThinkEvery;
            Think();
        }
        Move();
    }

    void Greet()
    {
        string line = PartnerMind.Hello(who, Flow.CurrentLevelIndex);
        // the story may be talking; it can wait
        if (line == null || Game.Story.TrySay(who, line)) greeted = true;
    }

    // ---------- Deciding ----------

    void Think()
    {
        Transform eye = MainCamera.transform;
        Vector3 offset = Flat(actor.transform.position - eye.position);
        float angle = Vector3.SignedAngle(Flat(eye.forward), offset, Vector3.up);
        bothered = !moving && PartnerMind.ShouldMove(angle, offset.magnitude) ? bothered + ThinkEvery : 0f;
        if (bothered >= BotheredFor && FindPlace(angle, out Vector3 place))
        {
            goal = place;
            moving = true;
            bothered = 0f;
            actor.Jog(true);
        }
        if (!bound && Player.Current > 0f && Player.Current < Player.Max * BindBelow && offset.magnitude < 4f) Bind();
        else if (Time.time >= nextWarning) Warn(eye);
    }

    bool FindPlace(float side, out Vector3 place)
    {
        Transform eye = MainCamera.transform;
        float half = Camera.VerticalToHorizontalFieldOfView(MainCamera.fieldOfView, MainCamera.aspect) * 0.5f;
        bool found = PartnerMind.PickSpot(eye.eulerAngles.y, half, side, (angle, distance) => IsClear(At(angle, distance)), out float a, out float d);
        place = At(a, d);
        return found;
    }

    Vector3 At(float angle, float distance)
    {
        Vector3 place = MainCamera.transform.position + (Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance);
        place.y = ARWorld.FloorY;
        return place;
    }

    bool IsClear(Vector3 place)
    {
        if (!ARWorld.IsOverFloor(place) || ARWorld.IsBlocked(place)) return false;
        foreach (ZombieController zombie in Spawner.Alive)
        {
            if (zombie != null && Flat(zombie.transform.position - place).magnitude < ZombieRoom) return false;
        }
        return true;
    }

    // ---------- Moving ----------

    void Move()
    {
        Transform body = actor.transform;
        Vector3 position = body.position;
        // the real floor can turn out a little higher or lower than first thought
        position.y = Mathf.MoveTowards(position.y, ARWorld.FloorY, Time.deltaTime);
        Vector3 way = Flat(goal - position), look = Flat(MainCamera.transform.position - position);
        if (moving)
        {
            float step = JogSpeed * Time.deltaTime;
            if (way.magnitude <= Mathf.Max(step, Arrived))
            {
                moving = false;
                actor.Jog(false);
            }
            else
            {
                position += way.normalized * step;
                look = way;
            }
        }
        body.position = position;
        if (look.sqrMagnitude > 0.01f) body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(look), TurnSpeed * Time.deltaTime);
    }

    // ---------- Helping ----------

    void Bind()
    {
        bound = true;
        Player.Heal(BindsTo);
        GameAudio.Play(GameAudio.Pickup, 0.7f, 0.9f);
        GameFX.Sparkle(MainCamera.transform.position + (MainCamera.transform.forward * 0.8f), UIStyle.Toxic);
        ShowMessage(Name + ": \"" + PartnerMind.BandageLine(who) + "\"\n<size=80%>+" + Mathf.RoundToInt(BindsTo) + " HEALTH</size>", 3f, UIStyle.Toxic);
        nextWarning = Time.time + 4f;
    }

    // the nearest one coming that isn't on the screen
    void Warn(Transform eye)
    {
        float half = Camera.VerticalToHorizontalFieldOfView(MainCamera.fieldOfView, MainCamera.aspect) * 0.5f;
        float nearest = WarnWithin, angle = 0f;
        ZombieController threat = null;
        foreach (ZombieController zombie in Spawner.Alive)
        {
            if (zombie == null || !zombie.IsHunting) continue;
            Vector3 offset = Flat(zombie.transform.position - eye.position);
            float turn = Vector3.SignedAngle(Flat(eye.forward), offset, Vector3.up);
            if (Mathf.Abs(turn) < half || offset.magnitude >= nearest) continue;
            nearest = offset.magnitude;
            angle = turn;
            threat = zombie;
        }
        if (threat == null) return;
        nextWarning = Time.time + PartnerMind.Rest;
        ShowMessage(Name + ": \"" + PartnerMind.Warning(who, angle, ThingBeside(threat.transform.position), warnings++) + "\"", 1.8f, UIStyle.Gold);
    }

    // a real thing the zombie is passing, in the words people use for it
    static string ThingBeside(Vector3 place)
    {
        if (ThingSpotter.Instance == null) return null;
        foreach (KnownThing thing in ThingSpotter.Instance.Memory.Known)
        {
            if (!thing.Sure || thing.kind == ThingKind.Person) continue;
            float gap = new Vector2(thing.x - place.x, thing.z - place.z).magnitude;
            if (gap < BesideThing + (thing.reach * 0.5f)) return Things.Name(thing.kind);
        }
        return null;
    }

    string Name => who;

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}

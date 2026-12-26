// How one of the dead finds a person, with no Unity types so the logic tests can live through it.
// It hears before it sees. Holding still is the best thing anyone can do, and the last thing they want to.

public enum Mood { Wander, Listen, Lured, Hunt, Search, Relief, Attack, Leave }

// what it can tell about the player right now
public struct Senses
{
    // metres along the floor
    public float distance;
    // how fast the player moves, metres a second; a held breath is about 0.03
    public float speed;
    public bool crouched, covered;
    // the player is in front of it
    public bool facing;
}

public class StalkerMind
{
    public const float StillSpeed = 0.12f;
    // the pause the whole story turns on: near the player, for a moment, it stops hurting
    public const float ReliefSeconds = 2f;
    const float Reach = 0.95f, HearingRange = 5f, SightRange = 4f;
    const float ListenAt = 0.4f, HuntAt = 1f;
    const float LuredSeconds = 9f, SearchSeconds = 6f, LoseSeconds = 2.5f;

    public Mood Mood { get; private set; }
    // 0 unaware, 1 certain
    public float Suspicion { get; private set; }
    // it lets go of someone who holds still in its arms, once a night
    public bool MercyLeft { get; private set; } = true;

    float left, hiddenFor, movedInRelief;

    // drawn to a sound somewhere else; a hunting one hears nothing but its prey
    public void Hear()
    {
        if (Mood == Mood.Hunt || Mood == Mood.Relief || Mood == Mood.Attack || Mood == Mood.Leave) return;
        Suspicion *= 0.3f;
        Set(Mood.Lured, LuredSeconds);
    }

    public void SendAway() => Set(Mood.Leave, 0f);

    // a noise it can't mistake, right where the player is: a phone left ringing
    public void Alarm()
    {
        if (Mood == Mood.Hunt || Mood == Mood.Relief || Mood == Mood.Attack || Mood == Mood.Leave) return;
        Suspicion = 1f;
        Set(Mood.Hunt, 0f);
    }

    public void Tick(float seconds, Senses senses)
    {
        if (Mood == Mood.Leave || Mood == Mood.Attack) return;
        left -= seconds;

        if (Mood == Mood.Relief)
        {
            if (senses.speed > StillSpeed) movedInRelief += seconds;
            if (left > 0f) return;
            // half a second of shaking is forgiven: anyone would
            if (MercyLeft && movedInRelief < 0.5f)
            {
                MercyLeft = false;
                Suspicion = 0f;
                Set(Mood.Lured, LuredSeconds);
            }
            else Mood = Mood.Attack;
            return;
        }

        float gain = Notice(senses);
        Suspicion += (gain > 0f ? gain : Mood == Mood.Hunt ? 0f : -0.16f) * seconds;
        Suspicion = Suspicion < 0f ? 0f : Suspicion > 1f ? 1f : Suspicion;

        if (Mood == Mood.Hunt)
        {
            if (senses.distance <= Reach)
            {
                movedInRelief = 0f;
                Set(Mood.Relief, ReliefSeconds);
                return;
            }
            // out of sight and silent for long enough, and it no longer knows where you are
            bool hidden = senses.speed <= StillSpeed && (senses.covered || senses.crouched);
            hiddenFor = hidden ? hiddenFor + seconds : 0f;
            if (hiddenFor >= LoseSeconds)
            {
                Suspicion = 0.35f;
                Set(Mood.Search, SearchSeconds);
            }
            return;
        }

        if (Suspicion >= HuntAt) Set(Mood.Hunt, 0f);
        else if (Mood == Mood.Lured && left > 0f) return;
        else if (Suspicion >= ListenAt) Mood = Mood.Listen;
        else if (Mood == Mood.Search && left > 0f) return;
        else Mood = Mood.Wander;
    }

    // how quickly it grows sure; 0 when there is nothing to notice
    static float Notice(Senses senses)
    {
        float gain = 0f;
        float near = 1f - senses.distance / HearingRange;
        if (senses.speed > StillSpeed && near > 0f) gain += (senses.speed - StillSpeed) * 1.9f * near * (senses.crouched ? 0.5f : 1f);
        near = 1f - senses.distance / SightRange;
        if (senses.facing && !senses.covered && near > 0f)
            gain += 0.55f * near * (senses.crouched ? 0.45f : 1f) * (senses.speed <= StillSpeed ? 0.12f : 1f);
        // a trickle it can't be sure of doesn't count, so perfect stillness always works
        return gain > 0.03f ? gain : 0f;
    }

    void Set(Mood mood, float seconds)
    {
        Mood = mood;
        left = seconds;
        hiddenFor = 0f;
    }
}

public enum Nature { Ghost, Protector, Fighter }

// What the player did when they were frightened. The later nights speak to them by it.
public static class Instinct
{
    public static Nature Read(float stillShare, bool openedDoor, int timesHunted)
    {
        if (openedDoor) return Nature.Protector;
        return timesHunted == 0 || stillShare >= 0.55f ? Nature.Ghost : Nature.Fighter;
    }

    public static string Name(Nature nature) => nature == Nature.Ghost ? "The Ghost" : nature == Nature.Protector ? "The Protector" : "The Fighter";

    public static string Line(Nature nature)
    {
        switch (nature)
        {
            case Nature.Ghost: return "When you were afraid, you went quiet.";
            case Nature.Protector: return "When you were afraid, you opened the door.";
            default: return "When you were afraid, you couldn't stay still.";
        }
    }
}

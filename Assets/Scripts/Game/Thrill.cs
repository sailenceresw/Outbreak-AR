// The rules behind a fight's rhythm, kept apart from the scene so the logic tests can run them.

public enum Pace { Build, Peak, Rest }

// Decides how fast zombies come: pressure builds, breaks into a rush, then lets the player breathe before it
// builds again. It builds faster on a player who is doing well and lets go early of one who is nearly dead.
public class PaceDirector
{
    public const float BuildSeconds = 32f, PeakSeconds = 14f, RestSeconds = 9f;
    const float Hurt = 0.3f, Healthy = 0.65f;

    public Pace Pace { get; private set; }
    float left = BuildSeconds;

    public void Reset()
    {
        Pace = Pace.Build;
        left = BuildSeconds;
    }

    // multiplies the time between arrivals
    public float SpawnGap => Pace == Pace.Peak ? 0.6f : Pace == Pace.Rest ? 2.1f : 1.35f;
    public int ExtraAlive => Pace == Pace.Peak ? 1 : 0;

    // true in the frame a rush breaks out
    public bool Tick(float seconds, float health)
    {
        if (Pace == Pace.Build) left -= seconds * (health >= Healthy ? 1.3f : health <= Hurt ? 0.45f : 1f);
        else left -= seconds;

        if (Pace == Pace.Peak && health <= Hurt) left = 0f;
        if (left > 0f) return false;
        switch (Pace)
        {
            case Pace.Build:
                // nobody is rushed while they can hardly stand
                if (health <= Hurt)
                {
                    left = 4f;
                    return false;
                }
                Pace = Pace.Peak;
                left = PeakSeconds;
                return true;
            case Pace.Peak:
                Pace = Pace.Rest;
                left = RestSeconds;
                return false;
            default:
                Pace = Pace.Build;
                left = BuildSeconds;
                return false;
        }
    }
}

// Filled by quick kills and headshots, drained by waiting. Full, it runs for a few seconds by itself.
public class BloodRush
{
    public const float Seconds = 7f;
    const float PerKill = 0.13f, PerHeadshot = 0.09f, PerCombo = 0.02f;
    const float HoldSeconds = 4f, DrainPerSecond = 0.06f;

    public bool Active { get; private set; }
    // the meter while filling, the time left while it runs; both 0 to 1
    public float Amount { get; private set; }
    float sinceKill;

    public void Reset()
    {
        Active = false;
        Amount = sinceKill = 0f;
    }

    // true when this kill sets it off
    public bool Kill(int combo)
    {
        sinceKill = 0f;
        return Add(PerKill + PerCombo * (combo > 0 ? combo - 1 : 0));
    }

    public bool Headshot() => Add(PerHeadshot);

    bool Add(float amount)
    {
        if (Active) return false;
        Amount += amount;
        if (Amount < 1f) return false;
        Amount = 1f;
        return Active = true;
    }

    // true in the frame it runs out
    public bool Tick(float seconds)
    {
        if (Active)
        {
            Amount -= seconds / Seconds;
            if (Amount > 0f) return false;
            Reset();
            return true;
        }
        sinceKill += seconds;
        if (sinceKill > HoldSeconds) Amount = Amount > DrainPerSecond * seconds ? Amount - DrainPerSecond * seconds : 0f;
        return false;
    }
}

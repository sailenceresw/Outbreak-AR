// The rules of being bitten, kept apart from the scene so the logic tests can run them.

public enum TurnedEnding { HeldOn, GaveIn, Skipped }

// From the bite to turning. Finding the antidote stops it.
public class InfectionClock
{
    public const float Seconds = 60f;

    public bool Running { get; private set; }
    public float Left { get; private set; }
    // 0 at the bite, 1 when there is nothing left of you
    public float Progress => Running ? 1f - Left / Seconds : 0f;

    public void Bite()
    {
        Running = true;
        Left = Seconds;
    }

    public void Stop()
    {
        Running = false;
        Left = 0f;
    }

    // true in the one frame where the time runs out
    public bool Tick(float seconds)
    {
        if (!Running) return false;
        Left -= seconds;
        if (Left > 0f) return false;
        Stop();
        return true;
    }
}

// Seen from inside the zombie: hunger climbs by itself, faster as time goes on and the nearer the other person
// is, and every tap of HOLD ON pushes it back. Full, and you attack.
public class Hunger
{
    const float SlowestRise = 0.1f, FastestRise = 0.26f, NearRise = 0.12f;
    public const float TapRelief = 0.085f;

    public float Level { get; private set; } = 0.15f;
    public bool Full => Level >= 1f;

    // progress through the scene and closeness to the person, both 0 to 1
    public void Tick(float seconds, float progress, float closeness)
    {
        float rise = SlowestRise + (FastestRise - SlowestRise) * Clamp(progress) + NearRise * Clamp(closeness);
        Level = Clamp(Level + rise * seconds);
    }

    public void HoldOn()
    {
        if (!Full) Level = Clamp(Level - TapRelief);
    }

    public void GiveIn()
    {
        Level = 1f;
    }

    static float Clamp(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
}

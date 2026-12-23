// Learns how a player likes to hold the phone, with no Unity types so the logic tests can hold one too.
// Nobody keeps a phone upright at eye level for long. It rests tilted down, and a phone's camera sees so little
// from top to bottom that a comfortable tilt leaves only legs on the screen. This works out how far the view should
// be lifted to stand level again. It follows the resting angle, never the hand, so aiming stays one to one.
public class HoldAngle
{
    // the phone may rest this far down before anything is lifted, and the view is never lifted further than Most:
    // the camera picture can't be lifted with it, and past this feet stop looking planted on the real floor
    public const float Ease = 5f, Most = 16f;
    // looking up, or down at a crawler, is aiming and says nothing about how the phone is held
    const float RestFrom = -10f, RestTo = 38f;
    const float SettleSeconds = 0.8f, FightSeconds = 7f;
    // in a fight it waits until it's clearly wrong, then moves too slowly to pull at the aim
    const float LeaveAlone = 4f;
    const float SettleSpeed = 14f, FightSpeed = 1.5f, ReturnSpeed = 40f;

    // degrees the view is tilted up by
    public float Lift { get; private set; }

    float resting;
    bool known, moving;

    // down: degrees the phone points below level. settling: between levels, when nobody is aiming yet
    public void Tick(float seconds, float down, bool active, bool settling)
    {
        if (!active)
        {
            known = moving = false;
            Lift = Toward(Lift, 0f, ReturnSpeed * seconds);
            return;
        }
        if (down >= RestFrom && down <= RestTo)
        {
            float share = seconds / (settling ? SettleSeconds : FightSeconds);
            resting = known ? resting + (down - resting) * (share > 1f ? 1f : share) : down;
            known = true;
        }
        if (!known) return;

        float wanted = resting - Ease;
        wanted = wanted < 0f ? 0f : wanted > Most ? Most : wanted;
        float off = wanted > Lift ? wanted - Lift : Lift - wanted;
        if (settling || off > LeaveAlone) moving = true;
        else if (off < 0.3f) moving = false;
        if (moving) Lift = Toward(Lift, wanted, (settling ? SettleSpeed : FightSpeed) * seconds);
    }

    static float Toward(float from, float to, float most)
    {
        return to > from ? (from + most < to ? from + most : to) : (from - most > to ? from - most : to);
    }
}

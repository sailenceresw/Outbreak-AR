using UnityEngine;

// How a zombie moves its body, apart from the scene so it can be tested: it swings round instead of snapping,
// takes a moment to get going, lurches from foot to foot, and strikes by lunging in and falling back.
public static class ZombieGait
{
    // one strike to the next, and the part of it that lands
    public const float StrikeSeconds = 1.5f;
    const float LungeIn = 0.22f, LungeOut = 0.6f;
    const float LandsFrom = 0.15f, LandsUntil = 0.45f;
    // metres towards the player at the end of a lunge
    public const float LungeReach = 0.4f;

    // 0 standing back, 1 fully in
    public static float Lunge(float seconds)
    {
        float t = seconds % StrikeSeconds;
        if (t < LungeIn) return Smooth(t / LungeIn);
        return t < LungeOut ? 1f - Smooth((t - LungeIn) / (LungeOut - LungeIn)) : 0f;
    }

    // the claws only hurt while they land, and then hard enough that a whole strike costs what it always did
    public static float ClawDamage(float seconds)
    {
        float t = seconds % StrikeSeconds;
        return t >= LandsFrom && t < LandsUntil ? StrikeSeconds / (LandsUntil - LandsFrom) : 0f;
    }

    // walking speed through one stride (0 to 1): pushing off each foot, dragging between. Averages out to 1
    public static float Lurch(float stride, float amount) => 1f + (amount * Mathf.Sin(stride * 4f * Mathf.PI));

    // how fast the legs play for the ground really covered; feet that outrun or trail the floor look like skating
    public static float LegSpeed(float speed, float usual) => usual <= 0f ? 1f : Mathf.Clamp(speed / usual, 0.35f, 2.2f);

    // degrees a second it can turn on the spot
    public static float TurnRate(bool boss, bool heavy, bool fast) => boss ? 110f : heavy ? 150f : fast ? 380f : 230f;

    static float Smooth(float t) => t * t * (3f - (2f * t));
}

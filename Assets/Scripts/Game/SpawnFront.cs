using UnityEngine;

// Decides which way the dead come from, with nothing of the scene in it, so it's tested without Unity.
// They used to rise anywhere out of view, which put two at once on opposite sides of the room almost half
// the time. Now a group shares one side. A second side only opens on later levels, and unless the player asks
// for the whole room, every side is ahead of where they stood when the fight began.
// Angles are degrees round the player, in whatever direction the caller counts them.
public class SpawnFront
{
    // this far to either side of ahead, for someone on a sofa or a chair
    public const float SeatedReach = 80f;
    // the first levels rise in plain sight
    public const int InSightLevels = 2;
    // from this level (counting from 0) a second side can open while the first is still fighting
    public const int SecondSideLevel = 5;
    const float SecondSideChance = 0.3f;
    // how far past the edge of the view they rise, and how much further at most
    const float PastEdge = 8f, FurtherAtMost = 22f;
    const float InSightHalf = 24f;
    // one side is this wide
    public const float Spread = 12f;

    float home, side, reach = 180f;
    bool open;

    public float Side => side;

    // a fight starts: ahead is where the player faces now
    public void Begin(float facing, bool wholeRoom)
    {
        home = facing;
        reach = wholeRoom ? 180f : SeatedReach;
        open = false;
    }

    // the direction for the next zombie. alive is how many are up already; roll gives numbers from 0 to 1
    public float Next(int level, float facing, float halfView, int alive, System.Func<float> roll)
    {
        bool another = alive > 0 && level >= SecondSideLevel && roll() < SecondSideChance;
        if (!open || alive <= 0 || another) Open(level, facing, halfView, roll);
        return Wrap(Within(side + (((roll() * 2f) - 1f) * Spread)));
    }

    void Open(int level, float facing, float halfView, System.Func<float> roll)
    {
        open = true;
        // they've turned right round and stayed there: that way is ahead now
        if (Gap(facing, home) > 100f) home = facing;

        if (level < InSightLevels)
        {
            side = Within(facing + (((roll() * 2f) - 1f) * Mathf.Min(InSightHalf, halfView)));
            return;
        }
        float away = halfView + PastEdge + (roll() * FurtherAtMost);
        float sign = roll() < 0.5f ? -1f : 1f;
        float first = Within(facing + (sign * away)), other = Within(facing - (sign * away));
        // near the end of the reach only one side has room to stay out of sight
        side = Gap(first, facing) >= halfView || Gap(first, facing) >= Gap(other, facing) ? first : other;
    }

    float Within(float angle)
    {
        float off = Turn(home, angle);
        return home + Mathf.Clamp(off, -reach, reach);
    }

    // the shortest turn from one direction to another, -180 to 180
    public static float Turn(float from, float to) => Wrap(to - from);
    public static float Gap(float a, float b)
    {
        float turn = Turn(a, b);
        return turn < 0f ? -turn : turn;
    }

    static float Wrap(float angle)
    {
        angle %= 360f;
        return angle > 180f ? angle - 360f : angle <= -180f ? angle + 360f : angle;
    }
}

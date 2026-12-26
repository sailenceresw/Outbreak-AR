using UnityEngine;

// Where the floor probably is until ARCore finds it. The guess used to hang a fixed distance under the phone, so
// everything standing on it rose and fell with the player's hands. Now it stays put, and the phone's depth
// readings correct it as soon as enough of them agree. No scene in it, so it's tested without Unity.
public class FloorGuess
{
    // nobody holds a phone nearer to the floor than the first, or further than the second
    const float Nearest = 0.75f, Furthest = 1.9f;
    // the phone can move this far up or down before the guess follows
    const float Slack = 0.45f;
    const float FollowSpeed = 0.6f;
    const int Keep = 48, Enough = 14;
    const float Agree = 0.12f;

    readonly float below;
    readonly float[] seen = new float[Keep], sorted = new float[Keep];
    int count, next;
    float phone, target;
    bool started;

    public float Height { get; private set; }
    // enough depth readings agree on it
    public bool Measured { get; private set; }

    public FloorGuess(float usuallyBelow) { below = usuallyBelow; }

    public void Tick(float phoneHeight, float seconds)
    {
        phone = phoneHeight;
        if (!started)
        {
            started = true;
            Height = target = phoneHeight - below;
            return;
        }
        if (!Measured)
        {
            float off = phoneHeight - below - target;
            if (off > Slack) target += off - Slack;
            else if (off < -Slack) target += off + Slack;
        }
        float step = FollowSpeed * seconds;
        Height += Mathf.Clamp(target - Height, -step, step);
    }

    // the height of something the phone measured
    public void Offer(float height)
    {
        float down = phone - height;
        if (!started || down < Nearest || down > Furthest) return;
        seen[next] = height;
        next = (next + 1) % Keep;
        if (count < Keep) count++;
        if (count < Enough) return;

        // the floor is the lowest thing many readings share; a few stray lower still
        for (int i = 0; i < count; i++) sorted[i] = seen[i];
        System.Array.Sort(sorted, 0, count);
        float low = sorted[count / 6];
        int near = 0;
        for (int i = 0; i < count; i++) if (sorted[i] - low < Agree && low - sorted[i] < Agree) near++;
        if (near < Enough / 2) return;
        Measured = true;
        target = low;
    }
}

using UnityEngine;

// The crosshair under a thumb: slide anywhere on the screen and the gun swings to follow, so a small correction
// doesn't need the whole phone turned. Left alone it drifts back to the middle. No Unity types beyond Mathf, so
// it's tested without Unity. Both directions run from -1 to 1, edge to edge.
public class ThumbAim
{
    // far enough to sweep the picture, short of the buttons in the corners
    public const float MostSide = 0.62f, MostUp = 0.6f;
    // a short slide should cover the width without lifting the thumb
    const float Reach = 1.6f;
    const float Follow = 18f;
    const float RestSeconds = 1.4f, ReturnSpeed = 1.1f;
    // turning the phone is aiming too: every degree takes some of the slide back
    const float TurnGivesBack = 0.012f;

    float toSide, toUp, idle;

    public float Side { get; private set; }
    public float Up { get; private set; }

    // how far the thumb moved, as a share of the screen's width and height
    public void Slide(float across, float up)
    {
        idle = 0f;
        toSide = Mathf.Clamp(toSide + across * 2f * Reach, -MostSide, MostSide);
        toUp = Mathf.Clamp(toUp + up * 2f * Reach, -MostUp, MostUp);
    }

    // a tap: straight there. False when it's too near the edge for the gun to point at
    public bool PointAt(float side, float up)
    {
        idle = 0f;
        toSide = Side = Mathf.Clamp(side, -MostSide, MostSide);
        toUp = Up = Mathf.Clamp(up, -MostUp, MostUp);
        return side == Side && up == Up;
    }

    public void Centre() => toSide = toUp = 0f;

    // held: a thumb is on the screen. turned: degrees the phone turned since the last frame
    public void Tick(float seconds, bool held, float turned)
    {
        if (seconds <= 0f) return;
        idle = held ? 0f : idle + seconds;
        float back = turned * TurnGivesBack + (idle > RestSeconds ? ReturnSpeed * seconds : 0f);
        float length = Mathf.Sqrt(toSide * toSide + toUp * toUp);
        if (back > 0f && length > 0f)
        {
            float keep = Mathf.Max(length - back, 0f) / length;
            toSide *= keep;
            toUp *= keep;
        }
        float blend = Mathf.Min(Follow * seconds, 1f);
        Side += (toSide - Side) * blend;
        Up += (toUp - Up) * blend;
    }
}

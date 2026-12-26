using System;
using System.Collections.Generic;

// When the model may look, which is what keeps the phone cool. It looks only at views it hasn't seen, only while the
// phone is held still enough for a sharp picture, and less or not at all as the phone warms up. A player standing in
// a room they've already looked round costs nothing. No Unity types, so it's tested without it.
public class LookPace
{
    // what Android says about the phone's heat, from its own scale: 0 none, 1 light, 2 moderate, 3 severe and up
    public const int Warm = 1, Hot = 2;
    public const float Gap = 0.5f, WarmGap = 2.5f;
    // degrees and metres a second; faster and the picture is a blur
    const float SteadyTurn = 35f, SteadyWalk = 0.9f;
    // a view is a direction this wide from a spot this big, and it's worth this many looks
    const float ViewDegrees = 30f, ViewMetres = 1.5f;
    const int LooksEach = 3;
    // things get moved and people come in, so an old view is worth another look
    const float ForgetSeconds = 45f;

    struct View
    {
        public int looks;
        public float last;
    }

    readonly Dictionary<long, View> views = new Dictionary<long, View>();
    float nextLook;

    public static bool Steady(float turnSpeed, float walkSpeed) => turnSpeed <= SteadyTurn && walkSpeed <= SteadyWalk;

    // facing in degrees, x and z in metres
    public bool ShouldLook(float now, float facing, float x, float z, float turnSpeed, float walkSpeed, int heat)
    {
        if (heat >= Hot || now < nextLook || !Steady(turnSpeed, walkSpeed)) return false;
        long key = Key(facing, x, z);
        views.TryGetValue(key, out View view);
        if (now - view.last > ForgetSeconds) view.looks = 0;
        if (view.looks >= LooksEach) return false;
        view.looks++;
        view.last = now;
        views[key] = view;
        nextLook = now + (heat >= Warm ? WarmGap : Gap);
        return true;
    }

    static long Key(float facing, float x, float z)
    {
        long turn = (long)Math.Floor((((facing % 360f) + 360f) % 360f) / ViewDegrees);
        long cx = (long)Math.Floor(x / ViewMetres) + 5000, cz = (long)Math.Floor(z / ViewMetres) + 5000;
        return (((cx * 10000) + cz) * 100) + turn;
    }
}

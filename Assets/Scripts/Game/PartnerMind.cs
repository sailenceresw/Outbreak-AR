using System;

// Who stands beside the player, where, and what they call out. The story decides who: Kamala, if the door was opened
// to her, and later Suraj. No Unity types, so it's tested without it. Angles are degrees clockwise, places metres.
public static class PartnerMind
{
    public const string Kamala = "KAMALA", Suraj = "SURAJ";
    // counted from 0: she comes in after the first level, and is gone after the ninth
    const int KamalaFrom = 1, KamalaTo = 8;

    // null for nobody
    public static string Who(int level, bool openedDoor, int firstLevelAfterDinesh)
    {
        if (level >= firstLevelAfterDinesh) return Suraj;
        return openedDoor && level >= KamalaFrom && level <= KamalaTo ? Kamala : null;
    }

    // ---------- Where they stand ----------

    // far enough to be seen whole, near enough to be with the player
    const float Near = 1.7f, Far = 3f;
    // they move when the player has left them behind, or they're about to be in the way
    const float TooFar = 3.8f, TooNear = 1.1f;
    // the middle of the view belongs to the gun
    const float LineOfFire = 11f;

    public static bool ShouldMove(float angleFromView, float distance)
    {
        return distance > TooFar || distance < TooNear || Math.Abs(angleFromView) < LineOfFire;
    }

    // A place near the edge of the view, on the side they're already on if they can. clear says whether a place is
    // on real floor with nothing in the way. False when there is nowhere: a small room keeps them where they are.
    public static bool PickSpot(float facing, float halfView, float sideNow, Func<float, float, bool> clear, out float angle, out float distance)
    {
        float side = sideNow < 0f ? -1f : 1f, edge = Math.Max(halfView - 9f, LineOfFire + 4f);
        for (int turn = 0; turn < 5; turn++)
        {
            for (int s = 0; s < 2; s++)
            {
                float off = (s == 0 ? side : -side) * (edge + (turn * 14f));
                for (float d = Near; d <= Far + 0.01f; d += 0.65f)
                {
                    if (!clear(facing + off, d)) continue;
                    angle = facing + off;
                    distance = d;
                    return true;
                }
            }
        }
        angle = distance = 0f;
        return false;
    }

    // ---------- What they say ----------

    public const float Rest = 8f;

    // a zombie the player can't see: angle from the middle of the view, right is positive. thing is what it's beside
    // in the real room, or null
    public static string Warning(string who, float angle, string thing, int number)
    {
        string place = thing != null ? "By the " + thing.ToLower() : Math.Abs(angle) > 130f ? "Behind you" : angle > 0f ? "On your right" : "On your left";
        if (who == Suraj) return place + (number % 3 == 0 ? "! Big one! Okay, normal one!" : number % 3 == 1 ? "!" : "! I'm not going near it!");
        return place + (number % 3 == 0 ? ", dear." : number % 3 == 1 ? "!" : ". Don't look at me, look at it.");
    }

    public static string BandageLine(string who)
    {
        return who == Suraj ? "Here. Hold still. I've seen it done once." : "Give me that arm. Thirty years, I never lost a patient at home.";
    }

    // The dead pay no attention to either of them. The player may start to wonder why.
    public static string Hello(string who, int level)
    {
        if (who == Suraj) return "They gave me the cure and a torch. I said I'd rather have you. So, hi.";
        if (level <= 2) return "I'll stay where I can see you. I'm no use with a gun, but I have eyes.";
        return level >= 6 ? "They walk right past me. Have you noticed? I must look like dinner went off." : null;
    }
}

// Keeps someone walking through the room from being taken for a wall. A wall found to be further away than thought
// is believed at once; one that seems to jump nearer has to stay there, because people move on and walls don't.
public static class WallGuard
{
    const float Jump = 0.4f;
    const float MustStaySeconds = 10f;
    public const float NotWaiting = -1f;

    // known: metres to the wall so far, below 0 for none. since: when it first seemed nearer
    public static bool Believe(float known, float seen, float now, ref float since)
    {
        if (known < 0f || seen > known - Jump)
        {
            since = NotWaiting;
            return true;
        }
        if (since < 0f) since = now;
        if (now - since < MustStaySeconds) return false;
        since = NotWaiting;
        return true;
    }
}

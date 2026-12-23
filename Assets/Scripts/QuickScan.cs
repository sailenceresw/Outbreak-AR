// How little of the room a brand new player has to show before the first zombie comes, with no Unity types so the
// logic tests can run it. The first levels only use the floor ahead; the rest of the room goes on being mapped
// while they play, and every later visit asks for the whole circle.
public static class QuickScan
{
    // of twelve directions, a third: about what a person sees by glancing left and right
    public const int Directions = 4;
    const float LeastSeconds = 2f;
    // a dark or shiny floor may never be found; the game then guesses its height, which is good enough to start
    const float GiveUpSeconds = 12f;

    public static bool Ready(bool floorFound, int directionsLooked, float seconds)
    {
        if (directionsLooked < Directions || seconds < LeastSeconds) return false;
        return floorFound || seconds >= GiveUpSeconds;
    }

    public static float Progress(bool floorFound, int directionsLooked)
    {
        float looked = directionsLooked >= Directions ? 1f : directionsLooked / (float)Directions;
        return looked * 0.6f + (floorFound ? 0.4f : 0f);
    }
}

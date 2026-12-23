using UnityEngine;

// Three stars to earn on every campaign level: clear it, finish it healthy, and shoot straight. Each star is kept
// once earned, so they can be collected over several tries, and pays supply points the first time.
public static class LevelStars
{
    public const int PerLevel = 3;
    public const int SupplyPerStar = 40;
    public const float HealthyFinish = 0.5f, SteadyAim = 0.5f;

    const int Cleared = 1, Healthy = 2, Steady = 4;

    static string Key(int level) => "Stars_" + level;
    static int Earned(int level) => PlayerPrefs.GetInt(Key(level), 0);

    public static int Count(int level)
    {
        int stars = Earned(level);
        return (stars & 1) + (stars >> 1 & 1) + (stars >> 2 & 1);
    }

    public static int Total
    {
        get
        {
            int total = 0;
            for (int i = 0; i < LevelCatalog.Count; i++) total += Count(i);
            return total;
        }
    }

    // returns how many of them are new; health and accuracy from 0 to 1
    public static int Finish(int level, float health, float accuracy)
    {
        int before = Count(level);
        int now = Earned(level) | Cleared | (health >= HealthyFinish ? Healthy : 0) | (accuracy >= SteadyAim ? Steady : 0);
        PlayerPrefs.SetInt(Key(level), now);
        PlayerPrefs.Save();
        return Count(level) - before;
    }

    // what would earn the next one; null when all three are in
    public static string Next(int level)
    {
        int stars = Earned(level);
        if ((stars & Healthy) == 0) return "finish with half your health";
        if ((stars & Steady) == 0) return "hit with half your shots";
        return null;
    }
}

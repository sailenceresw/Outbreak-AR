using System;
using UnityEngine;

// When an ad may be shown. Full-screen ads come only after a win, never before level 5 and never close together:
// somebody who has just died gets to try again. Reward ads come only when the player asks. Kept apart from the ads themselves, so the tests can run it.
public static class AdRules
{
    // fights finished before the first full-screen ad ever, and between two of them
    public const int QuietFights = 4, FightsBetween = 2;
    public const float SecondsBetween = 240f;
    // counted from 0: none until the first chapter is behind them
    public const int FirstAdLevel = 4;
    public const int CratesPerDay = 3, CrateSupply = 150;

    const string FightsKey = "Ads_Fights", CrateDayKey = "Ads_CrateDay", CratesKey = "Ads_Crates";

    static int fightsSinceAd;
    static float lastAdAt = float.NegativeInfinity;

    public static void FightFinished()
    {
        fightsSinceAd++;
        int fights = PlayerPrefs.GetInt(FightsKey, 0);
        if (fights < QuietFights) PlayerPrefs.SetInt(FightsKey, fights + 1);
    }

    public static bool FullScreenAllowed(float now)
    {
        return !Products.AdFree && GameProgress.UnlockedLevel >= FirstAdLevel && PlayerPrefs.GetInt(FightsKey, 0) >= QuietFights
            && fightsSinceAd >= FightsBetween && now - lastAdAt >= SecondsBetween;
    }

    // reward ads count too: whoever just chose to watch one shouldn't get another
    public static void AdShown(float now)
    {
        lastAdAt = now;
        fightsSinceAd = 0;
    }

    public static int CratesLeft(DateTime today)
    {
        return PlayerPrefs.GetString(CrateDayKey, string.Empty) == PlayerProfile.DateKey(today)
            ? Mathf.Max(0, CratesPerDay - PlayerPrefs.GetInt(CratesKey, 0)) : CratesPerDay;
    }

    public static bool TakeCrate(DateTime today)
    {
        int left = CratesLeft(today);
        if (left <= 0) return false;
        PlayerPrefs.SetString(CrateDayKey, PlayerProfile.DateKey(today));
        PlayerPrefs.SetInt(CratesKey, CratesPerDay - left + 1);
        PlayerProfile.AddSupply(CrateSupply);
        PlayerPrefs.Save();
        return true;
    }

    // for the tests: as if the game had just started
    public static void Forget()
    {
        fightsSinceAd = 0;
        lastAdAt = float.NegativeInfinity;
    }
}

using System;
using UnityEngine;

// Coming back: something every day, nothing lost for a day away.
public static class DailyTests
{
    static readonly DateTime Monday = new DateTime(2026, 12, 28, 20, 0, 0);

    public static void TestAGiftADay()
    {
        PlayerPrefs.DeleteAll();
        PlayerProfile.SupplyPoints = 0;
        Assert.True(DailyGift.Ready(Monday) && DailyGift.Take(Monday, out _), "the first");
        Assert.True(!DailyGift.Ready(Monday) && !DailyGift.Take(Monday.AddHours(3), out _), "one a day");
        Assert.Equal(DailyGift.Week[0].supply, PlayerProfile.SupplyPoints, "handed over once");
        Assert.True(DailyGift.Take(Monday.AddDays(1), out Gift second) && Inventory.Count(second.item) == second.count, "the second is a thing");
    }

    public static void TestAnAdDoublesTheGiftOnce()
    {
        PlayerPrefs.DeleteAll();
        PlayerProfile.SupplyPoints = 0;
        Assert.True(DailyGift.Take(Monday, out _, true) && !DailyGift.Take(Monday, out _, true), "still one a day");
        Assert.Equal(DailyGift.Week[0].supply * 2, PlayerProfile.SupplyPoints, "twice the supply");
        DailyGift.Take(Monday.AddDays(1), out Gift mine, true);
        Assert.Equal(mine.count * 2, Inventory.Count(mine.item), "twice the things");
    }

    public static void TestNoDoublingIntoAFullBag()
    {
        PlayerPrefs.DeleteAll();
        Assert.True(DailyGift.WorthDoubling, "supply always fits");
        DailyGift.Take(Monday, out _);
        Assert.True(DailyGift.WorthDoubling, "an empty bag has room for two mines");
        Inventory.Add(DailyGift.Week[1].item, 4);
        Assert.True(!DailyGift.WorthDoubling, "room for one isn't room for two");
    }

    public static void TestADayAwayLosesNothing()
    {
        PlayerPrefs.DeleteAll();
        DailyGift.Take(Monday, out _);
        DailyGift.Take(Monday.AddDays(1), out _);
        Assert.Equal(2, DailyGift.DayOfWeek, "two taken");
        Assert.True(DailyGift.Take(Monday.AddDays(9), out Gift gift) && gift.label == DailyGift.Week[2].label, "a week later the third is still waiting");
    }

    public static void TestAFewDaysAwayBringsSomethingExtraOnce()
    {
        PlayerPrefs.DeleteAll();
        PlayerProfile.SupplyPoints = 0;
        Assert.True(!DailyGift.WelcomeBack(Monday), "a new player isn't coming back");
        DailyGift.Take(Monday, out Gift first);
        Assert.True(!DailyGift.WelcomeBack(Monday.AddDays(2)) && DailyGift.WelcomeBack(Monday.AddDays(3)), "three days");
        DailyGift.Take(Monday.AddDays(12), out Gift second, true);
        Assert.Equal(first.supply + (second.supply * 2) + DailyGift.BackSupply, PlayerProfile.SupplyPoints, "an ad doesn't double the extra");
        Assert.Equal(1, Inventory.Count(DailyGift.BackItem), "one shot of adrenaline");
        Assert.True(!DailyGift.WelcomeBack(Monday.AddDays(13)), "and then it's an ordinary day");
        Assert.True(DailyGift.DaysAway(Monday) == 0, "a clock turned back is no days away");
    }

    public static void TestTheWeekEndsBestAndStartsAgain()
    {
        PlayerPrefs.DeleteAll();
        int best = 0;
        for (int i = 0; i < DailyGift.Days; i++) best = Math.Max(best, DailyGift.Week[i].supply);
        Assert.Equal(best, DailyGift.Week[DailyGift.Days - 1].supply, "the last day is the biggest");
        for (int i = 0; i < DailyGift.Days; i++) DailyGift.Take(Monday.AddDays(i), out _);
        Assert.Equal(0, DailyGift.DayOfWeek, "and round again");
    }

    public static void TestVoicemailsFitAndDontRepeatForThreeWeeks()
    {
        var heard = new System.Collections.Generic.HashSet<string>();
        for (int day = 0; day < Voicemails.All.Length; day++)
        {
            string line = Voicemails.For(day);
            Assert.True(heard.Add(line), "said twice: " + line);
            Assert.True(line.Length <= 110, "too long for the card: " + line);
        }
        Assert.True(heard.Count >= 21, "three weeks of them");
        Assert.Equal(Voicemails.For(0), Voicemails.For(Voicemails.All.Length), "then from the start");
    }
}

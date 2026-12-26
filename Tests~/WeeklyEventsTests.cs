using System;
using System.Collections.Generic;
using UnityEngine;

// A new fight every Monday, prizes once each, and nothing gone for good.
public static class WeeklyEventsTests
{
    static readonly DateTime Monday = new DateTime(2026, 12, 28, 20, 0, 0);

    static void Fresh()
    {
        PlayerPrefs.DeleteAll();
        PlayerProfile.SupplyPoints = 0;
    }

    public static void TestAnEventLastsMondayToSunday()
    {
        WeeklyEvent first = WeeklyEvents.On(Monday);
        for (int day = 0; day < 7; day++)
        {
            Assert.True(WeeklyEvents.On(Monday.AddDays(day)) == first, "the same all week");
            Assert.Equal(7 - day, WeeklyEvents.DaysLeft(Monday.AddDays(day)), "days left on day " + day);
        }
        Assert.True(WeeklyEvents.On(Monday.AddDays(7)) != first, "a new one on Monday");
        Assert.True(WeeklyEvents.On(Monday.Date.AddSeconds(-1)) != first, "and not a second before");
    }

    public static void TestAllOfThemComeRoundAgain()
    {
        HashSet<string> seen = new HashSet<string>();
        for (int i = 0; i < WeeklyEvents.All.Length; i++) seen.Add(WeeklyEvents.On(Monday.AddDays(7 * i)).id);
        Assert.Equal(WeeklyEvents.All.Length, seen.Count, "each once before any repeats");
        DateTime returns = WeeklyEvents.Returns(Monday.AddDays(3));
        Assert.True(returns.DayOfWeek == DayOfWeek.Monday && WeeklyEvents.On(returns) == WeeklyEvents.On(Monday), "the date on the screen is true");
        Assert.True(WeeklyEvents.On(new DateTime(2020, 2, 3)) != null, "a phone with the wrong date still works");
    }

    public static void TestTheFirstWinOfADayCountsExtraOnce()
    {
        Fresh();
        int week = WeeklyEvents.Week(Monday);
        Assert.Equal(1 + WeeklyEvents.DailyBonus, WeeklyEvents.Win(week, 1, Monday).marks, "the first");
        Assert.Equal(1, WeeklyEvents.Win(week, 1, Monday).marks, "the second");
        Assert.True(WeeklyEvents.Win(week, 1, Monday.AddDays(1)).firstToday, "and again tomorrow");
        Assert.Equal(7, WeeklyEvents.Marks(Monday.AddDays(1)), "added up");
    }

    public static void TestStagesOpenInOrder()
    {
        Fresh();
        Assert.True(WeeklyEvents.StageOpen(Monday, 1) && !WeeklyEvents.StageOpen(Monday, 2), "only the first");
        WeeklyEvents.Win(WeeklyEvents.Week(Monday), 1, Monday);
        Assert.True(WeeklyEvents.StageCleared(Monday, 1) && WeeklyEvents.StageOpen(Monday, 2) && !WeeklyEvents.StageOpen(Monday, 3), "then the next");
        WeeklyEvents.Win(WeeklyEvents.Week(Monday), 2, Monday);
        WeeklyEvents.Win(WeeklyEvents.Week(Monday), 1, Monday);
        Assert.True(WeeklyEvents.StageOpen(Monday, 3), "an easier win closes nothing");
        Assert.True(!WeeklyEvents.StageOpen(Monday.AddDays(7), 2) && WeeklyEvents.Marks(Monday.AddDays(7)) == 0, "next week starts from nothing");
    }

    public static void TestEveryPrizeComesOnce()
    {
        Fresh();
        int week = WeeklyEvents.Week(Monday), given = 0;
        for (int i = 0; i < 30; i++) given += WeeklyEvents.Win(week, 3, Monday).prizes.Count;
        Assert.Equal(WeeklyEvents.Track.Length, given, "one of each");
        Assert.Equal(450, PlayerProfile.SupplyPoints, "the supply on the track");
        Assert.True(Inventory.Count(ItemId.Mine) == 1 && Inventory.Count(ItemId.Turret) == 1, "the things");
        Assert.True(GunFinish.Owns(GunFinish.Get(WeeklyEvents.On(Monday).finish)) && WeeklyEvents.Finished(Monday), "and the finish");
    }

    public static void TestWhatCantBeUsedBecomesSupply()
    {
        Fresh();
        WeeklyEvent now = WeeklyEvents.On(Monday);
        GunFinish.Give(now.finish);
        Inventory.Add(ItemId.Mine, 99);
        Inventory.Add(ItemId.Turret, 99);
        for (int i = 0; i < 30; i++) WeeklyEvents.Win(WeeklyEvents.Week(Monday), 3, Monday);
        int worth = 450 + Inventory.Get(ItemId.Mine).cost + Inventory.Get(ItemId.Turret).cost + WeeklyEvents.FinishAgainSupply;
        Assert.Equal(worth, PlayerProfile.SupplyPoints, "nothing thrown away");
    }

    // the easiest fight once a day is enough, and so are five days of the middle one
    public static void TestAFewMinutesADayIsEnough()
    {
        Fresh();
        for (int day = 0; day < 7; day++) WeeklyEvents.Win(WeeklyEvents.Week(Monday), 1, Monday.AddDays(day));
        Assert.True(WeeklyEvents.Finished(Monday.AddDays(6)), "every day on the easiest");
        Assert.True(5 * (2 + WeeklyEvents.DailyBonus) >= WeeklyEvents.LastMark, "two days off on the middle one");
    }

    public static void TestAFightOverMidnightCountsForItsOwnEvent()
    {
        Fresh();
        DateTime sunday = Monday.AddDays(6);
        int week = WeeklyEvents.Week(sunday);
        WeeklyEvents.Win(week, 1, sunday);
        WeeklyEvents.Win(week, 2, sunday.Date.AddDays(1).AddMinutes(4));
        Assert.Equal(7, WeeklyEvents.Marks(sunday), "both on the old event");
        Assert.Equal(0, WeeklyEvents.Marks(sunday.AddDays(1)), "none on the new one");
    }

    public static void TestEveryFightIsFairAndGetsHarder()
    {
        foreach (WeeklyEvent of in WeeklyEvents.All)
        {
            Assert.True(of.line.Length <= 30, "fits on the home screen: " + of.line);
            for (int strength = 0; strength <= 7; strength++)
            {
                LevelDefinition last = null;
                for (int stage = 1; stage <= WeeklyEvents.Stages; stage++)
                {
                    LevelDefinition level = WeeklyEvents.Fight(of, stage, strength);
                    float total = level.runnerChance + level.bruteChance + level.spitterChance + level.crawlerChance + level.riotChance + level.bloaterChance + level.screamerChance;
                    Assert.True(total > 0f && total <= 0.951f, of.name + ": chances add up to " + total);
                    Assert.True(level.maxAlive <= 9 && level.speedMultiplier <= 1.6f && level.spawnInterval.x > 0.9f, of.name + ": no worse than Endless gets");
                    Assert.True(level.objective != LevelObjective.Survive || level.surviveSeconds >= 45f, of.name + ": has a clock");
                    Assert.True(last == null || (level.zombieCount > last.zombieCount && level.speedMultiplier > last.speedMultiplier), of.name + ": harder each time");
                    last = level;
                }
            }
        }
    }

    public static void TestEachEventHasAFinishOfItsOwn()
    {
        HashSet<string> finishes = new HashSet<string>();
        foreach (WeeklyEvent of in WeeklyEvents.All)
        {
            Finish finish = GunFinish.Get(of.finish);
            Assert.True(finish.id == of.finish && finish.prize && finishes.Add(of.finish), of.name + ": its own finish");
            Assert.True(!finish.pass && finish.product == null && finish.cost == 0, finish.name + " can't be bought");
        }
        foreach (Finish finish in GunFinish.All) Assert.True(!finish.prize || finishes.Contains(finish.id), finish.name + " can be won");
    }

    public static void TestTheReminderSpeaksOnlyAtTheEnds()
    {
        Fresh();
        Assert.True(!WeeklyEvents.Message(Monday, out _, out _), "not to a beginner");
        GameProgress.Unlock(WeeklyEvents.OpensAtLevel);
        Assert.True(WeeklyEvents.Message(Monday, out string title, out _) && title.Contains(WeeklyEvents.On(Monday).name), "a new one");
        for (int day = 1; day < 6; day++) Assert.True(!WeeklyEvents.Message(Monday.AddDays(day), out _, out _), "quiet on day " + day);
        Assert.True(WeeklyEvents.Message(Monday.AddDays(6), out _, out _), "the last day");
        for (int i = 0; i < 10; i++) WeeklyEvents.Win(WeeklyEvents.Week(Monday), 3, Monday);
        Assert.True(!WeeklyEvents.Message(Monday.AddDays(6), out _, out _), "unless there's nothing left to win");
    }
}

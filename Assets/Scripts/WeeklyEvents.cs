using System;
using System.Collections.Generic;
using UnityEngine;

public class WeeklyEvent
{
    public string id, name, line, story;
    // a picture in Resources/Icons
    public string icon;
    // the GunFinish waiting at the end of its track
    public string finish;
}

// One stop on an event's track: supply, a thing for the bag, or the event's finish.
public struct EventPrize
{
    public int marks, supply;
    public ItemId item;
    public bool isItem, isFinish;
}

// What a win brought, for the banner.
public struct EventWin
{
    public int marks;
    public bool firstToday;
    // what the new marks reached, in words; empty most of the time
    public List<string> prizes;
}

// A different fight every week, from Monday to Sunday, chosen by the date so it needs no server. Wins earn marks and
// marks earn prizes, handed over at once. All six events come round again, so a week away loses nothing for good.
// Kept apart from its screen so the logic tests can run it.
public static class WeeklyEvents
{
    public const int Stages = 3, DailyBonus = 2;
    // nobody is asked to an event before they can hold their own
    public const int OpensAtLevel = 2;
    // instead of a finish the player already has
    public const int FinishAgainSupply = 500;

    const string WeekKey = "Event_Week", MarksKey = "Event_Marks", BestKey = "Event_Best", DayKey = "Event_Day";
    // a Monday
    static readonly DateTime Start = new DateTime(2026, 1, 5);

    public static readonly WeeklyEvent[] All =
    {
        new WeeklyEvent { id = "blackout", name = "Blackout", icon = "Radar", finish = "deadbulb", line = "The lights keep failing",
            story = "The power is out across the city.\nWhen it goes dark, stand still and listen." },
        new WeeklyEvent { id = "stampede", name = "Stampede", icon = "Walk", finish = "reddust", line = "Every one of them runs",
            story = "Something scared the dead.\nThey're running, and your room is in the way." },
        new WeeklyEvent { id = "choir", name = "The Choir", icon = "Sound", finish = "whitenoise", line = "Screamers call the rest",
            story = "They're singing in the street.\nShoot the ones who scream before the others answer." },
        new WeeklyEvent { id = "swollen", name = "Swollen", icon = "Chemicals", finish = "bile", line = "They burst when they die",
            story = "The river warmed up and gave back what was in it.\nDon't let them die next to you." },
        new WeeklyEvent { id = "riot", name = "Riot Night", icon = "Outbreak", finish = "riotblue", line = "Armour. Aim for the head",
            story = "A whole riot squad was bitten in one van.\nTheir vests still work." },
        new WeeklyEvent { id = "acid", name = "Acid Rain", icon = "Cryo", finish = "acidburn", line = "Keep moving or burn",
            story = "It has been raining since Halden's tanks went up.\nThey drank it. Keep moving." },
    };

    // ascending; the last one is the finish
    public static readonly EventPrize[] Track =
    {
        new EventPrize { marks = 2, supply = 150 },
        new EventPrize { marks = 5, item = ItemId.Mine, isItem = true },
        new EventPrize { marks = 9, supply = 300 },
        new EventPrize { marks = 14, item = ItemId.Turret, isItem = true },
        new EventPrize { marks = 20, isFinish = true },
    };

    public static int LastMark => Track[Track.Length - 1].marks;

    // ---------- Which one, and when ----------

    public static bool Open => GameProgress.UnlockedLevel >= OpensAtLevel;

    // whole weeks since the first Monday; right for dates before it too
    public static int Week(DateTime now) => (int)Math.Floor((now.Date - Start).TotalDays / 7.0);

    public static WeeklyEvent On(DateTime now) => InWeek(Week(now));
    public static WeeklyEvent InWeek(int week) => All[((week % All.Length) + All.Length) % All.Length];

    // today counts, so Sunday is 1
    public static int DaysLeft(DateTime now) => 7 - (int)(now.Date - Start.AddDays(Week(now) * 7)).TotalDays;

    public static string TimeLeft(DateTime now)
    {
        int days = DaysLeft(now);
        return days == 1 ? "Last day" : days + " days left";
    }

    public static DateTime Returns(DateTime now) => Start.AddDays((Week(now) + All.Length) * 7);

    // ---------- This week's marks ----------

    static bool Current(int week) => PlayerPrefs.GetInt(WeekKey, int.MinValue) == week;
    public static int Marks(DateTime now) => Current(Week(now)) ? PlayerPrefs.GetInt(MarksKey, 0) : 0;
    static int Best(DateTime now) => Current(Week(now)) ? PlayerPrefs.GetInt(BestKey, 0) : 0;
    // stages are counted from 1; each opens the next
    public static bool StageOpen(DateTime now, int stage) => stage <= Best(now) + 1;
    public static bool StageCleared(DateTime now, int stage) => stage <= Best(now);
    public static bool BonusReady(DateTime now) => PlayerPrefs.GetString(DayKey, string.Empty) != PlayerProfile.DateKey(now);
    public static bool Finished(DateTime now) => Marks(now) >= LastMark;

    // week: the one the fight was started in. A fight won just after midnight on Sunday still counts for its own event.
    public static EventWin Win(int week, int stage, DateTime now)
    {
        if (!Current(week))
        {
            PlayerPrefs.SetInt(WeekKey, week);
            PlayerPrefs.SetInt(MarksKey, 0);
            PlayerPrefs.SetInt(BestKey, 0);
        }
        EventWin win = new EventWin { firstToday = BonusReady(now), prizes = new List<string>() };
        win.marks = stage + (win.firstToday ? DailyBonus : 0);
        int before = PlayerPrefs.GetInt(MarksKey, 0), after = before + win.marks;
        PlayerPrefs.SetInt(MarksKey, after);
        PlayerPrefs.SetInt(BestKey, Mathf.Max(PlayerPrefs.GetInt(BestKey, 0), stage));
        PlayerPrefs.SetString(DayKey, PlayerProfile.DateKey(now));
        foreach (EventPrize prize in Track)
        {
            if (before < prize.marks && after >= prize.marks) win.prizes.Add(Give(prize, InWeek(week)));
        }
        PlayerPrefs.Save();
        return win;
    }

    // hands a prize over and says what it was. What the player can't use becomes supply.
    static string Give(EventPrize prize, WeeklyEvent of)
    {
        int supply = prize.supply;
        if (prize.isFinish)
        {
            Finish finish = GunFinish.Get(of.finish);
            if (!GunFinish.Owns(finish))
            {
                GunFinish.Give(finish.id);
                return finish.name + " finish";
            }
            supply = FinishAgainSupply;
        }
        else if (prize.isItem)
        {
            ShopItem item = Inventory.Get(prize.item);
            if (Inventory.Count(prize.item) < item.maxStack)
            {
                Inventory.Add(prize.item, 1);
                return item.name;
            }
            supply = item.cost;
        }
        PlayerProfile.AddSupply(supply);
        return supply + " SP";
    }

    public static string Label(EventPrize prize, WeeklyEvent of) =>
        prize.isFinish ? GunFinish.Get(of.finish).name : prize.isItem ? Inventory.Get(prize.item).name : prize.supply + " SP";

    // ---------- The fights ----------

    static readonly string[] StageNames = { "Night", "Deep Night", "No Dawn" };
    public static string StageName(int stage) => StageNames[stage - 1];

    // strength: 0 to 7, how far the campaign has got, so an event is neither a walkover nor a wall
    public static LevelDefinition Fight(WeeklyEvent of, int stage, int strength)
    {
        int step = stage - 1;
        LevelDefinition level = new LevelDefinition
        {
            chapter = "Weekly event: " + of.name, title = of.name + ", " + StageName(stage), story = of.story,
            objective = LevelObjective.Eliminate,
            zombieCount = 10 + (step * 5) + (strength / 2),
            maxAlive = 4 + step + (strength / 4),
            speedMultiplier = 1f + (step * 0.08f) + (strength * 0.015f),
            spawnInterval = new Vector2(1.9f - (step * 0.3f), 3.2f - (step * 0.4f)),
            runnerChance = 0.1f + (step * 0.08f),
            bonusAmmo = 15 + (step * 10),
        };
        switch (of.id)
        {
            case "blackout":
                level.objective = LevelObjective.Survive;
                level.surviveSeconds = 60f + (step * 20f);
                level.crawlerChance = 0.2f;
                break;
            case "stampede":
                level.runnerChance = 0.9f;
                level.zombieCount += 2;
                level.hordeEvents = stage > 1;
                break;
            case "choir":
                level.screamerChance = 0.25f + (step * 0.06f);
                break;
            case "swollen":
                level.bloaterChance = 0.4f + (step * 0.08f);
                break;
            case "riot":
                level.riotChance = 0.3f + (step * 0.1f);
                // they take longer to put down, and more bullets
                level.zombieCount -= 2;
                level.bonusAmmo += 15;
                break;
            case "acid":
                level.spitterChance = 0.35f + (step * 0.07f);
                level.crawlerChance = 0.1f;
                break;
        }
        level.FitChances();
        return level;
    }

    // how many times the lights fail
    public static int LightsOut(WeeklyEvent of, int stage) => of.id == "blackout" ? stage + 1 : 0;

    // ---------- The daily reminder ----------

    // on the days an event starts or ends the one daily message is about that; false on every other day
    public static bool Message(DateTime when, out string title, out string text)
    {
        WeeklyEvent of = On(when);
        int days = DaysLeft(when);
        title = days == 7 ? "New this week: " + of.name : "Last day of " + of.name;
        text = days == 7 ? of.line + "." : "It comes back on " + Date(Returns(when)) + ".";
        return Open && (days == 7 || (days == 1 && !Finished(when)));
    }

    public static string Date(DateTime day) => day.ToString("d MMMM", System.Globalization.CultureInfo.InvariantCulture);
}

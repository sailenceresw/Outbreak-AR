using System;
using UnityEngine;

public struct Gift
{
    public int supply, xp, count;
    public ItemId item;
    // on the card
    public string label, icon;
}

// Something for every day played, better as the week goes on, with one of Mira's old voicemails. A missed day
// loses nothing: the next gift is simply the next one. Kept apart from its screen so the logic tests can run it.
public static class DailyGift
{
    public const int Days = 7;
    const string TakenKey = "Gift_Taken", DayKey = "Gift_Day";

    public static readonly Gift[] Week =
    {
        new Gift { supply = 75, label = "75 SP", icon = "Cache" },
        new Gift { item = ItemId.Mine, count = 1, label = "Mine", icon = "Mine" },
        new Gift { supply = 125, label = "125 SP", icon = "Cache" },
        new Gift { item = ItemId.GrenadePack, count = 1, label = "Grenades", icon = "GrenadePack" },
        new Gift { supply = 200, label = "200 SP", icon = "Cache" },
        new Gift { item = ItemId.Turret, count = 1, label = "Turret", icon = "Turret" },
        new Gift { supply = 400, xp = 250, label = "400 SP", icon = "RareCache" },
    };

    // how many have ever been taken; also which voicemail comes next
    public static int Taken => PlayerPrefs.GetInt(TakenKey, 0);
    public static int DayOfWeek => Taken % Days;
    public static bool Ready(DateTime today) => PlayerPrefs.GetString(DayKey, string.Empty) != PlayerProfile.DateKey(today);

    // an offer to double what the bag has no room for would be an ad watched for nothing
    public static bool WorthDoubling
    {
        get
        {
            Gift gift = Week[DayOfWeek];
            return gift.count == 0 || Inventory.Count(gift.item) + gift.count * 2 <= Inventory.Get(gift.item).maxStack;
        }
    }

    // ---------- Coming back ----------

    // this many days since the last gift and there is something extra: nobody should come back to a harder game
    public const int AwayDays = 3, BackSupply = 200;
    public const ItemId BackItem = ItemId.Adrenaline;

    // whole days since the last gift; 0 for someone who has never had one
    public static int DaysAway(DateTime today)
    {
        return DateTime.TryParseExact(PlayerPrefs.GetString(DayKey, string.Empty), "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out DateTime last) ? Mathf.Max((int)(today.Date - last).TotalDays, 0) : 0;
    }

    public static bool WelcomeBack(DateTime today) => DaysAway(today) >= AwayDays;

    // hands today's over, twice when an ad was watched for it (the XP stays single); false when it has been taken already. The XP is left to the caller, who can celebrate it
    public static bool Take(DateTime today, out Gift gift, bool twice = false)
    {
        gift = Week[DayOfWeek];
        if (!Ready(today)) return false;
        if (WelcomeBack(today))
        {
            // the extra is never doubled; a full bag gets what the thing costs
            bool room = Inventory.Count(BackItem) < Inventory.Get(BackItem).maxStack;
            if (room) Inventory.Add(BackItem, 1);
            PlayerProfile.AddSupply(BackSupply + (room ? 0 : Inventory.Get(BackItem).cost));
        }
        PlayerPrefs.SetString(DayKey, PlayerProfile.DateKey(today));
        PlayerPrefs.SetInt(TakenKey, Taken + 1);
        int times = twice ? 2 : 1;
        PlayerProfile.AddSupply(gift.supply * times);
        if (gift.count > 0) Inventory.Add(gift.item, gift.count * times);
        PlayerPrefs.Save();
        return true;
    }
}

// Voicemails Mira left before the outbreak, that the player never listened to. One comes back each day. They are
// all from before the first night, so nothing the player chose can make one untrue, and together they tell what she
// had noticed about the trial.
public static class Voicemails
{
    public static readonly string[] All =
    {
        "It's me. You forgot your lunch. I ate it. You're welcome.",
        "Karki Sir stood up today. In class! Everyone clapped and he cried into the register.",
        "The school sent the fees letter again. I hid it behind the rice. Don't be angry.",
        "I rang your work, because you weren't answering. They said you don't do nights.",
        "Mrs Kamala gave me sweets and asked how your arm was. What's wrong with your arm?",
        "I learned the whole song. Both hands. You have to listen to all of it this time.",
        "Suraj says you're scary. I told him you cry at adverts.",
        "Dad's number doesn't ring any more. It just clicks. I still try it on Sundays.",
        "Somebody paid the fees. All of it. I know it was you. I don't know how.",
        "Lila counted the stairs to the lab. Forty-two. She says Karki Sir counts them too.",
        "You were shaking when you came home. I put my blanket on you. You said my name, then a number.",
        "There's a car outside school with Halden written on it. It's been there all week.",
        "Karki Sir wasn't in today. His coat was. Suraj said it was still warm.",
        "I found a plaster in the bin with a little blue 8 on it. What's eight?",
        "Teach me the bike again. I looked down. I always look down.",
        "The lab's locked. Something in there knocks. Three, then two. Jun says it's the pipes.",
        "You missed dinner on my birthday. I kept you a slice. It's gone hard. You still have to eat it.",
        "If I ask you something, will you tell me the truth? Not now. When you're home.",
        "Exams this week. I'll be late. Don't come and get me, I'm not a baby.",
        "Mrs Kamala's lights are on and it's three in the morning. She's just standing there. Ring me back.",
        "I can see our house from the school roof. Your light's on. Good. Goodnight.",
    };

    public static string For(int day) => All[(day < 0 ? 0 : day) % All.Length];
    public static int Number(int day) => (day < 0 ? 0 : day) % All.Length + 1;
}

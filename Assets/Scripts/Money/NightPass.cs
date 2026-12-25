using System;
using UnityEngine;

// One thing on the pass: supply, items for the bag, or a finish.
public class PassReward
{
    public int supply, count;
    public ItemId item;
    // a GunFinish id, or null
    public string finish;

    public string Label => finish != null ? GunFinish.Get(finish).name
        : supply > 0 ? supply.ToString("N0") + " SP"
        : (count > 1 ? count + " x " : string.Empty) + Inventory.Get(item).name;

    // a picture in Resources/Icons; a finish shows its own colour instead
    public string Icon => finish != null ? null : supply >= 500 ? "RareCache" : supply > 0 ? "Cache" : item.ToString();
}

// Twenty tiers, filled by the XP every fight already gives. One lane is everybody's, the other belongs to whoever
// buys the pass. It has no end date: a pass bought today can be finished next year. Buying it late still opens
// every tier already reached. Kept apart from its page so the logic tests can run it.
public static class NightPass
{
    public const int Tiers = 20, XPPerTier = 500;

    public enum State { Locked, NeedsPass, Ready, BagFull, Taken }

    const string XPKey = "Pass_XP", FreeKey = "Pass_FreeTaken", PaidKey = "Pass_PaidTaken";

    static PassReward Supply(int amount) => new PassReward { supply = amount };
    static PassReward Item(ItemId item, int count = 1) => new PassReward { item = item, count = count };
    static PassReward Finish(string id) => new PassReward { finish = id };

    // null where the free lane has nothing
    static readonly PassReward[] Free =
    {
        Supply(100), null, Item(ItemId.Mine), null, Supply(150),
        null, Item(ItemId.Trap, 3), null, Supply(200), null,
        Item(ItemId.Decoy), null, Item(ItemId.GrenadePack), null, Supply(250),
        null, Item(ItemId.Turret), null, null, Supply(500),
    };

    static readonly PassReward[] Paid =
    {
        Finish("nightwatch"), Supply(200), Item(ItemId.GrenadePack), Supply(250), Item(ItemId.Adrenaline),
        Supply(300), Item(ItemId.Turret), Supply(300), Item(ItemId.Mine, 2), Finish("bloodmoon"),
        Supply(400), Item(ItemId.Decoy, 2), Supply(400), Item(ItemId.AmmoCache, 2), Item(ItemId.Adrenaline),
        Supply(500), Item(ItemId.Turret), Supply(650), Supply(1000), Finish("halden"),
    };

    public static int XP => PlayerPrefs.GetInt(XPKey, 0);
    // how many tiers are filled, 0 to 20
    public static int Tier => XP / XPPerTier;
    public static bool Done => Tier >= Tiers;
    public static float Progress => Done ? 1f : XP % XPPerTier / (float)XPPerTier;
    public static int XPToNext => Done ? 0 : XPPerTier - XP % XPPerTier;
    public static bool Bought => Products.Owns(Products.Pass);

    // PlayerProfile.AddXP calls this, and saves
    public static void Earn(int xp)
    {
        if (xp > 0 && !Done) PlayerPrefs.SetInt(XPKey, Mathf.Min(XP + xp, Tiers * XPPerTier));
    }

    // tier: counted from 1, as on the page
    public static PassReward Get(int tier, bool paid) => (paid ? Paid : Free)[tier - 1];

    public static State StateOf(int tier, bool paid)
    {
        if ((PlayerPrefs.GetInt(paid ? PaidKey : FreeKey, 0) & 1 << (tier - 1)) != 0) return State.Taken;
        if (tier > Tier) return State.Locked;
        if (paid && !Bought) return State.NeedsPass;
        PassReward reward = Get(tier, paid);
        // the bag throws away what doesn't fit, so it waits here instead
        bool fits = reward.count == 0 || Inventory.Count(reward.item) + reward.count <= Inventory.Get(reward.item).maxStack;
        return fits ? State.Ready : State.BagFull;
    }

    public static int ReadyCount => CountOf(State.Ready);

    public static int CountOf(State state)
    {
        int found = 0;
        for (int tier = 1; tier <= Tiers; tier++)
        {
            if (Get(tier, false) != null && StateOf(tier, false) == state) found++;
            if (StateOf(tier, true) == state) found++;
        }
        return found;
    }

    public static bool Take(int tier, bool paid)
    {
        PassReward reward = Get(tier, paid);
        if (reward == null || StateOf(tier, paid) != State.Ready) return false;
        string key = paid ? PaidKey : FreeKey;
        PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, 0) | 1 << (tier - 1));
        if (reward.finish != null) GunFinish.Give(reward.finish);
        if (reward.count > 0) Inventory.Add(reward.item, reward.count);
        PlayerProfile.AddSupply(reward.supply);
        PlayerPrefs.Save();
        return true;
    }

    // everything that can be had right now; returns how many that was
    public static int TakeAll()
    {
        int taken = 0;
        for (int tier = 1; tier <= Tiers; tier++)
        {
            if (Take(tier, false)) taken++;
            if (Take(tier, true)) taken++;
        }
        return taken;
    }
}

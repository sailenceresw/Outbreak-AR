using System;
using UnityEngine;

// A pass that is fair to those who pay for it and to those who don't.
public static class NightPassTests
{
    static void Fresh(int tier = 0, bool bought = false)
    {
        PlayerPrefs.DeleteAll();
        PlayerProfile.SupplyPoints = 0;
        NightPass.Earn(tier * NightPass.XPPerTier);
        if (bought) Products.Grant(Products.Pass, true);
    }

    public static void TestXPFillsTiersAndStopsAtTheLast()
    {
        Fresh();
        NightPass.Earn(NightPass.XPPerTier - 1);
        Assert.Equal(0, NightPass.Tier, "one short");
        Assert.Equal(1, NightPass.XPToNext, "and it says so");
        NightPass.Earn(1);
        Assert.Equal(1, NightPass.Tier, "the first");
        NightPass.Earn(1000000);
        Assert.True(NightPass.Tier == NightPass.Tiers && NightPass.Done && NightPass.Progress == 1f, "never past the end");
    }

    public static void TestTheFreeLaneIsFree()
    {
        Fresh(NightPass.Tiers);
        int taken = NightPass.TakeAll();
        Assert.True(taken > 0 && PlayerProfile.SupplyPoints > 0, "something for everybody");
        Assert.Equal(NightPass.State.NeedsPass, NightPass.StateOf(1, true), "the other lane waits for the pass");
        Assert.True(!NightPass.Take(1, true), "and can't be taken without it");
    }

    public static void TestNothingBeforeItsTier()
    {
        Fresh(1, true);
        Assert.Equal(NightPass.State.Locked, NightPass.StateOf(2, true), "tier 2 isn't reached");
        Assert.True(!NightPass.Take(2, true) && NightPass.Take(1, true), "tier 1 is");
    }

    public static void TestNothingIsTakenTwice()
    {
        Fresh(4, true);
        Assert.True(NightPass.TakeAll() > 0, "the first time");
        int supply = PlayerProfile.SupplyPoints;
        Assert.True(NightPass.TakeAll() == 0 && PlayerProfile.SupplyPoints == supply, "and only then");
    }

    public static void TestBuyingLateOpensEveryTierReached()
    {
        Fresh(10);
        NightPass.TakeAll();
        Products.Grant(Products.Pass, true);
        for (int tier = 1; tier <= 10; tier++) Assert.Equal(NightPass.State.Ready, NightPass.StateOf(tier, true), "tier " + tier);
    }

    public static void TestAFullBagLosesNothing()
    {
        Fresh(3, true);
        PassReward grenades = NightPass.Get(3, true);
        Inventory.Add(grenades.item, 99);
        int held = Inventory.Count(grenades.item);
        Assert.Equal(NightPass.State.BagFull, NightPass.StateOf(3, true), "it waits");
        NightPass.TakeAll();
        Assert.Equal(held, Inventory.Count(grenades.item), "nothing thrown away");
        Inventory.Use(grenades.item);
        Assert.True(NightPass.Take(3, true) && Inventory.Count(grenades.item) == held, "taken once there's room");
    }

    public static void TestFinishesAreKept()
    {
        Fresh(1, true);
        Finish first = GunFinish.Get(NightPass.Get(1, true).finish);
        Assert.True(!GunFinish.Owns(first) && !GunFinish.Buy(first), "neither owned nor for sale before");
        NightPass.TakeAll();
        GunFinish.Equip(first);
        Assert.True(GunFinish.Equipped == first, "worn after");
    }

    // the store card makes a promise; this keeps the two together
    public static void TestTheCardTellsTheTruth()
    {
        int supply = 0, finishes = 0;
        for (int tier = 1; tier <= NightPass.Tiers; tier++)
        {
            PassReward reward = NightPass.Get(tier, true);
            Assert.True(reward != null && reward.Label.Length > 0, "the paid lane has something at tier " + tier);
            supply += reward.supply;
            if (reward.finish == null) continue;
            finishes++;
            Assert.True(GunFinish.Get(reward.finish).id == reward.finish && GunFinish.Get(reward.finish).pass, reward.finish + " exists and is the pass's own");
        }
        string line = finishes + " finishes, " + supply.ToString("N0") + " SP and gear over " + NightPass.Tiers + " tiers";
        Assert.Equal(line, Products.Get(Products.Pass).line, "the card");
    }

    public static void TestEveryPassFinishIsOnThePass()
    {
        foreach (Finish finish in GunFinish.All)
        {
            if (!finish.pass) continue;
            bool found = false;
            for (int tier = 1; tier <= NightPass.Tiers; tier++) found |= NightPass.Get(tier, true).finish == finish.id;
            Assert.True(found, finish.name + " can be had");
        }
    }

    public static void TestTheFinishPackBringsItsThree()
    {
        Fresh();
        Finish[] pack = Array.FindAll(GunFinish.All, finish => finish.product == Products.Finishes);
        Assert.Equal(3, pack.Length, "as the card says");
        foreach (Finish finish in pack) Assert.True(!GunFinish.Owns(finish) && Products.Get(Products.Finishes).line.Contains(finish.name), finish.name + " is named on the card");
        Products.Grant(Products.Finishes, false);
        foreach (Finish finish in pack) Assert.True(GunFinish.Owns(finish), finish.name + " also comes back on a new phone");
    }

    public static void TestTheTruckBringsItsLoad()
    {
        Fresh();
        Products.Grant("supply_large", true);
        Assert.Equal(6000, PlayerProfile.SupplyPoints, "the exact amount");
    }

    public static void TestResetKeepsThePass()
    {
        Fresh(5, true);
        Products.KeepThrough(PlayerPrefs.DeleteAll);
        Assert.True(NightPass.Bought && NightPass.Tier == 0, "it starts again, still bought");
    }
}

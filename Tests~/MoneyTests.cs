using System;
using UnityEngine;

// Ads that never get in the way of a fight, and purchases that are never lost or handed out twice.
public static class MoneyTests
{
    static void Fresh()
    {
        PlayerPrefs.DeleteAll();
        PlayerProfile.SupplyPoints = 0;
        AdRules.Forget();
        // past the levels without ads
        GameProgress.Unlock(AdRules.FirstAdLevel);
    }

    public static void TestNewPlayersSeeNoFullScreenAds()
    {
        Fresh();
        for (int fight = 1; fight < AdRules.QuietFights; fight++)
        {
            AdRules.FightFinished();
            Assert.True(!AdRules.FullScreenAllowed(fight * 1000f), "quiet after fight " + fight);
        }
        AdRules.FightFinished();
        Assert.True(AdRules.FullScreenAllowed(10000f), "allowed once they've settled in");
    }

    public static void TestTheFirstChapterHasNoFullScreenAds()
    {
        PlayerPrefs.DeleteAll();
        AdRules.Forget();
        for (int i = 0; i < 20; i++) AdRules.FightFinished();
        GameProgress.Unlock(AdRules.FirstAdLevel - 1);
        Assert.True(!AdRules.FullScreenAllowed(9000f), "however often they've died");
        GameProgress.Unlock(AdRules.FirstAdLevel);
        Assert.True(AdRules.FullScreenAllowed(9000f), "from level 5");
        Fresh();
    }

    public static void TestFullScreenAdsKeepTheirDistance()
    {
        Fresh();
        for (int i = 0; i < 10; i++) AdRules.FightFinished();
        AdRules.AdShown(1000f);
        Assert.True(!AdRules.FullScreenAllowed(1001f), "never two in a row");
        for (int i = 0; i < AdRules.FightsBetween; i++) AdRules.FightFinished();
        Assert.True(!AdRules.FullScreenAllowed(1000f + AdRules.SecondsBetween - 1f), "quick fights don't bring it sooner");
        Assert.True(AdRules.FullScreenAllowed(1000f + AdRules.SecondsBetween), "after both the wait and the fights");
        AdRules.AdShown(2000f);
        Assert.True(!AdRules.FullScreenAllowed(9000f), "time alone isn't enough either");
    }

    public static void TestPayingEndsFullScreenAds()
    {
        foreach (string id in new[] { Products.NoAds, Products.Pro })
        {
            Fresh();
            for (int i = 0; i < 10; i++) AdRules.FightFinished();
            Assert.True(AdRules.FullScreenAllowed(5000f), "before paying");
            Products.Grant(id, true);
            Assert.True(!AdRules.FullScreenAllowed(5000f), "never again after " + id);
        }
        Fresh();
    }

    public static void TestCratesAreCountedByTheDay()
    {
        Fresh();
        DateTime today = new DateTime(2026, 12, 24, 23, 0, 0);
        for (int i = 0; i < AdRules.CratesPerDay; i++) Assert.True(AdRules.TakeCrate(today), "crate " + (i + 1));
        Assert.True(!AdRules.TakeCrate(today) && AdRules.CratesLeft(today) == 0, "no more today");
        Assert.Equal(AdRules.CratesPerDay * AdRules.CrateSupply, PlayerProfile.SupplyPoints, "paid for each");
        Assert.Equal(AdRules.CratesPerDay, AdRules.CratesLeft(today.AddHours(2)), "full again after midnight");
        Fresh();
    }

    public static void TestBoughtThingsAreHandedOverOnce()
    {
        Fresh();
        Products.Grant(Products.Starter, true);
        int after = PlayerProfile.SupplyPoints;
        Assert.Equal(Products.StarterSupply, after, "the starter's supply");
        Assert.Equal(2, Inventory.Count(ItemId.Adrenaline), "and its shots");
        Products.Grant(Products.Starter, true);
        Products.Grant(Products.Starter, false);
        Assert.Equal(after, PlayerProfile.SupplyPoints, "a purchase reported twice pays once");
        Products.Grant("supply_small", true);
        Products.Grant("supply_small", true);
        Assert.Equal(after + 2000, PlayerProfile.SupplyPoints, "supply can be bought again and again");
        Products.Grant("not_ours", true);
        Fresh();
    }

    public static void TestRestoringGivesBackWhatIsKeptOnly()
    {
        Fresh();
        Products.Grant(Products.Starter, false);
        Assert.True(Products.Owns(Products.Starter) && PlayerProfile.SupplyPoints == 0, "the finish comes back, the spent supply doesn't");
        Fresh();
    }

    public static void TestResetKeepsPurchases()
    {
        Fresh();
        Products.Grant(Products.Pro, true);
        PlayerPrefs.SetInt("UnlockedLevel", 9);
        Products.KeepThrough(PlayerPrefs.DeleteAll);
        Assert.True(Products.HasPro && PlayerPrefs.GetInt("UnlockedLevel", 0) == 0, "progress goes, Pro stays");
        Fresh();
    }

    public static void TestFinishes()
    {
        Fresh();
        Finish blood = GunFinish.Get("blood"), gold = GunFinish.Get("gold");
        Assert.True(!GunFinish.Buy(blood), "no supply, no finish");
        GunFinish.Equip(blood);
        Assert.True(GunFinish.Equipped == GunFinish.All[0], "can't wear what isn't owned");
        PlayerProfile.SupplyPoints = blood.cost;
        Assert.True(GunFinish.Buy(blood) && PlayerProfile.SupplyPoints == 0 && !GunFinish.Buy(blood), "bought once");
        GunFinish.Equip(blood);
        Assert.True(GunFinish.Equipped == blood, "worn");
        PlayerProfile.SupplyPoints = 99999;
        Assert.True(!GunFinish.Buy(gold), "Black Gold isn't for supply");
        Products.Grant(Products.Pro, true);
        Assert.True(GunFinish.Owns(gold), "it comes with Pro");
        Fresh();
    }

    public static void TestEveryProductSaysWhatItGives()
    {
        foreach (ProductInfo product in Products.All)
        {
            Assert.True(product.name.Length > 0 && product.line.Length > 0 && product.line.Length <= 60, product.id + " is described, briefly");
            if (!product.kept) Assert.True(product.supply > 0 && product.line == product.supply.ToString("N0") + " SP", product.id + " says its exact amount");
        }
    }
}

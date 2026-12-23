// Reloading and the upgrades picked between fights.
using System.Collections.Generic;

public static class MagazineTests
{
    public static void TestReloadTakesOnlyWhatIsCarried()
    {
        var magazine = new Magazine();
        magazine.Fill(12, 5);
        Assert.Equal(5, magazine.Loaded, "can't load more than the player carries");
        Assert.True(!magazine.StartReload(0f, 1f, 12, 5), "nothing left to load");
    }

    public static void TestReloadFinishesOnTime()
    {
        var magazine = new Magazine();
        Assert.True(magazine.StartReload(10f, 1.5f, 12, 30), "an empty gun reloads");
        Assert.True(!magazine.StartReload(10.5f, 1.5f, 12, 30), "a reload can't be restarted");
        Assert.True(!magazine.Tick(11f, 12, 30), "not finished yet");
        Assert.True(magazine.Tick(11.5f, 12, 30), "finished");
        Assert.Equal(12, magazine.Loaded, "full magazine");
        Assert.True(!magazine.Tick(12f, 12, 30), "finishes only once");
    }

    public static void TestCancelKeepsLoadedRounds()
    {
        var magazine = new Magazine();
        magazine.Fill(12, 30);
        magazine.Spend();
        magazine.StartReload(0f, 1f, 12, 29);
        magazine.Cancel();
        Assert.True(!magazine.Tick(5f, 12, 29), "a cancelled reload never finishes");
        Assert.Equal(11, magazine.Loaded, "rounds in the gun stay there");
    }

    public static void TestEveryGunHasAMagazine()
    {
        foreach (WeaponDefinition weapon in Arsenal.All)
        {
            Assert.True(weapon.magazineSize > 0, weapon.name + " needs a magazine size");
            Assert.True(weapon.reloadSeconds > 0f, weapon.name + " needs a reload time");
            Assert.True(weapon.magazineSize <= weapon.startAmmo, weapon.name + " can't fill its magazine at the start");
        }
    }
}

public static class RunPerksTests
{
    public static void TestOfferIsThreeDifferentPerks()
    {
        RunPerks.Reset();
        for (int seed = 0; seed < 50; seed++)
        {
            var random = new System.Random(seed);
            List<PerkId> offer = RunPerks.Offer(true, random.Next);
            Assert.Equal(RunPerks.Choices, offer.Count, "three cards");
            Assert.Equal(offer.Count, new HashSet<PerkId>(offer).Count, "no repeats");
        }
    }

    public static void TestPatchUpOnlyWhenHurt()
    {
        RunPerks.Reset();
        for (int seed = 0; seed < 50; seed++)
        {
            var random = new System.Random(seed);
            Assert.True(!RunPerks.Offer(false, random.Next).Contains(PerkId.PatchUp), "no healing at full health");
        }
    }

    public static void TestMaxedPerksAreNotOffered()
    {
        RunPerks.Reset();
        foreach (PerkDefinition perk in RunPerks.All)
        {
            for (int i = 0; i < 5; i++) RunPerks.Take(perk.id);
            Assert.True(RunPerks.Level(perk.id) <= perk.values.Length, perk.name + " stops at its top level");
        }
        Assert.Equal(0, RunPerks.Offer(false, n => 0).Count, "nothing left to offer");
        Assert.Equal(1, RunPerks.Offer(true, n => 0).Count, "healing is always there for a hurt player");
        RunPerks.Reset();
        Assert.Equal(0f, RunPerks.Value(PerkId.ThickSkin), "a new run starts without perks");
    }

    public static void TestCardShowsWhatYouGet()
    {
        RunPerks.Reset();
        foreach (PerkDefinition perk in RunPerks.All)
        {
            if (perk.id == PerkId.PatchUp) continue;
            for (int i = 0; i < perk.values.Length; i++)
            {
                float promised = RunPerks.NextValue(perk.id);
                RunPerks.Take(perk.id);
                Assert.Equal(promised, RunPerks.Value(perk.id), perk.name + " gives what its card said");
            }
        }
        RunPerks.Reset();
    }
}

using System;
using UnityEngine;

public class ProductInfo
{
    // as typed into Google Play Console and App Store Connect
    public string id, name, line;
    // bought once and kept
    public bool kept;
    public int supply;
}

// What can be bought with real money, and what the player owns of it. Nothing here is needed to finish the story,
// and every purchase says exactly what it gives: no random boxes.
public static class Products
{
    public const string Pro = "outbreak_pro", NoAds = "no_ads", Starter = "starter_pack", Pass = "night_pass", Finishes = "finish_pack";
    public const int StarterSupply = 1500;

    public static readonly ProductInfo[] All =
    {
        new ProductInfo { id = Pro, name = "Outbreak Pro", line = "No ads and every reward, for good", kept = true },
        new ProductInfo { id = NoAds, name = "No Ads", line = "No full-screen ads between fights", kept = true },
        new ProductInfo { id = Starter, name = "Starter Pack", line = "1,500 SP, 2 Adrenaline Shots and the Hazard finish", kept = true, supply = StarterSupply },
        // the next pass gets an id of its own, so this one stays bought and can still be finished
        new ProductInfo { id = Pass, name = "Night Pass", line = "3 finishes, 4,000 SP and gear over 20 tiers", kept = true },
        new ProductInfo { id = Finishes, name = "Finish Pack", line = "Old Bone, Ember and Midnight, for every gun", kept = true },
        new ProductInfo { id = "supply_small", name = "Supply Crate", line = "1,000 SP", supply = 1000 },
        new ProductInfo { id = "supply_large", name = "Supply Truck", line = "6,000 SP", supply = 6000 },
    };

    public static ProductInfo Get(string id) => Array.Find(All, product => product.id == id);

    // ---------- What is owned ----------

    static string OwnKey(string id) => "Bought_" + id;
    public static bool Owns(string id) => PlayerPrefs.GetInt(OwnKey(id), 0) == 1;
    public static bool HasPro => Owns(Pro);
    public static bool AdFree => HasPro || Owns(NoAds);

    // raised when something is handed over, so open screens can redraw
    public static event Action Changed;

    // paid: just bought, so used-up parts are handed out too. Not paid: found again after a reinstall.
    public static void Grant(string id, bool paid)
    {
        ProductInfo product = Get(id);
        if (product == null) return;
        bool had = Owns(id);
        if (product.kept)
        {
            if (had) return;
            PlayerPrefs.SetInt(OwnKey(id), 1);
        }
        if (paid)
        {
            if (product.supply > 0) PlayerProfile.AddSupply(product.supply);
            if (id == Starter) Inventory.Add(ItemId.Adrenaline, 2);
        }
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // "Reset progress" erases the game, never what was paid for
    public static void KeepThrough(Action erase)
    {
        bool[] owned = Array.ConvertAll(All, product => Owns(product.id));
        erase();
        for (int i = 0; i < All.Length; i++) if (owned[i]) PlayerPrefs.SetInt(OwnKey(All[i].id), 1);
        PlayerPrefs.Save();
    }

    // supply from map sites and hunts
    public static int Bonus(int supply) => HasPro ? supply + supply / 2 : supply;
}

using System;
using UnityEngine;

// The moments money comes into the game, for the rest of the game to call. Every one of them works without an ad
// network or a shop: offers are then simply not made, and nothing ever waits.
public static class Earning
{
    static bool began;

    public static void Begin()
    {
        if (began) return;
        began = true;
        IPurchases purchases = MoneyServices.Purchases;
        if (purchases != null)
        {
            purchases.Granted += Products.Grant;
            purchases.Granted += (id, paid) => { if (paid) Track.Event("bought", "product", id); };
            purchases.Begin(Array.ConvertAll(Products.All, product => (product.id, product.kept)));
        }
    }

    // Apart from the shop, because in some countries it opens with a question about ads. Nobody should meet that
    // before they've met a zombie, so it waits until two levels are done.
    public const int AdsFromLevel = 2;

    public static void BeginAds()
    {
        if (GameProgress.UnlockedLevel >= AdsFromLevel) MoneyServices.Ads?.Begin();
    }

    public static bool HasShop => MoneyServices.Purchases != null;
    // the store page is worth opening
    public static bool HasAnything => HasShop || MoneyServices.Ads != null;

    // ---------- Rewards ----------

    // Pro gets every reward without watching anything
    public static bool RewardReady => Products.HasPro || MoneyServices.Ads != null && MoneyServices.Ads.RewardedReady;

    // "WATCH AD" on the button only when there is one to watch
    public static string RewardLabel(string label) => Products.HasPro ? label : label + "\n<size=62%>Watch an ad</size>";

    // place: where the offer was, for the play report
    public static void Reward(Action earned, string place)
    {
        if (Products.HasPro)
        {
            earned();
            return;
        }
        if (!RewardReady) return;
        Quiet(true);
        MoneyServices.Ads.ShowRewarded(watched =>
        {
            Quiet(false);
            AdRules.AdShown(Time.realtimeSinceStartup);
            Track.Event("reward_ad", "place", place, "watched", watched);
            if (watched) earned();
        });
    }

    // ---------- Between fights ----------

    // carries on straight away unless an ad is due and ready
    public static void Between(Action next)
    {
        IAds ads = MoneyServices.Ads;
        if (ads == null || !AdRules.FullScreenAllowed(Time.realtimeSinceStartup) || !ads.FullScreenReady)
        {
            next();
            return;
        }
        Quiet(true);
        ads.ShowFullScreen(() =>
        {
            Quiet(false);
            AdRules.AdShown(Time.realtimeSinceStartup);
            Track.Event("full_ad", "level", GameProgress.UnlockedLevel + 1);
            next();
        });
    }

    // the horde shouldn't groan over an advert
    static void Quiet(bool on)
    {
        AudioListener.pause = on;
    }

    // ---------- Shop ----------

    public static string Price(string id) => MoneyServices.Purchases?.Price(id);

    public static void Buy(string id, Action<bool> finished)
    {
        if (MoneyServices.Purchases == null) finished(false);
        else MoneyServices.Purchases.Buy(id, finished);
    }
}

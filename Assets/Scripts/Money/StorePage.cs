using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The shop's STORE tab: Pro on the left with everything it gives, and on the right a free crate, three
// one-off purchases and two sizes of supply. The Night Pass has a tab of its own. Each card says exactly what is inside.
public static class StorePage
{
    static readonly string[] ProGives =
    {
        "No ads at all", "Every reward without watching", "50% more supply from sites and hunts", "Black Gold finish for every gun", "PRO on your profile",
    };

    public static void Build(RectTransform list, TMP_Text template, Action<string> say, Action refresh)
    {
        BuildPro(list, template, say, refresh);

        RectTransform side = UIKit.Rect(list, "Offers", new Vector2(ProWidth, 0f), Vector2.one);
        side.offsetMin = new Vector2(20f, 0f);
        BuildCrate(side, template, refresh);
        Offer(side, template, Products.Get(Products.NoAds), "Outbreak", 1, say, refresh);
        Offer(side, template, Products.Get(Products.Starter), "GrenadePack", 2, say, refresh);
        Offer(side, template, Products.Get(Products.Finishes), "Swap", 3, say, refresh);
        Offer(side, template, Products.Get("supply_small"), "Ammo", 4, say, refresh);
        Offer(side, template, Products.Get("supply_large"), "RareCache", 5, say, refresh);
    }

    const float ProWidth = 0.34f;

    static void BuildPro(RectTransform list, TMP_Text template, Action<string> say, Action refresh)
    {
        RectTransform card = UIKit.Card(list, "Pro", Vector2.zero, new Vector2(ProWidth, 1f), new Color(0.17f, 0.125f, 0.06f, 0.97f), UIStyle.Gold);
        RectTransform stage = UIKit.Stage(card, new Vector2(0f, 0.66f), Vector2.one, UIStyle.Gold, 0.75f);
        stage.offsetMin = new Vector2(3f, 0f);
        stage.offsetMax = new Vector2(-3f, -3f);
        UIKit.Picture(stage, Resources.Load<Sprite>("WeaponIcons/Revolver"), new Vector2(0.46f, 0.06f), new Vector2(0.98f, 0.94f), new Color(1f, 0.86f, 0.55f));
        TMP_Text title = UIKit.Heading(stage, template, "OUTBREAK\n<color=#FFB540>PRO</color>", 52f, TextAlignmentOptions.MidlineLeft, new Vector2(0.06f, 0f), new Vector2(0.55f, 1f));
        title.lineSpacing = -22f;
        UIKit.AutoSize(title, 26f);

        for (int i = 0; i < ProGives.Length; i++)
        {
            float top = 0.63f - i * 0.083f;
            Image dot = UIKit.Rect(card, "Dot", new Vector2(0.07f, top - 0.04f), new Vector2(0.07f, top - 0.04f)).gameObject.AddComponent<Image>();
            dot.rectTransform.sizeDelta = new Vector2(12f, 12f);
            dot.sprite = GameFX.WhiteSprite;
            dot.color = UIStyle.Gold;
            dot.raycastTarget = false;
            TMP_Text line = UIKit.Text(card, template, ProGives[i], 27f, TextAlignmentOptions.MidlineLeft, new Vector2(0.11f, top - 0.08f), new Vector2(0.97f, top));
            line.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.AutoSize(line, 16f);
        }

        Button buy = BuyButton(card, template, Products.Get(Products.Pro), 38f, say, refresh);
        UIKit.Stretch((RectTransform)buy.transform, new Vector2(0.05f, 0.035f), new Vector2(0.95f, 0.195f));
        if (buy.interactable) UIStyle.AddSheen(buy);
    }

    // earned rather than bought: watch an ad, or simply take it with Pro
    static void BuildCrate(RectTransform side, TMP_Text template, Action refresh)
    {
        int left = AdRules.CratesLeft(DateTime.Now);
        RectTransform card = Card(side, template, "Cache", "Free Crate", AdRules.CrateSupply + " SP. " + (left > 0 ? left + " left today" : "Back tomorrow"), 0, UIStyle.Toxic);
        bool ready = left > 0 && Earning.RewardReady;
        Button take = UIStyle.NewButton(card, template, left <= 0 ? "TOMORROW" : Products.HasPro ? "TAKE IT" : ready ? "WATCH AD" : "NO AD RIGHT NOW", UIStyle.Toxic, 27f, () =>
            Earning.Reward(() =>
            {
                if (AdRules.TakeCrate(DateTime.Now)) GameAudio.Play(GameAudio.PowerUp, 0.8f);
                refresh();
            }, "crate"));
        if (ready) UIStyle.Primary(take, UIStyle.Toxic);
        Place(take, ready);
    }

    static void Offer(RectTransform side, TMP_Text template, ProductInfo product, string icon, int index, Action<string> say, Action refresh)
    {
        RectTransform card = Card(side, template, icon, product.name, product.line, index, UIStyle.Gold);
        Button buy = BuyButton(card, template, product, 30f, say, refresh);
        Place(buy, buy.interactable);
    }

    static RectTransform Card(RectTransform side, TMP_Text template, string icon, string name, string line, int index, Color accent)
    {
        RectTransform card = UIKit.Card(side, name, Vector2.zero, Vector2.one, UIStyle.PanelLight, UIStyle.Line);
        UIKit.PlaceInGrid(card, index, 3, 2);
        UIStyle.AddTick(card, accent);
        RectTransform stage = UIKit.Stage(card, new Vector2(0f, 0.6f), Vector2.one, accent, 0.4f);
        stage.offsetMin = new Vector2(3f, 0f);
        stage.offsetMax = new Vector2(-3f, -3f);
        UIKit.Picture(stage, UIStyle.Icon(icon), new Vector2(0.1f, 0.12f), new Vector2(0.9f, 0.88f), Color.Lerp(accent, Color.white, 0.4f));
        TMP_Text title = UIKit.Heading(card, template, name, 30f, TextAlignmentOptions.Midline, new Vector2(0.04f, 0.46f), new Vector2(0.96f, 0.6f));
        title.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(title, 17f);
        TMP_Text detail = UIKit.Text(card, template, line, 23f, TextAlignmentOptions.Top, new Vector2(0.05f, 0.27f), new Vector2(0.95f, 0.46f));
        detail.color = UIStyle.Dim;
        UIKit.AutoSize(detail, 15f);
        return card;
    }

    static void Place(Button button, bool usable)
    {
        UIKit.Stretch((RectTransform)button.transform, new Vector2(0.06f, 0.05f), new Vector2(0.94f, 0.25f));
        UIKit.AutoSize(button.GetComponentInChildren<TMP_Text>(), 14f);
        button.interactable = usable;
    }

    // the shop's own price, in the player's money; OWNED once it's theirs
    public static Button BuyButton(RectTransform card, TMP_Text template, ProductInfo product, float size, Action<string> say, Action refresh)
    {
        // Pro has No Ads in it
        bool owned = product.kept && (Products.Owns(product.id) || product.id == Products.NoAds && Products.HasPro);
        string price = Earning.Price(product.id);
        Button button = UIStyle.NewButton(card, template, owned ? "OWNED" : price ?? "NOT AVAILABLE", UIStyle.Gold, size, () =>
        {
            say("Opening the shop...");
            Earning.Buy(product.id, bought =>
            {
                GameAudio.Play(bought ? GameAudio.Fanfare : GameAudio.DryFire, 0.7f);
                refresh();
                // cancelled, or paid for later; anything bought is handed over by itself
                if (!bought) say("Nothing was bought");
            });
        });
        button.interactable = !owned && price != null;
        if (button.interactable) UIStyle.Primary(button, UIStyle.Gold);
        return button;
    }
}

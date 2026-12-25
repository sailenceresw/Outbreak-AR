using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The shop's PASS tab: how far along it is and the button to buy it on the left, five tiers at a time on the right
// with the free lane over the paid one. Without a shop behind it only the free lane shows.
public static class NightPassPage
{
    const int PerPage = 5, Pages = NightPass.Tiers / PerPage;
    const float Side = 0.27f, LaneNames = 0.09f, Footer = 0.15f, TierRow = 0.09f;

    static int page;

    // opens where the player is
    public static void Open() => page = Mathf.Clamp(NightPass.Tier / PerPage, 0, Pages - 1);

    public static void Build(RectTransform list, TMP_Text template, Action<string> say, Action refresh)
    {
        BuildSide(list, template, say, refresh);

        RectTransform right = UIKit.Rect(list, "Tiers", new Vector2(Side, 0f), Vector2.one);
        right.offsetMin = new Vector2(20f, 0f);
        bool paidLane = Earning.HasShop || NightPass.Bought;
        float laneHeight = (1f - Footer - TierRow) / (paidLane ? 2f : 1f);
        BuildTierNumbers(right, template);
        BuildLane(right, template, false, 1f - TierRow - laneHeight, 1f - TierRow);
        if (paidLane) BuildLane(right, template, true, Footer, Footer + laneHeight);
        BuildFooter(right, template, say, refresh);
    }

    static void BuildSide(RectTransform list, TMP_Text template, Action<string> say, Action refresh)
    {
        RectTransform card = UIKit.Card(list, "Pass", Vector2.zero, new Vector2(Side, 1f), new Color(0.07f, 0.085f, 0.12f, 0.97f), UIStyle.XP);
        RectTransform stage = UIKit.Stage(card, new Vector2(0f, 0.68f), Vector2.one, UIStyle.XP, 0.6f);
        stage.offsetMin = new Vector2(3f, 0f);
        stage.offsetMax = new Vector2(-3f, -3f);
        TMP_Text title = UIKit.Heading(stage, template, "NIGHT\n<color=#78C2F2>PASS</color>", 64f, TextAlignmentOptions.Midline, new Vector2(0.05f, 0.04f), new Vector2(0.95f, 0.96f));
        title.lineSpacing = -22f;
        UIKit.AutoSize(title, 30f);

        TMP_Text tier = UIKit.Heading(card, template, NightPass.Done ? "FINISHED" : "TIER " + NightPass.Tier + " <color=#B0A99D>OF " + NightPass.Tiers + "</color>",
            38f, TextAlignmentOptions.Midline, new Vector2(0.06f, 0.56f), new Vector2(0.94f, 0.66f));
        UIKit.AutoSize(tier, 22f);
        UIKit.Bar(card, new Vector2(0.08f, 0.52f), new Vector2(0.92f, 0.545f), UIStyle.XP).fillAmount = NightPass.Progress;
        Line(card, template, NightPass.Done ? "Every tier is filled" : NightPass.XPToNext + " XP to the next tier", 0.44f, UIStyle.Bone);

        bool shop = Earning.HasShop;
        Line(card, template, shop ? "Every fight and mission fills it.\nNo end date: finish it whenever you like." : "Every fight and mission fills it.", 0.31f, UIStyle.Dim);
        if (!shop) return;
        ProductInfo product = Products.Get(Products.Pass);
        Line(card, template, product.line, 0.195f, UIStyle.Gold);
        Button buy = StorePage.BuyButton(card, template, product, 36f, say, refresh);
        UIKit.Stretch((RectTransform)buy.transform, new Vector2(0.05f, 0.035f), new Vector2(0.95f, 0.18f));
        if (buy.interactable) UIStyle.AddSheen(buy);
    }

    static void Line(RectTransform card, TMP_Text template, string words, float bottom, Color color)
    {
        TMP_Text text = UIKit.Text(card, template, words, 25f, TextAlignmentOptions.Midline, new Vector2(0.05f, bottom), new Vector2(0.95f, bottom + (bottom > 0.4f ? 0.07f : 0.115f)));
        text.color = color;
        UIKit.AutoSize(text, 15f);
    }

    // column 0 is the first tier on this page
    static void Column(int column, out float left, out float right)
    {
        float width = (1f - LaneNames) / PerPage;
        left = LaneNames + column * width + 0.006f;
        right = LaneNames + (column + 1) * width - 0.006f;
    }

    static void BuildTierNumbers(RectTransform right, TMP_Text template)
    {
        for (int i = 0; i < PerPage; i++)
        {
            int tier = page * PerPage + i + 1;
            Column(i, out float from, out float to);
            TMP_Text number = UIKit.Heading(right, template, tier.ToString(), 34f, TextAlignmentOptions.Midline, new Vector2(from, 1f - TierRow), new Vector2(to, 1f));
            number.color = tier <= NightPass.Tier ? UIStyle.XP : UIStyle.Dim;
        }
    }

    static void BuildLane(RectTransform right, TMP_Text template, bool paid, float bottom, float top)
    {
        TMP_Text name = UIKit.Heading(right, template, paid ? "PASS" : "FREE", 28f, TextAlignmentOptions.MidlineLeft, new Vector2(0f, bottom), new Vector2(LaneNames, top));
        name.color = paid ? UIStyle.Gold : UIStyle.Bone;
        UIKit.AutoSize(name, 16f);

        for (int i = 0; i < PerPage; i++)
        {
            int tier = page * PerPage + i + 1;
            PassReward reward = NightPass.Get(tier, paid);
            if (reward == null) continue;
            Column(i, out float from, out float to);
            BuildReward(right, template, reward, NightPass.StateOf(tier, paid), paid, new Vector2(from, bottom + 0.012f), new Vector2(to, top - 0.012f));
        }
    }

    static void BuildReward(RectTransform right, TMP_Text template, PassReward reward, NightPass.State state, bool paid, Vector2 min, Vector2 max)
    {
        bool ready = state == NightPass.State.Ready, taken = state == NightPass.State.Taken;
        Color accent = paid ? UIStyle.Gold : UIStyle.Bone;
        RectTransform card = UIKit.Card(right, reward.Label, min, max, UIStyle.PanelLight, ready ? UIStyle.Toxic : UIStyle.Line);
        if (ready) UIStyle.AddTick(card, UIStyle.Toxic);

        Vector2 pictureMin = new Vector2(0.18f, 0.46f), pictureMax = new Vector2(0.82f, 0.93f);
        if (reward.finish != null)
        {
            Color swatch = GunFinish.Get(reward.finish).swatch;
            RectTransform stage = UIKit.Stage(card, pictureMin, pictureMax, swatch, taken ? 0.3f : 1f);
            UIKit.Picture(stage, Resources.Load<Sprite>("WeaponIcons/Revolver"), new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), Color.Lerp(swatch, Color.white, 0.35f));
        }
        else UIKit.Picture(card, UIStyle.Icon(reward.Icon), pictureMin, pictureMax, taken ? UIStyle.Track : accent);

        TMP_Text label = UIKit.Text(card, template, reward.Label, 25f, TextAlignmentOptions.Midline, new Vector2(0.04f, 0.2f), new Vector2(0.96f, 0.45f));
        label.color = taken ? UIStyle.Dim : UIStyle.Bone;
        UIKit.AutoSize(label, 14f);
        TMP_Text note = UIKit.Text(card, template, Note(state), 21f, TextAlignmentOptions.Midline, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.19f));
        note.color = ready ? UIStyle.Toxic : state == NightPass.State.BagFull ? UIStyle.Gold : UIStyle.Dim;
        UIKit.AutoSize(note, 13f);
    }

    static string Note(NightPass.State state)
    {
        switch (state)
        {
            case NightPass.State.Taken: return "Taken";
            case NightPass.State.Ready: return "Ready";
            case NightPass.State.BagFull: return "Bag full, it waits";
            case NightPass.State.NeedsPass: return "With the pass";
            default: return string.Empty;
        }
    }

    static void BuildFooter(RectTransform right, TMP_Text template, Action<string> say, Action refresh)
    {
        Turn(right, template, "EARLIER", -1, 0f, 0.2f, refresh);
        Turn(right, template, "LATER", 1, 0.215f, 0.415f, refresh);

        int ready = NightPass.ReadyCount;
        Button take = UIStyle.NewButton(right, template, ready > 0 ? "TAKE ALL (" + ready + ")" : "NOTHING TO TAKE YET", UIStyle.Toxic, 32f, () =>
        {
            int taken = NightPass.TakeAll();
            int waiting = NightPass.CountOf(NightPass.State.BagFull);
            GameAudio.Play(GameAudio.PowerUp, 0.8f);
            Track.Event("pass_taken", "tier", NightPass.Tier, "count", taken, "bought", NightPass.Bought);
            refresh();
            if (waiting > 0) say("Bag full: " + waiting + " waiting here");
        });
        if (ready > 0) UIStyle.Primary(take, UIStyle.Toxic);
        take.interactable = ready > 0;
        UIKit.Stretch((RectTransform)take.transform, new Vector2(0.5f, 0f), new Vector2(1f, Footer - 0.02f));
        UIKit.AutoSize(take.GetComponentInChildren<TMP_Text>(), 18f);
    }

    static void Turn(RectTransform right, TMP_Text template, string label, int by, float from, float to, Action refresh)
    {
        Button button = UIStyle.NewButton(right, template, label, UIStyle.Steel, 26f, () =>
        {
            page = Mathf.Clamp(page + by, 0, Pages - 1);
            GameAudio.Play(GameAudio.DryFire, 0.5f, 1.3f);
            refresh();
        });
        button.interactable = page + by >= 0 && page + by < Pages;
        UIKit.Stretch((RectTransform)button.transform, new Vector2(from, 0f), new Vector2(to, Footer - 0.02f));
        UIKit.AutoSize(button.GetComponentInChildren<TMP_Text>(), 16f);
    }
}

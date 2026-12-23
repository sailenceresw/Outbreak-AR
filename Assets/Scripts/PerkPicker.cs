using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// The "choose an upgrade" screen between levels and Endless waves. It waits for a tap.
public class PerkPicker : MonoBehaviour
{
    // taps are ignored for a moment, so a player still hammering FIRE doesn't pick a card by accident
    const float TapDelay = 0.7f;

    static PerkPicker open;

    Action<PerkId> onPicked;
    float acceptAt;

    public static bool IsOpen => open != null;

    public static void Show(Canvas canvas, TMP_Text template, List<PerkId> offer, Action<PerkId> onPicked)
    {
        CloseOpen();
        RectTransform root = UIKit.Screen(canvas, "PerkPicker", 0.25f);
        PerkPicker picker = root.gameObject.AddComponent<PerkPicker>();
        picker.onPicked = onPicked;
        picker.acceptAt = Time.unscaledTime + TapDelay;
        open = picker;

        RectTransform page = UIKit.Rect(root, "Page", Vector2.zero, Vector2.one);
        UIKit.Heading(page, template, "CHOOSE AN UPGRADE", 60f, TextAlignmentOptions.Center, new Vector2(0.05f, 0.81f), new Vector2(0.95f, 0.95f));
        TMP_Text note = UIKit.Text(page, template, "It lasts until this run ends", 28f, TextAlignmentOptions.Center, new Vector2(0.05f, 0.74f), new Vector2(0.95f, 0.81f));
        note.color = UIStyle.Dim;

        for (int i = 0; i < offer.Count; i++)
        {
            PerkId id = offer[i];
            PerkDefinition perk = RunPerks.Get(id);
            Color accent = id == PerkId.PatchUp ? UIStyle.Toxic : UIStyle.Gold;
            Button card = UIStyle.NewButton(page, template, string.Empty, accent, 28f, () => picker.Pick(id));
            RectTransform rect = (RectTransform)card.transform;
            // side by side, in the middle however many there are
            float left = 0.5f + (i - offer.Count * 0.5f) * 0.29f;
            UIKit.Stretch(rect, new Vector2(left + 0.008f, 0.1f), new Vector2(left + 0.282f, 0.7f));

            UIKit.Picture(rect, UIStyle.Icon(IconFor(id)), new Vector2(0.2f, 0.58f), new Vector2(0.8f, 0.92f), accent);
            TMP_Text name = UIKit.Heading(rect, template, perk.name.ToUpper(), 38f, TextAlignmentOptions.Center, new Vector2(0.05f, 0.42f), new Vector2(0.95f, 0.56f));
            name.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.AutoSize(name, 20f);
            TMP_Text effect = UIKit.Text(rect, template, RunPerks.NextDescription(id), 29f, TextAlignmentOptions.Top, new Vector2(0.08f, 0.2f), new Vector2(0.92f, 0.41f));
            UIKit.AutoSize(effect, 19f);
            // levels already taken, and the one on offer
            if (id != PerkId.PatchUp) UIKit.Pips(rect, RunPerks.Level(id) + 1, perk.values.Length, accent, new Vector2(0.3f, 0.09f), new Vector2(0.72f, 0.125f));
        }
        UIEnter.Play(root.gameObject, page);
    }

    static string IconFor(PerkId id)
    {
        switch (id)
        {
            case PerkId.ShockRounds: return "RapidFire";
            case PerkId.PiercingRounds: return "HollowPoints";
            case PerkId.BlastKills: return "Shockwave";
            case PerkId.Headhunter: return "Fire";
            case PerkId.FastHands: return "Swap";
            case PerkId.ThickSkin: return "Profile";
            case PerkId.Scavenger: return "Cache";
            default: return "Health";
        }
    }

    // a restart from the pause menu while the cards are up
    public static void CloseOpen()
    {
        if (open != null) Destroy(open.gameObject);
        open = null;
    }

    void Pick(PerkId id)
    {
        if (Time.unscaledTime < acceptAt || open != this) return;
        GameAudio.Play(GameAudio.PowerUp, 0.7f, 1.1f);
        CloseOpen();
        onPicked?.Invoke(id);
    }

    void OnDestroy()
    {
        if (open == this) open = null;
    }
}

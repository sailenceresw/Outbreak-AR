using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// The Zombie-dex screen: one card per kind of zombie with its rarity, how many have been caught
// and whether its mutant has been found. Unseen kinds stay hidden. Built at runtime.
public class DexMenu : MonoBehaviour
{
    TMP_Text template;
    Action onClosed;

    public static DexMenu Show(Canvas canvas, TMP_Text template, Action onClosed)
    {
        RectTransform root = UIKit.Screen(canvas, "DexMenu");
        DexMenu menu = root.gameObject.AddComponent<DexMenu>();
        menu.template = template;
        menu.onClosed = onClosed;
        menu.Build(root);
        return menu;
    }

    void Update()
    {
        if (PauseMenu.BackPressed()) Close();
    }

    void Build(RectTransform root)
    {
        RectTransform body = UIKit.Header(root, template, "ZOMBIE-DEX", Close, out TMP_Text status);
        status.text = ZombieDex.SpeciesCaught + " of " + ZombieDex.CatchableSpecies + " kinds caught    <color=#78C2F2>" + Inventory.Count(ItemId.Trap) + " traps</color>";

        DexEntry[] entries = ZombieDex.Entries;
        const int columns = 3;
        int rows = Mathf.CeilToInt(entries.Length / (float)columns);
        for (int i = 0; i < entries.Length; i++) AddCard(body, entries[i], i, columns, rows);
    }

    void AddCard(RectTransform body, DexEntry entry, int index, int columns, int rows)
    {
        int seen = ZombieDex.Seen(entry.type);
        int caught = ZombieDex.Caught(entry.type);
        int mutants = ZombieDex.MutantsCaught(entry.type);
        Color rarityColor = ZombieDex.RarityColor(entry.rarity);
        bool known = seen > 0 || caught > 0;

        RectTransform card = UIKit.Card(body, entry.name, Vector2.zero, Vector2.one, known ? UIStyle.PanelLight : UIStyle.Panel, UIStyle.Line);
        UIKit.PlaceInGrid(card, index, columns, rows);

        // the portrait fills the left side, cropped by the card: the zombie itself once seen, a black silhouette
        // until then; a caught mutant swaps in its purple portrait
        RectTransform frame = UIKit.Rect(card, "Portrait", Vector2.zero, new Vector2(0.38f, 1f));
        frame.offsetMin = new Vector2(3f, 3f);
        frame.offsetMax = new Vector2(0f, -3f);
        UIKit.Fill(frame.gameObject, known ? new Color(rarityColor.r, rarityColor.g, rarityColor.b, 0.1f) : new Color(1f, 1f, 1f, 0.03f)).raycastTarget = false;
        frame.gameObject.AddComponent<RectMask2D>();
        // the pictures have a wide empty border, so they're drawn larger than the frame
        UIKit.Picture(frame, Portrait(entry.type, mutants > 0), new Vector2(-0.5f, -0.2f), new Vector2(1.5f, 1.2f),
            known ? Color.white : new Color(0f, 0f, 0f, 0.9f));
        // a stripe down the edge of the picture shows the rarity
        RectTransform stripe = UIKit.Rect(card, "Rarity", new Vector2(0.38f, 0f), new Vector2(0.38f, 1f));
        stripe.offsetMin = new Vector2(0f, 3f);
        stripe.offsetMax = new Vector2(5f, -3f);
        UIKit.Fill(stripe.gameObject, known ? rarityColor : UIStyle.Track).raycastTarget = false;

        const float left = 0.43f;
        TMP_Text name = UIKit.Heading(card, template, known ? entry.name.ToUpper() : "UNKNOWN", 34f, TextAlignmentOptions.MidlineLeft, new Vector2(left, 0.73f), new Vector2(0.97f, 0.96f));
        name.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(name, 18f);
        if (!known) name.color = UIStyle.Dim;

        string rarity = "<color=#" + ColorUtility.ToHtmlStringRGB(Color.Lerp(rarityColor, UIStyle.Bone, known ? 0.15f : 0.4f)) + ">" + entry.rarity + "</color>";
        string count = !known ? string.Empty
            : !entry.catchable ? "    can't be trapped"
            : "    caught " + caught + (mutants > 0 ? "    <color=#C99BFF>" + mutants + (mutants == 1 ? " mutant" : " mutants") + "</color>" : string.Empty);
        TMP_Text stats = UIKit.Text(card, template, rarity + count, 23f, TextAlignmentOptions.MidlineLeft, new Vector2(left, 0.56f), new Vector2(0.97f, 0.73f));
        stats.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(stats, 14f);

        TMP_Text description = UIKit.Text(card, template, known ? entry.description : "Not met yet.", 23f, TextAlignmentOptions.TopLeft, new Vector2(left, 0.06f), new Vector2(0.97f, 0.53f));
        description.color = UIStyle.Dim;
        UIKit.AutoSize(description, 14f);
    }

    // rendered from the 3D models in the editor (Tools > Outbreak > Render Dex Portraits)
    static Sprite Portrait(ZombieType type, bool mutant)
    {
        Sprite sprite = mutant ? Resources.Load<Sprite>("DexPortraits/" + type + "_Mutant") : null;
        return sprite != null ? sprite : Resources.Load<Sprite>("DexPortraits/" + type);
    }

    void Close()
    {
        GameAudio.Play(GameAudio.DryFire, 0.6f, 1.2f);
        Action closed = onClosed;
        Destroy(gameObject);
        closed?.Invoke();
    }
}

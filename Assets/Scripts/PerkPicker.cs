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
        GameObject panel = new GameObject("PerkPicker", typeof(RectTransform));
        RectTransform root = panel.GetComponent<RectTransform>();
        root.SetParent(canvas.transform, false);
        Stretch(root, Vector2.zero, Vector2.one);
        root.SetAsLastSibling();

        Image dim = panel.AddComponent<Image>();
        dim.sprite = GameFX.WhiteSprite;
        dim.color = new Color(0.02f, 0.02f, 0.02f, 1f);

        PerkPicker picker = panel.AddComponent<PerkPicker>();
        picker.onPicked = onPicked;
        picker.acceptAt = Time.unscaledTime + TapDelay;
        open = picker;

        NewText(template, root, "CHOOSE AN UPGRADE", 40f, UIStyle.Gold, new Vector2(0.05f, 0.82f), new Vector2(0.95f, 0.93f));
        NewText(template, root, "It lasts until this run ends", 22f, new Color(1f, 1f, 1f, 0.65f), new Vector2(0.05f, 0.75f), new Vector2(0.95f, 0.81f));

        for (int i = 0; i < offer.Count; i++)
        {
            PerkId id = offer[i];
            PerkDefinition perk = RunPerks.Get(id);
            Button card = UIStyle.NewButton(root, template, string.Empty, id == PerkId.PatchUp ? UIStyle.Toxic : UIStyle.XP, 28f, () => picker.Pick(id));
            RectTransform rect = (RectTransform)card.transform;
            // side by side, in the middle however many there are
            float left = 0.5f + (i - offer.Count * 0.5f) * 0.3f;
            Stretch(rect, new Vector2(left + 0.01f, 0.2f), new Vector2(left + 0.29f, 0.68f));

            NewText(template, rect, perk.name.ToUpper(), 32f, Color.white, new Vector2(0.06f, 0.6f), new Vector2(0.94f, 0.88f));
            NewText(template, rect, RunPerks.NextDescription(id), 24f, new Color(1f, 1f, 1f, 0.85f), new Vector2(0.06f, 0.27f), new Vector2(0.94f, 0.58f));
            if (id != PerkId.PatchUp)
            {
                int level = RunPerks.Level(id);
                NewText(template, rect, level == 0 ? "NEW" : "LEVEL " + level + " > " + (level + 1), 18f, UIStyle.Gold, new Vector2(0.06f, 0.09f), new Vector2(0.94f, 0.22f));
            }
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

    static TMP_Text NewText(TMP_Text template, RectTransform parent, string value, float size, Color color, Vector2 min, Vector2 max)
    {
        TMP_Text text = Instantiate(template, parent, false);
        text.name = "Label";
        foreach (Transform child in text.transform) Destroy(child.gameObject);
        Stretch(text.rectTransform, min, max);
        text.text = value;
        text.enableAutoSizing = true;
        text.fontSizeMin = 14f;
        text.fontSizeMax = size;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        return text;
    }

    static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}

using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// The pieces every menu is built from: a screen with a header, text, progress bars, pips and icons.
// Colours, fonts and shapes come from UIStyle; menus only decide what goes where.
public static class UIKit
{
    // the strip across the top with BACK and the title
    public const float HeaderHeight = 112f;
    const float BottomMargin = 30f;

    // ---------- Screens ----------

    // a full-screen menu over the burning street, on top of everything; it swallows taps meant for what's under it
    public static RectTransform Screen(Canvas canvas, string name, float brightness = 0.2f)
    {
        RectTransform root = Rect(canvas.transform, name, Vector2.zero, Vector2.one);
        root.SetAsLastSibling();
        Fill(root.gameObject, UIStyle.Ink);
        UIStyle.AddBackdrop(root, brightness);
        return root;
    }

    // BACK in the top-left corner on every menu, the title beside it and, on the right, a line the menu can
    // change (points, counts). Returns the area under it for the menu's own contents.
    public static RectTransform Header(RectTransform root, TMP_Text template, string title, Action onBack, out TMP_Text status)
    {
        // everything but the background, so it can move in as the screen opens
        RectTransform page = Rect(root, "Page", Vector2.zero, Vector2.one);

        RectTransform bar = Rect(page, "Header", new Vector2(0f, 1f), Vector2.one);
        bar.offsetMin = new Vector2(ScreenLayout.SideMargin, -HeaderHeight);
        bar.offsetMax = new Vector2(-ScreenLayout.SideMargin, 0f);

        Button back = UIStyle.NewButton(bar, template, string.Empty, UIStyle.Steel, 24f, onBack);
        back.gameObject.name = "Back";
        RectTransform backRect = (RectTransform)back.transform;
        backRect.anchorMin = backRect.anchorMax = backRect.pivot = new Vector2(0f, 0.5f);
        backRect.sizeDelta = new Vector2(92f, 76f);
        UIStyle.AddIcon(back, "Back");

        TMP_Text heading = Heading(bar, template, title, 50f, TextAlignmentOptions.MidlineLeft, Vector2.zero, new Vector2(0.62f, 1f));
        heading.rectTransform.offsetMin = new Vector2(118f, 0f);
        AutoSize(heading, 30f);
        heading.textWrappingMode = TextWrappingModes.NoWrap;

        status = Text(bar, template, string.Empty, 28f, TextAlignmentOptions.MidlineRight, new Vector2(0.45f, 0f), Vector2.one);
        status.color = UIStyle.Gold;

        RectTransform line = Rect(bar, "Line", Vector2.zero, new Vector2(1f, 0f));
        line.offsetMax = new Vector2(0f, 2f);
        Fill(line.gameObject, UIStyle.Line);
        RectTransform mark = Rect(bar, "Mark", Vector2.zero, Vector2.zero);
        mark.offsetMax = new Vector2(92f, 5f);
        Fill(mark.gameObject, UIStyle.Gold);

        RectTransform body = Rect(page, "Body", Vector2.zero, Vector2.one);
        body.offsetMin = new Vector2(ScreenLayout.SideMargin, BottomMargin);
        body.offsetMax = new Vector2(-ScreenLayout.SideMargin, -HeaderHeight - 20f);
        UIEnter.Play(root.gameObject, page);
        return body;
    }

    // ---------- Text ----------

    public static TMP_Text Text(RectTransform parent, TMP_Text template, string value, float size, TextAlignmentOptions alignment, Vector2 min, Vector2 max)
    {
        TMP_Text text = UnityEngine.Object.Instantiate(template, parent, false);
        text.name = "Label";
        text.gameObject.SetActive(true);
        // the scene text that's copied can have an icon under it
        foreach (Transform child in text.transform) UnityEngine.Object.Destroy(child.gameObject);
        text.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        text.rectTransform.localScale = Vector3.one;
        Stretch(text.rectTransform, min, max);
        text.text = value;
        text.fontSize = size;
        text.enableAutoSizing = false;
        text.fontStyle = FontStyles.Normal;
        text.characterSpacing = 0f;
        text.lineSpacing = 0f;
        text.margin = Vector4.zero;
        text.alignment = alignment;
        text.color = UIStyle.Bone;
        text.richText = true;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        return text;
    }

    // titles, names and numbers, in the display font
    public static TMP_Text Heading(RectTransform parent, TMP_Text template, string value, float size, TextAlignmentOptions alignment, Vector2 min, Vector2 max)
    {
        TMP_Text text = Text(parent, template, value, size, alignment, min, max);
        UIStyle.UseHeading(text);
        return text;
    }

    // shrinks to fit its box, from the size it has now down to the smallest given
    public static void AutoSize(TMP_Text text, float smallest)
    {
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = smallest;
        text.enableAutoSizing = true;
    }

    // ---------- Shapes ----------

    public static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Stretch(rect, min, max);
        return rect;
    }

    // a panel with the kit's cut corners and a hairline edge
    public static RectTransform Card(Transform parent, string name, Vector2 min, Vector2 max, Color fill, Color edge)
    {
        RectTransform card = Rect(parent, name, min, max);
        UIStyle.AddPanel(card.gameObject, fill).raycastTarget = false;
        UIStyle.AddRim(card, edge);
        return card;
    }

    public static Image Fill(GameObject target, Color color)
    {
        Image image = target.AddComponent<Image>();
        image.sprite = GameFX.WhiteSprite;
        image.color = color;
        return image;
    }

    public static Image Picture(Transform parent, Sprite sprite, Vector2 min, Vector2 max, Color color)
    {
        RectTransform rect = Rect(parent, "Picture", min, max);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.color = color;
        image.enabled = sprite != null;
        return image;
    }

    // a player's picture: a gun they own, or a zombie they've met. The guns are nearly black, so they get a
    // light behind them; the zombies have a wide empty border, so they're drawn larger and cropped to the frame.
    public static RectTransform Avatar(Transform parent, string path, Vector2 min, Vector2 max)
    {
        RectTransform frame = Rect(parent, "Avatar", min, max);
        bool gun = path.StartsWith("WeaponIcons/");
        Fill(frame.gameObject, UIStyle.Track).raycastTarget = false;
        frame.gameObject.AddComponent<RectMask2D>();
        Glow(frame, UIStyle.Spot, gun ? 1f : 0.45f);
        Sprite sprite = Resources.Load<Sprite>(path);
        if (sprite == null) sprite = Resources.Load<Sprite>("WeaponIcons/Pistol");
        Picture(frame, sprite, gun ? new Vector2(0.04f, 0.04f) : new Vector2(-0.45f, -0.45f), gun ? new Vector2(0.96f, 0.96f) : new Vector2(1.45f, 1.3f), Color.white);
        return frame;
    }

    // a dark box with a pool of light in it, for a picture to stand in; returns the box
    public static RectTransform Stage(Transform parent, Vector2 min, Vector2 max, Color light, float strength = 1f)
    {
        RectTransform box = Rect(parent, "Stage", min, max);
        Fill(box.gameObject, new Color(0f, 0f, 0f, 0.35f)).raycastTarget = false;
        box.gameObject.AddComponent<RectMask2D>();
        Glow(box, light, strength);
        return box;
    }

    static void Glow(RectTransform box, Color light, float strength)
    {
        Image glow = Rect(box, "Glow", new Vector2(-0.12f, -0.25f), new Vector2(1.12f, 1.25f)).gameObject.AddComponent<Image>();
        glow.sprite = UIStyle.Spotlight;
        glow.color = new Color(light.r, light.g, light.b, strength);
        glow.raycastTarget = false;
    }

    // a progress bar; set fillAmount on what it returns
    public static Image Bar(Transform parent, Vector2 min, Vector2 max, Color color)
    {
        RectTransform track = Rect(parent, "Bar", min, max);
        Fill(track.gameObject, UIStyle.Track).raycastTarget = false;
        Image fill = Fill(Rect(track, "Fill", Vector2.zero, Vector2.one).gameObject, color);
        fill.raycastTarget = false;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        return fill;
    }

    // separate blocks, some of them lit: upgrade levels, days in a row
    public static void Pips(Transform parent, int lit, int total, Color color, Vector2 min, Vector2 max)
    {
        RectTransform row = Rect(parent, "Pips", min, max);
        for (int i = 0; i < total; i++)
        {
            RectTransform pip = Rect(row, "Pip", new Vector2(i / (float)total, 0f), new Vector2((i + 1f) / total, 1f));
            pip.offsetMax = new Vector2(-6f, 0f);
            Fill(pip.gameObject, i < lit ? color : UIStyle.Track).raycastTarget = false;
        }
    }

    // cell of a grid read across, with an even gap between cells; the grid fills the parent below "top" (0 to 1)
    public static void PlaceInGrid(RectTransform cell, int index, int columns, int rows, float top = 1f, float gap = 16f)
    {
        int column = index % columns, row = index / columns;
        cell.anchorMin = new Vector2(column / (float)columns, top * (1f - (row + 1f) / rows));
        cell.anchorMax = new Vector2((column + 1f) / columns, top * (1f - row / (float)rows));
        // the outer edges stay flush with the parent; the gap is shared by neighbours
        cell.offsetMin = new Vector2(gap * column / columns, row == rows - 1 ? 0f : gap * 0.5f);
        cell.offsetMax = new Vector2(-gap * (columns - 1 - column) / columns, row == 0 && top >= 1f ? 0f : -gap * 0.5f);
    }

    public static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}

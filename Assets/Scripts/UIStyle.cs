using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using TMPro;

// Shared look for menus and buttons, built at runtime: two fonts, a small palette taken from the burning
// street behind the menus, and dark panels with two corners cut off.
// One rule keeps screens readable: a solid red button is the thing to do next, and there is only one of it.
public static class UIStyle
{
    // warm black, bone white and a hairline between them carry almost everything
    public static readonly Color Ink = new Color(0.045f, 0.038f, 0.034f, 1f);
    public static readonly Color Panel = new Color(0.06f, 0.05f, 0.045f, 0.94f);
    public static readonly Color PanelLight = new Color(0.115f, 0.1f, 0.09f, 0.94f);
    public static readonly Color Bone = new Color(0.95f, 0.92f, 0.86f, 1f);
    public static readonly Color Dim = new Color(0.95f, 0.92f, 0.86f, 0.68f);
    public static readonly Color Line = new Color(0.95f, 0.92f, 0.86f, 0.16f);
    public static readonly Color Track = new Color(0.95f, 0.92f, 0.86f, 0.13f);
    // the light behind pictures of guns, which are nearly black
    public static readonly Color Spot = new Color(0.66f, 0.57f, 0.46f, 1f);
    // red: danger and the main action. Gold: anything earned. Green: done or healthy. Blue: experience
    public static readonly Color Blood = new Color(0.8f, 0.13f, 0.09f, 1f);
    public static readonly Color Toxic = new Color(0.58f, 0.8f, 0.3f, 1f);
    public static readonly Color Gold = new Color(1f, 0.71f, 0.25f, 1f);
    public static readonly Color Steel = new Color(0.62f, 0.6f, 0.56f, 1f);
    public static readonly Color XP = new Color(0.47f, 0.76f, 0.95f, 1f);

    // ---------- Fonts ----------

    static TMP_FontAsset bodyFont, headingFont;

    // Barlow Condensed for reading and Oswald for titles (both SIL OFL, see Resources/Fonts/OFL.txt). Every label
    // in the game is a copy of this one, so giving it the font changes them all.
    public static void ApplyFont(TMP_Text template)
    {
        if (template == null) return;
        if (bodyFont == null) bodyFont = LoadFont("BarlowCondensed-Medium", 64, template.font);
        if (headingFont == null) headingFont = LoadFont("Oswald-SemiBold", 80, template.font);
        template.font = bodyFont;
    }

    public static bool IsGameFont(TMP_FontAsset font) => font != null && (font == bodyFont || font == headingFont);

    public static void UseHeading(TMP_Text text)
    {
        if (headingFont != null) text.font = headingFont;
        // the font is already heavy; TMP's own bold would smear it
        text.fontStyle = FontStyles.Normal;
    }

    // glyphs are drawn into the font's texture as they're first used; the old font covers any it doesn't have,
    // and stands in for the whole font if it can't be made
    static TMP_FontAsset LoadFont(string name, int pointSize, TMP_FontAsset fallback)
    {
        Font source = Resources.Load<Font>("Fonts/" + name);
        if (source == null) return fallback;
        try
        {
            TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(source, pointSize, pointSize / 10, GlyphRenderMode.SDFAA,
                1024, 1024, AtlasPopulationMode.Dynamic, true);
            if (font == null) return fallback;
            font.name = name;
            if (fallback != null) font.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };
            return font;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Font " + name + " could not be made: " + exception.Message);
            return fallback;
        }
    }

    // ---------- Panels and buttons ----------

    // twice the size it's drawn at, so edges stay sharp on dense screens
    const int TextureSize = 128;
    const float TexturePixelsPerUnit = 200f;
    // the slanted cut across the top-left and bottom-right corners, in canvas units
    const float Cut = 16f;
    const float Border = 24f;

    static Sprite rounded, roundedOutline, raised, solid, circle, circleOutline, spotlight, sheen, star;

    // 9-sliced panel with two cut corners; stretch it to any size
    public static Sprite Rounded => rounded != null ? rounded : rounded = BuildSprite(false);

    // just its edge, for a hairline or an accent border
    public static Sprite RoundedOutline => roundedOutline != null ? roundedOutline : roundedOutline = BuildSprite(true);

    // a button face: the panel, a touch lighter towards the top
    public static Sprite Raised => raised != null ? raised : raised = BuildSprite(false, true);

    // the main action's face: lit from above, with a darker lip along the bottom like a key you can press
    public static Sprite Solid => solid != null ? solid : solid = BuildSprite(false, true, true);

    // a soft pool of light, for behind a picture
    public static Sprite Spotlight => spotlight != null ? spotlight : spotlight = BuildGlow();
    // a slanted streak of light, faint at both sides
    public static Sprite Sheen => sheen != null ? sheen : sheen = BuildSheen();

    public static Sprite Star => star != null ? star : star = BuildStar();

    // for the round buttons and the mini-map of a fight
    public static Sprite Circle => circle != null ? circle : circle = BuildCircle(false);
    public static Sprite CircleOutline => circleOutline != null ? circleOutline : circleOutline = BuildCircle(true);

    public static Image AddPanel(GameObject target, Color color)
    {
        Image image = target.GetComponent<Image>();
        if (image == null) image = target.AddComponent<Image>();
        image.sprite = Rounded;
        image.type = Image.Type.Sliced;
        image.color = color;
        return image;
    }

    // the hairline or accent edge around a panel; restyles the one already there
    public static Image AddRim(Transform target, Color color)
    {
        Transform existing = target.Find("Rim");
        Image rim = existing != null ? existing.GetComponent<Image>() : null;
        if (rim == null)
        {
            GameObject rimObject = new GameObject("Rim", typeof(RectTransform));
            RectTransform rect = rimObject.GetComponent<RectTransform>();
            rect.SetParent(target, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rim = rimObject.AddComponent<Image>();
            rim.raycastTarget = false;
        }
        rim.sprite = RoundedOutline;
        rim.type = Image.Type.Sliced;
        rim.color = color;
        return rim;
    }

    // the one thing to do next on a screen: a solid face instead of a dark one
    public static Button Primary(Button button, Color accent)
    {
        StyleButton(button, accent);
        Image background = button.targetGraphic as Image;
        if (background != null)
        {
            background.sprite = Solid;
            background.color = accent;
        }
        AddRim(button.transform, new Color(1f, 1f, 1f, 0.45f));
        // light faces need dark lettering
        bool light = accent.r * 0.3f + accent.g * 0.59f + accent.b * 0.11f > 0.5f;
        Color lettering = light ? Ink : Color.white;
        foreach (TMP_Text text in button.GetComponentsInChildren<TMP_Text>(true)) text.color = lettering;
        Transform icon = button.transform.Find("Icon");
        if (icon != null) icon.GetComponent<Image>().color = lettering;
        return button;
    }

    // a short bright bar on a card's top edge: this one is chosen, owned or worth a look
    public static void AddTick(Transform card, Color color)
    {
        GameObject go = new GameObject("Tick", typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(card, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(Cut + 8f, 0f);
        rect.sizeDelta = new Vector2(72f, 5f);
        Image image = go.AddComponent<Image>();
        image.sprite = GameFX.WhiteSprite;
        image.color = color;
        image.raycastTarget = false;
    }

    // light that crosses a button every few seconds; for one button on a screen, not for all of them
    public static void AddSheen(Button button)
    {
        GameObject window = new GameObject("Sheen", typeof(RectTransform));
        RectTransform rect = window.GetComponent<RectTransform>();
        rect.SetParent(button.transform, false);
        rect.SetSiblingIndex(1);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        // inside the cut corners
        rect.offsetMin = new Vector2(Cut, 3f);
        rect.offsetMax = new Vector2(-Cut, -3f);
        window.AddComponent<RectMask2D>();
        GameObject streak = new GameObject("Streak", typeof(RectTransform));
        streak.transform.SetParent(rect, false);
        Image image = streak.AddComponent<Image>();
        image.sprite = Sheen;
        image.color = new Color(1f, 1f, 1f, 0.2f);
        image.raycastTarget = false;
        window.AddComponent<UISheen>().streak = image.rectTransform;
    }

    // restyle any existing uGUI button (including the scene's template buttons): a dark face whose edge and
    // icon carry the accent
    public static void StyleButton(Button button, Color accent, string label = null, float fontSize = 0f)
    {
        if (button == null) return;
        Unstretch((RectTransform)button.transform);
        Image background = button.targetGraphic as Image;
        if (background == null) background = button.GetComponent<Image>();
        if (background != null)
        {
            background.sprite = Raised;
            background.type = Image.Type.Sliced;
            background.color = new Color(0.115f + accent.r * 0.1f, 0.1f + accent.g * 0.1f, 0.09f + accent.b * 0.1f, 0.95f);
            background.raycastTarget = true;
        }
        Image rim = AddRim(button.transform, new Color(accent.r, accent.g, accent.b, 0.62f));

        // on a short button the cut corners would meet; shrink them to fit
        float height = ((RectTransform)button.transform).rect.height;
        float cornerScale = height > 1f ? Mathf.Max(1f, Border / (0.45f * height)) : 1f;
        rim.pixelsPerUnitMultiplier = cornerScale;
        if (background != null) background.pixelsPerUnitMultiplier = cornerScale;

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.7f);
        button.colors = colors;
        if (button.GetComponent<UIPress>() == null) button.gameObject.AddComponent<UIPress>();

        foreach (TMP_Text text in button.GetComponentsInChildren<TMP_Text>(true))
        {
            if (label != null) text.text = label;
            if (fontSize > 0f) text.fontSize = fontSize;
            text.color = Bone;
            UseHeading(text);
            text.characterSpacing = 2f;
        }
        foreach (Text text in button.GetComponentsInChildren<Text>(true))
        {
            if (label != null) text.text = label;
            text.color = Bone;
            text.fontStyle = FontStyle.Bold;
        }
    }

    // a round, see-through fight button: a big icon with a small name under it
    public static void StyleRound(Button button, Color accent, string iconName, string label)
    {
        if (button == null) return;
        Unstretch((RectTransform)button.transform);
        Image background = button.targetGraphic as Image;
        if (background == null) background = button.GetComponent<Image>();
        if (background != null)
        {
            background.sprite = Circle;
            background.type = Image.Type.Simple;
            // FIRE is the only solid one, so the thumb finds it without looking
            bool solid = accent == Blood;
            background.color = solid ? new Color(accent.r * 1.1f, accent.g * 1.1f, accent.b * 1.1f, 0.88f) : new Color(0.12f, 0.105f, 0.095f, 0.72f);
            // the scene's button leaves presses to its label, which is only a strip here
            background.raycastTarget = true;
            background.raycastPadding = Vector4.zero;
        }
        ColorBlock colors = button.colors;
        colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
        colors.pressedColor = new Color(0.6f, 0.6f, 0.6f, 1f);
        button.colors = colors;

        Image rim = AddRoundPart(button, "Rim", CircleOutline, Vector2.zero, Vector2.one);
        rim.color = accent == Blood ? new Color(1f, 1f, 1f, 0.7f) : new Color(accent.r, accent.g, accent.b, 0.85f);
        Image icon = AddRoundPart(button, "Icon", Icon(iconName), new Vector2(0.22f, 0.34f), new Vector2(0.78f, 0.88f));
        icon.preserveAspect = true;
        icon.color = accent == Blood ? Color.white : Color.Lerp(accent, Color.white, 0.35f);

        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text == null) return;
        RectTransform rect = text.rectTransform;
        rect.localScale = Vector3.one;
        rect.anchorMin = new Vector2(0f, 0.11f);
        rect.anchorMax = new Vector2(1f, 0.35f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.SetAsLastSibling();
        text.text = label;
        text.margin = Vector4.zero;
        text.enableAutoSizing = false;
        text.fontSize = 18f;
        UseHeading(text);
        text.characterSpacing = 0f;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
    }

    // how many are left, in a small disc on the button's shoulder
    public static TMP_Text AddCount(Button button, Color accent)
    {
        TMP_Text label = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
        if (label == null) return null;
        Image disc = AddRoundPart(button, "Count", Circle, new Vector2(0.68f, 0.68f), new Vector2(1.02f, 1.02f));
        disc.color = accent;
        TMP_Text count = UnityEngine.Object.Instantiate(label, disc.rectTransform, false);
        count.name = "Number";
        count.rectTransform.anchorMin = Vector2.zero;
        count.rectTransform.anchorMax = Vector2.one;
        count.rectTransform.offsetMin = count.rectTransform.offsetMax = Vector2.zero;
        count.fontSize = 22f;
        count.color = Ink;
        count.text = string.Empty;
        return count;
    }

    public static Image AddRoundPart(Button button, string name, Sprite sprite, Vector2 min, Vector2 max)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(button.transform, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    // template buttons are scaled unevenly (e.g. 2x wide), which turns rounded corners into ovals and
    // stretches the label; fold the scale into the rect's size instead
    static void Unstretch(RectTransform rect)
    {
        Vector3 scale = rect.localScale;
        if (Mathf.Approximately(scale.x, 1f) && Mathf.Approximately(scale.y, 1f)) return;

        // works for fixed and anchor-stretched rects alike: keep the same on-screen box, at scale 1
        Vector3 worldCenter = rect.TransformPoint(rect.rect.center);
        Vector2 size = new Vector2(rect.rect.width * scale.x, rect.rect.height * scale.y);
        Vector2 anchor = (rect.anchorMin + rect.anchorMax) * 0.5f;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.localScale = Vector3.one;
        rect.sizeDelta = size;
        rect.position = worldCenter;
    }

    // a full-width button built from scratch, with a label cloned from a scene text for its font
    public static Button NewButton(RectTransform parent, TMP_Text template, string label, Color accent, float fontSize, Action onClick)
    {
        GameObject go = new GameObject(label + " Button", typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Image image = AddPanel(go, accent);
        image.raycastTarget = true;
        Button button = go.AddComponent<Button>();
        button.targetGraphic = image;

        TMP_Text text = UnityEngine.Object.Instantiate(template, rect, false);
        text.name = "Label";
        foreach (Transform child in text.transform) UnityEngine.Object.Destroy(child.gameObject);
        RectTransform textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.pivot = new Vector2(0.5f, 0.5f);
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = false;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;

        StyleButton(button, accent, label, fontSize);
        if (onClick != null) button.onClick.AddListener(() => onClick());
        return button;
    }

    // the home screen's burning street behind a menu, filling it at its own shape (cropped, never stretched);
    // brightness below 1 darkens it so the menu reads
    public static RawImage AddBackdrop(Transform parent, float brightness)
    {
        Texture2D texture = Resources.Load<Texture2D>("Art/HomeBackdrop");
        if (texture == null) return null;
        GameObject go = new GameObject("Backdrop", typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.SetAsFirstSibling();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        RawImage image = go.AddComponent<RawImage>();
        image.texture = texture;
        image.color = new Color(brightness, brightness, brightness, 1f);
        image.raycastTarget = false;
        AspectRatioFitter fit = go.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = (float)texture.width / texture.height;
        return image;
    }

    // ---------- Icons ----------

    static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();

    // white icons from game-icons.net (CC BY 3.0) in Resources/Icons; see CREDITS.txt there
    public static Sprite Icon(string name)
    {
        if (!icons.TryGetValue(name, out Sprite sprite))
        {
            sprite = Resources.Load<Sprite>("Icons/" + name);
            icons[name] = sprite;
        }
        return sprite;
    }

    // an icon at the left of a button, with its label moved over to make room;
    // a button with no label gets the icon centred instead
    public static Image AddIcon(Button button, string iconName, Color? tint = null)
    {
        Sprite sprite = Icon(iconName);
        if (button == null || sprite == null) return null;

        Transform existing = button.transform.Find("Icon");
        if (existing != null) UnityEngine.Object.Destroy(existing.gameObject);

        GameObject go = new GameObject("Icon", typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(button.transform, false);
        Image image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.color = tint ?? Bone;

        IconPadding padding = button.GetComponent<IconPadding>();
        if (padding == null) padding = button.gameObject.AddComponent<IconPadding>();
        padding.icon = rect;
        padding.label = button.GetComponentInChildren<TMP_Text>(true);
        padding.Apply();
        return image;
    }

    static Sprite BuildCircle(bool outlineOnly)
    {
        const int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[size * size];
        float half = size / 2f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float outside = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude - (half - 1f);
                float fill = Mathf.Clamp01(0.5f - outside);
                // lit from above like the square ones: the face darkens downwards and the ring catches light at the top
                float up = (y + 0.5f) / size;
                float tone = outlineOnly ? 1f : Mathf.Lerp(0.6f, 1f, up) * (outside > -7f && outside < -4f ? 0.82f : 1f);
                pixels[y * size + x] = new Color(tone, tone, tone, outlineOnly ? fill * Mathf.Clamp01(outside + 3.6f) * Mathf.Lerp(0.4f, 1f, up) : fill);
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    static Sprite BuildGlow()
    {
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float away = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f).magnitude;
                float light = Mathf.Clamp01(1f - away);
                pixels[y * size + x] = new Color(1f, 1f, 1f, light * light * (3f - 2f * light));
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    static Sprite BuildStar()
    {
        const int size = 64, samples = 3;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int hit = 0;
                for (int i = 0; i < samples * samples; i++)
                {
                    float px = (x + (i % samples + 0.5f) / samples) / size * 2f - 1f;
                    float py = (y + (i / samples + 0.5f) / samples) / size * 2f - 0.92f;
                    // folded into one of the ten equal slices from a point to the notch beside it
                    float slice = Mathf.PI / 5f;
                    float angle = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(px, py) + slice, slice * 2f) - slice);
                    float away = Mathf.Sqrt(px * px + py * py);
                    float ax = away * Mathf.Sin(angle), ay = away * Mathf.Cos(angle);
                    // the edge runs from the point (0, 1) to the notch
                    float nx = 0.42f * Mathf.Sin(slice), ny = 0.42f * Mathf.Cos(slice);
                    if (nx * (ay - 1f) - (ny - 1f) * ax < 0f) hit++;
                }
                pixels[y * size + x] = new Color(1f, 1f, 1f, hit / (float)(samples * samples));
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    static Sprite BuildSheen()
    {
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // leans to the right
                float across = (x - y * 0.45f) / (size * 0.55f) * 2f - 1f;
                float light = Mathf.Clamp01(1f - Mathf.Abs(across));
                pixels[y * size + x] = new Color(1f, 1f, 1f, light * light);
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    static Sprite BuildSprite(bool outlineOnly, bool shaded = false, bool key = false)
    {
        Texture2D texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[TextureSize * TextureSize];
        float scale = TexturePixelsPerUnit / 100f;
        float half = TextureSize / 2f;
        float cut = Cut * scale;
        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                // distance inside the nearest edge: the four sides, then the two cuts (y runs bottom-up)
                float px = x + 0.5f, py = y + 0.5f;
                float inside = half - Mathf.Max(Mathf.Abs(px - half), Mathf.Abs(py - half));
                float topLeft = (px + (TextureSize - py) - cut) * 0.7071f;
                float bottomRight = ((TextureSize - px) + py - cut) * 0.7071f;
                inside = Mathf.Min(inside, Mathf.Min(topLeft, bottomRight));

                float alpha = Mathf.Clamp01(inside + 0.5f);
                // the edge is a canvas unit and a half wide
                // and catches the light at the top left, fading towards the bottom right
                if (outlineOnly) alpha *= Mathf.Clamp01(1.5f * scale - inside + 0.5f) * Mathf.Lerp(0.3f, 1f, (TextureSize - px + py) / (2f * TextureSize));
                float up = py / TextureSize;
                float tone = outlineOnly ? 1f : key ? Mathf.Lerp(0.7f, 1f, up) : Mathf.Lerp(shaded ? 0.7f : 0.78f, 1f, up);
                if (key && py < 6f * scale) tone *= 0.62f;
                pixels[y * TextureSize + x] = new Color(tone, tone, tone, alpha);
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        float border = Border * scale;
        return Sprite.Create(texture, new Rect(0, 0, TextureSize, TextureSize), new Vector2(0.5f, 0.5f), TexturePixelsPerUnit,
            0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
    }
}

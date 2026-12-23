using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Shared look for menus and buttons: rounded dark panels with a coloured accent, built at runtime.
public static class UIStyle
{
    public static readonly Color Panel = new Color(0.06f, 0.07f, 0.06f, 0.94f);
    public static readonly Color PanelLight = new Color(0.12f, 0.14f, 0.12f, 0.96f);
    public static readonly Color Blood = new Color(0.78f, 0.12f, 0.1f, 1f);
    public static readonly Color Toxic = new Color(0.45f, 0.85f, 0.25f, 1f);
    public static readonly Color Gold = new Color(1f, 0.75f, 0.15f, 1f);
    public static readonly Color Steel = new Color(0.32f, 0.36f, 0.38f, 1f);
    public static readonly Color XP = new Color(0.35f, 0.75f, 1f, 1f);

    const int TextureSize = 64;
    const int Radius = 22;

    static Sprite rounded, roundedOutline, raised, circle, circleOutline;

    // 9-sliced rounded rectangle; stretch it to any size
    public static Sprite Rounded => rounded != null ? rounded : rounded = BuildSprite(false);

    // just the rim of the rounded rectangle, drawn over a button for an accent border
    public static Sprite RoundedOutline => roundedOutline != null ? roundedOutline : roundedOutline = BuildSprite(true);

    // a button face with depth: lit at the top, shaded at the bottom, with a thin shine along the top edge
    public static Sprite Raised => raised != null ? raised : raised = BuildSprite(false, true);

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

    // restyle any existing uGUI button (including the scene's template buttons)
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
            background.color = new Color(accent.r * 0.55f, accent.g * 0.55f, accent.b * 0.55f, 0.95f);
            background.raycastTarget = true;
            // a soft drop shadow under the button lifts it off the screen
            Shadow shadow = background.GetComponent<Shadow>();
            if (shadow == null) shadow = background.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
            shadow.effectDistance = new Vector2(0f, -5f);
        }

        // accent rim on top of the fill
        Transform existing = button.transform.Find("Rim");
        Image rim = existing != null ? existing.GetComponent<Image>() : null;
        if (rim == null)
        {
            GameObject rimObject = new GameObject("Rim", typeof(RectTransform));
            RectTransform rect = rimObject.GetComponent<RectTransform>();
            rect.SetParent(button.transform, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rim = rimObject.AddComponent<Image>();
            rim.raycastTarget = false;
        }
        rim.sprite = RoundedOutline;
        rim.type = Image.Type.Sliced;
        rim.color = accent;

        // on a short button the corners would overlap and turn it into an oval; shrink them to fit
        float height = ((RectTransform)button.transform).rect.height;
        float cornerScale = height > 1f ? Mathf.Max(1f, (Radius + 2) / (0.45f * height)) : 1f;
        rim.pixelsPerUnitMultiplier = cornerScale;
        if (background != null) background.pixelsPerUnitMultiplier = cornerScale;

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        button.colors = colors;

        foreach (TMP_Text text in button.GetComponentsInChildren<TMP_Text>(true))
        {
            if (label != null) text.text = label;
            if (fontSize > 0f) text.fontSize = fontSize;
            text.color = Color.white;
            text.fontStyle = FontStyles.Bold;
            text.characterSpacing = 4f;
            AddTextShadow(text);
        }
        foreach (Text text in button.GetComponentsInChildren<Text>(true))
        {
            if (label != null) text.text = label;
            text.color = Color.white;
            text.fontStyle = FontStyle.Bold;
        }
    }

    // a dark underlay under button text, so it stays readable on the brighter faces
    // one shadowed copy per font material, shared by every label so they still draw together
    static readonly System.Collections.Generic.Dictionary<Material, Material> shadowed = new System.Collections.Generic.Dictionary<Material, Material>();

    static void AddTextShadow(TMP_Text text)
    {
        Material shared = text.fontSharedMaterial;
        if (shared == null || shadowed.ContainsValue(shared)) return;
        if (!shadowed.TryGetValue(shared, out Material material))
        {
            material = null;
            if (shared.HasProperty(ShaderUtilities.ID_UnderlayColor))
            {
                material = new Material(shared) { name = shared.name + " (shadow)" };
                material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                material.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.6f));
                material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.4f);
                material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.4f);
                material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.2f);
                material.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0f);
            }
            shadowed[shared] = material;
        }
        if (material != null) text.fontSharedMaterial = material;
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
            background.color = new Color(accent.r * 0.25f, accent.g * 0.25f, accent.b * 0.25f, 0.55f);
            // the scene's button leaves presses to its label, which is only a strip here
            background.raycastTarget = true;
            background.raycastPadding = Vector4.zero;
        }
        ColorBlock colors = button.colors;
        colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
        colors.pressedColor = new Color(0.6f, 0.6f, 0.6f, 1f);
        button.colors = colors;

        Image rim = AddRoundPart(button, "Rim", CircleOutline, Vector2.zero, Vector2.one);
        rim.color = new Color(accent.r, accent.g, accent.b, 0.85f);
        Image icon = AddRoundPart(button, "Icon", Icon(iconName), new Vector2(0.24f, 0.32f), new Vector2(0.76f, 0.84f));
        icon.preserveAspect = true;

        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text == null) return;
        RectTransform rect = text.rectTransform;
        rect.localScale = Vector3.one;
        rect.anchorMin = new Vector2(0f, 0.12f);
        rect.anchorMax = new Vector2(1f, 0.32f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.SetAsLastSibling();
        text.text = label;
        text.margin = Vector4.zero;
        text.enableAutoSizing = false;
        text.fontSize = 14f;
        text.fontStyle = FontStyles.Bold;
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
        disc.color = new Color(accent.r * 0.45f, accent.g * 0.45f, accent.b * 0.45f, 1f);
        TMP_Text count = UnityEngine.Object.Instantiate(label, disc.rectTransform, false);
        count.name = "Number";
        count.rectTransform.anchorMin = Vector2.zero;
        count.rectTransform.anchorMax = Vector2.one;
        count.rectTransform.offsetMin = count.rectTransform.offsetMax = Vector2.zero;
        count.fontSize = 22f;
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

    static readonly System.Collections.Generic.Dictionary<string, Sprite> icons = new System.Collections.Generic.Dictionary<string, Sprite>();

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
        image.color = tint ?? Color.white;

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
                pixels[y * size + x] = new Color(1f, 1f, 1f, outlineOnly ? fill * Mathf.Clamp01(outside + 4.5f) : fill);
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    static Sprite BuildSprite(bool outlineOnly, bool shaded = false)
    {
        Texture2D texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[TextureSize * TextureSize];
        float half = TextureSize / 2f;
        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                // signed distance to a rounded square, negative inside
                float px = Mathf.Abs(x + 0.5f - half) - (half - Radius);
                float py = Mathf.Abs(y + 0.5f - half) - (half - Radius);
                float outside = new Vector2(Mathf.Max(px, 0f), Mathf.Max(py, 0f)).magnitude + Mathf.Min(Mathf.Max(px, py), 0f) - Radius;
                float fill = Mathf.Clamp01(0.5f - outside);
                float alpha = outlineOnly ? fill * Mathf.Clamp01(outside + 3.5f) : fill;
                float tone = 1f;
                if (shaded)
                {
                    // y runs bottom-up: bright at the top, darker towards the bottom; the middle rows stretch
                    float up = (y + 0.5f) / TextureSize;
                    tone = Mathf.Lerp(0.5f, 0.82f, up);
                    // a glassy shine just inside the top edge, and a dark lip along the bottom
                    float inside = -outside;
                    if (up > 0.5f) tone += 0.35f * Mathf.Clamp01(1f - Mathf.Abs(inside - 3f) / 1.5f);
                    if (up < 0.5f) tone *= Mathf.Lerp(0.6f, 1f, Mathf.Clamp01((inside - 1f) / 3f));
                    tone = Mathf.Clamp01(tone);
                }
                pixels[y * TextureSize + x] = new Color(tone, tone, tone, alpha);
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        float border = Radius + 2;
        return Sprite.Create(texture, new Rect(0, 0, TextureSize, TextureSize), new Vector2(0.5f, 0.5f), 100f,
            0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
    }
}

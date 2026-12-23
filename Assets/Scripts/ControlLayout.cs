using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Where the fight's round buttons sit. Each has a default spot, and the player can move and resize
// any of them in the controls editor (pause > CONTROLS), like the custom layouts in PUBG or Free Fire.
public static class ControlLayout
{
    public struct Slot
    {
        // 0 = measured from the bottom-left corner, 1 = from the bottom-right
        public float side;
        public Vector2 centre;
        public float size;

        public Slot(float side, float x, float y, float size)
        {
            this.side = side;
            centre = new Vector2(x, y);
            this.size = size;
        }
    }

    public const string Fire = "Fire", LeftFire = "LeftFire", Aim = "Aim", Reload = "Reload", Grenade = "Grenade", Trap = "Trap", Gadget = "Gadget";
    public static readonly string[] Keys = { Fire, LeftFire, Aim, Reload, Grenade, Trap, Gadget };
    public const float MinSize = 80f, MaxSize = 240f;

    static readonly Dictionary<string, RectTransform> buttons = new Dictionary<string, RectTransform>();

    // The default spreads the work over both thumbs. Right thumb: FIRE at rest, AIM straight above it,
    // RELOAD and GRENADE a short slide to the left. Left thumb: a second FIRE, the TRAP above it and the GADGET
    // beside the trap.
    public static Slot Default(string key)
    {
        switch (key)
        {
            case Fire: return new Slot(1f, -200f, 220f, 190f);
            case Aim: return new Slot(1f, -215f, 440f, 120f);
            case Reload: return new Slot(1f, -420f, 150f, 115f);
            case Grenade: return new Slot(1f, -400f, 330f, 115f);
            case LeftFire: return new Slot(0f, 170f, 250f, 150f);
            case Trap: return new Slot(0f, 165f, 450f, 110f);
            case Gadget: return new Slot(0f, 330f, 390f, 105f);
            default: return new Slot(1f, -200f, 220f, 120f);
        }
    }

    static string PrefKey(string key) => "Control_" + key;

    public static Slot Get(string key)
    {
        string saved = PlayerPrefs.GetString(PrefKey(key), string.Empty);
        if (TryParse(saved, out Slot slot)) return slot;
        return Default(key);
    }

    public static bool IsCustom => Array.Exists(Keys, k => PlayerPrefs.HasKey(PrefKey(k)));

    public static void Save(string key, Slot slot)
    {
        PlayerPrefs.SetString(PrefKey(key), Format(slot));
    }

    public static void ClearAll()
    {
        foreach (string key in Keys) PlayerPrefs.DeleteKey(PrefKey(key));
    }

    public static string Format(Slot slot)
    {
        CultureInfo c = CultureInfo.InvariantCulture;
        return slot.side.ToString("0", c) + "," + slot.centre.x.ToString("0.#", c) + "," + slot.centre.y.ToString("0.#", c) + "," + slot.size.ToString("0.#", c);
    }

    public static bool TryParse(string text, out Slot slot)
    {
        slot = default;
        if (string.IsNullOrEmpty(text)) return false;
        string[] parts = text.Split(',');
        if (parts.Length != 4) return false;
        CultureInfo c = CultureInfo.InvariantCulture;
        if (!float.TryParse(parts[0], NumberStyles.Float, c, out float side)
            || !float.TryParse(parts[1], NumberStyles.Float, c, out float x)
            || !float.TryParse(parts[2], NumberStyles.Float, c, out float y)
            || !float.TryParse(parts[3], NumberStyles.Float, c, out float size)) return false;
        slot = new Slot(side >= 0.5f ? 1f : 0f, x, y, Mathf.Clamp(size, MinSize, MaxSize));
        return true;
    }

    // puts a button where its slot says and remembers it, so the editor can find it
    public static void Place(string key, RectTransform rect)
    {
        if (rect == null) return;
        buttons[key] = rect;
        Apply(rect, Get(key));
    }

    public static void Apply(RectTransform rect, Slot slot)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(slot.side, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.localScale = Vector3.one;
        rect.sizeDelta = new Vector2(slot.size, slot.size);
        rect.anchoredPosition = slot.centre;
    }

    // the buttons of the fight on screen now, by key
    public static IEnumerable<KeyValuePair<string, RectTransform>> Placed()
    {
        foreach (KeyValuePair<string, RectTransform> pair in buttons)
        {
            if (pair.Value != null) yield return pair;
        }
    }

    // reads a button's slot back from where it stands, measured from the nearer bottom corner
    public static Slot SlotOf(RectTransform rect)
    {
        RectTransform parent = (RectTransform)rect.parent;
        Vector2 parentSize = parent.rect.size;
        // centre in the parent's bottom-left space
        Vector2 fromLeft = Vector2.Scale(rect.anchorMin, parentSize) + rect.anchoredPosition;
        float side = fromLeft.x > parentSize.x / 2f ? 1f : 0f;
        Vector2 centre = new Vector2(fromLeft.x - side * parentSize.x, fromLeft.y);
        return new Slot(side, centre.x, centre.y, rect.sizeDelta.x);
    }
}

// The controls editor: the fight's buttons stay where they are, each with a ring over it. Drag a ring
// to move its button, tap one and use - and + to resize it. SAVE keeps the layout, RESET goes back to
// the default, CANCEL leaves everything as it was.
public class ControlsEditor : MonoBehaviour
{
    static readonly Color Ring = new Color(1f, 1f, 1f, 0.7f);
    static readonly Color Picked = UIStyle.Gold;

    class Handle
    {
        public string key;
        public RectTransform button;
        public RectTransform ring;
        public Image image;
        public ControlLayout.Slot before;
    }

    readonly List<Handle> handles = new List<Handle>();
    readonly Vector3[] corners = new Vector3[4];
    Handle picked;
    TMP_Text pickedLabel;
    Action onClosed;
    RectTransform root;

    public static bool IsOpen { get; private set; }
    // frame the editor closed on, so the same back press doesn't also close the pause menu
    public static int ClosedFrame { get; private set; } = -1;

    public static ControlsEditor Show(Canvas canvas, TMP_Text template, Action onClosed)
    {
        GameObject panel = new GameObject("Controls Editor", typeof(RectTransform));
        RectTransform root = (RectTransform)panel.transform;
        root.SetParent(canvas.transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        root.SetAsLastSibling();

        // almost clear, so the real buttons show, but it catches every tap meant for the fight
        Image catcher = panel.AddComponent<Image>();
        catcher.sprite = GameFX.WhiteSprite;
        catcher.color = new Color(0f, 0f, 0f, 0.25f);

        ControlsEditor editor = panel.AddComponent<ControlsEditor>();
        editor.root = root;
        editor.onClosed = onClosed;
        editor.Build(template);
        IsOpen = true;
        return editor;
    }

    void Build(TMP_Text template)
    {
        foreach (KeyValuePair<string, RectTransform> pair in ControlLayout.Placed())
        {
            GameObject ringObject = new GameObject("Move " + pair.Key, typeof(RectTransform));
            ringObject.transform.SetParent(root, false);
            Image image = ringObject.AddComponent<Image>();
            image.sprite = UIStyle.CircleOutline;
            image.color = Ring;
            Handle handle = new Handle
            {
                key = pair.Key,
                button = pair.Value,
                ring = (RectTransform)ringObject.transform,
                image = image,
                before = ControlLayout.SlotOf(pair.Value),
            };
            handle.ring.anchorMin = handle.ring.anchorMax = new Vector2(0.5f, 0.5f);
            // its name under the ring, as some buttons are hidden until they're needed
            if (template != null)
            {
                TMP_Text name = Instantiate(template, handle.ring, false);
                foreach (Transform child in name.transform) Destroy(child.gameObject);
                name.gameObject.SetActive(true);
                RectTransform rect = name.rectTransform;
                rect.anchorMin = new Vector2(-0.5f, -0.32f);
                rect.anchorMax = new Vector2(1.5f, -0.02f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                name.enableAutoSizing = false;
                name.fontSize = 17f;
                name.text = Name(pair.Key);
                name.alignment = TextAlignmentOptions.Center;
                name.color = Color.white;
                name.raycastTarget = false;
            }
            ControlDrag drag = ringObject.AddComponent<ControlDrag>();
            drag.editor = this;
            drag.handle = handles.Count;
            handles.Add(handle);
        }

        // a bar across the top with the tools
        GameObject bar = new GameObject("Tools", typeof(RectTransform));
        RectTransform barRect = (RectTransform)bar.transform;
        barRect.SetParent(root, false);
        barRect.anchorMin = new Vector2(0.2f, 1f);
        barRect.anchorMax = new Vector2(0.8f, 1f);
        barRect.pivot = new Vector2(0.5f, 1f);
        barRect.sizeDelta = new Vector2(0f, 150f);
        barRect.anchoredPosition = new Vector2(0f, -12f);
        UIStyle.AddPanel(bar, UIStyle.Panel);

        if (template != null)
        {
            pickedLabel = Instantiate(template, barRect, false);
            foreach (Transform child in pickedLabel.transform) Destroy(child.gameObject);
            pickedLabel.gameObject.SetActive(true);
            RectTransform rect = pickedLabel.rectTransform;
            rect.anchorMin = new Vector2(0f, 0.55f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            pickedLabel.enableAutoSizing = false;
            pickedLabel.fontSize = 24f;
            pickedLabel.alignment = TextAlignmentOptions.Center;
            pickedLabel.color = Color.white;
            pickedLabel.raycastTarget = false;
            pickedLabel.richText = true;
        }

        AddTool(barRect, template, "-", UIStyle.Steel, 0.02f, 0.12f, () => Resize(-10f));
        AddTool(barRect, template, "+", UIStyle.Steel, 0.14f, 0.24f, () => Resize(10f));
        AddTool(barRect, template, "RESET", UIStyle.Gold, 0.30f, 0.50f, ResetLayout);
        AddTool(barRect, template, "CANCEL", UIStyle.Blood, 0.54f, 0.75f, Cancel);
        AddTool(barRect, template, "SAVE", UIStyle.Toxic, 0.78f, 0.98f, Save);
        Pick(null);
    }

    static void AddTool(RectTransform bar, TMP_Text template, string label, Color accent, float left, float right, Action onClick)
    {
        Button button = UIStyle.NewButton(bar, template, label, accent, label.Length == 1 ? 34f : 22f, onClick);
        RectTransform rect = (RectTransform)button.transform;
        rect.anchorMin = new Vector2(left, 0.08f);
        rect.anchorMax = new Vector2(right, 0.52f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    static string Name(string key)
    {
        switch (key)
        {
            case ControlLayout.LeftFire: return "LEFT FIRE";
            default: return key.ToUpper();
        }
    }

    internal void Pick(int? index)
    {
        picked = index.HasValue ? handles[index.Value] : null;
        foreach (Handle handle in handles) handle.image.color = handle == picked ? Picked : Ring;
        if (pickedLabel == null) return;
        pickedLabel.text = picked == null ? "Drag a button to move it. Tap one, then use <b>-</b> and <b>+</b> to resize it."
            : "<color=#FFC026>" + Name(picked.key) + "</color>   size " + Mathf.RoundToInt(picked.button.sizeDelta.x);
    }

    // moves the picked button so its centre follows the finger, kept fully on screen
    internal void Drag(int index, PointerEventData data)
    {
        Handle handle = handles[index];
        RectTransform parent = (RectTransform)handle.button.parent;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, data.position, data.pressEventCamera, out Vector2 local)) return;
        Vector2 size = parent.rect.size;
        float half = handle.button.sizeDelta.x / 2f;
        Vector2 fromLeft = local - parent.rect.min;
        fromLeft.x = Mathf.Clamp(fromLeft.x, half + ScreenLayout.SideMargin * 0.5f, size.x - half - ScreenLayout.SideMargin * 0.5f);
        fromLeft.y = Mathf.Clamp(fromLeft.y, half, size.y - half);
        handle.button.anchoredPosition = fromLeft - Vector2.Scale(handle.button.anchorMin, size);
    }

    void Resize(float step)
    {
        if (picked == null) return;
        ControlLayout.Slot slot = ControlLayout.SlotOf(picked.button);
        slot.size = Mathf.Clamp(slot.size + step, ControlLayout.MinSize, ControlLayout.MaxSize);
        ControlLayout.Apply(picked.button, slot);
        Pick(handles.IndexOf(picked));
    }

    void ResetLayout()
    {
        foreach (Handle handle in handles) ControlLayout.Apply(handle.button, ControlLayout.Default(handle.key));
        Pick(null);
    }

    void Save()
    {
        foreach (Handle handle in handles)
        {
            ControlLayout.Slot slot = ControlLayout.SlotOf(handle.button);
            // anchored to the nearer corner, so it stays put on a wider or narrower screen
            ControlLayout.Apply(handle.button, slot);
            ControlLayout.Save(handle.key, slot);
        }
        PlayerPrefs.Save();
        Close();
    }

    void Cancel()
    {
        foreach (Handle handle in handles) ControlLayout.Apply(handle.button, handle.before);
        Close();
    }

    void Close()
    {
        IsOpen = false;
        ClosedFrame = Time.frameCount;
        Destroy(gameObject);
        onClosed?.Invoke();
    }

    void Update()
    {
        if (PauseMenu.BackPressed()) Cancel();
    }

    void LateUpdate()
    {
        // each ring sits over its button, a little bigger
        foreach (Handle handle in handles)
        {
            if (handle.button == null) continue;
            handle.button.GetWorldCorners(corners);
            Vector3 centre = (corners[0] + corners[2]) / 2f;
            handle.ring.position = centre;
            float width = handle.button.rect.width * handle.button.lossyScale.x / Mathf.Max(0.0001f, handle.ring.lossyScale.x);
            handle.ring.sizeDelta = Vector2.one * (width + 14f);
        }
    }

    void OnDestroy()
    {
        IsOpen = false;
    }
}

public class ControlDrag : MonoBehaviour, IPointerDownHandler, IDragHandler
{
    internal ControlsEditor editor;
    internal int handle;

    public void OnPointerDown(PointerEventData data) => editor.Pick(handle);
    public void OnDrag(PointerEventData data) => editor.Drag(handle, data);
}

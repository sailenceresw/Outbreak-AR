using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Arsenal shop: buy and equip guns, upgrade them and stock up on items, paid for with Supply Points,
// and the workbench, where salvage picked up from the dead is made into the same items.
public class ShopMenu : MonoBehaviour
{
    enum Tab { Weapons, Upgrades, Items, Workbench }

    TMP_Text template;
    RectTransform list;
    TMP_Text pointsText;
    readonly List<Button> tabButtons = new List<Button>();
    Tab tab = Tab.Weapons;
    WeaponId upgradeTarget = WeaponId.Pistol;
    Action onClosed;

    public static ShopMenu Show(Canvas canvas, TMP_Text template, Action onClosed)
    {
        GameObject panel = new GameObject("ShopMenu", typeof(RectTransform));
        RectTransform root = panel.GetComponent<RectTransform>();
        root.SetParent(canvas.transform, false);
        Stretch(root, Vector2.zero, Vector2.one);
        root.SetAsLastSibling();

        Image dim = panel.AddComponent<Image>();
        dim.sprite = GameFX.WhiteSprite;
        dim.color = new Color(0.02f, 0.02f, 0.02f, 1f);
        UIStyle.AddBackdrop(panel.transform, 0.22f);

        ShopMenu shop = panel.AddComponent<ShopMenu>();
        shop.template = template;
        shop.onClosed = onClosed;
        shop.Build(root);
        shop.Refresh();
        return shop;
    }

    void Update()
    {
        if (PauseMenu.BackPressed()) Close();
    }

    void Build(RectTransform root)
    {
        TMP_Text title = NewText(root, "ARSENAL", 40f, FontStyles.Bold, new Vector2(0.04f, 0.88f), new Vector2(0.4f, 0.98f));
        title.characterSpacing = 10f;

        pointsText = NewText(root, string.Empty, 24f, FontStyles.Bold, new Vector2(0.42f, 0.88f), new Vector2(0.96f, 0.98f));
        pointsText.color = UIStyle.Gold;

        string[] names = { "WEAPONS", "UPGRADES", "ITEMS", "WORKBENCH" };
        for (int i = 0; i < names.Length; i++)
        {
            Tab captured = (Tab)i;
            Button button = UIStyle.NewButton(root, template, names[i], UIStyle.Steel, 20f, () => SelectTab(captured));
            Stretch((RectTransform)button.transform, new Vector2(0.04f + i * 0.232f, 0.765f), new Vector2(0.262f + i * 0.232f, 0.865f));
            tabButtons.Add(button);
        }

        list = NewRect(root, "List");
        Stretch(list, new Vector2(0.04f, 0.15f), new Vector2(0.96f, 0.745f));

        Button close = UIStyle.NewButton(root, template, "CLOSE", UIStyle.Blood, 24f, Close);
        UIStyle.AddIcon(close, "Back");
        Stretch((RectTransform)close.transform, new Vector2(0.4f, 0.03f), new Vector2(0.6f, 0.125f));
    }

    void SelectTab(Tab selected)
    {
        tab = selected;
        GameAudio.Play(GameAudio.DryFire, 0.5f, 1.3f);
        Refresh();
    }

    void Refresh()
    {
        pointsText.text = PlayerProfile.SupplyPoints.ToString("N0") + " SUPPLY POINTS   <color=#5AB4FF>LV " + PlayerProfile.Level + "</color>";
        for (int i = 0; i < tabButtons.Count; i++)
        {
            UIStyle.StyleButton(tabButtons[i], i == (int)tab ? UIStyle.Gold : UIStyle.Steel);
        }

        foreach (Transform child in list) Destroy(child.gameObject);
        switch (tab)
        {
            case Tab.Weapons: BuildWeapons(); break;
            case Tab.Upgrades: BuildUpgrades(); break;
            case Tab.Items: BuildItems(); break;
            default: BuildWorkbench(); break;
        }
    }

    // ---------- Weapons ----------

    void BuildWeapons()
    {
        WeaponDefinition[] weapons = Arsenal.All;
        for (int i = 0; i < weapons.Length; i++)
        {
            WeaponDefinition weapon = weapons[i];
            bool owned = Arsenal.Owns(weapon.id);
            bool equipped = Arsenal.Equipped(weapon.slot).id == weapon.id;
            bool locked = !owned && PlayerProfile.Level < weapon.requiredLevel;

            string stats = (weapon.slot == WeaponSlot.Sidearm ? "SIDEARM" : "HEAVY") +
                "   DMG " + Mathf.RoundToInt(weapon.damage * weapon.pellets) +
                "   RPM " + Mathf.RoundToInt(60f / weapon.fireInterval) +
                (weapon.automatic ? "   AUTO" : string.Empty) +
                (weapon.pierceCount > 0 ? "   PIERCE" : string.Empty) +
                (weapon.silent ? "   SILENT" : string.Empty);

            string action;
            Color accent;
            Action onClick = null;
            if (equipped)
            {
                action = "EQUIPPED";
                accent = UIStyle.Toxic;
            }
            else if (owned)
            {
                action = "EQUIP";
                accent = UIStyle.XP;
                onClick = () => { Arsenal.Equip(weapon.id); GameAudio.Play(GameAudio.DryFire, 0.8f, 0.8f); Refresh(); };
            }
            else if (locked)
            {
                action = "LV " + weapon.requiredLevel;
                accent = UIStyle.Steel;
            }
            else
            {
                action = weapon.cost.ToString("N0") + " SP";
                accent = UIStyle.Gold;
                onClick = () => Purchase(Arsenal.Buy(weapon.id));
            }

            AddRow(i, weapons.Length, weapon.name, stats + "\n<color=#999999>" + weapon.description + "</color>", action, accent, onClick,
                1f, WeaponIcon(weapon.id), locked);
        }
    }

    // ---------- Upgrades ----------

    void BuildUpgrades()
    {
        // one row of owned guns to choose from, then the three stats for the chosen gun
        List<WeaponDefinition> owned = new List<WeaponDefinition>();
        foreach (WeaponDefinition weapon in Arsenal.All) if (Arsenal.Owns(weapon.id)) owned.Add(weapon);
        if (!Arsenal.Owns(upgradeTarget)) upgradeTarget = WeaponId.Pistol;

        int columns = Mathf.Min(8, owned.Count);
        int rows = Mathf.CeilToInt(owned.Count / (float)columns);
        float selectorHeight = 0.17f;
        for (int i = 0; i < owned.Count; i++)
        {
            WeaponDefinition weapon = owned[i];
            int row = i / columns;
            int rowStart = row * columns;
            int columnsInRow = Mathf.Min(columns, owned.Count - rowStart);
            int column = i - rowStart;
            float width = 1f / columnsInRow;
            float top = 1f - (row * selectorHeight);
            float bottom = top - selectorHeight + 0.01f;
            Button button = UIStyle.NewButton(list, template, ShortName(weapon), weapon.id == upgradeTarget ? UIStyle.Gold : UIStyle.Steel, 16f,
                () => { upgradeTarget = weapon.id; Refresh(); });
            Stretch((RectTransform)button.transform, new Vector2((column * width) + 0.005f, bottom),
                new Vector2(((column + 1) * width) - 0.005f, top));
        }

        float upgradesTop = 1f - (rows * selectorHeight) - 0.02f;
        UpgradeStat[] stats = { UpgradeStat.Damage, UpgradeStat.FireRate, UpgradeStat.Ammo };
        for (int i = 0; i < stats.Length; i++)
        {
            UpgradeStat stat = stats[i];
            int level = Arsenal.UpgradeLevel(upgradeTarget, stat);
            int cost = Arsenal.UpgradeCost(upgradeTarget, stat);
            string pips = new string('|', level) + "<color=#444444>" + new string('|', Arsenal.MaxUpgradeLevel - level) + "</color>";
            string effect = stat == UpgradeStat.Damage ? "+15% damage per level"
                : stat == UpgradeStat.FireRate ? "8% faster firing per level"
                : "+25% starting and crate ammo per level";

            AddRow(i, stats.Length, Arsenal.StatName(stat) + "  <size=120%>" + pips + "</size>",
                Arsenal.Get(upgradeTarget).name + "\n<color=#999999>" + effect + "</color>",
                cost > 0 ? cost.ToString("N0") + " SP" : "MAX", cost > 0 ? UIStyle.Gold : UIStyle.Toxic,
                cost > 0 ? () => Purchase(Arsenal.BuyUpgrade(upgradeTarget, stat)) : (Action)null,
                upgradesTop);
        }
    }

    static string ShortName(WeaponDefinition weapon)
    {
        if (weapon.id == WeaponId.DMR) return "DMR";
        if (weapon.id == WeaponId.AutoShotgun) return "AUTO";
        string[] parts = weapon.name.Split(' ');
        return parts[parts.Length - 1].ToUpper();
    }

    // ---------- Items ----------

    void BuildItems()
    {
        ShopItem[] items = Inventory.Items;
        for (int i = 0; i < items.Length; i++)
        {
            ShopItem item = items[i];
            int held = Inventory.Count(item.id);
            bool full = held >= item.maxStack;
            AddRow(i, items.Length, item.name + "  <color=#5AB4FF>x" + held + "</color>",
                "<color=#999999>" + item.description + "</color>",
                full ? "FULL" : item.cost.ToString("N0") + " SP", full ? UIStyle.Steel : UIStyle.Gold,
                full ? (Action)null : () => Purchase(Inventory.Buy(item.id)),
                1f, UIStyle.Icon(item.id.ToString()));
        }
    }

    // ---------- Workbench ----------

    void BuildWorkbench()
    {
        // what's in the bag, across the top
        const float stripHeight = 0.17f;
        SalvageType[] types = Salvage.Types;
        for (int i = 0; i < types.Length; i++)
        {
            float left = i / (float)types.Length;
            RectTransform cell = NewRect(list, "Salvage " + types[i]);
            Stretch(cell, new Vector2(left + 0.005f, 1f - stripHeight), new Vector2(left + 1f / types.Length - 0.005f, 1f));
            UIStyle.AddPanel(cell.gameObject, UIStyle.PanelLight);
            RectTransform pictureRect = NewRect(cell, "Picture");
            Stretch(pictureRect, new Vector2(0.03f, 0.06f), new Vector2(0.38f, 0.94f));
            Image image = pictureRect.gameObject.AddComponent<Image>();
            image.sprite = UIStyle.Icon(types[i].ToString());
            image.preserveAspect = true;
            image.raycastTarget = false;
            TMP_Text count = NewText(cell, Salvage.Name(types[i]).ToUpper() + "\n<size=140%><color=#FFC83C>" + Salvage.Count(types[i]) + "</color></size>",
                18f, FontStyles.Bold, new Vector2(0.4f, 0.05f), new Vector2(0.98f, 0.95f));
            count.alignment = TextAlignmentOptions.MidlineLeft;
        }

        Recipe[] recipes = Salvage.Recipes;
        for (int i = 0; i < recipes.Length; i++)
        {
            Recipe recipe = recipes[i];
            ShopItem item = Inventory.Get(recipe.result);
            int held = Inventory.Count(item.id);
            bool full = held >= item.maxStack;
            bool affordable = Salvage.CanAfford(recipe);
            AddRow(i, recipes.Length, item.name + "  <color=#5AB4FF>x" + held + "</color>",
                Salvage.Describe(recipe) + "\n<color=#999999>" + item.description + "</color>",
                full ? "FULL" : affordable ? "CRAFT" : "NEED MORE", full || !affordable ? UIStyle.Steel : UIStyle.Toxic,
                full || !affordable ? (Action)null : () => Craft(recipe),
                1f - stripHeight - 0.02f, UIStyle.Icon(item.id.ToString()));
        }
    }

    void Craft(Recipe recipe)
    {
        ShopItem item = Inventory.Get(recipe.result);
        bool made = Inventory.Count(item.id) < item.maxStack && Salvage.Spend(recipe);
        if (made) Inventory.Add(item.id, 1);
        GameAudio.Play(made ? GameAudio.Pickup : GameAudio.DryFire, 0.8f, made ? 1.1f : 0.7f);
        Refresh();
    }

    // ---------- Shared ----------

    void Purchase(bool success)
    {
        GameAudio.Play(success ? GameAudio.Pickup : GameAudio.DryFire, 0.8f, success ? 1f : 0.7f);
        if (!success) pointsText.text = "<color=#FF5040>NOT ENOUGH SUPPLY POINTS</color>";
        else Refresh();
    }

    // the gun's picture, rendered from its model in the editor (Tools > Outbreak > Render Weapon Icons)
    static Sprite WeaponIcon(WeaponId id)
    {
        Sprite icon = Resources.Load<Sprite>("WeaponIcons/" + id);
        if (icon != null) return icon;
        if (id == WeaponId.DMR) return Resources.Load<Sprite>("WeaponIcons/" + WeaponId.Rifle);
        if (id == WeaponId.AutoShotgun) return Resources.Load<Sprite>("WeaponIcons/" + WeaponId.Shotgun);
        return null;
    }

    void AddRow(int index, int count, string title, string body, string action, Color accent, Action onClick,
        float top = 1f, Sprite picture = null, bool dimPicture = false)
    {
        // a long list goes in two columns, read across
        int columns = count > 3 ? 2 : 1;
        float height = top / Mathf.Max(Mathf.CeilToInt(count / (float)columns), 3);
        float rowTop = top - index / columns * height;
        float left = index % columns * 0.505f, right = columns == 1 ? 1f : left + 0.495f;
        RectTransform card = NewRect(list, "Row " + index);
        Stretch(card, new Vector2(left, rowTop - height + 0.012f), new Vector2(right, rowTop - 0.012f));
        UIStyle.AddPanel(card.gameObject, UIStyle.PanelLight);

        // with a picture, the text moves right to make room for it
        float textLeft = 0.04f;
        if (picture != null)
        {
            RectTransform pictureRect = NewRect(card, "Picture");
            Stretch(pictureRect, new Vector2(0.02f, 0.08f), new Vector2(0.3f, 0.92f));
            Image image = pictureRect.gameObject.AddComponent<Image>();
            image.sprite = picture;
            image.preserveAspect = true;
            image.raycastTarget = false;
            // guns not yet unlocked show as a dark silhouette
            image.color = dimPicture ? new Color(0.1f, 0.1f, 0.1f, 0.9f) : Color.white;
            textLeft = 0.32f;
        }

        TMP_Text titleText = NewText(card, title, 28f, FontStyles.Bold, new Vector2(textLeft, 0.55f), new Vector2(0.7f, 0.95f));
        titleText.alignment = TextAlignmentOptions.MidlineLeft;
        titleText.enableAutoSizing = true;
        titleText.fontSizeMin = 18f;
        titleText.fontSizeMax = 28f;
        TMP_Text bodyText = NewText(card, body, 20f, FontStyles.Normal, new Vector2(textLeft, 0.05f), new Vector2(0.7f, 0.58f));
        bodyText.alignment = TextAlignmentOptions.TopLeft;
        bodyText.enableAutoSizing = true;
        bodyText.fontSizeMin = 13f;
        bodyText.fontSizeMax = 20f;

        Button button = UIStyle.NewButton(card, template, action, accent, 22f, onClick);
        Stretch((RectTransform)button.transform, new Vector2(0.71f, 0.2f), new Vector2(0.97f, 0.8f));
        button.interactable = onClick != null;
    }

    void Close()
    {
        GameAudio.Play(GameAudio.DryFire, 0.6f, 1.2f);
        Action closed = onClosed;
        Destroy(gameObject);
        closed?.Invoke();
    }

    TMP_Text NewText(RectTransform parent, string value, float size, FontStyles style, Vector2 min, Vector2 max)
    {
        TMP_Text text = Instantiate(template, parent, false);
        text.name = "Label";
        foreach (Transform child in text.transform) Destroy(child.gameObject);
        Stretch(text.rectTransform, min, max);
        text.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        text.text = value;
        text.fontSize = size;
        text.enableAutoSizing = false;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.richText = true;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        return text;
    }

    static RectTransform NewRect(RectTransform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}

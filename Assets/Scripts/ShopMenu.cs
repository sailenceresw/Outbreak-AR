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
        RectTransform root = UIKit.Screen(canvas, "ShopMenu");
        ShopMenu shop = root.gameObject.AddComponent<ShopMenu>();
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
        RectTransform body = UIKit.Header(root, template, "SHOP", Close, out pointsText);

        string[] names = { "WEAPONS", "UPGRADES", "ITEMS", "WORKBENCH" };
        RectTransform tabs = UIKit.Rect(body, "Tabs", new Vector2(0f, 1f), Vector2.one);
        tabs.offsetMin = new Vector2(0f, -TabHeight);
        for (int i = 0; i < names.Length; i++)
        {
            Tab captured = (Tab)i;
            Button button = UIStyle.NewButton(tabs, template, names[i], UIStyle.Steel, 26f, () => SelectTab(captured));
            UIKit.PlaceInGrid((RectTransform)button.transform, i, names.Length, 1);
            UIKit.AutoSize(button.GetComponentInChildren<TMP_Text>(), 16f);
            tabButtons.Add(button);
        }

        list = UIKit.Rect(body, "List", Vector2.zero, Vector2.one);
        list.offsetMax = new Vector2(0f, -TabHeight - 18f);
    }

    const float TabHeight = 68f;

    // cards to a row
    const int Columns = 3;

    void SelectTab(Tab selected)
    {
        tab = selected;
        GameAudio.Play(GameAudio.DryFire, 0.5f, 1.3f);
        Refresh();
    }

    void Refresh()
    {
        pointsText.text = "<size=130%>" + PlayerProfile.SupplyPoints.ToString("N0") + "</size> supply points";
        for (int i = 0; i < tabButtons.Count; i++)
        {
            // the open tab is lit; it isn't an action, so it isn't red
            if (i == (int)tab) UIStyle.Primary(tabButtons[i], UIStyle.Bone);
            else UIStyle.StyleButton(tabButtons[i], UIStyle.Steel);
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

            string stats = (weapon.slot == WeaponSlot.Sidearm ? "Sidearm" : "Heavy") +
                (weapon.automatic ? ", automatic" : string.Empty) +
                (weapon.pierceCount > 0 ? ", piercing" : string.Empty) +
                (weapon.silent ? ", silent" : string.Empty);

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
                accent = UIStyle.Bone;
                onClick = () => { Arsenal.Equip(weapon.id); GameAudio.Play(GameAudio.DryFire, 0.8f, 0.8f); Refresh(); };
            }
            else if (locked)
            {
                action = "LEVEL " + weapon.requiredLevel;
                accent = UIStyle.Steel;
            }
            else
            {
                action = weapon.cost.ToString("N0") + " SP";
                accent = UIStyle.Gold;
                onClick = () => Purchase(Arsenal.Buy(weapon.id));
            }

            RectTransform card = AddCard(i, weapons.Length, weapon.name, stats, action, accent, onClick, WeaponIcon(weapon.id),
                !owned && PlayerProfile.SupplyPoints >= weapon.cost, locked);
            // the guns are nearly black, so they lie on something lighter
            RectTransform plate = UIKit.Rect(card, "Plate", new Vector2(0f, 0.5f), new Vector2(0.4f, 1f));
            plate.offsetMin = new Vector2(18f, 0f);
            plate.offsetMax = new Vector2(0f, -10f);
            UIStyle.AddPanel(plate.gameObject, UIStyle.Plate).raycastTarget = false;
            plate.SetSiblingIndex(1);
            AddStat(card, "Damage", weapon.damage * weapon.pellets / MostDamage, 0.37f);
            AddStat(card, "Fire rate", 60f / weapon.fireInterval / FastestFire, 0.22f);
        }
    }

    // the ends of the bars; the sniper's damage and the SMG's fire rate go past them and just fill the bar
    const float MostDamage = 180f, FastestFire = 620f;

    void AddStat(RectTransform card, string label, float amount, float bottom)
    {
        TMP_Text text = UIKit.Text(card, template, label, 21f, TextAlignmentOptions.MidlineLeft, new Vector2(TextLeft, bottom), new Vector2(0.62f, bottom + 0.15f));
        text.color = UIStyle.Dim;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(text, 14f);
        UIKit.Bar(card, new Vector2(0.62f, bottom + 0.055f), new Vector2(0.95f, bottom + 0.1f), UIStyle.Bone).fillAmount = Mathf.Clamp(amount, 0.06f, 1f);
    }

    // ---------- Upgrades ----------

    void BuildUpgrades()
    {
        // one row of owned guns to choose from, then the three stats for the chosen gun
        List<WeaponDefinition> owned = new List<WeaponDefinition>();
        foreach (WeaponDefinition weapon in Arsenal.All) if (Arsenal.Owns(weapon.id)) owned.Add(weapon);
        if (!Arsenal.Owns(upgradeTarget)) upgradeTarget = WeaponId.Pistol;

        // the guns down the left, the chosen one's upgrades on the right
        const float split = 0.28f;
        RectTransform guns = UIKit.Rect(list, "Guns", Vector2.zero, new Vector2(split, 1f));
        int columns = owned.Count > 5 ? 2 : 1;
        int rows = Mathf.Max(5, Mathf.CeilToInt(owned.Count / (float)columns));
        for (int i = 0; i < owned.Count; i++)
        {
            WeaponDefinition weapon = owned[i];
            Button button = UIStyle.NewButton(guns, template, ShortName(weapon), UIStyle.Steel, 26f, () => { upgradeTarget = weapon.id; Refresh(); });
            if (weapon.id == upgradeTarget) UIStyle.Primary(button, UIStyle.Bone);
            UIKit.PlaceInGrid((RectTransform)button.transform, i, columns, rows, 1f, 14f);
            UIKit.AutoSize(button.GetComponentInChildren<TMP_Text>(), 16f);
        }

        RectTransform panel = UIKit.Rect(list, "Upgrades", new Vector2(split, 0f), Vector2.one);
        panel.offsetMin = new Vector2(24f, 0f);
        const float pictureHeight = 0.3f;
        RectTransform plate = UIKit.Rect(panel, "Plate", new Vector2(0f, 1f - pictureHeight), new Vector2(0.4f, 1f));
        plate.offsetMin = new Vector2(0f, 10f);
        UIStyle.AddPanel(plate.gameObject, UIStyle.Plate).raycastTarget = false;
        UIKit.Picture(plate, WeaponIcon(upgradeTarget), new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), Color.white);
        TMP_Text name = UIKit.Heading(panel, template, Arsenal.Get(upgradeTarget).name.ToUpper(), 46f, TextAlignmentOptions.MidlineLeft,
            new Vector2(0.42f, 1f - pictureHeight), Vector2.one);
        UIKit.AutoSize(name, 24f);

        RectTransform cards = UIKit.Rect(panel, "Stats", Vector2.zero, new Vector2(1f, 1f - pictureHeight));
        UpgradeStat[] stats = { UpgradeStat.Damage, UpgradeStat.FireRate, UpgradeStat.Ammo };
        for (int i = 0; i < stats.Length; i++)
        {
            UpgradeStat stat = stats[i];
            int level = Arsenal.UpgradeLevel(upgradeTarget, stat);
            int cost = Arsenal.UpgradeCost(upgradeTarget, stat);
            string effect = stat == UpgradeStat.Damage ? "+15% damage each level"
                : stat == UpgradeStat.FireRate ? "Fires 8% faster each level"
                : "+25% starting and crate ammo each level";

            RectTransform card = UIKit.Card(cards, Arsenal.StatName(stat), Vector2.zero, Vector2.one, UIStyle.PanelLight, UIStyle.Line);
            UIKit.PlaceInGrid(card, i, 1, stats.Length, 1f, 14f);
            TMP_Text title = UIKit.Text(card, template, Arsenal.StatName(stat), 32f, TextAlignmentOptions.MidlineLeft, new Vector2(0.03f, 0.5f), new Vector2(0.4f, 0.92f));
            UIKit.AutoSize(title, 18f);
            TMP_Text detail = UIKit.Text(card, template, effect, 23f, TextAlignmentOptions.MidlineLeft, new Vector2(0.03f, 0.1f), new Vector2(0.44f, 0.5f));
            detail.color = UIStyle.Dim;
            UIKit.AutoSize(detail, 15f);
            UIKit.Pips(card, level, Arsenal.MaxUpgradeLevel, UIStyle.Gold, new Vector2(0.47f, 0.42f), new Vector2(0.72f, 0.58f));
            Button buy = AddAction(card, cost > 0 ? cost.ToString("N0") + " SP" : "MAX", UIStyle.Gold,
                cost > 0 ? () => Purchase(Arsenal.BuyUpgrade(upgradeTarget, stat)) : (Action)null, cost > 0 && PlayerProfile.SupplyPoints >= cost);
            UIKit.Stretch((RectTransform)buy.transform, new Vector2(0.75f, 0.16f), new Vector2(0.98f, 0.84f));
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
            RectTransform card = AddCard(i, items.Length, item.name, Holding(item, held),
                full ? "FULL" : item.cost.ToString("N0") + " SP", full ? UIStyle.Steel : UIStyle.Gold,
                full ? (Action)null : () => Purchase(Inventory.Buy(item.id)), UIStyle.Icon(item.id.ToString()),
                PlayerProfile.SupplyPoints >= item.cost);
            AddDescription(card, item.description);
        }
    }

    // ---------- Workbench ----------

    void BuildWorkbench()
    {
        // what's in the bag, across the top
        SalvageType[] types = Salvage.Types;
        RectTransform bag = UIKit.Card(list, "Bag", new Vector2(0f, 1f - BagHeight), Vector2.one, UIStyle.Panel, UIStyle.Line);
        for (int i = 0; i < types.Length; i++)
        {
            RectTransform cell = UIKit.Rect(bag, "Salvage " + types[i], new Vector2(i / (float)types.Length, 0f), new Vector2((i + 1f) / types.Length, 1f));
            UIKit.Picture(cell, UIStyle.Icon(types[i].ToString()), new Vector2(0.06f, 0.12f), new Vector2(0.34f, 0.88f), Color.white);
            TMP_Text count = UIKit.Text(cell, template, "<size=130%><color=#FFB540>" + Salvage.Count(types[i]) + "</color></size>  " + Salvage.Name(types[i]),
                26f, TextAlignmentOptions.MidlineLeft, new Vector2(0.38f, 0f), Vector2.one);
            count.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.AutoSize(count, 16f);
        }

        Recipe[] recipes = Salvage.Recipes;
        for (int i = 0; i < recipes.Length; i++)
        {
            Recipe recipe = recipes[i];
            ShopItem item = Inventory.Get(recipe.result);
            int held = Inventory.Count(item.id);
            bool full = held >= item.maxStack;
            bool affordable = Salvage.CanAfford(recipe);
            RectTransform card = AddCard(i, recipes.Length, item.name, Holding(item, held),
                full ? "FULL" : affordable ? "CRAFT" : "NEED MORE", full || !affordable ? UIStyle.Steel : UIStyle.Toxic,
                full || !affordable ? (Action)null : () => Craft(recipe), UIStyle.Icon(item.id.ToString()), true, false, 1f - BagHeight);
            AddDescription(card, Salvage.Describe(recipe)).color = UIStyle.Bone;
        }
    }

    const float BagHeight = 0.16f;

    static string Holding(ShopItem item, int held) => "You have " + held + " of " + item.maxStack;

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
        if (!success) pointsText.text = "<color=#FF6A55>Not enough supply points</color>";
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

    // where a card's words begin, right of its picture
    const float TextLeft = 0.42f;

    // a picture on the left with the price or action under it, the name and what it is on the right
    RectTransform AddCard(int index, int count, string title, string note, string action, Color accent, Action onClick,
        Sprite picture, bool solid, bool locked = false, float top = 1f)
    {
        int rows = Mathf.Max(3, Mathf.CeilToInt(count / (float)Columns));
        RectTransform card = UIKit.Card(list, title, Vector2.zero, Vector2.one, UIStyle.PanelLight, UIStyle.Line);
        UIKit.PlaceInGrid(card, index, Columns, rows, top);

        // guns not yet unlocked show as a dark silhouette
        UIKit.Picture(card, picture, new Vector2(0.04f, 0.53f), new Vector2(0.38f, 0.94f), locked ? new Color(0.02f, 0.02f, 0.02f, 1f) : Color.white);
        TMP_Text name = UIKit.Text(card, template, title, 30f, TextAlignmentOptions.MidlineLeft, new Vector2(TextLeft, 0.72f), new Vector2(0.97f, 0.96f));
        name.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(name, 17f);
        TMP_Text kind = UIKit.Text(card, template, note, 21f, TextAlignmentOptions.MidlineLeft, new Vector2(TextLeft, 0.54f), new Vector2(0.97f, 0.73f));
        kind.color = UIStyle.Dim;
        kind.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(kind, 14f);
        if (locked) name.color = UIStyle.Dim;

        Button button = AddAction(card, action, accent, onClick, solid && onClick != null);
        UIKit.Stretch((RectTransform)button.transform, new Vector2(0.03f, 0.06f), new Vector2(0.39f, 0.47f));
        return card;
    }

    TMP_Text AddDescription(RectTransform card, string description)
    {
        TMP_Text text = UIKit.Text(card, template, description, 22f, TextAlignmentOptions.TopLeft, new Vector2(TextLeft, 0.08f), new Vector2(0.97f, 0.5f));
        text.color = UIStyle.Dim;
        UIKit.AutoSize(text, 14f);
        return text;
    }

    // solid when it gets the player something right now, an outline when it can't be afforded or only equips
    Button AddAction(RectTransform card, string label, Color accent, Action onClick, bool solid)
    {
        Button button = UIStyle.NewButton(card, template, label, accent, 25f, onClick);
        if (solid) UIStyle.Primary(button, accent);
        else button.GetComponentInChildren<TMP_Text>().color = accent == UIStyle.Steel ? UIStyle.Dim : accent;
        UIKit.AutoSize(button.GetComponentInChildren<TMP_Text>(), 14f);
        button.interactable = onClick != null;
        return button;
    }

    void Close()
    {
        GameAudio.Play(GameAudio.DryFire, 0.6f, 1.2f);
        Action closed = onClosed;
        Destroy(gameObject);
        closed?.Invoke();
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Arsenal shop: buy and equip guns, upgrade them and stock up on items, paid for with Supply Points,
// the workbench, where salvage picked up from the dead is made into the same items, the Night Pass and the store.
public class ShopMenu : MonoBehaviour
{
    enum Tab { Weapons, Upgrades, Items, Workbench, Pass, Store }

    TMP_Text template;
    RectTransform list;
    TMP_Text pointsText;
    readonly List<Button> tabButtons = new List<Button>();
    Tab tab = Tab.Weapons;
    WeaponId upgradeTarget = WeaponId.Pistol;
    Action onClosed;

    public static ShopMenu Show(Canvas canvas, TMP_Text template, Action onClosed, bool store = false)
    {
        RectTransform root = UIKit.Screen(canvas, "ShopMenu");
        ShopMenu shop = root.gameObject.AddComponent<ShopMenu>();
        shop.template = template;
        shop.onClosed = onClosed;
        if (store && Earning.HasAnything) shop.tab = Tab.Store;
        shop.Build(root);
        shop.Refresh();
        return shop;
    }

    void OnEnable() => Products.Changed += Refresh;
    void OnDisable() => Products.Changed -= Refresh;

    void Update()
    {
        if (PauseMenu.BackPressed()) Close();
    }

    void Build(RectTransform root)
    {
        RectTransform body = UIKit.Header(root, template, "SHOP", Close, out pointsText);

        List<string> names = new List<string> { "WEAPONS", "UPGRADES", "ITEMS", "WORKBENCH", "PASS" };
        // real money and ads only where there is a shop or an ad network behind them
        if (Earning.HasAnything) names.Add("STORE");
        RectTransform tabs = UIKit.Rect(body, "Tabs", new Vector2(0f, 1f), Vector2.one);
        tabs.offsetMin = new Vector2(0f, -TabHeight);
        for (int i = 0; i < names.Count; i++)
        {
            Tab captured = (Tab)i;
            Button button = UIStyle.NewButton(tabs, template, names[i], UIStyle.Steel, 26f, () => SelectTab(captured));
            UIKit.PlaceInGrid((RectTransform)button.transform, i, names.Count, 1);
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
        if (tab == Tab.Pass) NightPassPage.Open();
        GameAudio.Play(GameAudio.DryFire, 0.5f, 1.3f);
        Refresh();
    }

    void Refresh()
    {
        if (pointsText == null) return;
        pointsText.text = "<size=130%>" + PlayerProfile.SupplyPoints.ToString("N0") + "</size> supply points";
        for (int i = 0; i < tabButtons.Count; i++)
        {
            // the open tab is lit; it isn't an action, so it isn't red
            if (i == (int)tab) UIStyle.Primary(tabButtons[i], UIStyle.Bone);
            else UIStyle.StyleButton(tabButtons[i], i == (int)Tab.Store ? UIStyle.Gold : i == (int)Tab.Pass ? UIStyle.XP : UIStyle.Steel);
        }
        int waiting = NightPass.ReadyCount;
        tabButtons[(int)Tab.Pass].GetComponentInChildren<TMP_Text>().text = waiting > 0 ? "PASS (" + waiting + ")" : "PASS";

        // before the first Build finishes there is nothing to redraw
        if (list == null) return;
        foreach (Transform child in list) Destroy(child.gameObject);
        switch (tab)
        {
            case Tab.Weapons: BuildWeapons(); break;
            case Tab.Upgrades: BuildUpgrades(); break;
            case Tab.Items: BuildItems(); break;
            case Tab.Workbench: BuildWorkbench(); break;
            case Tab.Pass: NightPassPage.Build(list, template, Say, Refresh); break;
            default: StorePage.Build(list, template, Say, Refresh); break;
        }
    }

    void Say(string text)
    {
        if (pointsText != null) pointsText.text = text;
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
            if (equipped)
            {
                UIStyle.AddRim(card, UIStyle.Toxic);
                UIStyle.AddTick(card, UIStyle.Toxic);
            }
            AddStat(card, "Power", weapon.damage * weapon.pellets / MostDamage, TextLeft);
            AddStat(card, "Speed", 60f / weapon.fireInterval / FastestFire, 0.7f);
        }
    }

    // the ends of the bars; the sniper's damage and the SMG's fire rate go past them and just fill the bar
    const float MostDamage = 180f, FastestFire = 620f;

    // the two sit side by side in one line
    void AddStat(RectTransform card, string label, float amount, float left)
    {
        TMP_Text text = UIKit.Text(card, template, label, 22f, TextAlignmentOptions.MidlineLeft, new Vector2(left, 0.42f), new Vector2(left + 0.12f, 0.56f));
        text.color = UIStyle.Dim;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(text, 14f);
        UIKit.Bar(card, new Vector2(left + 0.13f, 0.47f), new Vector2(left + 0.26f, 0.51f), UIStyle.Bone).fillAmount = Mathf.Clamp(amount, 0.06f, 1f);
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
        // two rows of finishes need the room
        const float pictureHeight = 0.38f;
        Finish worn = GunFinish.Equipped;
        RectTransform plate = UIKit.Stage(panel, new Vector2(0f, 1f - pictureHeight), new Vector2(0.34f, 1f), worn == GunFinish.All[0] ? UIStyle.Spot : worn.swatch);
        plate.offsetMin = new Vector2(0f, 10f);
        UIKit.Picture(plate, WeaponIcon(upgradeTarget), new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), Color.white);
        TMP_Text name = UIKit.Heading(panel, template, Arsenal.Get(upgradeTarget).name.ToUpper(), 38f, TextAlignmentOptions.MidlineLeft,
            new Vector2(0.37f, 1f - pictureHeight * 0.36f), new Vector2(0.72f, 1f));
        name.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(name, 22f);
        TMP_Text finishNote = UIKit.Text(panel, template, "Finish: " + worn.name, 25f, TextAlignmentOptions.MidlineRight, new Vector2(0.72f, 1f - pictureHeight * 0.36f), Vector2.one);
        finishNote.color = UIStyle.Dim;
        finishNote.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(finishNote, 15f);
        BuildFinishes(panel, new Vector2(0.37f, 1f - pictureHeight), new Vector2(1f, 1f - pictureHeight * 0.38f));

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

    // looks for every gun: a swatch to tap, with its price until it's owned
    void BuildFinishes(RectTransform panel, Vector2 min, Vector2 max)
    {
        RectTransform row = UIKit.Rect(panel, "Finishes", min, max);
        row.offsetMin = new Vector2(0f, 10f);
        Finish worn = GunFinish.Equipped;
        // those that cost real money only show where there is a shop, and prizes once they're won
        List<Finish> shown = new List<Finish>();
        foreach (Finish finish in GunFinish.All) if (GunFinish.Owns(finish) || (!finish.prize && ((finish.product == null && !finish.pass) || Earning.HasShop))) shown.Add(finish);
        for (int i = 0; i < shown.Count; i++)
        {
            Finish finish = shown[i];
            bool owned = GunFinish.Owns(finish);
            string label = finish == worn ? "ON" : owned ? "USE" : ComesWith(finish) ?? finish.cost.ToString("N0");
            Button button = UIStyle.NewButton(row, template, label, finish.swatch, 24f, () => PickFinish(finish));
            UIKit.PlaceInGrid((RectTransform)button.transform, i, Mathf.Min(shown.Count, FinishColumns), Mathf.CeilToInt(shown.Count / (float)FinishColumns), 1f, 10f);
            Image paint = UIKit.Fill(UIKit.Rect(button.transform, "Paint", new Vector2(0.16f, 0.5f), new Vector2(0.84f, 0.84f)).gameObject, finish.swatch);
            paint.raycastTarget = false;
            TMP_Text text = button.GetComponentInChildren<TMP_Text>();
            UIKit.Stretch(text.rectTransform, new Vector2(0.03f, 0.06f), new Vector2(0.97f, 0.46f));
            text.color = finish == worn ? UIStyle.Toxic : owned ? UIStyle.Bone : UIStyle.Gold;
            UIKit.AutoSize(text, 13f);
            if (finish == worn) UIStyle.AddRim(button.transform, UIStyle.Toxic);
        }
    }

    const int FinishColumns = 6;

    // the word on a finish that supply can't buy, or null
    static string ComesWith(Finish finish)
    {
        if (finish.pass) return "PASS";
        switch (finish.product)
        {
            case null: return null;
            case Products.Pro: return "PRO";
            case Products.Starter: return "STARTER";
            default: return "PACK";
        }
    }

    void PickFinish(Finish finish)
    {
        if (!GunFinish.Owns(finish))
        {
            if (finish.pass)
            {
                SelectTab(Tab.Pass);
                return;
            }
            if (finish.product != null)
            {
                SelectTab(Tab.Store);
                return;
            }
            if (!GunFinish.Buy(finish))
            {
                Purchase(false);
                return;
            }
            GameAudio.Play(GameAudio.PowerUp, 0.7f);
        }
        GunFinish.Equip(finish);
        GameAudio.Play(GameAudio.DryFire, 0.8f, 0.8f);
        Refresh();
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
            RectTransform card = AddCard(i, items.Length, item.name, null,
                full ? "FULL" : item.cost.ToString("N0") + " SP", full ? UIStyle.Steel : UIStyle.Gold,
                full ? (Action)null : () => Purchase(Inventory.Buy(item.id)), UIStyle.Icon(item.id.ToString()),
                PlayerProfile.SupplyPoints >= item.cost);
            AddDescription(card, item.description);
            AddHolding(card, held);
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
            RectTransform card = AddCard(i, recipes.Length, item.name, null,
                full ? "FULL" : affordable ? "CRAFT" : "NEED MORE", full || !affordable ? UIStyle.Steel : UIStyle.Toxic,
                full || !affordable ? (Action)null : () => Craft(recipe), UIStyle.Icon(item.id.ToString()), true, false, 1f - BagHeight);
            AddDescription(card, Salvage.Describe(recipe)).color = UIStyle.Bone;
            AddHolding(card, held);
        }
    }

    const float BagHeight = 0.16f;

    // how many the player has, on the corner of the picture
    void AddHolding(RectTransform card, int held)
    {
        if (held <= 0) return;
        TMP_Text count = UIKit.Heading(card, template, "x" + held, 28f, TextAlignmentOptions.BottomRight, new Vector2(0.2f, 0.06f), new Vector2(PictureRight - 0.015f, 0.3f));
        count.color = UIStyle.Gold;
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

    // where a card's picture ends and its words begin
    const float PictureRight = 0.37f, TextLeft = 0.41f;

    // a picture on the left, lit from behind; on the right the name, what it is, and the price or action
    RectTransform AddCard(int index, int count, string title, string note, string action, Color accent, Action onClick,
        Sprite picture, bool solid, bool locked = false, float top = 1f)
    {
        int rows = Mathf.Max(3, Mathf.CeilToInt(count / (float)Columns));
        RectTransform card = UIKit.Card(list, title, Vector2.zero, Vector2.one, UIStyle.PanelLight, UIStyle.Line);
        UIKit.PlaceInGrid(card, index, Columns, rows, top);

        RectTransform stage = UIKit.Stage(card, Vector2.zero, new Vector2(PictureRight, 1f), UIStyle.Spot, locked ? 0.25f : note == null ? 0.4f : 1f);
        stage.offsetMin = new Vector2(3f, 3f);
        stage.offsetMax = new Vector2(0f, -3f);
        // guns not yet unlocked show as a dark silhouette
        UIKit.Picture(stage, picture, new Vector2(0.06f, note == null ? 0.2f : 0.08f), new Vector2(0.94f, note == null ? 0.8f : 0.92f), locked ? new Color(0.02f, 0.02f, 0.02f, 1f) : Color.white);
        TMP_Text name = UIKit.Heading(card, template, title, 31f, TextAlignmentOptions.MidlineLeft, new Vector2(TextLeft, 0.75f), new Vector2(0.97f, 0.96f));
        name.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(name, 18f);
        if (note != null)
        {
            TMP_Text kind = UIKit.Text(card, template, note, 23f, TextAlignmentOptions.MidlineLeft, new Vector2(TextLeft, 0.58f), new Vector2(0.97f, 0.75f));
            kind.color = UIStyle.Dim;
            kind.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.AutoSize(kind, 15f);
        }
        if (locked) name.color = UIStyle.Dim;

        Button button = AddAction(card, action, accent, onClick, solid && onClick != null);
        UIKit.Stretch((RectTransform)button.transform, new Vector2(TextLeft, 0.07f), new Vector2(0.965f, 0.38f));
        return card;
    }

    TMP_Text AddDescription(RectTransform card, string description)
    {
        TMP_Text text = UIKit.Text(card, template, description, 23f, TextAlignmentOptions.TopLeft, new Vector2(TextLeft, 0.41f), new Vector2(0.97f, 0.75f));
        text.color = UIStyle.Dim;
        UIKit.AutoSize(text, 15f);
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

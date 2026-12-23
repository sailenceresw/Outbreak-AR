using UnityEngine;

public enum SalvageType { Scrap, Cloth, Chemicals, Wire }

// one way to make an item at the workbench: what it takes of each kind of salvage
public class Recipe
{
    public ItemId result;
    public int scrap, cloth, chemicals, wire;

    public int Needs(SalvageType type)
    {
        switch (type)
        {
            case SalvageType.Scrap: return scrap;
            case SalvageType.Cloth: return cloth;
            case SalvageType.Chemicals: return chemicals;
            default: return wire;
        }
    }
}

// Bits picked up from the dead (scrap metal, cloth, chemicals, wire), saved on the device, and the
// recipes that turn them into the shop's items at the workbench.
public static class Salvage
{
    public const int MaxHeld = 99;
    const string Prefix = "Salvage_";

    public static readonly SalvageType[] Types = (SalvageType[])System.Enum.GetValues(typeof(SalvageType));

    public static readonly Recipe[] Recipes =
    {
        new Recipe { result = ItemId.Trap, scrap = 2, wire = 1 },
        new Recipe { result = ItemId.AmmoCache, scrap = 3 },
        new Recipe { result = ItemId.GrenadePack, scrap = 1, chemicals = 2 },
        new Recipe { result = ItemId.Adrenaline, cloth = 2, chemicals = 2, wire = 1 },
        new Recipe { result = ItemId.Turret, scrap = 4, wire = 2 },
        new Recipe { result = ItemId.Mine, scrap = 2, chemicals = 2 },
        new Recipe { result = ItemId.Decoy, scrap = 1, chemicals = 1, wire = 1 },
        new Recipe { result = ItemId.BarbedWire, scrap = 1, wire = 3 },
    };

    // the HUD and workbench ask often, so the keys are built once
    static readonly string[] Keys = System.Array.ConvertAll(Types, type => Prefix + type);

    public static int Count(SalvageType type) => PlayerPrefs.GetInt(Keys[(int)type], 0);

    public static string Name(SalvageType type) => type == SalvageType.Chemicals ? "Chemicals" : type.ToString();

    public static void Add(SalvageType type, int amount)
    {
        PlayerPrefs.SetInt(Keys[(int)type], Mathf.Clamp(Count(type) + amount, 0, MaxHeld));
        PlayerPrefs.Save();
    }

    public static bool CanAfford(Recipe recipe)
    {
        foreach (SalvageType type in Types) if (Count(type) < recipe.Needs(type)) return false;
        return true;
    }

    // spends the salvage and returns true, or changes nothing; the caller hands over the item
    public static bool Spend(Recipe recipe)
    {
        if (!CanAfford(recipe)) return false;
        foreach (SalvageType type in Types)
        {
            int needed = recipe.Needs(type);
            if (needed > 0) PlayerPrefs.SetInt(Keys[(int)type], Count(type) - needed);
        }
        PlayerPrefs.Save();
        return true;
    }

    // "2 Scrap + 1 Wire", with what's still missing in red
    public static string Describe(Recipe recipe)
    {
        string text = string.Empty;
        foreach (SalvageType type in Types)
        {
            int needed = recipe.Needs(type);
            if (needed <= 0) continue;
            if (text.Length > 0) text += "  +  ";
            string part = needed + " " + Name(type);
            text += Count(type) >= needed ? part : "<color=#FF5040>" + part + "</color>";
        }
        return text;
    }

    // what a kill leaves behind: mostly scrap and cloth, wire is the rarest
    public static SalvageType Roll(float value)
    {
        if (value < 0.35f) return SalvageType.Scrap;
        if (value < 0.6f) return SalvageType.Cloth;
        if (value < 0.82f) return SalvageType.Chemicals;
        return SalvageType.Wire;
    }
}

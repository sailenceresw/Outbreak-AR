using System;
using UnityEngine;

public class Finish
{
    public string id, name;
    // supply points; 0 when it isn't sold for them
    public int cost;
    // the product that comes with it, or null
    public string product;
    // waits on a tier of the Night Pass, and is kept once taken
    public bool pass;
    // won in a weekly event, and never sold
    public bool prize;
    // multiplies the gun's own colours, so its details stay
    public Color tint;
    public float metallic, smoothness;
    public Color swatch;
}

// Finishes for the guns: looks only, one for every gun at once. Some cost supply points, some come with
// purchases, three are on the Night Pass and each weekly event has one of its own.
public static class GunFinish
{
    const string EquippedKey = "Finish_Equipped";

    public static readonly Finish[] All =
    {
        new Finish { id = "standard", name = "Standard", tint = Color.white, swatch = new Color(0.32f, 0.31f, 0.3f) },
        new Finish { id = "blood", name = "Dried Blood", cost = 1500, tint = new Color(1.9f, 0.5f, 0.42f), metallic = 0.3f, smoothness = 0.35f, swatch = new Color(0.55f, 0.1f, 0.07f) },
        new Finish { id = "arctic", name = "Arctic", cost = 2500, tint = new Color(2.6f, 2.8f, 3f), metallic = 0.1f, smoothness = 0.45f, swatch = new Color(0.8f, 0.87f, 0.93f) },
        new Finish { id = "toxic", name = "Toxic", cost = 4000, tint = new Color(1.1f, 2.3f, 0.6f), metallic = 0.4f, smoothness = 0.6f, swatch = new Color(0.45f, 0.75f, 0.2f) },
        new Finish { id = "hazard", name = "Hazard", product = Products.Starter, tint = new Color(3f, 1.7f, 0.35f), metallic = 0.1f, smoothness = 0.4f, swatch = new Color(0.95f, 0.55f, 0.1f) },
        new Finish { id = "gold", name = "Black Gold", product = Products.Pro, tint = new Color(2.6f, 1.75f, 0.75f), metallic = 1f, smoothness = 0.82f, swatch = new Color(1f, 0.78f, 0.35f) },
        new Finish { id = "bone", name = "Old Bone", product = Products.Finishes, tint = new Color(2.7f, 2.4f, 1.85f), metallic = 0f, smoothness = 0.25f, swatch = new Color(0.85f, 0.77f, 0.6f) },
        new Finish { id = "ember", name = "Ember", product = Products.Finishes, tint = new Color(3f, 0.95f, 0.3f), metallic = 0.8f, smoothness = 0.7f, swatch = new Color(0.9f, 0.32f, 0.1f) },
        new Finish { id = "midnight", name = "Midnight", product = Products.Finishes, tint = new Color(0.45f, 0.55f, 1.5f), metallic = 0.9f, smoothness = 0.8f, swatch = new Color(0.16f, 0.2f, 0.5f) },
        new Finish { id = "nightwatch", name = "Nightwatch", pass = true, tint = new Color(0.7f, 1.3f, 1.35f), metallic = 0.6f, smoothness = 0.5f, swatch = new Color(0.2f, 0.42f, 0.45f) },
        new Finish { id = "bloodmoon", name = "Blood Moon", pass = true, tint = new Color(2.8f, 0.35f, 0.5f), metallic = 0.9f, smoothness = 0.8f, swatch = new Color(0.78f, 0.08f, 0.16f) },
        new Finish { id = "halden", name = "Halden Issue", pass = true, tint = new Color(1.2f, 2.2f, 3f), metallic = 0.7f, smoothness = 0.75f, swatch = new Color(0.36f, 0.68f, 0.95f) },
        new Finish { id = "deadbulb", name = "Dead Bulb", prize = true, tint = new Color(1.5f, 1.35f, 0.8f), metallic = 0.2f, smoothness = 0.9f, swatch = new Color(0.5f, 0.46f, 0.28f) },
        new Finish { id = "reddust", name = "Red Dust", prize = true, tint = new Color(2.4f, 1.15f, 0.7f), metallic = 0f, smoothness = 0.12f, swatch = new Color(0.68f, 0.34f, 0.2f) },
        new Finish { id = "whitenoise", name = "White Noise", prize = true, tint = new Color(2.2f, 2.2f, 2.25f), metallic = 1f, smoothness = 0.55f, swatch = new Color(0.7f, 0.7f, 0.72f) },
        new Finish { id = "bile", name = "Bile", prize = true, tint = new Color(2f, 1.9f, 0.4f), metallic = 0.1f, smoothness = 0.85f, swatch = new Color(0.66f, 0.62f, 0.14f) },
        new Finish { id = "riotblue", name = "Riot Blue", prize = true, tint = new Color(0.6f, 0.95f, 2.2f), metallic = 0.3f, smoothness = 0.4f, swatch = new Color(0.18f, 0.32f, 0.72f) },
        new Finish { id = "acidburn", name = "Acid Burn", prize = true, tint = new Color(0.8f, 2.6f, 1.5f), metallic = 0.7f, smoothness = 0.3f, swatch = new Color(0.24f, 0.8f, 0.46f) },
    };

    public static Finish Get(string id) => Array.Find(All, finish => finish.id == id) ?? All[0];
    static string OwnKey(string id) => "Finish_Owned_" + id;

    public static bool Owns(Finish finish)
    {
        if (finish == All[0]) return true;
        return finish.product != null ? Products.Owns(finish.product) : PlayerPrefs.GetInt(OwnKey(finish.id), 0) == 1;
    }

    public static bool Buy(Finish finish)
    {
        if (Owns(finish) || finish.cost <= 0 || !PlayerProfile.Spend(finish.cost)) return false;
        PlayerPrefs.SetInt(OwnKey(finish.id), 1);
        PlayerPrefs.Save();
        return true;
    }

    // taken from the pass, or won
    public static void Give(string id)
    {
        PlayerPrefs.SetInt(OwnKey(id), 1);
        PlayerPrefs.Save();
    }

    public static Finish Equipped
    {
        get
        {
            Finish finish = Get(PlayerPrefs.GetString(EquippedKey, All[0].id));
            return Owns(finish) ? finish : All[0];
        }
    }

    public static void Equip(Finish finish)
    {
        if (!Owns(finish)) return;
        PlayerPrefs.SetString(EquippedKey, finish.id);
        PlayerPrefs.Save();
    }

    // dresses a gun in the equipped finish; Standard hands the gun its own look back
    public static void Dress(Renderer[] renderers)
    {
        Finish finish = Equipped;
        foreach (Renderer renderer in renderers)
        {
            if (renderer == null || renderer is ParticleSystemRenderer) continue;
            if (finish == All[0])
            {
                renderer.SetPropertyBlock(null);
                continue;
            }
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            Material material = renderer.sharedMaterial;
            Color own = material != null && material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Color.white;
            block.SetColor("_BaseColor", new Color(own.r * finish.tint.r, own.g * finish.tint.g, own.b * finish.tint.b, own.a));
            block.SetFloat("_Metallic", finish.metallic);
            block.SetFloat("_Smoothness", finish.smoothness);
            renderer.SetPropertyBlock(block);
        }
    }
}

using System;
using UnityEngine;

public class Finish
{
    public string id, name;
    // supply points; 0 when it isn't sold for them
    public int cost;
    // the product that comes with it, or null
    public string product;
    // multiplies the gun's own colours, so its details stay
    public Color tint;
    public float metallic, smoothness;
    public Color swatch;
}

// Finishes for the guns: looks only, one for every gun at once. Most cost supply points; two come with purchases.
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

using System.Collections.Generic;

public enum PerkId { ShockRounds, PiercingRounds, BlastKills, Headhunter, FastHands, ThickSkin, Scavenger, PatchUp }

public class PerkDefinition
{
    public PerkId id;
    public string name;
    // {0} is replaced by the value at the level being offered
    public string description;
    public float[] values;
}

// Upgrades picked between fights that last until the run ends. Kept outside the scene so they carry
// over into the next chapter; a fresh run starts without any.
public static class RunPerks
{
    public const int Choices = 3;

    static readonly PerkDefinition[] Perks =
    {
        new PerkDefinition { id = PerkId.ShockRounds, name = "Shock Rounds", description = "Every {0}th hit stuns a zombie", values = new[] { 6f, 5f, 4f } },
        new PerkDefinition { id = PerkId.PiercingRounds, name = "Piercing Rounds", description = "Shots pass through {0} more", values = new[] { 1f, 2f, 3f } },
        new PerkDefinition { id = PerkId.BlastKills, name = "Blast Kills", description = "Kills blast zombies nearby for {0}", values = new[] { 40f, 70f, 100f } },
        new PerkDefinition { id = PerkId.Headhunter, name = "Headhunter", description = "Headshots do {0}% more damage", values = new[] { 30f, 60f, 100f } },
        new PerkDefinition { id = PerkId.FastHands, name = "Fast Hands", description = "Reload {0}% faster", values = new[] { 25f, 40f, 55f } },
        new PerkDefinition { id = PerkId.ThickSkin, name = "Thick Skin", description = "Zombies hurt you {0}% less", values = new[] { 15f, 30f, 45f } },
        new PerkDefinition { id = PerkId.Scavenger, name = "Scavenger", description = "Each kill finds {0} sidearm rounds", values = new[] { 1f, 2f, 3f } },
        // used up at once, so it has no level and can come back every time
        new PerkDefinition { id = PerkId.PatchUp, name = "Patch Up", description = "Get {0} health back now", values = new[] { 50f } },
    };

    static readonly Dictionary<PerkId, int> levels = new Dictionary<PerkId, int>();

    public static PerkDefinition[] All => Perks;

    public static PerkDefinition Get(PerkId id)
    {
        foreach (PerkDefinition perk in Perks) if (perk.id == id) return perk;
        return null;
    }

    public static void Reset()
    {
        levels.Clear();
    }

    public static int Level(PerkId id)
    {
        return levels.TryGetValue(id, out int level) ? level : 0;
    }

    // the perk's strength at its current level, 0 when it hasn't been picked
    public static float Value(PerkId id)
    {
        int level = Level(id);
        return level > 0 ? Get(id).values[level - 1] : 0f;
    }

    // what the card promises: the perk one level up from now
    public static float NextValue(PerkId id)
    {
        PerkDefinition perk = Get(id);
        return perk.values[System.Math.Min(Level(id), perk.values.Length - 1)];
    }

    public static string NextDescription(PerkId id)
    {
        return string.Format(Get(id).description, NextValue(id));
    }

    public static bool CanTake(PerkId id)
    {
        return id == PerkId.PatchUp || Level(id) < Get(id).values.Length;
    }

    public static void Take(PerkId id)
    {
        if (id == PerkId.PatchUp || !CanTake(id)) return;
        levels[id] = Level(id) + 1;
    }

    // different perks to choose from; Patch Up only turns up for a player who is hurt.
    // roll(n) returns a random number from 0 to n - 1.
    public static List<PerkId> Offer(bool hurt, System.Func<int, int> roll)
    {
        List<PerkId> pool = new List<PerkId>();
        foreach (PerkDefinition perk in Perks)
        {
            if (CanTake(perk.id) && (hurt || perk.id != PerkId.PatchUp)) pool.Add(perk.id);
        }

        List<PerkId> offer = new List<PerkId>();
        while (offer.Count < Choices && pool.Count > 0)
        {
            int index = roll(pool.Count);
            offer.Add(pool[index]);
            pool.RemoveAt(index);
        }
        return offer;
    }
}

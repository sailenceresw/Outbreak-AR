using System;

public enum LootKind { Nothing, Ammo, Bandage, Scrap, Cloth, Chemicals, Wire, Grenade, Noise }

// What turns up when a real thing is searched. It fits the thing (a fridge isn't full of bullets), it helps someone
// in trouble first, and now and then something was already in there. Tested without Unity.
public static class SearchLoot
{
    public const float Seconds = 2.2f;
    const float NoiseChance = 0.14f;

    public static LootKind Roll(ThingKind kind, bool lowAmmo, bool hurtWithoutBandage, bool allowNoise, Func<float> roll)
    {
        // someone out of bullets or bleeding always finds what they need; luck is for the rest
        if (lowAmmo) return LootKind.Ammo;
        if (hurtWithoutBandage) return LootKind.Bandage;
        if (allowNoise && roll() < NoiseChance) return LootKind.Noise;
        float r = roll();
        switch (kind)
        {
            case ThingKind.Seat: return r < 0.45f ? LootKind.Cloth : r < 0.75f ? LootKind.Ammo : LootKind.Bandage;
            case ThingKind.Bed: return r < 0.5f ? LootKind.Bandage : r < 0.85f ? LootKind.Cloth : LootKind.Ammo;
            case ThingKind.Table: return r < 0.55f ? LootKind.Ammo : r < 0.75f ? LootKind.Bandage : r < 0.9f ? LootKind.Scrap : LootKind.Grenade;
            case ThingKind.Screen: return r < 0.7f ? LootKind.Wire : LootKind.Scrap;
            case ThingKind.Fridge: return r < 0.6f ? LootKind.Chemicals : LootKind.Bandage;
            case ThingKind.Plant: return r < 0.7f ? LootKind.Chemicals : LootKind.Nothing;
            case ThingKind.Vehicle: return r < 0.35f ? LootKind.Ammo : r < 0.6f ? LootKind.Grenade : LootKind.Scrap;
            case ThingKind.Bike: return r < 0.6f ? LootKind.Scrap : LootKind.Wire;
            default: return LootKind.Nothing;
        }
    }
}

// Winding a bandage: stand still, don't shoot, and don't get hit, for long enough. Tested without Unity.
public class BandageHold
{
    public const float Seconds = 3f;
    public const float Heals = 35f;
    // only when it's worth one
    public const float WorthBelow = 0.7f;
    const float StillSpeed = 0.35f;
    // a moment of standing still first, so it never starts in the middle of a step
    const float SettleSeconds = 0.8f;

    float still;
    public float Progress => Math.Max(0f, Math.Min((still - SettleSeconds) / Seconds, 1f));
    public bool Winding => Progress > 0f;

    // true in the one frame where it's done
    public bool Tick(float seconds, float speed, bool disturbed, bool wanted)
    {
        if (!wanted || disturbed || speed > StillSpeed)
        {
            still = 0f;
            return false;
        }
        still += seconds;
        if (still < SettleSeconds + Seconds) return false;
        still = 0f;
        return true;
    }
}

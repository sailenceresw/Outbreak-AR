using System;
using System.Collections.Generic;

// a real thing the game believes in, and where it stands
public class KnownThing
{
    public ThingKind kind;
    public float x, y, z;
    // half its width as seen, in metres
    public float reach;
    public int sightings;
    public bool Sure => sightings >= ThingMemory.Needed;
}

// Remembers what the model has seen and where, so one wrong answer never turns a wardrobe into a car, and a thing
// once found stays found without looking again. No Unity types, so it's tested without it.
public class ThingMemory
{
    public const int Needed = 2;
    const float SamePlace = 0.9f;
    const int Most = 24;

    readonly List<KnownThing> known = new List<KnownThing>();
    public IReadOnlyList<KnownThing> Known => known;

    // the thing, when this sighting is the one that makes it certain; otherwise null
    public KnownThing See(ThingKind kind, float x, float y, float z, float reach)
    {
        KnownThing nearest = null;
        float best = Math.Max(SamePlace, reach);
        foreach (KnownThing thing in known)
        {
            float dx = thing.x - x, dz = thing.z - z, gap = (float)Math.Sqrt((dx * dx) + (dz * dz));
            if (thing.kind != kind || gap >= best) continue;
            best = gap;
            nearest = thing;
        }
        if (nearest == null)
        {
            if (known.Count >= Most) Forget();
            if (known.Count < Most) known.Add(new KnownThing { kind = kind, x = x, y = y, z = z, reach = reach, sightings = 1 });
            return null;
        }
        nearest.sightings++;
        if (nearest.sightings > Needed) return null;
        nearest.x = (nearest.x + x) / 2f;
        nearest.y = (nearest.y + y) / 2f;
        nearest.z = (nearest.z + z) / 2f;
        nearest.reach = Math.Max(nearest.reach, reach);
        return nearest;
    }

    // something seen only once makes room first
    void Forget()
    {
        int i = known.FindIndex(thing => !thing.Sure);
        if (i >= 0) known.RemoveAt(i);
    }
}

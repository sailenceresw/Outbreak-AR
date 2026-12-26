using System;
using System.Collections.Generic;

// one thing in one picture: its middle and size, 0 to 1 of the picture, from the top left
public struct SpottedThing
{
    public ThingKind kind;
    public float x, y, width, height, sure;
}

// Turns the model's numbers into things: the surest answer for each place, without the copies of the same thing the
// model gives from places next to each other. No Unity types, so it's tested without it.
public static class ThingReader
{
    // a small far-off shape is a guess, and nothing the player could walk up to
    const float LeastArea = 0.03f;
    const float SameThing = 0.5f;
    const int Most = 12;

    // sofas, beds and screens are harder for a small model; it has to see them twice before the game believes it
    static float LeastSure(ThingKind kind) => kind == ThingKind.Person ? 0.5f : kind == ThingKind.Vehicle || kind == ThingKind.Bike ? 0.4f : 0.3f;

    public static void Read(float[] boxes, float[] scores, List<SpottedThing> found)
    {
        found.Clear();
        int outputs = Things.OutputCount, places = Math.Min(boxes.Length / 4, scores.Length / outputs);
        for (int p = 0; p < places; p++)
        {
            int best = 0;
            for (int o = 1; o < outputs; o++) if (scores[(p * outputs) + o] > scores[(p * outputs) + best]) best = o;
            var thing = new SpottedThing
            {
                kind = Things.OfOutput(best), sure = scores[(p * outputs) + best],
                x = boxes[p * 4], y = boxes[(p * 4) + 1], width = boxes[(p * 4) + 2], height = boxes[(p * 4) + 3],
            };
            if (thing.sure < LeastSure(thing.kind) || thing.width * thing.height < LeastArea) continue;
            Keep(thing, found);
        }
    }

    static void Keep(SpottedThing thing, List<SpottedThing> found)
    {
        for (int i = found.Count - 1; i >= 0; i--)
        {
            if (found[i].kind != thing.kind || Overlap(found[i], thing) < SameThing) continue;
            if (found[i].sure >= thing.sure) return;
            found.RemoveAt(i);
        }
        if (found.Count < Most) found.Add(thing);
    }

    // the part two boxes share, of all they cover together
    public static float Overlap(SpottedThing a, SpottedThing b)
    {
        float w = Math.Min(a.x + (a.width / 2f), b.x + (b.width / 2f)) - Math.Max(a.x - (a.width / 2f), b.x - (b.width / 2f));
        float h = Math.Min(a.y + (a.height / 2f), b.y + (b.height / 2f)) - Math.Max(a.y - (a.height / 2f), b.y - (b.height / 2f));
        if (w <= 0f || h <= 0f) return 0f;
        float shared = w * h;
        return shared / ((a.width * a.height) + (b.width * b.height) - shared);
    }
}

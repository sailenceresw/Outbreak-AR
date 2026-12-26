using System;
using System.Collections.Generic;

// The game's own model: reading its answers, when it may look, what the game believes, and what searching finds.
public static class ThingTests
{
    static void Put(float[] boxes, float[] scores, int place, int output, float x, float y, float w, float h, float sure)
    {
        boxes[place * 4] = x;
        boxes[(place * 4) + 1] = y;
        boxes[(place * 4) + 2] = w;
        boxes[(place * 4) + 3] = h;
        scores[(place * Things.OutputCount) + output] = sure;
    }

    public static void TestCopiesOfOneThingAreOneThing()
    {
        var boxes = new float[6 * 4];
        var scores = new float[6 * Things.OutputCount];
        Put(boxes, scores, 0, 7, 0.5f, 0.5f, 0.4f, 0.4f, 0.6f);
        Put(boxes, scores, 1, 7, 0.51f, 0.5f, 0.4f, 0.4f, 0.8f);
        Put(boxes, scores, 2, 2, 0.5f, 0.5f, 0.4f, 0.4f, 0.7f);
        Put(boxes, scores, 3, 7, 0.1f, 0.5f, 0.2f, 0.4f, 0.5f);
        Put(boxes, scores, 4, 2, 0.8f, 0.2f, 0.05f, 0.05f, 0.9f);
        Put(boxes, scores, 5, 0, 0.2f, 0.5f, 0.3f, 0.6f, 0.35f);
        var found = new List<SpottedThing>();
        ThingReader.Read(boxes, scores, found);
        Assert.Equal(3, found.Count, "two sofas and a car: not the copy, the far-off car or the doubtful person");
        Assert.True(found.Exists(t => t.kind == ThingKind.Seat && t.sure == 0.8f), "the surer copy stays");
    }

    public static void TestARoomAlreadySeenCostsNothing()
    {
        var pace = new LookPace();
        int looks = 0;
        for (float t = 0f; t < 40f; t += 0.02f) if (pace.ShouldLook(t, 90f, 0f, 0f, 2f, 0f, 0)) looks++;
        Assert.Equal(3, looks, "three looks at one view, then none");
        looks = 0;
        for (float t = 41f; t < 45f; t += 0.02f) if (pace.ShouldLook(t, t * 30f, 0f, 0f, 30f, 0f, 0)) looks++;
        Assert.True(looks >= 3 && looks <= 9, "new views while turning, twice a second at most: " + looks);
    }

    public static void TestAWarmPhoneIsLeftToCool()
    {
        var pace = new LookPace();
        int cool = 0, warm = 0;
        for (float t = 1f; t < 21f; t += 0.02f) if (pace.ShouldLook(t, t * 34f, t, 0f, 34f, 0.5f, 0)) cool++;
        for (float t = 101f; t < 121f; t += 0.02f) if (pace.ShouldLook(t, t * 34f, t, 0f, 34f, 0.5f, LookPace.Warm)) warm++;
        Assert.True(warm > 0 && warm * 4 <= cool, "a quarter as often: " + warm + " for " + cool);
        Assert.True(!pace.ShouldLook(500f, 0f, 50f, 50f, 0f, 0f, LookPace.Hot), "never on a hot one");
        Assert.True(!pace.ShouldLook(501f, 0f, 60f, 50f, 200f, 0f, 0), "nor in the middle of a fast turn");
    }

    public static void TestOneWrongAnswerIsNotBelieved()
    {
        var memory = new ThingMemory();
        Assert.True(memory.See(ThingKind.Vehicle, 1f, 0f, 1f, 0.5f) == null, "once is a guess");
        Assert.True(memory.See(ThingKind.Bed, 1f, 0f, 1f, 0.5f) == null, "and something else there is another guess");
        KnownThing car = memory.See(ThingKind.Vehicle, 1.4f, 0f, 1f, 0.5f);
        Assert.True(car != null && car.Sure && Math.Abs(car.x - 1.2f) < 0.01f, "twice is a car");
        Assert.True(memory.See(ThingKind.Vehicle, 1.3f, 0f, 1f, 0.5f) == null, "found only once");
    }

    public static void TestThePictureLandsWhereItIsOnTheScreen()
    {
        var fit = new PictureFit(640, 480, 384, 224);
        Assert.True(fit.width == 640 && fit.height == 373 && fit.top == 53, "a strip from the middle: " + fit.height);
        fit.ToScreen(0.5f, 0.5f, 2400f, 1080f, out float x, out float y);
        Assert.True(Math.Abs(x - 1200f) < 2f && Math.Abs(y - 540f) < 3f, "middle to middle");
        fit.ToScreen(1f, 0f, 2400f, 1080f, out x, out y);
        Assert.True(Math.Abs(x - 2400f) < 2f && y > 1080f, "right edge to right edge; the top is cut off by a wide screen");
    }

    public static void TestSearchingHelpsWhoNeedsIt()
    {
        var random = new Random(4);
        Func<float> roll = () => (float)random.NextDouble();
        int noises = 0, nothing = 0;
        foreach (ThingKind kind in (ThingKind[])Enum.GetValues(typeof(ThingKind)))
        {
            Assert.True(SearchLoot.Roll(kind, true, true, true, roll) == LootKind.Ammo, "bullets first");
            Assert.True(SearchLoot.Roll(kind, false, true, true, roll) == LootKind.Bandage, "then a bandage");
            if (kind == ThingKind.Person) continue;
            for (int i = 0; i < 1000; i++)
            {
                LootKind loot = SearchLoot.Roll(kind, false, false, true, roll);
                if (loot == LootKind.Noise) noises++;
                if (loot == LootKind.Nothing) nothing++;
                Assert.True(kind != ThingKind.Fridge || loot != LootKind.Ammo, "no bullets in the fridge");
            }
        }
        Assert.True(noises > 800 && noises < 1500 && nothing < 500, noises + " scares and " + nothing + " empty in 8000");
    }

    public static void TestABandageNeedsQuiet()
    {
        var hold = new BandageHold();
        bool done = false;
        for (float t = 0f; t < 3.5f; t += 0.05f) done |= hold.Tick(0.05f, 0.05f, false, true);
        Assert.True(!done && hold.Progress > 0.8f, "nearly");
        hold.Tick(0.05f, 0.05f, true, true);
        Assert.True(!hold.Winding, "a hit undoes it");
        for (float t = 0f; t < 4f; t += 0.05f) done |= hold.Tick(0.05f, 0.05f, false, true);
        Assert.True(done, "left alone it's done");
    }
}

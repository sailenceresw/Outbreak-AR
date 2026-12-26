using UnityEngine;

// Where zombies come from, how they move, and what the room is taken for.
public static class FairFightTests
{
    const float Frame = 1f / 60f, HalfView = 32f;

    static System.Func<float> Dice(int seed)
    {
        var random = new System.Random(seed);
        return () => (float)random.NextDouble();
    }

    public static void TestAGroupSharesOneSide()
    {
        for (int seed = 0; seed < 300; seed++)
        {
            var front = new SpawnFront();
            var roll = Dice(seed);
            front.Begin(170f, false);
            float a = front.Next(2, 170f, HalfView, 0, roll), b = front.Next(2, 170f, HalfView, 1, roll);
            Assert.True(SpawnFront.Gap(a, b) <= (SpawnFront.Spread * 2f) + 0.01f, "two sides at once: " + a + " and " + b);
        }
    }

    public static void TestNobodyHasToTurnRightRound()
    {
        var roll = Dice(3);
        for (int seed = 0; seed < 300; seed++)
        {
            var front = new SpawnFront();
            front.Begin(-120f, false);
            float facing = -120f + (((roll() * 2f) - 1f) * SpawnFront.SeatedReach);
            float at = front.Next(9, facing, HalfView, 0, roll);
            Assert.True(SpawnFront.Gap(at, -120f) <= SpawnFront.SeatedReach + 0.01f, "behind the player: " + at);
        }
    }

    public static void TestFirstLevelsRiseInSightAndLaterOnesDoNot()
    {
        var roll = Dice(5);
        for (int i = 0; i < 300; i++)
        {
            var front = new SpawnFront();
            front.Begin(0f, false);
            Assert.True(SpawnFront.Gap(front.Next(0, 0f, HalfView, 0, roll), 0f) <= 36.01f, "in or at the edge of the view");
            front.Begin(0f, false);
            front.Next(3, 0f, HalfView, 0, roll);
            Assert.True(SpawnFront.Gap(front.Side, 0f) > HalfView, "just out of sight");
        }
    }

    public static void TestTheWholeRoomIsThereForThoseWhoWantIt()
    {
        var roll = Dice(8);
        var front = new SpawnFront();
        front.Begin(0f, true);
        // turning after each group leads all the way round
        float facing = 0f, furthest = 0f;
        for (int i = 0; i < 60; i++)
        {
            facing = front.Next(4, facing, HalfView, 0, roll);
            furthest = Mathf.Max(furthest, SpawnFront.Gap(facing, 0f));
        }
        Assert.True(furthest > 120f, "only as far as " + furthest);
    }

    public static void TestLungesCostWhatStandingClawsDid()
    {
        float sum = 0f, most = 0f;
        int frames = Mathf.Max(1, (int)(ZombieGait.StrikeSeconds * 1000f));
        for (int i = 0; i < frames; i++)
        {
            sum += ZombieGait.ClawDamage(i / 1000f) / frames;
            most = Mathf.Max(most, ZombieGait.Lunge(i / 1000f));
        }
        Assert.True(sum > 0.98f && sum < 1.02f, "damage changed by " + sum);
        Assert.True(most > 0.99f && ZombieGait.Lunge(ZombieGait.StrikeSeconds - 0.1f) == 0f, "in, then back");
    }

    public static void TestLegsKeepUpWithTheFloor()
    {
        Assert.True(ZombieGait.LegSpeed(1.2f, 0.6f) == 2f, "twice the ground, twice the steps");
        Assert.True(ZombieGait.LegSpeed(0f, 0.6f) > 0f, "never frozen in mid step");
        float sum = 0f;
        for (int i = 0; i < 1000; i++) sum += ZombieGait.Lurch(i / 1000f, 0.3f) / 1000f;
        Assert.True(sum > 0.999f && sum < 1.001f, "a lurch gets nowhere faster");
    }

    public static void TestTheFloorDoesNotFollowTheHands()
    {
        var floor = new FloorGuess(1.25f);
        floor.Tick(1.3f, Frame);
        float before = floor.Height;
        for (int i = 0; i < 600; i++) floor.Tick(1.3f + (0.3f * Mathf.Sin(i * 0.1f)), Frame);
        Assert.True(floor.Height == before, "it moved to " + floor.Height);
        for (int i = 0; i < 300; i++) floor.Tick(2.3f, Frame);
        Assert.True(floor.Height > before + 0.4f, "upstairs is another floor");
    }

    public static void TestDepthPutsTheFloorRight()
    {
        var floor = new FloorGuess(1.25f);
        var roll = Dice(2);
        floor.Tick(0f, Frame);
        // the floor is 1.5 m down, with a table and a few bad readings among it
        for (int i = 0; i < 200; i++)
        {
            float r = roll();
            floor.Offer(r < 0.05f ? -1.8f : r < 0.4f ? -0.8f : -1.5f + ((roll() - 0.5f) * 0.06f));
        }
        for (int i = 0; i < 120; i++) floor.Tick(0f, Frame);
        Assert.True(floor.Measured && floor.Height > -1.56f && floor.Height < -1.44f, "found at " + floor.Height);
    }

    public static void TestAPassingPersonIsNotAWall()
    {
        float since = WallGuard.NotWaiting;
        for (float t = 0f; t < 8f; t += 0.1f) Assert.True(!WallGuard.Believe(3.5f, 1.5f, t, ref since), "a wall after " + t);
        Assert.True(WallGuard.Believe(3.5f, 3.4f, 8.1f, ref since), "they moved on");
        Assert.True(!WallGuard.Believe(3.5f, 1.5f, 9f, ref since), "and the next one waits again");
        Assert.True(WallGuard.Believe(3.5f, 1.5f, 19.5f, ref since), "a wardrobe stays");
        Assert.True(WallGuard.Believe(-1f, 1.5f, 0f, ref since), "nothing known yet");
    }
}

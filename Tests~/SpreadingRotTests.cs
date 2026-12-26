using System;

// The outbreak creeping over the room, and the walls that follow the player out of it.
public static class SpreadingRotTests
{
    static void Run(RotMap map, float seconds, float x = 0f, float z = 0f)
    {
        for (float t = 0f; t < seconds; t += 0.05f) map.Tick(0.05f, x, z);
    }

    public static void TestItSpreadsFromThePlayer()
    {
        var map = new RotMap();
        map.Start(0.1f, 0.1f);
        for (int a = 0; a < 72; a++) map.See(0.1f, 0.1f, (float)Math.Sin(a * 0.0873) * 4f, (float)Math.Cos(a * 0.0873) * 4f);
        Assert.True(map.Value(2f, 0f) == 0f, "clean to begin with");
        Run(map, 1f);
        Assert.True(map.Value(0.1f, 0.1f) > 0.9f && map.Value(3f, 0f) == 0f, "near first");
        Run(map, 5f);
        Assert.True(map.Value(3f, 0f) > 0.9f, "then the rest: " + map.Value(3f, 0f));
    }

    public static void TestLookingAroundTurnsTheWorldFaster()
    {
        var map = new RotMap();
        map.Start(0f, 0f);
        for (float side = -0.4f; side <= 0.4f; side += 0.2f) map.See(0f, side, 4f, side);
        Run(map, 3.5f);
        Assert.True(map.Value(2f, 0f) > map.Value(-2f, 0f) + 0.5f, "seen " + map.Value(2f, 0f) + ", unseen " + map.Value(-2f, 0f));
        Run(map, 20f);
        Assert.True(map.Value(-2f, 0f) > 0.9f, "but it gets everywhere in the end");
    }

    public static void TestItFollowsALongWalk()
    {
        var map = new RotMap();
        map.Start(0f, 0f);
        // forty metres, more than twice round the grid
        for (float x = 0f; x < 40f; x += 0.05f)
        {
            map.See(x, 0f, x + 2f, 0f);
            map.Tick(0.05f, x, 0f);
        }
        Assert.True(map.Value(39f, 0f) > 0.8f, "under the player: " + map.Value(39f, 0f));
        Assert.True(map.Value(48f, 0f) == 0f, "clean ahead, not left over from the start");
    }

    static float[] SquareRoom(float half, float x, float z)
    {
        var ring = new float[72];
        for (int i = 0; i < ring.Length; i++)
        {
            double yaw = (i + 0.5) * Math.PI / 36, dx = Math.Sin(yaw), dz = Math.Cos(yaw);
            double tx = ((dx > 0 ? half : -half) - x) / dx, tz = ((dz > 0 ? half : -half) - z) / dz;
            ring[i] = (float)Math.Min(tx, tz);
        }
        return ring;
    }

    public static void TestWallsStayPutWhenTheirMiddleMoves()
    {
        var moved = new float[72];
        WallRing.Move(SquareRoom(2.5f, 0f, 0f), 1f, -0.5f, moved);
        float[] real = SquareRoom(2.5f, 1f, -0.5f);
        for (int i = 0; i < 72; i++) Assert.True(Math.Abs(moved[i] - real[i]) < 0.3f, "direction " + i + ": " + moved[i] + " for " + real[i]);
    }

    public static void TestLeavingTheRoomIsNoticed()
    {
        float[] room = SquareRoom(2f, 0f, 0f);
        Assert.True(!WallRing.HasLeft(room, 1.8f, 0f), "standing against the wall");
        Assert.True(WallRing.HasLeft(room, 2.5f, 0f), "through the door");
        for (int i = 0; i < 72; i++) room[i] = -1f;
        Assert.True(!WallRing.HasLeft(room, 2.5f, 0f) && WallRing.HasLeft(room, 4f, 0f), "no walls known: only a long walk");
    }
}

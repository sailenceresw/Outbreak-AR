// Holding the phone the way people do: low, tilted, and not very steady.
public static class HoldTests
{
    const float Frame = 1f / 60f;

    static void Hold(HoldAngle hold, float seconds, float down, bool settling)
    {
        for (float time = 0f; time < seconds; time += Frame) hold.Tick(Frame, down, true, settling);
    }

    static void Near(float expected, float actual, float within, string what)
    {
        Assert.True(actual > expected - within && actual < expected + within, what + ": " + actual);
    }

    public static void TestALevelPhoneIsLeftAlone()
    {
        var hold = new HoldAngle();
        Hold(hold, 10f, 3f, true);
        Assert.Equal(0f, hold.Lift, "nothing to lift");
    }

    public static void TestATiltedPhoneIsLevelledBeforeTheFight()
    {
        var hold = new HoldAngle();
        Hold(hold, 2f, 20f, true);
        Near(15f, hold.Lift, 0.6f, "20 degrees down, seen as 5");
        Hold(hold, 3f, 35f, true);
        Assert.Equal(HoldAngle.Most, hold.Lift, "but only so far");
    }

    public static void TestAimingIsNeverPulledAt()
    {
        var hold = new HoldAngle();
        Hold(hold, 2f, 20f, true);
        float before = hold.Lift;
        Hold(hold, 5f, 55f, false);
        Assert.Equal(before, hold.Lift, "looking down at a crawler");
        Hold(hold, 1f, 8f, false);
        Near(before, hold.Lift, 1f, "a quick look up");
    }

    public static void TestTiredArmsAreFollowedSlowly()
    {
        var hold = new HoldAngle();
        Hold(hold, 2f, 5f, true);
        Hold(hold, 1f, 22f, false);
        Assert.True(hold.Lift < 1.6f, "no lurch: " + hold.Lift);
        Hold(hold, 30f, 22f, false);
        Near(16f, hold.Lift, 4f, "near enough in the end");
        for (int i = 0; i < 60; i++) hold.Tick(Frame, 22f, false, false);
        Assert.Equal(0f, hold.Lift, "and gone outside a fight");
    }
}

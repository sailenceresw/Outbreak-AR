using System;

// The gun in the player's hands: the same motion at any frame rate, no jitter from a slow AR camera, and
// always back to rest.
public static class GunMotionTests
{
    // turns at a steady speed; the camera reports a new view only on every "hold"th frame
    static GunMotion Turn(float degreesPerSecond, float seconds, int frameRate, int hold = 1, Action<GunMotion> each = null, GunMotion motion = null)
    {
        motion = motion ?? new GunMotion();
        int frames = (int)Math.Round(seconds * frameRate);
        for (int i = 0; i < frames; i++)
        {
            GunMotion.Frame frame = default(GunMotion.Frame);
            if (i % hold == 0) frame.turnYaw = degreesPerSecond * hold / frameRate;
            motion.Advance(1f / frameRate, frame);
            if (each != null) each(motion);
        }
        return motion;
    }

    static void Rest(GunMotion motion, float seconds) => Turn(0f, seconds, 60, 1, null, motion);

    static void Near(float expected, float actual, float within, string message)
    {
        Assert.True(Math.Abs(expected - actual) <= within, message + " (expected about " + expected + ", got " + actual + ")");
    }

    public static void TestGunTrailsATurnEnoughToSee()
    {
        GunMotion motion = Turn(90f, 1f, 60);
        Near(-5.4f, motion.Yaw, 0.6f, "turning right leaves the gun pointing left");
        Assert.True(motion.Right < -0.005f, "and sitting to the left");
    }

    public static void TestAFastSpinIsLimited()
    {
        GunMotion motion = Turn(600f, 1f, 60);
        Near(-9f, motion.Yaw, 0.5f, "the trail stops growing");
    }

    public static void TestGunSwingsPastTheMiddleAndSettles()
    {
        GunMotion motion = Turn(90f, 1f, 60);
        float furthest = 0f;
        Turn(0f, 1f, 60, 1, m => furthest = Math.Max(furthest, m.Yaw), motion);
        Assert.True(furthest > 0.2f && furthest < 2f, "a small swing past the middle, got " + furthest);
        Rest(motion, 1f);
        Near(0f, motion.Yaw, 0.05f, "then still");
    }

    public static void TestSlowCameraDoesNotShakeTheGun()
    {
        // 30 camera frames under 60 game frames
        float low = float.MaxValue, high = float.MinValue;
        GunMotion motion = Turn(120f, 1f, 60, 2);
        Turn(120f, 1f, 60, 2, m => { low = Math.Min(low, m.Yaw); high = Math.Max(high, m.Yaw); }, motion);
        Assert.True(high - low < 0.15f, "yaw wobbles by " + (high - low) + " degrees");
    }

    public static void TestSameMotionAtAnyFrameRate()
    {
        float at60 = Turn(100f, 0.5f, 60).Yaw;
        Near(at60, Turn(100f, 0.5f, 30).Yaw, 0.3f, "30 frames a second");
        Near(at60, Turn(100f, 0.5f, 120).Yaw, 0.3f, "120 frames a second");
    }

    public static void TestKickDrivesTheGunBackAndUpThenReturns()
    {
        GunMotion motion = new GunMotion();
        motion.Kick(16f, 0f);
        motion.Advance(1f / 60f, default(GunMotion.Frame));
        Assert.True(motion.Pitch < -10f, "muzzle up, got " + motion.Pitch);
        Assert.True(motion.Forward < -0.02f, "gun back, got " + motion.Forward);
        Rest(motion, 0.6f);
        Near(0f, motion.Forward, 0.002f, "home again");
    }

    public static void TestAutomaticFireDoesNotClimbForever()
    {
        GunMotion motion = new GunMotion();
        for (int i = 0; i < 60; i++)
        {
            motion.Kick(5f, 0f);
            motion.Advance(0.08f, default(GunMotion.Frame));
            Assert.True(motion.Pitch > -9f, "climbed to " + motion.Pitch);
        }
    }

    public static void TestFootstepsBobButAShakyHandDoesNot()
    {
        Near(0f, Sideways(0.1f), 0.0005f, "standing with a shaky hand");
        float walking = Sideways(1.2f);
        Assert.True(walking > 0.005f && walking < 0.01f, "walking moves the gun a few millimetres, got " + walking);
    }

    static float Sideways(float metresPerSecond)
    {
        GunMotion motion = new GunMotion();
        float furthest = 0f;
        for (int i = 0; i < 180; i++)
        {
            motion.Advance(1f / 60f, new GunMotion.Frame { moveForward = metresPerSecond / 60f });
            furthest = Math.Max(furthest, Math.Abs(motion.Right));
        }
        return furthest;
    }

    public static void TestGunPointsAtAZombieUnlessTheSightsAreUp()
    {
        Near(-8f, Lean(0f), 0.2f, "held loosely it turns all the way");
        Near(0f, Lean(1f), 0.2f, "the sights stay on the crosshair");
    }

    static float Lean(float steady)
    {
        GunMotion motion = new GunMotion();
        for (int i = 0; i < 90; i++) motion.Advance(1f / 60f, new GunMotion.Frame { leanYaw = -8f, steady = steady });
        return motion.Yaw;
    }

    public static void TestPausedGameLeavesTheGunAlone()
    {
        GunMotion motion = Turn(90f, 0.5f, 60);
        float yaw = motion.Yaw;
        motion.Advance(0f, new GunMotion.Frame { turnYaw = 5f });
        Assert.Equal(yaw, motion.Yaw, "no time, no motion");
    }
}

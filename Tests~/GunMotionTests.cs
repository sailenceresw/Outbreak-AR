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
        // the hand keeps drifting, so rest is where a gun that never turned would be by now
        Near(Turn(0f, 3f, 60).Yaw, motion.Yaw, 0.05f, "then only the hand's own drift");
    }

    public static void TestSlowCameraDoesNotShakeTheGun()
    {
        // 30 camera frames under 60 game frames
        float low = float.MaxValue, high = float.MinValue;
        GunMotion motion = Turn(120f, 1f, 60, 2);
        GunMotion idle = Turn(0f, 1f, 60);
        Turn(120f, 1f, 60, 2, m =>
        {
            idle.Advance(1f / 60f, default(GunMotion.Frame));
            low = Math.Min(low, m.Yaw - idle.Yaw);
            high = Math.Max(high, m.Yaw - idle.Yaw);
        }, motion);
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

    // where the muzzle is after a shot, without the drift, every thousandth of a second
    static float[] Climb(float weight, float recoil, int milliseconds, int frameRate = 1000)
    {
        GunMotion fired = new GunMotion { Weight = weight }, idle = new GunMotion { Weight = weight };
        fired.Kick(recoil, 0f);
        float[] climb = new float[milliseconds * frameRate / 1000];
        for (int i = 0; i < climb.Length; i++)
        {
            fired.Advance(1f / frameRate, default(GunMotion.Frame));
            idle.Advance(1f / frameRate, default(GunMotion.Frame));
            climb[i] = idle.Pitch - fired.Pitch;
        }
        return climb;
    }

    static int PeakAt(float[] values)
    {
        int peak = 0;
        for (int i = 1; i < values.Length; i++) if (values[i] > values[peak]) peak = i;
        return peak;
    }

    public static void TestTheMuzzleClimbsInsteadOfJumping()
    {
        float[] climb = Climb(1f, 8f, 400);
        int peak = PeakAt(climb);
        Assert.True(climb[4] < 4f, "still on its way up after 5 ms, got " + climb[4]);
        Assert.True(peak >= 15 && peak <= 60, "there within a few frames, so it never feels late: " + peak + " ms");
        Assert.True(climb[peak] > 5f && climb[peak] <= 8f, "most of the gun's recoil, got " + climb[peak]);
    }

    public static void TestTheMuzzleDipsPastLevelAfterAShot()
    {
        float lowest = 0f;
        foreach (float value in Climb(1f, 16f, 800)) lowest = Math.Min(lowest, value);
        Assert.True(lowest < -0.5f && lowest > -3f, "a small dip, got " + lowest);
    }

    public static void TestTheGunIsDrivenBackBeforeTheMuzzleClimbs()
    {
        GunMotion early = new GunMotion();
        early.Kick(16f, 0f);
        early.Advance(0.0085f, default(GunMotion.Frame));
        float back = early.Forward / -(0.012f + 16f * 0.0014f), up = -early.Pitch / 16f;
        Assert.True(back > up + 0.15f, "back " + back + " of the way, up " + up);
    }

    public static void TestAShotFeelsTheSameAtAnyFrameRate()
    {
        // a tenth of a second after the shot
        float at60 = Climb(1f, 16f, 100, 60)[5];
        Near(at60, Climb(1f, 16f, 100, 30)[2], 0.3f, "30 frames a second");
        Near(at60, Climb(1f, 16f, 100, 120)[11], 0.3f, "120 frames a second");
    }

    public static void TestAHeavyGunTrailsFurtherAndSettlesLater()
    {
        float light = Turn(60f, 1.5f, 60).Yaw;
        float heavy = Turn(60f, 1.5f, 60, 1, null, new GunMotion { Weight = 1.9f }).Yaw;
        Assert.True(heavy < light - 0.5f, "sniper at " + heavy + ", pistol at " + light);
        Assert.True(Climb(1.9f, 8f, 150)[149] > Climb(1f, 8f, 150)[149] + 0.2f, "and its muzzle comes down later");
    }

    public static void TestEveryAutomaticGunStaysNearTheCrosshair()
    {
        foreach (WeaponDefinition weapon in Arsenal.All)
        {
            if (!weapon.automatic) continue;
            GunMotion motion = new GunMotion { Weight = weapon.weight };
            float next = 0f;
            for (float time = 0f; time < 4f; time += 1f / 60f)
            {
                // the fastest it can go: rapid fire halves the wait
                if (time >= next) { motion.Kick(weapon.recoilAngle, 1f); next = time + weapon.fireInterval * 0.5f; }
                motion.Advance(1f / 60f, default(GunMotion.Frame));
                Assert.True(-motion.Pitch < weapon.recoilAngle * 1.5f + 1f, weapon.name + " climbed to " + -motion.Pitch);
                Assert.True(motion.Yaw < weapon.recoilAngle * 0.4f + 1f, weapon.name + " swung to " + motion.Yaw);
            }
        }
    }

    public static void TestAGunHeldStillDriftsALittle()
    {
        float furthest = 0f, steadiest = 0f;
        GunMotion loose = new GunMotion(), braced = new GunMotion();
        for (int i = 0; i < 1200; i++)
        {
            loose.Advance(1f / 60f, default(GunMotion.Frame));
            braced.Advance(1f / 60f, new GunMotion.Frame { steady = 1f });
            furthest = Math.Max(furthest, Math.Abs(loose.Yaw));
            steadiest = Math.Max(steadiest, Math.Abs(braced.Yaw));
        }
        Assert.True(furthest > 0.15f && furthest <= 0.36f, "enough to look alive, got " + furthest);
        Assert.True(steadiest < 0.1f, "but the sights hold still, got " + steadiest);
    }
}

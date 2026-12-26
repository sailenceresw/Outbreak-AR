using System;

// Who stands with the player, where they stand, and what they call out.
public static class PartnerTests
{
    public static void TestTheDoorDecidesWhoIsThere()
    {
        Assert.True(PartnerMind.Who(0, true, 20) == null, "nobody has knocked yet");
        Assert.Equal(PartnerMind.Kamala, PartnerMind.Who(1, true, 20), "you let her in");
        Assert.True(PartnerMind.Who(1, false, 20) == null, "you didn't");
        Assert.Equal(PartnerMind.Kamala, PartnerMind.Who(8, true, 20), "her last night");
        Assert.True(PartnerMind.Who(9, true, 20) == null, "she left a note");
        Assert.True(PartnerMind.Who(19, true, 20) == null, "Suraj is still ill");
        Assert.Equal(PartnerMind.Suraj, PartnerMind.Who(20, false, 20), "cured, whoever you let in");
    }

    public static void TestTheyKeepOutOfTheLineOfFire()
    {
        for (float facing = 0f; facing < 360f; facing += 30f)
        {
            Assert.True(PartnerMind.PickSpot(facing, 32f, -1f, (a, d) => true, out float angle, out float distance), "somewhere");
            float off = angle - facing;
            Assert.True(off < 0f && off > -32f && !PartnerMind.ShouldMove(off, distance), "in view, on their own side: " + off);
        }
        Assert.True(PartnerMind.ShouldMove(3f, 2f) && PartnerMind.ShouldMove(25f, 5f) && !PartnerMind.ShouldMove(25f, 2f), "in the way, left behind, fine");
    }

    public static void TestASmallRoomKeepsThemPut()
    {
        Assert.True(!PartnerMind.PickSpot(0f, 32f, 1f, (a, d) => false, out _, out _), "nowhere to stand");
        Assert.True(PartnerMind.PickSpot(0f, 32f, 1f, (a, d) => a < 0f, out float angle, out _) && angle < 0f, "the other side, then");
    }

    public static void TestWarningsNameTheRightPlace()
    {
        Assert.True(PartnerMind.Warning(PartnerMind.Kamala, 60f, null, 0).StartsWith("On your right"), "right");
        Assert.True(PartnerMind.Warning(PartnerMind.Suraj, -60f, null, 1).StartsWith("On your left"), "left");
        Assert.True(PartnerMind.Warning(PartnerMind.Suraj, -170f, null, 1).StartsWith("Behind you"), "behind");
        Assert.True(PartnerMind.Warning(PartnerMind.Kamala, 60f, "BED", 0).StartsWith("By the bed"), "by the player's own bed");
    }
}

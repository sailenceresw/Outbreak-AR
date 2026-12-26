using UnityEngine;

// The crosshair under a thumb: how far it goes, and how it finds its way back.
public static class ThumbAimTests
{
    const float Frame = 1f / 60f;

    public static void TestThumbAimStaysOnScreenAndComesBack()
    {
        var aim = new ThumbAim();
        aim.Slide(5f, -5f);
        for (int i = 0; i < 60; i++) aim.Tick(Frame, true, 0f);
        Assert.True(aim.Side > 0.6f && aim.Side <= ThumbAim.MostSide && aim.Up >= -ThumbAim.MostUp, "at the edge: " + aim.Side);
        for (int i = 0; i < 60; i++) aim.Tick(Frame, false, 0f);
        Assert.True(aim.Side > 0.6f, "it waits a moment for the thumb");
        for (int i = 0; i < 180; i++) aim.Tick(Frame, false, 0f);
        Assert.True(aim.Side < 0.02f && aim.Up > -0.02f, "back in the middle: " + aim.Side);
    }

    public static void TestATapPointsStraightThere()
    {
        var aim = new ThumbAim();
        Assert.True(aim.PointAt(0.3f, -0.2f) && aim.Side == 0.3f && aim.Up == -0.2f, "where the finger landed");
        Assert.True(!aim.PointAt(0.95f, 0f), "too near the edge to point at");
    }

    public static void TestTurningThePhoneTakesTheSlideBack()
    {
        var aim = new ThumbAim();
        aim.PointAt(0.5f, 0f);
        // thirty degrees of turn with the thumb still down
        for (int i = 0; i < 30; i++) aim.Tick(Frame, true, 1f);
        Assert.True(aim.Side > 0.05f && aim.Side < 0.25f, "partly back: " + aim.Side);
    }
}

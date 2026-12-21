using UnityEngine;
using UnityEngine.UI;

// The game is played sideways, held in two hands. Every canvas is 800 units tall, which makes it about
// 1778 wide on a long phone and less on a squarer one, so menus place things by fractions of the width.
public static class ScreenLayout
{
    public const float Width = 1778f, Height = 800f;
    // clear of the camera hole and the rounded corners, which are on the short sides now
    public const float SideMargin = 60f;

    public static void Apply(CanvasScaler scaler)
    {
        if (scaler == null) return;
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.referenceResolution = new Vector2(Width, Height);
        scaler.matchWidthOrHeight = 1f;
    }
}

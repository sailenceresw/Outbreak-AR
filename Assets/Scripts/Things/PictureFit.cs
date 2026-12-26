using System;

// The camera's picture fills the screen and is cut off where it doesn't fit; the model sees a strip from the middle
// of it. This finds the strip, and where on the screen a point in it is. No Unity types, so it's tested without it.
public struct PictureFit
{
    public int left, top, width, height;
    int pictureWidth, pictureHeight;

    // the largest strip of the model's shape, from the middle of the picture
    public PictureFit(int pictureWidth, int pictureHeight, int modelWidth, int modelHeight)
    {
        this.pictureWidth = pictureWidth;
        this.pictureHeight = pictureHeight;
        width = Math.Min(pictureWidth, pictureHeight * modelWidth / modelHeight);
        height = Math.Min(pictureHeight, pictureWidth * modelHeight / modelWidth);
        left = (pictureWidth - width) / 2;
        top = (pictureHeight - height) / 2;
    }

    // from 0 to 1 of the strip, counted from its top left, to pixels of the screen, counted from its bottom left
    public void ToScreen(float x, float y, float screenWidth, float screenHeight, out float screenX, out float screenY)
    {
        float scale = Math.Max(screenWidth / pictureWidth, screenHeight / pictureHeight);
        screenX = ((left + (x * width) - (pictureWidth / 2f)) * scale) + (screenWidth / 2f);
        screenY = (screenHeight / 2f) - ((top + (y * height) - (pictureHeight / 2f)) * scale);
    }
}

using UnityEngine;

// The pattern the rot eats through, made once when the room is first drawn: patches that hold out for longer or
// shorter (red) and thin branching veins (green). It repeats without a seam.
public static class RotNoise
{
    const int Size = 128;
    static Texture2D texture;

    public static Texture2D Texture()
    {
        if (texture != null) return texture;
        texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, name = "RotNoise" };
        Color32[] pixels = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float u = (float)x / Size, v = (float)y / Size;
                float patches = (Value(u, v, 5, 11) * 0.55f) + (Value(u, v, 11, 23) * 0.3f) + (Value(u, v, 23, 37) * 0.15f);
                // a vein runs where two layers cross their middle
                float bent = Value(u, v, 6, 53) + ((Value(u, v, 17, 71) - 0.5f) * 0.35f);
                float vein = Mathf.Max(1f - (Mathf.Abs(bent - 0.5f) * 9f), 0.85f - (Mathf.Abs(Value(u, v, 13, 89) - 0.5f) * 8f));
                pixels[(y * Size) + x] = new Color32(Level((patches - 0.2f) / 0.6f), Level(vein), 0, 255);
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return texture;
    }

    static byte Level(float value) => (byte)(Mathf.Clamp01(value) * 255f);

    // smooth noise with so many bumps across, the same at both edges
    static float Value(float u, float v, int bumps, int seed)
    {
        float x = u * bumps, y = v * bumps;
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float fx = Mathf.SmoothStep(0f, 1f, x - ix), fy = Mathf.SmoothStep(0f, 1f, y - iy);
        return Mathf.Lerp(Mathf.Lerp(Dot(ix, iy, bumps, seed), Dot(ix + 1, iy, bumps, seed), fx),
            Mathf.Lerp(Dot(ix, iy + 1, bumps, seed), Dot(ix + 1, iy + 1, bumps, seed), fx), fy);
    }

    static float Dot(int x, int y, int bumps, int seed)
    {
        unchecked
        {
            uint h = (uint)(((x % bumps) * 374761393) + ((y % bumps) * 668265263) + (seed * 1274126177));
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }
    }
}

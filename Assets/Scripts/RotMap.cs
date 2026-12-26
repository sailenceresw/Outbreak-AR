using System;

// How far the outbreak has crept over the real room, as a grid of small squares seen from above: 0 clean, 1 rotten.
// It breaks out under the player and spreads from square to square, fast over what the phone has measured and slowly
// over the rest, so walking and looking around is what turns the world. The grid follows the player for as far as
// they walk: squares left far behind are used again for the ones ahead. No Unity types, so it's tested without it.
public class RotMap
{
    public const int Size = 96;
    // metres across one square, and across the whole grid before it repeats
    public const float Cell = 0.2f;
    public const float Width = Size * Cell;
    // nothing drawn reaches further from the player than this; the squares beyond are free to be used again
    const float Window = Width / 2f - Cell;

    // a square passes the rot on at this much, and gains this much a second: about a metre a second when measured
    const float PassesOn = 0.3f, KnownRate = 1.5f, UnknownRate = 0.35f;

    readonly float[] rot = new float[Size * Size], next = new float[Size * Size];
    readonly bool[] known = new bool[Size * Size];
    // which square of the world each square of the grid stands for now
    readonly int[] worldX = new int[Size * Size], worldZ = new int[Size * Size];
    readonly float[] pace = new float[Size * Size];

    // one byte a square, ready for a texture
    public readonly byte[] Pixels = new byte[Size * Size];

    public RotMap()
    {
        // every square has its own pace, so the edge comes on in fingers and not in a circle
        var random = new Random(7);
        for (int i = 0; i < pace.Length; i++) pace[i] = 0.55f + ((float)random.NextDouble() * 0.9f);
    }

    public void Clear()
    {
        Array.Clear(rot, 0, rot.Length);
        Array.Clear(known, 0, known.Length);
        Array.Clear(Pixels, 0, Pixels.Length);
    }

    // everything rotten at once, for pictures
    public void Fill()
    {
        for (int i = 0; i < rot.Length; i++)
        {
            rot[i] = 1f;
            Pixels[i] = 255;
        }
    }

    static int Square(float metres) => (int)Math.Floor(metres / Cell);
    static int Wrap(int square) => ((square % Size) + Size) % Size;

    // the grid square for a square of the world; wiped first if it last stood for somewhere else
    int At(int x, int z)
    {
        int i = (Wrap(z) * Size) + Wrap(x);
        if (worldX[i] == x && worldZ[i] == z) return i;
        worldX[i] = x;
        worldZ[i] = z;
        rot[i] = 0f;
        known[i] = false;
        return i;
    }

    // it breaks out here
    public void Start(float x, float z)
    {
        int i = At(Square(x), Square(z));
        known[i] = true;
        rot[i] = Math.Max(rot[i], PassesOn);
    }

    // the phone has seen the ground from one point to another
    public void See(float fromX, float fromZ, float toX, float toZ)
    {
        float dx = toX - fromX, dz = toZ - fromZ;
        float length = Math.Min((float)Math.Sqrt((dx * dx) + (dz * dz)), Window);
        if (length <= 0f) return;
        float full = (float)Math.Sqrt((dx * dx) + (dz * dz));
        int steps = (int)(length / Cell) + 1;
        for (int s = 0; s <= steps; s++)
        {
            float d = length * s / steps / full;
            int x = Square(fromX + (dx * d)), z = Square(fromZ + (dz * d));
            // a ray is thin; the squares beside it were in the picture too
            for (int oz = -1; oz <= 1; oz++) for (int ox = -1; ox <= 1; ox++) known[At(x + ox, z + oz)] = true;
        }
    }

    // 0 to 1 at a point, for things that wait for the rot to reach them
    public float Value(float x, float z)
    {
        int sx = Square(x), sz = Square(z), i = (Wrap(sz) * Size) + Wrap(sx);
        return worldX[i] == sx && worldZ[i] == sz ? rot[i] : 0f;
    }

    // how much of the ground around the player has gone, 0 to 1
    public float Around(float x, float z, int squares = 7)
    {
        float sum = 0f;
        int cx = Square(x), cz = Square(z), count = 0;
        for (int oz = -squares; oz <= squares; oz++)
        {
            for (int ox = -squares; ox <= squares; ox++, count++) sum += Value((cx + ox + 0.5f) * Cell, (cz + oz + 0.5f) * Cell);
        }
        return sum / count;
    }

    // it keeps breaking out at the player's feet, so nobody can outrun it
    public void Tick(float seconds, float playerX, float playerZ)
    {
        Start(playerX, playerZ);
        int cx = Square(playerX), cz = Square(playerZ), reach = (int)(Window / Cell);
        for (int z = cz - reach; z <= cz + reach; z++) for (int x = cx - reach; x <= cx + reach; x++) At(x, z);
        for (int z = cz - reach; z <= cz + reach; z++)
        {
            for (int x = cx - reach; x <= cx + reach; x++)
            {
                int i = (Wrap(z) * Size) + Wrap(x);
                float here = rot[i];
                next[i] = here;
                if (here >= 1f) continue;
                bool caught = here >= PassesOn || Rotten(x - 1, z) || Rotten(x + 1, z) || Rotten(x, z - 1) || Rotten(x, z + 1);
                if (caught) next[i] = Math.Min(here + ((known[i] ? KnownRate : UnknownRate) * pace[i] * seconds), 1f);
            }
        }
        for (int z = cz - reach; z <= cz + reach; z++)
        {
            for (int x = cx - reach; x <= cx + reach; x++)
            {
                int i = (Wrap(z) * Size) + Wrap(x);
                rot[i] = next[i];
                Pixels[i] = (byte)(rot[i] * 255f);
            }
        }
    }

    bool Rotten(int x, int z)
    {
        int i = (Wrap(z) * Size) + Wrap(x);
        return worldX[i] == x && worldZ[i] == z && rot[i] >= PassesOn;
    }
}

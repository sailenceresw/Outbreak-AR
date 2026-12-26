using System;

// Moves the ring of wall distances RoomScan keeps to a new middle, so the ruins go on round the next room when the
// player walks out of this one. Directions are clockwise from +Z, as RoomScan counts them. Tested without Unity.
public static class WallRing
{
    const float Nearest = 0.45f, Furthest = 7f;
    // further than this from the middle, or this far past a wall, is somewhere else
    const float Walked = 3.5f, PastWall = 0.4f;
    // two neighbouring directions are one wall when their ends are this close
    const float OneWall = 1.2f;
    const int Steps = 10;

    static double Yaw(int bin, int bins) => (bin + 0.5) * 2.0 * Math.PI / bins;

    static int BinOf(double x, double z, int bins)
    {
        double turn = Math.Atan2(x, z) / (2.0 * Math.PI);
        int bin = (int)Math.Floor((turn - Math.Floor(turn)) * bins);
        return Math.Min(bin, bins - 1);
    }

    // x and z: metres from the ring's middle to the player
    public static bool HasLeft(float[] ring, float x, float z)
    {
        double away = Math.Sqrt((x * x) + (z * z));
        if (away > Walked) return true;
        float wall = ring[BinOf(x, z, ring.Length)];
        return wall > 0f && away > wall + PastWall;
    }

    // the same walls seen from x, z metres away; the nearest one in each direction, -1 where there is none
    public static void Move(float[] from, float x, float z, float[] to)
    {
        int bins = from.Length;
        for (int i = 0; i < bins; i++) to[i] = -1f;
        for (int i = 0; i < bins; i++)
        {
            int after = (i + 1) % bins;
            if (from[i] <= 0f) continue;
            double ax = Math.Sin(Yaw(i, bins)) * from[i], az = Math.Cos(Yaw(i, bins)) * from[i];
            double bx = ax, bz = az;
            if (from[after] > 0f)
            {
                double ex = Math.Sin(Yaw(after, bins)) * from[after], ez = Math.Cos(Yaw(after, bins)) * from[after];
                if (Math.Sqrt(((ex - ax) * (ex - ax)) + ((ez - az) * (ez - az))) < OneWall)
                {
                    bx = ex;
                    bz = ez;
                }
            }
            for (int s = 0; s < Steps; s++)
            {
                double px = ax + ((bx - ax) * s / Steps) - x, pz = az + ((bz - az) * s / Steps) - z;
                double d = Math.Sqrt((px * px) + (pz * pz));
                if (d < Nearest || d > Furthest) continue;
                int bin = BinOf(px, pz, bins);
                if (to[bin] < 0f || d < to[bin]) to[bin] = (float)d;
            }
        }
    }
}

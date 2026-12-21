namespace Paker.Core;

/// <summary>Brand orange, antialiased success mark on a transparent background.</summary>
public static class LanSuccessMark
{
    // Curved contour sampled in a 64x64 coordinate space; a small rounded cuff
    // is separated from the hand so the silhouette remains readable at small sizes.
    private static readonly (double X, double Y)[] Hand = { (20,31),(21,28),(26,26),(30,19),(33,10),(34,6),(36,4),(40,4),(43,6),(45,10),(45,14),(44,18),(41,25),(53,25),(57,26),(60,29),(61,33),(60,37),(57,49),(55,53),(51,56),(47,57),(29,57),(24,55),(20,51) };

    private static bool Inside(double px, double py)
    {
        // Rounded rectangular cuff (radius 2.5).
        double dx = Math.Max(Math.Abs(px - 10) - 3.5, 0);
        double dy = Math.Max(Math.Abs(py - 43) - 11.5, 0);
        if (dx * dx + dy * dy <= 6.25) return true;
        bool inside = false;
        for (int i = 0, j = Hand.Length - 1; i < Hand.Length; j = i++)
        {
            var a = Hand[i]; var b = Hand[j];
            if ((a.Y > py) != (b.Y > py) && px < (b.X - a.X) * (py - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
        }
        return inside;
    }

    public static int[] Render(int size)
    {
        if (size is < 32 or > 512) throw new ArgumentOutOfRangeException(nameof(size));
        var pixels = new int[size * size];
        // Supersampling removes jagged edges without platform-specific graphics APIs.
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
        {
            int coverage = 0;
            for (int sy = 0; sy < 4; sy++) for (int sx = 0; sx < 4; sx++)
                if (Inside((x + (sx + .5) / 4) * 64 / size, (y + (sy + .5) / 4) * 64 / size)) coverage++;
            if (coverage == 0) continue;
            double t = (y + .5) / size;
            int r = (int)(255 - 38 * t), g = (int)(167 - 66 * t), b = (int)(64 - 40 * t);
            pixels[y * size + x] = ((coverage * 255 / 16) << 24) | (r << 16) | (g << 8) | b;
        }
        return pixels;
    }
}

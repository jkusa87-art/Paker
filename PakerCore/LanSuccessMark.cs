namespace Paker.Core;

/// <summary>Theme-independent green success mark; transparent background and no emoji renderer dependency.</summary>
public static class LanSuccessMark
{
    private static readonly (double X, double Y)[] Hand = { (20,29),(26,26),(30,17),(33,6),(37,4),(42,6),(44,11),(44,15),(40,25),(54,25),(59,27),(61,31),(61,35),(57,50),(54,55),(49,58),(27,58),(20,53) };
    public static int[] Render(int size)
    {
        if (size is < 32 or > 512) throw new ArgumentOutOfRangeException(nameof(size));
        var pixels = new int[size * size];
        int green = unchecked((int)0xff2e8b57);
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
        {
            double px = (x + .5) * 64 / size, py = (y + .5) * 64 / size;
            bool inside = px >= 4 && px <= 15 && py >= 29 && py <= 58;
            if (!inside)
            {
                for (int i = 0, j = Hand.Length - 1; i < Hand.Length; j = i++)
                {
                    var a = Hand[i]; var b = Hand[j];
                    if ((a.Y > py) != (b.Y > py) && px < (b.X - a.X) * (py - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
                }
            }
            if (inside) pixels[y * size + x] = green;
        }
        return pixels;
    }
}

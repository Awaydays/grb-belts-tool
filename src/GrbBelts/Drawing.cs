using GrbBelts.Formats;
using static GrbBelts.Formats.Bin;

namespace GrbBelts;

/// <summary>The picture of a belt without one of its own, in the style of the game's own empty places: a thin white outline with faint slanted lines in it. The game has such a
/// picture for every kind of gear but belts, so this one is drawn here, from the shapes below; the record around it is the player's own (the vests' picture).</summary>
internal static class Drawing
{
    public const int Size = 128;
    const byte Line = 98, Hatch = 30;       // how solid the game's outline and its slanted lines are

    /// <summary>The ring of the belt, seen from the front and a little from above, with a pouch at each side and a buckle; from back to front, each covers what is behind it.</summary>
    static List<(double X, double Y)[]> Shapes()
    {
        // an arc of the ring, from one angle to another: 0 at the right, 90 in front
        static IEnumerable<(double, double)> Arc(double y, double from, double to) => Enumerable.Range(0, 49).Select(i => (from + (to - from) * i / 48) * Math.PI / 180).Select(a => (64 + 54 * Math.Cos(a), y + 19 * Math.Sin(a)));
        static (double, double)[] Box(double x, double y, double w, double h, double r, double lean = 0) =>
            [.. new[] { (x + w - r, y + r, -90), (x + w - r, y + h - r, 0), (x + r, y + h - r, 90), (x + r, y + r, 180) }.SelectMany(c => Enumerable.Range(0, 7).Select(i => (c.Item3 + 15 * i) * Math.PI / 180).Select(a => (X: c.Item1 + r * Math.Cos(a), Y: c.Item2 + r * Math.Sin(a)))).Select(p => (p.X, p.Y + lean * (p.X - x)))];
        return
        [
            [.. Arc(50, 180, 360), .. Arc(66, 360, 180)],                       // the back of the ring, seen through it
            [.. Arc(50, 0, 180), .. Arc(66, 180, 0)],                           // its front
            Box(23, 54, 19, 31, 3, 0.22), Box(22, 53, 21, 10, 2, 0.22),         // a pouch at each side, and its flap
            Box(86, 58, 19, 31, 3, -0.22), Box(85, 57, 21, 10, 2, -0.22),
            Box(53, 66, 22, 21, 3), Box(58, 71, 12, 11, 2),                     // the buckle
        ];
    }

    /// <summary>How solid each pixel is, the top row first.</summary>
    internal static byte[] Alpha()
    {
        var shapes = Shapes(); var y = new byte[Size * Size];
        for (int i = 0; i < y.Length; i++)
        {
            double px = i % Size + 0.5, py = i / Size + 0.5, a = 0;
            foreach (var s in shapes)
            {
                bool inside = false; double near = double.MaxValue;
                for (int k = 0, j = s.Length - 1; k < s.Length; j = k++)
                {
                    var ((x0, y0), (x1, y1)) = (s[j], s[k]); double dx = x1 - x0, dy = y1 - y0, t = dx * dx + dy * dy is > 0 and var n ? Math.Clamp(((px - x0) * dx + (py - y0) * dy) / n, 0, 1) : 0;
                    near = Math.Min(near, Math.Sqrt(Math.Pow(px - x0 - t * dx, 2) + Math.Pow(py - y0 - t * dy, 2)));
                    if (y0 > py != y1 > py && px < dx * (py - y0) / dy + x0) inside = !inside;
                }
                if (inside) a = Hatch * Math.Clamp(1.2 - Math.Abs((px + py) % 5 - 2.5), 0, 1);
                a = Math.Max(a, Line * Math.Clamp(1.4 - near, 0, 1));
            }
            y[i] = (byte)a;
        }
        return y;
    }

    /// <summary>The pixels as the game's picture has them: BC3, white throughout, the bottom row first.</summary>
    internal static byte[] Pixels()
    {
        var alpha = Alpha(); var o = new byte[Size * Size];
        for (int b = 0; b < o.Length / 16; b++)
        {
            int bx = b % (Size / 4) * 4, by = b / (Size / 4) * 4; var block = Enumerable.Range(0, 16).Select(i => alpha[(Size - 1 - by - i / 4) * Size + bx + i % 4]).ToArray();
            byte high = block.Max(), low = block.Min(); ulong bits = 0;
            // the higher value first: six more between the two, from the high to the low, under the numbers 2 to 7
            if (high > low) for (int i = 0; i < 16; i++) bits |= (ulong)((int)Math.Round((high - block[i]) * 7.0 / (high - low)) switch { 0 => 0, 7 => 1, var k => k + 1 }) << 3 * i;
            o[16 * b] = high; o[16 * b + 1] = low; for (int i = 0; i < 6; i++) o[16 * b + 2 + i] = (byte)(bits >> 8 * i);
            for (int i = 8; i < 12; i++) o[16 * b + i] = 0xFF;
        }
        return o;
    }

    /// <summary>The game's empty place for a vest (its record <paramref name="picture"/>) with the belt drawn in it; null when it isn't of the known form: 128 x 128, BC3, one level.</summary>
    public static byte[]? In(byte[] picture)
    {
        int b = TemplateRecord.BodyOf(picture), at = picture.Length - Size * Size;
        if (at < b + 40 || U32(picture, b + 13) != Size || U32(picture, b + 17) != Size || U32(picture, b + 25) != 5 || U32(picture, b + 29) != 1 || U32(picture, at - 4) != Size * Size || U32(picture, at - 8) != Size * Size + 4) return null;
        return [.. picture[..at], .. Pixels()];
    }
}

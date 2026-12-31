using System.Buffers.Binary;
using System.Text;

namespace GrbBelts.Tests;

/// <summary>A text looked up as the game does it: by the layout alone, apart from the program's own reader, which also reads what the game
/// never reaches. The game looks at as many blocks as the package states, takes the last one that begins at or before the ID, and in it the entry with exactly that key.</summary>
public static class GameTexts
{
    /// <param name="r">the package's record</param>
    public static string? Of(byte[] r, uint id)
    {
        var x = r.AsSpan(13 + BitConverter.ToInt32(r, 8) + 41); int one = Half(x, 0), n = Half(x, 2), at = 4 + 4 * n, blocks = Half(x, at), found = -1;
        for (int i = 0; i < blocks && (int)(id - Whole(x, at + 2 + 12 * i)) >= 0; i++) found = i;      // (signed, as the game has it)
        if (found < 0 || id - Whole(x, at + 2 + 12 * found) is var key && key > 0xFFFF) return null;
        int data = (int)Whole(x, at + 6 + 12 * found), index = (int)Whole(x, at + 10 + 12 * found), count = Half(x, index), from = 0, to = Half(x, index + 2);
        if (key > 0)
        {
            int k = 0; while (k < count && Half(x, index + 4 + 4 * k) != key) k++;
            if (k == count) return null;
            from = Half(x, index + 2 + 4 * k); to = Half(x, index + 6 + 4 * k);
        }
        var text = new StringBuilder();
        for (int p = data + from; p < data + to;)
        {
            int t = x[p++];
            if (t == 0xFF) { t = x[p] << 8 | x[p + 1]; p += 2; } else if (t >= one) t = one + (t - one) * 256 + x[p++];
            Spell(x, t + 1, text);
        }
        return text.ToString();
    }

    static void Spell(ReadOnlySpan<byte> x, int entry, StringBuilder to)
    {
        int a = Half(x, 4 + 4 * entry), b = Half(x, 6 + 4 * entry);
        if (b == 0) to.Append((char)a); else { Spell(x, b, to); Spell(x, a, to); }
    }

    static int Half(ReadOnlySpan<byte> x, int at) => BinaryPrimitives.ReadUInt16BigEndian(x[at..]);
    static uint Whole(ReadOnlySpan<byte> x, int at) => BinaryPrimitives.ReadUInt32BigEndian(x[at..]);
}

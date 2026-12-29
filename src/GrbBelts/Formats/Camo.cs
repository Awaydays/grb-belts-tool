using System.Text;
using static GrbBelts.Formats.Bin;

namespace GrbBelts.Formats;

/// <summary>The colour pattern record (0x65594AE5, DBContainer): [type][len][name][0][u64 own ID][u32 type][u8 1][u32 0x1E][u32 n][n ASCII: the inner
/// string][u8 0][u8 0][u64 UI config] … [handle][0][0xB332698E][u32 pattern key][4 x 0][u8 last].</summary>
public static class Camo
{
    public const uint PatternType = 0x65594AE5;

    public sealed record Pattern(string Name, uint Key, int KeyOff, string Inner, int InnerLenOff);

    /// <summary>Parses a pattern record; null when it is not of the known layout.</summary>
    public static Pattern? ParsePattern(byte[] x)
    {
        if (x.Length < 13 || U32(x, 0) != PatternType) return null;
        int body = TemplateRecord.BodyOf(x);
        if (body + 31 > x.Length || U32(x, body + 8) != PatternType || x[body + 12] != 1 || U32(x, body + 13) != 0x1E) return null;
        int n = (int)U32(x, body + 17);
        int ui = body + 21 + n + 2;
        if (n < 0 || n > 512 || ui + 8 > x.Length || x[body + 21 + n] != 0 || x[body + 22 + n] != 0) return null;
        var km = TemplateRecord.Occurrences32(x, TemplateRecord.KeyMarker);
        if (km.Count != 1 || km[0] + 8 > x.Length) return null;
        return new Pattern(TemplateRecord.NameOf(x), U32(x, km[0] + 4), km[0] + 4, Encoding.ASCII.GetString(x, body + 21, n), body + 17);
    }

    /// <summary>A pattern record's clone: the stem (the part of its name its inner string starts with too) replaced in both, its own ID and its key replaced;
    /// every other byte the template's.</summary>
    public static byte[] ClonePattern(byte[] t, string oldStem, string newStem, ulong newId, uint newKey)
    {
        var p = ParsePattern(t) ?? throw new InvalidDataException("the pattern record is not of the known layout");
        if (!p.Inner.StartsWith(oldStem, StringComparison.Ordinal) || !p.Name.StartsWith(oldStem, StringComparison.Ordinal))
            throw new InvalidDataException($"the pattern record's name '{p.Name}' or inner string '{p.Inner}' does not start with '{oldStem}'");
        var y = TemplateRecord.Rename(t, newStem + p.Name[oldStem.Length..]);
        var q = ParsePattern(y)!;
        int s = q.InnerLenOff + 4;
        var ib = Encoding.ASCII.GetBytes(newStem + p.Inner[oldStem.Length..]);
        byte[] z = [.. y.AsSpan(0, s), .. ib, .. y.AsSpan(s + q.Inner.Length)];
        W32(z, q.InnerLenOff, (uint)ib.Length);
        var r = ParsePattern(z) ?? throw new InvalidDataException("the cloned pattern record does not re-parse");
        W64(z, TemplateRecord.BodyOf(z), newId); W32(z, r.KeyOff, newKey);
        return TemplateRecord.SetLen(z);
    }
}

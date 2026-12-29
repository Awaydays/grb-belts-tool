using static GrbBelts.Formats.Bin;

namespace GrbBelts.Formats;

/// <summary>The game's record that an item belongs to the player (DBUnlockable) and the one with its name and picture (DBUnlockableUIConfig). The menu keeps by the
/// first whether an item has been looked at: without one its "new" mark comes back at every start.</summary>
public static class Unlock
{
    public const uint Type = 0xAB6971F0, UiType = 0x56EBA648;
    internal const uint StringMarker = 0x81A7045D;

    public sealed record Record(ulong Id, bool Owned, ulong Ui, ulong Category, ulong Target);

    /// <summary>Null when it is not of the known layout.</summary>
    public static Record? Parse(byte[] x)
    {
        if (x.Length < 13 || U32(x, 0) != Type) return null;
        int b = TemplateRecord.BodyOf(x);
        if (b + 53 + 16 != x.Length || U32(x, b + 8) != Type || x[b + 12] != 1 || x[b + 13] > 1 || x[b + 24] != 0 || x.AsSpan(b + 33, 10).IndexOfAnyExcept((byte)0) >= 0) return null;
        return new Record(U64(x, b), x[b + 13] == 1, U64(x, b + 16), U64(x, b + 25), U64(x, b + 45));
    }

    /// <summary>An owned one copied for another item: its name, ID, UI record and target replaced, the category kept.</summary>
    public static byte[] Copy(byte[] owned, string name, ulong id, ulong ui, ulong target)
    {
        if (Parse(owned) is not { Owned: true }) throw new InvalidDataException("the unlock record to copy is not an owned one of the known form");
        var y = TemplateRecord.Rename(owned, name); int b = TemplateRecord.BodyOf(y);
        W64(y, b, id); W64(y, b + 16, ui); W64(y, b + 45, target);
        return y;
    }

    /// <summary>A group of unlocks (DBUnlockableGroup): the game keeps each colour of its gear in one, and a colour in none is marked "new" after every start.</summary>
    public const uint GroupType = 0x3D4369E8;

    /// <summary>A group's members; null when it is not of the known layout.</summary>
    public static List<ulong>? Members(byte[] x)
    {
        if (x.Length < 13 || U32(x, 0) != GroupType) return null;
        int b = TemplateRecord.BodyOf(x);
        if (b + 48 > x.Length || U32(x, b + 8) != GroupType || x[b + 12] != 1 || x[b + 13] > 1 || U32(x, b + 44) is var n && b + 48 + 9L * n + 16 != x.Length) return null;
        return Enumerable.Range(0, (int)n).Select(i => U64(x, b + 49 + 9 * i)).ToList();
    }

    /// <summary>A group copied as one that is the player's from the start, with this one member; its picture and category are kept.</summary>
    public static byte[] CopyGroup(byte[] group, string name, ulong id, ulong member)
    {
        if (Members(group) is not { } l) throw new InvalidDataException("the group of unlocks to copy is not of the known form");
        var y = TemplateRecord.Rename(group, name); int b = TemplateRecord.BodyOf(y);
        y = TemplateRecord.SetLen([.. y[..(b + 48)], 0, .. BitConverter.GetBytes(member), .. y[(b + 48 + 9 * l.Count)..]]);
        W64(y, b, id); y[b + 13] = 1; y[b + 42] = y[b + 43] = 0; W32(y, b + 44, 1);
        return y;
    }

    /// <summary>Where the name string's marker and the picture are; null when it is not of the known layout.</summary>
    static (int Text, int Picture)? Places(byte[] x)
    {
        if (x.Length < 13 || U32(x, 0) != UiType) return null;
        int b = TemplateRecord.BodyOf(x);
        if (b + 12 > x.Length || U32(x, b + 8) != UiType) return null;
        int o = -1;
        for (int k = b + 12; k + 12 <= x.Length; k++) if (U32(x, k) == StringMarker) { o = k; break; }
        if (o < 0 || U32(x, o + 8) > 256) return null;
        int at = o + 12 + 2 * (int)U32(x, o + 8) + 3;
        return at + 8 > x.Length || x.AsSpan(at - 3, 3).IndexOfAnyExcept((byte)0) >= 0 ? null : (o, at);
    }

    public static bool IsUi(byte[] x) => Places(x) is not null;

    /// <summary>A UI record copied: its name, ID, text and picture replaced.</summary>
    public static byte[] CopyUi(byte[] ui, string name, ulong id, uint text, ulong picture)
    {
        if (!IsUi(ui)) throw new InvalidDataException("the unlock record's name and picture are not of the known form");
        var y = TemplateRecord.Rename(ui, name); var (t, p) = Places(y)!.Value;
        W64(y, TemplateRecord.BodyOf(y), id); W32(y, t + 4, text); W64(y, p, picture);
        return y;
    }
}

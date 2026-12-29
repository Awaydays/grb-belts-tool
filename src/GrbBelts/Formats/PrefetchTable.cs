using System.Buffers.Binary;

namespace GrbBelts.Formats;

/// <summary>The prefetch table of a forge (entry 0x91): per entry ID a list of what the game loads with it. Written in the game's layout, read more
/// freely, since mod tools write it otherwise: rows in any order and lists anywhere in the pool; every list must
/// read exactly, and is kept byte for byte.
/// <para>Table: u32 rows, rows x (u64 ID, i32 length, i32 position), u32 pool length, pool. List: i16 conditions, each a u16 count and 9-byte terms; i16 items,
/// each u64 target, u8 mode, i16 references, u16 each.</para></summary>
public sealed class PrefetchTable
{
    public SortedDictionary<ulong, byte[]> Rows = [];

    public PrefetchTable Clone() => new() { Rows = new(Rows) };

    /// <summary>The same lists, whatever the order of a list's items: mod tools sort them by ID when they rebuild a forge.</summary>
    public static bool Same(PrefetchTable a, PrefetchTable b) => a.Rows.Count == b.Rows.Count && a.Rows.All(r => b.Rows.TryGetValue(r.Key, out var o) && SameList(o, r.Value));

    /// <summary>The same lists to the byte.</summary>
    public static bool Exact(PrefetchTable a, PrefetchTable b) => a.Rows.Count == b.Rows.Count && a.Rows.All(r => b.Rows.TryGetValue(r.Key, out var o) && o.AsSpan().SequenceEqual(r.Value));

    static bool SameList(byte[] a, byte[] b)
    {
        if (a.AsSpan().SequenceEqual(b)) return true;
        if (a.Length != b.Length) return false;
        var x = Items(a, out int i); var y = Items(b, out int j);
        static IEnumerable<string> Sorted(List<(ulong Target, byte[] Item)> l) => l.Select(q => Convert.ToHexString(q.Item)).Order(StringComparer.Ordinal);
        return i == j && a.AsSpan(0, i + 2).SequenceEqual(b.AsSpan(0, j + 2)) && Sorted(x).SequenceEqual(Sorted(y));
    }

    public static PrefetchTable FromPayload(ReadOnlySpan<byte> payload)
    {
        var d = CompressedFileData.DecompressDefault(payload);
        if (d.Length < 8) throw new InvalidDataException("prefetch table: shorter than its header");
        int n = BinaryPrimitives.ReadInt32LittleEndian(d);
        if (n < 1 || 4 + 16L * n + 4 > d.Length) throw new InvalidDataException($"prefetch table: {n} rows do not fit");
        int poolAt = 4 + 16 * n + 4, poolLen = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(poolAt - 4));
        if (poolLen != d.Length - poolAt) throw new InvalidDataException("prefetch table: its pool does not end where the table ends");
        var t = new PrefetchTable();
        for (int i = 0; i < n; i++)
        {
            var r = d.AsSpan(4 + 16 * i, 16);
            ulong id = BinaryPrimitives.ReadUInt64LittleEndian(r);
            int len = BinaryPrimitives.ReadInt32LittleEndian(r[8..]), pos = BinaryPrimitives.ReadInt32LittleEndian(r[12..]);
            if (len < 4 || pos < 0 || (long)pos + len > poolLen) throw new InvalidDataException($"prefetch table: the list of 0x{id:X} lies outside the pool");
            var list = d.AsSpan(poolAt + pos, len).ToArray();
            Items(list);
            if (!t.Rows.TryAdd(id, list)) throw new InvalidDataException($"prefetch table: two rows for 0x{id:X}");
        }
        return t;
    }

    /// <summary>A list's items (target, the item's bytes); throws when it does not read exactly.</summary>
    public static List<(ulong Target, byte[] Item)> Items(byte[] o) => Items(o, out _);

    static List<(ulong Target, byte[] Item)> Items(byte[] o, out int countAt)
    {
        int at = 0;
        int I16()
        {
            if (o.Length - at < 2) throw new InvalidDataException("prefetch list: it ends early");
            int v = BinaryPrimitives.ReadInt16LittleEndian(o.AsSpan(at));
            at += 2;
            return v;
        }
        int nc = I16();
        if (nc < 0) throw new InvalidDataException("prefetch list: a negative count");
        for (int c = 0; c < nc; c++) at += 9 * (I16() & 0x7FFF);
        countAt = at;
        int ni = I16();
        var l = new List<(ulong, byte[])>();
        for (int i = 0; i < ni; i++)
        {
            int start = at;
            at += 9;
            int refs = I16();
            at += 2 * refs;
            if (refs < 0 || at > o.Length) throw new InvalidDataException("prefetch list: an item runs past its end");
            l.Add((BinaryPrimitives.ReadUInt64LittleEndian(o.AsSpan(start)), o[start..at]));
        }
        if (ni < 0 || at != o.Length) throw new InvalidDataException("prefetch list: its length does not match its items");
        return l;
    }

    /// <summary>A plain item: mode 1, no references.</summary>
    public static (ulong Target, byte[] Item) Plain(ulong id) { var item = new byte[11]; BinaryPrimitives.WriteUInt64LittleEndian(item, id); item[8] = 1; return (id, item); }

    /// <summary>The list with these items instead of its own, its conditions kept.</summary>
    public static byte[] With(byte[] list, IReadOnlyCollection<(ulong Target, byte[] Item)> items)
    {
        if (items.Count > short.MaxValue) throw new InvalidDataException("prefetch list: more items than it can hold");
        Items(list, out int at); using var ms = new MemoryStream(); ms.Write(list, 0, at + 2);
        foreach (var i in items) ms.Write(i.Item);
        var y = ms.ToArray(); BinaryPrimitives.WriteInt16LittleEndian(y.AsSpan(at), (short)items.Count);
        return y;
    }

    /// <summary>The list with every target through <paramref name="map"/>: conditions, order, modes and references kept.</summary>
    public static byte[] Mapped(byte[] list, IReadOnlyDictionary<ulong, ulong> map)
    {
        var y = (byte[])list.Clone();
        var items = Items(list, out int at);
        at += 2;
        foreach (var (target, item) in items)
        {
            if (map.TryGetValue(target, out ulong to)) BinaryPrimitives.WriteUInt64LittleEndian(y.AsSpan(at), to);
            at += item.Length;
        }
        return y;
    }

    /// <summary>The forge entry's payload: rows ascending by ID, equal lists stored once in the order rows first use them, wrapped as the game's own table.</summary>
    public byte[] ToPayload()
    {
        var at = new Dictionary<string, int>();
        using var pool = new MemoryStream();
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(Rows.Count);
        foreach (var (id, list) in Rows)
        {
            string k = Convert.ToBase64String(list);
            if (!at.TryGetValue(k, out int pos)) { at[k] = pos = checked((int)pool.Length); pool.Write(list); }
            w.Write(id); w.Write(list.Length); w.Write(pos);
        }
        w.Write((int)pool.Length);
        w.Write(pool.ToArray());
        w.Flush();
        return CompressedFileData.WriteDefaultLzo(ms.ToArray());
    }
}

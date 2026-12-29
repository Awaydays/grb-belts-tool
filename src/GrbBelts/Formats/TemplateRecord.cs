using System.Buffers.Binary;
using System.Text;
using static GrbBelts.Formats.Bin;

namespace GrbBelts.Formats;

/// <summary>A template record: a BuildTable (type 0x22ECBE63) or a template root (0x971A842E).
/// <para>A tree of objects <c>[u32 handle 0xF8nnnnnn][u32 0][u32 class][fields]</c>; the handles are numbered 0, 1, 2, … in write order; the record's u32
/// len = size − 13 − name length. A key list is a <c>0x11BD5345</c> object with a u32 N followed by N key objects <c>[handle][0][0xB332698E][u32 key]</c>.
/// A case is <c>[0x348B28D6: f32, u8, u64][lone key object][key list][u32 M][M elements of 26/25/20/17 B]</c>. The trailer is the last object: a key-list
/// object whose body names the record's own ID, then <c>u16 1</c>, a u32 count and 9-B elements <c>[u8][u64 ID]</c>.</para>
/// <para>Edits are made on the raw bytes (inserted objects carry the masked handle 0xF8EEEEEE), then <see cref="Finish"/> renumbers every handle.</para></summary>
public static class TemplateRecord
{
    public const uint BuildTableType = 0x22ECBE63, TemplateRootType = 0x971A842E;
    public const uint KeyMarker = 0xB332698E, KeyListClass = 0x11BD5345, CaseClass = 0x348B28D6;

    public readonly record struct Handle(int Off, uint N);
    public sealed record KeyList(int Off, List<uint> Keys);
    /// <summary>A case: its lone key, its key list, its elements (slot, ID; 0 for a 20/17-B element), the offsets of its start, its key list and its end.</summary>
    public sealed record CaseEntry(uint Lone, List<uint> Keys, List<(uint Slot, ulong Id)> Elements, int CaseOff, int ListOff, int End);
    public sealed record Trailer(List<ulong> Ids, int CountOff, int End);
    public readonly record struct Edit(int Off, int Rem, byte[] Ins);

    public static int BodyOf(byte[] r)
    {
        if (r.Length < 13) throw new InvalidDataException($"a record of {r.Length} B: shorter than its header");
        uint n = U32(r, 8);
        if (n > r.Length - 13) throw new InvalidDataException($"a record of {r.Length} B whose name says {n} B");
        return 13 + (int)n;
    }

    public static byte[] SetLen(byte[] y) { W32(y, 4, (uint)(y.Length - BodyOf(y))); return y; }

    public static string NameOf(byte[] x) => Encoding.ASCII.GetString(x, 12, BodyOf(x) - 13);

    public static bool IsTemplateType(uint type) => type is BuildTableType or TemplateRootType;

    /// <summary>Every handle-shaped u64 (byte 3 = 0xF8, byte 2 &lt; 0x10, the next u32 = 0), in offset order.</summary>
    public static List<Handle> Handles(byte[] x)
    {
        var l = new List<Handle>();
        for (int o = 0; o + 8 <= x.Length; o++)
            if (x[o + 3] == 0xF8 && x[o + 2] < 0x10 && U32(x, o + 4) == 0 && !TrailerCount(x, o)) l.Add(new Handle(o, U32(x, o) & 0x00FFFFFF));
        return l;
    }

    /// <summary>The handle-shaped bytes at <paramref name="o"/> are the trailer's: its u16 1 and its count of 248 IDs (a handle's top byte) before an
    /// element's 0 byte.</summary>
    static bool TrailerCount(byte[] x, int o) => o >= 34 && x[o - 31] == 0xF8 && U32(x, o - 30) == 0 && U32(x, o - 26) == KeyListClass
        && x[o + 1] == 1 && x[o + 2] == 0 && x.Length - (o + 7 + 9 * 248) is >= 0 and <= 64;

    /// <summary>The handles are 0, 1, 2, … in offset order (the precondition of every edit: no handle-shaped bytes elsewhere).</summary>
    public static bool HandlesPlain(byte[] x)
    {
        var hs = Handles(x);
        for (int i = 0; i < hs.Count; i++) if (hs[i].N != i) return false;
        return hs.Count > 0;
    }

    /// <summary>The key lists: <c>0x11BD5345</c> objects whose N (&gt; 0 unless <paramref name="includeEmpty"/>) is followed by exactly N key objects.</summary>
    public static List<KeyList> KeyLists(byte[] x, bool includeEmpty = false)
    {
        var hs = Handles(x); var res = new List<KeyList>();
        for (int i = 0; i < hs.Count; i++)
        {
            int o = hs[i].Off; if (o + 16 > x.Length || U32(x, o + 8) != KeyListClass) continue;
            uint n = U32(x, o + 12); if (n == 0 && !includeEmpty) continue;
            List<uint>? ks = [];
            for (int k = 1; k <= n; k++)
            {
                if (i + k >= hs.Count || hs[i + k].Off != o + 16 * k || hs[i + k].Off + 16 > x.Length || U32(x, hs[i + k].Off + 8) != KeyMarker) { ks = null; break; }
                ks.Add(U32(x, hs[i + k].Off + 12));
            }
            if (ks is not null) res.Add(new KeyList(o, ks));
        }
        return res;
    }

    /// <summary>A case element's length or −1: <c>[u32 slot][u32 class][u16 0][u32 kind][u16 0][value]</c>; kind 0x1C = <c>01 00</c> (or
    /// <c>03 00</c>, empty) + u64 ID (26 B); 0x12 = u8 0 + u64 ID (25 B); 0x0A = a 4-byte value (20 B); 0x00 = a 1-byte value (17 B).</summary>
    static int ElemLen(byte[] x, int e)
    {
        if (e + 25 > x.Length || BinaryPrimitives.ReadUInt16LittleEndian(x.AsSpan(e + 8)) != 0) return -1;
        return U32(x, e + 10) switch
        {
            0x1C when e + 26 <= x.Length && x[e + 16] is 1 or 3 && x[e + 17] == 0 => 26,
            0x12 when x[e + 16] == 0 => 25,
            0x0A when e + 20 <= x.Length => 20,
            0x00 => 17,
            _ => -1,
        };
    }

    /// <summary>A case with more elements isn't taken for one.</summary>
    public const int MostElements = 63;

    /// <summary>The cases in write order.</summary>
    public static List<CaseEntry> Cases(byte[] x)
    {
        var res = new List<CaseEntry>();
        foreach (var l in KeyLists(x, true))
        {
            int o = l.Off;
            if (o < 41 || U32(x, o - 8) != KeyMarker || U32(x, o - 33) != CaseClass || x[o - 38] != 0xF8) continue;
            int e = o + 16 * (l.Keys.Count + 1); if (e + 4 > x.Length) continue;
            uint m = U32(x, e); e += 4; var els = new List<(uint, ulong)>(); bool ok = m <= MostElements;
            for (int k = 0; ok && k < m; k++)
            {
                int len = ElemLen(x, e); if (len < 0) { ok = false; break; }
                els.Add((U32(x, e), len is 20 or 17 ? 0UL : U64(x, e + len - 8))); e += len;
            }
            if (ok) res.Add(new CaseEntry(U32(x, o - 4), l.Keys, els, o - 41, o, e));
        }
        return res;
    }

    /// <summary>The trailer of a record with own ID <paramref name="ownId"/>, or null when the last object is not one.</summary>
    public static Trailer? TrailerOf(byte[] x, ulong ownId)
    {
        var hs = Handles(x); if (hs.Count == 0) return null;
        int o = hs[^1].Off; if (o + 12 > x.Length || U32(x, o + 8) != KeyListClass) return null;
        int p = o + 21; if (p + 20 > x.Length || U64(x, p) != ownId) return null;
        p += 14; if (BinaryPrimitives.ReadUInt16LittleEndian(x.AsSpan(p)) != 1) return null;
        int n = (int)U32(x, p + 2); int c = p + 2; p += 6;
        if (n < 0 || p + 9L * n > x.Length || x.Length - (p + 9 * n) > 64) return null;
        return new Trailer(Enumerable.Range(0, n).Select(k => U64(x, p + 9 * k + 1)).ToList(), c, p + 9 * n);
    }

    /// <summary>The references before the trailer in write order: <c>[u32 class][u16 0][u32 0x1C][u16 0][01 00|01 01][u64 ID]</c>, IDs other than 0 and the
    /// own one and above 2^32.</summary>
    static List<ulong> References(byte[] x, ulong ownId)
    {
        var l = new List<ulong>();
        int end = Handles(x) is { Count: > 0 } hs ? hs[^1].Off : x.Length;
        for (int e = 0; e + 22 <= end; e++)
        {
            if (U32(x, e + 6) != 0x1C || x[e + 4] != 0 || x[e + 5] != 0 || x[e + 10] != 0 || x[e + 11] != 0) continue;
            if (x[e + 12] != 1 || x[e + 13] > 1) continue;
            ulong v = U64(x, e + 14);
            if (v != 0 && v != ownId && v > 1UL << 32) l.Add(v);
        }
        return l;
    }

    /// <summary>Applies non-overlapping raw edits (sorted by offset).</summary>
    public static byte[] Apply(byte[] src, IEnumerable<Edit> edits)
    {
        using var o = new MemoryStream(src.Length + 64); int at = 0;
        foreach (var e in edits.OrderBy(e => e.Off).ThenBy(e => e.Rem))
        {
            if (e.Off < at || e.Off + e.Rem > src.Length) throw new InvalidDataException("overlapping or out-of-range edits");
            o.Write(src.AsSpan(at, e.Off - at)); o.Write(e.Ins); at = e.Off + e.Rem;
        }
        o.Write(src.AsSpan(at));
        return o.ToArray();
    }

    /// <summary>Every handle (and every masked 0xF8EEEEEE handle of an inserted object) renumbered 0, 1, 2, … in write order; len set.</summary>
    static byte[] Finish(byte[] b)
    {
        int n = 0;
        for (int o = 0; o + 8 <= b.Length; o++)
            if (b[o + 3] == 0xF8 && U32(b, o + 4) == 0 && (b[o + 2] < 0x10 || (b[o] == 0xEE && b[o + 1] == 0xEE && b[o + 2] == 0xEE)) && !TrailerCount(b, o))
            { b[o] = (byte)n; b[o + 1] = (byte)(n >> 8); b[o + 2] = (byte)(n >> 16); n++; }
        return SetLen(b);
    }

    /// <summary>Refuses a record this model cannot edit safely: len or name wrong, no handles, or handles not 0, 1, 2, … in offset order.</summary>
    static void Check(byte[] x)
    {
        int body = BodyOf(x);
        if (x[body - 1] != 0 || U32(x, 4) != x.Length - body || !HandlesPlain(x)) throw new InvalidDataException($"the record '{NameOf(x)}' is not of the form that can be edited");
    }

    static byte[] KeyObject(uint key)
    {
        var x = new byte[16]; x[0] = x[1] = x[2] = 0xEE; x[3] = 0xF8;
        W32(x, 8, KeyMarker); W32(x, 12, key);
        return x;
    }

    public static byte[] Rename(byte[] x, string name)
    {
        if (!DatafileCodec.IsPrintableAscii(name)) throw new InvalidDataException($"record name '{name}' is not printable ASCII");
        byte[] y = [.. x.AsSpan(0, 12), .. Encoding.ASCII.GetBytes(name), .. x.AsSpan(BodyOf(x) - 1)];
        W32(y, 8, (uint)name.Length);
        return y;
    }

    /// <summary>Every offset of <paramref name="v"/> as a little-endian u64 (overlapping allowed).</summary>
    public static List<int> Occurrences(byte[] x, ulong v) => Find(x, BitConverter.GetBytes(v));
    public static List<int> Occurrences32(byte[] x, uint v) => Find(x, BitConverter.GetBytes(v));
    static List<int> Find(byte[] x, byte[] b)
    {
        var l = new List<int>();
        for (int o = 0, i; (i = x.AsSpan(o).IndexOf(b)) >= 0; o += i + 1) l.Add(o + i);
        return l;
    }

    public static byte[] ReplaceId(byte[] x, ulong from, ulong to)
    {
        var y = (byte[])x.Clone();
        foreach (int o in Occurrences(x, from)) W64(y, o, to);
        return y;
    }

    public static byte[] ReplaceKey(byte[] x, uint from, uint to)
    {
        var y = (byte[])x.Clone();
        foreach (int o in Occurrences32(x, from)) W32(y, o, to);
        return y;
    }

    /// <summary>In every key list holding a key of <paramref name="after"/>, its new key inserted right after it. Null when no list holds one.</summary>
    public static byte[]? InsertKeysAfter(byte[] x, IReadOnlyDictionary<uint, uint[]> after)
    {
        var edits = new List<Edit>();
        foreach (var l in KeyLists(x))
        {
            int added = 0;
            for (int i = 0; i < l.Keys.Count; i++)
                if (after.TryGetValue(l.Keys[i], out var add))
                {
                    if (l.Keys.IndexOf(l.Keys[i]) != i || add.Any(l.Keys.Contains)) throw new InvalidDataException($"a key list of '{NameOf(x)}' holds 0x{l.Keys[i]:X8} twice or a new key already");
                    edits.Add(new Edit(l.Off + 16 * (i + 2), 0, [.. add.SelectMany(KeyObject)]));
                    added += add.Length;
                }
            if (added > 0) edits.Add(new Edit(l.Off + 12, 4, BitConverter.GetBytes(l.Keys.Count + added)));
        }
        if (edits.Count == 0) return null;
        Check(x);
        return Finish(Apply(x, edits));
    }

    /// <summary>A new case appended after the last case (case count + 1): a copy of <paramref name="t"/> with the lone key <paramref name="lone"/>, the key
    /// <paramref name="oldKey"/> of its key list replaced by <paramref name="newKey"/>, and every u64 of <paramref name="ids"/> replaced.</summary>
    public static byte[] AppendCase(byte[] x, CaseEntry t, uint lone, uint oldKey, uint newKey, IReadOnlyDictionary<ulong, ulong> ids)
    {
        Check(x);
        var cs = Cases(x);
        if (t.Keys.Count(k => k == oldKey) != 1) throw new InvalidDataException($"the case to copy in '{NameOf(x)}' does not hold 0x{oldKey:X8} once");
        if (cs.Any(c => c.Lone == lone)) throw new InvalidDataException($"'{NameOf(x)}' already holds the case 0x{lone:X8}");
        var nc = x[t.CaseOff..t.End];
        foreach (var h in Handles(nc)) nc[h.Off] = nc[h.Off + 1] = nc[h.Off + 2] = 0xEE;
        W32(nc, 41 - 4, lone);
        W32(nc, t.ListOff - t.CaseOff + 16 * (t.Keys.IndexOf(oldKey) + 1) + 12, newKey);
        foreach (var (from, to) in ids) nc = ReplaceId(nc, from, to);
        int rs = CaseRunStart(x, cs);
        return Finish(Apply(x, [new Edit(cs[^1].End, 0, nc), new Edit(cs[rs].CaseOff - 4, 4, BitConverter.GetBytes(cs.Count - rs + 1))]));
    }

    /// <summary>A case's elements: slot, offset and length, in order.</summary>
    public static List<(uint Slot, int Off, int Len)> ElementSpans(byte[] x, CaseEntry c)
    {
        var res = new List<(uint, int, int)>();
        int e = c.ListOff + 16 * (c.Keys.Count + 1) + 4;
        for (int k = 0; k < c.Elements.Count; k++) { int len = ElemLen(x, e); res.Add((U32(x, e), e, len)); e += len; }
        return res;
    }

    /// <summary>The case <paramref name="c"/> with one raw element appended (its form <see cref="ElemLen"/>'s; elements hold no handles).</summary>
    public static byte[] AddElement(byte[] x, CaseEntry c, byte[] element) =>
        SetLen(Apply(x, [new Edit(c.End, 0, element), new Edit(c.ListOff + 16 * (c.Keys.Count + 1), 4, BitConverter.GetBytes(c.Elements.Count + 1))]));

    /// <summary>A case's weight: 1 makes it the one taken when no key picks another.</summary>
    public static float Weight(byte[] x, CaseEntry c) => BinaryPrimitives.ReadSingleLittleEndian(x.AsSpan(c.CaseOff + 12));

    /// <summary>A new case after the last one that only <paramref name="key"/> picks: a copy of the keyless case <paramref name="t"/> with the lone key
    /// <paramref name="lone"/>, weight 0, that one key in its key list, and without the elements that name one of <paramref name="without"/>.</summary>
    public static byte[] AppendKeyed(byte[] x, CaseEntry t, uint lone, uint key, IReadOnlySet<ulong> without)
    {
        Check(x);
        var cs = Cases(x);
        if (t.Keys.Count != 0) throw new InvalidDataException($"the case to copy in '{NameOf(x)}' holds keys");
        if (cs.Any(c => c.Lone == lone)) throw new InvalidDataException($"'{NameOf(x)}' already holds the case 0x{lone:X8}");
        var keep = ElementSpans(x, t).Zip(t.Elements).Where(e => !without.Contains(e.Second.Id)).Select(e => e.First).ToList();
        var head = x[t.CaseOff..(t.ListOff + 16)];
        foreach (var h in Handles(head)) head[h.Off] = head[h.Off + 1] = head[h.Off + 2] = 0xEE;
        W32(head, 12, 0); W32(head, t.ListOff - t.CaseOff - 4, lone); W32(head, t.ListOff - t.CaseOff + 12, 1);
        byte[] nc = [.. head, .. KeyObject(key), .. BitConverter.GetBytes(keep.Count), .. keep.SelectMany(e => x[e.Off..(e.Off + e.Len)])];
        int rs = CaseRunStart(x, cs);
        return Finish(Apply(x, [new Edit(cs[^1].End, 0, nc), new Edit(cs[rs].CaseOff - 4, 4, BitConverter.GetBytes(cs.Count - rs + 1))]));
    }

    // ================= a look table's columns =================

    const uint ColumnClass = 0x36839608;
    const int ColumnSize = 82;

    /// <summary>A look table's columns: a count after the body's first 13 bytes, then objects of 82 bytes that each name the table, a slot and a data type.</summary>
    public static List<(int Off, uint Slot, uint Type)> Columns(byte[] x)
    {
        int c = BodyOf(x) + 13; ulong own = U64(x, BodyOf(x)); uint n = c + 4 <= x.Length ? U32(x, c) : uint.MaxValue;
        var res = new List<(int, uint, uint)>();
        for (int i = 0, o = c + 4; i < n; i++, o += ColumnSize)
        {
            if (n > 64 || o + ColumnSize > x.Length || x[o + 3] != 0xF8 || U32(x, o + 8) != ColumnClass || U64(x, o + 43) != own) throw new InvalidDataException($"the columns of '{NameOf(x)}' are not of the known form");
            res.Add((o, U32(x, o + 34), U32(x, o + 60)));
        }
        return res;
    }

    /// <summary>The table with a column more for each slot it has none for, each a copy of its first column of the same data type.</summary>
    public static byte[] AddColumns(byte[] x, IEnumerable<(uint Slot, uint Type)> columns)
    {
        Check(x);
        var have = Columns(x); var add = new List<byte>(); int n = have.Count;
        foreach (var (slot, type) in columns.Where(c => have.All(h => h.Slot != c.Slot)).Distinct())
        {
            int like = have.FindIndex(h => h.Type == type);
            if (like < 0) throw new InvalidDataException($"'{NameOf(x)}' has no column of the data type 0x{type:X8}");
            var c = x.AsSpan(have[like].Off, ColumnSize).ToArray();
            foreach (var h in Handles(c)) c[h.Off] = c[h.Off + 1] = c[h.Off + 2] = 0xEE;
            W32(c, 34, slot); add.AddRange(c); n++;
        }
        int at = BodyOf(x) + 13;
        return Finish(Apply(x, [new Edit(at, 4, BitConverter.GetBytes(n)), new Edit(at + 4 + ColumnSize * have.Count, 0, [.. add])]));
    }

    /// <summary>The case <paramref name="c"/> without its element at <paramref name="slot"/>.</summary>
    public static byte[] RemoveElement(byte[] x, CaseEntry c, uint slot)
    {
        var s = ElementSpans(x, c).Single(s => s.Slot == slot);
        return SetLen(Apply(x, [new Edit(s.Off, s.Len, []), new Edit(c.ListOff + 16 * (c.Keys.Count + 1), 4, BitConverter.GetBytes(c.Elements.Count - 1))]));
    }

    /// <summary>The index of the first case of the contiguous run that ends with the last case; the u32 before it must be the run's count.</summary>
    static int CaseRunStart(byte[] x, List<CaseEntry> cs)
    {
        int rs = cs.Count - 1; while (rs > 0 && cs[rs - 1].End == cs[rs].CaseOff) rs--;
        if (rs < 0 || cs[rs].CaseOff < 4 || U32(x, cs[rs].CaseOff - 4) != cs.Count - rs) throw new InvalidDataException($"the case count of '{NameOf(x)}' is not before its cases");
        return rs;
    }

    /// <summary>The trailer rule over a set of records, to a fixpoint: a record's trailer names each of its references in write order, each followed by that
    /// record's own trailer list. Every ID of that order that is missing and belongs to <paramref name="newIds"/> is inserted after its predecessor in it (first
    /// if none). Records in <paramref name="skip"/> are not changed.</summary>
    public static void UpdateTrailers(Dictionary<ulong, byte[]> records, IReadOnlySet<ulong> newIds, IReadOnlySet<ulong> skip)
    {
        var refs = records.ToDictionary(r => r.Key, r => References(r.Value, r.Key));
        var trailers = records.ToDictionary(r => r.Key, r => TrailerOf(r.Value, r.Key)?.Ids);
        var changed = new HashSet<ulong>();
        for (int pass = 0; pass < 16; pass++)
        {
            bool any = false;
            foreach (var id in records.Keys)
            {
                if (skip.Contains(id) || trailers[id] is not { } ids) continue;
                var order = new List<ulong>(); var seen = new HashSet<ulong> { id };
                foreach (var v in refs[id])
                {
                    if (seen.Add(v)) order.Add(v);
                    if (trailers.GetValueOrDefault(v) is { } sub) foreach (var w in sub) if (seen.Add(w)) order.Add(w);
                }
                var have = ids.ToHashSet();
                for (int i = 0; i < order.Count; i++)
                {
                    if (!newIds.Contains(order[i]) || !have.Add(order[i])) continue;
                    int j = i - 1; while (j >= 0 && !have.Contains(order[j])) j--;
                    ids.Insert(j < 0 ? 0 : ids.IndexOf(order[j]) + 1, order[i]);
                    any = true; changed.Add(id);
                }
            }
            if (any) continue;
            foreach (var id in changed) records[id] = SetTrailer(records[id], id, trailers[id]!);
            return;
        }
        throw new InvalidDataException("the trailer rule does not settle");
    }

    static byte[] SetTrailer(byte[] x, ulong ownId, List<ulong> ids)
    {
        var t = TrailerOf(x, ownId)!;
        return SetLen(Apply(x, [new Edit(t.CountOff, t.End - t.CountOff, [.. BitConverter.GetBytes(ids.Count), .. ids.SelectMany(i => (byte[])[0, .. BitConverter.GetBytes(i)])])]));
    }

    /// <summary>The strip: the cases whose lone key is in <paramref name="lones"/>, every key object outside them holding one of <paramref name="keys"/> and
    /// every trailer ID in <paramref name="ids"/> removed, the counts lowered, the handles renumbered, len set. The same bytes when it holds none.</summary>
    public static byte[] Strip(byte[] y, ulong ownId, IReadOnlySet<uint> lones, IReadOnlySet<uint> keys, IReadOnlySet<ulong> ids)
    {
        var cy = Cases(y); var mine = cy.Where(c => lones.Contains(c.Lone)).ToList();
        var rm = mine.Select(c => new Edit(c.CaseOff, c.End - c.CaseOff, [])).ToList();
        if (mine.Count > 0)
        {
            int rs = CaseRunStart(y, cy);
            if (mine.Any(c => c.CaseOff < cy[rs].CaseOff)) throw new InvalidDataException($"'{NameOf(y)}' holds one of the belts' cases where this program doesn't put them");
            rm.Add(new Edit(cy[rs].CaseOff - 4, 4, BitConverter.GetBytes(cy.Count - rs - mine.Count)));
        }
        foreach (var l in KeyLists(y).Where(l => l.Keys.Any(keys.Contains) && !mine.Any(c => c.ListOff == l.Off)))
        {
            for (int i = 0; i < l.Keys.Count; i++) if (keys.Contains(l.Keys[i])) rm.Add(new Edit(l.Off + 16 * (i + 1), 16, []));
            rm.Add(new Edit(l.Off + 12, 4, BitConverter.GetBytes(l.Keys.Count(k => !keys.Contains(k)))));
        }
        if (TrailerOf(y, ownId) is { } t && t.Ids.Any(ids.Contains)) { y = SetTrailer(y, ownId, t.Ids.Where(v => !ids.Contains(v)).ToList()); if (rm.Count == 0) return y; }
        if (rm.Count == 0) return y;
        Check(y);
        return Finish(Apply(y, rm));
    }
}

using System.Text;
using GrbBelts.Formats;
using static GrbBelts.Formats.Bin;

namespace GrbBelts;

/// <summary>The edits of the item container's records (DBContainerEntry of DataPC_patch_01): its registry, the belts' items and their names, the Ghillies
/// slot. Each reader takes a record a mod has added to.</summary>
internal static class Items
{
    const uint RegistryType = 0x5768183B, StringMarker = Unlock.StringMarker;
    /// <summary>What a slot of the registry names: a record of the container, or a file of its own in a forge.</summary>
    const ushort InContainer = 1, OwnFile = 0x0101;

    static InvalidDataException Odd(DatafileRecord r, string what) => new($"the record '{r.Name}' (0x{r.Id:X}, {r.Bytes.Length} bytes) {what}");

    // ================= the registry (record 0) =================

    static (byte[] Head, List<(ushort Prefix, ulong Id)> Slots) ReadRegistry(DatafileRecord r)
    {
        var b = r.Bytes;
        int first = TemplateRecord.BodyOf(b) + 17, n = first <= b.Length ? (b.Length - first) / 10 : -1;
        if (r.Type != RegistryType || n < 0 || (b.Length - first) % 10 != 0 || U32(b, first - 4) != n) throw Odd(r, "is not the list of items of the known form");
        return (b[..first], Enumerable.Range(0, n).Select(i => (BitConverter.ToUInt16(b, first + 10 * i), U64(b, first + 10 * i + 2))).ToList());
    }

    static void WriteRegistry(Datafile d, byte[] head, List<(ushort Prefix, ulong Id)> slots)
    {
        var y = new byte[head.Length + 10 * slots.Count];
        head.CopyTo(y, 0);
        W32(y, head.Length - 4, (uint)slots.Count);
        for (int i = 0; i < slots.Count; i++) { BitConverter.TryWriteBytes(y.AsSpan(head.Length + 10 * i), slots[i].Prefix); W64(y, head.Length + 10 * i + 2, slots[i].Id); }
        d.Set(d.Recs[0], TemplateRecord.SetLen(y));
    }

    /// <summary>The records of the container that its list has.</summary>
    public static HashSet<ulong> Listed(Datafile d) => [.. ReadRegistry(d.Recs[0]).Slots.Where(s => s.Prefix == InContainer).Select(s => s.Id)];

    /// <summary>The files of their own that its list names, in its order.</summary>
    public static List<ulong> Files(Datafile d) => [.. ReadRegistry(d.Recs[0]).Slots.Where(s => s.Prefix == OwnFile).Select(s => s.Id)];

    /// <summary>Each new record and its slot go beside those of the record of its type with the next smaller ID, as in the game's own file: with the records after all
    /// others the menu shows the belts without their names. It moves the numbers of the records behind them, by which mod tools name
    /// their unpacked files.</summary>
    public static void Register(Datafile d, IEnumerable<DatafileRecord> adds)
    {
        var (head, slots) = ReadRegistry(d.Recs[0]);
        var type = new Dictionary<ulong, uint>();
        foreach (var r in d.Recs) type.TryAdd(r.Id, r.Type);
        // the type of the record that each slot names (looked up once: there are 60,000)
        var of = slots.Select(s => s.Prefix == InContainer && type.TryGetValue(s.Id, out uint t) ? t : (uint?)null).ToList();
        foreach (var r in adds.OrderBy(a => a.Id))
        {
            int before = -1, first = -1;
            for (int i = 0; i < slots.Count; i++)
            {
                if (of[i] != r.Type) continue;
                ulong id = slots[i].Id;
                if (first < 0) first = i;
                if (id < r.Id && (before < 0 || id > slots[before].Id)) before = i;
            }
            if (first < 0) throw Odd(d.Recs[0], $"has no place for a record of the type 0x{r.Type:X8}");
            int at = Home(d.Recs, r.Type, r.Id); if (at < 0) throw Odd(d.Recs[0], $"has no record of the type 0x{r.Type:X8}");
            if (d.Recs[at].Id < r.Id) for (at++; at < d.Recs.Count && Recipe.Own(d.Recs[at].Id) && d.Recs[at].Type == r.Type && d.Recs[at].Id < r.Id;) at++;
            d.Recs.Insert(at, r);
            int to = before < 0 ? first : before + 1; slots.Insert(to, (InContainer, r.Id)); of.Insert(to, r.Type);
        }
        WriteRegistry(d, head, slots);
    }

    /// <summary>New files of DataPC_patch_01 listed in the container, each beside the game's file <c>Like</c>: a slot in the registry, among the slots around that one's
    /// that ascend by ID, and the same ID in the container's list of the preload table, right after the slot's neighbour. Without both the game doesn't load them.
    /// The list with them in; nothing is changed when that can't be done.</summary>
    public static byte[] RegisterFiles(Datafile d, byte[] list, IEnumerable<(ulong Id, ulong Like)> files)
    {
        var (head, slots) = ReadRegistry(d.Recs[0]); var items = PrefetchTable.Items(list); var listed = items.Select(i => i.Target).ToHashSet();
        foreach (var (id, like) in files.OrderBy(f => f.Id))
        {
            int at = slots.FindIndex(s => s.Prefix == OwnFile && s.Id == like);
            if (at < 0) throw Odd(d.Recs[0], $"doesn't list the game's file 0x{like:X}");
            while (at > 0 && slots[at].Id > id && slots[at - 1].Prefix == OwnFile && slots[at - 1].Id < slots[at].Id) at--;
            while (slots[at].Id < id && at + 1 < slots.Count && slots[at + 1].Prefix == OwnFile && slots[at + 1].Id > slots[at].Id && slots[at + 1].Id < id) at++;
            bool behind = slots[at].Id < id;
            // a mod tool may have left some of the slots' files out of the list
            int near = at;
            while (near > 0 && slots[near].Prefix == OwnFile && !listed.Contains(slots[near].Id)) near--;
            if (slots[near].Prefix != OwnFile || !listed.Contains(slots[near].Id)) throw Odd(d.Recs[0], "lists files that the preload table doesn't");
            // (a mod's file may have its line in the preload table still)
            if (listed.Add(id)) items.Insert(items.FindIndex(i => i.Target == slots[near].Id) + (behind || near < at ? 1 : 0), PrefetchTable.Plain(id));
            slots.Insert(behind ? at + 1 : at, (OwnFile, id));
        }
        var y = PrefetchTable.With(list, items);
        WriteRegistry(d, head, slots);
        return y;
    }

    public static int Unregister(Datafile d)
    {
        int n = d.Recs.RemoveAll(r => Recipe.Own(r.Id)); Datafile.Last = (d, d.Recs[0]);
        var (head, slots) = ReadRegistry(d.Recs[0]);
        n += slots.RemoveAll(s => s.Prefix is InContainer or OwnFile && Recipe.Own(s.Id));
        if (n > 0) WriteRegistry(d, head, slots);
        return n;
    }

    /// <summary>Which record a new one of this type goes beside: the one with the next smaller ID, or the first. Those of a mod's that stand by themselves among other types
    /// (mod tools put files numbered 1 to the front) come into question only when there is no other. -1 for none.</summary>
    public static int Home(IReadOnlyList<DatafileRecord> recs, uint type, ulong id, Func<DatafileRecord, bool>? fits = null)
    {
        bool Beside(int i, int by) { do i += by; while (i >= 0 && i < recs.Count && Recipe.Own(recs[i].Id)); return i >= 0 && i < recs.Count && recs[i].Type == type; }
        for (int pass = 0; pass < 2; pass++)
        {
            int before = -1, first = -1;
            for (int i = 1; i < recs.Count; i++)      // (the first is the container's own)
            {
                if (recs[i].Type != type || Recipe.Own(recs[i].Id) || pass == 0 && !Beside(i, -1) && !Beside(i, 1) || fits?.Invoke(recs[i]) == false) continue;
                if (recs[i].Id < id && (before < 0 || recs[i].Id > recs[before].Id)) before = i;
                if (first < 0 || recs[i].Id < recs[first].Id) first = i;
            }
            if (first >= 0) return before < 0 ? first : before;
        }
        return -1;
    }

    /// <summary>Each of the belts' records in the item container stands beside one of its type that isn't the belts': the game shows no names for those after all others.</summary>
    public static bool AmongTheirs(Datafile d)
    {
        uint before = 0;
        for (int i = 0; i < d.Recs.Count; i++)
        {
            if (!Recipe.Own(d.Recs[i].Id)) { before = d.Recs[i].Type; continue; }
            int end = i; while (end < d.Recs.Count && Recipe.Own(d.Recs[end].Id)) end++;
            uint after = end < d.Recs.Count ? d.Recs[end].Type : 0;
            for (; i < end; i++) if (d.Recs[i].Type != before && d.Recs[i].Type != after) return false;
            i--;
        }
        return true;
    }

    /// <summary>The two registries hold the same slots, in whatever order.</summary>
    public static bool SameSlots(DatafileRecord a, DatafileRecord b)
    {
        var (x, y) = (ReadRegistry(a), ReadRegistry(b));
        return x.Head.AsSpan().SequenceEqual(y.Head) && x.Slots.Order().SequenceEqual(y.Slots.Order());
    }

    // ================= an item and its name =================

    /// <summary>A record's one name string with a text: the offset of its marker and the string's ID.</summary>
    public static (int Off, uint Id) NameString(DatafileRecord r)
    {
        var x = r.Bytes;
        var l = TemplateRecord.Occurrences32(x, StringMarker).Where(o => o + 12 <= x.Length && U32(x, o + 4) != uint.MaxValue && U32(x, o + 8) is > 0 and < 200 and var n && o + 12 + 2 * n <= x.Length).ToList();
        return l is [var at] ? (at, U32(x, at + 4)) : throw Odd(r, "doesn't hold one name");
    }

    /// <summary>The ID of a belt's name; 0 when a mod has made the record one without a name.</summary>
    public static uint NameId(DatafileRecord r)
    {
        try { return NameString(r).Id; } catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IndexOutOfRangeException) { return 0; }
    }

    static DatafileRecord New(ulong id, uint type, byte[] bytes) => new() { Id = id, Type = type, Name = TemplateRecord.NameOf(bytes), Bytes = bytes };

    /// <summary>The empty Ghillies item's copy as a belt: its ID, the belts' category, its name record, its look key; then the colours: the table and the
    /// pattern records it offers, where the belt has EDIT COLOR (the menu offers it to an item with two patterns or more). The first item, the standard belt,
    /// picks the game's own Basic belt; only it keeps the "...NONE" name, by which the menu knows the tile of the empty slot.</summary>
    /// <param name="colours">false: without EDIT COLOR, as slots 26 to 50 were in an older version</param>
    public static DatafileRecord Item(DatafileRecord none, Belt belt, IReadOnlyList<ulong> patterns, bool colours = true)
    {
        bool first = belt == Recipe.Standard;
        var t = none.Bytes; int b = TemplateRecord.BodyOf(t);
        var key = TemplateRecord.Occurrences32(t, TemplateRecord.KeyMarker);
        if (t.Length - b != 114 || t[b + 12] != 1 || U32(t, b + 13) != Recipe.NoneCategory || U32(t, b + 17) != 11 || Encoding.ASCII.GetString(t, b + 21, 11) != "GhillieNONE" || U64(t, b + 34) != 0
            || key.Count != 1 || U32(t, key[0] + 4) != Recipe.NoneKey || U32(t, t.Length - 9) != 0 || U32(t, t.Length - 16) != 0) throw Odd(none, "is not the game's own empty Ghillies item");
        var y = (byte[])t.Clone();
        W64(y, b, belt.Item); W32(y, b + 13, Recipe.BeltCategory); W64(y, b + 34, belt.Ui); W32(y, key[0] + 4, first ? Recipe.BasicKey : belt.LookKey);
        if (!none.Name.EndsWith("NONE", StringComparison.Ordinal)) throw Odd(none, "is not the game's own empty Ghillies item");
        if (first) return New(belt.Item, none.Type, y);
        "ITEM"u8.CopyTo(y.AsSpan(b + 21 + 7)); "ITEM"u8.CopyTo(y.AsSpan(b - 1 - 4));
        if (!colours) return New(belt.Item, none.Type, y);
        int tables = t.Length - 16, pats = t.Length - 9;
        byte[] z = [.. y[..tables], .. BitConverter.GetBytes(1u), 0, .. BitConverter.GetBytes(Recipe.ColourTable), .. y[(tables + 4)..pats],
            .. BitConverter.GetBytes((uint)patterns.Count), .. patterns.SelectMany(p => (byte[])[1, 0, .. BitConverter.GetBytes(p)]), .. y[(pats + 4)..]];
        return New(belt.Item, none.Type, TemplateRecord.SetLen(z));
    }

    /// <summary>The item is as this program makes it, whichever of the colours it offers; else a belt mod has replaced it.</summary>
    public static bool Made(DatafileRecord item, DatafileRecord none, Belt belt)
    {
        var at = Recipe.Colours.Select(c => (Id: c.NewPattern, At: TemplateRecord.Occurrences(item.Bytes, c.NewPattern))).Where(c => c.At.Count > 0).OrderBy(c => c.At[0]).Select(c => c.Id).ToList();
        return item.Bytes.AsSpan().SequenceEqual(Item(none, belt, at).Bytes) || belt.WasPlain && item.Bytes.AsSpan().SequenceEqual(Item(none, belt, at, false).Bytes);
    }

    /// <summary>A name record (the game's own placeholder one, or the category itself) with another ID, text and picture.</summary>
    /// <param name="second">the text of the second line, which the game shows below some of its own names (a tattoo's "Left Arm Tattoo"); 0 for none</param>
    public static byte[] Named(DatafileRecord r, ulong id, uint text, ulong picture, uint second = 0)
    {
        int at = NameString(r).Off;
        var y = (byte[])r.Bytes.Clone();
        W64(y, TemplateRecord.BodyOf(y), id); W32(y, at + 4, text); W64(y, y.Length - 8, picture);
        if (second != 0 && Second(y) is { } o) W32(y, o + 4, second);
        return y;
    }

    /// <summary>Where the second line's block stands: the one without a text of its own behind the name's; null when there is none.</summary>
    static int? Second(byte[] x) => TemplateRecord.Occurrences32(x, StringMarker).Skip(1).Where(o => o + 12 <= x.Length && U32(x, o + 8) == 0).Select(o => (int?)o).FirstOrDefault();
    /// <summary>The ID of a belt's second line; 0 for none.</summary>
    public static uint SecondId(DatafileRecord r) => Second(r.Bytes) is { } o && U32(r.Bytes, o + 4) is var id && id != uint.MaxValue ? id : 0;

    public static DatafileRecord Ui(DatafileRecord template, Belt belt, uint text, ulong picture, uint second = 0) => New(belt.Ui, template.Type, Named(template, belt.Ui, text, picture, second));

    public static ulong Picture(DatafileRecord category) => U64(category.Bytes, category.Bytes.Length - 8);

    // ================= the Ghillies slot =================

    /// <summary>A gear container's list of slots: a count and [01 00][u64 list] each, then five bytes; the head protection first.</summary>
    static (int At, List<ulong> Lists) Slots(DatafileRecord r)
    {
        var x = r.Bytes;
        for (int n = 1; n <= 64; n++)
        {
            int at = x.Length - 9 - 10 * n;
            if (at < TemplateRecord.BodyOf(x)) break;
            if (U32(x, at) != n || U64(x, at + 6) != Recipe.FirstGearList || Enumerable.Range(0, n).Any(k => x[at + 4 + 10 * k] != 1 || x[at + 5 + 10 * k] != 0)) continue;
            return (at, Enumerable.Range(0, n).Select(k => U64(x, at + 6 + 10 * k)).ToList());
        }
        throw Odd(r, "is not the gear menu's list of slots of the known form");
    }

    /// <summary>The Ghillies slot in (or, <paramref name="show"/> false, out of) a gear container's list, last; null when nothing changes.</summary>
    public static byte[]? ShowSlot(DatafileRecord r, bool show)
    {
        var (at, lists) = Slots(r); var x = r.Bytes;
        if (lists.Contains(Recipe.Ghillies) == show) return null;
        if (show) lists.Add(Recipe.Ghillies); else lists.Remove(Recipe.Ghillies);
        return TemplateRecord.SetLen([.. x[..at], .. BitConverter.GetBytes(lists.Count), .. lists.SelectMany(l => (byte[])[1, 0, .. BitConverter.GetBytes(l)]), .. x[^5..]]);
    }

    /// <summary>The Ghillies list: after its one key, 10, 1, 84, then its tags [00][u64], three zero bytes, the item category, its items [01 00][u64].</summary>
    static (int At, List<ulong> Tags, List<ulong> Items, int End) List(DatafileRecord r)
    {
        var x = r.Bytes;
        var k = TemplateRecord.Occurrences32(x, TemplateRecord.KeyMarker);
        for (int i = k.Count == 1 ? k[0] + 8 : x.Length; i + 27 <= x.Length; i++)
        {
            if (U32(x, i) != 10 || U32(x, i + 4) != 1 || U32(x, i + 8) != 84) continue;
            uint nt = U32(x, i + 12); long c = i + 16 + 9L * nt;
            if (c + 11 > x.Length || x[c] != 0 || x[c + 1] != 0 || x[c + 2] != 0 || U32(x, (int)c + 3) != Recipe.BeltCategory) break;
            uint ni = U32(x, (int)c + 7); long end = c + 11 + 10L * ni;
            if (end > x.Length || Enumerable.Range(0, (int)nt).Any(j => x[i + 16 + 9 * j] != 0) || Enumerable.Range(0, (int)ni).Any(j => x[c + 11 + 10 * j] != 1 || x[c + 12 + 10 * j] != 0)) break;
            return (i, Enumerable.Range(0, (int)nt).Select(j => U64(x, i + 17 + 9 * j)).ToList(), Enumerable.Range(0, (int)ni).Select(j => U64(x, (int)c + 13 + 10 * j)).ToList(), (int)end);
        }
        throw Odd(r, "is not the Ghillies list of the known form");
    }

    public static bool Empty(DatafileRecord ghillies) => List(ghillies).Items.Count == 0;

    /// <summary>The belts' tags and items out of the Ghillies list and those of <paramref name="add"/> in again after the others'; null when nothing changes.
    /// The standard belt's tag is the game's: this program's stands right after its last own one, any other is a mod's and stays.</summary>
    public static byte[]? Fill(DatafileRecord r, IReadOnlyList<Belt> add)
    {
        var (at, tags, items, end) = List(r); var x = r.Bytes;
        int last = tags.FindLastIndex(Recipe.Own);
        if (last >= 0 && last + 1 < tags.Count && tags[last + 1] == Recipe.BasicTag) tags.RemoveAt(last + 1);
        if (tags.RemoveAll(Recipe.Own) + items.RemoveAll(Recipe.Own) == 0 && add.Count == 0) return null;
        if (add.Count > 0)
        {
            bool there = tags.Contains(Recipe.BasicTag);
            tags.AddRange(add.Where(b => b != Recipe.Standard).Select(b => b.Tag)); if (!there) tags.Add(Recipe.BasicTag);
            items.AddRange(add.Select(b => b.Item));
        }
        return TemplateRecord.SetLen([.. x[..(at + 12)], .. BitConverter.GetBytes(tags.Count), .. tags.SelectMany(t => (byte[])[0, .. BitConverter.GetBytes(t)]), 0, 0, 0,
            .. BitConverter.GetBytes(Recipe.BeltCategory), .. BitConverter.GetBytes(items.Count), .. items.SelectMany(i => (byte[])[1, 0, .. BitConverter.GetBytes(i)]), .. x[end..]]);
    }
}

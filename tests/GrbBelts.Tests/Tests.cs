using System.Buffers.Binary;
using System.Text;
using GrbBelts;
using GrbBelts.Formats;
using Xunit;

namespace GrbBelts.Tests;

/// <summary>A folder of its own for a test, under work\tmp\tests of this repository, gone at the end. All data in these tests is made here.</summary>
public sealed class Temp : IDisposable
{
    public readonly string Dir = Directory.CreateDirectory(Path.Combine(Root(), "work", "tmp", "tests", Guid.NewGuid().ToString("N"))).FullName;
    public static string Root() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (!Directory.Exists(Path.Combine(d!.FullName, "src", "GrbBelts"))) d = d.Parent; return d.FullName; }
    public string this[string n] => Path.Combine(Dir, n);
    /// <summary>The links first: with one in it, the folder can't be deleted.</summary>
    public void Dispose() { foreach (var d in Directory.EnumerateDirectories(Dir, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 }).Where(d => File.GetAttributes(d).HasFlag(FileAttributes.ReparsePoint)).ToList()) Directory.Delete(d); Directory.Delete(Dir, true); }

    public void Put(string file, byte[] bytes) { string p = this[file]; Directory.CreateDirectory(Path.GetDirectoryName(p)!); File.WriteAllBytes(p, bytes); }
    /// <summary>A second name for a file (kind "/H") or a folder ("/J").</summary>
    public static void Link(string kind, string name, string to) { using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink {kind} \"{name}\" \"{to}\"") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!; p.WaitForExit(); }
    /// <summary>The readme that ships with the program.</summary>
    public static string Readme() => new[] { "README.txt", Path.Combine("release", "README.txt") }.Select(f => Path.Combine(Root(), f)).First(File.Exists);
}

public class ForgeTests
{
    /// <summary>A forge in a mod tool's layout: one directory with spare slots, the last row's link n.</summary>
    internal static byte[] Tool(int slots, params ForgeEntry[] l)
    {
        var o = new MemoryStream(); var w = new BinaryWriter(o); long names = 0x476 + 20L * slots, raws = names + 192L * slots, at = raws + 1 + 176L * slots;
        w.Write("scimitar\0"u8); w.Write(27u); w.Write(0x41AL); w.Write(0x10L); w.Write((byte)1); w.Write(new byte[0x41A - 0x1E]);
        w.Write((uint)l.Length); w.Write(2u); w.Write(0UL); w.Write(0u); w.Write(-1L); w.Write((uint)l.Length); w.Write(1u); w.Write(0x446L);
        w.Write((uint)l.Length); w.Write(2u); w.Write(0x476L); w.Write(-1L); w.Write(0u); w.Write((uint)(slots - 1)); w.Write(names); w.Write(raws);
        foreach (var e in l) { w.Write(at); w.Write(e.Id); w.Write((uint)e.Length); at += e.Length; }
        w.Write(new byte[20 * (slots - l.Length)]);
        foreach (var e in l) w.Write(e.Row);
        w.Write(new byte[192 * (slots - l.Length) + 1 + 176 * slots]);
        foreach (var e in l) w.Write(e.Payload!);
        return o.ToArray();
    }

    static ForgeEntry E(ulong id, int n) => ForgeEntry.New(id, 7, "e" + id, 5, Enumerable.Range(0, n).Select(i => (byte)(i * (int)id)).ToArray());

    [Fact]
    public void A_mod_tools_layout_is_read()
    {
        using var t = new Temp(); File.WriteAllBytes(t["a.forge"], Tool(50, E(3, 100), E(4, 70000), E(0x91, 9), E(0x10, 8)));
        using var f = ForgeFile.Open(t["a.forge"], FileShare.Read); Assert.Equal([3, 4, 0x91, 0x10], f.Entries.Select(e => e.Id)); Assert.Equal(E(4, 70000).Payload, f.Payload(f.Entries[1]));
    }

    [Fact]
    public void Every_file_of_a_forge_keeps_its_number_and_new_ones_come_after_the_manifests()
    {
        using var t = new Temp(); byte[] table = new PrefetchTable().ToPayload(); ForgeEntry Rows() => ForgeEntry.New(0x91, 7, "rows", 5, table);
        // a mod tool's order of the manifests, and a copy of this program's it has put in front of them
        File.WriteAllBytes(t["a.forge"], Tool(50, E(3, 100), E(8, 9), E(4, 700), Rows(), E(0x10, 8)));
        using var f = ForgeFile.Open(t["a.forge"], FileShare.Read); var none = new PrefetchTable();
        var l = Patcher.Entries(f, [], none, none, [E(20, 5), E(8, 9), E(21, 6)], id => id == 8);
        Assert.Equal([3UL, 8, 4, 0x91, 0x10, 20, 21], l.Select(e => e.Id)); Assert.Same(f.Entries[1], l[1]);
        l = Patcher.Entries(f, [], none, none, [E(8, 12)], id => id == 8); Assert.Equal([3UL, 8, 4, 0x91, 0x10], l.Select(e => e.Id)); Assert.Equal(12, l[1].Length);
        l = Patcher.Entries(f, [], none, none, [], id => id == 8); Assert.Equal([3UL, 4, 0x91, 0x10], l.Select(e => e.Id));
    }

    [Fact]
    public void A_forge_with_files_in_two_directories_is_not_written()
    {
        using var t = new Temp(); var a = Tool(50, E(3, 100)); var b = Tool(50, E(4, 100)); long second = a.Length;
        // the first directory's link to a second one: b's, its offsets moved behind a
        BinaryPrimitives.WriteInt64LittleEndian(a.AsSpan(0x446 + 0x10), second + 0x446); BinaryPrimitives.WriteUInt32LittleEndian(a.AsSpan(0x41A), 2); BinaryPrimitives.WriteUInt32LittleEndian(a.AsSpan(0x41E), 2);
        foreach (int o in new[] { 0x446 + 8, 0x446 + 0x20, 0x446 + 0x28, 0x476 }) BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(o), BinaryPrimitives.ReadInt64LittleEndian(b.AsSpan(o)) + second);
        File.WriteAllBytes(t["x.forge"], [.. a, .. b]); using var f = ForgeFile.Open(t["x.forge"], FileShare.Read);
        Assert.Equal([3UL, 4], f.Entries.Select(e => e.Id)); Assert.Contains("2 directories", Assert.Throws<RefusalException>(() => f.CheckCount(2)).Why);
    }

    [Fact]
    public void Damaged_forges_are_refused_in_plain_words()
    {
        using var t = new Temp();
        var ok = Tool(50, E(3, 100), E(4, 700));
        void Refused(Action<byte[]>? change, int cut = 0)
        {
            var b = ok[..(ok.Length - cut)]; change?.Invoke(b);
            File.WriteAllBytes(t["x.forge"], b);
            Assert.Contains("Nothing was changed", Assert.Throws<RefusalException>(() => ForgeFile.Open(t["x.forge"], FileShare.Read)).Message);
        }
        Refused(null, 10);                                              // cut short
        Refused(b => b[0] = 0);                                         // not a forge
        Refused(b => b[9] = 28);                                        // another version
        Refused(b => BitConverter.TryWriteBytes(b.AsSpan(0x456), 0x446L));   // its directory names itself as the next
        Refused(b => BitConverter.TryWriteBytes(b.AsSpan(0x476 + 28), 3UL)); // two entries with one ID
        Refused(b => b[0x41A] = 9);                                     // the header counts more than there are
        File.WriteAllBytes(t["x.forge"], []);
        Assert.Throws<RefusalException>(() => ForgeFile.Open(t["x.forge"], FileShare.Read));
    }

    [Fact]
    public void A_refusal_among_files_read_at_once_comes_out_as_itself() =>
        Assert.Equal("DATA", Assert.Throws<RefusalException>(() => ForgeFile.Each(Enumerable.Range(0, 50), i => { if (i % 2 == 0) throw new RefusalException("DATA", "x"); })).Code);

    [Fact]
    public void A_forge_that_something_else_has_open_is_refused()
    {
        using var t = new Temp();
        File.WriteAllBytes(t["a.forge"], Tool(9, E(3, 100)));
        using var held = File.Open(t["a.forge"], FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        Assert.Equal("BUSY", Assert.Throws<RefusalException>(() => ForgeFile.Open(t["a.forge"], FileShare.None)).Code);
    }
}

public class FormatTests
{
    static byte[] Be16(params int[] v) => v.SelectMany(x => new[] { (byte)(x >> 8), (byte)x }).ToArray();
    static byte[] Be32(uint v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v];
    const string Letters = "abcdeB ";

    /// <summary>A package record: the dictionary is <see cref="Letters"/>; <paramref name="blob"/> gives what follows the dictionary, told where it starts.</summary>
    /// <param name="blocks">the number of blocks it states; the high half of the first one's base follows it</param>
    /// <param name="words">the dictionary's entries, instead of the letters</param>
    static byte[] Package(int tokens, int blocks, Func<int, byte[]> blob, (int A, int B)[]? words = null)
    {
        words ??= [.. Letters.Select(c => ((int)c, 0))]; byte[] head = [.. Be16(tokens, words.Length + 1), .. Be32(0), .. words.SelectMany(w => Be16(w.A, w.B)), .. Be16(blocks, 0)], b = [.. head, .. blob(head.Length)], prefix = new byte[13 + 1 + 41];
        BitConverter.TryWriteBytes(prefix, LocalizationPackage.RecordType); prefix[8] = 1; prefix[12] = (byte)'P';
        BitConverter.TryWriteBytes(prefix.AsSpan(4), prefix.Length + b.Length - 14); BitConverter.TryWriteBytes(prefix.AsSpan(prefix.Length - 4), b.Length);
        return [.. prefix, .. b];
    }

    /// <summary>The game's form: block 100 with 100 'ab', 105 'c'; block 200 with 200 'dd', 203 'e'.</summary>
    static byte[] Games() => Package(254, 2, at =>
    {
        int idx0 = at + 6 + 12 + 4, idx1 = idx0 + 8, data = idx1 + 8;
        return [.. Be16(100), .. Be32((uint)data), .. Be32((uint)idx0), .. Be32(200), .. Be32((uint)data + 3), .. Be32((uint)idx1), .. Be16(1, 2, 5, 3), .. Be16(1, 2, 3, 3), 0, 1, 2, 3, 3, 4];
    });

    /// <summary>A mod tool's form: the same four texts, a block each.</summary>
    static byte[] Tools() => Package(255, 4, at =>
    {
        (uint Id, byte[] T)[] l = [(100, [0, 1]), (105, [2]), (200, [3, 3]), (203, [4])];
        int q = at + 6 + 12 * 3 + 4; var idx = l.Select(x => { int i = q; q += 8 + x.T.Length; return (uint)i; }).ToArray();
        var o = new List<byte>([.. Be16(100), .. Be32(idx[0] + 8)]);
        for (int i = 0; i < 3; i++) o.AddRange([.. Be32(idx[i]), .. Be32(l[i + 1].Id), .. Be32(idx[i + 1] + 8)]);
        o.AddRange(Be32(idx[3]));
        foreach (var x in l) o.AddRange([.. Be16(0, x.T.Length), .. Be32(0), .. x.T]);
        return [.. o];
    });

    [Theory, InlineData(false), InlineData(true)]
    public void A_text_goes_into_either_form_and_comes_out_again(bool tools)
    {
        var x = tools ? Tools() : Games(); var p = LocalizationPackage.Parse(x);
        Assert.Equal([100u, 105, 200, 203], p.Ids);
        Assert.Equal(["ab", "c", "dd", "e"], p.Ids.Select(i => p.TextOf(i)));
        p.Insert(204, "Bed"); p.Insert(150, "a B");
        var q = LocalizationPackage.Parse(p.Encode());
        Assert.Equal([100u, 105, 150, 200, 203, 204], q.Ids);
        Assert.Equal(["ab", "c", "a B", "dd", "e", "Bed"], q.Ids.Select(i => q.TextOf(i)));
        // the game finds them all, and nothing else
        Assert.Equal(["ab", "c", "a B", "dd", "e", "Bed"], q.Ids.Select(i => GameTexts.Of(p.Encode(), i))); Assert.Null(GameTexts.Of(x, 204)); Assert.Null(GameTexts.Of(x, 99)); Assert.Null(GameTexts.Of(x, 101));
        q.Remove(150); q.Remove(204);
        Assert.Equal(x, q.Encode());
        // as an older version left a mod tool's: two blocks more than it states. It is read whole, and right again once it is written; more than there are is not of the form
        var old = p.Encode(); int k = old.AsSpan().IndexOf(Be16(tools ? 6 : 2, 0, 100)); Assert.Equal(tools ? 6 : 2, old[k + 1]);
        old[k + 1] = (byte)(tools ? 4 : 1); Assert.Null(GameTexts.Of(old, 204)); var again = LocalizationPackage.Parse(old); Assert.Equal("Bed", again.TextOf(204)); Assert.Equal(p.Encode(), again.Encode()); old[k + 1] = 9; Assert.Throws<InvalidDataException>(() => LocalizationPackage.Parse(old));
        Assert.Throws<InvalidDataException>(() => q.Insert(205, "Z"));   // a character the package's dictionary doesn't have
        Assert.Throws<InvalidDataException>(() => LocalizationPackage.Parse(x[..^1]));
    }

    /// <summary>An older mod tool's form: several texts to a block, and the texts of each block right behind its index and four zero bytes.</summary>
    internal static byte[] Grouped(params (uint Id, byte[] T)[][] blocks) => Package(255, blocks.Length, at =>
    {
        // (the package's helper has written the high half of the first ID already)
        int q = at - 2 + 12 * blocks.Length; var rows = new List<byte>(); var rest = new List<byte>();
        foreach (var l in blocks)
        {
            int data = q + 4 * l.Length + 4, end = 0; rows.AddRange([.. Be32(l[0].Id), .. Be32((uint)data), .. Be32((uint)q)]); rest.AddRange(Be16(l.Length - 1));
            for (int i = 0; i < l.Length; i++) { end += l[i].T.Length; rest.AddRange(Be16(end)); if (i + 1 < l.Length) rest.AddRange(Be16((int)(l[i + 1].Id - l[0].Id))); }
            rest.AddRange([.. Be32(0), .. l.SelectMany(x => x.T)]); q = data + end;
        }
        return [.. rows.Skip(2), .. rest];
    });
    static readonly (uint, byte[])[][] Three = [[(100, [0, 1]), (105, [2]), (110, [3])], [(200, [3, 3])], [(203, [4]), (300, [0]), (301, [1, 2, 5])]];

    [Fact]
    public void An_older_tools_form_with_several_texts_to_a_block_is_read_changed_and_given_back()
    {
        var x = Grouped(Three); (uint Id, string T)[] was = [(100, "ab"), (105, "c"), (110, "d"), (200, "dd"), (203, "e"), (300, "a"), (301, "bcB")];
        Assert.All(was, w => Assert.Equal(w.T, GameTexts.Of(x, w.Id)));     // the made-up one is one that the game reads
        var p = LocalizationPackage.Parse(x); Assert.Equal(was.Select(w => w.Id), p.Ids); Assert.Equal(was.Select(w => w.T), p.Ids.Select(i => p.TextOf(i))); Assert.Equal(x, p.Encode());
        // behind the last text, between two blocks, and in the middle of one; each is found as the game looks it up, and so is every text from before
        (uint Id, string T)[] more = [(302, "Bed"), (70_000, "a Bed"), (150, "a B"), (107, "ee"), (250, "Be"), (201, "c c")]; foreach (var (id, t) in more) p.Insert(id, t);
        var y = p.Encode(); Assert.All(was.Concat(more), w => Assert.Equal(w.T, GameTexts.Of(y, w.Id))); Assert.Null(GameTexts.Of(y, 303)); Assert.Null(GameTexts.Of(y, 106));
        var q = LocalizationPackage.Parse(y); Assert.Equal(was.Concat(more).Select(w => w.Id).Order(), q.Ids); Assert.Equal(y, q.Encode());
        foreach (var (id, _) in more) q.Remove(id); Assert.Equal(x, q.Encode());
        // a text of the mod's own taken out: the first of a block, one in the middle, a block's only one
        var r = LocalizationPackage.Parse(x); foreach (uint id in new uint[] { 100, 300, 200 }) r.Remove(id); var z = r.Encode(); Assert.Equal([105u, 110, 203, 301], LocalizationPackage.Parse(z).Ids); Assert.Equal(["c", "d", "e", "bcB"], new uint[] { 105, 110, 203, 301 }.Select(i => GameTexts.Of(z, i)));
        // one that has only one block; and one with a block per text is the form there was
        var one = Grouped(Three[0]); var o = LocalizationPackage.Parse(one); o.Insert(204, "Bed"); Assert.Equal("Bed", GameTexts.Of(o.Encode(), 204)); o.Remove(204); Assert.Equal(one, o.Encode());
        Assert.Equal(Tools(), Grouped([(100, [0, 1])], [(105, [2])], [(200, [3, 3])], [(203, [4])]));
    }

    [Fact]
    public void Only_exactly_that_form_is_taken()
    {
        var x = Grouped(Three); void Refused(byte[] b) => Assert.Throws<InvalidDataException>(() => LocalizationPackage.Parse(b)); int first = 55 + 8 + 4 * Letters.Length + 2 + 12 * 3;
        byte[] Changed(int at, byte to) { var b = (byte[])x.Clone(); Assert.NotEqual(to, b[at]); b[at] = to; return b; }
        // something in the four bytes; another size; a place in a row that isn't the block's; cut short; something behind it
        Refused(Changed(first + 12 + 3, 1)); Refused(Changed(first + 11, 5)); Refused(Changed(first - 1, 9)); Refused(x[..^1]); Refused([.. x, 0]);
        // numbers that would be written back the same and yet can't be: an ID behind the next one, a text that begins behind the next one or behind the block, a block that begins inside the one before
        Assert.Equal([0, 2, 0, 2, 0, 5, 0, 3, 0, 10, 0, 4], x[first..(first + 12)]);
        Refused(Changed(first + 5, 20)); Refused(Changed(first + 9, 4)); Refused(Changed(first + 3, 4)); Refused(Changed(first + 7, 9)); Assert.Equal(200, x[first - 36 + 15]); Refused(Changed(first - 36 + 15, 105));
        // an ID that is there twice: the game takes the last one, so this isn't damage, and is told apart from it
        Assert.Contains("the ID 0x69 is there twice", Assert.Throws<InvalidDataException>(() => LocalizationPackage.Parse(Changed(first + 9, 5))).Message);
        // the helper goes by a signed difference, as the game does: blocks half the numbers apart hide each other
        var far = Grouped([(100, [0])], [(0x9000_0000, [1])]); Assert.Null(GameTexts.Of(far, 100)); Assert.Null(GameTexts.Of(far, 0x9000_0000));
        // two blocks of the game's own form, the second with one text: its texts begin where the older tool's would, and it is still the game's
        var g = Package(254, 2, at => { int idx0 = at - 2 + 24, idx1 = idx0 + 8, data = idx1 + 4; return [.. Be16(100), .. Be32((uint)data), .. Be32((uint)idx0), .. Be32(200), .. Be32((uint)data + 3), .. Be32((uint)idx1), .. Be16(1, 2, 5, 3), .. Be16(0, 2), 0, 1, 2, 3, 3]; });
        var p = LocalizationPackage.Parse(g); Assert.Equal(["ab", "c", "dd"], p.Ids.Select(i => p.TextOf(i))); Assert.Equal(g, p.Encode());
    }

    [Fact]
    public void A_text_that_doesnt_fit_into_the_last_block_begins_a_new_one()
    {
        // the last block begins at 200: it ends with 65,735
        var x = Games(); var p = LocalizationPackage.Parse(x); foreach (var (id, t) in new[] { (65_735u, "a"), (65_736u, "Bed"), (65_737u, "c"), (65_738u, "dd") }) p.Insert(id, t);
        var y = p.Encode(); static string?[] Read(byte[] r, params uint[] ids) => [.. ids.Select(i => GameTexts.Of(r, i))]; Assert.Equal(["e", "a", "Bed", "c", "dd", null], Read(y, 203, 65_735, 65_736, 65_737, 65_738, 65_739));
        // taken out in any order: the first of a block, the only one of a block; then the package is as it was
        var q = LocalizationPackage.Parse(y); q.Remove(65_736); Assert.Equal(["a", null, "c", "dd"], Read(q.Encode(), 65_735, 65_736, 65_737, 65_738)); q.Remove(65_738); q.Remove(65_737); q.Remove(65_735); Assert.Equal(x, q.Encode());
    }

    [Fact]
    public void A_dictionary_whose_entries_double_each_other_is_refused_before_it_fills_the_memory()
    {
        // 'a', then each entry the one before twice: the last stands for half a million
        var x = Package(254, 1, at => { int idx = at + 6 + 4, data = idx + 8; return [.. Be16(100), .. Be32((uint)data), .. Be32((uint)idx), .. Be16(1, 1, 5, 2), 3, 19]; }, [('a', 0), .. Enumerable.Range(1, 19).Select(i => (i, i))]);
        var p = LocalizationPackage.Parse(x); Assert.Equal("aaaaaaaa", p.TextOf(100)); Assert.Contains("too long", Assert.Throws<InvalidDataException>(() => p.TextOf(105)).Message);
    }

    [Fact]
    public void A_datafile_with_nothing_in_its_first_part_is_none()
    {
        var h = new byte[60]; BitConverter.TryWriteBytes(h, CompressedFileData.Magic); h[10] = 3; h[15] = 1; h[19] = 16;
        Assert.Equal("it isn't a datafile", Assert.Throws<InvalidDataException>(() => Unpacked.IdsOf(new MemoryStream(h), null!)).Message);
    }

    [Fact]
    public void A_language_with_many_characters_has_fewer_one_byte_tokens()
    {
        // 4 one-byte tokens, so 'e', 'B' and ' ' (4, 5, 6) are the byte 4 and what is over
        var x = Package(4, 1, at => { int idx = at + 6 + 4, data = idx + 8; return [.. Be16(100), .. Be32((uint)data), .. Be32((uint)idx), .. Be16(1, 2, 3, 6), 0, 1, 4, 1, 4, 0]; });
        var p = LocalizationPackage.Parse(x); Assert.Equal(["ab", "Be"], p.Ids.Select(i => p.TextOf(i)));
        p.Insert(120, "a Bed"); var q = LocalizationPackage.Parse(p.Encode()); Assert.Equal(["ab", "Be", "a Bed"], q.Ids.Select(i => q.TextOf(i)));
        q.Remove(120); Assert.Equal(x, q.Encode());
    }

    [Fact]
    public void A_preload_table_with_stored_chunks_anywhere_is_read()
    {
        static byte[] List(ulong target) => [0, 0, 1, 0, .. BitConverter.GetBytes(target), 1, 0, 0];
        var t = new PrefetchTable(); for (ulong i = 1; i < 4000; i++) t.Rows[i] = List(i % 7);
        var plain = CompressedFileData.DecompressDefault(t.ToPayload());
        var o = new MemoryStream(); var w = new BinaryWriter(o); w.Write(CompressedFileData.Magic); w.Write((short)3); w.Write((byte)0); w.Write(0x8000);
        for (int at = 0; at < plain.Length; at += 0x8000) { var s = plain.AsSpan(at, Math.Min(0x8000, plain.Length - at)); w.Write((byte)0); w.Write(s.Length); w.Write(s); }
        Assert.True(plain.Length > 0x8000);
        Assert.True(PrefetchTable.Same(t, PrefetchTable.FromPayload(o.ToArray())));
        Assert.Throws<InvalidDataException>(() => PrefetchTable.FromPayload(o.ToArray()[..^3]));
    }

    [Fact]
    public void A_mod_tools_block_and_trailer_stay_as_found()
    {
        byte[] rec = [1, 0, 0, 0, 12, 0, 0, 0, 1, 0, 0, 0, (byte)'x', 0, .. BitConverter.GetBytes(77UL), 1, 2, 3, 4], block = new byte[30], tail = [9, 8, 7];
        block[0] = 0x5D; block[^12] = 30;
        var p = DatafileCodec.Build([new DatafileRecord { Id = 77, Type = 1, Name = "x", Bytes = rec }], block, tail);
        var d = Datafile.Read(77, "x", "y", p, null);
        Assert.Equal(block, d.ToolBlock); Assert.Equal(tail, d.Trailer); Assert.Equal(rec, d.Recs.Single().Bytes);
        Assert.Equal(p, d.Payload());
        p[15] = 0xFF;
        Assert.Equal("DATA", Assert.Throws<RefusalException>(() => Datafile.Read(77, "x", "y", p, null)).Code);
    }

    [Fact]
    public void Records_and_their_slots_go_beside_those_of_their_type()
    {
        static DatafileRecord R(ulong id, uint type) => new() { Id = id, Type = type, Bytes = [.. BitConverter.GetBytes(type), 12, 0, 0, 0, 0, 0, 0, 0, 0, .. BitConverter.GetBytes(id), 0, 0, 0, 0] };
        ulong mine = Recipe.Copies[0].Item; (ushort, ulong)[] slots = [(1, 900), (3, 5), (1, 20), (1, 10), (1, 30)];
        byte[] body = [.. BitConverter.GetBytes(1UL), 0, 0, 0, 0, 0, .. BitConverter.GetBytes(slots.Length), .. slots.SelectMany(s => (byte[])[.. BitConverter.GetBytes(s.Item1), .. BitConverter.GetBytes(s.Item2)])];
        var reg = new DatafileRecord { Id = 1, Type = 0x5768183B, Bytes = [.. BitConverter.GetBytes(0x5768183Bu), .. BitConverter.GetBytes(body.Length), 0, 0, 0, 0, 0, .. body] };
        var d = new Datafile { Recs = [reg, R(900, 8), R(20, 7), R(10, 7), R(30, 9)] };
        // beside the record of its type with the next smaller ID, wherever that stands
        Items.Register(d, [R(mine, 7)]); Assert.Equal([1UL, 900, 20, mine, 10, 30], d.Recs.Select(r => r.Id));
        Assert.Equal([900UL, 5, 20, mine, 10, 30], Enumerable.Range(0, 6).Select(i => BitConverter.ToUInt64(d.Recs[0].Bytes, d.Recs[0].Bytes.Length - 60 + 10 * i + 2)));
        Assert.Equal(2, Items.Unregister(d));
        Assert.Equal(reg.Bytes, d.Recs[0].Bytes);
        Assert.Throws<InvalidDataException>(() => Items.Register(d, [R(mine, 1234)]));
        // a mod's record that stands by itself among others doesn't count, unless there is no other; several keep their order
        ulong next = Recipe.Copies[1].Item; DatafileRecord[] l = [R(1, 6), R(50, 7), R(3, 9), R(10, 7), R(20, 7), R(4, 8)]; Assert.Equal(4, Items.Home(l, 7, mine)); Assert.Equal(3, Items.Home(l, 7, 5)); Assert.Equal(2, Items.Home(l, 9, mine)); Assert.Equal(-1, Items.Home(l, 1234, mine)); Assert.Equal(-1, Items.Home(l, 6, mine)); Assert.Equal(3, Items.Home(l, 7, mine, r => r.Id != 20));
        Items.Register(d, [R(next, 7), R(mine, 7)]); Assert.Equal([1UL, 900, 20, .. new ulong[] { mine, next }.Order(), 10, 30], d.Recs.Select(r => r.Id));
    }

    [Fact]
    public void A_file_of_its_own_is_listed_beside_the_games_like_it_in_the_registry_and_in_the_preload_list()
    {
        ulong a = Recipe.Slots[0].Unlock, b = Recipe.Slots[1].Unlock; if (a > b) (a, b) = (b, a);
        static Datafile D(params (ushort, ulong)[] slots)
        {
            byte[] body = [.. BitConverter.GetBytes(1UL), 0, 0, 0, 0, 0, .. BitConverter.GetBytes(slots.Length), .. slots.SelectMany(s => (byte[])[.. BitConverter.GetBytes(s.Item1), .. BitConverter.GetBytes(s.Item2)])];
            return new Datafile { Recs = [new DatafileRecord { Id = 1, Type = 0x5768183B, Bytes = [.. BitConverter.GetBytes(0x5768183Bu), .. BitConverter.GetBytes(body.Length), 0, 0, 0, 0, 0, .. body] }] };
        }
        static ulong[] Slots(Datafile d) { var x = d.Recs[0].Bytes; int n = (x.Length - 13 - 17) / 10; return Enumerable.Range(0, n).Select(i => BitConverter.ToUInt64(x, x.Length - 10 * n + 10 * i + 2)).ToArray(); }
        static byte[] List(params ulong[] ids) => PrefetchTable.With(new byte[4], ids.Select(PrefetchTable.Plain).ToList());
        static ulong[] Ids(byte[] list) => PrefetchTable.Items(list).Select(i => i.Target).ToArray();
        const ushort own = 0x0101; const ulong high = 1UL << 60;
        // the run of files that ascend by ID around the game's file 50; another run begins with 7; 3 stands in the container
        var was = D((1, 3), (own, 40), (own, 50), (own, high), (own, 7), (own, 8)); var d = D((1, 3), (own, 40), (own, 50), (own, high), (own, 7), (own, 8));
        var list = Items.RegisterFiles(d, List(40, 50, high, 7, 8, 999), [(b, 50), (a, 50)]);
        Assert.Equal([3UL, 40, 50, a, b, high, 7, 8], Slots(d)); Assert.Equal([40UL, 50, a, b, high, 7, 8, 999], Ids(list));
        Assert.Equal(2, Items.Unregister(d)); Assert.Equal(was.Recs[0].Bytes, d.Recs[0].Bytes);
        // before all of them; at the end of a run; and where a mod tool has left the neighbour out of the list, after the one before that
        d = D((own, high), (own, high + 1)); Assert.Equal([a, high, high + 1], Ids(Items.RegisterFiles(d, List(high, high + 1), [(a, high + 1)]))); Assert.Equal([a, high, high + 1], Slots(d));
        d = D((own, 40), (own, 50), (own, 7)); Assert.Equal([40UL, a, 7], Ids(Items.RegisterFiles(d, List(40, 7), [(a, 40)]))); Assert.Equal([40UL, 50, a, 7], Slots(d));
        // no place: nothing is changed
        d = D((1, 3), (own, 40)); byte[] x = d.Recs[0].Bytes; Assert.Throws<InvalidDataException>(() => Items.RegisterFiles(d, List(40), [(a, 50)])); Assert.Throws<InvalidDataException>(() => Items.RegisterFiles(d, List(7), [(a, 40)])); Assert.Same(x, d.Recs[0].Bytes);
    }

    [Fact]
    public void A_preload_table_whose_lists_a_mod_tool_has_sorted_is_the_same()
    {
        static PrefetchTable Table(params ulong[] ids) { var t = new PrefetchTable(); t.Rows[5] = PrefetchTable.With(new byte[4], ids.Select(PrefetchTable.Plain).ToList()); return t; }
        Assert.True(PrefetchTable.Same(Table(9, 30, 2), Table(2, 9, 30))); Assert.False(PrefetchTable.Exact(Table(9, 30, 2), Table(2, 9, 30)));
        Assert.False(PrefetchTable.Same(Table(9, 30, 2), Table(2, 9, 31))); Assert.False(PrefetchTable.Same(Table(9, 9, 2), Table(9, 2, 2))); Assert.False(PrefetchTable.Same(Table(9, 2), Table(9)));
        var other = Table(2, 9); other.Rows[5][^3] = 4; Assert.False(PrefetchTable.Same(Table(2, 9), other));
    }

    [Fact]
    public void The_belts_records_count_as_in_place_only_beside_others_of_their_type()
    {
        ulong a = Recipe.Slots[0].Item, b = Recipe.Slots[1].Item; static Datafile D(params (ulong Id, uint Type)[] l) => new() { Id = 9, Name = "x", Recs = [.. l.Select(r => Make.Thing(r.Id, r.Type, "r"))] };
        Assert.True(Items.AmongTheirs(D((1, 7), (2, 8), (3, 7)))); Assert.True(Items.AmongTheirs(D((1, 7), (a, 7), (b, 8), (2, 8)))); Assert.True(Items.AmongTheirs(D((a, 7), (1, 7)))); Assert.True(Items.AmongTheirs(D((1, 7), (a, 7))));
        Assert.False(Items.AmongTheirs(D((1, 7), (2, 8), (a, 7)))); Assert.False(Items.AmongTheirs(D((1, 7), (2, 8), (b, 8), (a, 7)))); Assert.False(Items.AmongTheirs(D((1, 7), (a, 9), (2, 8), (b, 8))));
    }

    [Fact]
    public void An_unlock_record_is_copied_for_another_item()
    {
        static byte[] Rec(uint type, string name, byte[] body) => TemplateRecord.SetLen([.. BitConverter.GetBytes(type), 0, 0, 0, 0, .. BitConverter.GetBytes(name.Length), .. Encoding.ASCII.GetBytes(name), 0, .. body]);
        byte[] Lock(string name, ulong id, byte owned, ulong ui, ulong target) => Rec(Unlock.Type, name, [.. BitConverter.GetBytes(id), .. BitConverter.GetBytes(Unlock.Type), 1, owned, 0, 0, .. BitConverter.GetBytes(ui), 0, .. BitConverter.GetBytes(77UL), .. new byte[12], .. BitConverter.GetBytes(target), .. Enumerable.Repeat((byte)9, 16)]);
        byte[] Ui(string name, ulong id, uint text, ulong picture) => Rec(Unlock.UiType, name, [.. BitConverter.GetBytes(id), .. BitConverter.GetBytes(Unlock.UiType), 1, 2, .. BitConverter.GetBytes(0x81A7045Du), .. BitConverter.GetBytes(text), .. BitConverter.GetBytes(2), .. "ab"u8.ToArray().SelectMany(c => new byte[] { c, 0 }), 0, 0, 0, .. BitConverter.GetBytes(picture), 5]);
        var t = Lock("Bag", 5, 1, 6, 7); Assert.Equal(new Unlock.Record(5, true, 6, 77, 7), Unlock.Parse(t));
        Assert.Equal(Lock("Another bag", 50, 1, 60, 70), Unlock.Copy(t, "Another bag", 50, 60, 70)); Assert.Throws<InvalidDataException>(() => Unlock.Copy(Lock("Bag", 5, 0, 6, 7), "x", 1, 2, 3)); Assert.Null(Unlock.Parse(t[..^1]));
        var u = Ui("Bag UI", 6, 100, 200); Assert.Equal(Ui("Its UI", 60, 101, 201), Unlock.CopyUi(u, "Its UI", 60, 101, 201)); Assert.False(Unlock.IsUi(t)); Assert.False(Unlock.IsUi(u[..^7]));
    }

    [Fact]
    public void A_colours_group_of_unlocks_is_copied_with_the_belts_colour_alone()
    {
        static byte[] Group(string name, ulong id, byte flag, byte a, byte b, params ulong[] members) => TemplateRecord.SetLen([.. BitConverter.GetBytes(Unlock.GroupType), 0, 0, 0, 0, .. BitConverter.GetBytes(name.Length), .. Encoding.ASCII.GetBytes(name), 0, .. BitConverter.GetBytes(id),
            .. BitConverter.GetBytes(Unlock.GroupType), 1, flag, 0, 0, .. BitConverter.GetBytes(0x111UL), 0, .. BitConverter.GetBytes(0x222UL), .. new byte[9], a, b, .. BitConverter.GetBytes(members.Length), .. members.SelectMany(m => (byte[])[0, .. BitConverter.GetBytes(m)]), .. Enumerable.Repeat((byte)7, 16)]);
        var g = Group("GearPaint_Black", 5, 0, 1, 1, 50, 51, 52); Assert.Equal([50UL, 51, 52], Unlock.Members(g)); Assert.Equal(Group("Its group", 60, 1, 0, 0, 61), Unlock.CopyGroup(g, "Its group", 60, 61));
        Assert.Null(Unlock.Members(g[..^1])); Assert.Throws<InvalidDataException>(() => Unlock.CopyGroup(g[..^9], "x", 1, 2)); Assert.All(Recipe.Colours, c => Assert.True(Recipe.Own(c.Group))); Assert.Equal(2 * Recipe.Colours.Length, Recipe.Colours.SelectMany(c => new[] { c.Group, c.NewPattern }).Distinct().Count());
    }

    [Fact]
    public void Every_record_keeps_its_number_and_new_ones_come_last()
    {
        static DatafileRecord R(ulong id, byte b = 0) => new() { Id = id, Type = 7, Bytes = [b] };
        ulong x = Recipe.Slots[0].Table, y = Recipe.Slots[1].Table, z = Recipe.Slots[2].Table, gone = Recipe.Slots[3].Table;
        static Parts P(params DatafileRecord[] l) => new() { Dbc = new() { Id = 1 }, Boot = new() { Id = 2 }, English = new() { Id = 3 }, Templates = new() { [9] = new Datafile { Id = 9, Recs = [.. l] } } };
        // a mod tool has put a slot's table among the game's records, and one of the game's twice
        var was = P(R(10), R(x), R(11), R(11, 1), R(y), R(12)); var now = P(R(10), R(11), R(11, 1), R(12), R(z), R(y), R(x, 5));
        now.InOrderOf(was); var l = now.Templates[9].Recs;
        Assert.Equal([10UL, x, 11, 11, y, 12, z], l.Select(r => r.Id)); Assert.Equal(5, l[1].Bytes[0]); Assert.Equal([0, 1], [l[2].Bytes[0], l[3].Bytes[0]]);
        // fewer of the game's than there were, and more
        now = P(R(10), R(x)); now.InOrderOf(was); Assert.Equal([10UL, x], now.Templates[9].Recs.Select(r => r.Id));
        now = P(R(10), R(11), R(x)); now.InOrderOf(P(R(x), R(10))); Assert.Equal([x, 10UL, 11], now.Templates[9].Recs.Select(r => r.Id));
        // one of this program's that isn't wanted any more goes
        now = P(R(10), R(11)); now.InOrderOf(P(R(10), R(gone), R(11))); Assert.Equal([10UL, 11], now.Templates[9].Recs.Select(r => r.Id));
        // in the container of items each stands where it was put when a new one comes in, and when an older version had it at the end; else it stays where it is among its type
        static Parts D(params DatafileRecord[] l) => new() { Dbc = new() { Id = 1, Recs = [.. l] }, Boot = new() { Id = 2 }, English = new() { Id = 3 } }; static DatafileRecord O(ulong id) => new() { Id = id, Type = 8, Bytes = [0] };
        now = D(R(10), R(x), R(z), R(11), O(12)); now.InOrderOf(D(R(10), R(11), R(x), O(12))); Assert.Equal([10UL, x, z, 11, 12], now.Dbc.Recs.Select(r => r.Id));
        now = D(R(10), R(x), R(11), O(12)); now.InOrderOf(D(R(10), R(11), O(12), R(x))); Assert.Equal([10UL, x, 11, 12], now.Dbc.Recs.Select(r => r.Id));
        now = D(R(10), R(x), R(11), O(12)); now.InOrderOf(D(R(10), R(11), R(x), O(12))); Assert.Equal([10UL, 11, x, 12], now.Dbc.Recs.Select(r => r.Id));
    }

    [Fact]
    public void The_look_keys_list_is_read_with_a_name_and_without()
    {
        // a group of roots and one of a belt's key; the record as the game has it, without a name
        byte[] head = [.. BitConverter.GetBytes(LookRegistry.RecordId), .. BitConverter.GetBytes(0xFFC5A970u), 1, .. BitConverter.GetBytes(0)];
        DatafileRecord Named(string name) { byte[] b = [.. BitConverter.GetBytes(0xFFC5A970u), 0, 0, 0, 0, .. BitConverter.GetBytes(name.Length), .. Encoding.ASCII.GetBytes(name), 0, .. head]; return new() { Id = LookRegistry.RecordId, Type = 0xFFC5A970, Name = name, Bytes = b }; }
        byte[] Full(string name)
        {
            // (an empty list is no list: built by adding to the head alone)
            var o = new MemoryStream(); var w = new BinaryWriter(o); uint h = 0; void Obj(uint c) { w.Write(0xF8000000u | h++); w.Write(0u); w.Write(c); }
            w.Write(Named(name).Bytes); foreach (var (id, key, parent) in new[] { (1UL, 100u, 0u), (2UL, 200u, 100u) }) { w.Write((byte)0); w.Write(id); w.Write(0x0196529Fu); w.Write((byte)1); w.Write(1); Obj(0xA31AA51D); w.Write(key); w.Write(parent); w.Write((byte)0); }
            w.Write(1); Obj(0x569068DB); w.Write(100u); w.Write((byte)1); Obj(TemplateRecord.KeyListClass); w.Write(1); Obj(TemplateRecord.KeyMarker); w.Write(200u);
            var x = o.ToArray(); BitConverter.TryWriteBytes(x.AsSpan(13 + name.Length + 13), 2); return TemplateRecord.SetLen(x);
        }
        foreach (var name in new[] { "", "0000000000000BD6", "x" }) { var r = LookRegistry.Parse(Full(name)); Assert.Equal([1UL, 2UL], r.Groups.Select(g => g.EditorId)); Assert.Equal(Full(name), r.Serialize()); r.InsertRoot(300, 100); r.AddGroup(9, 1, [new(400, 300, 1)]); Assert.Equal(3, LookRegistry.Parse(r.Serialize()).Groups.Count); }
        // the file a mod tool unpacks it to is named after its ID: that is no name
        var file = Unpacked.ToFile(new DatafileRecord { Id = LookRegistry.RecordId, Type = 0xFFC5A970, Name = "", Bytes = Full("") });
        foreach (var n in new[] { "0000000000000BD6", "0000000000000bd6", "unnamed" }) { var r = Unpacked.Record(file, n); Assert.Equal("", r.Name); Assert.Equal(Full(""), r.Bytes); }
        Assert.Equal("0000000000000BD7", Unpacked.Record(file, "0000000000000BD7").Name);
    }

    [Fact]
    public void The_belts_ids_are_their_own_and_apart()
    {
        Assert.DoesNotContain(Recipe.OtherToolMarks, Recipe.Own);
        var ids = Recipe.All.SelectMany(b => new[] { b.Item, b.Ui, b.Tag, b.Table, b.Editor, b.Unlock, b.UnlockUi }).Concat(Recipe.Copies.SelectMany(b => Enumerable.Range(0, 64).Select(b.Chain))).Concat(Recipe.Colours.Select(c => c.NewPattern))
            .Concat(Enumerable.Range(0, 17).Select(Recipe.Solid)).Concat([Recipe.ColourTable, Recipe.ColourEditor]).ToList();
        Assert.All(ids, i => Assert.True(Recipe.Own(i))); Assert.Equal(ids.Count, ids.Distinct().Count());
        // (a picture for each slot, and one that Standard, Basic and Raid share)
        Assert.Equal(99, Recipe.Slots.Length); Assert.Equal(100, Recipe.Tiles.Distinct().Count()); Assert.Equal(99, Recipe.Slots.Select(b => b.Tile).Distinct().Count()); Assert.Equal([Recipe.Standard.Tile], Recipe.Copies.Select(b => b.Tile).Distinct()); Assert.DoesNotContain(Recipe.Slots, b => b.Tile == Recipe.Standard.Tile); Assert.All(Recipe.Slots, b => Assert.True(b.Colours)); Assert.False(Recipe.Standard.Colours); Assert.DoesNotContain(Recipe.Tiles, t => Recipe.Own(t) || Recipe.Tiles.Contains(t + 1));
        Assert.Equal((2 + Recipe.MostSlots) * 4 + 94 + 1, Recipe.AllKeys.Count);      // each belt's look key, root and two cases, the colours', their root: none twice
        Assert.Equal(["Belt (standard)", "Belt Basic", "Belt Raid", "Belt slot 01", "Belt slot 02"], Recipe.With([2, 1]).Select(b => b.Text).Order(StringComparer.Ordinal));
        Assert.Equal(94, Recipe.Colours.Length); Assert.False(Recipe.Own(Recipe.Dbc)); Assert.DoesNotContain(0u, Recipe.AllKeys);
    }

    [Fact]
    public void Another_version_of_the_games_dll_is_never_loaded() =>
        Assert.Equal("OODLE", Assert.Throws<RefusalException>(() => { using var t = new Temp(); File.WriteAllText(t[OodleDecompressor.DllName], "another version"); OodleDecompressor.Load(t.Dir); }).Code);
}

/// <summary>The files written one after the other, the notes, and the backup a player may ask for.</summary>
public class StoreTests
{
    static readonly string[] Names = ["a.forge", "b.forge"];
    static (Temp T, Store S) Start() { var t = new Temp(); var s = new Store(t.Dir); s.Create(); foreach (var n in Names) File.WriteAllText(t[n], "old " + n); return (t, s); }

    [Fact]
    public void What_stops_a_file_says_what_was_done_before_it()
    {
        foreach (var at in Names)
        {
            var done = new List<string>(); var ex = Assert.Throws<RefusalException>(() => Patcher.InTurn(Names.Select(n => (n, (Action)(() => { if (n == at) throw new RefusalException("BUSY", "It's open."); done.Add(n); }))), "2", _ => false));
            Assert.Equal("BUSY", ex.Code); Assert.Equal(at == "b.forge", ex.Message.Contains("type 2")); Assert.Equal(at == "a.forge", ex.Message.Contains("Nothing was changed")); Assert.Equal(at == "b.forge" ? ["a.forge"] : [], done);
        }
        Assert.Equal("DISK", Assert.Throws<RefusalException>(() => Patcher.InTurn([("a.forge", () => throw new IOException("gone"))], "1", _ => false)).Code);
        // undoing it failed too: never "nothing was changed"
        var half = Assert.Throws<RefusalException>(() => Patcher.InTurn([("a.forge", () => throw new IOException("gone"))], "1", n => n == "a.forge")).Message; Assert.Contains("Start this program again before you play. It puts a.forge back", half); Assert.DoesNotContain("Nothing was changed", half);
    }

    [Fact]
    public void A_link_in_the_place_of_a_file_or_the_folder_is_refused()
    {
        var (t, s) = Start(); using var _ = t; using var far = new Temp(); s.NoLink(Names); s.Forget();
        Temp.Link("/J", s.Folder, far.Dir);
        Assert.True(Directory.Exists(s.Folder)); Assert.Equal("LINK", Assert.Throws<RefusalException>(() => s.NoLink(Names)).Code); Directory.Delete(s.Folder);
    }

    [Fact]
    public void The_notes_are_kept_and_go_with_the_belts()
    {
        using var t = new Temp(); var s = new Store(t.Dir); s.Create(); Assert.Null(s.Read());
        s.Save(new Saved("1", "ab", [1, 2])); s.Give(new Given(3, "belt", "x")); Assert.Equal([1, 2], s.Read()!.Slots); Assert.Single(s.Converted());
        Assert.False(s.Clean()); s.Forget(); Assert.Null(s.Read()); Assert.False(Directory.Exists(s.Folder));
        s.Create(); File.WriteAllText(Path.Combine(s.Folder, "state.json"), "{ not json"); Assert.Null(s.Read());
    }

    /// <summary>Files for an unpacked folder as a run leaves them: one new, one in the place of another, one to delete.</summary>
    static (Store S, string Folder, string Fresh, string Changed, string Old) Made(Temp t, bool @out)
    {
        var s = new Store(t.Dir); string folder = t["unpacked"], fresh = Path.Combine(Patcher.P01, "1_-_New.data"), changed = Path.Combine(Patcher.P01, "2_-_Mine.data"), old = Path.Combine(folder, Patcher.P01, "3_-_Old.data");
        Directory.CreateDirectory(Path.Combine(s.ExportFolder, Patcher.P01)); Directory.CreateDirectory(Path.Combine(folder, Patcher.P01)); foreach (var f in new[] { fresh, changed }) File.WriteAllText(Path.Combine(s.ExportFolder, f), "belts " + f);
        File.WriteAllText(Path.Combine(folder, changed), "before"); File.WriteAllText(old, "old"); File.WriteAllLines(s.DeletePath, [old]); s.Wait(new Pending(folder, @out, 2, []));
        return (s, folder, fresh, changed, old);
    }

    [Fact]
    public void The_files_for_the_unpacked_folder_are_looked_for_there_until_they_have_arrived()
    {
        using var t = new Temp(); var (s, folder, fresh, changed, old) = Made(t, false); var w = s.Waiting!;
        var (made, missing, left) = s.Arrived(w); Assert.Equal(2, made); Assert.Equal([fresh, changed], missing); Assert.Equal([Path.Combine(Patcher.P01, "3_-_Old.data")], left);
        // copied somewhere else, or only a part, such as with "Skip" for the one that is there: still missing
        File.Copy(Path.Combine(s.ExportFolder, fresh), Path.Combine(folder, fresh)); Assert.Equal([changed], s.Arrived(w).Missing);
        File.Copy(Path.Combine(s.ExportFolder, changed), Path.Combine(folder, changed), true); File.Delete(old); (_, missing, left) = s.Arrived(w); Assert.Empty(missing.Concat(left));
        s.DropExport(); Assert.Null(s.Waiting); Assert.False(Directory.Exists(s.Folder));
    }

    [Fact]
    public void Files_for_the_unpacked_folder_go_all_at_once_or_not_at_all()
    {
        // a player's PowerShell stands in the folder, as HOW TO COPY has it: nothing is deleted, and what is to be done stays known
        using var t = new Temp(); var (s, _, _, _, _) = Made(t, true); int all = Directory.GetFiles(s.ExportFolder, "*", SearchOption.AllDirectories).Length; Directory.CreateDirectory(s.ExportPart); File.WriteAllText(Path.Combine(s.ExportPart, "new"), "new");
        var start = new System.Diagnostics.ProcessStartInfo("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command", "'here'; [Console]::ReadLine()"]) { WorkingDirectory = s.ExportFolder, CreateNoWindow = true, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true };
        using (var shell = System.Diagnostics.Process.Start(start)!)
        {
            Assert.Equal("here", shell.StandardOutput.ReadLine()); Assert.Equal("OUTPUT", Assert.Throws<RefusalException>(s.DropExport).Code); Assert.Equal("OUTPUT", Assert.Throws<RefusalException>(s.ShowExport).Code);
            Assert.Equal(all, Directory.GetFiles(s.ExportFolder, "*", SearchOption.AllDirectories).Length); Assert.NotNull(s.Waiting); shell.StandardInput.WriteLine(); shell.WaitForExit();
        }
        // killed between the two names: they count again; then the new ones take their place
        Directory.Move(s.ExportFolder, Path.Combine(s.Folder, "unpacked.old")); Assert.Null(s.Waiting); Directory.CreateDirectory(s.ExportPart); s.Clean(); Assert.NotNull(s.Waiting); Assert.False(Directory.Exists(s.ExportPart));
        Directory.CreateDirectory(s.ExportPart); File.WriteAllText(Path.Combine(s.ExportPart, "new"), "new"); s.ShowExport(); Assert.Equal(["new"], Directory.GetFiles(s.ExportFolder).Select(Path.GetFileName)); Assert.Null(s.Waiting); Assert.False(Directory.Exists(Path.Combine(s.Folder, "unpacked.old")));
    }

    [Fact]
    public void What_takes_the_belts_out_of_the_unpacked_folder_stays_when_they_are_out_of_the_game()
    {
        using var t = new Temp(); var (s, _, _, _, _) = Made(t, true); s.Save(new Saved("1", null, [1])); s.Forget(); Assert.NotNull(s.Waiting); Assert.True(File.Exists(s.DeletePath)); Assert.Null(s.Read());
        using var u = new Temp(); (s, _, _, _, _) = Made(u, false); s.Forget(); Assert.Null(s.Waiting); Assert.False(Directory.Exists(s.ExportFolder));
    }

    [Fact]
    public void The_report_keeps_the_last_ten_runs_newest_first()
    {
        // what an older version left there may name any folder: it goes
        using var t = new Temp(); new Store(t.Dir).Create(); File.WriteAllText(new Store(t.Dir).DetailsPath, "GRB Belts 0.7\r\nDISK: a file in the folder Private\r\n");
        for (int i = 1; i <= 12; i++) { var s = new Store(t.Dir); Assert.True(s.Details([$"run {i}", TextTable.DetailsRun("add"), "half"])); if (i == 1) Assert.DoesNotContain("Private", File.ReadAllText(s.DetailsPath)); Assert.True(s.Details([$"run {i}", TextTable.DetailsRun("add"), "whole"])); }
        var l = File.ReadAllLines(new Store(t.Dir).DetailsPath); Assert.Equal(Enumerable.Range(3, 10).Reverse().Select(i => $"run {i}"), l.Where(x => x.StartsWith("run "))); Assert.DoesNotContain("half", l); Assert.Equal(9, l.Count(x => x.StartsWith("---")));
    }

    static (Patcher P, List<ForgeFile> Files, List<string> Said) Forges(Temp t)
    {
        foreach (var (n, size) in new[] { ("a.forge", 100), ("b.forge", 70_000) }) File.WriteAllBytes(t[n], ForgeTests.Tool(50, ForgeEntry.New(3, 7, "e", 5, new byte[size])));
        var said = new List<string>(); return (new Patcher(t.Dir, said.Add, () => [], _ => null), Names.Select(n => ForgeFile.Open(t[n], FileShare.None)).ToList(), said);
    }

    [Fact]
    public void A_backup_holds_the_files_given_and_no_others()
    {
        using var t = new Temp(); using var to = new Temp(); File.WriteAllText(t["DataPC.forge"], "x"); var (p, files, _) = Forges(t);
        p.Keep(to[@"new\folder"], [files[1]], 0); foreach (var f in files) f.Dispose();
        Assert.Equal(["b.forge"], Directory.EnumerateFiles(to[@"new\folder"]).Select(Path.GetFileName)); Assert.Equal(File.ReadAllBytes(t["b.forge"]), File.ReadAllBytes(to[@"new\folder\b.forge"]));
    }

    [Fact]
    public void A_backup_never_goes_into_the_game_folder_nor_over_a_file()
    {
        using var t = new Temp(); using var to = new Temp(); var (p, files, _) = Forges(t); File.WriteAllText(to["b.forge"], "an older backup");
        string Refused(string folder) { var ex = Assert.Throws<RefusalException>(() => p.Keep(folder, files, 0)); Assert.Equal("BACKUP", ex.Code); Assert.Contains("Nothing was changed", ex.Message); return ex.Message; }
        foreach (var f in new[] { t.Dir, t.Dir.ToUpperInvariant() + "\\", t[@"deep\er"], t[Store.FolderName], to[@"..\" + Path.GetFileName(t.Dir)], @"\\?\" + t.Dir }) Assert.Contains("game's", Refused(f));
        Assert.Contains("the whole path", Refused("backup")); Assert.Contains("the whole path", Refused(@"C:backup")); Refused(to["a<b"]);
        Assert.Contains("there's already a b.forge in it", Refused(to.Dir)); Assert.Equal("an older backup", File.ReadAllText(to["b.forge"])); Assert.Single(Directory.EnumerateFileSystemEntries(to.Dir));
        foreach (var f in files) f.Dispose(); Assert.False(Directory.Exists(t["deep"]));
        // what fails halfway leaves no half backup: the second file can't be read any more
        (p, files, _) = Forges(t); files[1].Dispose(); Assert.ThrowsAny<Exception>(() => p.Keep(to["x"], files, 0)); Assert.False(Directory.Exists(to["x"])); files[0].Dispose();
        // what a copy cut short has left is no backup, and stands in nobody's way
        Directory.CreateDirectory(to["x"]); File.WriteAllText(to[@"x\a.forge.part"], "ha"); (p, files, _) = Forges(t); p.Keep(to["x"], files, 0); foreach (var f in files) f.Dispose();
        Assert.Equal(["a.forge", "b.forge"], Directory.EnumerateFiles(to["x"]).Select(Path.GetFileName).Order());
    }

    [Fact]
    public void A_backup_is_remembered_and_used_again_only_while_it_is_the_same_files()
    {
        using var t = new Temp(); using var to = new Temp(); var (p, files, said) = Forges(t); var s = new Store(t.Dir); s.Create();
        p.Keep(to["x"], files, 0); var k = s.Backup!; Assert.True(k.Whole && k.Made); Assert.Equal(["a.forge", "b.forge"], k.Files.Select(f => f.Name)); Assert.Equal(files.Sum(f => f.Length), k.Size);
        // the next run on the same files: nothing is copied; the notes of the belts going leave this one
        Assert.True(s.MayUse(to["x"] + "\\")); Assert.False(s.MayUse(to.Dir)); Assert.Null(p.NoBackupIn(to["x"], Names)); File.SetLastWriteTimeUtc(to[@"x\a.forge"], DateTime.UnixEpoch); p.Keep(to["x"], files, 0);
        Assert.Contains("It's still up to date.", said); Assert.Equal(DateTime.UnixEpoch, File.GetLastWriteTimeUtc(to[@"x\a.forge"])); s.Forget(); Assert.NotNull(s.Backup); foreach (var f in files) f.Dispose();
        // as large, but another file: refused, and the backup stays as it is
        var was = File.ReadAllBytes(to[@"x\b.forge"]); var y = File.ReadAllBytes(t["b.forge"]); y[^40_000] ^= 1; File.WriteAllBytes(t["b.forge"], y); files = Names.Select(n => ForgeFile.Open(t[n], FileShare.None)).ToList();
        Assert.Contains("isn't of your game files as they are now",Assert.Throws<RefusalException>(() => p.Keep(to["x"], files, 0)).Message); Assert.Equal(was, File.ReadAllBytes(to[@"x\b.forge"])); foreach (var f in files) f.Dispose();
        // another size: its folder is taken like any other; deleted by the player, it is forgotten
        File.AppendAllText(t["b.forge"], "x"); Assert.False(s.MayUse(to["x"])); Assert.Contains("there's already a", p.NoBackupIn(to["x"], Names));
        Directory.Delete(to["x"], true); Assert.Null(s.Backup); s.Forget(); Assert.False(Directory.Exists(s.Folder));
    }

    [Fact]
    public void An_older_backup_is_told_of_and_stays_known_when_a_new_one_fails()
    {
        using var t = new Temp(); using var to = new Temp(); var (p, files, said) = Forges(t); var s = new Store(t.Dir); s.Create(); p.Keep(to["x"], files, 0);
        Assert.Equal("SPACE", Assert.Throws<RefusalException>(() => p.Keep(to["y"], files, long.MaxValue / 2)).Code); Assert.Equal(to["x"], s.Backup!.Folder); Assert.DoesNotContain(said, m => m.Contains("older backup"));
        p.Keep(to["y"], files, 0); Assert.Equal(to["y"], s.Backup!.Folder); Assert.Contains(said, m => m.Replace(Window.NoBreak, ' ').StartsWith($"You also have an older backup in {to["x"]} (")); foreach (var f in files) f.Dispose();
    }

    [Fact]
    public void A_file_with_a_real_name_beside_an_unfinished_backup_is_never_taken_for_a_part_of_it()
    {
        using var t = new Temp(); using var to = new Temp(); var s = new Store(t.Dir); s.Create(); File.WriteAllText(to["a.forge"], "the player's"); File.WriteAllText(to["b.forge.part"], "ab"); var k = new Kept(to.Dir, false, true, [new("a.forge", 12, ""), new("b.forge", 2, "")]);
        Assert.Equal([to["b.forge.part"]], k.There); Assert.True(s.DropBackup(k)); Assert.Equal("the player's", File.ReadAllText(to["a.forge"]));
    }

    [Fact]
    public void What_is_left_of_a_backup_cut_short_is_found_and_deleted_and_nothing_else()
    {
        using var t = new Temp(); using var to = new Temp(); var s = new Store(t.Dir); s.Create(); Directory.CreateDirectory(to["x"]);
        File.WriteAllText(to[@"x\a.forge.part"], "ha"); File.WriteAllText(to[@"x\mine.part"], "the player's"); var k = new Kept(to["x"], false, true, [new("a.forge", 9, ""), new("b.forge", 9, "")]); s.NoteBackup(k);
        Assert.Equal([to[@"x\a.forge.part"]], s.Backup!.There); Assert.Equal(2, s.Backup.Size); Assert.False(s.MayUse(to["x"])); Assert.True(s.DropBackup(k)); Assert.Equal([to[@"x\mine.part"]], Directory.GetFiles(to["x"])); Assert.Null(s.Backup);
        // the folder goes too when this program made it, and nothing is in it
        File.Delete(to[@"x\mine.part"]); File.WriteAllText(to[@"x\a.forge.part"], "ha"); Assert.True(s.DropBackup(k with { Made = false })); Assert.True(Directory.Exists(to["x"])); File.WriteAllText(to[@"x\a.forge.part"], "ha"); Assert.True(s.DropBackup(k)); Assert.False(Directory.Exists(to["x"]));
    }

    [Fact]
    public void A_backup_that_doesnt_fit_is_refused_before_anything_is_copied()
    {
        using var t = new Temp(); using var to = new Temp(); var (p, files, _) = Forges(t);
        Assert.Equal("SPACE", Assert.Throws<RefusalException>(() => p.Keep(to["x"], files, long.MaxValue / 2)).Code); Assert.False(Directory.Exists(to["x"])); foreach (var f in files) f.Dispose();
    }
}

/// <summary>By itself: it drops every file the program has open, also those of other tests.</summary>
[CollectionDefinition("alone", DisableParallelization = true)]
public class Alone;

[Collection("alone")]
public class ClosingTests
{
    [Fact]
    public void Closing_the_window_deletes_a_file_that_is_still_being_written_but_no_finished_one()
    {
        using var t = new Temp(); File.WriteAllText(t["a.forge"], "old"); var s = new Store(t.Dir); s.Create();
        // finished: another name now
        using (var o = HalfDone.Create(t["a.forge.part"])) o.Write("new"u8); File.Move(t["a.forge.part"], t["a.forge"], true);
        using var half = HalfDone.Create(t["b.forge.part"]); half.Write(new byte[100_000]); half.Flush(); HalfDone.Folder(s.ExportPart); Directory.CreateDirectory(s.ExportPart); File.WriteAllText(Path.Combine(s.ExportPart, "x"), "x");
        Assert.True(HalfDone.Drop()); half.Dispose(); Assert.False(File.Exists(t["b.forge.part"])); Assert.False(Directory.Exists(s.ExportPart)); Assert.Equal("new", File.ReadAllText(t["a.forge"])); Assert.False(HalfDone.Drop());
    }
}

public class AppTests
{
    static (int Code, string Said) Run(string typed, IReadOnlyList<string> running, List<string> found, params string[] args)
    {
        var o = new StringWriter(); int c = new App(new StringReader(typed), o, () => running, () => found).Run(args); return (c, o.ToString());
    }

    [Fact]
    public void The_game_folder_is_checked_asked_for_and_never_touched_while_the_game_runs()
    {
        using var t = new Temp();
        Assert.Contains("(code FOLDER)", Run("", [], [], t.Dir, "check").Said);
        var asked = Run("nowhere\n\nC:\\\n", [], [t.Dir]);
        Assert.Equal(1, asked.Code); Assert.Contains("I couldn't find your game.", asked.Said); Assert.Contains("(code FOLDER)", asked.Said);
        File.WriteAllText(t[Patcher.P01], "x"); File.WriteAllText(t[Patcher.DataPc], "x");
        Assert.Contains("(code RUNNING)", Run("", ["GRB.exe"], [t.Dir + "\\", t.Dir], "add").Said);
        Assert.Equal(2, Run("", [], [], "a", "b").Code);
        Assert.Contains("(code OODLE)", Run("", [], [], t.Dir, "add").Said);
        Assert.Equal(2, Directory.EnumerateFileSystemEntries(t.Dir).Count());
    }

    static Temp Folder() { var t = new Temp(); foreach (var n in new[] { Patcher.P01, Patcher.R01, Patcher.DataPc }) File.WriteAllText(t[n], "x"); new Store(t.Dir).Create(); return t; }

    [Fact]
    public void Files_an_earlier_run_left_for_the_unpacked_folder_go_and_are_never_told_of_as_this_runs()
    {
        // the files that take the belts out, left over; now the belts are added, and the player has no unpacked folder or can't find it
        foreach (bool locked in new[] { false, true })
            foreach (string typed in new[] { "\n", "a\nb\nc\n" })
            {
                using var t = Folder(); var s = new Store(t.Dir); Directory.CreateDirectory(Path.Combine(s.ExportFolder, Patcher.P01)); string list = Path.Combine(s.ExportFolder, TextTable.FileDelete); File.WriteAllText(list, "x");
                using var held = locked ? File.Open(list, FileMode.Open, FileAccess.Read, FileShare.None) : null;
                var o = new StringWriter(); var app = new App(new StringReader(typed), o, () => [], () => []); var p = new Patcher(t.Dir, _ => { }, () => [], _ => null);
                app.ForFolder(p, [1], null, false); app.Stays(p); Assert.DoesNotContain(TextTable.StaysTitle, o.ToString()); Assert.Equal(locked, File.Exists(list));
            }
    }

    [Fact]
    public void A_write_the_last_run_didnt_finish_is_undone_and_told_of_at_the_next_start_and_an_older_versions_half_files_go()
    {
        using var t = Folder(); var s = new Store(t.Dir); var forge = ForgeTests.Tool(4, ForgeEntry.New(3, 7, "e", 5, [1, 2, 3])); File.WriteAllBytes(t[Patcher.R01], forge); File.WriteAllText(Path.Combine(s.Folder, Patcher.P01 + ".new"), "half");
        using (var f = ForgeFile.Open(t[Patcher.R01], FileShare.Read)) s.Begin(new Journal(Patcher.R01, f.HeaderAt, f.Length, f.Length, Convert.ToHexString(f.Header), Convert.ToHexString(f.Header), "00", f.Print(f.Length), null, f.Written)); File.AppendAllText(t[Patcher.R01], "half a part");
        var r = Run("\n", [], [t.Dir]); Assert.Contains("The last run didn't finish. The file it was changing is back to how it was.", r.Said); Assert.Contains("(code OODLE)", r.Said); Assert.Equal(1, r.Code); Assert.Equal(forge, File.ReadAllBytes(t[Patcher.R01]));
        Assert.Equal(3, Directory.EnumerateFileSystemEntries(t.Dir).Count()); Assert.DoesNotContain("didn't finish", Run("\n", [], [t.Dir]).Said);
    }

    [Fact]
    public void What_is_left_of_an_unfinished_backup_is_told_of_at_the_next_start_and_goes_with_a_yes()
    {
        using var t = Folder(); using var to = new Temp(); var s = new Store(t.Dir); string part = to[Patcher.P01 + ".part"];
        void Left() { File.WriteAllText(part, "half"); s.Create(); s.NoteBackup(new Kept(to.Dir, false, false, [new(Patcher.P01, 9, "")])); }
        Left(); Assert.DoesNotContain("backup", Run("", [], [], t.Dir, "check").Said);
        // no answer: asked again next time; Enter: it stays, and isn't told of again; yes: gone
        var r = Run("", [], [], t.Dir, "add"); Assert.Contains("An earlier backup didn't finish", r.Said); Assert.Contains($", in {to.Dir}:", r.Said); Assert.Contains($"  {Path.GetFileName(part)}\r\n", r.Said); Assert.NotNull(s.Backup);
        Assert.Contains("OK, it stays.", Run("\n\n", [], [], t.Dir, "add").Said); Assert.True(File.Exists(part)); Assert.DoesNotContain("earlier backup", Run("\n", [], [], t.Dir, "add").Said);
        Left(); Assert.Contains("Deleted.", Run("yes\n\n", [], [], t.Dir, "add").Said); Assert.False(File.Exists(part)); Assert.True(Directory.Exists(to.Dir));
    }

    [Fact]
    public void A_backup_from_before_is_offered_again()
    {
        using var t = Folder(); using var to = new Temp(); var s = new Store(t.Dir); foreach (var n in new[] { Patcher.P01, Patcher.R01 }) File.WriteAllText(to[n], "x");
        s.NoteBackup(new Kept(to.Dir, true, false, [new(Patcher.P01, 1, "a"), new(Patcher.R01, 1, "b")]));
        var r = Run("1\n\n", [], [], t.Dir, "add"); Assert.Contains($"You already have a backup in {to.Dir}. Press Enter to use it", r.Said); Assert.Contains("OK. The backup is made", r.Said);
        File.WriteAllText(t[Patcher.P01], "changed since"); Assert.DoesNotContain("already have a backup", Run("1\n\n", [], [], t.Dir, "add").Said);
    }

    [Fact]
    public void How_to_install_tells_nobody_to_take_the_mod_out_of_a_folder_unpacked_fresh()
    {
        var x = App.HowToInstall("Belt", Recipe.Slots[25], null, "Kept.", "Step two.", "my folder", null); Assert.StartsWith("HOW TO INSTALL 'Belt' IN BELT SLOT 26", x); Assert.Contains("2. Step two.", x); Assert.Contains("\r\n3. Don't rename any files. Next to this text file, there are folders with names that begin with DataPC. Copy these folders into my folder. If Windows asks, choose Replace.", x); Assert.Contains("\r\n2. Don't rename any files.", App.HowToInstall("Belt", Recipe.Slots[25], null, "Kept.", null, "my folder", null));
        // the menu in the game shows the slot's own name
        Assert.Contains("in the second row. Pick Belt slot 26.\r\n", x); Assert.Contains("in the second row. Pick Wolf Belt.\r\n", App.HowToInstall("Belt", Recipe.Slots[25], "Wolf Belt", "Kept.", null, "my folder", null));
        Assert.Contains("You can keep that, but", x); Assert.Contains("Leave the belt's files in your unpacked folder, or the next repack takes the belt out again.", x); Assert.DoesNotContain("the same name", x);
        Assert.Contains("Step 2 gives you a folder called 46_-_T.data. The number in front can be another one on your PC. If it is, find this folder next to this text file and give it the same name", App.HowToInstall("Belt", Recipe.Slots[25], null, "", "", null, "46_-_T.data"));
        Assert.All(x.Split("\r\n"), l => Assert.InRange(l.Length, 0, 200));
    }

    [Fact]
    public void Another_version_of_the_games_dll_is_no_question_of_taking_out() { using var t = Folder(); Assert.DoesNotContain(TextTable.FoundTryRemove, Run("\n", [], [], t.Dir).Said); }

    [Fact]
    public void A_report_can_be_sent_on_and_names_no_folder_but_the_games()
    {
        using var t = Folder(); using var to = new Temp(); File.WriteAllText(t[OodleDecompressor.DllName], "another version"); var r = Run($"1\n{to["my backup"]}\n", [], [], t.Dir, "add"); Assert.Contains("(code OODLE)", r.Said);
        string x = File.ReadAllText(new Store(t.Dir).DetailsPath); Assert.StartsWith($"GRB Belts {Patcher.Version}, ", x); Assert.Contains($"Game folder: {t.Dir}", x); Assert.Contains("this run: add", x); Assert.DoesNotContain(to.Dir, x);
        var app = new App(new StringReader(""), new StringWriter(), () => [], () => []); Assert.Equal(@"a file in <the user's folder>\Desktop\x.txt", app.Shareable("a file in C" + @":\Users\Some One\Desktop\x.txt"));
        // however the player typed the folder
        app._patcher = new Patcher(t.Dir, _ => { }, () => [], _ => null); foreach (var typed in new[] { to["Some One"].Replace('\\', '/'), to[@"x\..\Some One"], to["Some One"] + "\\" }) { app.Hide(typed, "<there>"); Assert.Equal(@"<there>\y and <there>", app.Shareable(to[@"Some One\y"] + " and " + Path.TrimEndingDirectorySeparator(typed))); }
    }

    [Fact]
    public void Only_the_last_step_of_making_a_belt_ready_says_done_and_the_warnings_say_what_helps()
    {
        // (LOADOUT has no belts, so nothing may send the player there; the readme says the same)
        Assert.Equal("First put on Belt (standard) in the game. To do that, open CUSTOMIZE, then GEAR SKINS, then Belts. Do the same in every outfit you've saved in CUSTOMIZE that has Belt Basic, Belt Raid or a belt from a slot. You can't wear these belts once they're out of the game.", TextTable.RemoveFirst);
        string first = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(Temp.Readme()), @"\s+", " "); Assert.Contains("1. In the game, open CUSTOMIZE, then GEAR SKINS, then Belts, and put on Belt (standard). " + TextTable.RemoveFirst[TextTable.RemoveFirst.IndexOf("Do the same")..] + " If the game won't start any more, skip this step.", first);
        Assert.StartsWith("DONE. ", TextTable.ConvertDone("a", "b", 1, "c")); Assert.DoesNotContain("DONE", TextTable.NeedDone("Belt slot 03")); Assert.Contains("repack", TextTable.FoundGone);
    }

    [Fact]
    public void Sizes_are_given_as_Windows_shows_them() { Assert.Equal("52.1 GB", App.Size(55_959_158_784)); Assert.Equal("256 MB", App.Size(256L << 20)); }

    [Fact]
    public void A_second_start_on_the_same_game_is_refused_while_the_first_runs()
    {
        using var t = Folder(); string journal = Path.Combine(new Store(t.Dir).Folder, Patcher.P01 + ".undo.json");
        using var asked = new ManualResetEventSlim(); using var go = new ManualResetEventSlim();
        var first = new Thread(() => new App(new Waits(asked, go), new StringWriter(), () => [], () => []).Run([t.Dir, "remove"])); first.Start();
        Assert.True(asked.Wait(10_000)); new Store(t.Dir).Create();
        File.WriteAllText(journal, "the first one's");
        var r = Run("", [], [], t.Dir + "\\", "check");
        go.Set(); first.Join();
        Assert.Contains("(code TWICE)", r.Said); Assert.True(File.Exists(journal));
    }

    /// <summary>A player who hasn't typed anything yet.</summary>
    sealed class Waits(ManualResetEventSlim asked, ManualResetEventSlim go) : TextReader { public override string? ReadLine() { asked.Set(); go.Wait(10_000); return null; } }

    [Fact]
    public void Taking_out_asks_for_the_typed_yes()
    {
        using var t = new Temp(); File.WriteAllText(t[Patcher.P01], "x"); File.WriteAllText(t[Patcher.DataPc], "x");
        // (the first answer is the backup's)
        foreach (var typed in new[] { "", "\n", "\n\n", "\ny\n", "yes\nno\n" }) { var r = Run(typed, [], [], t.Dir, "remove"); Assert.Equal(1, r.Code); Assert.Contains("Nothing was changed.", r.Said); Assert.DoesNotContain("Reading your files", r.Said); }
        Assert.Contains("Reading your files", Run("\nYES\n", [], [], t.Dir, "remove").Said);
    }

    [Fact]
    public void The_backup_is_asked_for_first_with_both_ways_and_never_for_a_look()
    {
        using var t = Folder(); using var to = new Temp(); File.WriteAllText(to[Patcher.P01], "an older backup"); File.WriteAllText(t[OodleDecompressor.DllName], "another version");
        var r = Run("\n", [], [], t.Dir); int ask = r.Said.IndexOf("Do you want a backup", StringComparison.Ordinal); Assert.InRange(ask, r.Said.IndexOf("Game folder:", StringComparison.Ordinal), r.Said.IndexOf("Looking for the belt slots", StringComparison.Ordinal));
        Assert.Contains("  1      Yes, make one", r.Said); Assert.Contains("  2      " + TextTable.BackupMyself, r.Said);
        foreach (var c in new[] { "check", "convert" }) Assert.DoesNotContain("backup", Run("", [], [], t.Dir, c).Said);
        // the reason of a refusal goes to a file that the window names; a look prints it and writes nothing
        Assert.Contains("details.txt", r.Said); Assert.Contains("OODLE: ", File.ReadAllText(new Store(t.Dir).DetailsPath)); Directory.Delete(new Store(t.Dir).Folder, true);
        Assert.DoesNotContain("details.txt", Run("", [], [], t.Dir, "check").Said); Assert.False(Directory.Exists(new Store(t.Dir).Folder));
        // a folder that can't take it is said at once, and asked for again; then it is remembered
        r = Run($"1\nbackup\n{t.Dir}\n{to.Dir}\n{to["new"]}\n", [], [], t.Dir, "add"); Assert.Contains("it needs the whole path", r.Said); Assert.Contains("it can't be in the game's folder", r.Said); Assert.Contains($"there's already a {Patcher.P01} in it", r.Said); Assert.Contains("OK. The backup is made", r.Said); Assert.Contains("(code OODLE)", r.Said);
        // wanted, and no folder given: nothing goes on without it
        Assert.Contains("(code BACKUP)", Run("1\nbackup\n", [], [], t.Dir, "add").Said); Assert.Contains("(code OODLE)", Run("1\n\n", [], [], t.Dir, "add").Said);
        // a "yes" isn't a no: asked again
        r = Run($"yes\n1\n{to["new"]}\n", [], [], t.Dir, "add"); Assert.Contains("Please type 1 or 2, or press Enter for no backup.", r.Said); Assert.Contains("OK. The backup is made", r.Said);
        r = Run("2\n\n", [], [], t.Dir, "add"); Assert.Contains("Copy the folders", r.Said); Assert.Contains(Path.Combine(t.Dir, "Extracted"), r.Said); Assert.Contains("(code OODLE)", r.Said);
    }
}

using System.Text;
using GrbBelts;
using GrbBelts.Formats;
using Xunit;

namespace GrbBelts.Tests;

/// <summary>Look tables made here, in the form of the game's: columns, rows with a key of their own and a key list, and the trailer.</summary>
static class Make
{
    public const uint Male = 0x0060FEE0, Female = 0x568CB8A1, Visual = Recipe.VisualClass, Skeleton = Recipe.SkeletonClass, Sub = TemplateRecord.BuildTableType;
    public const ulong MaleBody = 0x9000000001, FemaleBody = 0x9000000002, MaleSkeleton = 0x9000000003, FemaleSkeleton = 0x9000000004;

    public sealed record R(uint Lone, float Weight, uint[] Keys, params (uint Slot, uint Class, ulong Id)[] Elements);

    public static DatafileRecord Table(ulong id, string name, (uint Slot, uint Class)[] columns, params R[] rows)
    {
        var o = new MemoryStream(); var w = new BinaryWriter(o, Encoding.ASCII); uint h = 0xF8000000;
        void Object(uint cls) { w.Write(h++); w.Write(0u); w.Write(cls); }
        w.Write(id); w.Write(Sub); w.Write((byte)1); w.Write(columns.Length);
        foreach (var (slot, cls) in columns)
        {
            Object(0x36839608); w.Write(5u); Object(0x3C00B2E0); w.Write(new byte[6]);
            w.Write(slot); w.Write(new byte[5]); w.Write(id); w.Write(new byte[9]); w.Write(cls); w.Write(new byte[18]);
        }
        w.Write(rows.Length);
        foreach (var r in rows)
        {
            Object(TemplateRecord.CaseClass); w.Write(r.Weight); w.Write((byte)1); w.Write(id);
            Object(TemplateRecord.KeyMarker); w.Write(r.Lone);
            Object(TemplateRecord.KeyListClass); w.Write(r.Keys.Length); foreach (var k in r.Keys) { Object(TemplateRecord.KeyMarker); w.Write(k); }
            w.Write(r.Elements.Length); foreach (var (slot, cls, el) in r.Elements) { w.Write(slot); w.Write(cls); w.Write((ushort)0); w.Write(0x12u); w.Write((ushort)0); w.Write((byte)0); w.Write(el); }
        }
        w.Write((byte)0); Object(TemplateRecord.KeyListClass); w.Write(0u); w.Write(new byte[5]); w.Write(id); w.Write(new byte[6]); w.Write((ushort)1); w.Write(0u);
        return Record(id, Sub, name, o.ToArray());
    }

    /// <summary>A record from its body, which begins with its ID.</summary>
    public static DatafileRecord Record(ulong id, uint type, string name, byte[] body) =>
        new() { Id = id, Type = type, Name = name, Bytes = [.. BitConverter.GetBytes(type), .. BitConverter.GetBytes(body.Length), .. BitConverter.GetBytes(name.Length), .. Encoding.ASCII.GetBytes(name), 0, .. body] };

    /// <summary>A model, skeleton part or the like that names others.</summary>
    public static DatafileRecord Thing(ulong id, uint type, string name, params ulong[] names) => Record(id, type, name, [.. BitConverter.GetBytes(id), .. BitConverter.GetBytes(type), 1, .. names.SelectMany(BitConverter.GetBytes)]);

    public static DatafileRecord Bones(ulong id, string name, params uint[] bones) =>
        Record(id, Skeleton, name, [.. BitConverter.GetBytes(id), .. BitConverter.GetBytes(Skeleton), 1, .. bones.SelectMany((b, i) => (byte[])[.. BitConverter.GetBytes(0xF8000000u + (uint)i), 0, 0, 0, 0, .. BitConverter.GetBytes(0x95741049u), .. BitConverter.GetBytes(b)])]);

    /// <summary>A skeleton part as the game's: each bone with the place in the list of the one above it (-1: none). The first one's rotation in the model is a quarter turn; the others stand where they do.</summary>
    public static DatafileRecord Rig(ulong id, string name, params (uint Bone, int Above)[] bones)
    {
        var o = new MemoryStream(); var w = new BinaryWriter(o); w.Write(id); w.Write(Skeleton); w.Write((byte)1);
        void Four(params float[] l) { foreach (var f in l) w.Write(f); }
        for (int i = 0; i < bones.Length; i++)
        {
            w.Write(0xF8000000u + (uint)i); w.Write(0u); w.Write(0x95741049u); w.Write(bones[i].Bone);
            if (bones[i].Above < 0) w.Write((byte)3); else { w.Write((byte)2); w.Write(0xF8000000u + (uint)bones[i].Above); w.Write(0u); }
            w.Write((byte)3); Four(0, 0, 1, 0); Four(0, 0, MathF.Sqrt(0.5f), MathF.Sqrt(0.5f)); Four(0, 0, 0, 0); Four(0, 0, 0, 1); w.Write(new byte[24]);
        }
        return Record(id, Skeleton, name, o.ToArray());
    }
    /// <summary>Where a bone of such a part stands on the one above it: the position and the rotation.</summary>
    public static float[] Place(byte[] x, uint bone, int from = 32)
    {
        int at = Enumerable.Range(0, x.Length - 4).Single(i => BitConverter.ToUInt32(x, i) == bone) + 4; for (int k = 0; k < 2; k++) at += x[at] == 2 ? 9 : 1;
        float F(int i) => BitConverter.ToSingle(x, at + from + 4 * i); return [F(0), F(1), F(2), F(4), F(5), F(6), F(7)];
    }

    /// <summary>A model that hangs on these bones.</summary>
    public static DatafileRecord Hung(ulong id, string name, params uint[] bones) =>
        Record(id, 0x415D9568, name, [.. BitConverter.GetBytes(id), .. BitConverter.GetBytes(0x415D9568u), 1, .. bones.SelectMany((b, i) => (byte[])[.. BitConverter.GetBytes(0xF8000000u + (uint)i), 0, 0, 0, 0, .. BitConverter.GetBytes(0x9EF0E7A1u), .. BitConverter.GetBytes(b), .. new byte[60], .. BitConverter.GetBytes(1f), 1, 1])]);

    /// <summary>The game's table a belt's is made from: a row per body with its body, a look and its skeleton.</summary>
    public static DatafileRecord Figure() => Table(Recipe.FigureTable, "Figure", [(1, Visual), (3, Skeleton), (2, Sub)],
        new(11, 1, [Male], (2, Sub, MaleBody), (1, Visual, 0x77), (3, Skeleton, MaleSkeleton)), new(12, 0, [Female], (2, Sub, FemaleBody), (1, Visual, 0x78), (3, Skeleton, FemaleSkeleton)));
}

public class TableTests
{
    static string Rows(byte[] x) => string.Join(" | ", TemplateRecord.Cases(x).Select(c => $"{c.Lone:X} [{string.Join(",", c.Keys.Select(k => k.ToString("X")))}] {TemplateRecord.Weight(x, c)} " + string.Join(" ", c.Elements.Select(e => $"{e.Slot}:{e.Id:X}"))));

    [Fact]
    public void A_belts_row_leaves_the_games_holster_out_and_the_games_row_alone()
    {
        var t = Make.Table(5, "parts", [(1, Make.Skeleton)], new Make.R(0xAA, 1, [], (1, Make.Skeleton, 100), (3, Make.Skeleton, Recipe.ThighHolster), (4, Make.Skeleton, 101))).Bytes;
        var thigh = new HashSet<ulong> { Recipe.ThighHolster };
        var y = TemplateRecord.AppendKeyed(t, TemplateRecord.Cases(t)[0], 0xB1, 0xC1, thigh);
        y = TemplateRecord.AppendKeyed(y, TemplateRecord.Cases(y)[0], 0xB2, 0xC2, thigh);
        Assert.Equal("AA [] 1 1:64 3:1C13D42FE7B 4:65 | B1 [C1] 0 1:64 4:65 | B2 [C2] 0 1:64 4:65", Rows(y));
        Assert.True(TemplateRecord.HandlesPlain(y));
        Assert.Equal(t, TemplateRecord.Strip(y, 5, new HashSet<uint> { 0xB1, 0xB2 }, new HashSet<uint>(), new HashSet<ulong>()));
        Assert.Throws<InvalidDataException>(() => TemplateRecord.AppendKeyed(y, TemplateRecord.Cases(y)[0], 0xB2, 0xC3, thigh));    // a row with that key is there
        Assert.Throws<InvalidDataException>(() => TemplateRecord.AppendKeyed(y, TemplateRecord.Cases(y)[1], 0xB3, 0xC3, thigh));    // not the row for everyone
    }

    [Theory]
    [InlineData("the game's", 1, true, 2, 0)]
    [InlineData("without the holster, as a mod has it", 0, true, 0, 1)]
    [InlineData("a mod's holster in its place, which is that mod's matter", 2, true, 0, 1)]
    [InlineData("a mod's holster beside the game's", 4, true, 2, 1)]
    [InlineData("two rows for everyone", 3, false, 0, 1)]
    public void The_list_of_skeleton_parts_is_extended_or_left_alone_and_that_is_said(string what, int kind, bool one, int rows, int notes)
    {
        const ulong mods = 0x777; var g = new Parts { HolsterParts = [mods] };
        var all = new Make.R(0xAA, 1, [], [(1, Make.Skeleton, 100), .. kind == 0 ? Array.Empty<(uint, uint, ulong)>() : [(3u, Make.Skeleton, kind == 2 ? mods : Recipe.ThighHolster)], .. kind == 4 ? [(5u, Make.Skeleton, mods)] : Array.Empty<(uint, uint, ulong)>()]);
        var t = Make.Table(Recipe.SkeletonParts, "parts", [(1, Make.Skeleton)], one ? [all] : [all, all with { Lone = 0xAB }]);
        var d = new Datafile { Recs = [t] }; Belts.Holsters(g, d, Recipe.With([1, 30]));
        var y = d.Recs[0].Bytes; var mine = TemplateRecord.Cases(y).Where(c => c.Keys.Count > 0).ToList();
        Assert.True(rows == mine.Count, what); Assert.All(mine, c => Assert.Equal(kind == 4 ? [(1u, 100ul), (5u, mods)] : [(1u, 100ul)], c.Elements)); Assert.Equal(notes, g.Notes.Count); Assert.Equal(kind == 1, g.OneHolster);
        if (rows == 0) Assert.Equal(t.Bytes, y);
    }

    [Fact]
    public void Only_the_ids_this_program_uses_are_its_own()
    {
        var b = Recipe.Slots[6]; Assert.True(Recipe.Own(b.Table)); Assert.False(Recipe.Own(b.Table + 4)); Assert.False(Recipe.Own(Recipe.Copies[0].Chain(63) + 1));
    }

    [Fact]
    public void A_belts_table_has_a_column_for_every_slot_it_uses()
    {
        var looks = new Looks(Make.Figure()); var b = Recipe.Slots[6];
        var t = looks.LookTable(b, looks.Bodies.ToDictionary(k => k.Key, k => new Row(0x500, [looks.Holster(0x600)])));
        Assert.Equal((b.Table, "TP_BeltSlot07"), (t.Id, t.Name));
        Assert.False(looks.Empty(b, t, [Recipe.ThighHolster, 0]));    // asked while the belts are taken out, when the game's own belts aren't read
        Assert.Equal(Enumerable.Range(26, 25), Recipe.Slots.Where(s => s.WasPlain).Select(s => s.Number));
        Assert.Equal($"B [60FEE0] 1 2:9000000001 1:500 3:9000000003 6:600 | C [568CB8A1] 0 2:9000000002 1:500 3:9000000004 6:600", Rows(t.Bytes));
        Assert.Equal([(1u, Make.Visual), (3, Make.Skeleton), (2, Make.Sub), (6, Make.Skeleton)], TemplateRecord.Columns(t.Bytes).Select(c => (c.Slot, c.Type)));
        Assert.True(TemplateRecord.HandlesPlain(t.Bytes)); Assert.NotNull(TemplateRecord.TrailerOf(t.Bytes, b.Table)); Assert.Empty(TemplateRecord.Occurrences(t.Bytes, Recipe.FigureTable));
        Assert.Throws<InvalidDataException>(() => TemplateRecord.AddColumns(t.Bytes, [(9, 0x1234)]));
    }

    [Fact]
    public void A_belt_with_more_parts_than_a_row_holds_is_refused_and_none_is_lost()
    {
        var looks = new Looks(Make.Figure()); byte[] part = looks.Holster(0x600);
        DatafileRecord With(int n) => looks.LookTable(Recipe.Slots[0], looks.Bodies.ToDictionary(k => k.Key, _ => new Row(0x500, [.. Enumerable.Range(0, n).Select(i => { var y = (byte[])part.Clone(); BitConverter.TryWriteBytes(y, 10 + i); return y; })])));
        Assert.All(TemplateRecord.Cases(With(60).Bytes), c => Assert.Equal(63, c.Elements.Count)); Assert.Equal(TextTable.StopManyParts, Assert.Throws<RefusalException>(() => With(61)).Problem);
    }

    [Fact]
    public void The_IDs_of_the_belts_never_change()
    {
        // a belt made for a slot names them, and a later version of this program finds its records by them
        static string Ids(Belt b) => $"{b.Item:X} {b.Ui:X} {b.Tag:X} {b.Table:X} {b.Editor:X} {b.Tile:X} {b.Unlock:X} {b.LookKey:X}";
        Assert.Equal("B150000AFCC621 B150000AFCC622 1B15AFCC623 1B15AFCC624 1B15AFCC627 1913F949CFB 1B1541133B1 57913BC5", Ids(Recipe.Slots[0]));
        Assert.Equal(102, Recipe.All.Count()); Assert.Equal(0x60BA7943u, Crc32.Of(string.Join(" ", Recipe.All.Select(Ids))));     // all of them
    }

    [Fact]
    public void A_table_goes_to_a_mod_tools_file_and_back()
    {
        var t = Make.Figure(); var f = Unpacked.ToFile(t);
        Assert.Equal(0, f[0]); Assert.Equal(t.Bytes, Converter.FromFile(f, "Figure").Bytes);
        Assert.Throws<InvalidDataException>(() => Converter.FromFile([1, .. f[1..]], "x")); Assert.Throws<InvalidDataException>(() => Converter.FromFile(f[..9], "x"));
    }
}

/// <summary>Belt downloads made here, and the slot's versions of them.</summary>
public sealed class ConverterTests : IDisposable
{
    const uint Mesh = 0x415D9568, Material = 0x85C817C3;
    const ulong Eyes = 0x1000000001, Blue = 0x1000000002, Green = 0x1000000003, Hip = 0x2000000001, Belt = 0x3000000001, Pouch = 0x3000000002, Textures = 0x3000000003, OwnHolster = 0x3000000004, Cloth = 0x3000000005;
    static readonly uint[] Thigh = [0x2C52CBB0, 0xDED10611, 0x7ECBAF84, 0x176183F0, 0x8152E750, 0x757F1291, 0xA33F821D, 0x530EC1CB, 0x8F39FA4E, 0x1630ABF4, 0x6DE6C79C, 0xBA40E1D1];
    readonly Temp _t = new();
    readonly ForgeFile[] _forges;

    static ForgeEntry Entry(params DatafileRecord[] recs) => ForgeEntry.New(recs[0].Id, recs[0].Type, recs[0].Name, 1, DatafileCodec.Build(recs));
    static (uint, uint)[] Columns => [(1, Make.Sub), (2, Make.Visual), (4, Make.Skeleton)];

    public ConverterTests()
    {
        // the game: a table of two eye colours
        var eyes = Make.Table(Eyes, "Eyes", Columns, new Make.R(0xE1, 1, [], (1, Make.Sub, Blue)), new Make.R(0xE2, 0, [], (1, Make.Sub, Green)));
        var team = Entry(Make.Thing(Recipe.Team, 1, "TEAMMATE_Template"), eyes); var other = Entry(Make.Thing(0x4000000001, Mesh, "TheGamesPouch"));
        _forges = new[] { ("a", team), ("b", other), ("c", Entry(Make.Thing(7, 1, "x"))), ("d", Entry(Make.Thing(8, 1, "y"))) }.Select(f => { File.WriteAllBytes(_t[f.Item1], ForgeTests.Tool(4, f.Item2)); return ForgeFile.Open(_t[f.Item1], FileShare.Read); }).ToArray();
    }
    public void Dispose() { foreach (var f in _forges) f.Dispose(); _t.Dispose(); }

    string Put(string file, byte[] bytes) { string p = Path.Combine(_t.Dir, "mod", file); Directory.CreateDirectory(Path.GetDirectoryName(p)!); File.WriteAllBytes(p, bytes); return p; }
    void Data(string file, params DatafileRecord[] recs) => Put(file + ".data", DatafileCodec.Build(recs));
    void Table(string file, DatafileRecord t) => Put(file + ".BuildTable", Unpacked.ToFile(t));

    /// <summary>A belt on the blue eyes with a pouch and a holster, on the green ones without them.</summary>
    void Download(uint[] bones)
    {
        Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (5, Make.Sub), (6, Make.Visual), (7, Make.Visual)],
            new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Visual, Belt), (5, Make.Sub, Hip), (6, Make.Visual, Pouch), (7, Make.Visual, Textures)),
            new Make.R(0xE2, 0, [], (1, Make.Sub, Green), (2, Make.Visual, Belt), (7, Make.Visual, Textures))));
        Table(@"team\1_-_Hip", Make.Table(Hip, "Hip", [(2, Make.Sub), (3, Make.Skeleton)], new Make.R(1, 1, [Make.Male], (2, Make.Sub, Make.MaleBody), (3, Make.Skeleton, OwnHolster)), new Make.R(2, 0, [Make.Female], (2, Make.Sub, Make.FemaleBody), (3, Make.Skeleton, OwnHolster))));
        Data(@"res\1_-_Belt", Make.Thing(Belt, Mesh, "Belt", Cloth)); Data(@"res\1_-_Pouch", Make.Thing(Pouch, Mesh, "Pouch", Cloth));
        Data(@"res\1_-_Textures", Make.Thing(Textures, Mesh, "Textures"), Make.Thing(Cloth, Material, "Cloth")); Data(@"res\1_-_Holster", Make.Bones(OwnHolster, "Holster", bones)); Data(@"res\1_-_Shirt", Make.Thing(0x99, Mesh, "Shirt"));
    }

    /// <summary>The player's patch forge holds these look tables.</summary>
    void Patch(params DatafileRecord[] tables)
    {
        File.WriteAllBytes(_t["patch"], ForgeTests.Tool(4, Entry([Make.Thing(Recipe.Team, 1, "TEAMMATE_Template"), .. tables])));
        _forges[2].Dispose(); _forges[2] = ForgeFile.Open(_t["patch"], FileShare.Read);
    }

    Converter Read() => new(Path.Combine(_t.Dir, "mod"), new Looks(Make.Figure()), _forges, null!);
    static string Row(DatafileRecord t, int i) => string.Join(" ", TemplateRecord.Cases(t.Bytes)[i].Elements.OrderBy(e => e.Slot).Select(e => $"{e.Slot}:{e.Id:X}"));

    [Fact]
    public void Tables_that_name_each_other_many_times_over_are_left_out_before_they_fill_the_memory()
    {
        Download(Thigh); Assert.NotEmpty(Read().Versions); (uint, uint, ulong)[] Many(uint kind, ulong id) => [.. Enumerable.Range(1, 63).Select(i => ((uint)i, kind, id))];
        Table(@"team\1_-_Hip", Make.Table(Hip, "Hip", [], new Make.R(1, 1, [], Many(Make.Sub, 0x2000000071)))); Table(@"team\1_-_A", Make.Table(0x2000000071, "A", [], new Make.R(1, 1, [], Many(Make.Sub, 0x2000000072)))); Table(@"team\1_-_B", Make.Table(0x2000000072, "B", [], new Make.R(1, 1, [], Many(Make.Visual, Pouch))));
        // (the green eyes' row doesn't name them)
        var c = Read(); Assert.StartsWith("row 2 ", c.Versions.Single().From); Assert.Contains(c.Skipped, s => s.Contains("in too long a chain"));
    }

    [Fact]
    public void A_belts_skeleton_part_gets_a_number_that_no_other_part_has()
    {
        // behind the bones: the number twice, then the next object
        static DatafileRecord Numbered(DatafileRecord r, uint number) => Make.Record(r.Id, r.Type, r.Name, [.. r.Bytes[(13 + r.Name.Length)..], 3, .. BitConverter.GetBytes(number), .. BitConverter.GetBytes(number), 0, 9, 0, 0, 0xF8, 0, 0, 0, 0, .. BitConverter.GetBytes(0x8E3FB47Au), 7, 7]);
        static uint Of(byte[] x) => BitConverter.ToUInt32(x, x.Length - 23); const uint games = 0x1210CFA0; var rig = Numbered(Make.Bones(OwnHolster, "Holster", Thigh), games); Assert.Equal(games, Of(rig.Bytes)); Assert.True(Skeleton.HasNumber(rig.Bytes));
        var y = Skeleton.Numbered(rig.Bytes, 5); Assert.Equal(5u, Of(y)); Assert.Equal(8, y.Zip(rig.Bytes).Count(q => q.First != q.Second)); var none = Make.Bones(OwnHolster, "Holster", Thigh).Bytes; Assert.False(Skeleton.HasNumber(none)); Assert.Same(none, Skeleton.Numbered(none, 5));
        // each slot has its own, the same at every run; the table names the copy; the belt's other files stay as they are
        Download(Thigh); Data(@"res\1_-_Holster", rig); var numbers = new List<uint>();
        foreach (int slot in new[] { 3, 4, 3 })
        {
            var c = Read(); var v = c.Versions[0]; c.Use(v); var (files, ids) = c.Own(c.Needs(v.Models.Append(v.Holster!)), Recipe.Slots[slot], false, [], null); var made = files.Single(f => f.Changed is not null); var r = Datafile.Read(0, "", "", made.Changed!, null).Recs.Single();
            Assert.NotEqual(OwnHolster, r.Id); Assert.Contains($"6:{r.Id:X}", Row(c.Table(Recipe.Slots[slot], v, new HashSet<Part>(), ids), 0)); numbers.Add(Of(r.Bytes)); Assert.Equal(numbers[^1], BitConverter.ToUInt32(r.Bytes, r.Bytes.Length - 19));
        }
        Assert.Equal(numbers[0], numbers[2]); Assert.Equal(3, numbers.Take(2).Append(games).Distinct().Count());
        // a file that belongs to it can't be copied (a record in it of a form that this program doesn't know, a number too small to tell apart): the belt goes in all the same
        var odd = Make.Thing(0x5000000001, 5, "Odd"); odd.Bytes[12 + odd.Name.Length] = 7;
        foreach (var beside in new[] { (Action)(() => Data(@"res\1_-_Holster", rig, odd)), () => Data(@"res\1_-_Belt", Make.Thing(Belt, Mesh, "Belt", Cloth, OwnHolster), odd), () => Data(@"res\1_-_Belt", Make.Thing(Belt, Mesh, "Belt", Cloth, OwnHolster), Make.Thing(77, 5, "Small")) })
        {
            Download(Thigh); Data(@"res\1_-_Holster", rig); beside(); var c = Read(); var v = c.Versions[0]; c.Use(v); var (files, ids) = c.Own(c.Needs(v.Models.Append(v.Holster!)), Recipe.Slots[3], false, [], null);
            Assert.True(c.NumberKept); Assert.Empty(ids); Assert.Contains(files, f => f.Ids.Contains(OwnHolster) && f.Changed is null);
        }
        // of two skeleton parts the one that can be copied gets its number all the same
        const ulong bag = 0x3000000009; Download(Thigh); Data(@"res\1_-_Holster", rig, odd); Data(@"res\1_-_Bag", Numbered(Make.Bones(bag, "Bag", 0x2C52CBB0, 0xDED10611, 0x99), games));
        Table(@"team\1_-_Hip", Make.Table(Hip, "Hip", [(2, Make.Sub), (3, Make.Skeleton), (4, Make.Skeleton)], new Make.R(1, 1, [Make.Male], (2, Make.Sub, Make.MaleBody), (3, Make.Skeleton, OwnHolster), (4, Make.Skeleton, bag)), new Make.R(2, 0, [Make.Female], (2, Make.Sub, Make.FemaleBody), (3, Make.Skeleton, OwnHolster), (4, Make.Skeleton, bag))));
        { var c = Read(); var v = c.Versions[0]; c.Use(v); var (files, ids) = c.Own(c.Needs(v.Models.Concat(v.Skeletons).Append(v.Holster!)), Recipe.Slots[3], false, [], null); Assert.True(c.NumberKept); Assert.Equal([bag], ids.Keys.Select(k => k.Id)); Assert.Contains(files, f => f.Ids.Contains(OwnHolster) && f.Changed is null); Assert.NotEqual(games, Of(Datafile.Read(0, "", "", files.Single(f => f.Changed is not null).Changed!, null).Recs.Single().Bytes)); }
        File.Delete(Path.Combine(_t.Dir, "mod", "res", "1_-_Bag.data")); Download(Thigh); Data(@"res\1_-_Holster", rig);
        // the game's own part, brought along as it is: it keeps its number, and isn't handed on
        string p = Path.Combine(_t.Dir, "big"); File.WriteAllBytes(p, ForgeTests.Tool(4, Entry(rig))); _forges[1].Dispose(); _forges[1] = ForgeFile.Open(p, FileShare.Read);
        { var c = Read(); var v = c.Versions[0]; c.Use(v); var (files, ids) = c.Own(c.Needs(v.Models.Append(v.Holster!)), Recipe.Slots[3], false, [], null); Assert.Empty(ids); Assert.DoesNotContain(files, f => f.Ids.Contains(OwnHolster)); }
    }

    [Fact]
    public void Of_the_games_own_files_a_belt_brings_none()
    {
        // the game's big forge has two more files: a pattern, which the belt's textures hold another version of, and a mesh, which the download brings as it is
        const ulong pattern = 0x4000000002, plain = 0x4000000003; string p = Path.Combine(_t.Dir, "big"); File.WriteAllBytes(p, ForgeTests.Tool(4, Entry(Make.Thing(pattern, 5, "Pattern")), Entry(Make.Thing(plain, Mesh, "Plain")))); _forges[1].Dispose(); _forges[1] = ForgeFile.Open(p, FileShare.Read);
        Download(Thigh); Data(@"res\1_-_Belt", Make.Thing(Belt, Mesh, "Belt", Cloth, plain)); Data(@"res\1_-_Plain", Make.Thing(plain, Mesh, "Plain"));
        (List<ModFile> Files, Dictionary<(ModFile File, ulong Id), ulong> Ids) Own() { var c = Read(); var v = c.Versions[0]; c.Use(v); return c.Own(c.Needs(v.Models.Append(v.Holster!)), Recipe.Slots[3], false, [], null); }
        // unchanged: left out, and nothing gets another number
        var (files, ids) = Own(); Assert.DoesNotContain(files, f => f.Name.StartsWith("Plain")); Assert.Contains(files, f => f.Name == "Textures"); Assert.Empty(ids);
        // inside another file, not its first record: that file gets numbers of the slot's own, and what names it too
        Data(@"res\1_-_Textures", Make.Thing(Textures, Mesh, "Textures"), Make.Thing(Cloth, Material, "Cloth", pattern), Make.Thing(pattern, 5, "Pattern", 9)); (files, ids) = Own();
        var textures = files.Single(f => f.Name.StartsWith("Textures")); var recs = Datafile.Read(0, "", "", textures.Changed!, null).Recs; Assert.DoesNotContain(recs, r => r.Id is pattern or Textures or Cloth); Assert.Contains(files, f => f.Name.StartsWith("Belt") && f.Changed is not null);
        // the same as the game's: nothing to keep apart
        Data(@"res\1_-_Textures", Make.Thing(Textures, Mesh, "Textures"), Make.Thing(Cloth, Material, "Cloth", pattern), Make.Thing(pattern, 5, "Pattern")); Assert.Empty(Own().Ids);
        // changed: a copy under another number, as before
        Data(@"res\1_-_Plain", Make.Thing(plain, Mesh, "Plain", 9)); (files, ids) = Own(); Assert.Contains(files, f => f.Name.StartsWith("Plain") && f.Changed is not null && !f.Ids.Contains(plain));
    }

    [Fact]
    public void Each_row_of_a_replaced_table_is_a_version_made_of_what_it_adds()
    {
        Download(Thigh); var c = Read();
        Assert.Empty(c.Skipped); Assert.Equal(2, c.Versions.Count);
        Assert.Equal(["Belt", "Pouch"], c.Versions[0].Models.Where(p => !p.Support).Select(p => p.Name)); Assert.Equal("Holster", c.Versions[0].Holster!.Name); Assert.True(c.Versions[0].WholeHolster);
        Assert.Equal(["Belt"], c.Versions[1].Models.Where(p => !p.Support).Select(p => p.Name)); Assert.Null(c.Versions[1].Holster);

        var none = new HashSet<Part>(); var b = Recipe.Slots[25]; var full = c.Table(b, c.Versions[0], none);
        Assert.Equal("1:3000000001 2:9000000001 3:9000000003 4:3000000002 6:3000000004 7:3000000003", Row(full, 0));
        Assert.Equal(Row(full, 0).Replace("9000000001", "9000000002").Replace("9000000003", "9000000004"), Row(full, 1));
        // what the belt's files name comes along; the shirt doesn't
        Assert.Equal(["Belt", "Pouch", "Textures", "Holster"], c.Needs(c.Versions[0].Models.Append(c.Versions[0].Holster!)).Select(f => f.Name));
        Assert.Equal(["Belt", "Textures"], c.Needs(c.Versions[1].Models.Where(p => !p.Support)).Select(f => f.Name));
        // without the pouch and the holster: the second version, with the game's holster
        var less = c.Table(b, c.Versions[0], c.Versions[0].Models.Where(p => p.Name == "Pouch").Append(c.Versions[0].Holster!).ToHashSet());
        Assert.Equal(Row(c.Table(b, c.Versions[1], none), 0), Row(less, 0)); Assert.Contains($"6:{Recipe.ThighHolster:X}", Row(less, 0));
        Assert.Throws<RefusalException>(() => c.Table(b, c.Versions[1], c.Versions[1].Models.ToHashSet()));
    }

    [Fact]
    public void A_download_that_is_installed_already_is_read_the_same()
    {
        Download(Thigh);
        // the belt in a table of its own, which the replaced one names
        const ulong inner = 0x2000000002;
        Table(@"team\1_-_Inner", Make.Table(inner, "Inner", [(1, Make.Visual), (2, Make.Sub)], new Make.R(1, 1, [Make.Male], (2, Make.Sub, Make.MaleBody), (1, Make.Visual, Belt)), new Make.R(2, 0, [Make.Female], (2, Make.Sub, Make.FemaleBody), (1, Make.Visual, Belt))));
        Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (5, Make.Sub), (6, Make.Visual)], new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Sub, inner), (5, Make.Sub, Hip), (6, Make.Visual, Pouch)), new Make.R(0xE2, 0, [], (1, Make.Sub, Green))));
        var before = Read().Versions.Select(v => v.Same).ToList(); Assert.Single(before);
        // the player's patch holds the download's tables: its replaced one and its own
        var mine = Directory.EnumerateFiles(_t[@"mod\team"]).Select(f => Converter.FromFile(File.ReadAllBytes(f), Path.GetFileNameWithoutExtension(f)[4..])).ToArray();
        Patch(mine);
        var c = Read(); Assert.Empty(c.Skipped); Assert.Equal(before, c.Versions.Select(v => v.Same));
    }

    [Fact]
    public void A_holster_without_all_the_games_bones_stands_beside_the_games()
    {
        Download(Thigh[4..]); var c = Read(); Assert.False(c.Versions[0].WholeHolster);
        var r = Row(c.Table(Recipe.Slots[0], c.Versions[0], new HashSet<Part>()), 0); Assert.Contains($"6:{Recipe.ThighHolster:X}", r); Assert.Contains(":3000000004", r);
        // where a mod has taken the game's out, only the belt's own
        r = Row(c.Table(Recipe.Slots[0], c.Versions[0], new HashSet<Part>(), standIn: 0), 0); Assert.DoesNotContain(" 6:", r); Assert.Contains(":3000000004", r);
    }

    [Fact]
    public void A_belt_that_brings_all_its_parts_at_once_gives_a_version_for_each_holster()
    {
        const ulong drop = 0x3000000011, hook = 0x3000000012, band = 0x3000000013, clip = 0x3000000014; float[] at = [0.1f, 0.2f, 0.3f, 0, 0, 0, 1], other = [0.4f, 0.1f, 0.2f, 0, 0, 1, 0];
        Data(@"res\1_-_Wolf_Holster_DropLeg", Make.Hung(drop, "drop", 0xDED10611)); Data(@"res\1_-_Wolf_Holster_Hook", Make.Hung(hook, "hook", 0xDED10611)); Data(@"res\1_-_WolfBelt",Make.Hung(band, "band", 0xDED10611)); Data(@"res\1_-_Wolf_Clip", Make.Hung(clip, "clip", 0xDED10611));
        Data(@"res\1_-_Wolf_Addon", Make.Rig(OwnHolster, "Wolf_Addon", [.. Thigh.Select((b, i) => (b, i == 0 ? -1 : b == Skeleton.PistolBone ? 1 : 0))]));
        // the skeleton stands where a model does, as in such a mod
        Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (5, Make.Visual), (6, Make.Visual), (7, Make.Visual), (8, Make.Visual), (9, Make.Visual)],
            new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (5, Make.Visual, drop), (6, Make.Visual, hook), (7, Make.Visual, band), (8, Make.Visual, clip), (9, Make.Visual, OwnHolster)), new Make.R(0xE2, 0, [], (1, Make.Sub, Green))));
        Settings("Holster", "active=Hook", "variant=Drop leg | Drop leg", "variant=Hook | Hook", $"bone=Drop leg | 0xA33F821D=Hips,{Numbers(at)}", $"bone=Hook | 0xA33F821D=Hips,{Numbers(other)}"); Settings("Clip", "active=None", "variant=None |", "variant=Clip | Clip");
        // those that work without the author's menu first, then each holster with every accessory, all parts last
        var c = Read(); Assert.Empty(c.Skipped); Assert.Equal([("Hook", false), ("Drop leg", false), ("Hook", true), ("Drop leg", true), ("", false)], c.Versions.Select(v => (v.Pick, v.Every)));
        string Seen(int i) => string.Join(" ", c.Versions[i].Models.Select(p => p.Name).Order(StringComparer.Ordinal)); Assert.Equal("WolfBelt Wolf_Holster_Hook", Seen(0)); Assert.Equal("WolfBelt Wolf_Holster_DropLeg", Seen(1)); Assert.Equal("WolfBelt Wolf_Clip Wolf_Holster_Hook", Seen(2)); Assert.Equal("WolfBelt Wolf_Clip Wolf_Holster_DropLeg", Seen(3)); Assert.Equal("WolfBelt Wolf_Clip Wolf_Holster_DropLeg Wolf_Holster_Hook", Seen(4));
        Assert.Equal([other, at, other, at, null], c.Versions.Select(v => v.Place));

        // the pistol's place: a copy of the skeleton under a number of the slot's own, another one for the other holster; the whole belt keeps the author's
        var ids = new List<ulong>();
        foreach (var (v, i) in c.Versions.Select((v, i) => (v, i)))
        {
            c.Use(v); var (files, own) = c.Own(c.Needs(v.Models.Concat(v.Holsters)), Recipe.Slots[3], false, [], null); var row = TemplateRecord.Cases(c.Table(Recipe.Slots[3], v, new HashSet<Part>(), own).Bytes)[0].Elements; ids.Add(row.Single(e => e.Slot == Recipe.HolsterSlot).Id);
            if (v.Pick == "") { Assert.Empty(own); continue; }
            var copy = files.Single(f => f.Changed is not null); Assert.Equal(1 + v.Models.Count, files.Count); var x = Datafile.Read(0, "", "", copy.Changed!, null).Recs.Single(); Assert.Equal(ids[^1], x.Id);
            Assert.Equal(i % 2 == 0 ? other : at, Make.Place(x.Bytes, Skeleton.PistolBone));
        }
        // (one holster in one slot is one skeleton, with every accessory or not)
        Assert.Equal(OwnHolster, ids[4]); Assert.Equal(ids[0], ids[2]); Assert.Equal(ids[1], ids[3]); Assert.Equal(3, ids.Distinct().Count());
        // the window names every part that is left out
        Assert.Contains(c.Versions[0].Notes, n => !Note.IsQuiet(n) && n.Contains("are left out: ") && n.Contains("clip") && n.Contains("drop leg")); Assert.Equal([TextTable.NoteWholePlace], c.Versions[4].Notes);      // (only the menu moves the pistol there)
        Assert.Equal([TextTable.NoteEvery("wolf holster drop leg")], c.Versions[2].Notes); Assert.Equal([TextTable.NoteEvery("wolf holster hook")], c.Versions[3].Notes);
        // a part of two choices: without the menu the player may leave it out, with the menu it is switched
        Settings("Clip", "variant=None |"); Settings("Front", "active=Clip", "variant=None |", "variant=Clip | Clip"); Settings("Under", "active=None", "variant=None |", "variant=Clip | Clip"); c = Read(); string unsure = TextTable.NoteUnsure("|").Split('|')[0];
        Assert.Contains(c.Versions[0].Notes, n => n.StartsWith(unsure)); Assert.Equal("WolfBelt Wolf_Clip Wolf_Holster_Hook", Seen(2)); Assert.DoesNotContain(c.Versions[2].Notes, n => n.StartsWith(unsure));
    }

    [Fact]
    public void The_questions_for_slot_and_folder_say_what_Enter_does()
    {
        Assert.Equal("Which slot, 1 to 99? (Enter to stop)", App.SlotQuestion(0, false)); Assert.EndsWith(TextTable.SlotEnterFree("07"), App.SlotQuestion(7, true)); Assert.EndsWith(TextTable.SlotEnterNew("07"), App.SlotQuestion(7, false)); Assert.Contains("Enter", TextTable.OutputPaste);
    }

    [Fact]
    public void How_to_install_says_what_to_do_about_the_belts_own_menu()
    {
        string About(string? pick, bool every = false) => App.HowToInstall("Belt", Recipe.Slots[4], null, "The colour.", null, "my folder", null, new Version("", "", [], [], [], true, []) { Pick = pick, Every = every });
        string about = About("Clip", true), alone = About("Clip"); int stays = about.IndexOf(TextTable.InstallStaying); Assert.True(stays > 0 && about.IndexOf(TextTable.EveryHolster("Clip") + "\r\n" + TextTable.EverySteps) > stays); Assert.Contains(TextTable.InstallTwiceEvery, about); Assert.DoesNotContain(TextTable.InstallTwice, about);
        // the one that works without the menu has to be kept out of it; all parts, and any other belt, need nothing
        Assert.Contains(TextTable.PickSteps, alone); Assert.DoesNotContain(TextTable.EverySteps, alone); Assert.Contains(TextTable.InstallTwicePick, alone); Assert.DoesNotContain(TextTable.InstallTwice, alone); Assert.All(new[] { About(""), About(null) }, s => { Assert.DoesNotContain("extra menu", s, StringComparison.OrdinalIgnoreCase); Assert.Contains(TextTable.InstallTwice, s); });
        // both versions of one holster have a name of their own; the readme has the part it is sent to
        Assert.NotEqual(TextTable.VersionPicked("Belt", "Clip"), TextTable.VersionPickedEvery("Belt", "Clip")); string readme = Temp.Readme();
        Assert.All(new[] { TextTable.EverySteps, TextTable.PickSteps }, s => Assert.Contains("BELTS WITH AN EXTRA MENU", s)); Assert.Contains("BELTS WITH AN EXTRA MENU", File.ReadAllLines(readme)); Assert.Contains("UNPACKING THE TWO .FORGE FILES AGAIN", TextTable.CopyNotFresh); Assert.Contains("UNPACKING THE TWO .FORGE FILES AGAIN", File.ReadAllLines(readme));
    }

    [Fact]
    public void The_pistol_gets_its_place_on_both_bodies_or_that_is_said()
    {
        const ulong hers = 0x3000000021, small = 0x21; const uint hips = 0xDED10611; float[] at = [0.1f, 0.2f, 0.3f, 0, 0, 0, 1]; DatafileRecord Bones(ulong id, uint above) => Make.Rig(id, $"Rig{id:X}", [.. Thigh.Select((b, i) => (b, i == 0 ? -1 : b == Skeleton.PistolBone ? Array.IndexOf(Thigh, above) : 0))]);
        void Two(ulong his, DatafileRecord her)
        {
            if (Directory.Exists(_t["mod"])) Directory.Delete(_t["mod"], true); Data(@"res\1_-_Belt", Make.Hung(Belt, "Belt", hips)); Data(@"res\1_-_Belt_Clip", Make.Hung(Pouch, "Clip", hips)); Data(@"res\1_-_Rig_M", Bones(his, hips)); Data(@"res\1_-_Rig_F", her);
            Table(@"team\1_-_Hip", Make.Table(Hip, "Hip", [(2, Make.Sub), (3, Make.Skeleton)], new Make.R(1, 1, [Make.Male], (2, Make.Sub, Make.MaleBody), (3, Make.Skeleton, his)), new Make.R(2, 0, [Make.Female], (2, Make.Sub, Make.FemaleBody), (3, Make.Skeleton, hers))));
            Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (5, Make.Sub), (6, Make.Visual)], new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Visual, Belt), (5, Make.Sub, Hip), (6, Make.Visual, Pouch)), new Make.R(0xE2, 0, [], (1, Make.Sub, Green)))); Settings("Holster", "variant=Clip | Clip~Belt_Clip", $"bone=Clip | 0xA33F821D=Hips,{Numbers(at)}");
        }
        Two(OwnHolster, Bones(hers, hips)); var c = Read(); var v = c.Versions[0]; Assert.Equal(at, v.Place); c.Use(v); var (files, own) = c.Own(c.Needs(v.Models.Concat(v.Holsters)), Recipe.Slots[0], false, [], null); var changed = files.Where(f => f.Changed is not null).ToList(); Assert.Equal(["Rig_F", "Rig_M"], changed.Select(f => f.Name[..5]).Order());
        Assert.All(changed, f => Assert.Equal(at, Make.Place(Datafile.Read(0, "", "", f.Changed!, null).Recs[0].Bytes, Skeleton.PistolBone))); var rows = TemplateRecord.Cases(c.Table(Recipe.Slots[0], v, new HashSet<Part>(), own).Bytes); Assert.Equal(2, rows.Select(r => r.Elements.Single(e => e.Slot == Recipe.HolsterSlot).Id).Intersect(own.Values).Count());
        // another choice moves the pistol too: the holster's place, and said
        Assert.DoesNotContain(TextTable.NoteOtherPlace, v.Notes); Settings("Height", "variant=High |", $"bone=High | 0xA33F821D=Hips,{Numbers(at)}"); v = Read().Versions[0]; Assert.Equal(at, v.Place); Assert.Contains(TextTable.NoteOtherPlace, v.Notes); Assert.DoesNotContain(TextTable.NoteNoPlace, v.Notes);
        // (a version for the menu isn't told that nothing else moves it)
        v = Read().Versions.Single(q => q.Every); Assert.Equal(at, v.Place); Assert.DoesNotContain(TextTable.NoteOtherPlace, v.Notes);
        // no version with one holster: the only one has the pistol where the belt's own skeleton says, and that is said; not where no menu moves it
        Two(OwnHolster, Bones(hers, hips)); Settings("Holster", "variant=Clip | Clip", $"bone=Clip | 0xA33F821D=Hips,{Numbers(at)}"); v = Read().Versions.Single(); Assert.Null(v.Pick); Assert.Equal([TextTable.NoteWholePlace], v.Notes);
        Settings("Holster", "variant=Clip | Clip"); Assert.Empty(Read().Versions.Single().Notes); Settings("Holster", "variant=Clip | Clip~Belt_Clip"); Assert.Empty(Read().Versions[^1].Notes);
        // hers hangs from the leg: neither is moved, and that is said
        Two(OwnHolster, Bones(hers, 0x757F1291)); v = Read().Versions[0]; Assert.Null(v.Place); Assert.Contains(TextTable.NoteNoPlace, v.Notes);
        // a number too small to copy: refused with the place, fine without it (what the window falls back to)
        Two(small, Bones(hers, hips)); c = Read(); v = c.Versions[0]; Assert.Equal(at, v.Place); c.Use(v); var all = c.Needs(v.Models.Concat(v.Holsters)); Assert.Throws<RefusalException>(() => c.Own(all, Recipe.Slots[0], false, [], null)); c.Use(v); var fell = c.OwnOrUnplaced(all, Recipe.Slots[0], false, [], null); Assert.Empty(fell.Ids); Assert.True(fell.Unplaced);
        // no holster part at all: nothing to place, and nothing to say about it
        Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (6, Make.Visual)], new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Visual, Belt), (6, Make.Visual, Pouch)), new Make.R(0xE2, 0, [], (1, Make.Sub, Green)))); v = Read().Versions[0]; Assert.Equal("Clip", v.Pick); Assert.Null(v.Place); Assert.DoesNotContain(TextTable.NoteNoPlace, v.Notes); Assert.DoesNotContain(TextTable.NoteWholePlace, Read().Versions[^1].Notes);
    }

    /// <summary>These files taken out of the download and put into the player's patch forge, as if the belt had been installed before.</summary>
    void OnlyInGame(params string[] files)
    {
        var l = files.Select(f => { string p = _t[$@"mod\res\1_-_{f}.data"]; var b = File.ReadAllBytes(p); File.Delete(p); var r = Datafile.Read(0, "", "", b, null).Recs[0]; return ForgeEntry.New(r.Id, r.Type, f, 1, b); }).ToArray();
        string to = _t["installed"]; _forges[3].Dispose(); File.WriteAllBytes(to, ForgeTests.Tool(l.Length + 2, l)); _forges[3] = ForgeFile.Open(to, FileShare.Read);
    }

    [Fact]
    public void Files_the_download_lacks_and_a_mod_has_brought_into_the_game_are_the_belts_own()
    {
        void Belt_() { Download(Thigh); Data(@"res\1_-_Textures", Make.Thing(Textures, Mesh, "Textures"), Coloured(Cloth, "Cloth", 6, 4, 6)); }
        (List<string> Files, string Row, (bool, bool) Colour) All(out Converter c, out Version v) { c = Read(); v = c.Versions[0]; c.Use(v); var (f, i) = c.Own(c.Needs(v.Models.Concat(v.Holsters)), Recipe.Slots[3], true, [], null); return ([.. f.Select(x => x.Name).Order()], Row(c.Table(Recipe.Slots[3], v, new HashSet<Part>(), i), 0), c.Colour(v.Models)); }
        Belt_(); var whole = All(out var c0, out var v0); Assert.All(v0.Models, p => Assert.Null(p.File!.Installed));
        // the belt was on an eye colour before, and only its own model and its tables are in the folder that is given: the same belt all the same, the vest's colour and the holster too
        Belt_(); OnlyInGame("Pouch", "Textures", "Holster"); var half = All(out var c, out var v); Assert.Equal(whole.Files, half.Files); Assert.Equal(whole.Row, half.Row); Assert.Equal((false, true), half.Colour); Assert.Equal(c0.Versions.Count, c.Versions.Count); Assert.Empty(c.Skipped);
        Assert.All(v.Models.Concat(v.Holsters), p => Assert.NotNull(p.File)); Assert.Equal(["Holster", "Pouch", "Textures"], v.Models.Concat(v.Holsters).Where(p => p.File!.Installed is not null).Select(p => p.Name).Order()); Assert.Equal(["Textures"], v.Models.Where(p => p.Support).Select(p => p.Name));
        // they are written when the game's files are closed already, and changed
        var (files, ids) = c.Own(c.Needs(v.Models.Concat(v.Holsters)), Recipe.Slots[3], false, [], null); var payload = _forges[3].Payload(_forges[3].Find(Pouch)!); var table = c.Table(Recipe.Slots[3], v, new HashSet<Part>(), ids); _forges[3].Dispose(); File.Delete(_t["installed"]);
        var l = Converter.Write(_t["mod"], _t["out"], Recipe.Slots[3], table, files, "how", "46_-_TEAMMATE_Template.data"); string pouch = Assert.Single(l, f => f.Contains("Pouch")); Assert.Equal(payload, File.ReadAllBytes(Path.Combine(_t["out"], pouch))); Assert.Equal(6, l.Count);
        // what a file of the download names is taken too, when no table does
        Belt_(); const ulong more = 0x3000000031; Data(@"res\1_-_Belt", Make.Thing(Belt, Mesh, "Belt", Cloth, more)); Data(@"res\1_-_Trim", Make.Thing(more, Mesh, "Trim")); OnlyInGame("Trim"); c = Read(); Assert.Contains(c.Needs(c.Versions[1].Models), f => f.Name == "Trim" && f.Installed is not null);
        // a file of the game's own patch, which the big forges don't have, stays the game's
        Belt_(); OnlyInGame("Pouch"); ulong own = Others.Hash(new DatafileRecord { Id = Pouch, Bytes = new byte[13] }); var was = Others.Patched; Others.Patched = [.. was, own];
        try { Assert.Null(Read().Versions[0].Models.Single(p => p.Name == "Pouch").File); } finally { Others.Patched = was; }
        // so does one of the big forges
        Belt_(); File.Delete(_t[@"mod\res\1_-_Pouch.data"]); File.WriteAllBytes(_t["big"], ForgeTests.Tool(4, Entry(Make.Thing(Pouch, Mesh, "Pouch")))); _forges[1].Dispose(); _forges[1] = ForgeFile.Open(_t["big"], FileShare.Read); Assert.Null(Read().Versions[0].Models.Single(p => p.Name == "Pouch").File);
    }

    [Fact]
    public void Of_files_only_the_game_has_each_stands_for_itself_and_the_downloads_come_first()
    {
        const ulong gloves = 0x3000000041;
        // the pouch's file has a copy of the cloth, whose own file is another one; pouch and gloves are only in the game
        void Belt_(params string[] inGame)
        {
            if (Directory.Exists(_t["mod"])) Directory.Delete(_t["mod"], true); Download(Thigh); File.Delete(_t[@"mod\res\1_-_Textures.data"]); Data(@"res\1_-_Cloth", Make.Thing(Cloth, Material, "Cloth")); Data(@"res\1_-_Pouch", Make.Thing(Pouch, Mesh, "Pouch", Cloth), Make.Thing(Cloth, Material, "Cloth")); Data(@"res\1_-_Gloves", Make.Thing(gloves, Mesh, "Gloves", Cloth));
            Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (6, Make.Visual), (7, Make.Visual)], new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Visual, Belt), (6, Make.Visual, Pouch), (7, Make.Visual, gloves)), new Make.R(0xE2, 0, [], (1, Make.Sub, Green)))); if (inGame.Length > 0) OnlyInGame(inGame);
        }
        string Seen() { var c = Read(); var v = Assert.Single(c.Versions); c.Use(v); return string.Join(" ", v.Models.Select(p => p.Name + (p.Support ? "*" : "")).Order(StringComparer.Ordinal)) + ": " + string.Join(" ", c.Needs(v.Models.Where(p => p.Name != "Pouch")).Select(f => f.Name).Order(StringComparer.Ordinal)); }
        Belt_(); string whole = Seen(); Assert.Equal("Belt Gloves Pouch: Belt Cloth Gloves", whole);
        foreach (var l in new string[][] { ["Pouch", "Gloves"], ["Pouch", "Gloves", "Cloth"] }) { Belt_(l); Assert.Equal(whole, Seen()); }
        // a download that has only the copy: another file of that number is none of its business, also where the gloves are taken from the game
        foreach (var l in new string[][] { ["Cloth"], ["Cloth", "Gloves"] }) { Belt_(l); var c = Read(); c.Use(c.Versions[0]); Assert.DoesNotContain(c.Needs(c.Versions[0].Models), f => f.Name == "Cloth"); }

        // two of them with one name in the game's list, and what stands behind a dot in it: each has its own content, which another slot's belt has otherwise
        Belt_(); const string name = "Wolf_5.56"; var two = new[] { "Pouch", "Gloves" }.Select(f => { string p = _t[$@"mod\res\1_-_{f}.data"]; var b = File.ReadAllBytes(p); File.Delete(p); var r = Datafile.Read(0, "", "", b, null).Recs[0]; return ForgeEntry.New(r.Id, r.Type, name, 1, b); }).ToArray();
        _forges[3].Dispose(); File.WriteAllBytes(_t["twice"], ForgeTests.Tool(4, two)); _forges[3] = ForgeFile.Open(_t["twice"], FileShare.Read); string slot = Directory.CreateDirectory(_t["slot 1"]).FullName;
        File.WriteAllBytes(Path.Combine(slot, "1_-_a.data"), DatafileCodec.Build([Make.Thing(Pouch, Mesh, "Pouch", 1)])); File.WriteAllBytes(Path.Combine(slot, "1_-_b.data"), DatafileCodec.Build([Make.Thing(gloves, Mesh, "Gloves", 1)]));
        { var c = Read(); var v = c.Versions[0]; c.Use(v); Assert.Equal(2, v.Models.Count(p => p.Name == name)); var ids = c.Own(c.Needs(v.Models), Recipe.Slots[3], false, [slot], null).Ids; Assert.Contains(ids.Keys, k => k.Id == Pouch); Assert.Contains(ids.Keys, k => k.Id == gloves); }
    }

    [Fact]
    public void The_menus_in_the_game_folder_are_read_once_for_all_versions()
    {
        Download(Thigh); File.Delete(_t[@"mod\res\1_-_Pouch.data"]); Data(@"res\1_-_Pouch", Make.Thing(Pouch, Mesh, "Pouch", Cloth)); OnlyInGame("Pouch"); Menu(@"menu\Configs\Belts\Fox", "Group", "variant=Red | Red", "variant=Blue | Blue");
        int times = 0; var real = Choices.AllInGame; Choices.AllInGame = (game, not) => { times++; return real(game, not); };
        try { Assert.Equal(2, Read().Versions.Count); Assert.Equal(1, times); } finally { Choices.AllInGame = real; }
    }

    /// <summary>A belt with two holsters, all of its parts in one table, and no settings files.</summary>
    void Wolf()
    {
        const ulong drop = 0x3000000011, hook = 0x3000000012, band = 0x3000000013, clip = 0x3000000014;
        Data(@"res\1_-_Wolf_Holster_DropLeg", Make.Hung(drop, "drop", 0xDED10611)); Data(@"res\1_-_Wolf_Holster_Hook", Make.Hung(hook, "hook", 0xDED10611)); Data(@"res\1_-_WolfBelt", Make.Hung(band, "band", 0xDED10611)); Data(@"res\1_-_Wolf_Clip", Make.Hung(clip, "clip", 0xDED10611));
        Data(@"res\1_-_Wolf_Addon", Make.Rig(OwnHolster, "Wolf_Addon", [.. Thigh.Select((b, i) => (b, i == 0 ? -1 : b == Skeleton.PistolBone ? 1 : 0))]));
        Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (5, Make.Visual), (6, Make.Visual), (7, Make.Visual), (8, Make.Visual), (9, Make.Visual)],
            new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (5, Make.Visual, drop), (6, Make.Visual, hook), (7, Make.Visual, band), (8, Make.Visual, clip), (9, Make.Visual, OwnHolster)), new Make.R(0xE2, 0, [], (1, Make.Sub, Green))));
    }
    void Menu(string folder, string name, params string[] lines) { Directory.CreateDirectory(_t[folder]); File.WriteAllLines(Path.Combine(_t[folder], name + ".ini"), lines); }

    [Fact]
    public void The_settings_of_a_belts_menu_are_found_in_the_game_folder_or_it_is_said_that_there_are_none()
    {
        float[] at = [0.1f, 0.2f, 0.3f, 0, 0, 0, 1], other = [0.4f, 0.1f, 0.2f, 0, 0, 1, 0]; string[] holster = ["active=Hook", "variant=Drop leg | Drop leg", "variant=Hook | Hook", $"bone=Drop leg | 0xA33F821D=Hips,{Numbers(at)}", $"bone=Hook | 0xA33F821D=Hips,{Numbers(other)}"], clip = ["active=None", "variant=None |", "variant=Clip | Clip"], follow = ["hidden=1", "show_if=Clip:Clip"];
        const string Follow = "Follow_Wolf_Clip_LOD0_~1", Here = @"menu\Configs\Belts\Wolf", Beside = @"menu\Configs\Belts\Fox"; Wolf();
        // nowhere: one version with everything in it, and what to do about that; why there is none for each holster is said only where the player can change it
        void None(string? also = null) { var c = Read(); var v = Assert.Single(c.Versions); Assert.Null(v.Pick); Assert.Equal(4, v.Models.Count); Assert.Equal([TextTable.NoteAllHolsters("wolf holster drop leg, wolf holster hook") + (also is null ? "" : " " + also)], v.Notes); Assert.Empty(c.Menu); }
        None(); Menu(Beside, "Shoes", "variant=Red | Red", "variant=Blue | Blue"); None();
        // (nor is it said that it has holsters to pick from: two parts called so may be one holster and its strap)
        Assert.StartsWith("These parts have to do with a holster", Read().Versions[0].Notes[0]); Assert.Contains("Some belts have an extra menu in the game", Read().Versions[0].Notes[0]);
        // another belt's menu: its words would fit, but it doesn't name this belt's models, or nearly only others. It might be this one's all the same, and that is said
        Menu(Beside, "Holster", holster); Menu(Beside, "Clip", clip); None(TextTable.NoteMenuWhich);
        Menu(Beside, Follow, follow); foreach (int i in new[] { 1, 2 }) Menu(Beside, $"Follow_Fox_Part{i}_LOD0_~1", follow); None(TextTable.NoteMenuWhich);
        // this belt's: a version for each holster, with the pistol's place, and where the settings are from; also with a file of another menu above it
        Menu(Here, "Holster", holster); Menu(Here, "Clip", clip); Menu(Here, Follow, follow); Menu(@"menu\Configs\Belts", "Other", "variant=Red | Red", "variant=Blue | Blue");
        void Three(params string[] told) { var c = Read(); Assert.Equal(["Hook", "Drop leg", ""], c.Versions.Where(v => !v.Every).Select(v => v.Pick)); Assert.Equal(["Hook", "Drop leg"], c.Versions.Where(v => v.Every).Select(v => v.Pick)); Assert.Equal(other, c.Versions[0].Place); Assert.Equal(at, c.Versions[1].Place); Assert.Equal(["WolfBelt", "Wolf_Holster_Hook"], c.Versions[0].Models.Select(p => p.Name).Order(StringComparer.Ordinal)); Assert.Equal(told, c.Menu); Assert.All(c.Versions, v => Assert.DoesNotContain(v.Notes, n => n.Contains("have to do with a holster"))); }
        Three(TextTable.NoteMenuInGame(Here));
        // a copy of it says nothing new; one with other contents does, and then nobody knows which of the two counts: not the first by its name, without a word
        const string Copy = Here + " - Copy"; Menu(Copy, "Holster", holster); Menu(Copy, "Clip", clip); Menu(Copy, Follow, follow); Assert.StartsWith("The folder you gave doesn't have all the settings", Assert.Single(Read().Menu)); Assert.Equal(5, Read().Versions.Count);
        Menu(Copy, "Holster", holster[..3]); None(TextTable.NoteMenuWhich); File.Delete(Path.Combine(_t[Here], Follow + ".ini")); Menu(Here, "Hook", "variant=Hook | Hook~Wolf_Holster_Hook"); None(TextTable.NoteMenuWhich); File.Delete(Path.Combine(_t[Here], "Hook.ini")); Menu(Here, Follow, follow); Directory.Delete(_t[Copy], true);
        // so does one inside its folder, or in the one above, where "Other" lies too
        const string Inside = Here + @"\Backup", Above = @"menu\Configs\Belts"; Menu(Inside, "Holster", holster); Menu(Inside, "Clip", clip); Menu(Inside, Follow, follow); Three(TextTable.NoteMenuInGame(Here)); Menu(Inside, "Holster", holster[..3]); None(TextTable.NoteMenuWhich); Directory.Delete(_t[Inside], true);
        Menu(Above, "Holster", holster[..3]); Menu(Above, "Clip", clip); Menu(Above, Follow, follow); None(TextTable.NoteMenuWhich); foreach (var f in new[] { "Holster", "Clip", Follow }) File.Delete(Path.Combine(_t[Above], f + ".ini")); Three(TextTable.NoteMenuInGame(Here));
        // one menu in two folders, one in the other: read as one, whether the upper one names models in full or not; not with another menu beside the lower one
        const string Lower = Here + @"\More"; Directory.CreateDirectory(_t[Lower]); void Down(string f) => File.Move(Path.Combine(_t[Here], f + ".ini"), Path.Combine(_t[Lower], f + ".ini")); Down("Holster"); Three(TextTable.NoteMenuInGame(Here));
        Down(Follow); Three(TextTable.NoteMenuInGame(Here)); Menu(Here + @"\Fox", "Boots", "variant=Red | Red", "variant=Blue | Blue"); Assert.Equal([TextTable.NoteMenuInGame(Lower)], Read().Menu); Directory.Delete(_t[Here + @"\Fox"], true);
        foreach (var f in new[] { "Holster", Follow }) File.Move(Path.Combine(_t[Lower], f + ".ini"), Path.Combine(_t[Here], f + ".ini"));
        // (each of the two names some in full)
        Down("Clip"); Menu(Lower, "Follow_WolfBelt_LOD0_~1", "hidden=1", "show_if=Clip:None"); Three(TextTable.NoteMenuInGame(Here)); File.Move(Path.Combine(_t[Lower], "Clip.ini"), Path.Combine(_t[Here], "Clip.ini")); Directory.Delete(_t[Lower], true);
        // menus beside it that name some of its parts in full: another belt's with holsters of its own, a lighter version's, a fuller one's, one for pouches alone. None is this one's, and none is in its way
        void Follows(string folder, params string[] models) { foreach (var m in models) Menu(folder, $"Follow_{m}_LOD0_~1", "hidden=1", "show_if=Nothing:At all"); } string[] mine = ["Wolf_Clip", "WolfBelt"]; foreach (var m in mine[1..]) Menu(Here, $"Follow_{m}_LOD0_~1", "hidden=1", "show_if=Clip:None");
        Follows(Beside, "Wolf_Clip", "Fox_Bag"); foreach (int i in new[] { 1, 2 }) File.Delete(Path.Combine(_t[Beside], $"Follow_Fox_Part{i}_LOD0_~1.ini")); Three(TextTable.NoteMenuInGame(Here));
        const string Light = @"menu\Configs\Belts\Wolf light", Pouches = @"menu\Configs\Pouches"; Menu(Light, "Holster", holster[..3]); Follows(Light, "Wolf_Clip"); Three(TextTable.NoteMenuInGame(Here)); Menu(Pouches, "Bag", "variant=Clip | Clip~Wolf_Clip", "variant=Bag | Bag"); Three(TextTable.NoteMenuInGame(Here));
        // (also where this belt's own menu names one that the belt doesn't have: its four against the one)
        Menu(Here, "Extra", "variant=On | A~WolfBelt, B~Wolf_Holster_Hook, C~Wolf_Holster_DropLeg, D~Wolf_Gone"); { var (own, at2, unsure) = Choices.InGame(Choices.AllInGame(_t.Dir, _t["mod"]), ["WolfBelt", "Wolf_Clip", "Wolf_Holster_Hook", "Wolf_Holster_DropLeg"]); Assert.NotNull(own); Assert.False(unsure); Assert.Equal(_t[Here], at2); } File.Delete(Path.Combine(_t[Here], "Extra.ini"));
        const string Full = @"menu\Configs\Belts\Wolf full"; Menu(Full, "Holster", holster[..3]); Follows(Full, [.. mine, "Wolf_Rope", "Wolf_Radio"]); Three(TextTable.NoteMenuInGame(Here)); foreach (var d in new[] { Light, Pouches, Full }) Directory.Delete(_t[d], true);
        // this belt's own has no file called after a holster, and the other one has: that doesn't make it this belt's
        File.Move(Path.Combine(_t[Here], "Holster.ini"), Path.Combine(_t[Here], "Pistol.ini")); Three(TextTable.NoteMenuInGame(Here)); File.Move(Path.Combine(_t[Here], "Pistol.ini"), Path.Combine(_t[Here], "Holster.ini"));
        // the other one names more of this belt's parts than its own, which names no others: nobody knows
        Follows(Beside, "WolfBelt"); File.Delete(Path.Combine(_t[Here], "Follow_WolfBelt_LOD0_~1.ini")); None(TextTable.NoteMenuWhich); File.Delete(Path.Combine(_t[Beside], "Follow_WolfBelt_LOD0_~1.ini")); Menu(Here, "Follow_WolfBelt_LOD0_~1", "hidden=1", "show_if=Clip:None");
        // a stray character that no text has, as some programs leave it at the end of a file
        File.AppendAllText(Path.Combine(_t[Here], "Clip.ini"), "\0"); Three(TextTable.NoteMenuInGame(Here));
        // the unpacked folder isn't searched
        Directory.Move(_t["menu"], _t["later"]); Directory.CreateDirectory(_t[@"Extracted\DataPC_patch_01.forge"]); Directory.Move(_t["later"], _t[@"Extracted\menu"]); None(); Directory.Move(_t[@"Extracted\menu"], _t["menu"]);
        // the download's own come first; one of them that says nothing about the holsters doesn't stand in the way of the game's
        Settings("Clip", clip); Three(TextTable.NoteMenuInGame(Here)); Settings("Holster", holster); Three();
        // a belt with one holster: nothing to say
        Directory.Delete(_t["menu"], true); Directory.Delete(_t[@"mod\menu"], true); Download(Thigh); Assert.All(Read().Versions, v => Assert.Empty(v.Notes));
    }

    [Fact]
    public void A_menu_that_has_no_place_for_the_pistol_is_told_before_a_version_is_picked()
    {
        string[] holster = ["active=Hook", "variant=Drop leg | Drop leg", "variant=Hook | Hook"]; string place = $"0xA33F821D=Hips,{Numbers([0.1f, 0.2f, 0.3f, 0, 0, 0, 1])}"; Wolf(); Settings("Clip", "active=None", "variant=None |", "variant=Clip | Clip");
        Settings("Holster", holster); var c = Read(); Assert.Equal(5, c.Versions.Count); Assert.Equal([TextTable.NoteNoPlaces], c.Menu);
        Settings("Holster", [.. holster, $"bone=Hook | {place}"]); Assert.Empty(Read().Menu);
        // another choice moves it: that is told with the version
        Settings("Holster", holster); Settings("Height", "variant=High |", $"bone=High | {place}"); Assert.Empty(Read().Menu);
    }

    static string Numbers(float[] l) => string.Join(",", l.Select(f => f.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    void Settings(string name, params string[] lines) { string d = _t[@"mod\menu\Belts"]; Directory.CreateDirectory(d); File.WriteAllLines(Path.Combine(d, name + ".ini"), lines); }

    [Fact]
    public void The_slots_files_are_laid_out_for_a_mod_tool_and_the_downloads_are_copied_as_they_are()
    {
        Download(Thigh); var c = Read(); var v = c.Versions[0]; var b = Recipe.Slots[25]; var t = c.Table(b, v, new HashSet<Part>()); string to = _t["out"];
        var l = Converter.Write(_t["mod"], to, b, t, c.Needs(v.Models.Append(v.Holster!)), "how", "46_-_TEAMMATE_Template.data");
        Assert.Equal([@"DataPC_patch_01.forge\Extracted\46_-_TEAMMATE_Template.data\1_-_TP_BeltSlot26.BuildTable", @"DataPC_Resources_patch_01.forge\1_-_Belt.data", @"DataPC_Resources_patch_01.forge\1_-_Pouch.data", @"DataPC_Resources_patch_01.forge\1_-_Textures.data", @"DataPC_Resources_patch_01.forge\1_-_Holster.data", "HOW TO INSTALL.txt"], l);
        Assert.Equal(t.Bytes, Converter.FromFile(File.ReadAllBytes(Path.Combine(to, l[0])), "TP_BeltSlot26").Bytes);
        Assert.Equal(File.ReadAllBytes(_t[@"mod\res\1_-_Belt.data"]), File.ReadAllBytes(Path.Combine(to, l[1])));
        Assert.Contains("isn't empty", Assert.Throws<RefusalException>(() => Converter.Write(_t["mod"], to, b, t, [], "", "t")).Message);
        // a file that has gone since: refused, and nothing is left of what was written before it
        Assert.Equal("OUTPUT", Assert.Throws<RefusalException>(() => Converter.Write(_t["mod"], _t["out2"], b, t, [new ModFile(_t["gone.data"], "gone", [1])], "", "t")).Code); Assert.False(Directory.Exists(_t["out2"]));
        Directory.CreateDirectory(_t["mine"]); Assert.Throws<RefusalException>(() => Converter.Write(_t["mod"], _t["mine"], b, t, [new ModFile(_t["gone.data"], "gone", [1])], "", "t")); Assert.Empty(Directory.EnumerateFileSystemEntries(_t["mine"]));   // the player's own empty folder stays
        // a drive that has gone since
        if (Enumerable.Range('D', 23).Select(d => $@"{(char)d}:\").FirstOrDefault(d => !Directory.Exists(d)) is { } gone) Assert.Equal("OUTPUT", Assert.Throws<RefusalException>(() => Converter.Write(_t["mod"], gone + @"a\b", b, t, [], "", "t")).Code);
    }

    [Fact]
    public void A_belt_this_program_has_made_for_a_slot_is_no_version_of_the_downloads_beside_it()
    {
        Download(Thigh); var c = Read(); var b = Recipe.Slots[1]; int versions = c.Versions.Count; string about = App.HowToInstall("Wolf Belt", b, null, "", null, null, null);
        Converter.Write(_t["mod"], _t[@"made"], b, c.Table(b, c.Versions[0], new HashSet<Part>()), c.Needs(c.Versions[0].Models), about, "46_-_TEAMMATE_Template.data"); Directory.Move(_t["made"], _t[@"mod\Wolf Belt - Belt slot 02"]);
        c = Read(); Assert.Equal(versions, c.Versions.Count); Assert.Equal(["Wolf Belt - Belt slot 02"], c.Made); Assert.DoesNotContain(c.Versions, v => v.Folder.Contains("slot"));
        // a mod with a file of that name is one all the same; and so is such a belt when its own folder is given
        File.WriteAllText(_t[@"mod\Wolf Belt - Belt slot 02\HOW TO INSTALL.txt"], "Copy the files."); c = Read(); Assert.Empty(c.Made); Assert.True(c.Versions.Count > versions);
        File.WriteAllText(_t[@"mod\HOW TO INSTALL.txt"], about); Assert.Empty(Read().Made);
    }

    [Fact]
    public void Only_the_files_beside_the_picked_versions_own_are_named()
    {
        Download(Thigh); File.Delete(_t[@"mod\team\1_-_Eyes.BuildTable"]);
        foreach (var (dir, colour) in new[] { ("slim", Blue), ("wide", Green) })
        {
            Table($@"{dir}\1_-_Eyes", Make.Table(Eyes, "Eyes", Columns, new Make.R(0xE1, 1, [], (1, Make.Sub, colour), (2, Make.Visual, Belt))));
            Data($@"{dir}\1_-_Belt", Make.Thing(Belt, Mesh, "Belt " + dir));
        }
        File.Delete(_t[@"mod\res\1_-_Belt.data"]);
        var c = Read(); Assert.Equal(2, c.Versions.Count);
        foreach (var v in c.Versions)
        {
            var files = c.Needs(v.Models); string mine = Path.GetFileName(Path.GetDirectoryName(files[0].Path)!), other = mine == "slim" ? "wide" : "slim";
            var said = c.Others(files); Assert.Equal($"{TextTable.NoteTwoFiles("belt", mine, other)} {TextTable.NoteTwoFilesListed}", Assert.Single(said, n => !Note.IsQuiet(n))); Assert.Contains($@"{mine}\1_-_Belt.data is used, {other}\1_-_Belt.data isn't", Assert.Single(said, Note.IsQuiet));
        }
    }

    /// <summary>A material with one colour target for each position.</summary>
    static DatafileRecord Coloured(ulong id, string name, params int[] at) =>
        Make.Record(id, Material, name, [.. BitConverter.GetBytes(id), .. BitConverter.GetBytes(Material), 1, .. at.SelectMany(p => (byte[])[.. BitConverter.GetBytes(0x92B95F74u), .. Enumerable.Range(0, 16).Select(k => (byte)(k == p ? 1 : 0))])]);

    [Fact]
    public void A_belt_in_the_vests_colour_is_given_its_own_in_copies()
    {
        Download(Thigh); Data(@"res\1_-_Textures", Make.Thing(Textures, Mesh, "Textures"), Coloured(Cloth, "Cloth", 6, 4, 6));
        var c = Read(); var v = c.Versions[0]; var files = c.Needs(v.Models.Append(v.Holster!)); Assert.Equal((false, true), c.Colour(v.Models));
        var (made, all) = c.Own(files, Recipe.Slots[0], true, [], null); var ids = all.ToDictionary(k => k.Key.Id, k => k.Value); Assert.Equal(["Belt_BeltSlot01", "Pouch_BeltSlot01", "Textures_BeltSlot01", "Holster"], made.Select(f => f.Name)); Assert.Null(made[3].Changed);
        Assert.Equal([Belt, Pouch, Textures, Cloth], ids.Keys.Order()); Assert.Equal(4, ids.Values.Concat(ids.Keys).Distinct().Count() - 4); Assert.All(ids.Values, i => Assert.False(Recipe.Own(i) || Recipe.InBand(i)));
        // the material reads the belts' position where it read the vest's, and only there; what names it names the copy
        var cloth = Datafile.Read(1, "", "", made[2].Changed!, null).Recs[1]; Assert.Equal(ids[Cloth], cloth.Id);
        var at = TemplateRecord.Occurrences32(cloth.Bytes, 0x92B95F74).Select(o => Array.IndexOf(cloth.Bytes, (byte)1, o + 4) - o - 4); Assert.Equal([13, 4, 13], at);
        var belt = Datafile.Read(1, "", "", made[0].Changed!, null).Recs.Single(); Assert.Equal(ids[Belt], belt.Id); Assert.Single(TemplateRecord.Occurrences(belt.Bytes, ids[Cloth])); Assert.Empty(TemplateRecord.Occurrences(belt.Bytes, Cloth));
        // the table names the copies, and the author's holster
        Assert.Equal($"1:{ids[Belt]:X} 2:9000000001 3:9000000003 4:{ids[Pouch]:X} 6:{OwnHolster:X} 7:{ids[Textures]:X}", Row(c.Table(Recipe.Slots[0], v, new HashSet<Part>(), all), 0));
        // the same numbers every time, others for another slot, and the converter reads its own work: a belt with a colour of its own
        Assert.Equal(all, c.Own(files, Recipe.Slots[0], true, [], null).Ids); Assert.Empty(all.Values.Intersect(c.Own(files, Recipe.Slots[1], true, [], null).Ids.Values));
        Converter.Write(_t["mod"], _t["out"], Recipe.Slots[0], c.Table(Recipe.Slots[0], v, new HashSet<Part>(), all), made, "", "46_-_TEAMMATE_Template.data");
        Assert.Equal(File.ReadAllBytes(_t[@"mod\res\1_-_Holster.data"]), File.ReadAllBytes(_t[@"out\DataPC_Resources_patch_01.forge\1_-_Holster.data"]));
        Patch(new Looks(Make.Figure()).LookTable(Recipe.Slots[0], new Looks(Make.Figure()).Bodies.ToDictionary(k => k.Key, _ => new Row(0x500, []))));
        Directory.Delete(_t["mod"], true); Directory.Move(_t["out"], _t["mod"]); var d = Read(); Assert.Equal((true, false), d.Colour(Assert.Single(d.Versions).Models));
    }

    /// <summary>A download with a folder per version, each with files of the same names and numbers: another belt, the same buckle, and the same cloth inside a file of its own.</summary>
    void TwoVersions(string slim = "slim", string wide = "wide")
    {
        foreach (var (dir, colour) in new[] { ("slim", Blue), ("wide", Green) })
        {
            Table($@"{dir}\1_-_Eyes", Make.Table(Eyes, "Eyes", Columns, new Make.R(0xE1, 1, [], (1, Make.Sub, colour), (2, Make.Visual, Belt))));
            Data($@"{dir}\1_-_Belt", Make.Thing(Belt, Mesh, "Belt", Pouch, Textures), Make.Thing(Cloth, Mesh, dir == "slim" ? slim : wide)); Data($@"{dir}\1_-_Buckle", Make.Thing(Pouch, Mesh, "Buckle")); Data($@"{dir}\1_-_Textures", Make.Thing(Textures, Mesh, "Textures", Belt));
        }
    }

    [Fact]
    public void Two_versions_that_use_the_same_numbers_for_different_files_get_files_of_their_own()
    {
        TwoVersions(); var c = Read(); Assert.Equal(2, c.Versions.Count);
        (List<ModFile> Files, Dictionary<(ModFile File, ulong Id), ulong> Ids) For(int v, int slot) => c.Own(c.Needs(c.Versions[v].Models), Recipe.Slots[slot], false, [], null); var (a, b) = (For(0, 25), For(1, 26));
        // only what is in the belt's file differs; what names the belt is copied with it, the buckle stays shared
        foreach (var (made, key) in new[] { (a, "BeltSlot26"), (b, "BeltSlot27") })
        {
            Assert.Equal([$"Belt_{key}", "Buckle", $"Textures_{key}"], made.Files.Select(f => f.Name).Order()); Assert.Null(made.Files.Single(f => f.Name == "Buckle").Changed);
            var belt = Datafile.Read(1, "", "", made.Files.Single(f => f.Name.StartsWith("Belt_")).Changed!, null).Recs; var textures = Datafile.Read(1, "", "", made.Files.Single(f => f.Name.StartsWith("Textures_")).Changed!, null).Recs.Single();
            ulong Now(ulong id) => made.Ids.Single(i => i.Key.Id == id).Value; Assert.Equal([Now(Belt), Now(Cloth)], belt.Select(r => r.Id));
            Assert.Single(TemplateRecord.Occurrences(belt[0].Bytes, Pouch)); Assert.Single(TemplateRecord.Occurrences(belt[0].Bytes, Now(Textures))); Assert.Single(TemplateRecord.Occurrences(textures.Bytes, Now(Belt))); Assert.Empty(TemplateRecord.Occurrences(textures.Bytes, Belt));
        }
        Assert.Empty(a.Ids.Values.Intersect(b.Ids.Values)); Assert.Empty(a.Files.Select(f => f.Name).Intersect(b.Files.Select(f => f.Name)).Except(["Buckle"]));
        var none = new HashSet<Part>(); Assert.StartsWith($"1:{a.Ids.Single(i => i.Key.Id == Belt).Value:X} ", Row(c.Table(Recipe.Slots[25], c.Versions[0], none, a.Ids), 0)); Assert.StartsWith($"1:{b.Ids.Single(i => i.Key.Id == Belt).Value:X} ", Row(c.Table(Recipe.Slots[26], c.Versions[1], none, b.Ids), 0));
        // written into one unpacked folder, neither takes a file of the other's place, but for the one that is the same
        var files = new List<string>(); foreach (var (made, v, slot) in new[] { (a, 0, 25), (b, 1, 26) }) files.AddRange(Converter.Write(_t["mod"], _t["out" + slot], Recipe.Slots[slot], c.Table(Recipe.Slots[slot], c.Versions[v], none, made.Ids), made.Files, "", "46_-_TEAMMATE_Template.data").Where(f => !f.EndsWith(".txt")));
        Assert.Equal(@"DataPC_Resources_patch_01.forge\1_-_Buckle.data", Assert.Single(files.GroupBy(f => f).Where(g => g.Count() > 1)).Key);
    }

    [Fact]
    public void The_same_version_twice_shares_its_files_and_one_in_the_game_or_another_slot_counts_too()
    {
        TwoVersions("same", "same"); var c = Read(); Assert.All(c.Versions, v => { var made = c.Own(c.Needs(v.Models), Recipe.Slots[25], false, [], null); Assert.Empty(made.Ids); Assert.All(made.Files, f => Assert.Null(f.Changed)); });
        // another content in what was made ready for another slot, and in the player's game
        var v0 = c.Needs(c.Versions[0].Models); File.WriteAllBytes(Put(@"..\other\DataPC_Resources_patch_01.forge\1_-_Sth.data", []), DatafileCodec.Build([Make.Thing(77, Mesh, "x"), Make.Thing(Cloth, Mesh, "another")]));
        Assert.Contains("Belt_BeltSlot26", c.Own(v0, Recipe.Slots[25], false, [_t["other"], _t["gone"]], null).Files.Select(f => f.Name));
        File.WriteAllBytes(_t["patch"], ForgeTests.Tool(4, Entry(Make.Thing(Pouch, Mesh, "Another buckle")))); _forges[3].Dispose(); _forges[3] = ForgeFile.Open(_t["patch"], FileShare.Read); c = Read();
        Assert.Contains("Buckle_BeltSlot26", c.Own(c.Needs(c.Versions[0].Models), Recipe.Slots[25], false, [], null).Files.Select(f => f.Name));
        // inside a file of the patch with a number of its own; and in the player's unpacked folder, not repacked yet
        File.WriteAllBytes(_t["patch2"], ForgeTests.Tool(4, Entry(Make.Thing(78, Mesh, "Another mod's"), Make.Thing(Pouch, Mesh, "Another buckle")))); _forges[3].Dispose(); _forges[3] = ForgeFile.Open(_t["patch2"], FileShare.Read); c = Read();
        Assert.Contains("Buckle_BeltSlot26", c.Own(c.Needs(c.Versions[0].Models), Recipe.Slots[25], false, [], null).Files.Select(f => f.Name));
        File.WriteAllBytes(_t["patch3"], ForgeTests.Tool(4, Entry(Make.Thing(78, Mesh, "x")))); _forges[3].Dispose(); _forges[3] = ForgeFile.Open(_t["patch3"], FileShare.Read); c = Read(); Assert.Empty(c.Own(c.Needs(c.Versions[0].Models), Recipe.Slots[25], false, [], null).Ids);
        File.WriteAllBytes(Put(@"..\root\DataPC_Resources_patch_01.forge\1_-_Sth.data", []), DatafileCodec.Build([Make.Thing(79, Mesh, "x"), Make.Thing(Pouch, Mesh, "a buckle not repacked yet")]));
        string[] In() => [.. (c = Read()).Own(c.Needs(c.Versions[0].Models), Recipe.Slots[25], false, [], _t["root"]).Files.Select(f => f.Name)]; Assert.Contains("Buckle_BeltSlot26", In());
        // there under a higher number than another file of the same ID: it never gets into the game
        string sth = _t[@"root\DataPC_Resources_patch_01.forge\1_-_Sth.data"]; File.Move(sth, sth.Replace("1_-_", "46_-_")); File.WriteAllBytes(sth, DatafileCodec.Build([Make.Thing(79, Mesh, "a mod's")])); Assert.DoesNotContain("Buckle_BeltSlot26", In());
        // one with this number that can't be read as a whole (the second record's size is wrong): the belt gets its own, to be sure
        var broken = DatafileCodec.Build([Make.Thing(80, Mesh, "x"), Make.Thing(Pouch, Mesh, "Buckle")]); File.WriteAllBytes(sth, broken); File.Delete(sth.Replace("1_-_", "46_-_")); Assert.DoesNotContain("Buckle_BeltSlot26", In()); broken[31 + 2 + 14 + 8 + 2] ^= 1; Assert.Throws<RefusalException>(() => Datafile.Read(80, "", "", broken, null)); File.Delete(sth.Replace("1_-_", "46_-_")); Assert.DoesNotContain("Buckle_BeltSlot26", In()); File.WriteAllBytes(sth, broken); Assert.Contains("Buckle_BeltSlot26", In());
        // what a slot's table names counts among what the belts need
        Assert.Equal([5, 0xE00000001, Belt], Patcher.Needs([new Datafile { Id = 5 }], [new Content(Make.Table(Eyes, "Eyes", Columns, new Make.R(0xE1, 1, [], (1, Make.Sub, 0xE00000001), (2, Make.Visual, Belt)))), new Content()]));
    }

    [Fact]
    public void A_file_that_something_has_open_isnt_passed_over_in_the_look_for_clashing_numbers()
    {
        // the player's unpacked folder and what was made for another slot: each has a file that could use the same number for something else
        Download(Thigh); string there = _t[@"root\DataPC_Resources_patch_01.forge\1_-_Another.data"], made = _t[@"slot\res\1_-_Another.data"]; foreach (var p in new[] { there, made }) { Directory.CreateDirectory(Path.GetDirectoryName(p)!); File.WriteAllBytes(p, DatafileCodec.Build([Make.Thing(Pouch, Mesh, "Another mod's")])); }
        var c = Read(); var v = c.Versions.Single(v => v.Models.Any(p => p.Id == Pouch)); c.Use(v); List<ModFile> Own(bool colour = false) => c.OwnOrUnplaced(c.Needs(v.Models), Recipe.Slots[25], colour, [_t["slot"]], _t["root"]).Files;
        Assert.Contains("Pouch_BeltSlot26", Own().Select(f => f.Name));
        foreach (var (p, colour) in new[] { (there, false), (made, true) })
            using (File.Open(p, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var ex = Assert.Throws<RefusalException>(() => Own(colour)); Assert.Equal(("BUSY", TextTable.StopCantOpen("1_-_Another.data"), TextTable.ConvertNothing), (ex.Code, ex.Problem, ex.After)); Assert.StartsWith(p, ex.Why);
            }
        // one that opens, but whose content something has locked: the same, and not the download's fault
        using (var part = File.Open(there, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite)) { part.Lock(0, part.Length); foreach (bool colour in new[] { false, true }) { var ex = Assert.Throws<RefusalException>(() => Own(colour)); Assert.Equal(("BUSY", TextTable.StopCantOpen("1_-_Another.data")), (ex.Code, ex.Problem)); } part.Unlock(0, part.Length); }
        // open for a moment only, as by a virus scanner: waited for
        var held = File.Open(there, FileMode.Open, FileAccess.Read, FileShare.None); var free = new Thread(() => { Thread.Sleep(700); held.Dispose(); }); free.Start(); Assert.Contains("Pouch_BeltSlot26", Own().Select(f => f.Name)); free.Join();
        // one that isn't a datafile is passed over as ever
        File.WriteAllBytes(_t[@"root\DataPC_Resources_patch_01.forge\2_-_Broken.data"], [1, 2, 3]); Assert.Contains("Pouch_BeltSlot26", Own().Select(f => f.Name));
    }

    [Fact]
    public void Another_file_of_that_name_or_one_that_cant_be_copied_is_seen_to_before_anything_is_written()
    {
        // the player's unpacked folder has another file under this name: this one gets the slot's
        Download(Thigh); Directory.CreateDirectory(_t[@"root\DataPC_Resources_patch_01.forge"]); File.WriteAllBytes(_t[@"root\DataPC_Resources_patch_01.forge\1_-_Pouch.data"], DatafileCodec.Build([Make.Thing(0x55, Mesh, "Another mod's")])); var c = Read();
        var made = c.Own(c.Needs(c.Versions[0].Models), Recipe.Slots[25], false, [], _t["root"]); Assert.Equal(["Belt", "Pouch_BeltSlot26", "Textures"], made.Files.Select(f => f.Name)); Assert.All(made.Files, f => Assert.Null(f.Changed)); Assert.Empty(made.Ids);
        // two versions with different files under one number that is too small to be told from a chance one: no copy can be made
        TwoVersions(); foreach (var d in new[] { "slim", "wide" }) { var x = File.ReadAllBytes(_t[$@"mod\{d}\1_-_Belt.data"]); var recs = Datafile.Read(1, "", "", x, null).Recs; Assert.False(recs[0].Opaque); }
        File.Delete(_t[@"mod\team\1_-_Eyes.BuildTable"]); Data(@"slim\1_-_Small", Make.Thing(0x77, Mesh, "Small")); Data(@"wide\1_-_Small", Make.Thing(0x77, Mesh, "Another")); foreach (var d in new[] { "slim", "wide" }) Data($@"{d}\1_-_Belt", Make.Thing(Belt, Mesh, "Belt " + d, 0x77));
        c = Read(); var ex = Assert.Throws<RefusalException>(() => c.Own(c.Needs(c.Versions[0].Models), Recipe.Slots[25], false, [], null)); Assert.Contains("can't be in the game together with another one", ex.Message); Assert.Contains("too small", ex.Why); Assert.EndsWith("Nothing was written.", ex.Message);
    }

    [Fact]
    public void A_belt_with_fixed_colours_or_a_colour_of_its_own_isnt_asked_for_one()
    {
        Download(Thigh); var c = Read(); Assert.Equal((false, false), c.Colour(c.Versions[0].Models));
        Data(@"res\1_-_Textures", Make.Thing(Textures, Mesh, "Textures"), Coloured(Cloth, "Cloth", 13)); c = Read(); Assert.Equal((true, false), c.Colour(c.Versions[0].Models));
    }

    [Fact]
    public void The_colour_is_asked_for_only_when_what_stays_in_the_slot_takes_one()
    {
        // the belt's material follows the vest, the pouch's doesn't; the pouch's comes in the belt's file
        Download(Thigh); File.Delete(_t[@"mod\res\1_-_Textures.data"]); const ulong plain = 0x4000000009;
        Data(@"res\1_-_Belt", Make.Thing(Belt, Mesh, "Belt", Cloth), Coloured(Cloth, "Cloth", 6), Coloured(plain, "Plain", 2)); Data(@"res\1_-_Pouch", Make.Thing(Pouch, Mesh, "Pouch", plain));
        Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (6, Make.Visual)], new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Visual, Belt), (6, Make.Visual, Pouch))));
        var c = Read(); var v = Assert.Single(c.Versions); Part One(ulong id) => v.Models.Single(p => p.Id == id);
        Assert.Equal((false, true), c.Colour(v.Models)); Assert.Equal((false, true), c.Colour([One(Belt)])); Assert.Equal((false, false), c.Colour([One(Pouch)])); Assert.Equal(["Pouch", "Belt"], c.Needs([One(Pouch)]).Select(f => f.Name));
    }

    /// <summary>A download with a folder for each of these versions: the same names and numbers, another belt in each, and what is given beside it.</summary>
    void PerFolder(params (string Folder, ulong[] Also)[] of)
    {
        foreach (var (dir, also) in of)
        {
            Data($@"{dir}\res\1_-_Belt", Make.Thing(Belt, Mesh, "Belt " + dir, also)); foreach (var a in also) Data($@"{dir}\res\1_-_{a:X}", Make.Thing(a, Mesh, $"Thing {a:X}"));
        }
    }

    [Fact]
    public void Versions_in_folders_of_their_own_take_each_file_from_their_own()
    {
        // one table for all beside the folders, which names a belt that each of them has in another make
        PerFolder(("v1", []), ("v2", []), ("v3", []));
        Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", Columns, new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Visual, Belt))));
        var c = Read(); Assert.Empty(c.Skipped); Assert.Empty(c.Unassigned); Assert.Equal(["v1", "v2", "v3"], c.Versions.Select(v => v.Folder));
        foreach (var v in c.Versions) { c.Use(v); Assert.Equal([_t[$@"mod\{v.Folder}\res\1_-_Belt.data"]], c.Needs(v.Models).Select(f => f.Path)); Assert.Equal("", v.Borrowed); }
        // the others' files are those of versions in the list
        c.Use(c.Versions[0]); Assert.All(c.Others(c.Needs(c.Versions[0].Models)).Where(n => !Note.IsQuiet(n)), n => Assert.EndsWith(TextTable.NoteTwoFilesListed, n));
    }

    [Fact]
    public void A_version_that_needs_a_file_only_one_folder_has_is_that_folders()
    {
        PerFolder(("v1", []), ("v2", [Pouch]));
        Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (6, Make.Visual)], new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Visual, Belt), (6, Make.Visual, Pouch))));
        var c = Read(); var v = Assert.Single(c.Versions); Assert.Equal("v2", v.Folder); c.Use(v); Assert.All(c.Needs(v.Models), f => Assert.Contains(@"\v2\", f.Path));
    }

    [Fact]
    public void A_version_whose_own_folder_lacks_the_file_is_offered_with_each_and_says_so()
    {
        PerFolder(("v1", []), ("v2", [])); Data(@"v4\res\1_-_Pouch", Make.Thing(Pouch, Mesh, "Pouch"));
        Table(@"v4\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (6, Make.Visual)], new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Visual, Belt), (6, Make.Visual, Pouch))));
        var c = Read(); Assert.Equal([("v4", "v1"), ("v4", "v2")], c.Versions.Select(v => (v.Folder, v.Borrowed)));
        foreach (var v in c.Versions) { c.Use(v); Assert.Contains(_t[$@"mod\{v.Borrowed}\res\1_-_Belt.data"], c.Needs(v.Models).Select(f => f.Path)); }
        var rows = Words.Versions(c.Versions).Groups.SelectMany(g => g.Rows).Select(r => string.Join("|", r)).ToList(); Assert.Contains(TextTable.VersionBorrowed("v1"), rows[0]); Assert.Contains(TextTable.VersionBorrowed("v2"), rows[1]);
    }

    /// <summary>One table for the belt alone, in this folder.</summary>
    void OnlyBelt(string folder) => Table($@"{folder}\1_-_Eyes", Make.Table(Eyes, "Eyes", Columns, new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Visual, Belt))));
    string[] Files(Converter c, Version v) { c.Use(v); return [.. c.Needs(v.Models).Select(f => Path.GetRelativePath(_t["mod"], f.Path)).Order(StringComparer.Ordinal)]; }

    [Fact]
    public void A_file_that_one_versions_belt_needs_on_top_takes_no_other_version_away()
    {
        // "Full" has a texture that its belt names and the others' don't
        Data(@"Full\Belt", Make.Thing(Belt, Mesh, "full", Textures)); Data(@"Full\Extra", Make.Thing(Textures, Mesh, "x")); Data(@"Plain\Belt", Make.Thing(Belt, Mesh, "plain")); Data(@"Worn\Belt", Make.Thing(Belt, Mesh, "worn")); OnlyBelt("team");
        var c = Read(); Assert.Equal(["Full", "Plain", "Worn"], c.Versions.Select(v => v.Folder)); Assert.Empty(c.Unassigned); Assert.Equal([@"Full\Belt.data", @"Full\Extra.data"], Files(c, c.Versions[0])); Assert.Equal([@"Worn\Belt.data"], Files(c, c.Versions[2]));
    }

    [Fact]
    public void A_versions_own_folder_counts_before_a_nearer_one()
    {
        // the usual files, and a folder with replacements and the same table: two versions, the second with the replacement where there is one
        Data("Belt", Make.Thing(Belt, Mesh, "belt", Textures, Cloth)); Data("Textures", Make.Thing(Textures, Mesh, "usual")); Data("Cloth", Make.Thing(Cloth, Material, "cloth")); Data(@"Black\Textures", Make.Thing(Textures, Mesh, "black")); OnlyBelt("."); OnlyBelt("Black");
        var c = Read(); Assert.Equal(["", "Black"], c.Versions.Select(v => v.Folder).Order(StringComparer.Ordinal)); var black = c.Versions.Single(v => v.Folder == "Black");
        Assert.Equal(["Belt.data", @"Black\Textures.data", "Cloth.data"], Files(c, black)); Assert.Equal(["Belt.data", "Cloth.data", "Textures.data"], Files(c, c.Versions.Single(v => v.Folder == "")));
        c.Use(black); Assert.EndsWith(TextTable.NoteTwoFilesListed, Assert.Single(c.Others(c.Needs(black.Models)), n => !Note.IsQuiet(n)));
    }

    [Fact]
    public void Versions_that_share_the_belt_and_have_a_table_each_are_offered_once_each()
    {
        Data(@"Common\Belt", Make.Thing(Belt, Mesh, "belt", Textures)); foreach (var d in new[] { "Black", "Brown" }) { Data($@"{d}\Textures", Make.Thing(Textures, Mesh, d)); OnlyBelt(d); }
        var c = Read(); Assert.Equal([("Black", ""), ("Brown", "")], c.Versions.Select(v => (v.Folder, v.Borrowed))); Assert.Equal([@"Brown\Textures.data", @"Common\Belt.data"], Files(c, c.Versions[1]));
    }

    [Fact]
    public void A_folder_around_everything_changes_nothing()
    {
        // the table's own folder is the one around the versions' folders; a table beside two makes in folders below it is the same
        foreach (var d in new[] { "Black", "Brown" }) Data($@"Wrap\{d}\Belt", Make.Thing(Belt, Mesh, d)); OnlyBelt(@"Wrap\DataPC_patch_01.forge");
        var c = Read(); Assert.Equal([@"Wrap\Black", @"Wrap\Brown"], c.Versions.Select(v => v.Folder)); Assert.Empty(c.Unassigned); Assert.Equal([@"Wrap\Brown\Belt.data"], Files(c, c.Versions[1]));
        // usual files beside the table, and one of the versions has its own of one of them
        foreach (var d in new[] { "Black", "Brown" }) Data($@"Wrap\{d}\Belt", Make.Thing(Belt, Mesh, d, Cloth)); Data(@"Wrap\Cloth", Make.Thing(Cloth, Material, "usual")); Data(@"Wrap\Black\Cloth", Make.Thing(Cloth, Material, "black"));
        c = Read(); Assert.Equal([@"Wrap\Black\Belt.data", @"Wrap\Black\Cloth.data"], Files(c, c.Versions[0])); Assert.Equal([@"Wrap\Brown\Belt.data", @"Wrap\Cloth.data"], Files(c, c.Versions[1]));
    }

    [Fact]
    public void An_extra_in_a_folder_below_a_versions_isnt_taken_unasked()
    {
        Data(@"Common\Belt", Make.Thing(Belt, Mesh, "belt", Textures)); Data(@"Common\Textures", Make.Thing(Textures, Mesh, "usual")); OnlyBelt("v1"); foreach (var d in new[] { "red", "blue" }) Data($@"v1\Optional {d}\Textures", Make.Thing(Textures, Mesh, d));
        var c = Read(); Assert.Equal([@"Common\Belt.data", @"Common\Textures.data"], Files(c, Assert.Single(c.Versions)));
    }

    [Fact]
    public void A_folder_with_a_table_of_its_own_or_with_shared_files_isnt_called_left_out()
    {
        foreach (var d in new[] { "Black", "Brown" }) { Data($@"{d}\Belt", Make.Thing(Belt, Mesh, d, Textures, Pouch)); Data($@"{d}\Textures", Make.Thing(Textures, Mesh, d)); } OnlyBelt("team");
        Data(@"Special\Textures", Make.Thing(Textures, Mesh, "special")); OnlyBelt("Special"); Data(@"Common\Textures", Make.Thing(Textures, Mesh, "usual")); Data(@"Common\Pouch", Make.Thing(Pouch, Mesh, "pouch"));
        var c = Read(); Assert.Empty(c.Unassigned); Assert.Equal(["Black", "Brown", "Special", "Special"], c.Versions.Select(v => v.Folder).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_folder_whose_belt_nobody_can_name_is_said()
    {
        foreach (var d in new[] { "v1", "v2" }) { Data($@"{d}\Belt", Make.Thing(Belt, Mesh, d, Textures)); Data($@"{d}\Textures", Make.Thing(Textures, Mesh, d)); } Data(@"v3\Textures", Make.Thing(Textures, Mesh, "v3")); OnlyBelt("team");
        var c = Read(); Assert.Equal(["v1", "v2"], c.Versions.Select(v => v.Folder)); Assert.Equal(["Belt"], c.Unassigned); Assert.Contains("v3", Assert.Single(c.Skipped));
    }

    [Fact]
    public void Of_two_with_the_pistols_place_the_one_named_as_a_skeleton_part_is_the_holster()
    {
        Download(Thigh); const ulong addon = 0x300000000A; Data(@"res\1_-_Belt_Addon", Make.Bones(addon, "Belt_Addon", Thigh[6], 5));
        Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (5, Make.Sub), (8, Make.Visual)], new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Visual, Belt), (5, Make.Sub, Hip), (8, Make.Visual, addon))));
        var c = Read(); Assert.Empty(c.Skipped); var v = Assert.Single(c.Versions); Assert.Equal(OwnHolster, v.Holster!.Id); Assert.Equal([addon], v.Skeletons.Select(p => p.Id));
    }

    [Fact]
    public void A_file_that_cant_be_given_to_a_version_is_said_by_name()
    {
        // in each of the two folders the belt differs again, one folder further down
        foreach (var d in new[] { @"v1\a", @"v1\b", @"v2\a", @"v2\b" }) Data($@"{d}\1_-_Belt", Make.Thing(Belt, Mesh, "Belt " + d));
        Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", Columns, new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Visual, Belt))));
        var c = Read(); Assert.Empty(c.Versions); Assert.Equal(["Belt", "Belt"], c.Unassigned); Assert.Equal(2, c.Skipped.Count);
    }

    [Fact]
    public void A_belt_made_for_one_slot_can_be_made_for_another()
    {
        // the game has the slot the belt was made for, still untouched
        var looks = new Looks(Make.Figure()); var slot = looks.LookTable(Recipe.Slots[25], looks.Bodies.ToDictionary(k => k.Key, _ => new Row(0x500, [looks.Holster(Recipe.ThighHolster)]))); Patch(slot);
        Download(Thigh); var c = Read(); var v = c.Versions[0]; Converter.Write(_t["mod"], _t["out"], Recipe.Slots[25], c.Table(Recipe.Slots[25], v, new HashSet<Part>()), c.Needs(v.Models.Append(v.Holster!)), "", "46_-_TEAMMATE_Template.data");
        Directory.Delete(_t["mod"], true); Directory.Move(_t["out"], _t["mod"]); var d = Read();
        Assert.Equal(Row(c.Table(Recipe.Slots[3], v, new HashSet<Part>()), 0), Row(d.Table(Recipe.Slots[3], Assert.Single(d.Versions), new HashSet<Part>()), 0));
    }

    [Fact]
    public void A_belt_whose_file_brings_the_materials_of_others_is_still_a_belt()
    {
        Download(Thigh); var big = new ulong[9000];
        Data(@"res\1_-_Belt", Make.Thing(Belt, Mesh, "Belt", [Cloth, .. big]), Make.Thing(Cloth, Material, "Cloth")); File.Delete(_t[@"mod\res\1_-_Textures.data"]);
        Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (6, Make.Visual)], new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Visual, Belt), (6, Make.Visual, Pouch)), new Make.R(0xE2, 0, [], (1, Make.Sub, Green), (2, Make.Visual, Belt))));
        var c = Read(); Assert.Equal(["Belt,Pouch", "Belt"], c.Versions.Select(v => string.Join(",", v.Models.Where(p => !p.Support).Select(p => p.Name))));
    }

    [Fact]
    public void A_skeleton_part_that_a_table_names_as_a_model_is_no_part_to_leave_out()
    {
        // what the pouches hang from always comes along, at its own place in the row and as its author wrote it
        Download(Thigh); const ulong addon = 0x300000000A; Data(@"res\1_-_Belt_Addon", Make.Bones(addon, "Belt_Addon", 5, 6));
        Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (6, Make.Visual), (8, Make.Visual)], new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Visual, Belt), (6, Make.Visual, Pouch), (8, Make.Visual, addon))));
        var c = Read(); var v = Assert.Single(c.Versions); Assert.Equal([Belt, Pouch], v.Models.Where(p => !p.Support).Select(p => p.Id)); Assert.Equal([addon], v.Skeletons.Select(p => p.Id)); Assert.Null(v.Holster);
        var without = v.Models.Where(p => p.Id == Belt).ToHashSet(); var row = Row(c.Table(Recipe.Slots[0], v, without), 0); Assert.StartsWith($"1:{Pouch:X} ", row); Assert.Contains($"8:{addon:X}", row); Assert.DoesNotContain($"{Belt:X}", row);
    }

    [Fact]
    public void A_holster_that_the_pouches_hang_on_cant_be_left_out()
    {
        Assert.Equal([5u, 7u], Skeleton.HungOn(Make.Hung(1, "x", 5, 0, 7).Bytes)); Assert.Empty(Skeleton.HungOn(Make.Bones(1, "x", 5).Bytes));
        // on the pistol's own bones, as a drawn holster is, or on one that every character has: the holster is a part like the others
        Download([.. Thigh, 5]); Data(@"res\1_-_Pouch", Make.Hung(Pouch, "Pouch", Thigh[6], 99)); Assert.False(Read().Versions[0].HolsterHolds);
        Data(@"res\1_-_Pouch", Make.Hung(Pouch, "Pouch", 5)); var c = Read(); Assert.Equal([true, false], c.Versions.Select(v => v.HolsterHolds)); Assert.NotNull(c.Versions[0].Holster);
    }

    [Fact]
    public void A_file_that_only_brings_materials_is_no_version_and_that_is_said()
    {
        Download(Thigh);
        Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (7, Make.Visual)], new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Visual, Belt), (7, Make.Visual, Textures)), new Make.R(0xE2, 0, [], (1, Make.Sub, Green), (7, Make.Visual, Textures))));
        var c = Read(); Assert.Single(c.Versions); Assert.Contains("only brings materials", Assert.Single(c.Skipped));
    }

    [Fact]
    public void A_broken_file_of_a_download_is_named_with_the_reason_and_not_with_advice_for_the_game()
    {
        Download(Thigh); string one = _t[@"mod\res\1_-_Textures.data"]; var b = File.ReadAllBytes(one); b[31 + 2 + 14 + 8 + 2] ^= 1; File.WriteAllBytes(one, b);
        string? why = null; try { var c = Read(); why = string.Join("; ", c.Skipped); foreach (var v in c.Versions) c.Needs(v.Models); } catch (RefusalException ex) { why = ex.Why; }
        Assert.Contains("Textures", why); Assert.DoesNotContain("Take out the mod", why);
    }

    [Fact]
    public void Of_a_file_beside_and_one_in_a_folder_below_the_one_beside_counts_and_two_alike_are_two_versions()
    {
        Download(Thigh); Data(@"res\black\1_-_Textures", Make.Thing(Textures, Mesh, "Black"), Make.Thing(Cloth, Material, "Black"));
        var c = Read(); Assert.Equal([_t[@"mod\res\1_-_Textures.data"]], c.Needs(c.Versions[1].Models).Select(f => f.Path).Where(p => p.Contains("Textures")));
        Assert.Equal($"{TextTable.NoteTwoFiles("textures", "res", @"res\black")} {TextTable.NoteTwoFilesReplace}", Assert.Single(c.Others(c.Needs(c.Versions[1].Models)), n => !Note.IsQuiet(n)));
        Directory.Move(_t[@"mod\res\black"], _t[@"mod\black"]); Directory.CreateDirectory(_t[@"mod\red"]); File.Move(_t[@"mod\res\1_-_Textures.data"], _t[@"mod\red\1_-_Textures.data"]);
        Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", Columns, new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Visual, Belt))));
        c = Read(); Assert.Equal(["black", "red"], c.Versions.Select(v => v.Folder));
        foreach (var v in c.Versions) { c.Use(v); Assert.Equal([_t[@"mod\res\1_-_Belt.data"], _t[$@"mod\{v.Folder}\1_-_Textures.data"]], c.Needs(v.Models).Select(f => f.Path)); }
    }

    [Fact]
    public void Parts_that_each_bring_a_copy_of_one_material_all_come_along()
    {
        Download(Thigh); File.Delete(_t[@"mod\res\1_-_Textures.data"]); Data(@"res\1_-_Bag", Make.Thing(0x3000000008, Mesh, "Bag"), Make.Thing(Cloth, Material, "Cloth of the bag"));
        Data(@"res\1_-_Pouch", Make.Thing(Pouch, Mesh, "Pouch"), Make.Thing(Cloth, Material, "Cloth"));
        Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", Columns, new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Visual, Belt))));
        var c = Read(); Assert.Equal(["Bag", "Belt", "Pouch"], c.Needs(Assert.Single(c.Versions).Models).Select(f => f.Name).Order()); Assert.Empty(c.Others(c.Needs(c.Versions[0].Models)));
    }

    [Fact]
    public void Eye_colours_swapped_between_rows_are_not_a_part_of_the_belt()
    {
        Download(Thigh); Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", Columns, new Make.R(0xE1, 1, [], (1, Make.Sub, Green), (2, Make.Visual, Belt)), new Make.R(0xE2, 0, [], (1, Make.Sub, Blue))));
        Assert.Empty(Assert.Single(Read().Versions).Notes);
    }

    [Fact]
    public void A_table_that_is_missing_from_the_download_is_said()
    {
        Download(Thigh); File.Delete(_t[@"mod\team\1_-_Hip.BuildTable"]);
        var v = Read().Versions[0]; Assert.Null(v.Holster); Assert.Contains("A part of this belt is missing", Assert.Single(v.Notes, n => !Note.IsQuiet(n)));
    }

    [Fact]
    public void Each_body_can_have_a_holster_of_its_own()
    {
        Download(Thigh); const ulong hers = 0x3000000009; Data(@"res\1_-_Hers", Make.Bones(hers, "Hers", Thigh));
        Table(@"team\1_-_Hip", Make.Table(Hip, "Hip", [(2, Make.Sub), (3, Make.Skeleton)], new Make.R(1, 1, [Make.Male], (2, Make.Sub, Make.MaleBody), (3, Make.Skeleton, OwnHolster)), new Make.R(2, 0, [Make.Female], (2, Make.Sub, Make.FemaleBody), (3, Make.Skeleton, hers))));
        var c = Read(); Assert.Empty(c.Skipped); var t = c.Table(Recipe.Slots[0], c.Versions[0], new HashSet<Part>());
        Assert.Contains($"6:{OwnHolster:X}", Row(t, 0)); Assert.Contains($"6:{hers:X}", Row(t, 1)); Assert.Equal(["Holster", "Hers"], c.Needs(c.Versions[0].Holsters).Select(f => f.Name));
    }

    [Fact]
    public void A_file_that_versions_lack_is_told_once_with_their_number_and_their_rows()
    {
        // five rows with a belt, four of them with the holster too
        const ulong small = 0x3000000077; static (uint, uint, ulong)[] Row_(bool holster, params ulong[] more) => [(2, Make.Visual, Belt), .. holster ? [(3u, Make.Skeleton, OwnHolster)] : Array.Empty<(uint, uint, ulong)>(), .. more.Select((m, i) => ((uint)(6 + i), Make.Visual, m))];
        void Rows(bool all, params ulong[] last) => Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (3, Make.Skeleton), (6, Make.Visual), (7, Make.Visual)],
            new Make.R(0xE1, 1, [], [(1, Make.Sub, Blue), .. Row_(all)]), new Make.R(0xE2, 0, [], [(1, Make.Sub, Green), .. Row_(true)]), new Make.R(0xE3, 0, [], Row_(true)), new Make.R(0xE4, 0, [], Row_(true)), new Make.R(0xE5, 0, [], Row_(true, last))));
        const string part = "need a skeleton part (0x3000000004) that isn't in the folder you gave or in your game: ", where = @"'1_-_Eyes' (team\1_-_Eyes.BuildTable)", end = ". If you didn't give the whole download, start again with its top folder.";
        Download(Thigh); Rows(false); File.Delete(_t[@"mod\res\1_-_Holster.data"]); var c = Read(); string its = where.Replace("1_-_Eyes'", "Eyes'"); Assert.Equal($"4 versions of this belt {part}rows 2 to 5 of {its}{end}", Assert.Single(c.Skipped)); Assert.Single(c.Versions);
        // no version is left, for that one reason
        Rows(true); c = Read(); Assert.Empty(c.Versions); Assert.Equal($"5 versions of this belt {part}rows 1 to 5 of {its}{end}", Assert.Single(c.Skipped)); var ex = App.NoVersion(c); Assert.Equal(("DOWNLOAD", TextTable.StopMissingBeltFile(TextTable.FileDetails), TextTable.ConvertNothing), (ex.Code, ex.Problem, ex.After));
        // two files, one of which only one row lacks: a line each, also where one row lacks both
        Rows(true, small); c = Read(); Assert.Equal([$"5 versions of this belt {part}rows 1 to 5 of {its}{end}", $"1 version of this belt needs a model (0x3000000077) that isn't in the folder you gave or in your game: row 5 of {its}{end}"], c.Skipped); Assert.Equal(TextTable.StopMissingBeltFiles(TextTable.FileDetails), App.NoVersion(c).Problem);
        // another reason beside it: this one alone wouldn't help
        Put(@"res\1_-_bad.data", [1, 2, 3]); c = Read(); Assert.Equal(3, c.Skipped.Count); Assert.Equal(TextTable.StopNoVersion, App.NoVersion(c).Problem); File.Delete(_t[@"mod\res\1_-_bad.data"]);
        // with both files there it is a belt like any other
        Data(@"res\1_-_Holster", Make.Bones(OwnHolster, "Holster", Thigh)); Data(@"res\1_-_Small", Make.Thing(small, Mesh, "Small")); c = Read(); Assert.Empty(c.Skipped); Assert.Equal(2, c.Versions.Count);
    }

    [Fact]
    public void A_file_is_only_missing_once_the_game_and_the_versions_own_folders_were_asked_for_it()
    {
        // the table names a model that is only a record in another one's file, and that file is in the game alone, put there by a mod: in either order, and also when only a file of the download leads there
        const ulong inside = 0x3000000077; void Eyes_(params ulong[] models) => Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (6, Make.Visual), (7, Make.Visual)], new Make.R(0xE1, 1, [], [(1, Make.Sub, Blue), .. models.Select((m, i) => ((uint)(i == 0 ? 2 : 5 + i), Make.Visual, m))]), new Make.R(0xE2, 0, [], (1, Make.Sub, Green))));
        foreach (var named in new[] { false, true })
        {
            Download(Thigh); Data(@"res\1_-_Belt", named ? Make.Thing(Belt, Mesh, "Belt", Pouch) : Make.Thing(Belt, Mesh, "Belt")); Data(@"res\1_-_Pouch", Make.Thing(Pouch, Mesh, "Pouch"), Make.Thing(inside, Mesh, "Inside")); Eyes_(named ? [Belt, inside] : [Belt, Pouch, inside]);
            var whole = Assert.Single(Read().Versions); OnlyInGame("Pouch"); var c = Read(); Assert.Empty(c.Skipped); Assert.Equal(whole.Models.Select(m => m.Id), Assert.Single(c.Versions).Models.Select(m => m.Id));
        }
        // one that is nowhere stands in front of the file that only the game has: what is in that file isn't called missing too. And one number is one file, whatever a body's row calls it
        const ulong nowhere = 0x3000000078; Download(Thigh); Data(@"res\1_-_Belt", Make.Thing(Belt, Mesh, "Belt")); Data(@"res\1_-_Pouch", Make.Thing(Pouch, Mesh, "Pouch"), Make.Thing(inside, Mesh, "Inside")); Eyes_(Belt, nowhere, Pouch, inside); OnlyInGame("Pouch");
        var lacks = Read(); Assert.Equal(1, lacks.OnlyMissing); Assert.Contains("(0x3000000078)", Assert.Single(lacks.Skipped));
        // two that are nowhere, one on each side of that file: both are named at once
        Eyes_(Belt, nowhere, Pouch, nowhere + 1); lacks = Read(); Assert.Equal(2, lacks.OnlyMissing); Assert.Equal(2, lacks.Skipped.Count);
        Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (6, Make.Visual), (7, Make.Skeleton)], new Make.R(1, 1, [Make.Male], (2, Make.Visual, Belt), (6, Make.Visual, nowhere)), new Make.R(2, 0, [Make.Female], (2, Make.Visual, Belt), (7, Make.Skeleton, nowhere)), new Make.R(3, 0, [], (2, Make.Visual, Belt), (7, Make.Skeleton, nowhere)))); lacks = Read(); Assert.Equal(1, lacks.OnlyMissing); Assert.StartsWith("2 versions of this belt need a model (0x3000000078)", Assert.Single(lacks.Skipped));
        // the usual table names a part that is nowhere, and two folders have tables and belts of their own that do without it
        Directory.Delete(_t["mod"], true); const ulong sub = 0x2000000009; DatafileRecord Sub_(params (uint, uint, ulong)[] l) => Make.Table(sub, "Sub", [(2, Make.Visual), (6, Make.Visual)], new Make.R(1, 1, [], l));
        Table("1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (5, Make.Sub)], new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (5, Make.Sub, sub)), new Make.R(0xE2, 0, [], (1, Make.Sub, Green)))); Table("1_-_Sub", Sub_((2, Make.Visual, Belt), (6, Make.Visual, inside)));
        foreach (var d in new[] { "A", "B" }) { Table($@"{d}\1_-_Sub", Sub_((2, Make.Visual, Belt))); Data($@"{d}\1_-_Belt", Make.Thing(Belt, Mesh, "Belt " + d)); }
        var two = Read(); Assert.True(two.Versions.Select(v => v.Folder).Order().SequenceEqual(["A", "B"]), string.Join(" | ", two.Skipped));
    }

    [Fact]
    public void A_table_with_rows_for_each_body_and_others_is_named_without_a_row_number_for_the_first()
    {
        Download(Thigh); Table(@"team\1_-_Eyes", Make.Table(Eyes, "Eyes", [.. Columns, (6, Make.Visual)], new Make.R(1, 1, [Make.Male], (2, Make.Visual, Belt), (6, Make.Visual, 0x3000000077)), new Make.R(2, 0, [Make.Female], (2, Make.Visual, Belt), (6, Make.Visual, 0x3000000077)), new Make.R(3, 0, [], (2, Make.Visual, Belt), (6, Make.Visual, 0x3000000077))));
        string said = Assert.Single(Read().Skipped); Assert.StartsWith("2 versions of this belt need a model (0x3000000077)", said); Assert.DoesNotContain("rows 0", said); Assert.DoesNotContain("row 0", said); Assert.Contains(@"in your game: 'Eyes' (team\1_-_Eyes.BuildTable); row 3 of 'Eyes' (", said.Replace("1_-_Eyes'", "Eyes'"));
    }

    [Fact]
    public void What_is_not_understood_is_refused_or_left_out_and_said()
    {
        Assert.Throws<RefusalException>(() => Read());                                             // no such folder
        Put("x.zip", [1]); Assert.Contains(TextTable.StopNoBeltZip,Assert.Throws<RefusalException>(() => Read()).Message);
        Download(Thigh); File.Delete(_t[@"mod\res\1_-_Pouch.data"]);
        var c = Read(); Assert.Single(c.Versions); Assert.Contains("start again with its top folder", Assert.Single(c.Skipped));   // only the version with the pouch is left out
        Data(@"res\1_-_Pouch", Make.Thing(Pouch, Mesh, "Pouch")); Data(@"other\1_-_Pouch", Make.Thing(Pouch, Mesh, "Another"));
        // the belt is only in one of the two folders with a pouch: that one's counts, and the player hears of the other
        c = Read(); Assert.Empty(c.Skipped); Assert.Equal(2, c.Versions.Count); var with = c.Versions.Single(v => v.Folder == "res"); Assert.Contains(with.Models, p => p.Id == Pouch); c.Use(with); var f = c.Needs(with.Models);
        Assert.All(f, x => Assert.Contains(@"\res\", x.Path)); Assert.EndsWith(TextTable.NoteTwoFilesReplace, Assert.Single(c.Others(f), n => !Note.IsQuiet(n)));
        Put(@"team\1_-_bad.BuildTable", [0, 1]); Put(@"res\1_-_bad.data", [1, 2, 3]); Assert.Equal(2, Read().Skipped.Count);
    }

    [Fact]
    public void Alternatives_in_folders_of_their_own_each_use_their_own_files()
    {
        foreach (var (dir, bone) in new[] { ("with", Belt), ("without", Pouch) })
        {
            Table($@"{dir}\Eyes", Make.Table(Eyes, "Eyes", Columns, new Make.R(0xE1, 1, [], (1, Make.Sub, Blue), (2, Make.Visual, Belt)), new Make.R(0xE2, 0, [], (1, Make.Sub, Green), (4, Make.Skeleton, bone))));
            Data($@"{dir}\Belt", Make.Thing(Belt, Mesh, "Belt " + dir)); Data($@"{dir}\Bones", Make.Bones(Pouch, "p", 5));
        }
        var c = Read(); Assert.Equal([_t[@"mod\with\Belt.data"], _t[@"mod\without\Belt.data"]], c.Versions.Select(v => v.Models[0].File!.Path).Order(StringComparer.Ordinal));
        Assert.All(c.Versions, v => Assert.Contains(Path.GetFileName(Path.GetDirectoryName(v.Models[0].File!.Path)!) + @"\Eyes", v.From));
    }
}

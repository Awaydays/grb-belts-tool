using System.Text;
using GrbBelts.Formats;
using Xunit;

namespace GrbBelts.Tests;

/// <summary>The look keys' list as a mod brings it that adds keys of its own: the game's list, with objects whose numbers go on behind the game's last one. The lists here are made up.</summary>
public sealed class LookKeysTests : IDisposable
{
    readonly Temp _t = new();
    public void Dispose() => _t.Dispose();

    const uint Object = 0xA31AA51D, Parents = 0x569068DB, Type = 0xFFC5A970;
    readonly record struct M(uint Key, uint Parent = 0, bool Mods = false, byte X = 1);
    /// <summary>The game's roots with a group of their children, and one with another; the mod's keys are the last of their groups.</summary>
    static (ulong Id, M[] Members)[] Groups(bool mod, params uint[] more) => [(1, [new(100, X: 0), new(110, X: 0), .. mod ? [new M(900, Mods: true), new M(1900, Mods: true)] : Array.Empty<M>()]), (5, [new(200, 100), new(201, 100)]), (9, [new(210, 110), .. mod ? [new M(2900, Mods: true)] : Array.Empty<M>(), .. more.Select(k => new M(k, Mods: true))])];

    /// <summary>Written here by hand: the objects have the numbers 0, 1, 2... in the order they stand in, but those of the mod's come behind the last one of all others.</summary>
    static byte[] List(string name, (ulong Id, M[] Members)[] groups, Func<int, uint>? odd = null)
    {
        var o = new MemoryStream(); var w = new BinaryWriter(o); uint n = 0; var late = new List<(long At, int Of)>(); int mods = 0;
        void Obj(uint c, bool mod) { if (mod) late.Add((o.Position, mods++)); w.Write(0xF8000000u | (mod ? 0 : n++)); w.Write(0u); w.Write(c); }
        w.Write(Type); w.Write(0u); w.Write(name.Length); w.Write(Encoding.ASCII.GetBytes(name)); w.Write((byte)0); w.Write(LookRegistry.RecordId); w.Write(Type); w.Write((byte)1); w.Write(groups.Length);
        foreach (var g in groups) { w.Write((byte)0); w.Write(g.Id); w.Write(0x0196529Fu); w.Write((byte)1); w.Write(g.Members.Length); foreach (var m in g.Members) { Obj(Object, m.Mods); w.Write(m.Key); w.Write(m.Parent); w.Write(m.X); } }
        var lists = groups.SelectMany(g => g.Members).Where(m => m.Parent != 0).GroupBy(m => m.Parent).ToList(); w.Write(lists.Count);
        foreach (var l in lists) { Obj(Parents, false); w.Write(l.Key); w.Write((byte)1); Obj(TemplateRecord.KeyListClass, false); w.Write(l.Count()); foreach (var m in l) { Obj(TemplateRecord.KeyMarker, false); w.Write(m.Key); } }
        foreach (var (at, i) in late) { o.Position = at; w.Write(0xF8000000u | (odd?.Invoke(i) ?? n + (uint)i)); }
        return TemplateRecord.SetLen(o.ToArray());
    }
    static IEnumerable<uint> Keys(byte[] x) => LookRegistry.Parse(x).Groups.SelectMany(g => g.Members).Select(m => m.Key);
    /// <summary>Every object's number, found by the classes alone.</summary>
    static List<uint> Numbers(byte[] x) => [.. Enumerable.Range(0, x.Length - 12).Where(i => BitConverter.ToUInt32(x, i + 8) is Object or Parents or TemplateRecord.KeyListClass or TemplateRecord.KeyMarker && BitConverter.ToUInt32(x, i + 4) == 0 && x[i + 3] == 0xF8).Select(i => BitConverter.ToUInt32(x, i))];

    [Theory, InlineData(""), InlineData("Mods")]
    public void A_mods_list_with_numbers_behind_the_games_last_one_is_read_and_given_back(string name)
    {
        var x = List(name, Groups(true)); var r = LookRegistry.Parse(x); Assert.Equal([100u, 110, 900, 1900, 200, 201, 210, 2900], r.Groups.SelectMany(g => g.Members).Select(m => m.Key)); Assert.Equal(x, r.Serialize());
        var numbers = Numbers(x); Assert.Equal(numbers.Count, numbers.Distinct().Count()); Assert.NotEqual(numbers.Order(), numbers);
        // the belts' keys go in; every object of the mod's and the game's keeps its number, and the new ones have the next free numbers
        r.InsertRoot(300, 100); r.AddGroup(7, 1, [new(400, 300, 1)]); r.Groups[^1].Members.Add(new(500, 110, 0)); var y = r.Serialize(); var made = Numbers(y); Assert.Equal(made.Count, made.Distinct().Count());
        Assert.Equal([100u, 300, 110, 900, 1900, 200, 201, 400, 210, 2900, 500], Keys(y)); Assert.Equal(numbers.Order(), made.Order().Take(numbers.Count)); Assert.Equal(Enumerable.Range(1, made.Count - numbers.Count).Select(i => numbers.Max() + (uint)i), made.Order().Skip(numbers.Count));
        // written again it is the same, and without them it is the mod's list, byte for byte
        var q = LookRegistry.Parse(y); Assert.Equal(y, q.Serialize()); q.Remove(new HashSet<uint> { 300, 400, 500 }, new HashSet<ulong> { 7 }); Assert.Equal(x, q.Serialize());
        // the game's own form stays in it: the numbers run
        var own = LookRegistry.Parse(List(name, Groups(false))); own.InsertRoot(300, 100); own.AddGroup(7, 1, [new(400, 300, 1)]); var run = Numbers(own.Serialize()); Assert.Equal(Enumerable.Range(0, run.Count).Select(i => 0xF8000000u | (uint)i), run);
        // the same list of the mod's with its numbers put in order, as another tool may write it: read, the belts' keys put in, and out again to the byte. Numbers in any other order do too
        var ordered = List(name, [.. Groups(true).Select(g => (g.Id, g.Members.Select(m => m with { Mods = false }).ToArray()))]); Assert.Equal(Keys(x), Keys(ordered)); Assert.NotEqual(x, ordered); int all = Numbers(ordered).Count; Assert.Equal(Enumerable.Range(0, all).Select(i => 0xF8000000u | (uint)i), Numbers(ordered));
        foreach (var form in new[] { ordered, List(name, Groups(true), i => 500u - (uint)i) })
        {
            var f = LookRegistry.Parse(form); Assert.Equal(form, f.Serialize()); f.InsertRoot(300, 100); f.AddGroup(7, 1, [new(400, 300, 1)]); var z = f.Serialize(); Assert.Equal([100u, 300, 110, 900, 1900, 200, 201, 400, 210, 2900], Keys(z)); Assert.Equal(Numbers(z).Count, Numbers(z).Distinct().Count());
            var back = LookRegistry.Parse(z); back.Remove(new HashSet<uint> { 300, 400 }, new HashSet<ulong> { 7 }); Assert.Equal(form, back.Serialize());
        }
        // a newer one of the mod's, with one key more
        Assert.Contains(3900u, Keys(List(name, Groups(true, 3900))));
    }

    [Fact]
    public void Only_a_list_whose_numbers_are_each_there_once_is_taken()
    {
        string Refused(byte[] b) => Assert.Throws<InvalidDataException>(() => LookRegistry.Parse(b)).Message; var x = List("", Groups(true));
        Assert.Contains("number", Refused(List("", Groups(true), i => i == 1 ? 3u : 50u + (uint)i))); Assert.Contains("number", Refused(List("", Groups(true), i => 60)));
        // a child that its parent's list lacks, one too many, another parent; and bytes behind the end
        int kid = x.AsSpan().LastIndexOf(BitConverter.GetBytes(201u)); var other = (byte[])x.Clone(); other[kid] = 77; Assert.Contains("not of the known form", Refused(other)); Refused([.. x, 0]); Refused(x[..^1]);
        int at = x.AsSpan().IndexOf(BitConverter.GetBytes(2900u)); var parent = (byte[])x.Clone(); parent[at + 4] = 110; Assert.Contains("not of the known form", Refused(parent));
    }

    [Fact]
    public void The_belts_entries_go_from_one_list_into_another_and_out_of_it_again()
    {
        var keys = new HashSet<uint> { 300, 301, 400, 401, 500 }; var groups = new HashSet<ulong> { 7, 8 };
        byte[] With(byte[] x) { var r = LookRegistry.Parse(x); r.InsertRoot(300, 100); r.InsertRoot(301, 300); r.AddGroup(7, 1, [new(400, 300, 1)]); r.AddGroup(8, 1, [new(401, 301, 1)]); r.Groups.Single(g => g.EditorId == 9).Members.Add(new(500, 110, 0)); return r.Serialize(); }
        byte[] game = List("", Groups(false)), mods = List("Mods", Groups(true));
        // into the game's own list what the mod's has, as if it had been put in there itself; also the other way round, and over what is there from before
        byte[] Same(byte[] into, byte[] from) => LookRegistry.Carried(into, from, keys, groups); Assert.Equal(With(game), Same(game, With(mods))); Assert.Equal(Keys(With(mods)).Order(), Keys(Same(mods, With(game))).Order()); Assert.Equal(With(game), Same(With(game), With(mods)));
        // and out
        Assert.Equal(game, Same(With(game), mods)); Assert.Equal(mods, Same(With(mods), game)); Assert.Equal(game, Same(game, mods));
        // done again there is nothing to change, also in a list whose numbers don't run: else the folder would never be ready
        foreach (var from in new[] { With(game), With(mods) }) { var once = Same(mods, from); Assert.Equal(once, Same(once, from)); Assert.Equal(once, Same(With(mods), from)); }
        // a group that isn't this program's and that the other list lacks isn't made there: taken out it would stay behind, empty
        var few = List("", Groups(false)[..2]); Assert.Equal([1ul, 5, 7, 8], LookRegistry.Parse(Same(few, With(game))).Groups.Select(g => g.EditorId)); Assert.Equal(few, Same(Same(few, With(game)), game));
    }

    [Fact]
    public void Belts_whose_entries_are_all_gone_from_the_list_arent_an_older_versions()
    {
        Parts With(byte[] list) => new() { Dbc = new() { Id = 1 }, English = new() { Id = 3 }, P01 = new(), R01 = new(), Boot = new() { Id = Recipe.Boot, Name = "Settings", Recs = [new() { Id = LookRegistry.RecordId, Type = Type, Bytes = list }] } };
        var mods = List("", Groups(true)); Assert.True(With(mods).NoLookKeys); var r = LookRegistry.Parse(mods); r.InsertRoot(Recipe.Slots[0].Root, 100); Assert.False(With(r.Serialize()).NoLookKeys);
    }

    [Fact]
    public void In_the_unpacked_folder_the_file_that_counts_and_the_ones_it_beats_all_get_the_belts_entries_and_lose_them()
    {
        const string P = Patcher.P01; string dir = $@"in\{P}\Extracted\0_-_Settings.data\"; const ulong boot = Recipe.Boot; DatafileRecord R(byte[] b, string name = "") => new() { Id = LookRegistry.RecordId, Type = Type, Name = name, Bytes = b };
        void Put(string rel, byte[] b) { Directory.CreateDirectory(Path.GetDirectoryName(_t[rel])!); File.WriteAllBytes(_t[rel], b); } var root = Make.Thing(boot, 0x1234, "Settings");
        byte[] With(byte[] x) { var r = LookRegistry.Parse(x); var b = Recipe.Slots[0]; r.InsertRoot(b.Root, 100); r.AddGroup(b.Editor, 1, [new(b.LookKey, b.Root, 1)]); return r.Serialize(); }
        byte[] game = List("", Groups(false)), mods = List("Mods", Groups(true)); const string games = "5_-_0000000000000BD6.List", theirs = "1_-_Mods.List", broken = "7_-_Broken.List";
        Put($@"in\{P}\0_-_Settings.data", DatafileCodec.Build([root, R(game)])); Put(dir + "0_-_Settings.Thing", Unpacked.ToFile(root)); Put(dir + games, Unpacked.ToFile(R(game))); Put(dir + theirs, Unpacked.ToFile(R(mods))); Put(dir + broken, Unpacked.ToFile(R(mods))[..^3]);
        Export Made(string to, bool into)
        {
            using var p = Unpacked.Forge(_t["in"], P, null!, [])!; using var none = ForgeFile.OfFolder(_t["none"], [], []); var f = Unpacked.Further.All(p.Find(boot)!.File!, new Datafile { Id = boot, Name = "Settings", Recs = [root, R(game)] }, []).Single(); Assert.Equal("Mods", f.Data.Find(LookRegistry.RecordId)!.Name);
            var then = f.Data.Clone(); var was = then.Find(LookRegistry.RecordId)!; var bare = LookRegistry.Carried(was.Bytes, mods, Recipe.AllKeys, Recipe.LookGroups); then.Set(was, into ? With(bare) : bare);
            var g = new Parts { Dbc = new() { Id = 1 }, Boot = new() { Id = boot }, English = new() { Id = 3 }, P01 = new(), R01 = new() }; return Unpacked.Write(_t[to], p, none, g, g, [(f, then)], []);
        }
        // details.txt has each fact once. The look after copying finds as many files as the one before, and still has to name the folder
        using (var p = Unpacked.Forge(_t["in"], P, null!, [])!)
        {
            var more = Unpacked.Further.All(p.Find(boot)!.File!, new Datafile { Id = boot, Name = "Settings", Recs = [root, R(game)] }, []); string[] looks = [.. new[] { "before", "after", "after" }.Select(s => Patcher.Told(_t["in"], p, ForgeFile.OfFolder(_t["none"], [], []), more, s)).Distinct()];
            Assert.Equal(2, looks.Length); Assert.All(looks, l => Assert.Contains($"\r\n{TextTable.DetailsFurther($@"{P}\Extracted\0_-_Settings.data", 2, true)}\r\n", l)); Assert.EndsWith("\r\nafter", looks[1]); Assert.Contains(TextTable.DetailsNotUnpacked(Patcher.R01), looks[0]);
        }
        string rel = $@"{P}\Extracted\0_-_Settings.data\"; void Copy(string from) { foreach (var f in Directory.GetFiles(_t[from], "*", SearchOption.AllDirectories)) File.Copy(f, Path.Combine(_t["in"], Path.GetRelativePath(_t[from], f)), true); } byte[] Now(string name) => Unpacked.Record(File.ReadAllBytes(_t[dir + name]), name == games ? "" : "Mods").Bytes;
        // the mod's file has the lower number and wins: it gets the entries, and so does the game's, which counts once the mod is taken out. One that can't be read is left alone
        Assert.Equal([rel + theirs, rel + games], Made("one", true).Files); Copy("one"); Assert.Equal(With(mods), Now(theirs)); Assert.Equal(With(game), Now(games)); Assert.Empty(Made("two", true).Files.Where(f => !f.EndsWith(theirs)));
        // a newer one of the mod's put over it: only that one lacks them
        Put(dir + theirs, Unpacked.ToFile(R(List("Mods", Groups(true, 3900))))); Assert.Equal([rel + theirs], Made("three", true).Files); Copy("three"); Assert.Contains(3900u, Keys(Now(theirs)));
        // out: both are as they were, so that nothing comes back with the game's when the mod is taken out later
        Put(dir + theirs, Unpacked.ToFile(R(With(mods)))); Assert.Equal([rel + theirs, rel + games], Made("four", false).Files); Copy("four"); Assert.Equal(mods, Now(theirs)); Assert.Equal(game, Now(games));
    }

    [Fact]
    public void A_list_that_cant_be_read_has_a_text_of_its_own()
    {
        var ex = Assert.Throws<RefusalException>(() => Belts.Reading<int>(() => throw new InvalidDataException("look registry: it is not of the known form"))); Assert.Equal(("FORM", TextTable.StopLookKeys), (ex.Code, ex.Problem));
        Assert.Equal(TextTable.StopUnreadPart, Assert.Throws<RefusalException>(() => Belts.Reading<int>(() => throw new InvalidDataException("something else"))).Problem);
        Assert.Equal(TextTable.StopLookKeys, Assert.Throws<RefusalException>(() => Belts.Reading<int>(() => throw new InvalidDataException("the look keys' list has no one group and parent of 'x'"))).Problem);
        // in the window: one step a line, the warning in front of the step that deletes, and the datafile repacked before the forge
        string Shown(Action<App> what) { var o = new StringWriter { NewLine = "\n" }; what(new App(new StringReader(""), o, () => [], () => [])); return o.ToString().Trim('\n'); }
        const string Help = "ask for help where you downloaded GRB Belts.", With = $"with {TextTable.Tool} 1.3.7 or newer.";
        string steps = "\n\nDo these steps to take that mod out:\n\n  1. Open your unpacked folder. In it, open this folder:\n     DataPC_patch_01.forge\\Extracted\\0_-_Game Bootstrap Settings.data\n     (Extracted is there twice: your unpacked folder usually has this name too.)\n"
            + $"  2. Is this folder not there? Then stop and {Help}\n     Is it there? Then look in it for files that end in .TagDictionnaries (the game spells it like that).\n"
            + $"  3. You should see two files that end in .TagDictionnaries:\n       - The game's file has 0000000000000BD6 in its name.\n       - The mod's file has the mod's name.\n     Do you only see the game's file? Then go on with step 5.\n     If you see anything else, stop and {Help}\n     Don't delete anything then.\n"
            + $"  4. Keep the game's file. Delete the mod's file.\n  5. Repack Game Bootstrap Settings.data {With}\n";
        Assert.Equal($"STOPPED: {TextTable.StopLookKeys} {TextTable.StopNothing}{steps}  6. Repack DataPC_patch_01.forge {With}\n  7. Start this program again.\n\nDo you see this message again after these steps? Then {Help}\n\n(code FORM)", Shown(a => a.Stopped(ex)));
        // in the part on the unpacked folder the forge isn't to be repacked yet: the belts' files aren't in the folder, so the game would lose them. The folder's path stands above the steps, because the first one is to
        // open it; below any other problem it stands behind the code. And the message can only come again after choice 4, so that line is the last
        string folder = TextTable.StopFolder(TextTable.StopLookKeys), again = $"\n\nDo you see this message again after that? Then {Help}"; Assert.Equal("There's a problem in your unpacked folder. " + TextTable.StopLookKeys, folder);
        var at = new RefusalException("UNPACKED", folder); Assert.Equal($"That didn't work: {folder}\n\nYour unpacked folder is D\\x.{steps}  6. Don't repack DataPC_patch_01.forge yet.\n\n(code UNPACKED)\n\n{TextTable.FolderFailedIn}{again}", Shown(a => a.FolderFailed(at, "D\\x", false)));
        Assert.EndsWith(TextTable.FolderFailedOut + again, Shown(a => a.FolderFailed(at, "D\\x", true))); Assert.Equal($"That didn't work: x\n(code UNPACKED)\n\nYour unpacked folder is D\\x.\n\n{TextTable.FolderFailedIn}", Shown(a => a.FolderFailed(new RefusalException("UNPACKED", "x"), "D\\x", false)));
        // in a narrow window, a line below a step's first stays below it, and so does the end of a line with a - in front
        var narrow = new StringWriter { NewLine = "\n" }; new App(new Window(new StringReader(""), narrow) { Width = () => 50 }, () => [], () => []).Stopped(ex);
        Assert.Contains("\n     Is it there? Then look in it for files that\n     end in .TagDictionnaries (the game spells it\n     like that).\n", narrow.ToString()); Assert.Contains("\n       - The game's file has 0000000000000BD6 in\n         its name.\n", narrow.ToString()); Assert.Contains("\n     DataPC_patch_01.forge\\Extracted\\0_-_Game Bootstrap Settings.data\n", narrow.ToString());
        // whoever has unpacked again with the mod in the game has only the mod's file left: deleted, the game has no such list. The readme says it too, in front of the deleting
        string readme = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(Temp.Readme()), @"\s+", " "); int warned = readme.IndexOf("If you see anything else, stop and ask for help. Don't delete anything then.", StringComparison.Ordinal); Assert.InRange(warned, 1, readme.IndexOf("Keep the game's file. Delete ", StringComparison.Ordinal));
        // choice 4 is only in the menu when the slots are whole, and a stop has no menu at all
        foreach (var way in new[] { "only partly there, or from an older version? Then choose 1", "Is there a 4 in the menu? Then choose 4.", "Does this program stop at the start? Then close it and go on with step 2." }) Assert.Contains(way, readme);
        // any other problem has no steps
        Assert.DoesNotContain("1. ", Shown(a => a.Stopped(new RefusalException("FORM", TextTable.StopUnreadPart))));
        // a look table with a key the list doesn't have is the table's fault, and the list may be the game's own
        // (100 is there, but without a parent)
        foreach (uint lone in new uint[] { 77, 100 }) Assert.Equal(TextTable.StopUnreadPart, Assert.Throws<RefusalException>(() => Belts.Reading(() => Belts.LoneGroup(LookRegistry.Parse(List("", Groups(false))), lone, "x"))).Problem);
        Assert.Equal(5ul, Belts.LoneGroup(LookRegistry.Parse(List("", Groups(false))), 200, "x").EditorId);
        // an old folder's list: details.txt has the reason, and not the steps, which are for the folder that counts
        Assert.DoesNotContain(Unpacked.Further.Useless(@"x\7_-_Settings.data", @"x\0_-_Settings.data", ex), n => n.Contains(TextTable.StopLookKeys)); Assert.Contains(Unpacked.Further.Useless(@"x\7_-_Settings.data", @"x\0_-_Settings.data", ex), n => n.Contains("not of the known form"));
    }
}

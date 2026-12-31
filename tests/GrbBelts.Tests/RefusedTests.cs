using GrbBelts.Formats;
using Xunit;

namespace GrbBelts.Tests;

/// <summary>What the window and details.txt say of a forge or a part of one that is refused; and files of texts with several packages in them, which of those are taken.</summary>
public sealed class RefusedTests : IDisposable
{
    readonly Temp _t = new();
    public void Dispose() => _t.Dispose();

    const int Head = 0x41A, First = Head + Append.Pointer;
    static ForgeEntry E(ulong id, int n, int seed = 1) => ForgeEntry.New(id, 7, $"e{id:X}", 5, [.. Enumerable.Range(0, n).Select(i => (byte)(i * seed + seed))]);
    /// <summary>As that tool writes it: five files in 5,000 rows, and a header that says three more, in both of its counts.</summary>
    static byte[] Counted(int slots = 5000, uint said = 8)
    {
        var b = ForgeTests.Tool(slots, E(Recipe.Boot, 90_000), E(3, 700, 3), E(4, 20_000, 5), E(0x91, 9), E(0x10, 8)); Bin.W32(b, Head, said); Bin.W32(b, Head + 0x1C, said); return b;
    }

    [Fact]
    public void A_count_that_isnt_right_is_refused_with_all_that_the_list_says_and_the_player_is_told_what_to_do_about_one_that_is_too_high()
    {
        string Why(byte[] b, bool high, string name = Patcher.P01)
        {
            File.WriteAllBytes(_t[name], b); var ex = Assert.Throws<RefusalException>(() => ForgeFile.Open(_t[name], FileShare.Read)); Assert.Equal("FORGE", ex.Code); Assert.Equal(high ? TextTable.StopCounted(name) : TextTable.StopOddForge(name), ex.Problem); Assert.Equal(TextTable.StopNothing, ex.After);
            File.Delete(_t[name]); return ex.Why!;
        }
        byte[] Changed(Action<byte[]> how) { var b = Counted(); how(b); return b; }
        // the right number is read
        File.WriteAllBytes(_t[Patcher.P01], Counted(said: 5)); using (var f = ForgeFile.Open(_t[Patcher.P01], FileShare.Read)) Assert.Equal([Recipe.Boot, 3, 4, 0x91, 0x10], f.Entries.Select(e => e.Id));
        // too high, in both places, as that tool leaves it
        Assert.StartsWith($"{Patcher.P01}: its header says 8 entries, its directories hold 5 (", Why(Counted(), true)); Assert.StartsWith(Patcher.R01, Why(Counted(said: 6), true, Patcher.R01));
        // too low; only one of the two
        Assert.Contains("its header says 4 entries, its directories hold 5", Why(Counted(said: 4), false)); Assert.Contains("its header says 6 and 5 entries", Why(Changed(b => { Bin.W32(b, Head, 6); Bin.W32(b, Head + 0x1C, 5); }), false));
        // a second directory behind it, empty as the game's own is
        var two = Counted(); long at = two.Length; Bin.W64(two, First + 0x10, (ulong)at); two = [.. two, .. new byte[0x30 + 388 * 2 + 1]]; Bin.W64(two, (int)at + 0x10, ulong.MaxValue); Bin.W32(two, (int)at + 0x18, 5000); Bin.W32(two, (int)at + 0x1C, 5001); Bin.W64(two, (int)at + 8, (ulong)at + 0x30); Bin.W64(two, (int)at + 0x20, (ulong)at + 0x30); Bin.W64(two, (int)at + 0x28, (ulong)at + 0x30);
        string both = Why(two, true); Assert.Contains("its header says 8 entries, its directories hold 5", both);
        // the file, its size, the directories: the count of each and where it is
        Assert.StartsWith(Patcher.P01 + ": ", both); Assert.Contains($"{two.Length} bytes", both); Assert.Contains("1 directories", both); Assert.Contains("directory 1 at 0x446: 5 entries in 5000 rows (0 to 4999)", both); Assert.Contains($"directory 2 at 0x{at:X}: 0 entries in 2 rows (5000 to 5001)", both);
    }

    [Fact]
    public void Any_other_fault_of_a_forge_says_the_same_as_far_as_it_was_read()
    {
        string Why(byte[] b) { File.WriteAllBytes(_t[Patcher.P01], b); return Assert.Throws<RefusalException>(() => ForgeFile.Open(_t[Patcher.P01], FileShare.Read)).Why!; }
        Assert.Equal($"{Patcher.P01}: it isn't a forge (300 bytes)", Why(new byte[300]));
        var twice = Counted(said: 5); Bin.W64(twice, 0x476 + 20 + 8, 4); string why = Why(twice); Assert.StartsWith($"{Patcher.P01}: two entries have the ID 0x4 ({twice.Length} bytes; its header says 5 and 5 entries", why); Assert.Contains("directory 1 at 0x446: 5 entries", why);
        var beyond = Counted(said: 5); Bin.W64(beyond, First + 0x10, 0x7000_0000); why = Why(beyond); Assert.Contains("48 bytes at 0x70000000 lie outside the file", why); Assert.Contains("directory 1 at 0x446", why); Assert.DoesNotContain("directory 2", why);
        Assert.All(new[] { why }, w => Assert.DoesNotContain(_t.Dir, w));
    }

    // ================= a part of a forge =================

    static byte[] Be16(params int[] v) => [.. v.SelectMany(x => new[] { (byte)(x >> 8), (byte)x })];
    static byte[] Be32(uint v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v];
    /// <summary>A text package as a mod tool writes it: 'a' and 'b' for a dictionary, then a block for each of these texts. An empty last one lacks its four zero bytes.</summary>
    static byte[] Package(params byte[][] texts) => Package("ab", 100, texts);
    static byte[] Package(string letters, uint first, params byte[][] texts)
    {
        int rows = 2 + 2 + 4 + 4 * letters.Length + 2, q = rows + 12 * texts.Length; var o = new List<byte>([.. Be16(255, letters.Length + 1), .. Be32(0), .. letters.SelectMany(c => Be16(c, 0)), .. Be16(texts.Length)]);
        for (int i = 0; i < texts.Length; i++) { o.AddRange([.. Be32(first + 5u * (uint)i), .. Be32((uint)q + 8), .. Be32((uint)q)]); q += 8 + texts[i].Length; }
        for (int i = 0; i < texts.Length; i++) o.AddRange([.. Be16(0, texts[i].Length), .. i == texts.Length - 1 && texts[i].Length == 0 ? [] : Be32(0), .. texts[i]]);
        var head = new byte[13 + 1 + 41]; Bin.W32(head, 0, LocalizationPackage.RecordType); head[8] = 1; head[12] = (byte)'P'; Bin.W32(head, 4, (uint)(head.Length + o.Count - 14)); Bin.W32(head, head.Length - 4, (uint)o.Count);
        return [.. head, .. o];
    }

    static string Refusal(byte[] package) => Assert.Throws<InvalidDataException>(() => LocalizationPackage.Parse(package)).Message;

    [Fact]
    public void A_text_package_that_is_refused_says_where_the_reading_stopped_and_at_what()
    {
        LocalizationPackage.Parse(Package([0, 1], [], [1]));
        var x = Package([0, 1], [1], []); string why = Refusal(x);
        Assert.StartsWith("text package: it ends inside its structure", why); Assert.Contains($"at byte {x.Length + 4} of {x.Length}, at the 0 bytes of block 3 of 3 (ID 0x6E)", why);
        Assert.Contains("a mod tool's form", why); Assert.Contains("3 blocks stated, room for 3", why);
        // no block at all; and the game's own empty packages, a head with nothing behind it
        Assert.Contains("0 blocks stated", Refusal(Package())); Assert.Contains("at byte 55 of 55, at its dictionary", Refusal(Package()[..55]));
        // cut short, and one that isn't written back the same
        var cut = Package([0, 1], [1, 1, 1]); Assert.Contains($"of {cut.Length - 2}", Refusal(cut[..^2]));
        var other = Package([0, 1], [1]); other[^4] = 9; Assert.Contains($"it is not of the known form: written again it has {other.Length} bytes, and the first other byte is {other.Length - 4}", Refusal(other));
    }

    [Fact]
    public void A_refused_part_is_told_with_its_file_its_name_its_ID_and_its_sizes_and_no_text_of_it()
    {
        var x = Package([0, 1], [1], []); static Datafile D(ulong id, string name, params DatafileRecord[] r) => new() { Id = id, Name = name, Where = Patcher.P01, Stored = 1234, Recs = [.. r] };
        var g = new Parts { Dbc = D(Recipe.Dbc, "Container"), Boot = D(Recipe.Boot, "Boot"), English = D(Recipe.English, "Package_English", new DatafileRecord { Id = 77, Type = LocalizationPackage.RecordType, Name = "P", Bytes = x }), P01 = new(), R01 = new() };
        var ex = Assert.Throws<RefusalException>(() => Belts.Subtract(g, null!)); Assert.Equal("FORM", ex.Code); Assert.Equal(TextTable.StopUnreadPart, ex.Problem);
        Assert.StartsWith("text package: it ends inside its structure", ex.Why); Assert.EndsWith($". In: 'P' (0x4D, {x.Length} bytes) in 'Package_English' (0x{Recipe.English:X}, 1234 bytes), {Patcher.P01}", ex.Why);
        // a file that isn't one record names itself
        g.English.Recs.Clear(); Assert.Equal($"the text package 'Package_English' (0x{Recipe.English:X}, 1234 bytes) is not one record: it has 0 of them, and 0 records in all. Looked up last, not always the part at fault: 'Package_English' (0x{Recipe.English:X}, 1234 bytes), {Patcher.P01}",Assert.Throws<RefusalException>(() => Belts.Subtract(g, null!)).Why);
    }

    /// <summary>A record as a package needs it: its ID stands behind the name too.</summary>
    static DatafileRecord Pack(ulong id, byte[] package) { Bin.W64(package, 14, id); return new() { Id = id, Type = LocalizationPackage.RecordType, Name = "P", Bytes = package }; }
    static Datafile Texts(ulong id, params DatafileRecord[] r) => new() { Id = id, Name = "Package_Some", Where = Patcher.P01, Stored = 1234, Recs = [.. r] };

    [Fact]
    public void A_text_file_with_the_games_smaller_packages_behind_its_own_gets_the_names_in_its_own_and_is_given_back()
    {
        // one of those behind it has the very ID that would be a name's: the game looks through all packages, so the name gets another
        const uint next = Recipe.LastGameText + 1; var own = Pack(Recipe.English, Package("Belts", 100, [0], [1, 2])); var a = Pack(88, Package("Belts", next, [4])); var b = Pack(99, Package("Belts", 300, [3], [2]));
        var d = Texts(Recipe.English, own, a, b); d.Trailer = [1, 2, 3]; var was = d.Payload(); Assert.Same(own, Belts.TextRecord(d));
        var g = new Parts { English = d }; uint name = Belts.Names(g, [Recipe.Category], null, [])[Recipe.Category]; Assert.Equal(next + 1, name);
        // read back from the file as it would stand in the forge: the name is in its own package, and the others are as they were, in their places
        var y = Datafile.Read(Recipe.English, "Package_Some", Patcher.P01, d.Payload(), null); Assert.Equal([Recipe.English, 88, 99], y.Recs.Select(r => r.Id)); Assert.Equal(a.Bytes, y.Recs[1].Bytes); Assert.Equal(b.Bytes, y.Recs[2].Bytes); Assert.Equal([1, 2, 3], y.Trailer);
        Assert.Equal(["B", "el", "Belts"], new uint[] { 100, 105, name }.Select(i => GameTexts.Of(y.Recs[0].Bytes, i)));
        var p = LocalizationPackage.Parse(y.Recs[0].Bytes); p.Remove(name); y.Set(y.Recs[0], p.Encode()); Assert.Equal(was, y.Payload());
        // an ID that a name had before isn't taken again when one of the others has it now
        Assert.Equal(next + 1, Belts.Names(new Parts { English = Datafile.Read(Recipe.English, "", "", was, null) }, [Recipe.Category], new Dictionary<ulong, uint> { [Recipe.Category] = next }, [])[Recipe.Category]);
    }

    [Fact]
    public void Several_records_in_a_text_file_are_refused_unless_the_first_is_its_own_and_the_others_are_smaller_packages()
    {
        DatafileRecord P(ulong id) => Pack(id, Package([0])); var other = new DatafileRecord { Id = 5, Type = 7, Name = "x", Bytes = new byte[40] };
        void Refused(params DatafileRecord[] r) => Assert.Contains("is not one record", Assert.Throws<InvalidDataException>(() => Belts.TextRecord(Texts(Recipe.English, r))).Message);
        Refused(P(88), P(Recipe.English)); Refused(P(88), P(99)); Refused(P(Recipe.English), P(88), P(88)); Refused(P(Recipe.English), P(Recipe.English)); Refused(P(Recipe.English), P(88), other);
        // another language's own package: that one has a file, and nobody can tell which of the two the game takes
        Refused(P(Recipe.English), P(Recipe.Languages[0])); Assert.Throws<InvalidDataException>(() => Belts.TextRecord(Texts(Recipe.Languages[0], P(Recipe.Languages[0]), P(Recipe.English))));
        // one record is taken as ever
        Assert.NotNull(Belts.TextRecord(Texts(Recipe.English, P(Recipe.English)))); Assert.NotNull(Belts.TextRecord(Texts(Recipe.English, P(Recipe.English), other)));
        // one behind it that can't be read could hold the ID of a name: it is refused at the start, before anything is written, and named
        var g = new Parts { Dbc = new() { Id = Recipe.Dbc, Recs = [new DatafileRecord { Id = Recipe.Category, Name = "Category", Bytes = Category }] }, Boot = new() { Id = Recipe.Boot }, English = Texts(Recipe.English, P(Recipe.English), Pack(88, Package([0, 1], [1], []))), P01 = new(), R01 = new() };
        var ex = Assert.Throws<RefusalException>(() => Belts.Subtract(g, null!)); Assert.Equal("FORM", ex.Code); Assert.StartsWith("text package: it ends inside its structure", ex.Why); Assert.Contains("In: 'P' (0x58, ", ex.Why);
    }

    [Fact]
    public void Another_language_with_packages_behind_its_own_gets_the_names_too_or_is_left_alone_with_a_note()
    {
        // an ID that is taken there isn't given in any language
        const uint next = Recipe.LastGameText + 1; ulong other = Recipe.Languages[0]; var own = Pack(other, Package("Belts", 100, [0])); var small = Pack(88, Package("Belts", next, [4]));
        var g = new Parts { English = Texts(Recipe.English, Pack(Recipe.English, Package("Belts", 100, [0]))) }; var notes = new System.Collections.Concurrent.ConcurrentBag<string>();
        g.TakeLanguage("Package_French(France)", () => Texts(other, own, small), notes); Assert.Empty(notes); Assert.Equal(next + 1, Belts.Names(g, [Recipe.Category], null, [])[Recipe.Category]);
        Assert.Equal("Belts", GameTexts.Of(g.Languages[other].Recs[0].Bytes, next + 1)); Assert.Same(small, g.Languages[other].Recs[1]); Assert.Equal("Belts", GameTexts.Of(g.English.Recs[0].Bytes, next + 1)); Assert.Empty(g.Notes);
        // one behind it that can't be read: only this language goes without the names
        g.Languages.Clear(); g.TakeLanguage("Package_French(France)", () => Texts(other, own, Pack(88, Package([0, 1], [1], []))), notes); Assert.Empty(g.Languages); Assert.Contains(TextTable.NoteNoNames("French"), notes);
    }

    [Fact]
    public void Packages_behind_a_files_own_are_no_mods_records_that_could_be_gone()
    {
        var own = Pack(Recipe.English, Package([0])); var changed = Pack(Recipe.English, Package([1])); Datafile? Game(ulong id) => Texts(id, own);
        var (now, _) = Others.Look([], [Texts(Recipe.English, changed, Pack(88, Package([0])), Pack(99, Package([1])))], Game); Assert.Equal([Recipe.English], now.Select(r => r.Rec.Id));
        // the mod's file goes, and one with its own package alone comes
        Assert.Empty(Others.Look(now, [Texts(Recipe.English, changed)], Game).Gone); Assert.Equal([Recipe.English], Others.Look(now, [Texts(Recipe.English, own)], Game).Gone.Select(r => r.Rec.Id));
    }

    [Fact]
    public void Whoever_is_told_to_repack_with_the_tool_is_told_which_version()
    {
        string version = $"{TextTable.Tool} 1.3.7 or newer";
        Assert.All((string[])[TextTable.FoundGoneRepack, TextTable.AddDoneLostRepack("01"), TextTable.NeedRepack, TextTable.InstallRepack, TextTable.ConvertWhat, TextTable.AddDoneLostCopy("01"), TextTable.CopyRepackLost("01"), .. TextTable.ForgeSteps("x", true).Where(s => s.StartsWith("Repack") || s.StartsWith("Get"))], t => Assert.Contains(version, t));
    }

    [Fact]
    public void A_forge_at_fault_comes_with_steps_and_a_damaged_one_isnt_unpacked()
    {
        static string Shown(string problem, string? after = TextTable.StopNothing) { var o = new StringWriter { NewLine = "\n" }; new App(new StringReader(""), o, () => [], () => []).Stopped(new RefusalException("FORGE", problem, after: after)); return o.ToString().Trim('\n'); }
        string Heading = $"WHICH VERSION OF {TextTable.Tool.ToUpperInvariant()}"; string Steps(string four, string copy = "", string file = Patcher.P01) => $"""


              1. Copy {copy}DataPC_patch_01.forge and DataPC_Resources_patch_01.forge from the game folder to another folder.
                 If something goes wrong, copy them back.
              2. Get {TextTable.Tool} 1.3.7 or newer.
              3. Do you put mods into TEAMMATE_Template.data? Then read README.txt, under {Heading}.
                 It says what to do with mod files that have no number in front. If you don't do it, a mod can be gone from your game.
              4. Is there still a folder {file} in your unpacked folder? Then go on with step 5.
                 If not, {four}
              5. Repack {file} with {TextTable.Tool} 1.3.7 or newer.
              6. Start this program again.


            """.ReplaceLineEndings("\n");
        const string End = "If that doesn't help, ask for help where you downloaded GRB Belts.", Unpack = $"unpack DataPC_patch_01.forge again with {TextTable.Tool} 1.3.7 or newer.", Ask = "stop and ask for help where you downloaded GRB Belts.";
        Assert.Equal($"STOPPED: DataPC_patch_01.forge says that it has more files in it than it really has. {TextTable.Tool} versions before 1.3.7 can cause that.\nDo these steps:{Steps(Unpack)}{End} Nothing was changed.\n\n(code FORGE)", Shown(TextTable.StopCounted(Patcher.P01)));
        // what the tool does with a file that is really damaged isn't known
        string odd = Shown(TextTable.StopOddForge(Patcher.DataPc)); Assert.StartsWith($"STOPPED: DataPC.forge is damaged, or it was built in a way this program doesn't know.\n\nHave you repacked it with {TextTable.Tool}? Then do these steps:{Steps(Ask, "DataPC.forge, ", Patcher.DataPc)}If you haven't repacked it, the game's files have to be verified.", odd);
        Assert.EndsWith($"\n\n  1. Let Ubisoft Connect or Steam verify the game's files.\n  2. Install your mods again.\n  3. Start this program again. If you had belt slots, it tells you how to get them back.\n\n{End} Nothing was changed.\n\n(code FORGE)", odd);
        // nothing is said of it where something was changed; and any other problem has no steps
        Assert.EndsWith($"{End}\n\n(code FORGE)", Shown(TextTable.StopCounted(Patcher.R01), null)); Assert.DoesNotContain("1. ", Shown(TextTable.StopNoForge(Patcher.P01)));
        // the same in the part on the unpacked folder, where that program reads the forges again
        var part = new StringWriter { NewLine = "\n" }; new App(new StringReader(""), part, () => [], () => []).FolderFailed(new RefusalException("FORGE", TextTable.StopCounted(Patcher.P01), after: TextTable.StopNothing), "x", false); Assert.Contains($"{Steps(Unpack)}{End}\n\n(code FORGE)\n", part.ToString());
        // the readme has the part that step 3 sends the player to
        Assert.Contains($"\n{Heading}\n", File.ReadAllText(Temp.Readme()).ReplaceLineEndings("\n"));
    }

    /// <summary>The record of the gear menu's category, as far as it is read here: its name's ID is 100.</summary>
    static byte[] Category => [.. new byte[13], .. new byte[8], .. BitConverter.GetBytes(0x81A7045Du), .. BitConverter.GetBytes(100u), .. BitConverter.GetBytes(1u), (byte)'x', 0, .. BitConverter.GetBytes(Recipe.Placeholder)];

    [Fact]
    public void The_part_that_is_named_is_the_one_at_fault_also_when_another_was_looked_up_since()
    {
        static DatafileRecord Pack(params byte[][] texts) => new() { Id = 77, Type = LocalizationPackage.RecordType, Name = "P", Bytes = Package(texts) };
        static Datafile D(ulong id, string name, params DatafileRecord[] r) => new() { Id = id, Name = name, Where = Patcher.P01, Stored = 1234, Recs = [.. r] };
        // the English texts can't take a name, and another language was read behind them
        var g = new Parts { English = D(Recipe.English, "Package_English", Pack([0])), Languages = { [5] = D(5, "Package_Other", Pack([1])) } };
        Assert.Contains("is not in its dictionary", Assert.Throws<InvalidDataException>(() => Belts.Names(g, [Recipe.Category], null, [])).Message); Assert.Contains("in 'Package_English'", Datafile.LastRead);
        // one of the English texts is broken: found while a record of the item container is looked at
        var c = new Parts { Dbc = D(Recipe.Dbc, "Container", new DatafileRecord { Id = Recipe.Category, Name = "Category", Bytes = Category }), Boot = D(Recipe.Boot, "Boot"), English = D(Recipe.English, "Package_English", Pack([0xFF])), P01 = new(), R01 = new() };
        string why = Assert.Throws<RefusalException>(() => Belts.Subtract(c, null!)).Why!; Assert.StartsWith("text package: the text 0x64 ends inside a token", why); Assert.Contains("in 'Package_English'", why);
        // a reason that names its record: the last one looked up stands behind it, and isn't said to be the one at fault
        var list = new DatafileRecord { Id = Recipe.Ghillies, Name = "Ghillies", Bytes = new byte[40] }; c.English = D(Recipe.English, "Package_English", Pack([0])); c.Dbc.Recs.Add(list);
        Assert.StartsWith($"the record 'Ghillies' (0x{Recipe.Ghillies:X}, 40 bytes) is not the Ghillies list of the known form. Looked up last, not always the part at fault: 'Ghillies'",Assert.Throws<RefusalException>(() => Belts.Subtract(c, null!)).Why);
        // one that doesn't, from the container's list of its records, which is read after others were looked up
        var d = D(Recipe.Dbc, "Container", new DatafileRecord { Id = Recipe.Dbc, Type = 0x5768183B, Name = "Registry", Bytes = new byte[13] }, list); d.Find(Recipe.Ghillies); Assert.ThrowsAny<Exception>(() => Items.Unregister(d)); Assert.StartsWith($"'Registry' (0x{Recipe.Dbc:X}, 13 bytes) in 'Container'", Datafile.LastRead);
        // the preload table's list, of which only the forge is known: that one also where the container is one unpacked further
        Assert.Throws<InvalidDataException>(() => Belts.Listed([1])); Assert.Equal($"'PrefetchingFileInfos' (0x91), {Patcher.P01}", Datafile.LastRead);
    }

    [Fact]
    public void The_look_keys_list_and_a_number_read_past_the_end_say_where()
    {
        Assert.Contains("4 bytes at 9 of 10", Assert.ThrowsAny<ArgumentException>(() => Bin.U32(new byte[10], 9)).Message); Assert.Contains("8 bytes at 3 of 10", Assert.ThrowsAny<ArgumentException>(() => Bin.U64(new byte[10], 3)).Message);
        var x = new byte[13 + 17 + 18]; Bin.W32(x, 13 - 1 + 18 - 4, 1); Bin.W32(x, 30 + 9, 0x0196529F); Bin.W32(x, 30 + 14, 5);
        Assert.Matches(@"look registry: it ends inside its structure, at byte 48 of 48, in group 1 of 1", Assert.Throws<InvalidDataException>(() => LookRegistry.Parse(x)).Message);
    }
}

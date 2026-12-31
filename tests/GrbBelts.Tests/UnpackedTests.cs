using GrbBelts;
using GrbBelts.Formats;
using Xunit;

namespace GrbBelts.Tests;

/// <summary>A mod tool's unpacked folder, read as the tool reads it, and what is written for it. All files are made here.</summary>
public sealed class UnpackedTests : IDisposable
{
    readonly Temp _t = new();
    public void Dispose() => _t.Dispose();
    const uint Kind = 0x1234; const string P = Patcher.P01, R = Patcher.R01;

    void Put(string file, byte[] bytes) => _t.Put(file, bytes);
    void Data(string file, params DatafileRecord[] recs) => Put(file, DatafileCodec.Build(recs));
    static DatafileRecord T(ulong id, string name, params ulong[] names) => Make.Thing(id, Kind, name, names);
    static string All(ForgeFile f) => string.Join(" ", f.Entries.Select(e => $"{e.Id:X}:{Path.GetFileName(e.File)}"));

    [Fact]
    public void Of_several_files_with_one_id_the_lowest_number_counts_as_for_the_tool()
    {
        Data($@"{P}\46_-_Game.data", T(5, "Game")); Data($@"{P}\1_-_Mod.data", T(5, "Mod")); Data($@"{P}\9_-_Other.data", T(6, "Other")); Data($@"{P}\Plain.data", T(7, "Plain")); Data($@"{P}\10_-_Last.data", T(8, "Last"));
        Put($@"{P}\11_-_GlobalMetaFile.MetaFile", [1]); Put($@"{P}\12_-_PrefetchingFileInfos.PrefetchInfo", [2, 3]); Put($@"{P}\HOW TO COPY.txt", [1]); Data($@"{P}\Extracted\9_-_Other.data\0_-_x.data", T(99, "x"));
        var notes = new List<string>(); using var f = Unpacked.Forge(_t.Dir, P, null!, notes)!;
        Assert.Equal("7:Plain.data 5:1_-_Mod.data 6:9_-_Other.data 8:10_-_Last.data 10:11_-_GlobalMetaFile.MetaFile 91:12_-_PrefetchingFileInfos.PrefetchInfo", All(f)); Assert.Empty(notes);
        Assert.Equal(P, f.FileName); Assert.Equal(DatafileCodec.Build([T(5, "Mod")]), f.Payload(f.Find(5)!)); Assert.Equal((uint)2, f.Find(0x91)!.Size);
        Assert.Null(Unpacked.Forge(_t.Dir, R, null!, notes));
        // what can't be read is said, its name goes to the details
        Data($@"{P}\1_-_Another.data", T(5, "Another")); Put($@"{P}\2_-_Broken.data", new byte[100]); using var g = Unpacked.Forge(_t.Dir, P, null!, notes)!; Assert.Contains("5:1_-_Another.data", All(g));
        Assert.Equal(2, notes.Count); Assert.Contains(notes, n => !Note.IsQuiet(n) && n.StartsWith("One file in your")); Assert.Contains(notes, n => Note.IsQuiet(n) && n.Contains("2_-_Broken.data"));
        // two files of one number, where the tool has no rule: one calm sentence with the names in the details, unless the belts need the file
        notes.Clear(); Patcher.Pairs([g], [9], notes); Assert.StartsWith("Two files in your unpacked folder have the same number.", Assert.Single(notes, n => !Note.IsQuiet(n))); Assert.Contains("1_-_Another.data and 1_-_Mod.data", Assert.Single(notes, Note.IsQuiet));
        notes.Clear(); Patcher.Pairs([g], [5], notes); Assert.StartsWith("The belt slots need a file that's in your unpacked folder twice, so don't copy anything yet.", Assert.Single(notes, n => !Note.IsQuiet(n))); Assert.Contains($@"{P}\1_-_Another.data and 1_-_Mod.data", Assert.Single(notes, Note.IsQuiet));
        notes.Clear(); g.Pairs.Add((6, "a", "b")); Patcher.Pairs([g], [5, 6], notes); Assert.StartsWith("The belt slots need 2 files that are in your unpacked folder twice", Assert.Single(notes, n => !Note.IsQuiet(n))); Assert.Equal(2, notes.Count(Note.IsQuiet));
    }

    [Fact]
    public void A_record_goes_to_a_file_and_back()
    {
        var r = T(5, "Name", 6, 7); var y = Unpacked.Record(Unpacked.ToFile(r), "Name"); Assert.Equal(r.Bytes, y.Bytes); Assert.Equal((r.Id, r.Type, r.Name), (y.Id, y.Type, y.Name));
        // the longer head of an animation: 8 + 12 x 2 bytes, then the record's ID
        byte[] head = [1, 0, 0, 0, 2, 0, 0, 0, .. new byte[24]]; var a = Unpacked.Record([.. head, .. BitConverter.GetBytes(77UL), .. BitConverter.GetBytes(Kind), 1, 2], "Clip"); Assert.True(a.Opaque); Assert.Equal((77UL, Kind), (a.Id, a.Type));
        Assert.Throws<InvalidDataException>(() => Unpacked.Record([0, 1, 2], "x")); Assert.Equal("", Unpacked.Record(Unpacked.ToFile(r), "unnamed").Name);
    }

    static Parts Parts(params DatafileRecord[] team) => new()
    {
        Dbc = new() { Id = 1, Name = "Items", Recs = [T(1, "Items")] }, Boot = new() { Id = 2, Name = "Boot", Recs = [T(2, "Boot")] }, English = new() { Id = 3, Name = "English", Recs = [T(3, "English")] },
        Templates = new() { [9] = new Datafile { Id = 9, Name = "Team", Recs = [.. team] } }, P01 = new(), R01 = new(),
    };

    ForgeFile Folder(string name) => Unpacked.Forge(_t["in"], name, null!, [])!;

    [Fact]
    public void Changed_files_take_the_name_that_counts_and_new_ones_a_number_above_all()
    {
        foreach (var (n, id, name) in new[] { (40, 1ul, "Items"), (41, 2ul, "Boot"), (42, 3ul, "English"), (46, 9ul, "Team") }) Data($@"in\{P}\{n}_-_{name}.data", T(id, name));
        Data($@"in\{P}\1_-_Team by a mod.data", T(9, "Team")); Data($@"in\{P}\99999_-_Far.data", T(50, "Far")); Data($@"in\{R}\7_-_Mesh.data", T(60, "Mesh")); ulong own = Recipe.Slots[0].Tile, was = Recipe.Slots[1].Tile; Data($@"in\{R}\8_-_Old.data", T(was, "Old"));
        using var p = Folder(P); using var r = Folder(R); var now = Parts(T(9, "Team")); var to = Parts(T(9, "Team"), T(10, "New"));
        now.Copies[was] = new Copy(was, Kind, "Old", [1], []); to.Copies[own] = new Copy(own, Kind, "Tile:1", [5, 6], []); to.Cloth = new Datafile { Id = Recipe.Cloth, Name = "Carrier.x", Recs = [T(Recipe.Cloth, "Carrier")] };
        // the unlock records are files of the first forge: one that stays, one that is new, one that goes
        ulong stays = Recipe.Slots[2].Unlock, comes = Recipe.Slots[3].Unlock, goes = Recipe.Slots[4].Unlock; Copy U(ulong id) => new(id, Kind, $"Unlock {id:X}", DatafileCodec.Build([T(id, "Unlock")]), []);
        var x = Unpacked.Write(_t["out"], p, r, now, to, [], []);
        Assert.Equal([$@"{P}\1_-_Team by a mod.data", $@"{P}\100000_-_Carrier.data", $@"{R}\9_-_Tile1.data"], x.Files); Assert.Equal([$@"{R}\8_-_Old.data"], x.Delete);
        Assert.Equal(to.Templates[9].Payload(), File.ReadAllBytes(_t[$@"out\{P}\1_-_Team by a mod.data"])); Assert.Equal([5, 6], File.ReadAllBytes(_t[$@"out\{R}\9_-_Tile1.data"]));
        Put($@"in\{P}\100007_-_Stays.data", U(stays).Payload); Put($@"in\{P}\100008_-_Goes.data", U(goes).Payload); using var p2 = Folder(P); foreach (var i in new[] { stays, goes }) now.Unlocks[i] = U(i); foreach (var i in new[] { stays, comes }) to.Unlocks[i] = U(i); to.Cloth = null;
        x = Unpacked.Write(_t["out3"], p2, r, now, to, [], []); Assert.Contains($@"{P}\100009_-_Unlock {comes:X}.data", x.Files); Assert.DoesNotContain(x.Files, f => f.Contains("Stays")); Assert.Contains($@"{P}\100008_-_Goes.data", x.Delete);
        // no folder of the second forge: nothing for it
        File.WriteAllBytes(_t["r"], ForgeTests.Tool(4, ForgeEntry.New(60, Kind, "Mesh", 1, [1]))); using var game = ForgeFile.Open(_t["r"], FileShare.Read);
        Assert.DoesNotContain(Unpacked.Write(_t["out2"], p2, game, now, to, [], []).Files, f => f.StartsWith(R));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_datafile_unpacked_further_gets_its_single_records(bool items)
    {
        // in the container of items a new record stands among its type, so it gets the number of the one with the next smaller ID; elsewhere it gets one above all others
        ulong own = Recipe.Slots[0].Item, table = Recipe.Slots[0].Table, id = items ? Recipe.Dbc : 9; string dir = $@"in\{P}\Extracted\46_-_Items.data"; Data($@"in\{P}\46_-_Items.data", T(id, "Items"));
        Put(dir + @"\0_-_Items.Thing", Unpacked.ToFile(T(id, "Items"))); Put(dir + @"\1_-_A.Thing", Unpacked.ToFile(T(11, "A"))); Put(dir + @"\1_-_Mods B.Thing", Unpacked.ToFile(T(12, "Mods B"))); Put(dir + @"\2_-_B.Thing", Unpacked.ToFile(T(12, "B"))); Put(dir + @"\3_-_C.Thing", Unpacked.ToFile(T(13, "C"))); Put(dir + @"\x.bak", [1]);
        var of = new Datafile { Id = id, Name = "Items", Recs = [T(id, "Items")], Where = P, Stored = 99 }; var f = Unpacked.Further.All(_t[$@"in\{P}\46_-_Items.data"], of, []).Single(); Assert.True(f.Counts);
        // for details.txt: where it is, without a path and without a size it doesn't have
        f.Data.Find(11); Assert.EndsWith($"in 'Items' (0x{id:X}), {P}, unpacked further", Datafile.LastRead);
        Assert.Equal(["Items", "A", "Mods B", "C"], f.Data.Recs.Select(q => q.Name)); Assert.Equal(3ul, f.Highest);
        ulong own2 = Recipe.Slots[1].Item; var to = f.Data.Clone(); to.Recs[2] = T(12, "Mods B", 5); to.Recs.RemoveAt(1); to.Recs.InsertRange(items ? 2 : 3, [T(own, "Belt"), T(own2, "Belt")]);
        using var p = Folder(P); using var r = Folder(P); var parts = Parts(T(9, "Team"));
        var x = Unpacked.Write(_t["out"], p, r, parts, parts, [(f, to)], []); string rel = $@"{P}\Extracted\46_-_Items.data\";
        Assert.Equal([rel + "1_-_Mods B.Thing", .. items ? new[] { rel + "3_-_Belt.Thing", rel + "3_-_Belt.Thing_2" } : [rel + "4_-_Belt.Thing", rel + "5_-_Belt.Thing"]], x.Files);
        // two of one name and number: two files, and both are read again
        foreach (var n in x.Files) File.Copy(_t[@"out\" + n], _t[@"in\" + n], true); Assert.Equal(6, Unpacked.Further.All(_t[$@"in\{P}\46_-_Items.data"], of, []).Single().Data.Recs.Count); Assert.Equal([rel + "1_-_A.Thing"], x.Delete);
        Assert.Empty(Unpacked.Further.All(_t[$@"in\{P}\46_-_Others.data"], of, [])); Assert.NotEqual(own, table);
    }

    [Fact]
    public void Every_file_of_a_record_taken_out_is_to_be_deleted_those_a_mod_has_beaten_too()
    {
        ulong own = Recipe.Slots[0].Table, tile = Recipe.Slots[0].Tile; string dir = $@"in\{P}\Extracted\46_-_Team.data"; Data($@"in\{P}\46_-_Team.data", T(9, "Team"));
        Put(dir + @"\0_-_Team.Thing", Unpacked.ToFile(T(9, "Team"))); Put(dir + @"\1_-_Slot.Thing", Unpacked.ToFile(T(own, "Slot", 5))); Put(dir + @"\900_-_Slot.Thing", Unpacked.ToFile(T(own, "Slot")));
        string own1 = $"800_-_{Recipe.Slots[0].TileName}.data"; Data($@"in\{R}\1_-_Tile.data", T(tile, "Tile", 5)); Data($@"in\{R}\{own1}", T(tile, "Tile")); Data($@"in\{R}\7_-_Mesh.data", T(60, "Mesh"));
        using var p = Folder(P); using var r = Folder(R); var f = Unpacked.Further.All(p.Find(9)!.File!, new Datafile { Id = 9, Name = "Team", Recs = [T(9, "Team")] }, []).Single();
        var now = Parts(T(9, "Team")); var to = Parts(T(9, "Team")); now.Copies[tile] = new Copy(tile, Kind, "Tile", [1], []);
        Assert.Equal([$@"{R}\1_-_Tile.data", $@"{R}\{own1}", $@"{P}\Extracted\46_-_Team.data\1_-_Slot.Thing", $@"{P}\Extracted\46_-_Team.data\900_-_Slot.Thing"], Unpacked.Write(_t["out"], p, r, now, to, [(f, to.Templates[9])], []).Delete);
    }

    [Fact]
    public void A_beaten_file_that_is_a_mods_own_is_not_to_be_deleted()
    {
        var b = Recipe.Slots[0]; Data($@"in\{P}\400_-_Carrier.data", T(Recipe.Cloth, "Carrier")); Data($@"in\{P}\401_-_Copy.data", T(Recipe.Cloth, "Carrier")); Data($@"in\{P}\999_-_Carrier.data", T(Recipe.Cloth, "Carrier", 5)); foreach (var (n, id) in new[] { (40, 1ul), (41, 2ul), (42, 3ul), (46, 9ul) }) Data($@"in\{P}\{n}_-_x{id}.data", T(id, "x"));
        Data($@"in\{R}\1_-_{b.TileName}.data", T(b.Tile, "x", 5)); Data($@"in\{R}\800_-_{b.TileName}.data", T(b.Tile, "x")); Data($@"in\{R}\900_-_Mods picture.data", T(b.Tile, "x", 6));
        using var p = Folder(P); using var r = Folder(R); var now = Parts(T(9, "Team")); var to = Parts(T(9, "Team")); now.Cloth = new Datafile { Id = Recipe.Cloth, Name = "Carrier", Recs = [T(Recipe.Cloth, "Carrier")] }; now.Copies[b.Tile] = new Copy(b.Tile, Kind, "x", [1], []);
        Assert.Equal([$@"{P}\400_-_Carrier.data", $@"{P}\401_-_Copy.data", $@"{R}\1_-_{b.TileName}.data", $@"{R}\800_-_{b.TileName}.data"], Unpacked.Write(_t["out"], p, r, now, to, [], []).Delete);
    }

    [Fact]
    public void The_files_get_their_folders_name_although_something_has_one_open_for_a_moment()
    {
        var s = new Store(_t.Dir); Directory.CreateDirectory(s.ExportPart); string f = Path.Combine(s.ExportPart, "a"); File.WriteAllBytes(f, [1]);
        var open = File.OpenRead(f); var close = Task.Run(() => { Thread.Sleep(700); open.Dispose(); }); s.ShowExport(); close.Wait(); Assert.Equal([1], File.ReadAllBytes(Path.Combine(s.ExportFolder, "a"))); Assert.False(Directory.Exists(s.ExportPart));
        // the note of a write that is finished goes too, though something looks at it
        s.Create(); string note = Path.Combine(s.Folder, "a.undo.json"); File.WriteAllBytes(note, [1]); var held = new FileStream(note, FileMode.Open, FileAccess.Read, FileShare.Read); close = Task.Run(() => { Thread.Sleep(700); held.Dispose(); }); s.End("a"); close.Wait(); Assert.False(s.Open("a"));
    }

    [Fact]
    public void The_look_for_the_games_folder_leaves_nothing_behind()
    {
        var s = new Store(_t.Dir); Assert.True(s.InGame(_t["sub"])); Assert.False(Directory.Exists(s.Folder)); Assert.False(s.InGame(_t.Dir + " backup")); Assert.False(Directory.Exists(s.Folder)); s.Create(); Assert.True(s.InGame(_t.Dir)); Assert.True(Directory.Exists(s.Folder));
    }

    [Fact]
    public void A_folder_without_the_datafiles_own_record_is_not_taken_for_it()
    {
        Data($@"in\{P}\46_-_Team.data", T(9, "Team")); Put($@"in\{P}\Extracted\46_-_Team.data\1_-_Slot.Thing", Unpacked.ToFile(T(77, "Slot"))); Put($@"in\{P}\Extracted\50_-_Team.data\0_-_Other.Thing", Unpacked.ToFile(T(78, "Other")));
        using var p = Folder(P); var notes = new List<string>(); Assert.Empty(Unpacked.Further.All(p.Find(9)!.File!, new Datafile { Id = 9, Name = "Team", Recs = [T(9, "Team")] }, notes)); Assert.Equal(TextTable.NoteNotWhole("Team.data", "details.txt"), Assert.Single(notes, n => !Note.IsQuiet(n))); Assert.EndsWith(@"Extracted\46_-_Team.data", Assert.Single(notes, Note.IsQuiet));
    }

    [Fact]
    public void A_datafile_unpacked_further_under_a_number_it_had_before_is_found_and_told_of()
    {
        Data($@"in\{P}\46_-_Team.data", T(9, "Team")); Put($@"in\{P}\Extracted\23_-_Team.data\0_-_Team.Thing", Unpacked.ToFile(T(9, "Team"))); Put($@"in\{P}\Extracted\24_-_Team.data\0_-_Team.Thing", [0, 1]); Put($@"in\{P}\Extracted\46_-_Teams.data\0_-_x.Thing", [0]);
        using var p = Folder(P); var notes = new List<string>(); var f = Unpacked.Further.All(p.Find(9)!.File!, new Datafile { Id = 9, Name = "Team", Recs = [T(9, "Team")] }, notes).Single();
        Assert.False(f.Counts); Assert.Equal(TextTable.NoteOldFolder("Team.data", "details.txt"), Assert.Single(notes, n => !Note.IsQuiet(n))); Assert.Contains(notes, n => Note.IsQuiet(n) && n.Contains(@"Extracted\24_-_Team.data. The file that counts now is 46_-_Team.data.")); notes.Clear(); var to = Parts(T(9, "Team")); var with = to.Templates[9].Clone(); with.Recs.Add(T(10, "New"));
        Assert.Equal([$@"{P}\Extracted\23_-_Team.data\1_-_New.Thing"], Unpacked.Write(_t["out"], p, p, to, to, [(f, with)], notes).Files); Assert.Equal($"{TextTable.NoteOldFolderThere("Team.data", "details.txt")} {TextTable.NoteOldFolderBoth}", Assert.Single(notes, n => !Note.IsQuiet(n))); Assert.Contains(@"Extracted\23_-_Team.data. The file that counts now is 46_-_Team.data.", Assert.Single(notes, Note.IsQuiet));
    }

    [Fact]
    public void Belts_after_all_others_in_a_container_unpacked_further_move_among_their_type()
    {
        const uint kind = 0x0BADCAFE; ulong own = Recipe.Slots[0].Item; string dir = $@"in\{P}\Extracted\46_-_Items.data"; Data($@"in\{P}\46_-_Items.data", T(Recipe.Dbc, "Items")); DatafileRecord K(ulong id, string name) => Make.Thing(id, kind, name);
        Put(dir + @"\0_-_Items.Thing", Unpacked.ToFile(T(Recipe.Dbc, "Items"))); Put(dir + @"\1_-_A.Kind", Unpacked.ToFile(K(11, "A"))); Put(dir + @"\2_-_B.Thing", Unpacked.ToFile(T(12, "B"))); Put(dir + @"\3_-_Belt.Kind", Unpacked.ToFile(K(own, "Belt")));
        var of = new Datafile { Id = Recipe.Dbc, Name = "Items", Recs = [T(Recipe.Dbc, "Items")] }; var f = Unpacked.Further.All(_t[$@"in\{P}\46_-_Items.data"], of, []).Single(); var to = f.Data.Clone(); to.Recs.Insert(2, to.Recs[3]); to.Recs.RemoveAt(4);
        using var p = Folder(P); var parts = Parts(T(9, "Team")); var x = Unpacked.Write(_t["out"], p, p, parts, parts, [(f, to)], []); string rel = $@"{P}\Extracted\46_-_Items.data\"; Assert.Equal([rel + "1_-_Belt.Kind"], x.Files); Assert.Equal([rel + "3_-_Belt.Kind"], x.Delete);
        // done as told, it is in place, and there is nothing more to do
        File.Copy(_t[@"out\" + x.Files[0]], _t[@"in\" + x.Files[0]]); File.Delete(_t[@"in\" + x.Delete[0]]); f = Unpacked.Further.All(_t[$@"in\{P}\46_-_Items.data"], of, []).Single(); Assert.Equal([Recipe.Dbc, 11ul, own, 12ul], f.Data.Recs.Select(r => r.Id));
        x = Unpacked.Write(_t["out2"], p, p, parts, parts, [(f, to)], []); Assert.Empty(x.Files); Assert.Empty(x.Delete);
    }

    [Fact]
    public void A_mods_file_at_the_front_doesnt_draw_the_belts_away_from_their_type()
    {
        // numbered 1 beside a file of another type; and one without a number
        const uint kind = 0x0BADCAFE; ulong own = Recipe.Slots[0].Item; string dir = $@"in\{P}\Extracted\46_-_Items.data"; Data($@"in\{P}\46_-_Items.data", T(Recipe.Dbc, "Items")); DatafileRecord K(ulong id, string name) => Make.Thing(id, kind, name); DatafileRecord[] l = [T(Recipe.Dbc, "Items"), T(20, "Another"), K(30, "Mod"), K(11, "A"), K(12, "B"), T(13, "C"), T(14, "D")];
        Put(dir + @"\0_-_Items.Thing", Unpacked.ToFile(l[0])); Put(dir + @"\1_-_Another.Thing", Unpacked.ToFile(l[1])); Put(dir + @"\1_-_Mod.Kind", Unpacked.ToFile(l[2])); for (int i = 3; i < 7; i++) Put($@"{dir}\{i}_-_{l[i].Name}.{(l[i].Type == kind ? "Kind" : "Thing")}", Unpacked.ToFile(l[i])); Put(dir + @"\Last.Kind", Unpacked.ToFile(K(31, "Last")));
        var of = new Datafile { Id = Recipe.Dbc, Name = "Items", Recs = [T(Recipe.Dbc, "Items")] }; Unpacked.Further Now() => Unpacked.Further.All(_t[$@"in\{P}\46_-_Items.data"], of, []).Single();
        var f = Now(); var to = f.Data.Clone(); to.Recs.Insert(3, K(own, "Belt")); using var p = Folder(P); var parts = Parts(T(9, "Team"));
        var x = Unpacked.Write(_t["out"], p, p, parts, parts, [(f, to)], []); Assert.Equal([$@"{P}\Extracted\46_-_Items.data\4_-_Belt.Kind"], x.Files); File.Copy(_t[@"out\" + x.Files[0]], _t[@"in\" + x.Files[0]]); Assert.True(Items.AmongTheirs(Now().Data));
    }

    [Fact]
    public void A_file_missing_from_the_unpacked_folder_is_no_reason_to_verify_the_game()
    {
        Data($@"in\{P}\46_-_Team.data", T(9, "Team")); using var p = Folder(P); var ex = Assert.Throws<RefusalException>(() => GrbBelts.Parts.Need(p, Recipe.Dbc, "DBContainerEntry"));
        Assert.Contains($"The folder {P} in it isn't complete", ex.Message); Assert.DoesNotContain("verify", ex.Message); Assert.Contains("DBContainerEntry", ex.Why);
    }

    [Fact]
    public void The_folder_tells_the_name_of_teammate_template()
    {
        Assert.Null(Unpacked.TeamFile(_t.Dir, null!)); Data($@"{P}\46_-_TEAMMATE_Template.data", T(Recipe.Team, "x")); Data($@"{P}\23_-_TEAMMATE_Template.data", T(Recipe.Team, "x")); Assert.Equal("23_-_TEAMMATE_Template.data", Unpacked.TeamFile(_t.Dir, null!));
        // unpacked further: under that very name, and as a whole
        string dir = _t[$@"{P}\Extracted\23_-_TEAMMATE_Template.data"]; string? Step() => App.FurtherStep(_t.Dir, "23_-_TEAMMATE_Template.data", Unpacked.TeamFurther(_t.Dir, "23_-_TEAMMATE_Template.data", null!));
        Put($@"{P}\Extracted\46_-_TEAMMATE_Template.data\0_-_TEAMMATE_Template.Thing", [0]); Assert.StartsWith("Unpack 23_-_TEAMMATE_Template.data too", Step()); Assert.Contains($"You get the folder {dir}", Step()); Assert.Contains("before you copy", Step());
        Put($@"{P}\Extracted\23_-_TEAMMATE_Template.data\1_-_TP_BeltSlot26.BuildTable", [0]); Assert.StartsWith($"Your folder {dir} isn't complete. Move it", Step()); Assert.Contains("before you copy", Step());
        Put($@"{P}\Extracted\23_-_TEAMMATE_Template.data\0_-_TEAMMATE_Template.Thing", [0]); Assert.Null(Step()); Assert.Contains("if you haven't yet", App.FurtherStep(null, "x", null));
        Assert.Equal(46ul, Unpacked.Number(@"a\46_-_x_-_y.data")); Assert.Null(Unpacked.Number("x_-_y.data")); Assert.Null(Unpacked.Number("46.data"));
    }

    [Theory]
    [InlineData("none")]
    [InlineData("07", 7)]
    [InlineData("01 and 02", 1, 2)]
    [InlineData("01 to 03", 1, 2, 3)]
    [InlineData("01 to 03 and 26", 3, 1, 2, 26)]
    [InlineData("01, 05 to 07 and 26", 1, 5, 6, 7, 26)]
    [InlineData("01 and 02, 26", 1, 2, 26)]
    public void Slots_are_listed_as_ranges(string text, params int[] slots) => Assert.Equal(text, App.Listed(slots));}

using GrbBelts.Formats;
using Xunit;

namespace GrbBelts.Tests;

/// <summary>What other mods have in the files the belts share with them: noted, missed when it is gone, and put back.</summary>
public sealed class OthersTests : IDisposable
{
    readonly Temp _t = new();
    public void Dispose() => _t.Dispose();

    const uint Kind = 0x11112222, Second = 0x33334444; const ulong Team = 9;
    static DatafileRecord T(ulong id, string name, byte content = 0, uint kind = Kind) => Make.Record(id, kind, name, [.. BitConverter.GetBytes(id), .. BitConverter.GetBytes(kind), 1, content]);
    /// <summary>The container of items: its list of records, then the records.</summary>
    static Datafile Box(ulong[] listed, params DatafileRecord[] recs) => new()
    {
        Id = Recipe.Dbc, Name = "Items",
        Recs = [Make.Record(Recipe.Dbc, 0x5768183B, "Items", [.. BitConverter.GetBytes(Recipe.Dbc), .. BitConverter.GetBytes(0x5768183Bu), 1, .. BitConverter.GetBytes(listed.Length), .. listed.SelectMany(i => (byte[])[1, 0, .. BitConverter.GetBytes(i)])]), .. recs],
    };
    static Datafile File_(ulong id, params DatafileRecord[] recs) => new() { Id = id, Name = id == Team ? "Team" : $"File {id}", Recs = [.. recs] };
    static Parts Parts(Datafile box, Datafile team) => new() { Dbc = box, Boot = File_(2, T(2, "Boot")), English = File_(3, T(3, "English")), Templates = new() { [Team] = team }, P01 = new(), R01 = new() };
    static Func<ulong, Datafile?> Game(params Datafile[] l) => id => l.FirstOrDefault(d => d.Id == id);
    static string Names(IEnumerable<ModRecord> l) => string.Join(" ", l.Select(r => r.Called));

    [Fact]
    public void A_mods_change_that_is_the_games_again_or_not_there_is_gone_a_newer_mods_is_not()
    {
        var game = Game(File_(Team, T(9, "Team"), T(11, "Vest"), T(12, "Top"), T(13, "Pants")));
        var (mods, gone) = Others.Look([], [File_(Team, T(9, "Team"), T(11, "Vest", 5), T(12, "Top", 5), T(13, ""), T(20, "New"), T(Recipe.Slots[0].Table, "Ours"))], game);
        // (a name that a mod tool has emptied isn't a change; this program's records are nobody else's)
        Assert.Equal("Vest Top New", Names(mods)); Assert.Empty(gone);
        // one is the game's again, one another mod has changed since, one isn't there any more
        (var now, gone) = Others.Look(mods, [File_(Team, T(9, "Team"), T(11, "Vest"), T(12, "Top", 6), T(13, "Pants"))], game);
        Assert.Equal("Top", Names(now)); Assert.Equal("Vest New", Names(gone));
        // put back: those two and nothing else, and then none is gone
        var back = Others.Back(Parts(Box([]), File_(Team, T(9, "Team"), T(11, "Vest"), T(12, "Top", 6), T(13, "Pants"))), gone); Assert.Equal([9, 11, 12, 13, 20], back.Templates[Team].Recs.Select(r => r.Id)); Assert.Equal(T(11, "Vest", 5).Bytes, back.Templates[Team].Find(11)!.Bytes); Assert.Equal(T(12, "Top", 6).Bytes, back.Templates[Team].Find(12)!.Bytes);
        (now, gone) = Others.Look(mods, [back.Templates[Team]], game); Assert.Equal("Vest Top New", Names(now)); Assert.Empty(gone);
    }

    [Fact]
    public void What_one_of_the_games_patches_has_is_the_games_own_too()
    {
        Assert.True(Others.Patched.Count > 400); var game = Game(File_(Team, T(9, "Team"), T(77, "Vest"))); var patched = File_(Team, T(9, "Team"), T(77, "Vest", 0x44)); var mod = File_(Team, T(9, "Team"), T(77, "Vest", 0x45));
        Assert.Equal("Vest", Names(Others.Look([], [patched], game).Now)); Assert.NotEqual(Others.Hash(T(77, "Vest", 0x44)), Others.Hash(T(78, "Vest", 0x44))); Assert.Equal(Others.Hash(T(77, "Vest", 0x44)), Others.Hash(T(77, "", 0x44)));
        Others.Patched = [.. Others.Patched, Others.Hash(T(77, "Vest", 0x44))];      // (a new set: other tests read the old one meanwhile)
        Assert.Empty(Others.Look([], [patched], game).Now); var mods = Others.Look([], [mod], game).Now; Assert.Equal("Vest", Names(mods)); Assert.Equal("Vest", Names(Others.Look(mods, [patched], game).Gone));
        var (only, other) = Others.Apart(mod, patched, game(Team)); Assert.Equal("Vest", Names(only)); Assert.Empty(other);
    }

    [Fact]
    public void What_cant_be_told_stays_noted_and_isnt_called_gone()
    {
        var mods = Others.Look([], [File_(Team, T(9, "Team", 5))], Game(File_(Team, T(9, "Team")))).Now; Assert.Equal("Team", Names(mods));
        // the file isn't read this time; the game's own copy can't be read
        var (now, gone) = Others.Look(mods, [], Game()); Assert.Equal("Team", Names(now)); Assert.Empty(gone); (now, gone) = Others.Look(mods, [File_(Team, T(9, "Team"))], Game()); Assert.Equal("Team", Names(now)); Assert.Empty(gone);
        // a container whose list isn't in the known form
        var odd = File_(Recipe.Dbc, T(Recipe.Dbc, "Items"), T(5, "x", 1)); ModRecord item = new(Recipe.Dbc, "Items", T(6, "Item"), true); (now, gone) = Others.Look([item], [odd], Game(odd)); Assert.Equal("Item", Names(now)); Assert.Empty(gone);
    }

    [Fact]
    public void A_record_that_another_mods_list_leaves_out_is_gone_and_comes_back_among_its_type()
    {
        // the last weapon mod copied in brings the whole list of the container, without the other's item
        var game = Game(Box([10, 30, 50], T(10, "A"), T(30, "C"), T(50, "Z", 0, Second))); var with = Box([10, 20, 30, 50], T(10, "A"), T(20, "B", 5), T(30, "C"), T(50, "Z", 0, Second), T(60, "Unlisted")); var mods = Others.Look([], [with], game).Now;
        Assert.Equal([("B", true), ("Unlisted", false)], mods.Select(m => (m.Called, m.Listed)));
        foreach (var without in new[] { Box([10, 30, 50, 70], T(10, "A"), T(20, "B", 5), T(30, "C"), T(50, "Z", 0, Second), T(60, "Unlisted"), T(70, "Y", 0, Second)), Box([10, 30, 50], T(10, "A"), T(30, "C"), T(50, "Z", 0, Second), T(60, "Unlisted")) })
        {
            var (_, gone) = Others.Look(mods, [without], game); Assert.Equal("B", Names(gone)); var d = Others.Back(Parts(without, File_(Team)), gone).Dbc;
            Assert.Equal([10, 20, 30, 50], d.Recs.Skip(1).Select(r => r.Id).Take(4)); Assert.Contains(20UL, Items.Listed(d)); Assert.True(Items.Listed(without).IsSubsetOf(Items.Listed(d))); Assert.Empty(Others.Look(mods, [d], game).Gone); Assert.Equal(d.Recs.Count, d.Recs.Select(r => r.Id).Distinct().Count());
        }
        // none of its type is listed any more: the record comes back all the same
        var alone = Box([50], T(50, "Z", 0, Second)); Assert.Contains(Others.Back(Parts(alone, File_(Team)), [mods[0]]).Dbc.Recs, r => r.Id == 20);
    }

    [Fact]
    public void What_names_a_mods_file_that_is_gone_too_doesnt_come_back()
    {
        const ulong model = 0x7000000001, other = 0x7000000002, hip = 0x7000000003, belt = 0x7000000004, top = 0x7000000005;
        ModRecord M(ulong id, string name, params ulong[] names) => new(Team, "Team", Make.Thing(id, Kind, name, names), false);
        // the belt names the hip, the hip a model; the top one of its own; a small number is only a number
        var l = Others.WithNeeds([M(hip, "Hip", model, 3), M(belt, "Belt", hip), M(top, "Top", other, 0x7000000099)], [model, other, 3]);
        Assert.Equal([[model], [hip], [other]], l.Select(m => m.Needs)); Assert.Equal(l.Select(m => m.Needs), Others.FromFile(Others.ToFile(l))!.Select(m => m.Needs));
        // noted again when the file is gone: still needed
        Assert.Equal([model], Others.WithNeeds(l, [])[0].Needs);
        Assert.False(Others.CanComeBack(l, id => id == other));
        // everything there: the belt names the hip, which comes back with it, or is still there
        Assert.True(Others.CanComeBack(l, id => id is model or other)); Assert.False(Others.CanComeBack(l[1..], id => id is model or other)); Assert.True(Others.CanComeBack(l[1..], id => id is hip or other));
    }

    [Fact]
    public void A_datafile_that_is_there_twice_is_compared_without_the_games_own()
    {
        var game = File_(Team, T(9, "Team"), T(11, "Light"), T(12, "Medium"), T(13, "Heavy"), T(14, "Pants")); var file = File_(Team, T(9, "Team"), T(11, "Light", 5), T(12, "Medium", 5), T(13, "Heavy"), T(14, "Pants", 5), T(20, "New"));
        // unpacked further: one is the game's, one a mod's other version, one is newer there, one missing, one as in the file
        var further = File_(Team, T(9, "Team"), T(11, "Light"), T(12, "Medium", 6), T(13, "Heavy", 7), T(14, "Pants", 5)); var (only, other) = Others.Apart(file, further, game); Assert.Equal("Light New", Names(only)); Assert.Equal("Medium", Names(other));
        (only, other) = Others.Apart(file, file, game); Assert.Empty(only.Concat(other)); (only, other) = Others.Apart(file, further, null); Assert.Empty(only.Concat(other));
    }

    [Fact]
    public void The_note_is_read_back_as_it_was_and_a_broken_one_is_none()
    {
        ModRecord[] l = [new(Team, "Team", T(11, "Vest", 5), false), new(Recipe.Dbc, "Items", new DatafileRecord { Id = 20, Type = Kind, Name = "", Opaque = true, Bytes = T(20, "").Bytes }, true)];
        var y = Others.ToFile(l); var r = Others.FromFile(y)!; Assert.Equal(l.Select(m => (m.File, m.FileName, m.Listed, m.Rec.Id, m.Rec.Type, m.Rec.Name, m.Rec.Opaque, Convert.ToHexString(m.Rec.Bytes))), r.Select(m => (m.File, m.FileName, m.Listed, m.Rec.Id, m.Rec.Type, m.Rec.Name, m.Rec.Opaque, Convert.ToHexString(m.Rec.Bytes)))); Assert.Equal("0x14", r[1].Called);
        foreach (var bad in new byte[][] { [], [1, 2, 3], y[..(y.Length / 2)], new byte[500] }) Assert.Null(Others.FromFile(bad));
        var s = new Store(_t.Dir); Assert.Empty(s.OtherMods()); s.Remember(l); Assert.Equal(2, s.OtherMods().Count); string at = Directory.GetFiles(s.Folder).Single(); File.WriteAllBytes(at, [1, 2, 3]); Assert.Empty(s.OtherMods());
        // it goes with the belts
        s.Remember(l); s.Forget(); Assert.False(Directory.Exists(s.Folder));
    }

    [Fact]
    public void A_mods_line_for_a_file_of_its_own_is_missed_and_put_back_beside_the_games()
    {
        const ulong high = 0x7000000000, mine = high + 25, other = high + 60;
        static Datafile Box_(params (ushort Kind, ulong Id)[] slots) => new() { Id = Recipe.Dbc, Name = "Items", Recs = [Make.Record(Recipe.Dbc, 0x5768183B, "Items", [.. BitConverter.GetBytes(Recipe.Dbc), .. BitConverter.GetBytes(0x5768183Bu), 1, .. BitConverter.GetBytes(slots.Length), .. slots.SelectMany(s => (byte[])[.. BitConverter.GetBytes(s.Kind), .. BitConverter.GetBytes(s.Id)])])] };
        const ushort own = 0x0101; var game = Game(Box_((own, high + 10), (own, high + 20), (own, high + 30))); var with = Box_((own, high + 10), (own, high + 20), (own, mine), (own, high + 30), (own, other)); string? File(ulong id) => id is mine or other ? "Gear" : null;
        var mods = Others.Look([], [with], game, _ => true, File).Now; Assert.Equal([(mine, high + 20), (other, high + 30)], mods.Select(m => (m.Rec.Id, m.Like))); Assert.Equal("Gear Gear", Names(mods)); Assert.Equal(mods.Select(m => m.Like), Others.FromFile(Others.ToFile(mods))!.Select(m => m.Like));
        // one that no file of the patch forges stands for isn't noted
        Assert.Empty(Others.Look([], [with], game, _ => true, _ => null).Now);
        var without = Box_((own, high + 10), (own, high + 20), (own, high + 30)); var gone = Others.Look(mods, [without], game, _ => true, File).Gone; Assert.Equal(2, gone.Count);
        Assert.True(Others.CanComeBack(gone, id => id is mine or other)); Assert.False(Others.CanComeBack(gone, id => id == mine));      // the line needs its file
        // back in the list and in the preload table, where one of the two stands still
        var g = Parts(without, File_(Team)); g.P01.Rows[Recipe.Dbc] = PrefetchTable.With(new byte[4], new[] { high + 10, high + 20, high + 30, other }.Select(PrefetchTable.Plain).ToList()); var back = Others.Back(g, gone);
        Assert.Equal([high + 10, high + 20, mine, high + 30, other], Items.Files(back.Dbc)); Assert.Equal([high + 10, high + 20, mine, high + 30, other], PrefetchTable.Items(back.P01.Rows[Recipe.Dbc]).Select(i => i.Target)); Assert.Empty(Others.Look(mods, [back.Dbc], game, _ => true, File).Gone);
    }

    [Fact]
    public void A_whole_file_of_a_mods_that_is_gone_is_told_and_what_a_record_needs_isnt_forgotten()
    {
        var mods = Others.WithNeeds(Others.Look([], [File_(Team, Make.Thing(0x7000000011, Kind, "Vest", 0x7000000099))], Game(File_(Team))).Now, [0x7000000099]); Assert.Equal([0x7000000099UL], mods[0].Needs);
        // the model has gone meanwhile, and nobody lists it any more: the record needs it still
        var now = Others.WithNeeds(Others.Look(mods, [File_(Team, mods[0].Rec)], Game(File_(Team))).Now, []); Assert.Equal([0x7000000099UL], now[0].Needs);
        // the file isn't read: it is there and names no belt's key, or it is gone
        Assert.Empty(Others.Look(mods, [], Game(), _ => true).Gone); Assert.Equal("Vest", Names(Others.Look(mods, [], Game(), id => id != Team).Gone));
        // the belts' own carrier of the colours is in neither of two parts that are compared
        Assert.Empty(Patcher.Apart(Parts(Box([]), File_(Team)), Parts(Box([]), File_(Team)), Recipe.Cloth, Game(File_(Recipe.Cloth))).Only);
    }

    [Fact]
    public void What_comes_back_into_the_container_stands_beside_its_type_and_the_belts_beside_theirs()
    {
        // listed still, only the record is gone
        var a = Box([10, 20, 50], T(10, "A"), T(50, "Z", 0, Second)); var d = Others.Back(Parts(a, File_(Team)), [new(Recipe.Dbc, "Items", T(20, "B"), true)]).Dbc; Assert.Equal([10, 20, 50], d.Recs.Skip(1).Select(r => r.Id));
        // the other way round: the record stood in front, as mod tools put it, and comes back among its type; the belt's own mustn't keep the old places then
        ulong own = Recipe.Slots[0].Item; var was = Parts(Box([10, 30, own, 50, 60], T(20, "B"), T(10, "A"), T(30, "C"), T(own, "Ours"), T(50, "Z", 0, Second), T(60, "Y", 0, Second)), File_(Team));
        var to = Parts(Box([10, 20, 30, own, 50, 60], T(10, "A"), T(20, "B"), T(30, "C"), T(own, "Ours"), T(50, "Z", 0, Second), T(60, "Y", 0, Second)), File_(Team)); to.InOrderOf(was); Assert.Equal([10, 20, 30, own, 50, 60], to.Dbc.Recs.Skip(1).Select(r => r.Id));
        was = Parts(Box([10, own, 50], T(20, "B"), T(10, "A"), T(own, "Ours"), T(50, "Z", 0, Second)), File_(Team)); to = Parts(Box([10, 50, 20, own], T(10, "A"), T(50, "Z", 0, Second), T(20, "B"), T(own, "Ours")), File_(Team)); to.InOrderOf(was); Assert.Equal([10, 50, 20, own], to.Dbc.Recs.Skip(1).Select(r => r.Id));
    }

    [Fact]
    public void Only_what_is_there_again_afterwards_is_offered_back()
    {
        const ulong high = 0x7000000000; ModRecord item = new(Recipe.Dbc, "Items", T(20, "B"), true), line = new(Recipe.Dbc, "Items", new DatafileRecord { Id = high + 25, Name = "Gear", Bytes = new byte[13] }, true) { Like = high + 20 };
        bool Can(Parts g, ModRecord r) => Others.CanComeBack(g, [r], _ => true, x => Others.Look([r], x.Datafiles, Game(Box([10], T(10, "A"))), null, _ => "Gear").Gone);
        Assert.True(Can(Parts(Box([10], T(10, "A")), File_(Team)), item)); Assert.False(Can(Parts(Box([50], T(50, "Z", 0, Second)), File_(Team)), item));      // no other of its type is listed
        // a line needs the container's row of the preload table
        var d = Box([10], T(10, "A")); d.Recs[0] = Make.Record(Recipe.Dbc, 0x5768183B, "Items", [.. BitConverter.GetBytes(Recipe.Dbc), .. BitConverter.GetBytes(0x5768183Bu), 1, 1, 0, 0, 0, 1, 1, .. BitConverter.GetBytes(high + 20)]); var g = Parts(d, File_(Team)); Assert.False(Can(g, line));
        g.P01.Rows[Recipe.Dbc] = PrefetchTable.With(new byte[4], [PrefetchTable.Plain(high + 20)]); Assert.True(Can(g, line));
        // nor can anything come back into a file that isn't there
        Assert.False(Others.CanComeBack(g, [new(12345, "x", T(20, "B"), false)], _ => true, _ => []));
    }

    [Fact]
    public void Thousands_of_lost_items_come_back_in_no_time()
    {
        // as large as the game's container: some 60,000 records
        static uint Of(ulong id) => 0x100 + (uint)(id / 10_000); ulong[] there = [.. Enumerable.Range(1, 60_000).Select(i => (ulong)i * 10)]; var d = Box(there, [.. there.Select(i => T(i, "x", 0, Of(i)))]); var back = Enumerable.Range(1, 2_000).Select(i => new ModRecord(Recipe.Dbc, "Items", T((ulong)i * 250 + 5, "y", 0, Of((ulong)i * 250 + 5)), true)).ToList();
        var w = System.Diagnostics.Stopwatch.StartNew(); var g = Others.Back(Parts(d, File_(Team)), back); Assert.True(w.Elapsed.TotalSeconds < 6, $"{w.Elapsed}"); Assert.Equal(62_000, Items.Listed(g.Dbc).Count); Assert.True(g.Dbc.Recs.Skip(1).Zip(g.Dbc.Recs.Skip(2)).All(q => q.First.Id < q.Second.Id));
    }

    [Fact]
    public void Not_one_bit_of_the_note_may_have_changed()
    {
        var y = Others.ToFile([new(Team, "Team", T(11, "Vest", 5), false)]); Assert.NotNull(Others.FromFile(y)); for (int i = 0; i < y.Length; i++) { var z = (byte[])y.Clone(); z[i] ^= 4; Assert.Null(Others.FromFile(z)); }
    }

    [Fact]
    public void A_folder_that_a_mod_has_gone_into_since_the_files_were_made_is_noticed()
    {
        void Put(string name, string text, int hour) { string p = _t[Path.Combine("in", name)]; Directory.CreateDirectory(Path.GetDirectoryName(p)!); File.WriteAllText(p, text); File.SetLastWriteTimeUtc(p, new DateTime(2026, 12, 25, hour, 0, 0, DateTimeKind.Utc)); }
        Put("a", "old", 1); Put("b", "old", 1); string[] files = ["a", "b", "new"]; var w = new Pending(_t["in"], false, 3, [], Store.Stamps(_t["in"], files)); Assert.Empty(Store.Changed(w, files));
        // the same size, but another time; a file where none was
        Put("b", "mod", 2); Put("new", "x", 2); Assert.Equal(["b", "new"], Store.Changed(w, files)); Assert.Equal(["new"], Store.Changed(w, ["a", "new"]));
        // the note of an older version says nothing of it
        Assert.Empty(Store.Changed(new Pending(_t["in"], false, 3, []), files));
        // and it is kept from one start to the next
        var s = new Store(_t.Dir); Directory.CreateDirectory(s.ExportFolder); s.Wait(w with { Back = [5], Both = true }); var r = s.Waiting!; Assert.Equal(w.Was, r.Was); Assert.Equal([5UL], r.Back); Assert.True(r.Both);
    }
}

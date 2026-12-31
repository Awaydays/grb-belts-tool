using GrbBelts.Formats;
using Xunit;

namespace GrbBelts.Tests;

/// <summary>What the unpacked folder still lacks, though the game has it: a mod's change that was put back, belt mods that a repack brings back, a belt's own files. It has to stay known until it is seen in that
/// folder, whatever the player chooses or closes in between.</summary>
public sealed class OwedTests : IDisposable
{
    readonly Temp _t = new(); readonly Patcher _p; readonly StringWriter _said = new();
    public void Dispose() => _t.Dispose();
    public OwedTests() { foreach (var n in new[] { Patcher.P01, Patcher.R01, Patcher.DataPc }) File.WriteAllText(_t[n], "x"); _p = new Patcher(_t.Dir, _ => { }, () => [], _ => null); Directory.CreateDirectory(_t[@"Extracted\" + Patcher.P01]); }

    App Run(string typed) => new(new StringReader(typed.Replace("/", "\n")), _said, () => [], () => []) { _store = _p.Store, _patcher = _p };
    static ModRecord Mod(ulong id, ulong file = 1) => new(file, "Team", Make.Thing(id, 0x1234, $"Change{id}"), false);
    /// <summary>Files as an earlier run left them, with a note as every version has written it.</summary>
    void Waiting(bool @out = false, ulong[]? back = null, int[]? lost = null, bool belt = false)
    {
        Directory.CreateDirectory(Path.Combine(_p.Store.ExportFolder, Patcher.P01)); File.WriteAllText(Path.Combine(_p.Store.ExportFolder, Patcher.P01, "1_-_A.data"), "a"); _p.Store.Wait(new Pending(_t["Extracted"], @out, 1, lost ?? [], Back: back, Belt: belt));
    }
    void Known(params ulong[] back) => Assert.Equal(back, _p.Store.Owes.Back.SelectMany(b => b));

    [Theory]
    // this folder can't be read (there is no game here), three wrong paths, no path at all, the window closed at the question
    [InlineData("", "")]
    [InlineData("a/b/c", "elsewhere")]
    [InlineData("/", "elsewhere")]
    [InlineData("", "elsewhere")]
    public void It_stays_known_when_no_files_can_be_made(string typed, string moved)
    {
        Waiting(back: [11, 12], lost: [3, 5, 7]); _p.Store.Save(new Saved("x", null, [1, 3, 5, 7], Mods: [5])); _p.Store.Give(new Given(1, "Wolf Belt", "f")); if (moved != "") Directory.Move(_t["Extracted"], _t[moved]);
        Run(typed).ForFolder(_p, [1, 3, 5], null, moved != "");
        // slot 05 has its belt again, and 07 isn't there any more
        Known(11, 12); Assert.Equal([3], _p.Store.Owes.Lost); Assert.True(_p.Store.BeltToCome); Assert.Null(_p.Store.Waiting);
        // the same once more, from this program's own note
        Run(typed).ForFolder(_p, [1, 3, 5], null, moved != ""); Known(11, 12); Assert.Equal([3], _p.Store.Owes.Lost);
        // the belt is in its slot by now
        _p.Store.Save(new Saved("x", null, [1, 3, 5], Mods: [1, 3, 5])); Run(typed).ForFolder(_p, [1, 3, 5], null, moved != ""); Known(11, 12); Assert.Empty(_p.Store.Owes.Lost); Assert.False(_p.Store.BeltToCome);
    }

    [Fact]
    public void Files_that_are_dropped_leave_it_and_only_a_folder_that_has_all_settles_it()
    {
        Waiting(back: [11]); _p.Store.DropExport(); Known(11); Assert.Null(_p.Store.Waiting);
        Waiting(back: [12]); Known(11, 12); _p.Store.Forgo(); Known(11, 12);
        Waiting(true, [12]); Run("").Abandoned(_p, _p.Store.Waiting!); Known(11, 12);
        // the player has deleted the program's folder of files by hand
        Waiting(back: [13]); Directory.Delete(_p.Store.ExportFolder, true); Known(11, 12, 13); Assert.Null(_p.Store.Waiting);
        Waiting(back: [13]); _p.Store.Settle(); Assert.True(_p.Store.Owes.None); Assert.Null(_p.Store.Waiting); Assert.False(Directory.Exists(_p.Store.Folder));
        // a note that isn't one
        _p.Store.Create(); File.WriteAllText(Path.Combine(_p.Store.Folder, "still to come.json"), "{ \"Back\": null }"); Assert.True(_p.Store.Owes.None);
    }

    [Fact]
    public void With_the_belts_taken_out_the_records_it_needs_stay_until_the_folder_has_them()
    {
        var s = _p.Store; s.Save(new Saved("x", null, [1])); s.Remember([Mod(11), Mod(12)]); s.Owes = new Owed([[11]], [1]); s.Forget();
        Assert.Null(s.Read()); Known(11); Assert.Empty(s.Owes.Lost); Assert.Equal([11ul], s.OtherMods().Select(r => r.Rec.Id)); s.Settle(); Assert.Empty(s.OtherMods()); Assert.False(Directory.Exists(s.Folder));
        // nothing owed, or its records are gone: the notes go as before
        s.Create(); s.Save(new Saved("x", null, [1])); s.Remember([Mod(12)]); s.Owes = new Owed([[11]], []); s.Forget(); Assert.False(Directory.Exists(s.Folder));
        // with the belts in, a settled folder leaves the records: the next start compares with them
        s.Create(); s.Save(new Saved("x", null, [1])); s.Remember([Mod(11)]); s.Owes = new Owed([[11]], []); s.Settle(); Assert.Single(s.OtherMods()); Assert.True(s.Owes.None);
    }

    [Fact]
    public void What_the_player_no_longer_wants_isnt_owed_any_more()
    {
        _p.Store.Owes = new Owed([[11, 12], [13]], [2]); _p.Accept(); Assert.Empty(_p.Store.Owes.Back); Assert.Equal([2], _p.Store.Owes.Lost);
        // files that bring it are still waiting: their own note must not bring it up again, also once they go. They stay, for the belts
        Waiting(back: [11, 12], lost: [3]); _p.Accept(); Assert.Empty(_p.Store.Owes.Back); Assert.NotNull(_p.Store.Waiting); _p.Store.DropExport(); Assert.Empty(_p.Store.Owes.Back); Assert.Equal([2, 3], _p.Store.Owes.Lost);
        // one of two: the files' note keeps the other
        Waiting(back: [11, 12]); _p.Store.Owe(new Owed([[12]], [])); Assert.Equal([12ul], _p.Store.Waiting!.Back!); Known(12);
        var o = new Owed([[11, 12], [13]], []); Assert.Equal([[11], [13]], o.Of(new HashSet<ulong> { 11, 13 }).Back); Assert.Equal([[11, 12], [13], [14]], o.And([12, 14]).Back); Assert.Same(o, o.And([13]));
    }

    [Fact]
    public void One_that_cant_come_back_any_more_keeps_only_those_out_that_came_back_with_it()
    {
        List<ModRecord> a = [Mod(11), Mod(12)], b = [Mod(13)], c = [Mod(14)]; ulong[] there = [14];
        List<ModRecord> Lacks(List<ModRecord> l) => [.. l.Where(r => !there.Contains(r.Rec.Id))]; ulong[] Put(params ulong[] cant) => [.. Patcher.Missing([a, b, c], Lacks, l => !l.Any(r => cant.Contains(r.Rec.Id))).Select(r => r.Rec.Id)];
        Assert.Equal([11, 12, 13], Put()); Assert.Equal([13], Put(12)); Assert.Equal([11, 12], Put(13)); Assert.Empty(Put(11, 13)); Assert.Empty(Patcher.Missing([], Lacks, _ => true)); Assert.Empty(Patcher.Missing([a], Lacks, _ => false));
        // one that needs another of an earlier time: together they can
        Assert.Equal([11, 12, 13], Patcher.Missing([a, b], Lacks, l => l.Count == 3).Select(r => r.Rec.Id));
        // the same where a third one can't come back any more: it stays out alone, whatever order they are in
        bool Can(List<ModRecord> l) { var ids = l.Select(r => r.Rec.Id).ToList(); return !ids.Contains(15) && (!ids.Contains(13) || ids.Contains(11)); }
        Assert.Equal([11, 12, 13], Patcher.Missing([a, b, [Mod(15)]], Lacks, Can).Select(r => r.Rec.Id)); Assert.Equal([11ul, 12, 13], Patcher.Missing([b, [Mod(15)], a], Lacks, Can).Select(r => r.Rec.Id));
    }

    [Fact]
    public void With_the_belts_out_the_next_start_still_brings_it_into_the_folder()
    {
        // choice 2 put it back into the game, and the window was closed before any files were made
        string folder = _t["Extracted"]; Assert.Null(App.StillToBring(_p, State.Gone, false, folder)); _p.Store.Owes = new Owed([[11]], []);
        Assert.True(App.StillToBring(_p, State.Gone, false, folder) is { Out: true, Back: [11], Keep: true }); Assert.True(App.StillToBring(_p, State.Intact, true, folder) is { Out: false, Back: [11] });
        // not while the player hasn't said whether the belts are to come back, or a part of them is missing: choice 1 makes the files then. Nor for a folder that isn't there
        Assert.Null(App.StillToBring(_p, State.Gone, true, folder)); Assert.Null(App.StillToBring(_p, State.Partial, true, folder)); Assert.Null(App.StillToBring(_p, State.Gone, false, _t["elsewhere"]));
    }

    static Patcher.Found Looked(State state) => new(state, [], [], [], null, false, false, [], false, false, 0, [Mod(11)], true);

    [Fact]
    public void Back_with_the_belts_taken_out_is_done_at_once_and_else_with_choice_1()
    {
        // (there is no game here: what writes to it is refused)
        Assert.ThrowsAny<Exception>(() => Run("back").ModsGone(_p, Looked(State.Gone))); Assert.DoesNotContain(TextTable.ModsBackLater, _said.ToString()); Assert.False(Run("back").ModsGone(_p, Looked(State.Gone) with { Earlier = [1] })); Assert.Contains(TextTable.ModsBackLater, _said.ToString());
    }

    [Theory, InlineData(true, true), InlineData(false, true), InlineData(true, false), InlineData(false, false)]
    public void Files_with_a_change_that_was_just_declined_are_none_to_send_anyone_to(bool @out, bool can)
    {
        // Enter at the question, or the change can't come back; and the folder can't be read (there is no game here)
        var f = Looked(@out ? State.Gone : State.Intact) with { Back = can }; Waiting(@out, [11]); var a = Run("/"); Assert.False(a.ModsGone(_p, f)); a.Waiting(_p, f, null, false); string said = _said.ToString();
        Assert.DoesNotContain("The files for it from last time", said); Assert.Contains(@out ? "I couldn't read" : "Before you repack, choose 4", said); Assert.Equal(@out, _p.Store.Unclean);
        // the files are gone; those that bring the belts in are still waited for, so that the next start makes others
        Assert.Equal(@out, _p.Store.Waiting is null); Assert.False(Directory.Exists(_p.Store.ExportFolder) && Directory.EnumerateFiles(_p.Store.ExportFolder, "*", SearchOption.AllDirectories).Any()); Assert.Empty(_p.Store.Owes.Back);
        // and nobody is sent to files that aren't there yet, however often the folder can't be read
        if (!@out) { var o = new StringWriter(); new App(new StringReader(""), o, () => [], () => []) { _store = _p.Store, _patcher = _p }.Waiting(_p, f, null, false); Assert.DoesNotContain("The files for it from last time", o.ToString()); Assert.Contains("Before you repack, choose 4", o.ToString()); }
        // the same with the belts out and a change that is still to go in
        else { _p.Store.Owes = new Owed([[11]], []); var o = new StringWriter(); new App(new StringReader(""), o, () => [], () => []) { _store = _p.Store, _patcher = _p }.Waiting(_p, f, null, false); Assert.DoesNotContain("The files for it from last time", o.ToString()); Assert.Contains("I couldn't read", o.ToString()); _p.Store.Owes = new Owed([], []); }
        // without such a change they are still the ones to copy
        Waiting(@out); Run("").Waiting(_p, f, null, false); Assert.Contains("The files for it from last time", _said.ToString()); Assert.NotNull(_p.Store.Waiting);
    }

    [Fact]
    public void What_cant_go_into_the_folder_stays_noted_as_long_as_the_game_has_belts()
    {
        var s = _p.Store; _p.Stuck = true; s.Create(); s.Save(new Saved("x", null, [1])); s.Remember([Mod(11)]); s.Owes = new Owed([[11]], []); App.Dropped(_p); Known(11);
        // it is there by now; or the belts are out, and it was told
        _p.Stuck = false; App.Dropped(_p); Assert.True(s.Owes.None); s.Owes = new Owed([[11]], []); _p.Stuck = true; s.Forget(); Known(11); App.Dropped(_p); Assert.True(s.Owes.None);
    }

    [Fact]
    public void What_cant_go_into_the_unpacked_folder_is_told_by_name()
    {
        Assert.Null(Patcher.LeftOut([]));
        string few = Patcher.LeftOut([Mod(11), Mod(12), Mod(11)])!; Assert.Contains($": {Mod(11).Called}, {Mod(12).Called}. ", few); Assert.False(Note.IsQuiet(few)); Assert.Contains("before you repack", few);
        Assert.StartsWith($"I couldn't put this change of another mod into your unpacked folder: {Mod(11).Called}. ", Patcher.LeftOut([Mod(11), Mod(11)])); Assert.Contains("and 3 more", Patcher.LeftOut([.. Enumerable.Range(11, 8).Select(i => Mod((ulong)i))]));
    }
}

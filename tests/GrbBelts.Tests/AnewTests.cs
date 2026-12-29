using GrbBelts.Formats;
using Xunit;

namespace GrbBelts.Tests;

/// <summary>DataPC_patch_01 written whole in the game's order: the start-up file stays in front, a stop at any moment leaves the old file, and taking out gives that one again.</summary>
public sealed class AnewTests : IDisposable
{
    const string N = Patcher.P01; const ulong Boot = Recipe.Boot, Skin = 0x165C847E2F3;
    readonly Temp _t = new(); readonly Store _s; readonly List<string> _said = []; readonly Patcher _p; string A => _t[N];
    public AnewTests() { _s = new Store(_t.Dir); _s.Create(); _p = new Patcher(_t.Dir, _said.Add, () => [], _ => null); }
    public void Dispose() => _t.Dispose();

    static byte[] B(int n, int seed) => [.. Enumerable.Range(0, n).Select(i => (byte)(i * seed + seed))];
    static ForgeEntry E(ulong id, int n, int seed = 1) => ForgeEntry.New(id, 7, $"e{id:X}", 5, B(n, seed));
    /// <summary>As a mod tool makes it: the start-up file, a skeleton file whose clip needs it, others, the manifests.</summary>
    byte[] Fresh() { File.WriteAllBytes(A, ForgeTests.Tool(50, E(Boot, 90_000), E(Skin, 700, 3), E(4, 20_000, 5), E(0x91, 9), E(0x10, 8))); return File.ReadAllBytes(A); }
    /// <summary>The belts: the start-up file and one more changed, two new ones.</summary>
    static List<ForgeEntry> Belts(ForgeFile f, int seed = 7) => [.. f.Entries.Where(e => e.Id < 0x900 || e.Id == Skin).Select(e => e.Id is Boot or 4 ? e.With(B(e.Id == 4 ? 21_000 : 90_050, seed)) : e), E(0x901, 40_000, seed), E(0x902, 5)];

    /// <summary>As <see cref="Patcher"/> does it; null: the belts go.</summary>
    Patcher.Step Change(Func<ForgeFile, List<ForgeEntry>>? what, bool none = false, Func<ForgeFile, bool>? right = null, bool run = true)
    {
        _s.Create(); var f = ForgeFile.Open(A, FileShare.None);
        try { var step = _p.WriteWhole(f, what is null ? Clean(f) : what(f), right ?? (x => x.BootFirst), none, what is null); if (run) step.Do(); return step; } finally { f.Dispose(); }
    }
    /// <summary>The files without the belts, by their content.</summary>
    static List<ForgeEntry> Clean(ForgeFile f) => [.. f.Entries.Where(e => e.Id is not (0x901 or 0x902)).Select(e => e.Id == Boot ? e.With(B(90_000, 1)) : e.Id == 4 ? e.With(B(20_000, 5)) : e)];
    static string Told(ForgeFile f) => string.Join(" ", f.Entries.Select(e => $"{e.Id:X}:{e.Size}:{Xxh64.Hash(f.Payload(e)):X}"));
    string Now() { using var f = ForgeFile.Open(A, FileShare.Read); return Told(f); }
    string[] InFolder() => [.. Directory.EnumerateFiles(_s.Folder).Select(p => Path.GetFileName(p)).Order(StringComparer.Ordinal)];

    /// <summary>What an older version did: the belts at the end of the file, the start-up file among them.</summary>
    void AtTheEnd(byte[] was, bool clean = true)
    {
        var f = ForgeFile.Open(A, FileShare.None); var (header, end, write) = f.Tail(Belts(f), f.Length, f.Header); f.Dispose(); Append.Write(_s, A, f, f.Length, f.Header, header, end, write, () => true);
        using var made = ForgeFile.Open(A, FileShare.Read); Assert.False(made.BootFirst); Assert.True(made.InPlace);
        _s.Remember(N, new Layer(N, was.Length, Convert.ToHexString(f.Header), made.Length, Convert.ToHexString(made.Header), made.Print(was.Length), clean, made.Written));
    }

    [Fact]
    public void The_new_file_has_the_games_order_and_the_start_up_file_in_front()
    {
        Fresh(); var step = Change(f => Belts(f), true); Assert.False(step.Back);
        using var g = ForgeFile.Open(A, FileShare.Read); Assert.Equal(step.After, g.Length); Assert.Equal(0, g.Length % 0x8000); Assert.True(g.BootFirst && g.InPlace); Assert.Equal(g.Entries.Count, g.Room);
        Assert.Equal([Boot, Skin, 4, 0x91, 0x10, 0x901, 0x902], g.Entries.Select(e => e.Id)); Assert.All(g.Entries.Zip(g.Entries.Skip(1)), q => Assert.True(q.First.Offset + q.First.Size <= q.Second.Offset));
        Assert.Equal([1u, 2, 3, 4, 5, 6, 0xFFFFFFFF], g.Entries.Select(e => BitConverter.ToUInt32(e.Row, 0x1C))); Assert.Equal(B(700, 3), g.Payload(g.Find(Skin)!)); Assert.Equal(B(90_050, 7), g.Payload(g.Find(Boot)!));
        Assert.Contains(_said, l => l.Replace(Window.NoBreak, ' ').StartsWith($"Writing the new {N}")); Assert.Equal([Path.GetFileName(_s.KeptBytes), "whole.json"], InFolder());
        // it holds what the belts replaced and what stood around the files, and no more
        Assert.InRange(_s.KeptSize, 110_000, 110_000 + 0x476 + 388 * 50 + 1);
    }

    [Fact]
    public void What_other_mods_got_back_stays_when_the_belts_go()
    {
        // the file from before lacks it, so there is no way back to that one: neither from the first write nor from a later one
        void Back(int seed) { _s.Create(); var f = ForgeFile.Open(A, FileShare.None); try { _p.WriteWhole(f, [.. Belts(f, seed).Select(e => e.Id == Skin ? e.With(B(800, 2)) : e)], x => x.BootFirst, true, false, true).Do(); } finally { f.Dispose(); } }
        foreach (bool first in new[] { true, false })
        {
            Fresh(); if (!first) Change(f => Belts(f), true); Back(9); Assert.Null(_s.Remade); Assert.Equal(0, _s.KeptSize); var step = Change(null); Assert.False(step.Back); Assert.Contains($"{Skin:X}:800:", Now()); Assert.DoesNotContain("901:", Now());
        }
    }

    [Fact]
    public void Taking_out_gives_the_old_file_to_the_byte_also_after_several_changes()
    {
        var was = Fresh(); Change(f => Belts(f), true); Assert.NotEqual(was, File.ReadAllBytes(A)); Assert.True(Change(null).Back); Assert.Equal(was, File.ReadAllBytes(A)); Assert.False(Directory.Exists(_s.Folder) && InFolder().Length > 0);
        // a second and a third change: other files change too, and one of the first goes again
        _s.Create(); Change(f => Belts(f), true); Change(f => [.. Belts(f, 9).Select(e => e.Id == Skin ? e.With(B(800, 2)) : e)]); Assert.Contains($"{Skin:X}:800:", Now()); Change(f => [.. f.Entries.Where(e => e.Id != 0x901)]); Assert.DoesNotContain("901:", Now());
        Assert.True(Change(null).Back); Assert.Equal(was, File.ReadAllBytes(A)); Assert.Null(_s.Remade);
    }

    [Fact]
    public void What_an_older_version_left_is_put_in_order_and_comes_out_to_the_byte()
    {
        var was = Fresh(); string bare = Now(); AtTheEnd(was); string belts = Now(); Change(f => [.. f.Entries]); Assert.Equal(belts, Now()); using (var f = ForgeFile.Open(A, FileShare.Read)) Assert.True(f.BootFirst);
        Assert.Empty(_s.Layers()); Assert.True(Change(null).Back); Assert.Equal(was, File.ReadAllBytes(A));
        // its take-out from a file that a mod tool had rebuilt with the belts: no way back to the byte, but the right order
        _s.Create(); Fresh(); AtTheEnd(was, false); Assert.False(Change(null).Back); Assert.Equal(bare, Now()); using (var f = ForgeFile.Open(A, FileShare.Read)) Assert.True(f.BootFirst); Assert.Null(_s.Remade);
    }

    [Fact]
    public void A_file_without_belts_left_in_the_wrong_order_is_never_given_back()
    {
        // an older version took the belts out of a file that a mod tool had rebuilt with them: without belts now, and the start-up file last
        var was = Fresh(); var f = ForgeFile.Open(A, FileShare.None); var (header, end, write) = f.Tail(Clean(f), f.Length, f.Header); f.Dispose(); Append.Write(_s, A, f, f.Length, f.Header, header, end, write, () => true);
        string bare = Now(); var wrong = File.ReadAllBytes(A); using (var g = ForgeFile.Open(A, FileShare.Read)) Assert.False(g.BootFirst);
        // added and taken out by this version
        Change(x => Belts(x), true); Assert.False(Change(null).Back); Assert.Equal(bare, Now()); using (var g = ForgeFile.Open(A, FileShare.Read)) Assert.True(g.BootFirst);
        // added by an older version, which called what was there clean, and taken out by this version: not by cutting it off
        _s.Create(); File.WriteAllBytes(A, wrong); AtTheEnd(wrong); using (var g = ForgeFile.Open(A, FileShare.Read)) { Assert.NotNull(Append.Below(_s, g)); Assert.False(_p.CutsBack(g)); }
        Assert.False(Change(null).Back); using (var g = ForgeFile.Open(A, FileShare.Read)) Assert.True(g.BootFirst);
        _s.Create(); Fresh(); AtTheEnd(was); using (var g = ForgeFile.Open(A, FileShare.Read)) Assert.True(_p.CutsBack(g));
        // the other file, written at its end: the same for one whose list an older version left at the end
        _s.Create(); File.WriteAllBytes(A, wrong); AtTheEnd(wrong); using (var g = ForgeFile.Open(A, FileShare.Read)) Assert.False(_p.WriteEnd(g, Clean(g), _ => true, true, true).Back);
        _s.Create(); Fresh(); AtTheEnd(was); using (var g = ForgeFile.Open(A, FileShare.Read)) Assert.True(_p.WriteEnd(g, Clean(g), _ => true, true, true).Back);
    }

    [Fact]
    public void A_scanner_that_holds_the_kept_part_for_a_moment_doesnt_cost_the_way_back()
    {
        var was = Fresh(); Change(f => Belts(f), true); var held = File.Open(_s.KeptBytes, FileMode.Open, FileAccess.Read, FileShare.Read); var let = Task.Run(() => { Thread.Sleep(900); held.Dispose(); });
        Change(f => Belts(f, 9)); let.Wait(); Assert.NotNull(_s.Remade); Assert.True(Change(null).Back); Assert.Equal(was, File.ReadAllBytes(A));
    }

    [Fact]
    public void An_empty_file_in_the_list_is_no_reason_to_stop()
    {
        var x = Fresh(); BitConverter.TryWriteBytes(x.AsSpan(0x476 + 20 * 4), 0L); BitConverter.TryWriteBytes(x.AsSpan(0x476 + 20 * 4 + 16), 0); BitConverter.TryWriteBytes(x.AsSpan(0x476 + 20 * 50 + 192 * 4), 0); File.WriteAllBytes(A, x); Change(f => Belts(f), true); Assert.True(Change(null).Back); Assert.Equal(x, File.ReadAllBytes(A));
    }

    [Fact]
    public void The_disk_of_a_folder_is_known_before_the_folder_is_there()
    {
        // what is free changes between two questions while something else writes
        Assert.True(Patcher.OneDisk((500L << 30, 1L << 40), ((500L << 30) - 70_000, 1L << 40))); Assert.False(Patcher.OneDisk((500L << 30, 1L << 40), (300L << 30, 1L << 40))); Assert.False(Patcher.OneDisk((500L << 30, 1L << 40), (500L << 30, 2L << 40)));
        var d = Patcher.Disk(_t.Dir); Assert.True(d.Free > 0 && d.Total > d.Free); Assert.Equal(d.Total, Patcher.Disk(_t[@"not\there\yet"]).Total); Assert.Equal(d.Total, new DriveInfo(Path.GetPathRoot(_t.Dir)!).TotalSize);
    }

    [Fact]
    public void Nobody_is_told_to_add_the_belts_while_the_unpacked_folder_has_them()
    {
        foreach (bool earlier in new[] { false, true })
        {
            string? Choose(bool out_, bool asked, bool? there) => App.Verdict(State.Gone, earlier, false, false, out_, asked, there).Choose;
            foreach (var c in new[] { Choose(false, true, true), Choose(false, true, null), Choose(true, false, null) }) Assert.DoesNotContain("Choose 1", c ?? "");
            Assert.Contains("Choose 1", Choose(false, true, false)); Assert.Contains("Choose 1", Choose(false, false, null));
        }
        // files that can make the game crash come first, whatever else there is to say
        foreach (bool earlier in new[] { false, true }) foreach (bool out_ in new[] { false, true }) Assert.Equal(TextTable.FoundListMovedChoose, App.Verdict(State.Gone, earlier, true, false, out_, !out_, true).Choose); Assert.Equal(TextTable.FoundOlder, App.Verdict(State.Partial, true, true, true, false, false, null).What);
    }

    [Fact]
    public void A_start_up_file_in_front_of_those_behind_it_in_the_list_is_in_the_right_order()
    {
        bool First(params ForgeEntry[] l) { File.WriteAllBytes(_t["x"], ForgeTests.Tool(50, l)); using var f = ForgeFile.Open(_t["x"], FileShare.Read); return f.BootFirst; }
        // a mod's file numbered before it stands in front of it in the list too; a forge without it has no order to keep
        Assert.True(First(E(Boot, 9), E(Skin, 9))); Assert.True(First(E(5, 9), E(Boot, 9), E(Skin, 9))); Assert.True(First(E(5, 9), E(6, 9)));
    }

    [Fact]
    public void Once_something_else_has_written_the_file_there_is_no_way_back_to_the_byte_and_the_kept_part_goes()
    {
        Fresh(); string bare = Now(); Change(f => Belts(f), true); using (var f = ForgeFile.Open(A, FileShare.Read)) Assert.NotNull(Anew.Note(_s, f));
        File.SetLastWriteTimeUtc(A, DateTime.UtcNow.AddMinutes(1)); using (var f = ForgeFile.Open(A, FileShare.Read)) Assert.Null(Anew.Note(_s, f));
        Assert.False(Change(null).Back); Assert.Equal(bare, Now()); Assert.Equal(0, _s.KeptSize);
    }

    [Fact]
    public void A_kept_part_that_is_damaged_or_gone_is_not_put_back()
    {
        Fresh(); string bare = Now(); Change(f => Belts(f), true); var k = File.ReadAllBytes(_s.KeptBytes); k[k.Length / 2] ^= 1; File.WriteAllBytes(_s.KeptBytes, k); Assert.False(Change(null, run: false).Back); File.Delete(_s.KeptBytes);
        // more slots now: from here on there is nothing to go back to
        Change(f => Belts(f, 9)); Assert.Null(_s.Remade); _s.Create(); Assert.False(Change(null).Back); Assert.Equal(bare, Now());
    }

    sealed class Killed : Exception;

    [Fact]
    public void Until_the_new_file_is_whole_and_checked_the_old_one_stays_untouched()
    {
        var was = Fresh();
        // a kill while it is checked; the disk is full; it doesn't come out right
        Assert.Throws<Killed>(() => Change(f => Belts(f), true, _ => throw new Killed())); Assert.Equal(was, File.ReadAllBytes(A)); Assert.True(File.Exists(_s.NewPath(N))); Assert.True(_s.Clean()); Assert.False(File.Exists(_s.NewPath(N)));
        Directory.CreateDirectory(_s.NewPath(N)); Assert.Equal("WRITE", Assert.Throws<RefusalException>(() => Change(f => Belts(f), true)).Code); Assert.Equal(was, File.ReadAllBytes(A)); Directory.Delete(_s.NewPath(N));
        Assert.Equal("READBACK", Assert.Throws<RefusalException>(() => Change(f => Belts(f), true, _ => false)).Code); Assert.Equal(was, File.ReadAllBytes(A)); Assert.Null(_s.Remade); Assert.Equal(0, _s.KeptSize);
        // the same while the belts go
        _s.Create(); Change(f => Belts(f), true); var belts = File.ReadAllBytes(A); File.WriteAllBytes(_s.NewPath(N), [1, 2, 3]); _s.Clean(); Assert.Equal(belts, File.ReadAllBytes(A)); Assert.True(Change(null).Back); Assert.Equal(was, File.ReadAllBytes(A));
    }

    [Fact]
    public void A_file_that_something_else_changes_meanwhile_isnt_replaced_and_a_read_only_one_stays_so()
    {
        Fresh(); ForgeFile f; using (f = ForgeFile.Open(A, FileShare.Read)) { } File.AppendAllText(A, "x"); var other = File.ReadAllBytes(A); File.WriteAllText(_s.NewPath(N), "new"); Assert.Equal("BUSY", Assert.Throws<RefusalException>(() => _s.Swap(f)).Code); Assert.Equal(other, File.ReadAllBytes(A));
        Fresh(); File.SetAttributes(A, FileAttributes.ReadOnly); Change(f => Belts(f), true); Assert.True(File.GetAttributes(A).HasFlag(FileAttributes.ReadOnly)); Assert.Contains("901:", Now()); Assert.True(Change(null).Back); Assert.True(File.GetAttributes(A).HasFlag(FileAttributes.ReadOnly)); File.SetAttributes(A, FileAttributes.Normal);
    }

    [Fact]
    public void The_room_it_says_it_takes_is_what_it_takes()
    {
        var was = Fresh(); long Taken() => new FileInfo(A).Length + (Directory.Exists(_s.Folder) ? Directory.EnumerateFiles(_s.Folder).Where(p => !p.EndsWith(".json")).Sum(p => new FileInfo(p).Length) : 0);
        foreach (var what in new Func<ForgeFile, List<ForgeEntry>>?[] { f => Belts(f), f => Belts(f, 9), null })
        {
            _s.Create(); long before = Taken(), most = 0; var step = Change(what, true, x => { most = Taken() - before; return true; }); Assert.Equal(step.Grows, Taken() - before); Assert.InRange(most, 0, step.Most);
            Assert.True(step.Most >= step.After);       // both files at once
        }
        Assert.Equal(was, File.ReadAllBytes(A));
    }

    [Fact]
    public void Too_little_room_is_said_with_what_is_missing_and_never_rounded_in_the_players_disfavour()
    {
        Assert.Equal(["2 MB", "1 MB", "2 MB", "1.0 GB", "2.1 GB", "2.1 GB"], new[] { (2L << 20, true), (2L << 20) - 1 is var x ? (x, false) : default, ((2L << 20) - 1, true), ((1L << 30) - 5, true), ((2L << 30) + (1L << 30) / 100, true), ((long)(2.1 * (1L << 30)), false) }.Select(q => App.Size(q.Item1, q.Item2)));
        string s = TextTable.StopSpaceGame("500 MB", "2.4 GB", "2.0 GB"); Assert.Contains("needs 2.4 GB", s); Assert.Contains("only 500 MB is free", s); Assert.Contains("at least 2.0 GB more", s);
    }

    [Fact]
    public void The_unpacked_folder_stays_known_when_the_belts_have_gone()
    {
        string mods = _t["Mods"], other = _t["Other"]; _s.Save(new Saved("0.8", null, [1], mods)); Assert.Equal(mods, _s.Root); _s.Forget(); Assert.Null(_s.Read()); Assert.Equal(mods, _s.Root); _s.Root = other; Assert.Equal(other, new Store(_t.Dir).Root);
    }
}

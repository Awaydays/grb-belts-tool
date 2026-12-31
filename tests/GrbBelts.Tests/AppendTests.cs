using GrbBelts.Formats;
using Xunit;

namespace GrbBelts.Tests;

/// <summary>A forge changed at its end: what it holds then, that a stop at any moment leaves a whole forge and is undone to the byte, and that taking out gives the old file.</summary>
public sealed class AppendTests : IDisposable
{
    /// <summary>The program is gone: no undoing of its own.</summary>
    sealed class Killed : Exception;

    readonly Temp _t = new(); readonly Store _s; string A => _t["a.forge"];
    public AppendTests() { _s = new Store(_t.Dir); _s.Create(); }
    public void Dispose() => _t.Dispose();

    static ForgeEntry E(ulong id, int n, int seed = 1) => ForgeEntry.New(id, 7, "e" + id, 5, Enumerable.Range(0, n).Select(i => (byte)(i * seed + (int)id)).ToArray());
    static string Told(ForgeFile f) => string.Join(" ", f.Entries.Select(e => $"{e.Id}:{e.Size}:{Xxh64.Hash(f.Payload(e)):X}"));
    static string Told(IEnumerable<ForgeEntry> l) => string.Join(" ", l.Select(e => $"{e.Id}:{e.Length}:{Xxh64.Hash(e.Payload!):X}"));
    string Now() { using var f = ForgeFile.Open(A, FileShare.Read); return Told(f); }

    /// <summary>Writes only so much, then the program is killed.</summary>
    sealed class Short(Stream to, long most) : MemoryStream
    {
        long _n;
        public override void Write(byte[] b, int at, int n) => Write(b.AsSpan(at, n));
        public override void Write(ReadOnlySpan<byte> b) { int k = (int)Math.Min(b.Length, most - _n); to.Write(b[..k]); _n += k; if (k < b.Length) throw new Killed(); }
    }

    /// <summary>As the patcher does it.</summary>
    /// <param name="kill">after so many bytes of the new part; -1: once all is written</param>
    void Change(Func<ForgeFile, List<ForgeEntry>>? what, long? kill = null, Func<bool>? right = null)
    {
        var f = ForgeFile.Open(A, FileShare.None); var l = Append.Below(_s, f); long cut = l?.Cut ?? f.Length; var below = l is null ? f.Header : Append.Before(l, f);
        var (header, end, write) = what is null ? (below, cut, _ => { }) : f.Tail(what(f), cut, below); f.Dispose();
        Append.Write(_s, A, f, cut, below, header, end, to => { if (kill >= 0) { using var s = new Short(to, kill.Value); write(s); throw new Killed(); } write(to); }, () => kill == -1 ? throw new Killed() : right?.Invoke() ?? true);
        using var made = ForgeFile.Open(A, FileShare.Read); _s.Remember("a.forge", what is null ? null : new Layer("a.forge", cut, Convert.ToHexString(below), made.Length, Convert.ToHexString(made.Header), made.Print(cut), true, made.Written));
    }

    byte[] Fresh() { File.WriteAllBytes(A, ForgeTests.Tool(50, E(3, 100), E(4, 70_000), E(0x91, 9), E(0x10, 8))); return File.ReadAllBytes(A); }
    static List<ForgeEntry> Belts(ForgeFile f) => [f.Entries[0], f.Entries[1].With([1, 2, 3]), .. f.Entries.Skip(2).Where(e => e.Id is not (9 or 12)), E(9, 40_000)];

    [Fact]
    public void The_old_bytes_stay_where_they_are_and_the_new_list_stands_behind_them()
    {
        var was = Fresh(); Change(Belts); var now = File.ReadAllBytes(A); Assert.Equal(0, now.Length % 0x8000);
        // of the old bytes only the list's header and the directory right behind it have changed
        Assert.All(Enumerable.Range(0, was.Length).Where(i => was[i] != now[i]), i => Assert.InRange(i, 0x41A, 0x41A + Append.Head - 1));
        using (var f = ForgeFile.Open(A, FileShare.Read))
        {
            Assert.Equal([3UL, 4, 0x91, 0x10, 9], f.Entries.Select(e => e.Id)); Assert.Equal(Told([E(3, 100), E(4, 1).With([1, 2, 3]), E(0x91, 9), E(0x10, 8), E(9, 40_000)]), Told(f));
            Assert.True(f.Entries[0].Offset < was.Length); Assert.True(f.Entries[1].Offset >= was.Length); Assert.Equal([1u, 2, 3, 4, 0xFFFFFFFF], f.Entries.Select(e => BitConverter.ToUInt32(e.Row, 0x1C))); Assert.Equal([0xFFFFFFFFu, 0, 1, 2, 3], f.Entries.Select(e => BitConverter.ToUInt32(e.Row, 0x20)));
        }
        Assert.Equal(["layers.json"], Directory.EnumerateFiles(_s.Folder).Select(Path.GetFileName));
    }

    /// <summary>The files as a program finds them that takes the list's place for granted: right behind the header, whatever that points to.</summary>
    string Fixed()
    {
        var b = File.ReadAllBytes(A); long L(int o) => BitConverter.ToInt64(b, o); int d = (int)L(0x0D) + Append.Pointer, n = BitConverter.ToInt32(b, d), ix = (int)L(d + 8);
        return string.Join(" ", Enumerable.Range(0, n).Select(i => ix + 20 * i).Select(o => $"{L(o + 8)}:{BitConverter.ToInt32(b, o + 16)}:{Xxh64.Hash(b.AsSpan((int)L(o), BitConverter.ToInt32(b, o + 16))):X}"));
    }

    /// <summary>The file and its note as an older version left them: the list's directory at the end, the header turned to it, the old directory untouched; only the header noted.</summary>
    void HeaderOnly(byte[] was)
    {
        var b = File.ReadAllBytes(A); int n = BitConverter.ToInt32(b, 0x41A); long list = BitConverter.ToInt64(b, 0x446 + 8) - 0x30; Assert.Equal(b[0x446..0x476], b[(int)list..((int)list + 0x30)]);
        BitConverter.TryWriteBytes(b.AsSpan(0x41A + 0x24), list); was.AsSpan(0x446, 0x30).CopyTo(b.AsSpan(0x446)); File.WriteAllBytes(A, b);
        using var f = ForgeFile.Open(A, FileShare.Read); Assert.False(f.InPlace); _s.Remember("a.forge", new Layer("a.forge", was.Length, Convert.ToHexString(was[0x41A..0x446]), f.Length, Convert.ToHexString(f.Header[..0x2C]), f.Print(was.Length, 0x2C), true, f.Written));
    }

    [Fact]
    public void The_list_is_found_right_behind_the_header_too_where_other_programs_look_for_it()
    {
        Fresh(); Assert.Equal(Now(), Fixed()); Change(Belts); Assert.Equal(Now(), Fixed()); Assert.Contains(" 9:40000:", Fixed()); Change(f => [.. Belts(f), E(12, 50)]); Assert.Equal(Now(), Fixed()); Assert.Contains(" 12:", Fixed());
        using var g = ForgeFile.Open(A, FileShare.Read); Assert.True(g.InPlace);
    }

    [Fact]
    public void What_an_older_version_wrote_is_known_again_taken_out_to_the_byte_and_its_list_put_in_place()
    {
        var was = Fresh(); string bare = Now(); Change(Belts); HeaderOnly(was); string belts = Now(); Assert.Equal(bare, Fixed()); Assert.NotEqual(bare, belts);
        using (var f = ForgeFile.Open(A, FileShare.Read)) Assert.NotNull(Append.Below(_s, f));
        Change(null); Assert.Equal(was, File.ReadAllBytes(A));
        Change(Belts); HeaderOnly(was); long length = new FileInfo(A).Length; Change(Belts); Assert.Equal(belts, Now()); Assert.Equal(belts, Fixed()); Assert.Equal(length, new FileInfo(A).Length); Change(null); Assert.Equal(was, File.ReadAllBytes(A));
        // the same when its note is lost: the new list goes behind what is there, in its place
        Change(Belts); HeaderOnly(was); _s.Remember("a.forge", null); Change(Belts); Assert.Equal(belts, Now()); Assert.Equal(belts, Fixed()); Assert.True(new FileInfo(A).Length > length);
    }

    [Fact]
    public void A_write_that_an_older_version_didnt_finish_is_undone()
    {
        var was = Fresh(); byte[] header; long end; using (var f = ForgeFile.Open(A, FileShare.Read)) { (header, end, _) = f.Tail(Belts(f), f.Length, f.Header); var old = Convert.ToHexString(f.Header[..0x2C]); _s.Begin(new Journal("a.forge", f.HeaderAt, f.Length, f.Length, old, old, Convert.ToHexString(header[..0x2C]), f.Print(f.Length, 0x2C), null, f.Written)); }
        using (var s = File.OpenWrite(A)) { s.Position = s.Length; s.Write(new byte[500]); } Assert.True(Append.Recover(_s, _t.Dir)); Assert.Equal(was, File.ReadAllBytes(A)); Assert.Empty(_s.Begun());
    }

    [Fact]
    public void A_note_of_a_write_that_isnt_this_programs_changes_no_file()
    {
        // a note that fits these bytes and would cut them off behind the header that it says stands at this place
        static Journal Note(string name, byte[] of, long at, int head)
        {
            string h = Convert.ToHexString(of.AsSpan((int)at, head)); long cut = at + head; return new Journal(name, at, cut, cut, h, h, h, Append.Print((p, n) => of[(int)p..(int)(p + n)], at, cut, head), null, DateTime.UtcNow);
        }
        var forge = Fresh(); long list = BitConverter.ToInt64(forge, 0x0D); var no = (byte[])forge.Clone(); no[0] = (byte)'x'; string nothing = Append.Print((_, n) => new byte[n], 0, 0, 0); var good = Note("a.forge", forge, list, Append.Head);
        string game = Directory.CreateDirectory(_t["game"]).FullName, victim = _t["victim"], file = Path.Combine(game, "a.forge"); var s = new Store(game); s.Create();
        foreach (var (bytes, bad) in new[]
        {
            (forge, good with { Name = @"..\victim" }), (forge, good with { Name = victim }),                                  // another file, though a forge
            (no, Note("a.forge", no, list, Append.Head)),                                                                       // no forge
            (forge, Note("a.forge", forge, 0x20, Append.Head)), (forge, Note("a.forge", forge, list, 60)),                      // another place, another length
            (forge, new Journal("a.forge", 0, 0, 0, "", "", "", nothing, null, DateTime.UtcNow)), (forge, good with { Cut = -5, Length = -5 }), (forge, good with { Cut = 5 }), (forge, good with { At = long.MaxValue }), (forge, good with { Length = 5 }),
            (forge, good with { Base = new string('x', good.Base.Length) }), (forge, good with { Base = "00" }), (forge, good with { Time = default }),
        })
        {
            File.WriteAllBytes(victim, bytes); File.WriteAllBytes(file, bytes); File.WriteAllText(Path.Combine(s.Folder, "a.forge.undo.json"), System.Text.Json.JsonSerializer.Serialize(bad)); Assert.False(Append.Recover(s, game));
            Assert.Equal(bytes, File.ReadAllBytes(victim)); Assert.Equal(bytes, File.ReadAllBytes(file)); Assert.Empty(Directory.EnumerateFiles(s.Folder));
        }
    }

    [Fact]
    public void Where_something_that_counts_stands_behind_the_header_the_header_points_to_the_end()
    {
        // a forge whose directory stands elsewhere, and a file of it in the usual place
        var b = Fresh().ToList(); long at = b.Count; var d = b.GetRange(0x446, 0x30); b.AddRange(d); var x = b.ToArray(); BitConverter.TryWriteBytes(x.AsSpan(0x41A + 0x24), at); BitConverter.TryWriteBytes(x.AsSpan(0x476), 0x446L); BitConverter.TryWriteBytes(x.AsSpan(0x476 + 16), 0x30); File.WriteAllBytes(A, x);
        using (var f = ForgeFile.Open(A, FileShare.Read)) { Assert.True(f.InPlace); Assert.Equal(d, f.Payload(f.Entries[0])); }
        Change(Belts); using (var f = ForgeFile.Open(A, FileShare.Read)) { Assert.Equal(d, f.Payload(f.Entries[0])); Assert.Equal(5, f.Entries.Count); } Change(null); Assert.Equal(x, File.ReadAllBytes(A));
    }

    [Fact]
    public void Taking_out_gives_the_old_file_to_the_byte_and_a_second_change_takes_the_place_of_the_first()
    {
        var was = Fresh(); Change(Belts); long one = new FileInfo(A).Length; Change(f => [.. Belts(f), E(12, 50)]); Assert.Equal(one, new FileInfo(A).Length); Assert.EndsWith($"12:50:{Xxh64.Hash(E(12, 50).Payload!):X}", Now());
        Change(null); Assert.Equal(was, File.ReadAllBytes(A)); Assert.Empty(_s.Layers());
        // something else has written the file in between: the next change goes behind what is there
        Change(Belts); using (var s = File.OpenWrite(A)) { s.Position = s.Length; s.WriteByte(1); } long two = new FileInfo(A).Length; using (var f = ForgeFile.Open(A, FileShare.Read)) Assert.Null(Append.Below(_s, f)); Change(Belts); Assert.True(new FileInfo(A).Length > two);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Killed_at_any_moment_the_file_is_a_whole_forge_and_the_next_start_undoes_it_to_the_byte(bool second)
    {
        var clean = Fresh(); string bare = Now(); if (second) Change(Belts); var was = File.ReadAllBytes(A); string before = Now(); List<ForgeEntry> next(ForgeFile f) => [.. Belts(f), E(12, 50_000)];
        foreach (long kill in new long[] { 0, 1, 39_000, 41_000, 120_000, -1 })
        {
            Assert.Throws<Killed>(() => Change(next, kill)); Assert.NotEqual(was, File.ReadAllBytes(A));
            // what the game would find: the files from before, or those from before the belts, or all the new ones
            string now = Now(); if (kill == -1) Assert.Contains(" 12:", now); else Assert.Equal(second ? bare : before, now);
            Assert.True(Append.Recover(new Store(_t.Dir), _t.Dir)); Assert.Equal(was, File.ReadAllBytes(A)); Assert.False(Append.Recover(_s, _t.Dir)); Assert.DoesNotContain(Directory.EnumerateFiles(_s.Folder), f => f.Contains(".undo"));
        }
        // taking out killed halfway, and the undoing killed halfway too: it is begun again
        if (second)
        {
            Assert.Throws<Killed>(() => Change(null, 0)); Assert.Equal(bare, Now()); using (var s = File.OpenWrite(A)) { s.Position = clean.Length; s.Write(was.AsSpan(clean.Length, 100)); }
            Assert.True(Append.Recover(_s, _t.Dir)); Assert.Equal(was, File.ReadAllBytes(A));
        }
        Change(next); Assert.Contains(" 12:", Now()); Change(null); Assert.Equal(clean, File.ReadAllBytes(A));
    }

    [Fact]
    public void A_file_that_doesnt_come_out_right_or_cant_be_written_is_put_back_at_once()
    {
        var was = Fresh(); Assert.Equal("READBACK", Assert.Throws<RefusalException>(() => Change(Belts, null, () => false)).Code); Assert.Equal(was, File.ReadAllBytes(A));
        var f = ForgeFile.Open(A, FileShare.None); var (header, end, _) = f.Tail(Belts(f), f.Length, f.Header); f.Dispose();
        Assert.Equal("WRITE", Assert.Throws<RefusalException>(() => Append.Write(_s, A, f, f.Length, f.Header, header, end, to => { to.Write(new byte[9]); throw new IOException("the disk is full"); }, () => true)).Code); Assert.Equal(was, File.ReadAllBytes(A)); Assert.Empty(_s.Begun());
    }

    [Fact]
    public void An_undo_after_a_wrong_result_leaves_a_file_alone_that_something_else_has_written_meanwhile()
    {
        // a whole repack, longer or shorter than what this program wrote
        foreach (int more in new[] { 900, 300_000 })
        {
            Fresh(); var other = ForgeTests.Tool(50, E(3, 100, 3), E(4, 70_000, 3), E(0x91, 9), E(0x10, 8), E(0x20, more)); var ex = Assert.Throws<RefusalException>(() => Change(Belts, null, () => { File.WriteAllBytes(A, other); return false; }));
            Assert.Equal(("MEANWHILE", TextTable.StopMeanwhile("a.forge")), (ex.Code, ex.Problem)); Assert.Equal(other, File.ReadAllBytes(A)); Assert.Empty(_s.Begun()); Assert.False(Append.Recover(_s, _t.Dir));
        }
        // nobody is told then that nothing was changed, nor which option to choose at the next start: that one looks at both files
        RefusalException Told(params (string, Action)[] l) => Assert.Throws<RefusalException>(() => Patcher.InTurn(l, "2", _ => false)); Action meanwhile = () => throw new RefusalException("MEANWHILE", TextTable.StopMeanwhile("b"));
        Assert.Equal(TextTable.StopMeanwhile("b"), Told(("b", meanwhile)).Message); Assert.Equal(TextTable.StopMeanwhile("b"), Told(("a", () => { }), ("b", meanwhile)).Message); Assert.EndsWith(TextTable.StopOneDone("2"), Told(("a", () => { }), ("b", () => throw new RefusalException("BUSY", "x"))).Message); Assert.EndsWith(TextTable.StopNothing, Told(("b", () => throw new RefusalException("BUSY", "x"))).Message);
        // this program's own file with a few bytes changed in it since, or one that a failing disk garbles without anybody writing it: both go back
        foreach (bool touched in new[] { true, false })
        {
            var was = Fresh(); Assert.Equal("READBACK", Assert.Throws<RefusalException>(() => Change(Belts, null, () =>
            {
                var time = File.GetLastWriteTimeUtc(A); using (var s = File.OpenWrite(A)) { s.Position = touched ? s.Length - 3 : 0x41A; s.Write([9, 9]); } if (!touched) File.SetLastWriteTimeUtc(A, time); return false;
            })).Code); Assert.Equal(was, File.ReadAllBytes(A)); Assert.Empty(_s.Begun());
        }
    }

    [Fact]
    public void What_something_else_has_put_there_since_is_left_alone()
    {
        // before the write: its time or its length has changed
        Fresh(); var f = ForgeFile.Open(A, FileShare.None); var (header, end, write) = f.Tail(Belts(f), f.Length, f.Header); f.Dispose(); File.SetLastWriteTimeUtc(A, DateTime.UtcNow.AddMinutes(1)); var was = File.ReadAllBytes(A);
        Assert.Equal("BUSY", Assert.Throws<RefusalException>(() => Append.Write(_s, A, f, f.Length, f.Header, header, end, write, () => true)).Code); Assert.Equal(was, File.ReadAllBytes(A)); Assert.Empty(_s.Begun());
        // after a write cut short: another forge stands there, as long or longer, with as many files
        Assert.Throws<Killed>(() => Change(Belts, 500)); var other = ForgeTests.Tool(50, E(3, 100, 3), E(4, 70_000, 3), E(0x91, 9), E(0x10, 8), E(0x20, 900)); File.WriteAllBytes(A, other); Assert.False(Append.Recover(_s, _t.Dir)); Assert.Equal(other, File.ReadAllBytes(A)); Assert.Empty(_s.Begun());
        // the same list and header, but a file changed near the end of the old part
        int old = Fresh().Length; Assert.Throws<Killed>(() => Change(Belts, 500)); var changed = File.ReadAllBytes(A); changed[old - 2000] ^= 1; File.WriteAllBytes(A, changed); Assert.False(Append.Recover(_s, _t.Dir)); Assert.Equal(changed, File.ReadAllBytes(A));
        // a journal that isn't whole was never needed; one whose file is gone neither
        File.WriteAllText(Path.Combine(_s.Folder, "a.forge.undo.json"), "{ \"Name\": \"a.fo"); Assert.False(Append.Recover(_s, _t.Dir)); Assert.Empty(Directory.EnumerateFiles(_s.Folder)); Fresh(); Assert.Throws<Killed>(() => Change(Belts, 500)); File.Delete(A); Assert.False(Append.Recover(_s, _t.Dir));
    }

    [Fact]
    public void A_file_written_in_place_since_isnt_cut_back_and_one_undone_still_is()
    {
        var clean = Fresh(); Change(Belts); using (var f = ForgeFile.Open(A, FileShare.Read)) Assert.NotNull(Append.Below(_s, f));
        Assert.Throws<Killed>(() => Change(f => [.. Belts(f), E(12, 5)], 700)); Assert.True(Append.Recover(_s, _t.Dir)); using (var f = ForgeFile.Open(A, FileShare.Read)) Assert.NotNull(Append.Below(_s, f));
        // its own part changed by another program, with the same length and header
        using (var s = File.OpenWrite(A)) { s.Position = clean.Length + 5; s.WriteByte(9); } File.SetLastWriteTimeUtc(A, DateTime.UtcNow.AddMinutes(1)); using (var f = ForgeFile.Open(A, FileShare.Read)) Assert.Null(Append.Below(_s, f));
    }

    [Fact]
    public void Without_the_copy_of_the_old_end_the_part_below_it_is_what_stays()
    {
        var clean = Fresh(); Change(Belts); Assert.Throws<Killed>(() => Change(f => [.. Belts(f), E(12, 5)], 700)); File.WriteAllText(_s.TailPath("a.forge"), "damaged"); Assert.True(Append.Recover(_s, _t.Dir)); Assert.Equal(clean, File.ReadAllBytes(A));
    }

    [Fact]
    public void A_read_only_file_is_changed_and_stays_read_only_and_a_hard_link_is_refused()
    {
        Fresh(); File.SetAttributes(A, FileAttributes.ReadOnly); Change(Belts); Assert.True(File.GetAttributes(A).HasFlag(FileAttributes.ReadOnly)); Assert.Throws<Killed>(() => Change(f => [.. Belts(f), E(12, 5)], 700)); Assert.True(Append.Recover(_s, _t.Dir)); File.SetAttributes(A, FileAttributes.Normal);
        var was = Fresh(); _s.Remember("a.forge", null); Temp.Link("/H", _t["copy"], A);
        using (var f = ForgeFile.Open(A, FileShare.Read)) Assert.Equal("LINK", Assert.Throws<RefusalException>(() => Append.NoHardLink(f)).Code);
        Assert.Equal("LINK", Assert.Throws<RefusalException>(() => Change(Belts)).Code); Assert.Equal(was, File.ReadAllBytes(_t["copy"]));
    }

    [Fact]
    public void The_room_needed_is_the_most_that_is_taken_at_any_moment()
    {
        const long over = 64L << 20; static (long, long) End(long old, long cut, long now) => (now - old, old - cut + Math.Max(0, now - old));
        Assert.Equal(200 + over, Patcher.Needed([End(50_000, 50_000, 50_200)])); Assert.Equal(203 + over, Patcher.Needed([End(4_000, 4_000, 4_003), End(50_000, 50_000, 50_200)]));
        // its own part of 200 written over by one of 210; and cut off
        Assert.Equal(210 + over, Patcher.Needed([End(50_200, 50_000, 50_210)])); Assert.Equal(200 + over, Patcher.Needed([End(50_200, 50_000, 50_000)]));
        // the big one grows by 200 for good, then the other is there twice for a while
        Assert.Equal(4_300 + over, Patcher.Needed([(200, 200), (150, 4_100)])); Assert.Equal(4_100 + over, Patcher.Needed([(150, 4_100), (200, 200)]));
    }
}

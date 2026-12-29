using System.Security.Cryptography;

namespace GrbBelts;

/// <summary>A stretch of a forge as it was before the belts: a file of it, by its ID, whose bytes the forge of today still has; or, with the ID 0, the next so many bytes of the kept
/// file.</summary>
internal sealed record Piece(ulong Id, long Size);

/// <summary>A forge this program has written whole, as it left it, and what it takes to put the one from before the belts together again. While the file still has this length, list, end
/// and time, nothing else has written it.</summary>
/// <param name="Kept">the SHA-256 of the kept file</param>
internal sealed record Remade(string Name, long Length, string Header, string Print, DateTime Time, string Kept, Piece[] Pieces);

/// <summary>DataPC_patch_01 is written whole, in the game's own order, beside the old one, which stays untouched until the new one has been read back. Its first file, the start-up file
/// (<see cref="Recipe.Boot"/>), holds a table that others need, and the game asks for some of those in the same moment: with that file at the end, the game can read an
/// animation before the table is there, and crash at every start.</summary>
internal static class Anew
{
    /// <summary>Bytes of a forge, or of the kept file when there is no forge.</summary>
    internal sealed record Stretch(ulong Id, long Size, ForgeFile? From, long At);

    static string List(ForgeFile f) => Convert.ToHexString(f.Header);

    /// <summary>This program's note of the forge, when nothing else has written it since.</summary>
    public static Remade? Note(Store store, ForgeFile f) =>
        store.Remade is { } w && w.Name == f.FileName && w.Length == f.Length && w.Time == f.Written && w.Header == List(f) && w.Print == f.Print(f.Length)
        && w.Pieces.All(p => p.Id == 0 || f.Find(p.Id)?.Size == p.Size) ? w : null;

    /// <summary>The forge from before the belts, stretch by stretch: by the note of an earlier run; else what stands below this program's part (an older version put one at the end), or the
    /// forge as it is.</summary>
    public static List<Stretch> Before(ForgeFile f, Remade? note, Layer? layer)
    {
        var l = new List<Stretch>(); long at = 0;
        if (note is not null)
        {
            foreach (var p in note.Pieces) if (p.Id != 0) l.Add(new(p.Id, p.Size, f, f.Find(p.Id)!.Offset)); else { l.Add(new(0, p.Size, null, at)); at += p.Size; }
            return l;
        }
        var was = layer is null ? f : f.Under(layer);
        foreach (var e in was.Entries.Where(e => e.Size > 0).OrderBy(e => e.Offset))
        {
            if (e.Offset > at) { l.Add(new(0, e.Offset - at, was, at)); at = e.Offset; }
            if (e.Offset < at) continue;        // two files share these bytes; what isn't in the first comes with what follows
            l.Add(new(f.Find(e.Id)?.Offset == e.Offset ? e.Id : 0, e.Size, was, at)); at += e.Size;
        }
        if (was.Length > at) l.Add(new(0, was.Length - at, was, at));
        return l;
    }

    /// <summary>The same, once <paramref name="entries"/> stand in the forge: what they don't have any more has to be kept.</summary>
    public static List<Stretch> Kept(List<Stretch> before, IReadOnlyList<ForgeEntry> entries)
    {
        var stay = entries.Where(e => e.Payload is null).Select(e => e.Id).ToHashSet();
        return [.. before.Select(s => stay.Contains(s.Id) ? s : s with { Id = 0 })];
    }

    static void Copy(Stretch s, FileStream? kept, Stream to)
    {
        if (s.From is { } f) { f.Copy(s.At, s.Size, to); return; }
        var b = new byte[1 << 20]; kept!.Position = s.At;
        for (long left = s.Size; left > 0;) { int n = (int)Math.Min(left, b.Length); kept.ReadExactly(b, 0, n); to.Write(b, 0, n); left -= n; }
    }

    static FileStream? OpenKept(Store store, IEnumerable<Stretch> l) => l.Any(s => s.From is null) ? new FileStream(store.KeptBytes, FileMode.Open, FileAccess.Read, FileShare.Read) : null;

    /// <summary>These stretches written one after the other to <paramref name="path"/>, and read back.</summary>
    /// <returns>the SHA-256 of what was written; null when it doesn't read back the same</returns>
    public static string? Put(Store store, string path, IReadOnlyList<Stretch> l) { using var kept = OpenKept(store, l); return Put(path, s => { foreach (var x in l) Copy(x, kept, s); }); }

    /// <summary>A new file, read back once it is on the disk. It goes with the window as long as it has this name (<see cref="HalfDone"/>).</summary>
    public static string? Put(string path, Action<Stream> write)
    {
        using var sha = SHA256.Create();
        using (var s = HalfDone.Create(path))
        {
            using (var c = new CryptoStream(s, sha, CryptoStreamMode.Write, true)) write(c);
            s.Flush(true);
        }
        string sum = Convert.ToHexStringLower(sha.Hash!); return Store.Sha256(path) == sum ? sum : null;
    }

    /// <summary>The kept file is the one the note was written with.</summary>
    public static bool Holds(Store store, Remade note)
    {
        if (note.Pieces.All(p => p.Id != 0)) return true;
        try { return File.Exists(store.KeptBytes) && Store.Sha256(store.KeptBytes) == note.Kept; } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>The note for a forge that has just been put in its place.</summary>
    /// <param name="kept">the SHA-256 of what was kept</param>
    public static Remade Noted(ForgeFile made, IEnumerable<Stretch> before, string kept)
    {
        var l = new List<Piece>(); foreach (var s in before) if (s.Id == 0 && l.Count > 0 && l[^1].Id == 0) l[^1] = new(0, l[^1].Size + s.Size); else l.Add(new(s.Id, s.Size));
        return new(made.FileName, made.Length, List(made), made.Print(made.Length), made.Written, kept, [.. l]);
    }
}

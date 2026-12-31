using System.Runtime.InteropServices;
using System.Security.Cryptography;
using GrbBelts.Formats;
using Microsoft.Win32.SafeHandles;

namespace GrbBelts;

/// <summary>A forge this program has added to, as it left it: up to <paramref name="Cut"/> the bytes from before, in front of which stood <paramref name="Before"/>; then its
/// own part. While the file is still <paramref name="Length"/> bytes long with the header <paramref name="After"/> and was last written at <paramref name="Time"/>, nothing else
/// has written it, so its part can be cut off or replaced. <paramref name="Clean"/>: what lies below holds nothing of the belts.</summary>
internal sealed record Layer(string Name, long Cut, string Before, long Length, string After, string Print, bool Clean, DateTime Time);

/// <summary>What it takes to undo a write that was cut short. <paramref name="Header"/>: the list header of the file as it was; <paramref name="Base"/>: the one of the bytes
/// below the cut; <paramref name="After"/>: the one being written. <paramref name="Tail"/>: the SHA-256 of the copy of what stood behind the cut, null when nothing did. <paramref name="Time"/>: when
/// the file was last written before.</summary>
internal sealed record Journal(string Name, long At, long Cut, long Length, string Header, string Base, string After, string Print, string? Tail, DateTime Time);

/// <summary>A forge changed at its end instead of written anew. The new files and a whole new list of files go behind the old end; then what stands in front, 92 bytes, is
/// turned to them: the header of the list, and right behind it the list's first directory, which says where its tables are. The game finds the directory by the header; other
/// programs take it for granted that it stands there, as in every forge of the game's and of mod tools: with the directory at the end,
/// a program that adds preload keys for mods would go on writing them into the old list. So at every moment the file is a whole forge: the old one, the one from before
/// the belts, or the new one. What is written over or cut off lies in a journal on the disk before the first byte changes, and a run cut short is undone at the next start.</summary>
internal static class Append
{
    /// <summary>The header alone, all that an older version changed and noted; and with the directory behind it.</summary>
    public const int Pointer = 0x2C, Head = Pointer + 0x30;

    /// <summary>Tells one content from another without reading it all: what stands in front, the list of files there with the hash of each, and the last bytes.</summary>
    /// <param name="head">the bytes in front that a write changes: they are left out</param>
    public static string Print(Func<long, long, byte[]> read, long at, long cut, int head)
    {
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256); long list = Math.Min(cut, at + head + (4L << 20)), last = Math.Max(at + head, cut - (1L << 20));
        h.AppendData(read(0, at)); h.AppendData(read(at + head, list - at - head)); h.AppendData(read(last, cut - last));
        return Convert.ToHexStringLower(h.GetHashAndReset());
    }

    /// <summary>The part of this forge that is from before this program's, when nothing else has written the file since.</summary>
    public static Layer? Below(Store store, ForgeFile f) =>
        store.Layers().FirstOrDefault(l => l.Name == f.FileName) is { } l && l.Length == f.Length && l.Time == f.Written && Convert.ToHexString(f.Header).StartsWith(l.After, StringComparison.Ordinal) && f.Print(l.Cut, l.After.Length / 2) == l.Print ? l : null;

    /// <summary>What stood in front before this program's part came. A version that noted only the header has left the directory behind it as it was.</summary>
    public static byte[] Before(Layer l, ForgeFile f) => [.. Convert.FromHexString(l.Before), .. f.Header.Skip(l.Before.Length / 2)];

    static FileStream Open(string path, string name)
    {
        for (int tries = 1; ; tries++)
            try { return new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None, 0); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (tries == 5) throw ex is UnauthorizedAccessException ? Store.Locked(ex) : new RefusalException("BUSY", TextTable.StopBusy(name), ex.Message);
                Thread.Sleep(500);      // a virus scanner may still be at it
            }
    }

    static byte[] Read(FileStream s, long at, long n) { var b = new byte[n]; s.Position = at; s.ReadExactly(b); return b; }
    static void Put(FileStream s, long at, byte[] b) { s.Position = at; s.Write(b); s.Flush(true); }

    /// <summary>Everything behind <paramref name="cut"/> replaced by what <paramref name="tail"/> writes, up to <paramref name="end"/>; then <paramref name="after"/> in front:
    /// the header and the directory, written at once.</summary>
    /// <param name="was">the forge as it was read, closed by now</param>
    /// <param name="below">what stands in front for the bytes below the cut</param>
    /// <param name="right">looks at the finished file; false undoes it</param>
    public static void Write(Store store, string path, ForgeFile was, long cut, byte[] below, byte[] after, long end, Action<Stream> tail, Func<bool> right)
    {
        string name = was.FileName; Directory.CreateDirectory(store.Folder); var a = File.GetAttributes(path); bool only = a.HasFlag(FileAttributes.ReadOnly); if (only) File.SetAttributes(path, a & ~FileAttributes.ReadOnly);
        try
        {
            string? copy = null; Journal j; DateTime mine;
            using (var s = Open(path, name))
            {
                if (s.Length != was.Length || File.GetLastWriteTimeUtc(path) != was.Written || !Read(s, was.HeaderAt, was.Header.Length).AsSpan().SequenceEqual(was.Header))
                    throw new RefusalException("BUSY", TextTable.StopBusyChanged(name));
                if (Links(s.SafeFileHandle) > 1) throw Linked(name);
                if (was.Length > cut)
                {
                    using var t = new FileStream(store.TailPath(name), FileMode.Create, FileAccess.Write, FileShare.None, 0); using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    for (long at = cut; at < was.Length; at += 1 << 24) { var b = Read(s, at, Math.Min(1 << 24, was.Length - at)); h.AppendData(b); t.Write(b); }
                    t.Flush(true); copy = Convert.ToHexStringLower(h.GetHashAndReset());
                }
                store.Begin(j = new Journal(name, was.HeaderAt, cut, was.Length, Convert.ToHexString(was.Header), Convert.ToHexString(below), Convert.ToHexString(after), Print((at, n) => Read(s, at, n), was.HeaderAt, cut, was.Header.Length), copy, was.Written));
                try
                {
                    if (was.Length > cut) Put(s, was.HeaderAt, below);      // what lies behind the cut counts for nothing from here on
                    if (end > s.Length) s.SetLength(end);                   // a full disk says so now
                    s.Position = cut; tail(s); s.SetLength(end); s.Flush(true);
                    Put(s, was.HeaderAt, after);
                    File.SetLastWriteTimeUtc(s.SafeFileHandle, DateTime.UtcNow); mine = File.GetLastWriteTimeUtc(s.SafeFileHandle);      // (set, so that closing the file doesn't change it any more)
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Undo(s, store, j); store.End(name); throw new RefusalException("WRITE", TextTable.StopWrite(name), ex.Message); }
            }
            if (!right())
            {
                // still as it was left, whatever a failing disk gives back of it; or changed since, but this program's all the same. A forge that something else has written has nothing to undo
                bool still; using (var s = Open(path, name)) if (still = s.Length == end && File.GetLastWriteTimeUtc(s.SafeFileHandle) == mine || Fits(s, j)) Undo(s, store, j);
                store.End(name); throw still ? new RefusalException("READBACK", TextTable.StopReadback(name)) : new RefusalException("MEANWHILE", TextTable.StopMeanwhile(name), "written by something else before it was read back");
            }
            store.End(name);
        }
        finally { if (only) File.SetAttributes(path, a); }
    }

    /// <summary>The file as it was: its bytes behind the cut, its length, its header; in that order, so that it is a whole forge at every moment here too.</summary>
    static void Undo(FileStream s, Store store, Journal j)
    {
        if (j.Tail is not null)
        {
            Put(s, j.At, Convert.FromHexString(j.Base));
            using var t = File.OpenRead(store.TailPath(j.Name)); s.Position = j.Cut; t.CopyTo(s, 1 << 24); s.SetLength(j.Length); s.Flush(true);
            Put(s, j.At, Convert.FromHexString(j.Header));
        }
        else { Put(s, j.At, Convert.FromHexString(j.Header)); s.SetLength(j.Length); s.Flush(true); }
        File.SetLastWriteTimeUtc(s.SafeFileHandle, j.Time);     // it is the file from before again, for Below too
    }

    /// <summary>The file is still the one the journal is about: what stands below the cut, and one of the three headers in front. Another forge is none of this program's to undo.</summary>
    static bool Fits(FileStream s, Journal j)
    {
        int head = j.Header.Length / 2;     // (an older version noted fewer)
        // a note that isn't this program's could name any file, or fit every one: it has to be a forge, whose list header stands where the note says, below the cut
        return s.Length >= j.Cut && head is Pointer or Head && j.At >= 0x15 && j.Cut >= head && j.At <= j.Cut - head && Read(s, 0, 0x15) is var top && top.AsSpan(0, 9).SequenceEqual("scimitar\0"u8) && BitConverter.ToInt64(top, 0x0D) == j.At
            && Convert.ToHexString(Read(s, j.At, head)) is var now && (now == j.Header || now == j.Base || now == j.After) && Print((at, n) => Read(s, at, n), j.At, j.Cut, head) == j.Print;
    }

    /// <summary>The writes that an earlier run began and didn't finish, undone. True when there was one. A file that something else has replaced since is left alone.</summary>
    public static bool Recover(Store store, string game)
    {
        bool any = false;
        foreach (var j in store.Begun())
        {
            string path = Path.Combine(game, j.Name);
            if (File.Exists(path))
            {
                var a = File.GetAttributes(path); bool only = a.HasFlag(FileAttributes.ReadOnly); if (only) File.SetAttributes(path, a & ~FileAttributes.ReadOnly);
                try
                {
                    using var s = Open(path, j.Name);
                    if (Fits(s, j))
                    {
                        if (j.Tail is not null && !(File.Exists(store.TailPath(j.Name)) && Store.Sha256(store.TailPath(j.Name)) == j.Tail))
                        {
                            // the copy is gone or damaged: the part below the cut is still a whole forge
                            Put(s, j.At, Convert.FromHexString(j.Base)); s.SetLength(j.Cut); s.Flush(true);
                        }
                        else Undo(s, store, j);
                        any = true;
                    }
                }
                finally { if (only) File.SetAttributes(path, a); }
            }
            store.End(j.Name);
        }
        return any;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct FileInformation { public uint Attributes; public long Created, Read, Written; public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow; }
    [DllImport("kernel32", SetLastError = true)] static extern int GetFileInformationByHandle(SafeFileHandle file, out FileInformation information);
    static RefusalException Linked(string name) => new("LINK", TextTable.StopLinkFile(name));
    /// <summary>Refuses a file that has another name somewhere: what lies there would change too.</summary>
    public static void NoHardLink(ForgeFile f) { if (Links(f.Handle) > 1) throw Linked(f.FileName); }
    /// <summary>What tells one file on this PC from another, whatever name it is reached by; null when it can't be asked.</summary>
    public static (uint, uint, uint)? Identity(SafeFileHandle h) => OperatingSystem.IsWindows() && GetFileInformationByHandle(h, out var i) != 0 ? (i.Volume, i.IndexHigh, i.IndexLow) : null;
    static uint Links(SafeFileHandle h) => OperatingSystem.IsWindows() && GetFileInformationByHandle(h, out var i) != 0 ? i.Links : 1;
}

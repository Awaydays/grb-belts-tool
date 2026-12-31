using System.Buffers.Binary;
using System.Text;
using GrbBelts.Formats;
using Microsoft.Win32.SafeHandles;

namespace GrbBelts;

/// <summary>One entry of a forge: where its payload is and its name row (192 bytes) as found.</summary>
internal sealed class ForgeEntry
{
    public ulong Id;
    public long Offset;
    public uint Size;
    public byte[] Row = [];
    /// <summary>The bytes to write in place of the file's (an entry replaced or added).</summary>
    public byte[]? Payload;
    /// <summary>The file its payload is, where the forge is a mod tool's unpacked folder.</summary>
    public string? File;
    /// <summary>The files for the same ID there that don't count, because this one has the lower number.</summary>
    public List<string> Beaten = [];

    public uint Type => BinaryPrimitives.ReadUInt32LittleEndian(Row.AsSpan(0x10));
    public uint Time => BinaryPrimitives.ReadUInt32LittleEndian(Row.AsSpan(0x28));
    public string Name { get { int z = Row.AsSpan(0x2C, 128).IndexOf((byte)0); return Encoding.ASCII.GetString(Row, 0x2C, z < 0 ? 128 : z); } }
    public long Length => Payload?.LongLength ?? Size;

    /// <summary>This entry with other bytes: its size and its content hash (+0x04) set, the rest of its row kept.</summary>
    public ForgeEntry With(byte[] payload)
    {
        var row = (byte[])Row.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(row, (uint)payload.Length);
        BinaryPrimitives.WriteUInt64LittleEndian(row.AsSpan(4), Xxh64.StoredForm(Xxh64.Hash(payload)));
        return new ForgeEntry { Id = Id, Row = row, Payload = payload };
    }

    /// <summary>A new entry in the form of the game's own rows.</summary>
    public static ForgeEntry New(ulong id, uint type, string name, uint time, byte[] payload)
    {
        if (name.Length is 0 or > 127 || !DatafileCodec.IsPrintableAscii(name)) throw new InvalidDataException($"entry name '{name}'");
        var row = new byte[192];
        BinaryPrimitives.WriteUInt32LittleEndian(row.AsSpan(0x10), type);
        BinaryPrimitives.WriteUInt32LittleEndian(row.AsSpan(0x28), time);
        Encoding.ASCII.GetBytes(name, row.AsSpan(0x2C));
        BinaryPrimitives.WriteUInt32LittleEndian(row.AsSpan(0xAC), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(row.AsSpan(0xB8), 4);
        return new ForgeEntry { Id = id, Row = row }.With(payload);
    }
}

/// <summary>A forge read whole from its directories, in the game's own layout or a mod tool's, or with a part of this program's at its end; and what goes there
/// (<see cref="Append"/>). The name rows are kept as found.</summary>
internal sealed class ForgeFile : IDisposable
{
    public const ulong MetaId = 0x10, PrefetchId = 0x91;
    /// <summary>One directory of the game's holds fewer entries than this; more is a form this program doesn't write.</summary>
    public const int MaxEntries = 5000;
    /// <summary>For entries, a few at the same time: mods' files reach hundreds of MB each and are held in memory whole. What stops one is thrown as it is.</summary>
    public static void Each<T>(IEnumerable<T> l, Action<T> run)
    {
        try { Parallel.ForEach(l, new ParallelOptions { MaxDegreeOfParallelism = 4 }, run); }
        catch (AggregateException ex) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(ex.InnerExceptions.FirstOrDefault(x => x is RefusalException) ?? ex.InnerExceptions[0]); }
    }

    public string Path = "";
    public long Length;
    /// <summary>When the file was last written, as it was opened.</summary>
    public DateTime Written;
    /// <summary>The header that says where the list of files is, with the place right behind it, where the list's first directory belongs; and where it stands itself.</summary>
    public byte[] Header = []; public long HeaderAt;
    /// <summary>Nothing that counts stands right behind the header but the first directory, so a new one can go there.</summary>
    bool _room; long _first;
    /// <summary>The rows the first directory has room for: as many as there are files in the game's own forges and this program's, 5,000 in one a mod tool has rebuilt.</summary>
    public long Room { get; private set; }
    /// <summary>The list begins where every program looks for it, or can't.</summary>
    public bool InPlace => !_room || _first == HeaderAt + Append.Pointer;
    public List<ForgeEntry> Entries = [];
    byte[] _template = [];
    int _directories;       // those that hold files: the game's second one is empty
    SafeFileHandle? _h;
    (long Length, long At, byte[] Header)? _under;
    Dictionary<ulong, ForgeEntry>? _byId;

    /// <summary>The start-up file stands in front of every file behind it in the list, as in the game's own forge: the game reads it first then (<see cref="Anew"/>).</summary>
    public bool BootFirst => Find(Recipe.Boot) is not { File: null } b || Entries.SkipWhile(e => e != b).All(e => e.Size == 0 || e.Offset >= b.Offset);

    public string FileName => System.IO.Path.GetFileName(Path);
    /// <summary>An unpacked folder's: two files for one ID with the same number and other contents, so that nobody can tell which of them a mod tool takes; the first counts here.</summary>
    public List<(ulong Id, string First, string Second)> Pairs = [];
    public ForgeEntry? Find(ulong id) => (_byId ??= Entries.ToDictionary(e => e.Id)).GetValueOrDefault(id);
    RefusalException Odd(string why) => new("FORGE", TextTable.StopOddForge(FileName), Told(why), TextTable.StopNothing);

    string _header = ""; readonly List<string> _chain = [];
    /// <summary>A reason for details.txt, with the file and what its header and each of its directories say, as far as they were read.</summary>
    string Told(string why) => $"{FileName}: {why} ({string.Join("; ", [$"{Length} bytes", .. _header == "" ? [] : new[] { _header }, .. _chain])})";

    public SafeFileHandle Handle => _h!;
    public void Dispose() => _h?.Dispose();

    /// <summary><paramref name="share"/>: None for a forge that will be written, so nothing else has it open and nothing opens it meanwhile.</summary>
    public static ForgeFile Open(string path, FileShare share)
    {
        var f = new ForgeFile { Path = path };
        if (!File.Exists(path)) throw new RefusalException("FORGE", TextTable.StopNoForge(f.FileName), path);
        try { f._h = File.OpenHandle(path, FileMode.Open, FileAccess.Read, share); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { throw new RefusalException("BUSY", TextTable.StopBusy(f.FileName), ex.Message); }
        try { f.Read(); return f; }
        catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException or OverflowException)
        { f.Dispose(); throw f.Odd(ex.Message); }
        catch { f.Dispose(); throw; }
    }

    /// <summary>The forge that this one was before this program put its part <paramref name="l"/> at the end, read through this one's handle.</summary>
    public ForgeFile Under(Layer l) { var f = new ForgeFile { Path = Path, _h = _h, _under = (l.Cut, HeaderAt, Append.Before(l, this)) }; f.Read(); return f; }

    byte[] At(long at, long n)
    {
        var b = Raw(at, n);
        if (_under is { } u) for (long i = Math.Max(at, u.At); i < Math.Min(at + n, u.At + u.Header.Length); i++) b[i - at] = u.Header[i - u.At];
        return b;
    }

    byte[] Raw(long at, long n)
    {
        if (at < 0 || n < 0 || n > int.MaxValue || at > Length - n) throw new InvalidDataException($"{n} bytes at 0x{at:X} lie outside the file");
        var b = new byte[n];
        for (int got = 0; got < b.Length;)
        {
            int k = RandomAccess.Read(_h!, b.AsSpan(got), at + got);
            if (k == 0) throw new EndOfStreamException($"the file ends at 0x{at + got:X}");
            got += k;
        }
        return b;
    }

    /// <summary>The whole file copied, read through the handle that keeps others out; its SHA-256.</summary>
    public string CopyTo(Stream to)
    {
        using var h = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        for (long at = 0; at < Length; at += 1 << 24) { var b = At(at, Math.Min(1 << 24, Length - at)); h.AppendData(b); to.Write(b); }
        return Convert.ToHexStringLower(h.GetHashAndReset());
    }

    /// <summary>These bytes of it copied, a few at a time.</summary>
    public void Copy(long at, long size, Stream to) { for (long end = at + size; at < end; at += 1 << 24) to.Write(At(at, Math.Min(1 << 24, end - at))); }

    void Read()
    {
        Length = _under?.Length ?? RandomAccess.GetLength(_h!);
        var h = At(0, 0x40);
        if (!h.AsSpan(0, 9).SequenceEqual("scimitar\0"u8)) throw new InvalidDataException("it isn't a forge");
        if (BinaryPrimitives.ReadUInt32LittleEndian(h.AsSpan(9)) != 27) throw new InvalidDataException($"container version {BinaryPrimitives.ReadUInt32LittleEndian(h.AsSpan(9))}, not 27");
        HeaderAt = BinaryPrimitives.ReadInt64LittleEndian(h.AsSpan(0x0D)); Header = At(HeaderAt, HeaderAt <= Length - Append.Head ? Append.Head : Append.Pointer); Written = File.GetLastWriteTimeUtc(Path);
        long at = _first = BinaryPrimitives.ReadInt64LittleEndian(Header.AsSpan(0x24));
        uint said = BinaryPrimitives.ReadUInt32LittleEndian(Header), again = BinaryPrimitives.ReadUInt32LittleEndian(Header.AsSpan(0x1C));
        _header = $"its header says {said} and {again} entries in {BinaryPrimitives.ReadUInt32LittleEndian(Header.AsSpan(0x20))} directories";
        var seen = new HashSet<long>(); var ids = new HashSet<ulong>(); _room = Header.Length == Append.Head;
        void Counts(long from, long size) => _room &= size == 0 || from + size <= HeaderAt + Append.Pointer || from >= HeaderAt + Append.Head;
        while (at != -1)
        {
            if (!seen.Add(at)) throw new InvalidDataException("its directories loop");
            var d = At(at, 0x30);
            uint n = BinaryPrimitives.ReadUInt32LittleEndian(d), first = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(0x18)), last = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(0x1C));
            long slots = (long)last - first + 1; _chain.Add($"directory {seen.Count} at 0x{at:X}: {n} entries in {slots} rows ({first} to {last})");
            if (slots < 0 || slots > 1_000_000 || n > slots) throw new InvalidDataException($"a directory of {n} entries in {slots} slots");
            if (n > 0) _directories++; if (seen.Count == 1) Room = slots;
            long index = BinaryPrimitives.ReadInt64LittleEndian(d.AsSpan(8)), names = BinaryPrimitives.ReadInt64LittleEndian(d.AsSpan(0x20));
            var ix = At(index, 20L * n); var nm = At(names, 192L * n);
            if (at != HeaderAt + Append.Pointer) Counts(at, 0x30); Counts(index, 20 * slots); Counts(names, 192 * slots); Counts(BinaryPrimitives.ReadInt64LittleEndian(d.AsSpan(0x28)), 1 + 176 * slots);
            for (int i = 0; i < n; i++)
            {
                var e = new ForgeEntry
                {
                    Offset = BinaryPrimitives.ReadInt64LittleEndian(ix.AsSpan(20 * i)), Id = BinaryPrimitives.ReadUInt64LittleEndian(ix.AsSpan(20 * i + 8)),
                    Size = BinaryPrimitives.ReadUInt32LittleEndian(ix.AsSpan(20 * i + 16)), Row = nm.AsSpan(192 * i, 192).ToArray(),
                };
                if (e.Offset < 0 || e.Offset > Length - e.Size) throw new InvalidDataException($"entry {Entries.Count} lies outside the file");
                if (e.Size > Array.MaxLength) throw new InvalidDataException($"the entry '{e.Name}' is {e.Size >> 20} MB; more than 2 GB in one is a form this program doesn't write");
                if (!ids.Add(e.Id)) throw new InvalidDataException($"two entries have the ID 0x{e.Id:X}");
                Entries.Add(e); Counts(e.Offset, e.Size);
            }
            if (seen.Count == 1 && slots > 0)
            {
                var raw = At(BinaryPrimitives.ReadInt64LittleEndian(d.AsSpan(0x28)), 1 + 176 * slots);
                int end = raw.Length; while (end > 4 && raw[end - 1] == 0) end--;
                _template = raw[4..end];
            }
            at = BinaryPrimitives.ReadInt64LittleEndian(d.AsSpan(0x10));
        }
        string why = $"its header says {said} entries, its directories hold {Entries.Count}";
        // A mod tool's versions before 1.3.7 count the files of the folder they pack before they leave out those whose ID they have already. Refused like any other wrong count, but the player can mend it.
        if (said > Entries.Count && again == said) throw new RefusalException("FORGE", TextTable.StopCounted(FileName), Told(why), TextTable.StopNothing);
        if (Entries.Count != said) throw new InvalidDataException(why);
    }

    public byte[] Payload(ForgeEntry e) => e.Payload ?? (e.File is { } f ? File.ReadAllBytes(f) : At(e.Offset, e.Size));

    /// <summary>As much of a payload's beginning as holds a datafile's first chunk.</summary>
    public Stream Start(ForgeEntry e) => e.File is { } f ? File.OpenRead(f) : new MemoryStream(e.Payload ?? At(e.Offset, Math.Min(e.Size, 64 + 8L * (e.Size / Formats.CompressedFileData.ChunkSize + 1) + 2 * Formats.CompressedFileData.ChunkSize)));

    /// <summary>A forge that a mod tool has unpacked: its folder and the files that count. Only read, never written.</summary>
    public static ForgeFile OfFolder(string folder, List<ForgeEntry> entries, List<(ulong, string, string)> pairs) => new() { Path = folder, Entries = entries, Pairs = pairs };

    public string Print(long cut, int head = Append.Head) => Append.Print(At, HeaderAt, cut, Math.Min(head, Header.Length));

    /// <summary>The largest time stamp of the forge's entries: an added entry's.</summary>
    public uint Newest => Entries.Max(e => e.Time);

    /// <summary>What goes behind <paramref name="cut"/> so that the forge holds <paramref name="entries"/> (this file's own ones, replaced and new ones): the bytes of those
    /// that don't stand below it, back to back; then the list of all of them in the game's form, one directory of n slots and an empty one after it; padded to 0x8000. Every
    /// name row is as found but for its size, its hash (a changed one's) and its links. What stands below the cut stays where it is.</summary>
    /// <param name="below">what stands in front for the bytes below the cut</param>
    /// <returns>what goes in front (the header, and the directory of the new list right behind it; where there is no room for that, the header alone points to the one at the
    /// end), the new length of the file, and what writes the part</returns>
    public (byte[] Header, long End, Action<Stream> Write) Tail(IReadOnlyList<ForgeEntry> entries, long cut, byte[] below)
    {
        int n = entries.Count; CheckCount(n);
        // read now: what stands behind the cut in this file goes
        var bytes = entries.Select(e => e.Payload is null && e.Offset + e.Size <= cut ? null : Payload(e)).ToList(); var off = new long[n]; long p = cut;
        for (int i = 0; i < n; i++) if (bytes[i] is { } b) { off[i] = p; p += b.Length; } else off[i] = entries[i].Offset;
        long list = p, tables = 388L * n + 1, spare = list + 0x30 + tables, end = (spare + 0x30 + tables + 0x7FFF) / 0x8000 * 0x8000; var header = (byte[])below.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(header, (uint)n); BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(0x1C), (uint)n); BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(0x20), 2); BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(0x24), _room ? HeaderAt + Append.Pointer : list);
        byte[] Directory(long at, uint count, uint kind, long next, uint first) => [.. BitConverter.GetBytes(count), .. BitConverter.GetBytes(kind), .. BitConverter.GetBytes(at + 0x30), .. BitConverter.GetBytes(next),
            .. BitConverter.GetBytes(first), .. BitConverter.GetBytes((uint)(first + n - 1)), .. BitConverter.GetBytes(at + 0x30 + 20L * n), .. BitConverter.GetBytes(at + 0x30 + 212L * n)];
        byte[] one = Directory(list, (uint)n, 2, spare, 0); if (_room) one.CopyTo(header, Append.Pointer);
        return (header, end, to =>
        {
            foreach (var b in bytes) if (b is not null) to.Write(b);
            using var ms = new MemoryStream(); var w = new BinaryWriter(ms); w.Write(one);
            for (int i = 0; i < n; i++) { w.Write(off[i]); w.Write(entries[i].Id); w.Write((uint)entries[i].Length); }
            for (int i = 0; i < n; i++) w.Write(Row(entries, i));
            w.Write((uint)(n - 1)); w.Write(_template); w.Write(new byte[spare - list - ms.Length]);
            w.Write(Directory(spare, 0, 0, -1, (uint)n)); w.Write(new byte[end - list - ms.Length]); ms.WriteTo(to);
        });
    }

    /// <summary>The name row of the <paramref name="i"/>-th file with its size and its links to the file before and the one after.</summary>
    static byte[] Row(IReadOnlyList<ForgeEntry> entries, int i)
    {
        var row = (byte[])entries[i].Row.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(row, (uint)entries[i].Length);
        BinaryPrimitives.WriteUInt32LittleEndian(row.AsSpan(0x1C), i == entries.Count - 1 ? 0xFFFFFFFF : (uint)(i + 1));
        BinaryPrimitives.WriteUInt32LittleEndian(row.AsSpan(0x20), i == 0 ? 0xFFFFFFFF : (uint)(i - 1));
        return row;
    }

    const long DataHeader = 0x41A, First = DataHeader + Append.Pointer, Index = First + 0x30;

    /// <summary>The size of the forge <see cref="Write"/> makes of these.</summary>
    public static long SizeOf(IReadOnlyList<ForgeEntry> l) => (Index + 1 + 0x30 + 1 + 2 * (20L + 192 + 176) * l.Count + l.Sum(e => e.Length) + 0x7FFF) / 0x8000 * 0x8000;

    /// <summary>Writes the forge of <paramref name="entries"/> (this file's own ones, replaced and new ones) in the game's layout: one directory of n slots, an empty one after it, the
    /// files back to back in the order of the list, padded to 0x8000. Every file this program didn't change is copied from this forge byte for byte, every name row is as found but for
    /// its size, its hash (a changed one's) and its links.</summary>
    /// <param name="progress">told how many of the files' bytes are written</param>
    public void Write(Stream to, IReadOnlyList<ForgeEntry> entries, Action<long>? progress = null)
    {
        int n = entries.Count; CheckCount(n);
        long names = Index + 20L * n, raws = names + 192L * n, p = raws + 1 + 176L * n, spare = 0x30 + 388L * n + 1, second = -1; var off = new long[n];
        for (int i = 0; i < n; i++)
        {
            if (i == n - 1) { second = p; p += spare; }     // the empty directory stands in front of the last file, as in the game's own
            off[i] = p; p += entries[i].Length;
        }
        using var w = new BinaryWriter(to, Encoding.ASCII, true);
        w.Write("scimitar\0"u8); w.Write(27u); w.Write(DataHeader); w.Write(0x10L); w.Write((byte)1); w.Write(new byte[DataHeader - 0x1E]);
        w.Write((uint)n); w.Write(2u); w.Write(0UL); w.Write(0u); w.Write(-1L); w.Write((uint)n); w.Write(2u); w.Write(First);
        w.Write((uint)n); w.Write(2u); w.Write(Index); w.Write(second); w.Write(0u); w.Write((uint)(n - 1)); w.Write(names); w.Write(raws);
        for (int i = 0; i < n; i++) { w.Write(off[i]); w.Write(entries[i].Id); w.Write((uint)entries[i].Length); }
        for (int i = 0; i < n; i++) w.Write(Row(entries, i));
        w.Write((uint)(n - 1)); w.Write(_template); w.Write(new byte[1 + 176L * n - 4 - _template.Length]);
        long done = 0;
        for (int i = 0; i < n; i++)
        {
            if (i == n - 1)
            {
                long index = second + 0x30;
                w.Write(0u); w.Write(0u); w.Write(index); w.Write(-1L); w.Write((uint)n); w.Write((uint)(2 * n - 1)); w.Write(index + 20L * n); w.Write(index + 212L * n);
                w.Write(new byte[spare - 0x30]);
            }
            if (entries[i].Payload is { } b) w.Write(b); else { w.Flush(); Copy(entries[i].Offset, entries[i].Size, to); }
            progress?.Invoke(done += entries[i].Length);
        }
        w.Write(new byte[(p + 0x7FFF) / 0x8000 * 0x8000 - p]);
    }

    /// <summary>Why a forge of <paramref name="n"/> entries can't be written, thrown before anything is.</summary>
    public void CheckCount(int n)
    {
        // this program writes one directory, and the links in the name rows count the files within their directory
        if (_directories > 1) throw new RefusalException("FORGE", TextTable.StopTooMany(FileName), Told($"its files are in {_directories} directories"), TextTable.StopNothing);
        if (n >= MaxEntries) throw new RefusalException("LIMIT", TextTable.StopTooMany(FileName), $"it would have {n} files, and {MaxEntries - 1} is the most", TextTable.StopNothing);
        if (4 + _template.Length > 1 + 176L * n) throw Odd("its folder table doesn't fit");
    }
}

/// <summary>A datafile opened for reading or editing: its records, and what a mod tool left in it, kept as found.</summary>
internal sealed class Datafile
{
    public ulong Id;
    public string Name = "";
    public List<DatafileRecord> Recs = [];
    public byte[] ToolBlock = [], Trailer = [];
    /// <summary>The forge it was read from, and its size there: for details.txt.</summary>
    public string Where = ""; public long Stored;

    /// <summary>The record last looked at on this thread, and the file it is in; no record where the whole file is meant. When something in one can't be read, this says in which: so whatever
    /// goes on with a part that was looked up earlier says so again.</summary>
    [ThreadStatic] internal static (Datafile File, DatafileRecord? Rec)? Last;
    /// <summary>For details.txt: names, IDs and sizes, nothing of what is in it.</summary>
    internal static string? LastRead => Last is not var (f, r) ? null : (r is null ? "" : $"'{r.Name}' (0x{r.Id:X}, {r.Bytes.Length} bytes) in ") + $"'{f.Name}' (0x{f.Id:X}{(f.Stored > 0 ? $", {f.Stored} bytes" : "")}), {f.Where}";

    public static Datafile Read(ForgeFile f, ForgeEntry e, OodleDecompressor od) => Read(e.Id, e.Name, f.FileName, f.Payload(e), od);

    public static Datafile Read(ulong id, string name, string where, byte[] payload, OodleDecompressor? od)
    {
        try
        {
            var d = DatafileCodec.Decode(payload, od, out int tb, out int tr);
            int tool = DatafileCodec.ToolBlockLength(d, tb);
            return new Datafile { Id = id, Name = name, Recs = DatafileCodec.Parse(d, tb), ToolBlock = d[(tb - tool)..tb], Trailer = payload[tr..], Where = where, Stored = payload.Length };
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or OverflowException or IndexOutOfRangeException)
        { throw new RefusalException("DATA", TextTable.StopUnreadFile(where), $"'{name}': {ex.Message}", TextTable.StopNothing); }
    }

    /// <summary>The hash of records, whatever tool wrote them.</summary>
    public static string Hash(IEnumerable<DatafileRecord> recs)
    {
        using var h = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        foreach (var r in recs) { h.AppendData(BitConverter.GetBytes(r.Id)); h.AppendData(BitConverter.GetBytes(r.Bytes.Length)); h.AppendData(r.Bytes); }
        return Convert.ToHexStringLower(h.GetHashAndReset());
    }

    public Datafile Clone() => new() { Id = Id, Name = Name, Recs = [.. Recs], ToolBlock = ToolBlock, Trailer = Trailer, Where = Where, Stored = Stored };
    public byte[] Payload() => DatafileCodec.Build(Recs, ToolBlock, Trailer);
    public DatafileRecord? Find(ulong id) { var r = Recs.Find(r => r.Id == id); if (r is not null) Last = (this, r); return r; }
    public DatafileRecord Need(ulong id, string what) => Find(id) ?? throw new RefusalException("MISSING", TextTable.StopMissingPart, $"{what} (0x{id:X}) in '{Name}'", TextTable.StopNothing);

    /// <summary>The record <paramref name="r"/>'s place taken by the same record with other bytes (its name read from them).</summary>
    public void Set(DatafileRecord r, byte[] bytes)
    {
        int i = Recs.FindIndex(q => ReferenceEquals(q, r));
        Recs[i] = new DatafileRecord { Id = r.Id, Type = r.Type, Name = TemplateRecord.NameOf(bytes), Bytes = bytes };
    }
}

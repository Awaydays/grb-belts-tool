using System.Globalization;
using GrbBelts.Formats;
using static GrbBelts.Formats.Bin;

namespace GrbBelts;

/// <summary>The files a run has written for the player's unpacked folder.</summary>
/// <param name="Folder">where they are, laid out as that folder is</param>
/// <param name="Files">by their paths in it</param>
/// <param name="Delete">the files of this program's to delete in the player's folder</param>
/// <param name="Notes">what the player should know about their folder</param>
/// <param name="Fresh">those of <paramref name="Files"/> that are new in the player's folder</param>
/// <param name="Takes">the slots whose belt mods they take out of that folder</param>
internal sealed record Export(string Folder, List<string> Files, List<string> Delete, List<string> Notes, long Size, string[] Fresh, params int[] Takes)
{
    /// <summary>Other mods' records that only the file of a datafile has and what is unpacked further of it doesn't: a repack of that takes them out of the game.</summary>
    public List<ModRecord> Only { get; init; } = [];
    /// <summary>Those that both have, but not the same: the game gets what is unpacked further.</summary>
    public List<ModRecord> Other { get; init; } = [];
    /// <summary>The game's own belts couldn't be read, so <see cref="Takes"/> can have empty slots too.</summary>
    public bool Unsure { get; init; }
}

/// <summary>The folder a mod tool has unpacked the two patch forges to, and rebuilds them from: read as the tool reads it. Its file names begin with a number,
/// "46_-_TEAMMATE_Template.data". On a rebuild the files go in by that number, and of several with one ID the first one stays: that is how a mod's file, numbered 1,
/// wins over the game's. The numbers are the folder's own: a rebuilt forge, unpacked again, has others, and only the winners. So what this program adds goes into the
/// folder the player has, under its numbers.</summary>
internal static class Unpacked
{
    /// <summary>The tool's own folder beside the forges, and beside an unpacked datafile that is unpacked further.</summary>
    public const string Name = "Extracted";
    const string Sep = "_-_", MetaFile = ".MetaFile", Prefetch = ".PrefetchInfo";
    /// <summary>What the tool leaves out when it rebuilds a datafile.</summary>
    static readonly string[] LeftOut = [".dependency", ".bak", ".dds", ".obj", ".glb", ".xml", ".ignored"];

    static bool Ends(string path, string extension) => path.EndsWith(extension, StringComparison.OrdinalIgnoreCase);

    /// <summary>The number in front of a file's name; null when it has none.</summary>
    public static ulong? Number(string path)
    {
        string n = Path.GetFileName(path); int i = n.IndexOf(Sep, StringComparison.Ordinal);
        return i > 0 && ulong.TryParse(n.AsSpan(0, i), NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    static string Plain(string path) { string n = Path.GetFileNameWithoutExtension(path); int i = n.IndexOf(Sep, StringComparison.Ordinal); return i < 0 ? n : n[(i + Sep.Length)..]; }

    /// <summary>A file's or folder's name as a player knows it: without the number, which differs from one folder to the next.</summary>
    static string Told(string path) => Plain(path) + ".data";

    /// <summary>A record's name as the tool makes a file name of it.</summary>
    static string Clean(string name)
    {
        string n = string.Concat(name.Where(c => c >= ' ' && c < 0x7F && !"\"*/:<>?\\|}~".Contains(c))); int dot = n.LastIndexOf('.');
        return dot < 0 ? n : n[..dot];
    }

    // ================= read =================

    /// <summary>A forge's files as the tool takes them: of several with one ID the first counts.</summary>
    static IEnumerable<string> InOrder(IEnumerable<string> files) => files.OrderBy(f => Number(f) ?? 0).ThenBy(Plain, StringComparer.OrdinalIgnoreCase);

    /// <summary>The ID of a datafile, the first in its table of records, read from its beginning.</summary>
    static ulong IdOf(string path, OodleDecompressor od) { using var s = File.OpenRead(path); return U64(Start(s, od), 2); }

    /// <summary>The IDs of a datafile's records, read from its beginning: all of them, unless there are thousands.</summary>
    public static ulong[] IdsOf(Stream s, OodleDecompressor od)
    { var c = Start(s, od); return [.. Enumerable.Range(0, Math.Min(BitConverter.ToUInt16(c), (c.Length - 2) / 14)).Select(i => U64(c, 2 + 14 * i))]; }

    /// <summary>A datafile's first chunk, which begins with its table of records.</summary>
    static byte[] Start(Stream s, OodleDecompressor od)
    {
        var h = new byte[27];
        try
        {
            s.ReadExactly(h); uint count = U32(h, 15), size = U32(h, 19), stored = U32(h, 23);
            if (U64(h, 0) != CompressedFileData.Magic || h[10] != 3 || count is 0 or > 1_000_000 || size is < 16 or > CompressedFileData.ChunkSize || stored is 0 or > CompressedFileData.ChunkSize * 2) throw new InvalidDataException("it isn't a datafile");
            var c = new byte[stored]; s.Position = 19 + 8L * count + 4; s.ReadExactly(c);
            if (size != stored) { var y = new byte[size]; od.Decompress(c, y); c = y; }
            return c;
        }
        catch (EndOfStreamException) { throw new InvalidDataException("it is cut short"); }
    }

    /// <summary>The forge the tool would make of its folder in <paramref name="root"/>, its files as they are; null when there is no such folder.</summary>
    /// <param name="notes">what in it can't be told or read</param>
    public static ForgeFile? Forge(string root, string name, OodleDecompressor od, List<string> notes)
    {
        string dir = Path.Combine(root, name);
        if (!Directory.Exists(dir)) return null;
        var files = InOrder(Directory.EnumerateFiles(dir).Where(f => Ends(f, ".data") || Ends(f, MetaFile) || Ends(f, Prefetch))).ToArray();
        if (files.Length == 0) return null;
        var ids = new ulong[files.Length]; var bad = new string?[files.Length];
        ForgeFile.Each(Enumerable.Range(0, files.Length), i =>
        {
            if (Ends(files[i], MetaFile)) ids[i] = ForgeFile.MetaId;
            else if (Ends(files[i], Prefetch)) ids[i] = ForgeFile.PrefetchId;
            else try { ids[i] = IdOf(files[i], od); } catch (InvalidDataException ex) { bad[i] = ex.Message; }
        });
        if (files.Count(f => Ends(f, Prefetch)) is > 1 and var tables) notes.Add(Note.Quiet(TextTable.DetailsTables(name, tables)));
        var l = new List<ForgeEntry>(); var first = new Dictionary<ulong, ForgeEntry>(); var pairs = new List<(ulong, string, string)>();
        if (bad.Count(b => b is not null) is > 0 and var unread) notes.Add(unread == 1 ? TextTable.NoteUnreadOne(name, TextTable.FileDetails) : TextTable.NoteUnread(unread, name, TextTable.FileDetails));
        for (int i = 0; i < files.Length; i++)
        {
            if (bad[i] is { } why) { notes.Add(Note.Quiet(TextTable.LeftUnread(Path.Combine(name, Path.GetFileName(files[i])), why))); continue; }
            if (first.TryGetValue(ids[i], out var won))
            {
                // the tool has no order for these: which of them it takes can't be told
                if (ids[i] != ForgeFile.PrefetchId && Number(won.File!) == Number(files[i]) && !Same(won.File!, files[i])) pairs.Add((ids[i], Path.GetFileName(won.File!), Path.GetFileName(files[i])));
                won.Beaten.Add(files[i]);
                continue;
            }
            long size = new FileInfo(files[i]).Length;
            if (size > Array.MaxLength) throw new RefusalException("UNPACKED", TextTable.StopFolderLarge(TextTable.FileDetails), files[i]);
            string plain = Plain(files[i]); if (plain.Length is 0 or > 127 || !DatafileCodec.IsPrintableAscii(plain)) plain = "file";
            uint type = Recipe.Own(ids[i]) || Recipe.Tiles.Contains(ids[i]) ? Datafile.Read(ids[i], plain, dir, File.ReadAllBytes(files[i]), od).Recs[0].Type : 0;
            var row = ForgeEntry.New(ids[i], type, plain, 0, []).Row; W32(row, 0, (uint)size);
            l.Add(first[ids[i]] = new ForgeEntry { Id = ids[i], Size = (uint)size, Row = row, File = files[i] });
        }
        return ForgeFile.OfFolder(dir, l, pairs);
    }

    internal static bool Same(string a, string b) => new FileInfo(a).Length == new FileInfo(b).Length && File.ReadAllBytes(a).AsSpan().SequenceEqual(File.ReadAllBytes(b));

    /// <summary>A datafile the player has unpacked further: its records as the tool would put them together, and the file of each.</summary>
    internal sealed class Further
    {
        public string Folder = ""; public Datafile Data = null!; public Dictionary<ulong, string> Files = []; public List<(ulong Id, string File)> Beaten = []; public ulong Highest; public int Unnumbered;
        /// <summary>It belongs to the .data that counts; else it has another number, and a repack of it makes another .data.</summary>
        public bool Counts;

        /// <summary>Every folder the datafile <paramref name="file"/> is unpacked further to: its own, and those of the same name under another number, left from a time
        /// when the file had that one. One of the latter that can't be read is only told of.</summary>
        public static List<Further> All(string file, Datafile of, List<string> notes)
        {
            var l = new List<Further>();
            foreach (var d in Folders(file))
            {
                bool counts = Named(d, file);
                try
                {
                    if (Read(d, of, counts) is not { } f) continue;
                    // without the datafile's own record it is another datafile of that name, or only a few files copied in (Astray)
                    if (f.Unpack(of)) l.Add(f);
                    else if (counts) notes.AddRange([TextTable.NoteNotWhole(Which(file), TextTable.FileDetails), Note.Quiet(TextTable.DetailsNotWhole(d))]);
                }
                // (a few files in a folder of TEAMMATE_Template are Astray's to tell of)
                catch (RefusalException ex) when (!counts) { if (of.Id != Recipe.Team || Directory.GetFiles(d).Length * 2 > of.Recs.Count) notes.AddRange(Useless(d, file, ex)); }
            }
            return [.. l.OrderBy(f => !f.Counts)];
        }

        /// <summary>The datafile was unpacked to this folder: its own record is there, and most of the rest too. This program's files for an older unpack bring that record along, and a repack of
        /// only these would make a file of nothing else.</summary>
        bool Unpack(Datafile of) => Files.ContainsKey(of.Id) && Data.Recs.Count * 2 > of.Recs.Count;

        /// <summary>Folders of the name of the datafile <paramref name="of"/>, but with a number that isn't its file's, and with only a few files in them: a player made one for a mod
        /// whose steps name a number, and what is in there never gets into the game. What to say of each.</summary>
        /// <param name="p">the player's folder of the forge the datafile is in</param>
        public static List<string> Astray(ForgeFile p, Datafile of, OodleDecompressor od)
        {
            var l = new List<string>(); if (p.Find(of.Id) is not { File: { } file } counts) return l;
            // files made of only a few records, the datafile's own among them, that stand in front of the real one: until they are gone, nothing else here can be told
            string[] files = [file, .. counts.Beaten]; if (files.Length > 1 && First([.. files.Select(f => TeamRecords(f, od))]) is > 0 and var real) return [.. files[..real].Select(f => TextTable.NoteWrongFile(Path.GetFileName(f)))];
            string name = Path.GetFileName(file), told = Told(file), right = Path.Combine(p.Path, Name, name); Datafile? there = null;
            // (thousands of files: seen by their names)
            bool Whole(string d) => Directory.GetFiles(d) is var l && l.Length * 2 > of.Recs.Count && l.Any(f => Plain(f) == "TEAMMATE_Template");
            // a repack from a right folder that isn't complete would break the game: that is said, and nothing is sent there
            bool exists = Directory.Exists(right), complete = exists && Whole(right); if (exists && !complete) l.AddRange([TextTable.NoteNotWhole(Which(file), TextTable.FileDetails), Note.Quiet(TextTable.DetailsNotWhole(right))]);
            // files that have its name and not its ID: a repack of such a folder makes one, which goes by the ID of the first record in it. (The game has one datafile of that name.)
            var made = p.Entries.Where(e => e.Id != of.Id).SelectMany(e => e.Beaten.Prepend(e.File!)).Select(x => Path.GetFileName(x)).Where(x => string.Equals(Told(x), told, StringComparison.OrdinalIgnoreCase) && Ends(x, ".data")).Order(StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var d in Folders(file).Where(d => !Named(d, file)))
            {
                if (Whole(d) || Read(d, of, false, true) is not { } f || f.Unpack(of)) continue;
                there ??= complete ? Read(right, of, true, true)?.Data ?? of : of;
                // no mod's, or nothing the right folder lacks: the rest of an older unpack, or this program's files for one (only a slot's table can be a belt mod's). Moved into the right
                // folder, they could undo a mod
                if (f.Files.ContainsKey(of.Id) || f.Data.Recs.Any(r => Recipe.Own(r.Id) && Recipe.Slots.All(b => b.Table != r.Id)) || f.Data.Recs.Count * 2 > there.Recs.Count || f.Data.Recs.All(r => there.Find(r.Id) is { } o && Others.Same(o, r)))
                { l.AddRange([TextTable.NoteOldFolder(told, TextTable.FileDetails), Note.Quiet(TextTable.DetailsOldFolder(d, name))]); continue; }
                string? its = made.Find(x => Named(x, d)); if (its is not null) made.Remove(its);
                l.AddRange([complete ? TextTable.NoteWrongFolder(d, right, told, its) : TextTable.NoteWrongFolderFirst(d, exists ? null : Which(file), told, its), Note.Quiet(TextTable.DetailsWrongFolder(d, name))]);
            }
            l.AddRange(made.Select(TextTable.NoteWrongFile));
            return l;
        }

        /// <summary>What the datafile <paramref name="file"/> is unpacked further to, and every folder of its name with another number.</summary>
        static IEnumerable<string> Folders(string file) => Path.Combine(Path.GetDirectoryName(file)!, Name) is var above && !Directory.Exists(above) ? []
            : Directory.EnumerateDirectories(above).Where(d => string.Equals(Plain(d), Plain(file), StringComparison.OrdinalIgnoreCase) && Ends(d, ".data")).Order(StringComparer.OrdinalIgnoreCase);
        /// <summary>The file a player is to unpack: with its number when another one has its name.</summary>
        static string Which(string file) => Directory.EnumerateFiles(Path.GetDirectoryName(file)!, "*.data").Count(f => string.Equals(Told(f), Told(file), StringComparison.OrdinalIgnoreCase)) > 1 ? Path.GetFileName(file) : Told(file);
        static bool Named(string a, string b) => string.Equals(Path.GetFileName(a), Path.GetFileName(b), StringComparison.OrdinalIgnoreCase);

        public static string[] Useless(string dir, string file, RefusalException why) =>
            [TextTable.NoteOldFolder(Told(file), TextTable.FileDetails), Note.Quiet(TextTable.DetailsOldFolder(dir, Path.GetFileName(file))), Note.Quiet(TextTable.DetailsReason(dir, RefusalException.Cause(why)))];

        /// <param name="look">only a look at what is in it: a readme beside a mod's files, or a file that isn't a record, is passed over</param>
        static Further? Read(string dir, Datafile of, bool counts, bool look = false)
        {
            var files = Directory.EnumerateFiles(dir).Where(f => Path.GetExtension(f).ToLowerInvariant() is var x && !LeftOut.Contains(x) && !(look && x is ".txt" or ".md" or ".rtf" or ".pdf" or ".url" or ".ini" or ".png" or ".jpg")).OrderBy(f => Number(f) ?? ulong.MaxValue).ThenBy(Plain, StringComparer.OrdinalIgnoreCase).ToList();
            if (files.Count == 0) return null;
            var r = new Further { Folder = dir, Counts = counts }; var recs = new List<DatafileRecord>();
            foreach (var f in files)
            {
                DatafileRecord q;
                try { q = Record(File.ReadAllBytes(f), Plain(f)); } catch (InvalidDataException) when (look) { continue; } catch (InvalidDataException ex) { throw new RefusalException("UNPACKED", TextTable.StopFolderFile(TextTable.FileDetails), $"{f}: {ex.Message}"); }
                if (Number(f) is { } n) r.Highest = Math.Max(r.Highest, n); else r.Unnumbered++;
                if (r.Files.TryAdd(q.Id, f)) recs.Add(q); else r.Beaten.Add((q.Id, f));
            }
            if (recs.Count == 0) return null;
            r.Data = new Datafile { Id = of.Id, Name = of.Name, Recs = recs, ToolBlock = of.ToolBlock, Trailer = of.Trailer, Where = of.Where + ", unpacked further" };
            return r;
        }
    }

    /// <summary>A record from the file a mod tool unpacks it to: the file is the record from its byte after the name on; the name is the file's.</summary>
    public static DatafileRecord Record(byte[] file, string name)
    {
        // a byte 1 begins a longer head (Animation records have one)
        long head = file.Length < 8 ? 1 : file[0] == 1 ? 8 + 12L * U32(file, 4) : 1;
        if (head + 12 > file.Length) throw new InvalidDataException("it isn't a record");
        name = string.Concat(name.Select(c => c is >= ' ' and <= '~' ? c : '_'));
        // the tool names the file of a record without a name after the record's ID
        if (name == "unnamed" || name.Length == 16 && ulong.TryParse(name, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var id) && id == U64(file, (int)head)) name = "";
        byte[] rec = [.. new byte[12], .. System.Text.Encoding.ASCII.GetBytes(name), .. file];
        uint type = U32(file, (int)head + 8); W32(rec, 0, type); W32(rec, 4, (uint)(file.Length - head)); W32(rec, 8, (uint)name.Length);
        return new DatafileRecord { Id = U64(file, (int)head), Type = type, Name = name, Bytes = rec, Opaque = file[0] != 0 };
    }

    /// <summary>The same back.</summary>
    public static byte[] ToFile(DatafileRecord r) => r.Bytes[(TemplateRecord.BodyOf(r.Bytes) - 1)..];

    /// <summary>The name of the unpacked folder's file of TEAMMATE_Template that counts, null when there is none. It goes by the ID, as the tool does: another file can have that name, made by a
    /// repack of a folder that only a mod's files are in. Nor is it one with less than half the records of another, made of a few files that the ID's own record was among.</summary>
    public static string? TeamFile(string root, OodleDecompressor od)
    {
        string dir = Path.Combine(root, Patcher.P01); if (!Directory.Exists(dir)) return null;
        var files = InOrder(Directory.EnumerateFiles(dir).Where(f => Ends(f, ".data"))).ToArray(); var records = new int[files.Length];
        ForgeFile.Each(Enumerable.Range(0, files.Length), i => records[i] = TeamRecords(files[i], od));
        return First(records) is >= 0 and var it ? Path.GetFileName(files[it]) : null;
    }

    /// <summary>Of files with these numbers of records, in the order of a repack, the first that isn't made of a few records only; -1 when none has any.</summary>
    static int First(int[] records) { int most = records.DefaultIfEmpty().Max(); return Array.FindIndex(records, n => n * 2 > most); }

    /// <summary>How many records a file of TEAMMATE_Template's ID has, 0 for another file. One that something else holds is no matter, unless it may be the one.</summary>
    static int TeamRecords(string f, OodleDecompressor od)
    {
        try { using var s = File.OpenRead(f); var c = Start(s, od); return U64(c, 2) == Recipe.Team ? BitConverter.ToUInt16(c) : 0; }
        catch (InvalidDataException) { return 0; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && Plain(f) != "TEAMMATE_Template") { return 0; }
    }

    /// <summary>Whether that file is unpacked further as a whole: its own record is there too and most of the others, not only a few files copied in (false). Null when there is no folder of
    /// it.</summary>
    public static bool? TeamFurther(string root, string file, OodleDecompressor od)
    {
        string p = Path.Combine(root, Patcher.P01), dir = Path.Combine(p, Name, file); if (!Directory.Exists(dir)) return null;
        var files = Directory.GetFiles(dir); return files.Any(f => Plain(f) == "TEAMMATE_Template") && files.Length * 2 > TeamRecords(Path.Combine(p, file), od);
    }

    // ================= written =================

    /// <summary>What of <paramref name="now"/> is another in <paramref name="target"/>, as files for the folder the two forges were read from. A changed file goes under
    /// the name of the one that counts there, a new one gets a number above all others: no other file's number changes, nor which file of several wins.</summary>
    /// <param name="p">a forge of <see cref="Forge"/>, or the game's own where the player has no folder of it: nothing is written for that one</param>
    /// <param name="further">for a datafile that is unpacked further too: what is there now and what it should be</param>
    public static Export Write(string to, ForgeFile p, ForgeFile r, Parts now, Parts target, IEnumerable<(Further Now, Datafile Target)> further, List<string> notes)
    {
        var l = new List<string>(); var gone = new List<string>(); long size = 0;
        void Put(string folder, string name, byte[] bytes)
        {
            string rel = Path.Combine(folder, name), path = Path.Combine(to, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!); using (var s = new FileStream(path, FileMode.Create, FileAccess.Write)) { s.Write(bytes); s.Flush(true); }
            if (!File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) throw new IOException($"{path} doesn't read back as it was written");
            l.Add(rel); size += bytes.Length;
        }
        static ulong Highest(ForgeFile f) => Directory.EnumerateFiles(f.Path).Max(x => Number(x) ?? 0);
        static bool Folder(ForgeFile f) => f.Entries.Count > 0 && f.Entries[0].File is not null;
        string Of(ForgeFile f, ulong id) => Path.GetFileName(f.Find(id)!.File!);
        // every file of that ID, those a mod's has beaten too: with the first one gone, the next would count. The colours' carrier and the tiles' pictures have IDs of the
        // game's, so a beaten one may be a mod's own: there only what is the same again, or has the slot's name
        void Gone(ForgeFile f, ulong id)
        {
            var e = f.Find(id)!; string? tile = Recipe.Pictured.FirstOrDefault(b => b.Tile == id)?.TileName;
            gone.AddRange(e.Beaten.Where(x => Recipe.Own(id) || Plain(x) == tile || Same(x, e.File!)).Prepend(e.File!).Select(x => Path.Combine(f.FileName, Path.GetFileName(x))));
        }

        // files this program adds, and takes away again
        void Added(ForgeFile f, ref ulong next, Dictionary<ulong, Copy> was, Dictionary<ulong, Copy> then)
        {
            foreach (var c in then.Values) if (!was.TryGetValue(c.Id, out var o)) Put(f.FileName, $"{++next}{Sep}{Clean(c.Name)}.data", c.Payload); else if (!o.Payload.AsSpan().SequenceEqual(c.Payload)) Put(f.FileName, Of(f, c.Id), c.Payload);
            foreach (var c in was.Values) if (!then.ContainsKey(c.Id)) Gone(f, c.Id);
        }

        if (Folder(p))
        {
            ulong next = Highest(p);
            foreach (var d in target.Datafiles) if (now.Datafiles.FirstOrDefault(x => x.Id == d.Id) is not { } was) Put(p.FileName, $"{++next}{Sep}{Clean(d.Name)}.data", d.Payload()); else if (!Belts.Same(was, d)) Put(p.FileName, Of(p, d.Id), d.Payload());
            foreach (var d in now.Datafiles) if (target.Datafiles.All(x => x.Id != d.Id)) Gone(p, d.Id);
            Added(p, ref next, now.Unlocks, target.Unlocks);
            if (!PrefetchTable.Same(now.P01, target.P01)) Put(p.FileName, Of(p, ForgeFile.PrefetchId), target.P01.ToPayload());
        }
        if (Folder(r))
        {
            ulong next = Highest(r);
            Added(r, ref next, now.Copies, target.Copies);
            if (!PrefetchTable.Same(now.R01, target.R01)) Put(r.FileName, Of(r, ForgeFile.PrefetchId), target.R01.ToPayload());
        }
        foreach (var (f, d) in further)
        {
            string folder = Path.Combine(p.FileName, Name, Path.GetFileName(f.Folder)); var was = f.Data.Recs.ToDictionary(x => x.Id); ulong next = f.Highest, last = 0; int had = l.Count + gone.Count;
            var kinds = f.Data.Recs.GroupBy(x => x.Type).ToDictionary(g => g.Key, g => Path.GetExtension(f.Files[g.First().Id])); int fresh = 0;
            var taken = Directory.EnumerateFiles(f.Folder).Select(x => Path.GetFileName(x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            // the files of an older version have numbers after all others, where the game finds no names for them: they go, and come again in their place
            bool move = d.Id == Recipe.Dbc && !Items.AmongTheirs(f.Data);
            // the numbers that only files of one type have: a belt's file with such a number stays among its type
            var sole = d.Id != Recipe.Dbc ? [] : f.Data.Recs.Where(x => !Recipe.Own(x.Id)).GroupBy(x => Number(f.Files[x.Id])).Where(g => g.Key is not null && g.All(x => x.Type == g.First().Type)).Select(g => g.Key!.Value).ToHashSet();
            ulong Place(DatafileRecord x) => Items.Home(f.Data.Recs, x.Type, x.Id, r => Number(f.Files[r.Id]) is { } n && sole.Contains(n)) is >= 0 and var i ? Number(f.Files[f.Data.Recs[i].Id])!.Value : last;
            foreach (var x in d.Recs)
            {
                if (was.TryGetValue(x.Id, out var q) && !(move && Recipe.Own(x.Id))) { last = Number(f.Files[x.Id]) ?? last; if (!q.Bytes.AsSpan().SequenceEqual(x.Bytes)) Put(folder, Path.GetFileName(f.Files[x.Id]), ToFile(x)); continue; }
                // in the container of items it has to stand among those of its type, so it takes the number of one of them, and files of one number go by their names: a number
                // between two others there is not
                ulong no = d.Id == Recipe.Dbc ? Place(x) : ++next; fresh++;
                // many of the belts' records have one name; under one number the ending tells them apart, which the tool doesn't go by
                string name = $"{no}{Sep}{(x.Name.Length == 0 ? "unnamed" : Clean(x.Name))}{kinds.GetValueOrDefault(x.Type) ?? $".{x.Type:X8}"}", file = name;
                for (int k = 2; !taken.Add(file); k++) file = $"{name}_{k}";
                Put(folder, file, ToFile(x));
            }
            // the look keys' list: a mod that replaces it whole lies in front of the game's own file, which counts again once that mod is taken out. So those that are beaten are kept as the one that
            // counts: with the belts' entries as long as it has them, and without them after that
            if (d.Id == Recipe.Boot && d.Recs.Find(x => x.Id == LookRegistry.RecordId) is { } list)
                foreach (var file in f.Beaten.Where(x => x.Id == LookRegistry.RecordId).Select(x => x.File))
                    try { var q = Record(File.ReadAllBytes(file), Plain(file)); if (LookRegistry.Carried(q.Bytes, list.Bytes, Recipe.AllKeys, Recipe.LookGroups) is var y && !y.AsSpan().SequenceEqual(q.Bytes)) Put(folder, Path.GetFileName(file), y[(TemplateRecord.BodyOf(y) - 1)..]); }
                    catch (InvalidDataException) { }        // (none that this program knows, and it doesn't count)
            var left = d.Recs.Select(x => x.Id).Where(i => !(move && Recipe.Own(i))).ToHashSet();
            gone.AddRange(f.Files.Select(x => (Id: x.Key, File: x.Value)).Concat(f.Beaten).Where(x => !left.Contains(x.Id)).Select(x => Path.Combine(folder, Path.GetFileName(x.File))));
            if (!f.Counts && !File.Exists(Path.Combine(p.Path, Path.GetFileName(f.Folder)))) notes.AddRange([$"{TextTable.NoteOldFolderThere(Told(f.Folder), TextTable.FileDetails)} {(l.Count + gone.Count > had ? TextTable.NoteOldFolderBoth : TextTable.NoteOldFolderLeave)}", Note.Quiet(TextTable.DetailsOldFolder(f.Folder, Of(p, d.Id)))]);
            if (fresh > 0 && f.Unnumbered > 0) notes.Add(Note.Quiet(TextTable.DetailsUnnumbered(f.Unnumbered, folder)));
        }
        // where the player's folder is: above the folder of either forge
        string? root = Folder(p) ? Path.GetDirectoryName(p.Path) : Folder(r) ? Path.GetDirectoryName(r.Path) : null;
        return new Export(to, l, gone, notes, size, [.. l.Where(f => root is not null && !File.Exists(Path.Combine(root, f)))]);
    }
}

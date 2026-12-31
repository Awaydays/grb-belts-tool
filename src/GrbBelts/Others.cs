using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using GrbBelts.Formats;

namespace GrbBelts;

/// <summary>A record that another mod has changed or added in one of the files the belts share with it.</summary>
/// <param name="Listed">of the container of items: its list of records has it, without which the game doesn't know it</param>
internal sealed record ModRecord(ulong File, string FileName, DatafileRecord Rec, bool Listed)
{
    /// <summary>What a player, or whoever helps, can look for.</summary>
    public string Called => Rec.Name.Length > 0 ? Rec.Name : $"0x{Rec.Id:X}";
    /// <summary>What it names of the patch forges' files and of other mods' records: without them it would name something that isn't there.</summary>
    public ulong[] Needs { get; init; } = [];
    /// <summary>Not a record, but a line of the container's list that names a file of the mod's own (its ID and name stand in <see cref="Rec"/>, without a content): the game's file whose
    /// line it stood by. Without that line the game doesn't load the file. 0 for a record.</summary>
    public ulong Like { get; init; }
}

/// <summary>What other mods have in the shared files. A mod tool copies whole files, so the last copy wins, and a mod's change can go without a word: the program keeps a copy of each
/// (<see cref="Store.OtherMods"/>), looks for them at the next start, and can put back what is gone. Only what is the game's own again, or isn't there, counts as gone: a record with
/// another content is a newer mod's, and nothing here touches it.</summary>
internal static class Others
{
    /// <summary>The same content. The name doesn't count: some mod tools empty it.</summary>
    public static bool Same(DatafileRecord a, DatafileRecord b) => a.Type == b.Type && a.Bytes.AsSpan(TemplateRecord.BodyOf(a.Bytes)).SequenceEqual(b.Bytes.AsSpan(TemplateRecord.BodyOf(b.Bytes)));

    /// <summary>The game's own patch has newer versions of some records than DataPC.forge. Of these GamesOwn.txt has the hashes (<see cref="Hash"/>), made from
    /// the unmodded files of two game versions.</summary>
    internal static HashSet<ulong> Patched = Read();
    static HashSet<ulong> Read()
    {
        using var s = typeof(Others).Assembly.GetManifestResourceStream("GamesOwn.txt") ?? throw new InvalidOperationException("GamesOwn.txt is missing"); using var r = new StreamReader(s);
        return [.. r.ReadToEnd().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(l => Convert.ToUInt64(l, 16))];
    }
    /// <summary>A record's ID, type and content in one number; its name doesn't count.</summary>
    public static ulong Hash(DatafileRecord r) => BitConverter.ToUInt64(SHA256.HashData([.. BitConverter.GetBytes(r.Id), .. BitConverter.GetBytes(r.Type), .. r.Bytes.AsSpan(TemplateRecord.BodyOf(r.Bytes))]));

    /// <summary>A file that the game's own patches bring and its big forges don't have: GamesOwn.txt has the hash of its ID, in the form of a line of the container's list.</summary>
    public static bool GamesFile(ulong id) => Patched.Contains(Hash(new DatafileRecord { Id = id, Bytes = new byte[13] }));

    /// <summary>The game's own record: as DataPC.forge has it, or as one of the game's patches does.</summary>
    static bool Games(Dictionary<ulong, DatafileRecord> game, DatafileRecord r) => game.TryGetValue(r.Id, out var o) && Same(o, r) || Patched.Contains(Hash(r));

    static Dictionary<ulong, DatafileRecord> ById(Datafile d) => d.Recs.DistinctBy(r => r.Id).ToDictionary(r => r.Id);

    /// <summary>The other mods' records in <paramref name="clean"/>, and those of <paramref name="was"/> that are gone from it.</summary>
    /// <param name="clean">the parts without the belts</param>
    /// <param name="games">DataPC.forge's own copy of a datafile; null when it has none, and then nothing can be told of that file</param>
    /// <param name="has">whether the player's patch forge has this datafile at all, and not only through the belts; without it nothing is said of one that isn't read</param>
    /// <param name="file">the name of a file of the patch forges by its ID, null for none</param>
    public static (List<ModRecord> Now, List<ModRecord> Gone) Look(IReadOnlyCollection<ModRecord> was, IEnumerable<Datafile> clean, Func<ulong, Datafile?> games, Func<ulong, bool>? has = null, Func<ulong, string?>? file = null)
    {
        var read = clean.ToList(); var unread = was.Where(r => read.All(d => d.Id != r.File)).ToList();
        // (one that is there and no longer names a belt's key isn't read)
        var now = unread.Where(r => has?.Invoke(r.File) != false).ToList(); var gone = unread.Except(now).ToList(); var before = was.DistinctBy(r => (r.File, r.Rec.Id)).ToDictionary(r => (r.File, r.Rec.Id));
        foreach (var d in read)
        {
            if (games(d.Id) is not { } g) { now.AddRange(was.Where(r => r.File == d.Id)); continue; }
            try
            {
                var game = ById(g); var here = ById(d); var listed = d.Id == Recipe.Dbc ? Items.Listed(d) : [];
                // (the container's list of records is every mod's: what counts of it is whether a record is in it. The packages behind a text file's own are the game's from another file, and nothing is lost
                // when they go)
                now.AddRange(here.Values.Where(r => !Recipe.Own(r.Id) && !(r.Type == LocalizationPackage.RecordType && r.Id != d.Id) && !(d.Id == Recipe.Dbc && r.Id == d.Recs[0].Id) && !Games(game, r))
                    .Select(r => new ModRecord(d.Id, d.Name, r, listed.Contains(r.Id)) { Needs = before.TryGetValue((d.Id, r.Id), out var b) && Same(b.Rec, r) ? b.Needs : [] }));
                var files = d.Id == Recipe.Dbc ? Items.Files(d) : []; var known = files.ToHashSet(); if (files.Count > 0 && file is not null) now.AddRange(Lines(d, files, Items.Files(g), file));
                gone.AddRange(was.Where(r => r.File == d.Id && r.Like != 0 && !known.Contains(r.Rec.Id)));
                gone.AddRange(was.Where(r => r.File == d.Id && r.Like == 0 && (!here.TryGetValue(r.Rec.Id, out var h) || Games(game, h) || r.Listed && Same(h, r.Rec) && !listed.Contains(r.Rec.Id))));
            }
            catch (InvalidDataException) { now.AddRange(was.Where(r => r.File == d.Id)); }      // not in a form this program knows: what was noted stays noted
        }
        return (now, gone);
    }

    /// <summary>The lines of the container's list that name files of other mods', each with the game's file in front of it there, or the first behind.</summary>
    static IEnumerable<ModRecord> Lines(Datafile d, List<ulong> files, List<ulong> games, Func<ulong, string?> file)
    {
        var game = games.ToHashSet(); ulong like = files.Find(game.Contains); if (like == 0) yield break;
        foreach (var id in files)
            if (game.Contains(id)) like = id;
            else if (!Recipe.Own(id) && file(id) is { } name && !GamesFile(id)) yield return new ModRecord(d.Id, d.Name, new DatafileRecord { Id = id, Name = name, Bytes = new byte[13] }, true) { Like = like, Needs = [id] };
    }

    /// <summary>The records with what each needs. An ID is found wherever its eight bytes stand, as the records are of many types.</summary>
    /// <param name="files">the IDs of the patch forges' files</param>
    public static List<ModRecord> WithNeeds(IReadOnlyCollection<ModRecord> mods, IEnumerable<ulong> files)
    {
        // (a small number may be any number, not an ID)
        var known = files.Concat(mods.Select(m => m.Rec.Id)).Where(i => i > uint.MaxValue && !Recipe.Own(i)).ToHashSet();
        return [.. mods.Select(m =>
        {
            var l = new HashSet<ulong>(m.Needs); var b = m.Rec.Bytes;
            for (int i = TemplateRecord.BodyOf(b); i + 8 <= b.Length; i++) if (BitConverter.ToUInt64(b, i) is var id && id != m.Rec.Id && known.Contains(id)) l.Add(id);
            return m with { Needs = [.. l.Order()] };
        })];
    }

    /// <summary>Whether what is gone can come back: everything it needs is in the game, or comes back with it. All or nothing: which mod a record is of can't be told, and half a mod is no use.</summary>
    /// <param name="there">whether the game has a file or record of this ID</param>
    public static bool CanComeBack(IReadOnlyCollection<ModRecord> gone, Func<ulong, bool> there) => gone.All(r => r.Needs.All(n => there(n) || gone.Any(o => o.Like == 0 && o.Rec.Id == n)));

    /// <summary>The same, tried out: <paramref name="lacks"/> finds nothing of it gone once it is back. (It isn't where no other record of its type is listed, or the preload table has no row for the container.)</summary>
    public static bool CanComeBack(Parts clean, IReadOnlyCollection<ModRecord> gone, Func<ulong, bool> there, Func<Parts, List<ModRecord>> lacks) =>
        gone.All(r => clean.Datafiles.Any(d => d.Id == r.File)) && CanComeBack(gone, there) && lacks(Back(clean, gone)).Count == 0;

    /// <summary>The parts with these records in them again. Those that belong in the container's list of records are listed again, among those of their type.</summary>
    public static Parts Back(Parts clean, IReadOnlyCollection<ModRecord> back)
    {
        var g = clean.Clone();
        foreach (var of in back.GroupBy(r => r.File))
            if (g.Datafiles.FirstOrDefault(d => d.Id == of.Key) is { } d)
            {
                var list = d.Id == Recipe.Dbc ? Items.Listed(d) : [];
                foreach (var r in of.Where(r => r.Like != 0))
                    try
                    {
                        // (the game's file it stood by may not be listed any more: then the one with the next smaller ID)
                        var files = Items.Files(d); ulong like = files.Contains(r.Like) ? r.Like : files.Where(i => i < r.Rec.Id && !Recipe.Own(i)).DefaultIfEmpty(files.FirstOrDefault()).Max();
                        if (!files.Contains(r.Rec.Id) && g.P01.Rows.GetValueOrDefault(d.Id) is { } row) g.P01.Rows[d.Id] = Items.RegisterFiles(d, row, [(r.Rec.Id, like)]);
                    }
                    catch (InvalidDataException) { }      // it stays noted, and is told again
                // those to be listed again in one go, type by type: the list is long. (Where no other of a type is listed, at least the records come back)
                var done = new HashSet<ulong>();
                foreach (var type in of.Where(r => r.Like == 0 && r.Listed && !list.Contains(r.Rec.Id)).GroupBy(r => r.Rec.Type))
                {
                    var ids = type.Select(r => r.Rec.Id).ToHashSet(); var t = d.Clone(); t.Recs.RemoveAll(x => ids.Contains(x.Id));
                    try { Items.Register(t, type.Select(r => r.Rec)); d.Recs = t.Recs; done.UnionWith(ids); } catch (InvalidDataException) { }
                }
                foreach (var r in of.Where(r => r.Like == 0 && !done.Contains(r.Rec.Id)))
                {
                    int at = d.Recs.FindIndex(x => x.Id == r.Rec.Id);
                    // (in the container beside its type: what stands after everything there has no name in the game)
                    if (at >= 0) d.Recs[at] = r.Rec;
                    else if (d.Id == Recipe.Dbc && Items.Home(d.Recs, r.Rec.Type, r.Rec.Id) is >= 0 and var home) d.Recs.Insert(d.Recs[home].Id < r.Rec.Id ? home + 1 : home, r.Rec);
                    else d.Recs.Add(r.Rec);
                }
            }
        return g;
    }

    /// <summary>One datafile that the player's unpacked folder has twice, as a file and unpacked further, compared without the belts: other mods' records that only the file has, and those
    /// that both have, but not the same. A repack makes the file of what is unpacked further.</summary>
    public static (List<ModRecord> Only, List<ModRecord> Other) Apart(Datafile file, Datafile further, Datafile? games)
    {
        if (games is null) return ([], []);
        var there = ById(further); var mods = Look([], [file], _ => games).Now; var game = ById(games);
        return ([.. mods.Where(r => !there.TryGetValue(r.Rec.Id, out var o) || Games(game, o))], [.. mods.Where(r => there.TryGetValue(r.Rec.Id, out var o) && !Same(o, r.Rec) && !Games(game, o))]);
    }

    // ================= kept on the disk =================

    const uint Magic = 0x4F425247; const int Form = 1;

    public static byte[] ToFile(IReadOnlyCollection<ModRecord> l)
    {
        using var m = new MemoryStream();
        using (var w = new BinaryWriter(new DeflateStream(m, CompressionLevel.Fastest, true), Encoding.UTF8))
        {
            w.Write(Magic); w.Write(Form); w.Write(l.Count);
            foreach (var r in l) { w.Write(r.File); w.Write(r.FileName); w.Write(r.Listed); w.Write(r.Rec.Id); w.Write(r.Rec.Type); w.Write(r.Rec.Name); w.Write(r.Rec.Opaque); w.Write(r.Rec.Bytes.Length); w.Write(r.Rec.Bytes); w.Write(r.Needs.Length); foreach (var n in r.Needs) w.Write(n); w.Write(r.Like); }
        }
        var y = m.ToArray(); return [.. SHA256.HashData(y), .. y];
    }

    /// <summary>Null for what isn't such a file, or isn't whole.</summary>
    public static List<ModRecord>? FromFile(byte[] file)
    {
        // (what is in it may go into the game: not one bit of it may have changed)
        if (file.Length < 32 || !SHA256.HashData(file.AsSpan(32)).AsSpan().SequenceEqual(file.AsSpan(0, 32))) return null;
        try
        {
            using var r = new BinaryReader(new DeflateStream(new MemoryStream(file, 32, file.Length - 32), CompressionMode.Decompress), Encoding.UTF8);
            if (r.ReadUInt32() != Magic || r.ReadInt32() != Form) return null;
            var l = new List<ModRecord>();
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                ulong of = r.ReadUInt64(); string name = r.ReadString(); bool listed = r.ReadBoolean(); ulong id = r.ReadUInt64(); uint type = r.ReadUInt32(); string called = r.ReadString(); bool opaque = r.ReadBoolean(); int size = r.ReadInt32();
                var bytes = r.ReadBytes(size); if (bytes.Length != size) return null;
                var needs = new List<ulong>(); for (int k = r.ReadInt32(); k > 0; k--) needs.Add(r.ReadUInt64());
                l.Add(new(of, name, new DatafileRecord { Id = id, Type = type, Name = called, Opaque = opaque, Bytes = bytes }, listed) { Needs = [.. needs], Like = r.ReadUInt64() });
            }
            return l;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or FormatException) { return null; }
    }
}

using System.Text.RegularExpressions;
using GrbBelts.Formats;
using static GrbBelts.Formats.Bin;

namespace GrbBelts;

/// <summary>A datafile of a belt download: where it is, and the IDs of its records (the first is the file's own).</summary>
internal sealed record ModFile(string Path, string Name, List<ulong> Ids)
{
    public ulong Id => Ids[0];
    /// <summary>What to write in its place, when the slot gets a changed copy of it (<see cref="Converter.Own"/>) or the file is <see cref="Installed"/>; null: the download's file as it is.</summary>
    public byte[]? Changed;
    /// <summary>The download names this file and doesn't have it: it is a mod's in one of the game's patch forges, most often of this very belt, installed before. Null for one of the download's.</summary>
    public (ForgeFile Forge, ForgeEntry Entry)? Installed { get; init; }
    public long Size => Installed is { } i ? i.Entry.Length : new FileInfo(Path).Length;
    public byte[] Bytes() => Installed is { } i ? i.Forge.Payload(i.Entry) : File.ReadAllBytes(Path);
}

/// <summary>One piece of a belt as a table names it: a model or a skeleton part, with its element's bytes for each body that has it.</summary>
internal sealed class Part(ulong id, string name, ModFile? file)
{
    public readonly ulong Id = id;
    public readonly string Name = name;
    /// <summary>The mod's file it is, from the download or installed already; null for one of the game's own.</summary>
    public readonly ModFile? File = file;
    public readonly Dictionary<uint, byte[]> Element = [];
    /// <summary>It only brings materials and textures for the other parts, so it can't be left out.</summary>
    public bool Support;
}

/// <summary>One belt a download holds. <paramref name="Holsters"/>: the skeleton part that puts the pistol on the belt, one for both bodies or one for each; none
/// when the pistol stays at the thigh.</summary>
/// <param name="Folder">the download's folder it is in, which often names it; empty when it has none of its own</param>
internal sealed record Version(string From, string Folder, List<Part> Models, List<Part> Skeletons, List<Part> Holsters, bool WholeHolster, List<string> Notes)
{
    /// <summary>The holster as the player sees it: one thing, whether or not each body has its own.</summary>
    public Part? Holster => Holsters.FirstOrDefault();
    /// <summary>Where the download has several files for one thing: the version's own folder, by its path in the download, whose files count first (not those of a folder below it, which
    /// is another version's or an extra); empty for none.</summary>
    public string Own { get; init; } = "";
    /// <summary>Where several folders of the download have different files for one thing, the version is read once with each: this one's files count for it then, after those of
    /// <see cref="Own"/>, or before them when it lies below that folder. Null for none.</summary>
    public string? Home { get; init; }
    /// <summary>Every file it needs, whatever is left out.</summary>
    public string[] Paths { get; init; } = [];
    /// <summary><see cref="Home"/> by its path in the download, for the player, when the version has a folder of its own that lacks those files; else empty.</summary>
    public string Borrowed { get; init; } = "";
    /// <summary>The skeleton part with the pistol's place also holds what the belt's pouches hang from: it can't be left out.</summary>
    public bool HolsterHolds { get; init; }
    /// <summary>For a belt with <see cref="Choices"/>: the holster this version has, empty for the one with every part, which needs the author's own menu in the game.</summary>
    public string? Pick { get; init; }
    /// <summary>With that holster it has everything the author's menu can switch, not only what the menu shows at first: it needs that menu too.</summary>
    public bool Every { get; init; }
    /// <summary>Where the pistol goes with that holster, on the hips; null where the skeleton part has it already.</summary>
    public float[]? Place { get; init; }
    /// <summary>What makes two versions the same: the parts, from the same files.</summary>
    public string Same => string.Join('|', Models.Concat(Skeletons).Concat(Holsters).Select(p => $"{p.Id:X} {p.File?.Path}").Order(StringComparer.Ordinal).Concat(Paths));
}

/// <summary>Makes a belt download that replaces something of the game's (an eye colour, a face paint, a pair of pants) into one for a belt slot: the
/// download's own files are copied as they are, and only the table that names them is new. Some become changed copies (<see cref="Own"/>): skeleton parts, the
/// files of a belt that gets EDIT COLOR in place of the vest's colour, and those whose numbers something else uses for another content. Everything stays on the player's PC.
/// <para>Such a download brings a table of the game's with more in it. What a row names beyond the game's own row is one version of the belt: models, skeleton
/// parts, and tables that name more of them.</para></summary>
internal sealed class Converter
{
    const uint TableClass = TemplateRecord.BuildTableType, MaterialType = Looks.MaterialType, MeshType = Looks.MeshType;
    /// <summary>A file others take their materials from is no belt itself when its own model is only a stand-in to hang them on: such a one has 10 to 25 KB, and even
    /// the plainest belt more than a hundred.</summary>
    const int StandIn = 30_000;

    readonly string _folder;
    readonly OodleDecompressor _od;
    readonly ForgeFile[] _forges;
    readonly Looks _looks;
    readonly Dictionary<ulong, DatafileRecord> _game = [];
    readonly HashSet<ulong> _original = [];
    readonly List<(string Path, DatafileRecord Rec)> _tables = [];
    readonly List<ModFile> _files = [];
    readonly Dictionary<ulong, List<ModFile>> _byId = [];
    /// <summary>Of each file that was read: what each record names of the download's, its type, and whether it is a material in the belts' or the vest's colour.</summary>
    readonly Dictionary<ModFile, Dictionary<ulong, (HashSet<ulong> Names, uint Type, bool Own, bool Vest)>> _links = [];
    readonly Dictionary<ModFile, (bool OwnColour, bool VestColour, int Model, HashSet<uint> HungOn, bool Skeleton, bool Odd)> _about = [];      // (Odd: it has a record that this program can't change)
    /// <summary><see cref="Version.Own"/> and <see cref="Version.Home"/> of the version that is being read or was picked.</summary>
    (string Own, string? Home) _at = ("", null);
    /// <summary>Works on this version from now on.</summary>
    public void Use(Version v) { _at = (v.Own, v.Home); _place = v.Place is { } p ? ([.. v.Holsters.Where(h => h.File is not null).Select(h => (h.File!, h.Id))], p) : null; }
    /// <summary>The version's holsters, one for each body or one for both, that get the pistol in another place: copies of their files have it.</summary>
    (List<(ModFile File, ulong Id)> Of, float[] To)? _place;
    /// <summary>What to tell about the version being read.</summary>
    List<string> _notes = [];

    public readonly List<Version> Versions = [];
    /// <summary>Why a table of the download gave no version.</summary>
    public readonly List<string> Skipped = [];
    /// <summary>The files that neither the download nor the game has and versions were left out for; and by whom: a table and its row, 0 where the rows make one version together.</summary>
    readonly List<(ulong Id, bool Skeleton, string Table, int Row)> _missing = [];
    /// <summary>How many files are missing, when nothing else kept a version out; else 0.</summary>
    public int OnlyMissing { get; private set; }
    /// <summary>Files, by their names, that a version was left out for because the download has several different ones and none is the version's own.</summary>
    public readonly List<string> Unassigned = [];
    /// <summary>Folders in it with a belt this program has made ready for a slot: left out.</summary>
    public readonly List<string> Made = [];
    /// <summary>What to tell about the settings files of a belt's menu, before a version is picked.</summary>
    public readonly List<string> Menu = [];
    /// <summary>The mods' files in the player's patch forges, by their IDs, that the download doesn't have.</summary>
    readonly Dictionary<ulong, (ForgeFile Forge, ForgeEntry Entry)> _mods = [];
    /// <summary>Of those, what the versions read so far name.</summary>
    readonly HashSet<ulong> _wanted = [];

    static RefusalException No(string message, string? why = null) => new("DOWNLOAD", message, why, TextTable.ConvertNothing);
    static RefusalException Unread(Exception ex) => No(TextTable.StopDownloadUnread, RefusalException.Cause(ex));

    /// <param name="forges">the player's DataPC, DataPC_Resources, DataPC_patch_01 and DataPC_Resources_patch_01</param>
    public Converter(string folder, Looks looks, ForgeFile[] forges, OodleDecompressor od)
    {
        (_folder, _looks, _forges, _od) = (folder, looks, forges, od);
        // the game's own tables: DataPC.forge's, which mods seldom touch, then those only the patch has
        foreach (var f in new[] { forges[0], forges[2] })
        {
            if (f.Find(Recipe.Team) is { } e) foreach (var r in Datafile.Read(f, e, od).Recs.Where(r => r.Type == TableClass)) _game.TryAdd(r.Id, r);
            if (f == forges[0]) _original = [.. _game.Keys];
        }
        ReadFolder();
        foreach (var f in forges.Skip(2)) foreach (var e in f.Entries)
            if (e.Id > uint.MaxValue && !_byId.ContainsKey(e.Id) && !Recipe.Own(e.Id) && forges.Take(2).All(g => g.Find(e.Id) is null) && !GrbBelts.Others.GamesFile(e.Id)) _mods.TryAdd(e.Id, (f, e));
        // a download may name files it doesn't have and the game does: read again with those, as often as they name more of them
        for (int unread = Skipped.Count; ;)
        {
            FindVersions(); if (!Bring()) break;
            Versions.Clear(); Unassigned.Clear(); Skipped.RemoveRange(unread, Skipped.Count - unread); _missing.Clear(); _links.Clear(); _about.Clear(); _names.Clear();
        }
        // a line for each file, however many rows name it
        var files = _missing.GroupBy(m => m.Id).ToList(); OnlyMissing = Skipped.Count == 0 ? files.Count : 0;
        Skipped.AddRange(files.Select(g => TextTable.LeftMissing(g.Count(), g.First().Skeleton, $"0x{g.Key:X}", string.Join("; ", g.GroupBy(m => (m.Table, Row: m.Row > 0)).Select(t => t.Select(m => m.Row).ToList() switch
            { _ when !t.Key.Row => t.Key.Table, [var one] => TextTable.VersionRow(one, t.Key.Table), var rows => TextTable.VersionRows(App.Listed(rows, "0"), t.Key.Table) })))));
        var read = Versions.ToList(); Versions.Clear(); Versions.AddRange(read.SelectMany(Picked)); _place = null;
    }

    /// <summary>A mod has this file in the game, and the download has neither it nor a copy of it in another file.</summary>
    bool Lacks(ulong id) => _mods.ContainsKey(id) && !(_byId.TryGetValue(id, out var l) && l.Any(f => f.Id == id || f.Installed is null));

    /// <summary>The files wanted from the game put beside the download's; false when there were none.</summary>
    bool Bring()
    {
        bool any = false;
        foreach (var id in _wanted)
        {
            if (!_mods.Remove(id, out var at)) continue;
            // (one that can't be read stays what the game has, as before)
            try
            {
                var ids = IdsIn(at.Forge.Payload(at.Entry)); if (ids[0] != id) continue;
                // (two files may have one name there; in the path each has its number)
                string name = string.Concat(at.Entry.Name.Split(Path.GetInvalidFileNameChars())).TrimEnd('.', ' '); if (name.Length == 0) name = $"{id:X}"; Take(new ModFile(Path.Combine(at.Forge.Path, $"{id:X}", name + ".data"), name, ids) { Installed = at }); any = true;
            }
            catch (Exception ex) when (Bad(ex)) { }
        }
        _wanted.Clear(); return any;
    }

    void Take(ModFile f) { _files.Add(f); foreach (var id in f.Ids) { if (!_byId.TryGetValue(id, out var l)) _byId[id] = l = []; l.Add(f); } }

    /// <summary>The IDs of a datafile's records.</summary>
    List<ulong> IdsIn(byte[] b)
    {
        var first = new List<byte[]>(); long n = CompressedFileData.DecodeChunks(b, CompressedFileData.ReadBlocks(b, out _)[0], _od, first); var t = CompressedFileData.Join(first, n); int count = BitConverter.ToUInt16(t);
        if (count == 0 || 2 + 14 * count > t.Length) throw new InvalidDataException(TextTable.LeftNoRecords);
        return [.. Enumerable.Range(0, count).Select(i => U64(t, 2 + 14 * i))];
    }

    // ================= the download's files =================

    static string Plain(string path) => Regex.Replace(Path.GetFileNameWithoutExtension(path), @"^\d+_-_", "");

    void ReadFolder()
    {
        List<string> all;
        try { all = Directory.EnumerateFiles(_folder, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).Order(StringComparer.OrdinalIgnoreCase).ToList(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw No(TextTable.StopFolderUnread(_folder), ex.Message); }
        // belts this program made ready for a slot, lying among the downloads: no versions of the download, and named after a slot
        foreach (var d in all.Where(p => Path.GetFileName(p) == TextTable.FileInstall && FolderOf(p) != "" && Ours(p)).Select(p => Path.GetDirectoryName(p)!).ToList()) if (all.RemoveAll(p => Under(d, p)) > 0) Made.Add(Path.GetRelativePath(_folder, d));
        foreach (var p in all)
            try
            {
                if (p.EndsWith(".BuildTable", StringComparison.OrdinalIgnoreCase)) _tables.Add((p, FromFile(File.ReadAllBytes(p), Plain(p))));
                else if (p.EndsWith(".data", StringComparison.OrdinalIgnoreCase) && new FileInfo(p).Length is > 0 and < int.MaxValue)
                {
                    var b = File.ReadAllBytes(p); var f = new ModFile(p, Plain(p), IdsIn(b));
                    if (f.Id == Recipe.Team) { foreach (var r in Datafile.Read(f.Id, f.Name, Path.GetFileName(p), b, _od).Recs.Where(r => r.Type == TableClass && !(_game.TryGetValue(r.Id, out var g) && g.Bytes.AsSpan().SequenceEqual(r.Bytes)))) _tables.Add((p, r)); continue; }
                    Take(f);
                }
            }
            catch (Exception ex) when (ex is InvalidDataException or RefusalException or ArgumentException or IndexOutOfRangeException or IOException or UnauthorizedAccessException) { Skipped.Add(TextTable.LeftUnread(Path.GetRelativePath(_folder, p), RefusalException.Cause(ex))); }
        if (_tables.Count == 0 && Made.Count > 0) throw No(TextTable.StopOnlyMade(_folder));
        if (_tables.Count == 0)
            throw No($"{TextTable.StopNoBelt(_folder)} {(all.Any(a => Regex.IsMatch(a, @"\.(zip|rar|7z)$", RegexOptions.IgnoreCase)) ? TextTable.StopNoBeltZip : TextTable.StopNoBeltFolder)}",
                string.Join("; ", Skipped.Prepend("no .BuildTable that can be read")));
    }

    /// <summary>The HOW TO INSTALL that <see cref="Write"/> has put beside a belt for a slot.</summary>
    static bool Ours(string path) { try { return Regex.IsMatch(File.ReadLines(path).FirstOrDefault() ?? "", "^" + TextTable.InstallTitle(".+", @"BELT SLOT \d\d") + "$"); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; } }

    /// <summary>A record from the file a mod tool unpacks it to: the record from its byte after the name on; the name is the file's.</summary>
    public static DatafileRecord FromFile(byte[] file, string name)
    {
        if (file.Length < 13 || file[0] != 0 || U32(file, 9) != TableClass) throw new InvalidDataException(TextTable.LeftNoTable);
        name = Regex.Replace(name, "[^ -~]", "_"); if (name.Length == 0) name = "Table";
        byte[] rec = [.. new byte[12], .. System.Text.Encoding.ASCII.GetBytes(name), .. file];
        W32(rec, 0, TableClass); W32(rec, 8, (uint)name.Length);
        return new DatafileRecord { Id = U64(file, 1), Type = TableClass, Name = name, Bytes = TemplateRecord.SetLen(rec) };
    }

    /// <summary>Of several with one ID, the one nearest to <paramref name="to"/> in the folders: downloads with alternatives keep each in a folder of its own, or
    /// the usual one beside and the others in folders below.</summary>
    T? Nearest<T>(string to, IEnumerable<T> of, Func<T, string> path, Func<T, T, bool> same) where T : class
    {
        var l = Nearby(to, of, path, null);
        if (l.Skip(1).Any(x => !same(l[0], x))) throw new Unlike([.. l.Select(path)]);
        return l.FirstOrDefault();
    }

    /// <summary>The download has several files for one thing, with other contents and equally near.</summary>
    sealed class Unlike(string[] paths) : ArgumentException(TextTable.LeftDifferent(Path.GetFileName(paths[0]))) { public readonly string[] Paths = paths; }

    /// <summary>A version names files that neither the download nor the game has.</summary>
    sealed class Lacking(IReadOnlyCollection<(ulong Id, bool Skeleton)> files) : ArgumentException { public readonly IReadOnlyCollection<(ulong Id, bool Skeleton)> Files = files; }

    static bool Under(string folder, string path) => path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <summary>The folders in which these files' paths part: those of the versions they belong to.</summary>
    List<string> Homes(string[] paths)
    {
        var l = paths.Select(p => Path.GetRelativePath(_folder, p).Split('\\', '/')).ToList(); int n = 0;
        while (l.All(p => p.Length > n + 1 && string.Equals(p[n], l[0][n], StringComparison.OrdinalIgnoreCase))) n++;
        return [.. l.Select(p => Path.Combine([_folder, .. p[..Math.Min(n + 1, p.Length - 1)]])).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Those that stand equally near; where the version's own folder has any, only that one's count. Then those that <paramref name="first"/> prefers.</summary>
    List<T> Nearby<T>(string to, IEnumerable<T> of, Func<T, string> path, Func<T, bool>? first)
    {
        var all = of.ToList(); var its = _at.Home is { } home ? all.Where(x => Under(home, path(x))).ToList() : [];
        // (a version's folder below the table's is the one that says more)
        bool below = its.Count > 0 && Under(Path.Combine(_folder, _at.Own), _at.Home!);
        if (!below && _at.Own != "" && all.Where(x => string.Equals(FolderOf(path(x)), _at.Own, StringComparison.OrdinalIgnoreCase)).ToList() is { Count: > 0 } own) all = own;
        else if (its.Count > 0) all = its;
        static string[] Parts(string p) => Path.GetDirectoryName(p)!.Split('\\', '/');
        var here = Parts(to);
        var l = all.Select(x => (X: x, Dir: Parts(path(x)))).Select(x => (x.X, Same: here.Zip(x.Dir).TakeWhile(q => string.Equals(q.First, q.Second, StringComparison.OrdinalIgnoreCase)).Count(), x.Dir.Length))
            .Select(x => (x.X, Near: (-x.Same, x.Length - x.Same, first is null || first(x.X) ? 0 : 1))).OrderBy(x => x.Near).ToList();
        return l.TakeWhile(x => x.Near == l[0].Near).Select(x => x.X).ToList();
    }

    static bool SameFile(ModFile a, ModFile b) => a.Size == b.Size && a.Bytes().AsSpan().SequenceEqual(b.Bytes());

    /// <summary>For the files of the download that stand for the same thing as one of those used and aren't among them: a sentence that says so for each two of its folders, and
    /// the files' names for details.txt.</summary>
    /// <param name="files">what <see cref="Needs"/> gave</param>
    public List<string> Others(List<ModFile> files)
    {
        var two = files.SelectMany(used => _byId[used.Id].Where(o => o.Id == used.Id && !files.Contains(o) && !SameFile(o, used)).Select(o => (Used: used, Other: o))).ToList(); var words = Words.Of(files.Select(f => f.Name));
        string In(ModFile f) => Path.GetDirectoryName(Path.GetRelativePath(_folder, f.Path)) is { Length: > 0 } d ? d : TextTable.WordTop;
        // the other ones belong to a version of the list, or to none: then only the player can put them in the place of these
        bool Listed(ModFile f) => Versions.Any(v => v.Paths.Contains(f.Path));
        return [.. two.GroupBy(q => (Used: In(q.Used), Other: In(q.Other))).Select(g => TextTable.NoteTwoFiles(string.Join(", ", g.Select(q => words[q.Used.Name]).Distinct().Order(StringComparer.Ordinal)), g.Key.Used, g.Key.Other) + " " + (g.All(q => Listed(q.Other)) ? TextTable.NoteTwoFilesListed : TextTable.NoteTwoFilesReplace)).Order(StringComparer.OrdinalIgnoreCase),
            .. two.Select(q => Formats.Note.Quiet(TextTable.DetailsTwoFiles(Path.GetRelativePath(_folder, q.Used.Path), Path.GetRelativePath(_folder, q.Other.Path)))).Order(StringComparer.OrdinalIgnoreCase)];
    }

    ModFile? FileOf(ulong id, string near) => FilesOf(id, near).FirstOrDefault();

    /// <summary>The file of an ID: the one whose own it is, else those nearest that have a record of that ID (parts often each bring a copy of one material).</summary>
    List<ModFile> FilesOf(ulong id, string near) => !_byId.TryGetValue(id, out var l) ? []
        : Nearby(near, Counting(l), f => f.Path, f => f.Id == id).GroupBy(f => f.Id).Select(g => Nearest(near, g, f => f.Path, SameFile)!).ToList();

    /// <summary>The download's files count before those from the game, wherever they are, also one with no more than a copy of the record in it: the game's may be another version's.</summary>
    static List<ModFile> Counting(List<ModFile> l) => l.Where(f => f.Installed is null).ToList() is { Count: > 0 } mine ? mine : l;

    DatafileRecord? TableOf(ulong id, string near) => Nearest(near, _tables.Where(t => t.Rec.Id == id).Select(t => Tuple.Create(t.Path, t.Rec)), t => t.Item1, (a, b) => a.Item2.Bytes.AsSpan().SequenceEqual(b.Item2.Bytes))?.Item2 ?? _game.GetValueOrDefault(id);

    // ================= the versions =================

    readonly record struct Element(uint Slot, uint Class, ulong Id, byte[] Raw);

    static List<Element> Elements(byte[] x, TemplateRecord.CaseEntry c) => TemplateRecord.ElementSpans(x, c).Zip(c.Elements).Select(e => new Element(e.First.Slot, U32(x, e.First.Off + 4), e.Second.Id, x[e.First.Off..(e.First.Off + e.First.Len)])).ToList();

    void FindVersions()
    {
        var bodies = _looks.Bodies.Select(b => b.Key).ToList();
        // a table that another table of the download names is a part of that one
        var inner = new HashSet<ulong>();
        foreach (var (_, r) in _tables) try { foreach (var c in TemplateRecord.Cases(r.Bytes)) foreach (var e in Elements(r.Bytes, c)) if (e.Class == TableClass) inner.Add(e.Id); } catch (Exception ex) when (Bad(ex)) { }
        var all = new List<Version>();
        // (the player's patch may hold the download's own tables already, so only DataPC.forge says that a table is the game's)
        foreach (var (path, r) in _tables.Where(t => _original.Contains(t.Rec.Id) || !inner.Contains(t.Rec.Id)))
        {
            string where = $"'{r.Name}' ({Path.GetRelativePath(_folder, path)})";
            try
            {
                var b = _original.Contains(r.Id) ? _game[r.Id] : null;
                var rows = TemplateRecord.Cases(r.Bytes); var was = b is null ? [] : TemplateRecord.Cases(b.Bytes).DistinctBy(c => c.Lone).ToDictionary(c => c.Lone, c => Elements(b.Bytes, c));
                var known = was.Values.SelectMany(e => e).Select(e => e.Id).ToHashSet();
                // the replaced item's own look: what stands where the game's row has its model
                var look = rows.Where(c => was.ContainsKey(c.Lone)).SelectMany(c => Elements(r.Bytes, c).Where(e => e.Class == Recipe.VisualClass && was[c.Lone].Any(w => w.Slot == e.Slot && w.Class == e.Class))).Select(e => e.Id).ToHashSet();
                void Try(int row, Func<Dictionary<uint, List<Element>>> by)
                {
                    string from = row == 0 ? where : TextTable.VersionRow(row, where);
                    void Without(string folder, Exception ex)
                    { if (ex is Lacking l) _missing.AddRange(l.Files.Select(f => (f.Id, f.Skeleton, where + folder, row))); else Skipped.Add(TextTable.LeftTable(from + folder, RefusalException.Cause(ex))); }
                    // the folder of the version the table belongs to; a version made of the usual files and a folder of replacements takes what that folder has from there
                    string own = FolderOf(path);
                    // read to the end: what its files name may be there several times as well as what the table names
                    Version? One(string? home)
                    {
                        _notes = []; _at = (own, home);
                        return Make(from, by(), path) is { } v ? v with { Own = own, Home = home, Paths = [.. Reach(v.Models.Concat(v.Skeletons).Concat(v.Holsters)).Select(f => f.Path).Order(StringComparer.Ordinal)] } : null;
                    }
                    try { if (One(null) is { } v) all.Add(v); }
                    catch (Unlike ex)
                    {
                        var homes = Homes(ex.Paths); var l = new List<(string Home, Version V)>();
                        void Left(string h, string why, string file) { Skipped.Add(TextTable.LeftTable($"{from}, {Path.GetRelativePath(_folder, h)}", why)); Unassigned.Add(Plain(file)); }
                        foreach (var h in homes)
                            try { if (One(h) is { } v) l.Add((h, InFolder(v, h))); }
                            catch (Unlike e) { Left(h, e.Message, e.Paths[0]); }
                            catch (Exception e) when (Bad(e)) { Without($", {Path.GetRelativePath(_folder, h)}", e); }
                        // a part of the row's that only one of the folders has says whose the row is; without one it goes with each of them
                        var sure = homes.Where(h => l.Any(x => x.V.Models.Concat(x.V.Skeletons).Concat(x.V.Holsters).Select(p => p.File).OfType<ModFile>().Any(f => Under(h, f.Path) && !homes.Any(o => o != h && _byId[f.Id].Any(g => Under(o, g.Path)))))).ToList();
                        if (sure.Count == 1 && l.Any(x => x.Home == sure[0])) l.RemoveAll(x => x.Home != sure[0]);
                        // a folder beside those with other files for the same things, but without this one: it may be a version too, and nothing says with which of them. Not one with a
                        // table of its own, which is read for itself, or with files that the versions share.
                        else if (Under(_folder, homes[0]))
                        {
                            var used = l.SelectMany(x => x.V.Paths).ToHashSet();
                            foreach (var d in Directory.EnumerateDirectories(Path.GetDirectoryName(homes[0])!).Where(d => !homes.Contains(d, StringComparer.OrdinalIgnoreCase) && !used.Any(u => Under(d, u)) && !_tables.Any(t => Under(d, t.Path))))
                                if (_files.Any(f => Under(d, f.Path) && _byId[f.Id].Any(g => g.Id == f.Id && used.Contains(g.Path) && !SameFile(f, g)))) Left(d, ex.Message, ex.Paths[0]);
                        }
                        all.AddRange(l.Select(x => x.V));
                    }
                    catch (Exception ex) when (Bad(ex)) { Without("", ex); }
                    finally { _at = ("", null); }
                }
                List<Element> More(TemplateRecord.CaseEntry c, uint body) =>Flat(Elements(r.Bytes, c).Where(e => was.TryGetValue(c.Lone, out var w) ? !w.Any(q => q.Slot == e.Slot && (q.Id == e.Id || q.Class == Recipe.VisualClass)) && !(e.Class == TableClass && known.Contains(e.Id)) : !known.Contains(e.Id)), body, path, 0).Where(e => !look.Contains(e.Id)).ToList();
                // the rows for one body each are one version together; any other row is one for both
                var pair = bodies.Select(k => rows.Where(c => c.Keys.SequenceEqual([k])).ToList()).ToList();
                if (pair.Any(l => l.Count > 1)) Skipped.Add(TextTable.LeftTable(where, TextTable.LeftSeveralRows));
                else if (pair.Any(l => l.Count == 1)) Try(0, () => bodies.Zip(pair).Where(q => q.Second.Count == 1).ToDictionary(q => q.First, q => More(q.Second[0], q.First)));
                foreach (var (c, i) in rows.Select((c, i) => (c, i)).Where(q => !pair.Any(l => l.Contains(q.c)))) Try(i + 1, () => bodies.ToDictionary(k => k, k => More(c, k)));
                if (TemplateRecord.Occurrences32(r.Bytes, TemplateRecord.CaseClass).Count - rows.Count is > 0 and var odd) Skipped.Add(TextTable.LeftTable(where, TextTable.LeftOddRows(odd)));
            }
            catch (Exception ex) when (Bad(ex)) { Skipped.Add(TextTable.LeftTable(where, RefusalException.Cause(ex))); }
        }
        var models = all.SelectMany(v => v.Models).Where(p => p.File is not null).Select(p => p.File!).ToHashSet();
        try
        {
            var named = new HashSet<ModFile>(); foreach (var v in all) { Use(v); foreach (var o in v.Models.Select(p => p.File).OfType<ModFile>()) named.UnionWith(Names(o).Where(f => f != o)); }
            _at = ("", null); var support = models.Where(f => named.Contains(f) && _about[f].Model < StandIn).ToHashSet();
            foreach (var p in all.SelectMany(v => v.Models)) p.Support = p.File is not null && support.Contains(p.File);
        }
        catch (Exception ex) when (Bad(ex)) { throw Unread(ex); }
        foreach (var v in all.Where(v => v.Models.All(p => p.Support))) Skipped.Add(TextTable.LeftTable(v.From, TextTable.LeftMaterials(string.Join(", ", v.Models.Select(p => p.Name)))));
        Versions.AddRange(all.Where(v => v.Models.Any(p => !p.Support)).DistinctBy(v => v.Same));
        _place = null;
    }

    /// <summary>The settings files in the game folder, read once.</summary>
    List<(string Path, string Text)>? _menus;

    /// <summary>A belt whose table names every part it can have at once, by its author's settings files (<see cref="Choices"/>): a version for each holster, everything else as the author has it
    /// picked; then, for who has that author's menu in the game, one for each holster with everything else that the menu can switch, and the one with all of them. Any other belt stays as it is.</summary>
    IEnumerable<Version> Picked(Version v)
    {
        var seen = v.Models.Where(p => !p.Support).Select(p => p.Name).Distinct().ToList(); Choices? c = null;
        // the settings files nearest to the version's own: another belt's may lie beside
        try { for (var d = Path.Combine(_folder, v.Folder); c is null; d = Path.GetDirectoryName(d)!) { c = Choices.Read(d, seen); if (d.Length <= _folder.Length) break; } }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        void Tell(string what) { if (!Menu.Contains(what)) Menu.Add(what); }
        bool may = false;
        if (c is null || c.Holsters.Count == 0)
            try
            {
                string game = Path.GetDirectoryName(_forges[0].Path)!; var (there, at, other) = Choices.InGame(_menus ??= Choices.AllInGame(game, _folder), seen); may = other;
                if (there is not null && (c is null || there.Holsters.Count > 0)) { c = there; if (c.Holsters.Count > 0) Tell(TextTable.NoteMenuInGame(Path.GetRelativePath(game, at))); }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        if (c is null || c.Holsters.Count == 0)
        {
            // several holsters of the mod's own, and no telling which parts go with which: said, or the player would take them all for one belt
            var said = Words.Of(seen); var several = v.Models.Where(p => !p.Support && p.File is not null && p.Name.Contains("holster", StringComparison.OrdinalIgnoreCase)).Select(p => said[p.Name]).Distinct().ToList();
            if (several.Count > 1) v = v with { Notes = [.. v.Notes, TextTable.NoteAllHolsters(string.Join(", ", several)) + (c is null && may ? " " + TextTable.NoteMenuWhich : "")] };
            if (c is null) return [v];
        }
        // (its skeleton stays the author's own, whatever holster the menu shows)
        var whole = c.MovesPistol && v.Holster is not null ? v with { Notes = [.. v.Notes, TextTable.NoteWholePlace] } : v; if (c.Holsters.Count == 0) return [whole];
        if (c.NoPlaces && v.Holster is not null) Tell(TextTable.NoteNoPlaces);
        var l = new List<Version>();
        foreach (var (h, every) in c.Holsters.Select(h => (h, false)).Concat(c.Holsters.Select(h => (h, true))))
        {
            var (shown, unsure) = c.With(h, seen, every); var models = v.Models.Where(p => p.Support || shown.Contains(p.Name)).ToList(); if (models.All(p => p.Support)) continue;
            var words = Words.Of(seen); var notes = new List<string>(v.Notes); var gone = seen.Where(m => !shown.Contains(m)).ToList();
            // (all of them by name: which part goes with which choice is told by names, and the player sees at once when one is missing)
            string left = string.Join(", ", gone.Select(m => words[m]));
            if (every) notes.Add(gone.Count > 0 ? TextTable.NoteEvery(left) : TextTable.NoteEveryAll); else if (gone.Count > 0) notes.Add(TextTable.NotePicked(left));
            // (the menu switches those too)
            if (!every && unsure.Count > 0) notes.Add(TextTable.NoteUnsure(string.Join(", ", unsure.Select(u => words[u]))));
            var place = c.Place(h, out bool off); if (v.Holster is null) place = null; Version one;
            try
            {
                // tried here: a version that can't have its pistol where it belongs says so before it is picked
                if (place is not null && (v.Holsters.Any(q => q.File is not { } f || Datafile.Read(f.Id, f.Name, "the download", f.Bytes(), _od).Find(q.Id) is not { } r || Skeleton.Moved(r.Bytes, Choices.Hips, place) is null))) { place = null; off = true; }
                // (with the menu in the game, the other choice still moves the pistol)
                if (off && v.Holster is not null && !(every && place is not null)) notes.Add(place is null ? TextTable.NoteNoPlace : TextTable.NoteOtherPlace);
                one = v with { Models = models, Pick = h, Every = every, Place = place, Notes = notes, HolsterHolds = Hang(models.Select(p => p.File), v.Holsters.SelectMany(Bones)) };
            }
            catch (Exception ex) when (Bad(ex)) { Skipped.Add(TextTable.LeftTable($"{v.From}, {h}", RefusalException.Cause(ex))); continue; }
            l.Add(one);
        }
        return [.. l, whole with { Pick = "" }];
    }

    /// <summary>A version whose files come from <paramref name="home"/>: that is its folder, unless it has another with files of its own.</summary>
    Version InFolder(Version v, string home)
    {
        string rel = Path.GetRelativePath(_folder, home), own = Path.Combine(_folder, v.Folder);
        return v.Folder != "" && !Under(own, home) && own != home && _files.Any(f => Under(own, f.Path)) ? v with { Borrowed = rel } : v with { Folder = rel };
    }

    /// <summary>The folder of the download, by its path in it, that holds what a mod tool's unpacked folders do, this table among it: a version's, where there are several.</summary>
    string FolderOf(string table) => Path.Combine([.. Path.GetRelativePath(_folder, table).Split('\\', '/')[..^1].TakeWhile(d => !d.StartsWith("DataPC", StringComparison.OrdinalIgnoreCase) && !d.Contains("TEAMMATE_Template", StringComparison.OrdinalIgnoreCase))]);

    static bool Bad(Exception ex) => ex is InvalidDataException or ArgumentException or IndexOutOfRangeException or KeyNotFoundException or RefusalException or IOException;

    int _flat;      // the elements seen by the last Flat
    /// <summary>The models and skeleton parts of elements, tables replaced by what their row for the body names.</summary>
    IEnumerable<Element> Flat(IEnumerable<Element> of, uint body, string near, int depth)
    {
        if (depth > 4) throw new InvalidDataException(TextTable.LeftCircle);
        if (depth == 0) _flat = 0;
        foreach (var e in of)
            if (++_flat > 5_000) throw new InvalidDataException(TextTable.LeftCircle);      // a few tables that each name the next one 60 times would fill the PC's memory
            else if (e.Id is 0 or Recipe.ThighHolster or Recipe.ThighRig || _looks.Bodies.Any(b => b.Skeleton == e.Id)) continue;   // what every character has, and the pants draw
            else if (e.Class is Recipe.VisualClass or Recipe.SkeletonClass) yield return e;
            else if (e.Class == TableClass && _looks.Bodies.All(b => b.Body != e.Id))
            {
                if (TableOf(e.Id, near) is not { } t) { Note(TextTable.NotePartMissing); Note(Formats.Note.Quiet(TextTable.DetailsNoTable(Path.GetFileName(near), $"0x{e.Id:X}"))); continue; }
                var rows = TemplateRecord.Cases(t.Bytes);
                if (rows.Count == 0 && _tables.Any(q => q.Rec.Id == t.Id)) Note(Formats.Note.Quiet(TextTable.DetailsEmptyTable(t.Name)));
                var mine = rows.Where(c => c.Keys.Contains(body)).ToList(); if (mine.Count == 0) mine = rows.Where(c => c.Keys.Count == 0).ToList();
                if (mine.Count > 1) throw new InvalidDataException(TextTable.LeftTableRows(t.Name, mine.Count));
                if (mine.Count == 1) foreach (var q in Flat(Elements(t.Bytes, mine[0]), body, near, depth + 1)) yield return q;
            }
    }

    void Note(string what) { if (!_notes.Contains(what)) _notes.Add(what); }

    Version? Make(string from, Dictionary<uint, List<Element>> by, string near)
    {
        if (by.Values.All(l => l.All(e => e.Class != Recipe.VisualClass))) return null;
        // a body the download has nothing for gets the other's
        foreach (var k in _looks.Bodies.Select(b => b.Key).Where(k => !by.TryGetValue(k, out var l) || l.All(e => e.Class != Recipe.VisualClass)).ToList())
        { by[k] = by.Values.First(l => l.Any(e => e.Class == Recipe.VisualClass)); Note(k == _looks.Bodies[0].Key ? TextTable.NoteFemaleOnly : TextTable.NoteMaleOnly); }
        var parts = new List<(uint Class, Part Part)>(); var asModel = new HashSet<Part>();
        foreach (var (k, l) in by)
            foreach (var e in l)
            {
                var p = parts.Find(q => q.Part.Id == e.Id).Part;
                if (p is null)
                {
                    var f = FileOf(e.Id, near); string? game = _forges.Select(g => g.Find(e.Id)?.Name).FirstOrDefault(n => n is not null);
                    if (Lacks(e.Id)) _wanted.Add(e.Id);
                    // (with everything else that is missing, so that the player can look for all of it at once. Not before this place: the parts in front of it may have other files in the versions' own
                    // folders, or lead to files that only the game has. And alone while the row names such a file that isn't read yet: the others may be in there)
                    if (f is null && game is null) { var row = by.Values.SelectMany(q => q).ToList(); _wanted.UnionWith(row.Select(q => q.Id).Where(Lacks)); throw new Lacking([.. (row.Any(q => Lacks(q.Id)) ? [e] : row.Where(q => !_byId.ContainsKey(q.Id) && _forges.All(g => g.Find(q.Id) is null)).DistinctBy(q => q.Id)).Select(q => (q.Id, q.Class != Recipe.VisualClass))]); }
                    // some tables name a skeleton part where a model stands: it is what the pouches hang from all the same, and no part to leave out
                    uint kind = f is not null ? Links(f).GetValueOrDefault(e.Id).Type : _forges.Select(g => g.Find(e.Id)?.Type).FirstOrDefault(t => t is not null) ?? 0;
                    parts.Add((kind == Recipe.SkeletonClass ? kind : e.Class, p = new Part(e.Id, f?.Name ?? game!, f))); if (kind == Recipe.SkeletonClass && e.Class != kind) asModel.Add(p);
                }
                p.Element[k] = e.Raw;
            }
        var skeletons = parts.Where(p => p.Class == Recipe.SkeletonClass).Select(p => p.Part).ToList();
        var holsters = skeletons.Select(p => (Part: p, Bones: Bones(p))).Where(p => p.Bones.Contains(Skeleton.PistolBone)).ToList();
        // of two with the pistol's place, the one that the table names as a skeleton part is the holster
        if (by.Keys.Any(k => holsters.Count(h => h.Part.Element.ContainsKey(k)) > 1) && holsters.Any(h => !asModel.Contains(h.Part))) holsters.RemoveAll(h => asModel.Contains(h.Part));
        if (by.Keys.Any(k => holsters.Count(h => h.Part.Element.ContainsKey(k)) > 1)) throw new InvalidDataException(TextTable.LeftHolsters(holsters.Count, string.Join(", ", holsters.Select(h => h.Part.Name))));
        return new Version(from, FolderOf(near),parts.Where(p => p.Class == Recipe.VisualClass).Select(p => p.Part).OrderBy(p => p.File is null).ToList(), skeletons.Where(p => holsters.All(h => h.Part != p)).ToList(),
            holsters.Select(h => h.Part).ToList(), holsters.All(h => Skeleton.ThighBones.All(h.Bones.Contains)), _notes) { HolsterHolds = Hang(parts.Where(p => p.Class == Recipe.VisualClass).Select(p => p.Part.File), holsters.SelectMany(h => h.Bones)) };
    }

    /// <summary>One of these models hangs on one of these bones, those aside that the game's own holster and every body have.</summary>
    bool Hang(IEnumerable<ModFile?> models, IEnumerable<uint> bones)
    {
        var own = bones.Except(Skeleton.ThighBones).ToHashSet(); if (own.Count == 0) return false;
        foreach (var (f, e) in _looks.Bodies.Select(b => _forges.Select(f => (F: f, E: f.Find(b.Skeleton))).FirstOrDefault(x => x.E is not null)).Where(x => x.E is not null)) own.ExceptWith(Datafile.Read(f, e!, _od).Recs.SelectMany(r => Skeleton.Bones(r.Bytes)));
        return models.OfType<ModFile>().Any(f => { Links(f); return _about[f].HungOn.Overlaps(own); });
    }

    /// <summary>The bones of a skeleton part, wherever it stands.</summary>
    HashSet<uint> Bones(Part p)
    {
        Datafile Games() { var f = _forges.First(g => g.Find(p.Id) is not null); return Datafile.Read(f, f.Find(p.Id)!, _od); }
        var d = p.File is { } m ? Datafile.Read(m.Id, m.Name, "the download", m.Bytes(), _od) : Games();
        var x = d.Find(p.Id)?.Bytes ?? throw new InvalidDataException(TextTable.LeftSkeleton(p.Name));
        return Skeleton.Bones(x);
    }

    /// <summary>What a file's records name of the download's, record by record.</summary>
    Dictionary<ulong, (HashSet<ulong> Names, uint Type, bool Own, bool Vest)> Links(ModFile f)
    {
        if (_links.TryGetValue(f, out var done)) return done;
        var res = new Dictionary<ulong, (HashSet<ulong>, uint, bool, bool)>(); var low = new bool[1 << 16]; bool own = false, vest = false, skeleton = false, odd = false; int model = 0; var on = new HashSet<uint>();
        foreach (var id in _byId.Keys.Concat(_mods.Keys)) low[(ushort)id] = true;
        foreach (var r in Datafile.Read(f.Id, f.Name, "the download", f.Bytes(), _od).Recs)
        {
            var x = r.Bytes; var names = new HashSet<ulong>(); bool material = r.Type == MaterialType, o1 = material && Looks.InBeltsColour(x), v1 = material && Looks.ToBelts(x) is not null;
            for (int o = 0; o + 8 <= x.Length; o++) if (low[x[o] | x[o + 1] << 8] && U64(x, o) is var v && v != r.Id) { if (_byId.ContainsKey(v)) names.Add(v); if (Lacks(v)) _wanted.Add(v); }
            own |= o1; vest |= v1; odd |= r.Opaque; skeleton |= r.Type == Recipe.SkeletonClass && !r.Opaque && Skeleton.HasNumber(x); if (r.Type == MeshType) { model = Math.Max(model, x.Length); on.UnionWith(Skeleton.HungOn(x)); }
            if (!res.TryAdd(r.Id, (names, r.Type, o1, v1))) res[r.Id].Item1.UnionWith(names);
        }
        _about[f] = (own, vest, model, on, skeleton, odd);
        return _links[f] = res;
    }

    /// <summary>The download's other files a file's records name.</summary>
    HashSet<ModFile> Names(ModFile f)
    {
        var key = (f, $"{_at.Own}|{_at.Home}"); if (_names.TryGetValue(key, out var done)) return done;
        var own = f.Ids.ToHashSet(); return _names[key] = [.. Links(f).Values.SelectMany(r => r.Names).Distinct().Where(i => !own.Contains(i)).SelectMany(i => FilesOf(i, f.Path))];
    }
    readonly Dictionary<(ModFile, string), HashSet<ModFile>> _names = [];

    // ================= the slot's version =================

    /// <summary>Every file of the download the parts need, those they name in turn included.</summary>
    public List<ModFile> Needs(IEnumerable<Part> parts) { try { return Reach(parts); } catch (Exception ex) when (Bad(ex)) { throw Unread(ex); } }

    List<ModFile> Reach(IEnumerable<Part> parts)
    {
        var l = new List<ModFile>(); var next = new Queue<ModFile>(parts.Select(p => p.File).OfType<ModFile>());
        while (next.TryDequeue(out var f)) if (!l.Contains(f)) { l.Add(f); foreach (var n in Names(f)) next.Enqueue(n); }
        return l;
    }

    /// <summary>Whether these parts take a colour of their own by EDIT COLOR, and whether some of their materials follow the vest's, so that they can be given the belts'; neither:
    /// fixed colours. Only the materials the parts lead to count: a file may come along for one texture, with the materials of a part that was left out.</summary>
    /// <param name="parts">those that can be seen, after <see cref="Needs"/> of them</param>
    public (bool Own, bool Vest) Colour(IEnumerable<Part> parts)
    {
        // parts whose materials can't be followed that way: whatever is in their files
        if (Traced(parts) is { } t) return t; var files = Reach(parts); return (files.Any(f => _about[f].OwnColour), files.Any(f => _about[f].VestColour));
    }

    /// <summary>The same by the parts' own materials alone; null when none can be followed to.</summary>
    public (bool Own, bool Vest)? Traced(IEnumerable<Part> parts)
    {
        var seen = new HashSet<(ModFile, ulong)>(); var next = new Queue<(ModFile File, ulong Id)>(parts.Where(p => p.File is not null).Select(p => (p.File!, p.Id))); bool any = false, own = false, vest = false;
        while (next.TryDequeue(out var q))
        {
            if (!seen.Add(q) || !Links(q.File).TryGetValue(q.Id, out var r)) continue;
            any |= r.Type == MaterialType; own |= r.Own; vest |= r.Vest;
            foreach (var id in r.Names) if (q.File.Ids.Contains(id)) next.Enqueue((q.File, id)); else foreach (var g in FilesOf(id, q.File.Path)) next.Enqueue((g, id));
        }
        return any ? (own, vest) : null;
    }

    /// <summary>The content of each of a file's records: two files may use one number for different things.</summary>
    Dictionary<ulong, ulong> Prints(ModFile f)
    {
        if (_prints.TryGetValue(f.Path, out var done)) return done;
        var l = new Dictionary<ulong, ulong>(); foreach (var r in Datafile.Read(0, f.Name, "the download", f.Bytes(), _od).Recs) l.TryAdd(r.Id, Xxh64.Hash(r.Bytes));
        return _prints[f.Path] = l;
    }
    readonly Dictionary<string, Dictionary<ulong, ulong>> _prints = new(StringComparer.OrdinalIgnoreCase);

    static bool Clash(Dictionary<ulong, ulong> a, Dictionary<ulong, ulong> b) => a.Any(r => b.TryGetValue(r.Key, out ulong o) && o != r.Value);

    /// <summary>Files outside the download that hold a record with one of these numbers: those made ready for other slots, those in the player's unpacked folder (a belt may be
    /// there and not in the game yet), and those of the two patches in the game.</summary>
    /// <returns>their numbers, and the content of each record; null for a file that can't be read as a whole</returns>
    List<(ulong[] Ids, Lazy<Dictionary<ulong, ulong>?> Prints)> Elsewhere(IEnumerable<string> made, IEnumerable<string> folders, HashSet<ulong> numbers)
    {
        // one that something has open could use one of these numbers too: passed over, two belts could get mixed up in the game
        List<(T Of, ulong[] Ids)> See<T>(IEnumerable<T> of, Func<T, Stream> start, Func<T, string> path)
        {
            var l = new System.Collections.Concurrent.ConcurrentBag<(T, ulong[])>();
            ForgeFile.Each(of, x =>
            {
                for (int tries = 1; ; tries++)
                    try { using var s = start(x); if (Unpacked.IdsOf(s, _od) is { Length: > 0 } ids) l.Add((x, ids)); return; }
                    catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return; }       // gone by now
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    { if (tries == 5) throw new RefusalException("BUSY", TextTable.StopCantOpen(Path.GetFileName(path(x))), $"{path(x)}: {ex.Message}", TextTable.ConvertNothing); Thread.Sleep(500); }      // a virus scanner may be at it
                    catch (Exception ex) when (Bad(ex)) { return; }     // no datafile: a manifest, or a broken file
            });
            return [.. l];
        }
        static Dictionary<ulong, ulong>? Read(Func<Dictionary<ulong, ulong>> prints) { try { return prints(); } catch (Exception ex) when (Bad(ex) || ex is UnauthorizedAccessException) { return null; } }
        var files = See(made, File.OpenRead, p => p);
        // of the files with one ID the lowest number counts, the others never get into the game; which of two with that number, nobody knows
        foreach (var d in folders) files.AddRange(See(Directory.EnumerateFiles(d, "*.data"), File.OpenRead, p => p).GroupBy(x => x.Ids[0]).SelectMany(g => { var least = g.Min(x => Unpacked.Number(x.Of) ?? 0); return g.Where(x => (Unpacked.Number(x.Of) ?? 0) == least); }));
        return [.. files.Where(x => numbers.Overlaps(x.Ids)).Select(x => (x.Ids, new Lazy<Dictionary<ulong, ulong>?>(() => Read(() => Prints(At(x.Of)))))),
            .. _forges.Skip(2).SelectMany(g => See(g.Entries, g.Start, _ => g.Path).Where(x => numbers.Overlaps(x.Ids)).Select(x => (x.Ids, new Lazy<Dictionary<ulong, ulong>?>(() => Read(() => Prints(g, x.Of))))))];
    }

    /// <summary>A file by its path alone.</summary>
    static ModFile At(string path) => new(path, Plain(path), []);

    Dictionary<ulong, ulong> Prints(ForgeFile g, ForgeEntry e) => Datafile.Read(g, e, _od).Recs.GroupBy(r => r.Id).ToDictionary(r => r.Key, r => Xxh64.Hash(r.First().Bytes));

    /// <summary>Something else uses a number of this file, or of a record in it, for another content: another version in the download, a file <paramref name="elsewhere"/>, or
    /// a file of the game's own with this number.</summary>
    bool Clashes(ModFile f, List<(ulong[] Ids, Lazy<Dictionary<ulong, ulong>?> Prints)> elsewhere)
    {
        var mine = Prints(f);
        return f.Ids.SelectMany(i => _byId[i]).Distinct().Any(o => o != f && Clash(mine, Prints(o))) || elsewhere.Any(o => o.Ids.Intersect(f.Ids).Any() && (o.Prints.Value is not { } theirs || Clash(mine, theirs)))
            || _forges.Take(2).Any(g => f.Ids.Distinct().Any(i => g.Find(i) is { } e && Clash(mine, Prints(g, e))));      // (a file of a belt may hold a file of the game's in it)
    }

    /// <summary>A file of the game's own that the download brings unchanged: the game has it, and a copy in the player's folder would only win over a mod that changes it later.</summary>
    bool Games(ModFile f) => _forges.Take(2).Any(g => g.Find(f.Id) is { } e && Prints(g, e) is var game && Prints(f) is var mine && game.Count == mine.Count && !game.Except(mine).Any());

    /// <summary>The last <see cref="Own"/> couldn't give each of the belt's skeleton parts a number of its own.</summary>
    public bool NumberKept { get; private set; }

    /// <summary>What makes a version impossible beside another one, and not a file that can't be read.</summary>
    sealed class CannotCopy(string why) : Exception(why);

    /// <summary><see cref="Own"/>, and without the pistol's new place when only the copy for that can't be made: the belt goes in all the same.</summary>
    public (List<ModFile> Files, Dictionary<(ModFile File, ulong Id), ulong> Ids, bool Unplaced) OwnOrUnplaced(List<ModFile> files, Belt slot, bool colour, IReadOnlyCollection<string> others, string? root)
    {
        try { var (f, i) = Own(files, slot, colour, others, root); return (f, i, false); }
        catch (RefusalException ex) when (_place is not null && ex.Code != "BUSY") { _place = null; var (f, i) = Own(files, slot, colour, others, root); return (f, i, true); }
    }

    /// <summary>What the slot gets as its own. A file is copied under new numbers and a name of the slot's, down to the records in it, when something else uses its numbers for
    /// another content (<see cref="Clashes"/>), so that two versions of one belt can be in two slots; when it is a skeleton part; and, with <paramref name="colour"/>, when it has a material that follows
    /// the vest's colour, which then reads the belts' instead. So is every file that names a copied one. The others stay as they are and may be shared.</summary>
    /// <param name="others">the folders of what was made ready for the other slots</param>
    /// <param name="root">the player's unpacked folder, null when it isn't known</param>
    /// <returns>the files, and the new number of each record copied, by the file it was in</returns>
    public (List<ModFile> Files, Dictionary<(ModFile File, ulong Id), ulong> Ids) Own(List<ModFile> files, Belt slot, bool colour, IEnumerable<string> others, string? root)
    {
        // the files that have to be copied with these: those that name them, and so on
        HashSet<ModFile> With(IEnumerable<ModFile> l) { var s = l.ToHashSet(); while (files.Where(f => !s.Contains(f) && Names(f).Overlaps(s)).ToList() is { Count: > 0 } more) s.UnionWith(more); return s; }
        try
        {
            var made = others.Where(Directory.Exists).SelectMany(d => Directory.EnumerateFiles(d, "*.data", SearchOption.AllDirectories)).ToList();
            var unpacked = root is null ? [] : new[] { Patcher.P01, Patcher.R01 }.Select(n => Path.Combine(root, n)).Where(Directory.Exists);
            var elsewhere = Elsewhere(made, unpacked, [.. files.SelectMany(f => f.Ids)]);
            // a skeleton part gets a number that no other part has, see Skeleton.Numbered; not one that can't be copied with what belongs to it: for that alone no belt is refused
            var bones = files.Where(f => _about[f].Skeleton && !Games(f)).ToList(); var numbered = bones.Where(f => With([f]).All(o => !_about[o].Odd && o.Ids.All(i => i > uint.MaxValue))).ToList(); NumberKept = numbered.Count < bones.Count;
            var copy = With(files.Where(f => colour && _about[f].VestColour || _place?.Of.Any(p => p.File == f) == true || Clashes(f, elsewhere)).Concat(numbered));
            // a number that small may stand in a file by chance
            if (copy.SelectMany(f => f.Ids).Any(i => i <= uint.MaxValue)) throw new CannotCopy("the number of one of its parts is too small to tell apart");
            // the slot and the content decide the numbers: another version put into the same slot later doesn't meet what is left of this one
            ulong all = Xxh64.Hash([.. copy.OrderBy(f => f.Id).SelectMany(f => Prints(f).OrderBy(r => r.Key).SelectMany(r => BitConverter.GetBytes(r.Value))), (byte)(colour ? 1 : 0), .. System.Text.Encoding.ASCII.GetBytes(slot.Key), .. (_place?.To ?? []).SelectMany(BitConverter.GetBytes)]);
            var ids = copy.SelectMany(f => f.Ids.Distinct().Select(i => (f, i))).ToDictionary(k => k, k => 0x00B5_0000_0000_0000 | Xxh64.Hash([.. BitConverter.GetBytes(all), .. BitConverter.GetBytes(k.f.Id), .. BitConverter.GetBytes(k.i)]) & 0xFFFF_FFFF_FFFF);
            bool Taken(ModFile f) => files.Concat(_files).Concat(made.Concat(root is null ? [] : new[] { Patcher.P01, Patcher.R01 }.Select(n => Path.Combine(root, n, $"1_-_{f.Name}.data")).Where(File.Exists)).Select(At))
                .Any(o => o.Path != f.Path && string.Equals(o.Name, f.Name, StringComparison.OrdinalIgnoreCase) && !SameFile(o, f));
            // (the game's files are closed by the time the belt's are written, and the slot may have been put into them before that)
            ModFile Kept(ModFile f) => f.Installed is null ? f : f with { Changed = f.Bytes() };
            return (files.Where(f => copy.Contains(f) || !Games(f)).Select(f =>
            {
                // another file with this name and another content would take its place in the unpacked folder
                if (!copy.Contains(f)) return Kept(Taken(f) ? f with { Name = $"{f.Name}_{slot.Key}" } : f);
                // a record of its own, else the one of the file that this one goes by
                var map = new Dictionary<ulong, ulong>(); foreach (var id in copy.SelectMany(g => g.Ids).Distinct()) if ((f.Ids.Contains(id) ? f : FilesOf(id, f.Path).Find(copy.Contains)) is { } g) map[id] = ids[(g, id)];
                var d = Datafile.Read(f.Id, f.Name, "the download", f.Bytes(), _od);
                if (_place is { } p) foreach (var (_, id) in p.Of.Where(q => q.File == f)) if (d.Find(id) is { } bones) d.Set(bones, Skeleton.Moved(bones.Bytes, Choices.Hips, p.To) ?? throw new CannotCopy(TextTable.NoteNoPlace));
                d.Recs = d.Recs.Select(r => r.Opaque ? throw new CannotCopy($"this program can't change '{r.Name}' in '{f.Name}'") : Looks.Copied(r, map, colour)).ToList();
                foreach (var r in d.Recs.Where(r => r.Type == Recipe.SkeletonClass).ToList()) d.Set(r, Skeleton.Numbered(r.Bytes, Math.Max(1, (uint)r.Id)));
                return new ModFile(f.Path, $"{f.Name}_{slot.Key}", d.Recs.Select(r => r.Id).ToList()) { Changed = d.Payload() };
            }).ToList(), ids);
        }
        catch (Exception ex) when ((Bad(ex) || ex is UnauthorizedAccessException or CannotCopy) && ex is not RefusalException { Code: "BUSY" }) { throw colour ? No(TextTable.StopNoColour, RefusalException.Cause(ex)) : ex is CannotCopy ? No(TextTable.StopTwoVersions, ex.Message) : Unread(ex); }
    }

    /// <summary>The slot's look table for a version without the parts in <paramref name="without"/>: the first model at slot 1, every other part at the slot its
    /// author gave it where that is free, the holster at its own.</summary>
    /// <param name="ids">what <see cref="Own"/> gave</param>
    /// <param name="standIn">what a belt without a holster of its own names: <see cref="Parts.StandIn"/></param>
    public DatafileRecord Table(Belt slot, Version v, IReadOnlySet<Part> without, IReadOnlyDictionary<(ModFile File, ulong Id), ulong>? ids = null, ulong standIn = Recipe.ThighHolster)
    {
        ulong To(Part? p) => p is null ? standIn : p.File is { } f && ids is not null && ids.TryGetValue((f, p.Id), out ulong n) ? n : p.Id;
        var models = v.Models.Where(p => !without.Contains(p)).OrderBy(p => p.Support).ToList();
        if (models.Count == 0 || models[0].Support) throw No(TextTable.StopNoParts);
        var holsters = v.Holsters.Any(without.Contains) ? [] : v.Holsters;
        Part? Holster(uint body) => holsters.Count == 0 || !v.WholeHolster ? null : holsters.Find(h => h.Element.ContainsKey(body)) ?? holsters[0];
        var used = new HashSet<uint> { 1, 2, 3, Recipe.HolsterSlot }; var at = new Dictionary<Part, uint>();
        foreach (var p in models.Skip(1).Concat(v.Skeletons.Where(s => !without.Contains(s))).Concat(v.WholeHolster ? [] : holsters))
        {
            uint s = U32(p.Element.Values.First(), 0);
            for (uint free = 4; !used.Add(s); free++) s = free;
            at[p] = s;
        }
        byte[] Moved(Part p, uint body) { var y = (byte[])(p.Element.GetValueOrDefault(body) ?? p.Element.Values.First()).Clone(); W32(y, 0, at[p]); W64(y, y.Length - 8, To(p)); return y; }
        return _looks.LookTable(slot, _looks.Bodies.ToDictionary(b => b.Key, b =>
        {
            var look = models.FirstOrDefault(p => !p.Support && p.Element.ContainsKey(b.Key)) ?? models[0];
            return new Row(To(look), [.. To(Holster(b.Key)) is not 0 and var pistol ? [_looks.Holster(pistol)] : Array.Empty<byte[]>(), .. at.Keys.Where(p => p != look && p.Element.ContainsKey(b.Key)).Select(p => Moved(p, b.Key))]);
        }));
    }

    /// <summary>Writes the slot's version of the download in <paramref name="from"/> into a new folder, laid out as the players' unpacked game files are. The files it
    /// holds, by their paths in it. When that fails, what was written is gone again.</summary>
    /// <param name="team">the name the player's unpacked folder has for TEAMMATE_Template.data, number included</param>
    public static List<string> Write(string from, string to, Belt slot, DatafileRecord table, IReadOnlyList<ModFile> files, string about, string team)
    {
        var l = new List<string>(); var made = new Stack<string>();
        void Folder(string? d) { if (d is null || Directory.Exists(d)) return; Folder(Path.GetDirectoryName(d));Directory.CreateDirectory(d); made.Push(d); }
        string Put(string name, Action<string> write)
        {
            string p = Path.Combine(to, name); Folder(Path.GetDirectoryName(p)!);
            if (File.Exists(p)) throw new IOException($"{p} is there already");
            l.Add(name); write(p); return p;
        }
        // only what was made here
        void Undo()
        {
            try { foreach (var n in l) File.Delete(Path.Combine(to, n)); while (made.TryPop(out var d)) Directory.Delete(d); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }   // what went wrong first is what the player reads
        }
        try
        {
            if (Directory.Exists(to) && Directory.EnumerateFileSystemEntries(to).Any()) throw No(TextTable.StopNotEmpty(to));
            // the numbers put a file before the game's own ones of the same ID, which it takes the place of, and after a datafile's first record
            string mine = Put(Path.Combine(Patcher.P01, Unpacked.Name, team, $"1_-_{slot.TableName}.BuildTable"), p => File.WriteAllBytes(p, Unpacked.ToFile(table)));
            if (FromFile(File.ReadAllBytes(mine), slot.TableName) is var back && !back.Bytes.AsSpan().SequenceEqual(table.Bytes)) throw new IOException("the new table doesn't read back as it was written");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in files)
            {
                string n = f.Name; for (int i = 2; !names.Add(n); i++) n = $"{f.Name}_{i}";
                bool patch = Path.GetRelativePath(from, f.Path).Split('\\', '/').Reverse().Skip(1).FirstOrDefault(d => d.StartsWith("DataPC", StringComparison.OrdinalIgnoreCase)) is { } d && !d.Contains("Resources", StringComparison.OrdinalIgnoreCase);
                Put(Path.Combine(patch ? Patcher.P01 : Patcher.R01, $"1_-_{n}.data"), p => { if (f.Changed is { } b) { File.WriteAllBytes(p, b); return; } File.Copy(f.Path, p); File.SetAttributes(p, FileAttributes.Normal); });
            }
            Put(TextTable.FileInstall, p => File.WriteAllText(p, about));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { Undo(); throw new RefusalException("OUTPUT", TextTable.StopNotWritten(to), ex.Message); }
        return l;
    }
}

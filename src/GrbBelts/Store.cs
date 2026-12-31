using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using GrbBelts.Formats;

namespace GrbBelts;

/// <summary>What the last run left in the game. <paramref name="Carrier"/>: when this program put the colours' carrier into patch_01, the hash of DataPC.forge's
/// records it was made from. <paramref name="Slots"/>: the belt slots, so that they come back when a mod takes them out.</summary>
/// <param name="Folder">the player's unpacked folder, when it isn't in its usual place</param>
/// <param name="Names">the names the player gave slots; null in the notes of an older version</param>
/// <param name="Mods">the slots that had a belt mod when the program last looked</param>
internal sealed record Saved(string Version, string? Carrier, int[] Slots, string? Folder = null, Dictionary<int, string>? Names = null, int[]? Mods = null);

/// <summary>Files made for the player's unpacked folder that haven't been seen there yet.</summary>
/// <param name="Folder">that folder</param>
/// <param name="Out">they take the belts out of it</param>
/// <param name="Files">how many there are</param>
/// <param name="Lost">slots whose belt mods a repack brings back once they are copied</param>
/// <param name="Was">of each of them that takes the place of another: that one's size and time when these were made. A mod that has gone in since would be lost by copying them</param>
/// <param name="Back">the records of other mods that they put back, by their IDs</param>
/// <param name="Both">they put into what is unpacked further what only the file had</param>
/// <param name="Belt">a belt's own files have to go in after them</param>
/// <param name="Keep">the belts were out already, and they only bring what other mods got back: a belt mod's content for a slot stays (<see cref="Patcher.Files"/>)</param>
internal sealed record Pending(string Folder, bool Out, int Files, int[] Lost, Dictionary<string, string>? Was = null, ulong[]? Back = null, bool Both = false, bool Belt = false, bool Keep = false);

/// <summary>What has to get into the player's unpacked folder besides the belts, until a look into that folder finds nothing missing. It outlives the files that were made for it (<see cref="Pending"/>): the
/// next ones are made for another slot, or with another choice, and would leave it out.</summary>
/// <param name="Back">other mods' records put back into the game, by their IDs; one list for each time, because what came back together belongs together</param>
/// <param name="Lost">slots whose belt mods a repack brings back</param>
internal sealed record Owed(ulong[][] Back, int[] Lost)
{
    [JsonIgnore] public bool None => Back.Length == 0 && Lost.Length == 0;
    public Owed And(IEnumerable<ulong> back) => back.Except(Back.SelectMany(b => b)).ToArray() is { Length: > 0 } l ? this with { Back = [.. Back, l] } : this;
    /// <summary>Only those of these records.</summary>
    public Owed Of(IReadOnlySet<ulong> ids) => this with { Back = [.. Back.Select(b => b.Where(ids.Contains).ToArray()).Where(b => b.Length > 0)] };
}

/// <summary>A belt download made ready for a slot, which the player may not have installed yet: the slot is given out.</summary>
internal sealed record Given(int Slot, string Belt, string Folder);

/// <summary>One file of a backup. <paramref name="Sha256"/>: known once it is whole.</summary>
internal sealed record KeptFile(string Name, long Size, string Sha256);

/// <summary>The backup the player last asked for. <paramref name="Whole"/>: finished; else its files still end in .part. <paramref name="Made"/>: this program has made
/// the folder.</summary>
internal sealed record Kept(string Folder, bool Whole, bool Made, KeptFile[] Files)
{
    public string PathOf(KeptFile f) => Path.Combine(Folder, f.Name + (Whole ? "" : Store.Part));
    /// <summary>Its files that are still there. Of an unfinished one only those that end in .part: one with a real name could be the player's.</summary>
    [JsonIgnore] public List<string> There => Files.Select(PathOf).Where(File.Exists).ToList();
    [JsonIgnore] public long Size => There.Sum(f => new FileInfo(f).Length);
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(Saved)), JsonSerializable(typeof(Pending)), JsonSerializable(typeof(Owed)), JsonSerializable(typeof(Given[])), JsonSerializable(typeof(Kept)), JsonSerializable(typeof(Layer[])), JsonSerializable(typeof(Journal)), JsonSerializable(typeof(Remade)), JsonSerializable(typeof(string))]
internal sealed partial class StoreJson : JsonSerializerContext;

/// <summary>Files that are no use before they are finished. When the player closes the window they go at once, instead of taking their room until the next start; a kill
/// or a power cut still leaves them.</summary>
internal static class HalfDone
{
    static readonly ConcurrentDictionary<string, bool> Paths = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>A new file, open for writing, which <see cref="Drop"/> can delete all the same. Once it is finished it gets another name, so it is safe from then on.</summary>
    public static FileStream Create(string path)
    {
        Paths[path] = true;
        return new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Delete, 1 << 20);
    }

    /// <summary>A folder of such files.</summary>
    public static void Folder(string path) => Paths[path] = true;

    /// <summary>True when something was there.</summary>
    public static bool Drop()
    {
        bool any = false;
        foreach (var p in Paths.Keys)
            try { if (File.Exists(p)) { File.Delete(p); any = true; } else if (Directory.Exists(p)) { Directory.Delete(p, true); any = true; } }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }        // the next start sees to it
        return any;
    }
}

/// <summary>The program's folder in the game folder (so on the same disk): the journal of a write while it lasts, and small notes of what was done.</summary>
internal sealed class Store(string game)
{
    public const string FolderName = "grb-belts", Part = ".part";
    public string Folder => Path.Combine(game, FolderName);
    string Notes => Path.Combine(Folder, "state.json");
    /// <summary>The files for the player's unpacked folder, laid out as that is.</summary>
    public string ExportFolder => Path.Combine(Folder, TextTable.FolderExport);
    /// <summary>The same while they are written.</summary>
    public string ExportPart => Path.Combine(Folder, "unpacked.part");
    /// <summary>An earlier run's, on their way out.</summary>
    string ExportOld => Path.Combine(Folder, "unpacked.old");

    public void Create()
    {
        try { Directory.CreateDirectory(Folder); File.WriteAllBytes(Probe, [0]); File.Delete(Probe); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { throw Locked(ex, TextTable.StopNothing); }
    }
    public static RefusalException Locked(Exception ex, string? after = null) => new("ACCESS", TextTable.StopAccess, ex.Message, after);

    string Probe => Path.Combine(Folder, "write.test");

    /// <summary>Refuses when the program's folder or one of these files is a link: the new file might be on another disk than the old one, so not put in its
    /// place in one step.</summary>
    /// <param name="names">none: only the folder is looked at, before anything is written or deleted in it</param>
    public void NoLink(params string[] names)
    {
        bool link = new DirectoryInfo(Folder).LinkTarget is not null; if (link && names.Length == 0) throw new RefusalException("LINK", TextTable.StopLinkFolder(FolderName), after: TextTable.StopNothing);
        if (link || names.Any(n => new FileInfo(Path.Combine(game, n)).LinkTarget is not null))
            throw new RefusalException("LINK", TextTable.StopLink(names.DefaultIfEmpty("").Aggregate(TextTable.WordOr), FolderName), after: TextTable.StopNothing);
    }

    /// <summary>The folder is the game's or lies in it, also when the game's folder is reached by another name (a link to it, a drive letter given to it).</summary>
    public bool InGame(string folder)
    {
        bool made = !Directory.Exists(Folder); Create(); File.WriteAllBytes(Probe, [0]);
        try { for (string? d = Path.GetFullPath(folder); d is not null; d = Path.GetDirectoryName(d)) if (File.Exists(Path.Combine(d, FolderName, Path.GetFileName(Probe)))) return true; return false; }
        finally { File.Delete(Probe); if (made) Drop([]); }
    }

    static T? ReadJson<T>(string path, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type) where T : class
    {
        if (!File.Exists(path)) return null;
        try { return JsonSerializer.Deserialize(File.ReadAllText(path), type); } catch (JsonException) { return null; }
    }

    static void WriteJson<T>(string path, T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
    {
        using (var s = new FileStream(path + ".tmp", FileMode.Create, FileAccess.Write)) { JsonSerializer.Serialize(s, value, type); s.Flush(true); }
        File.Move(path + ".tmp", path, true);
    }

    public Saved? Read() => ReadJson(Notes, StoreJson.Default.Saved) is { Slots: not null } s ? s : null;
    /// <param name="orNone">the belts have changed: a note that can't be written goes altogether then. The game's own files say which slots there are and what they are called, and an
    /// older note would take a new name back.</param>
    public void Save(Saved s, bool orNone = false)
    {
        for (int tries = 1; ; tries++)
            try { WriteJson(Notes, s, StoreJson.Default.Saved); return; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { if (tries == 5) { if (orNone) Drop([Notes]); return; } Thread.Sleep(200); }     // a virus scanner may be at it
    }

    string GivenPath => Path.Combine(Folder, "converted.json");
    /// <summary>The slots given out by the converter.</summary>
    public Given[] Converted() => ReadJson(GivenPath, StoreJson.Default.GivenArray) ?? [];
    public void Give(Given g) { Create(); WriteJson(GivenPath, [.. Converted().Where(x => x.Slot != g.Slot), g], StoreJson.Default.GivenArray); }
    /// <summary>The slot's files couldn't be written: what was said of it <paramref name="before"/> holds again.</summary>
    public void TakeBack(int slot, Given[] before)
    {
        try { WriteJson(GivenPath, [.. Converted().Where(x => x.Slot != slot), .. before.Where(x => x.Slot == slot)], StoreJson.Default.GivenArray); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }   // then the slot stays given out, and the player can still choose it
    }

    /// <summary>A belt was made ready for a slot that has no belt mod yet: its own files still have to go into the unpacked folder, and only a repack brings them into the game.</summary>
    public bool BeltToCome => Read()?.Mods is var mods && Converted().Any(g => mods?.Contains(g.Slot) != true);

    // ================= the files for the unpacked folder, until they are there =================

    string PendingPath => Path.Combine(Folder, "copy.json");
    /// <summary>The files an earlier run made for the unpacked folder, as long as they are there and haven't been seen in it.</summary>
    public Pending? Waiting => Directory.Exists(ExportFolder) ? Noted : null;
    Pending? Noted => ReadJson(PendingPath, StoreJson.Default.Pending) is { Folder: not null, Lost: not null } w ? w : null;
    /// <summary>They are no longer to be waited for, also when something has them open and they can't go yet. What else was to come with them stays noted.</summary>
    public void Forgo() { if (Noted is not null) Owes = Owes; Drop([PendingPath]); }

    string OwedPath => Path.Combine(Folder, "still to come.json");
    /// <summary>What has to get into the unpacked folder besides the belts. (The files' own note has it too: that of an older version is the only one.)</summary>
    public Owed Owes
    {
        get
        {
            var o = ReadJson(OwedPath, StoreJson.Default.Owed) is { Back: not null, Lost: not null } x ? x with { Back = [.. x.Back.Where(b => b is not null)] } : new Owed([], []);
            return Noted is { } w ? o.And(w.Back ?? []) with { Lost = [.. o.Lost.Union(w.Lost)] } : o;
        }
        set
        {
            if (value.None) { Drop([OwedPath]); return; }
            try { Directory.CreateDirectory(Folder); WriteJson(OwedPath, value, StoreJson.Default.Owed); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
    /// <summary>Only this is still to come, whatever the files' own note says besides.</summary>
    public void Owe(Owed left) { if (Noted is { Back: not null } w) Wait(w with { Back = [.. left.Back.SelectMany(b => b)] }); Owes = left; }
    public void Wait(Pending w) { try { WriteJson(PendingPath, w, StoreJson.Default.Pending); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } }

    /// <summary>The files that have to go from the unpacked folder, as DELETE THESE FILES.txt names them.</summary>
    public string DeletePath => Path.Combine(ExportFolder, TextTable.FileDelete);

    /// <summary>A file's size and time, by which a change is seen; empty for none.</summary>
    static string Stamp(string path) => new FileInfo(path) is { Exists: true } f ? $"{f.Length} {f.LastWriteTimeUtc.Ticks}" : "";
    /// <summary>The files in the player's folder that these would take the place of, as they are now.</summary>
    public static Dictionary<string, string> Stamps(string folder, IEnumerable<string> files) => files.ToDictionary(f => f, f => Stamp(Path.Combine(folder, f)));
    /// <summary>Of <paramref name="missing"/>, those whose place in the player's folder holds something else than when the files were made: a mod has gone in since.</summary>
    public static List<string> Changed(Pending w, IEnumerable<string> missing) => [.. missing.Where(f => w.Was is { } was && was.TryGetValue(f, out var s) && s != Stamp(Path.Combine(w.Folder, f)))];

    /// <summary>What of the last files for the unpacked folder isn't done there yet, compared byte for byte.</summary>
    /// <returns>how many files there were to compare; those that aren't there, and those that still have to go, by their paths in the folder</returns>
    public (int Made, List<string> Missing, List<string> Left) Arrived(Pending w)
    {
        static bool Same(string a, string b) => File.Exists(b) && Unpacked.Same(a, b);
        if (!Directory.Exists(ExportFolder)) return (0, [], []);
        var made = Directory.EnumerateDirectories(ExportFolder).SelectMany(d => Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories)).Select(f => Path.GetRelativePath(ExportFolder, f)).ToList();
        return (made.Count, [.. made.Where(f => !Same(Path.Combine(ExportFolder, f), Path.Combine(w.Folder, f)))],
            [.. (File.Exists(DeletePath) ? File.ReadAllLines(DeletePath) : []).Where(f => f != "" && File.Exists(f)).Select(f => Path.GetRelativePath(w.Folder, f))]);
    }

    // ================= other mods' records in the shared files =================

    string ModsPath => Path.Combine(Folder, "other mods.bin");
    /// <summary>What other mods had in the files the belts share with them, when the program last looked; empty without such a note.</summary>
    public List<ModRecord> OtherMods()
    {
        try { return File.Exists(ModsPath) ? Others.FromFile(File.ReadAllBytes(ModsPath)) ?? [] : []; } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }
    /// <summary>Without this note the next start only can't tell what has gone.</summary>
    public void Remember(IReadOnlyCollection<ModRecord> mods)
    {
        try
        {
            var y = Others.ToFile(mods); if (File.Exists(ModsPath) && File.ReadAllBytes(ModsPath).AsSpan().SequenceEqual(y)) return;
            string part = NewPath(Path.GetFileName(ModsPath)); Directory.CreateDirectory(Folder); File.WriteAllBytes(part, y); File.Move(part, ModsPath, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    // ================= details.txt =================

    /// <summary>What the last runs found and did, for whoever helps the player.</summary>
    public string DetailsPath => Path.Combine(Folder, TextTable.FileDetails);
    const string Between = "------------------------------------------------------------"; const int Runs = 10;
    string[] _older = []; bool _read;
    /// <summary>This run's report, in front of those of the runs before it; the oldest go. Written again and again while a run goes on, so what was there before it is kept in
    /// mind. False when it couldn't be written.</summary>
    public bool Details(IEnumerable<string> lines)
    {
        try
        {
            if (!_read) { _read = true; if (File.Exists(DetailsPath)) _older = [.. File.ReadAllText(DetailsPath).Split($"{Between}\r\n", StringSplitOptions.RemoveEmptyEntries).Where(r => r.Contains("\n" + TextTable.DetailsRun(""))).Take(Runs - 1)]; }     // (what an older version wrote there may name any folder)
            Directory.CreateDirectory(Folder); File.WriteAllText(DetailsPath, string.Join($"{Between}\r\n", _older.Prepend(string.Concat(lines.Select(l => l + "\r\n"))))); return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    // ================= writing to a forge =================

    const string UndoEnd = ".undo.json";
    string LayersPath => Path.Combine(Folder, "layers.json");
    /// <summary>A copy of what stands at the end of a forge and is written over.</summary>
    public string TailPath(string name) => Path.Combine(Folder, name + ".undo");

    /// <summary>The parts this program has put at the end of forges.</summary>
    public Layer[] Layers() => ReadJson(LayersPath, StoreJson.Default.LayerArray) ?? [];
    /// <summary>Without this note the next write goes behind the last one instead of taking its place.</summary>
    public void Remember(string name, Layer? l)
    { try { Layer[] now = [.. Layers().Where(x => x.Name != name), .. l is null ? [] : new[] { l }]; if (now.Length == 0) Drop([LayersPath]); else WriteJson(LayersPath, now, StoreJson.Default.LayerArray); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } }

    // ================= a forge written whole =================

    string RemadePath => Path.Combine(Folder, "whole.json");
    /// <summary>What stood in DataPC_patch_01 before the belts and doesn't any more.</summary>
    public string KeptBytes => Path.Combine(Folder, "before the belts.bin");
    /// <summary>A file while it is written; <see cref="Clean"/> takes one that a stopped run has left.</summary>
    public string NewPath(string name) => Path.Combine(Folder, name + ".new");
    /// <summary>The note of the forge this program has written whole.</summary>
    public Remade? Remade => ReadJson(RemadePath, StoreJson.Default.Remade) is { Name: not null, Header: not null, Print: not null, Kept: not null, Pieces: not null } r ? r : null;
    /// <summary>How much the kept file takes.</summary>
    public long KeptSize => new FileInfo(KeptBytes) is { Exists: true } f ? f.Length : 0;
    /// <summary>The new forge is in its place: what it takes to go back is, too. Without it the belts can still be taken out, only not to the byte.</summary>
    /// <param name="r">null: nothing to go back to</param>
    /// <returns>false when it couldn't be kept</returns>
    public bool Remember(Remade? r)
    {
        if (r is null) { Drop([RemadePath, KeptBytes]); return true; }
        string made = NewPath(Path.GetFileName(KeptBytes));
        for (int tries = 1; ; tries++)
            try { if (File.Exists(made)) File.Move(made, KeptBytes, true); WriteJson(RemadePath, r, StoreJson.Default.Remade); return true; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { if (tries == 5) { Drop([RemadePath, KeptBytes]); return false; } Thread.Sleep(500); }     // a virus scanner may still be at it
    }

    /// <summary>The new forge, whole and read back, takes the old one's place in one step. The old one must still be the one that was read.</summary>
    public void Swap(ForgeFile was)
    {
        string to = Path.Combine(game, was.FileName); bool only = false;
        void Again() { if (only) try { File.SetAttributes(to, File.GetAttributes(to) | FileAttributes.ReadOnly); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
        for (int tries = 1; ; tries++)
            try
            {
                if (new FileInfo(to).Length != was.Length || File.GetLastWriteTimeUtc(to) != was.Written) { Again(); throw new RefusalException("BUSY", TextTable.StopBusyChanged(was.FileName)); }
                var a = File.GetAttributes(to); if (a.HasFlag(FileAttributes.ReadOnly)) { only = true; File.SetAttributes(to, a & ~FileAttributes.ReadOnly); }
                File.Move(NewPath(was.FileName), to, true); Again(); return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (tries < 5) { Thread.Sleep(500); continue; }      // a virus scanner may still be at it
                Again(); throw ex is UnauthorizedAccessException ? Locked(ex) : new RefusalException("BUSY", TextTable.StopBusy(was.FileName), ex.Message);
            }
    }

    // ================= the player's unpacked folder =================

    string RootPath => Path.Combine(Folder, "unpacked.json");
    /// <summary>The player's unpacked folder, when it isn't in its usual place. It stays known once the belts are out of the game: they may still be in there.</summary>
    public string? Root
    {
        get => ReadJson(RootPath, StoreJson.Default.String) ?? Read()?.Folder;      // (an older version kept it in the other note, which goes with the belts)
        set { try { if (value is not null) { Directory.CreateDirectory(Folder); WriteJson(RootPath, value, StoreJson.Default.String); } } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } }
    }

    string UncleanPath => Path.Combine(Folder, "unpacked folder to clean.txt");
    /// <summary>The belts are out of the game, and nobody has said where the player's unpacked folder is, or it couldn't be read: they may still be in it. (Of a folder that is known, a look at it says more.)</summary>
    public bool Unclean
    {
        get => File.Exists(UncleanPath);
        set { if (!value) { if (Unclean) Drop([UncleanPath]); return; } try { Directory.CreateDirectory(Folder); File.WriteAllBytes(UncleanPath, []); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } }
    }

    /// <summary>On the disk before the first byte of the game's file changes. No rename: one that isn't whole was never needed, because the game's file is untouched then.</summary>
    public void Begin(Journal j)
    {
        string path = Path.Combine(Folder, j.Name + UndoEnd);
        try { using var s = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 0, FileOptions.WriteThrough); JsonSerializer.Serialize(s, j, StoreJson.Default.Journal); s.Flush(true); }
        catch { try { File.Delete(path); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } throw; }      // nothing is begun then
    }

    /// <summary>The write of this file is begun and not finished.</summary>
    public bool Open(string name) => File.Exists(Path.Combine(Folder, name + UndoEnd));

    /// <summary>The writes begun and not finished. A journal that isn't whole goes, and so does one that this program can't have written: the file it is about is the one its own name
    /// says, so never one in another folder.</summary>
    public List<Journal> Begun()
    {
        var l = new List<Journal>(); if (!Directory.Exists(Folder)) return l;
        foreach (var f in Directory.GetFiles(Folder, "*" + UndoEnd)) if (ReadJson(f, StoreJson.Default.Journal) is { Name: not null, Header: not null, Base: not null, After: not null, Print: not null, Time.Year: > 1601 } j && j.Length >= j.Cut && j.Base.Length == j.Header.Length && j.Base.All(char.IsAsciiHexDigit) && Path.GetFileName(f) == j.Name + UndoEnd) l.Add(j); else File.Delete(f);
        return l;
    }

    /// <summary>The write is finished, or undone: its journal goes, first the note that makes it count.</summary>
    public void End(string name)
    {
        for (int tries = 1; ; tries++)
            try { File.Delete(Path.Combine(Folder, name + UndoEnd)); break; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && tries < 5) { Thread.Sleep(500); }    // a virus scanner may be at it
        try { File.Delete(TailPath(name)); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    // ================= the player's backup =================

    string KeptPath => Path.Combine(Folder, "backup.json");

    /// <summary>The backup last made, or begun, as long as something of it is there.</summary>
    public Kept? Backup => ReadJson(KeptPath, StoreJson.Default.Kept) is { Folder: not null, Files: not null } k && k.There.Count > 0 ? k : null;

    /// <summary>Written before the first byte of a backup, so that a run cut short can be told of; null: there is none any more.</summary>
    public void NoteBackup(Kept? k)
    {
        try { if (k is null) Drop([KeptPath]); else WriteJson(KeptPath, k, StoreJson.Default.Kept); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>What is left of a backup that was cut short goes, and its folder when this program made it and nothing else is in it. False when Windows refuses.</summary>
    public bool DropBackup(Kept k)
    {
        try
        {
            foreach (var f in k.There) File.Delete(f);
            if (k.Made && Directory.Exists(k.Folder) && !Directory.EnumerateFileSystemEntries(k.Folder).Any()) Directory.Delete(k.Folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
        NoteBackup(null);
        return true;
    }

    /// <summary>This folder holds a whole backup of files as large as the game's are now: most likely of these very files, which is checked before it is counted on.</summary>
    public bool MayUse(string folder) => Backup is { Whole: true } k && string.Equals(Full(k.Folder), Full(folder), StringComparison.OrdinalIgnoreCase)
        && k.Files.All(f => new FileInfo(k.PathOf(f)) is { Exists: true } b && b.Length == f.Size && new FileInfo(Path.Combine(game, f.Name)) is { Exists: true } g && g.Length == f.Size);

    static string Full(string p) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(p));

    // ================= tidying up =================

    /// <summary>The belts are out: the notes go. What stays: where the player's unpacked folder is, the note of a backup that is still there, the report for whoever helps the player, and files that take the belts out of
    /// the unpacked folder until that is done; those that bring them in go.</summary>
    public void Forget()
    {
        if (Waiting is not { Out: true }) try { DropExport(); } catch (RefusalException) { }
        // what other mods got back in the game goes into the unpacked folder with the files that take the belts out of it: until then its records are needed
        var ids = Owes.Back.SelectMany(b => b).ToHashSet(); var mods = ids.Count == 0 ? [] : OtherMods().Where(r => ids.Contains(r.Rec.Id)).ToList(); Owes = (Owes with { Lost = [] }).Of(mods.Select(r => r.Rec.Id).ToHashSet()); if (mods.Count > 0) Remember(mods);
        Root = Root; Drop([Notes, GivenPath, LayersPath, RemadePath, KeptBytes, .. mods.Count == 0 ? [ModsPath] : Array.Empty<string>(), .. Backup is null ? [KeptPath] : Array.Empty<string>()]);       // a file left there does nothing
    }

    /// <summary>The files an earlier run wrote for the unpacked folder go: they hold the belts as they were then. What else had to come with them stays noted.</summary>
    public void DropExport() { Aside(); Forgo(); Gone(ExportOld); Drop([]); }

    /// <summary>The same, once a look into the unpacked folder has found nothing missing. (With the belts out of the game nothing else needs the other mods' records.)</summary>
    public void Settle() { DropExport(); Drop([OwedPath, .. Read() is null ? [ModsPath] : Array.Empty<string>()]); }

    /// <summary>They get another name, which goes for all of them or, while something has one open or stands in their folder, for none: a folder deleted halfway would look as if there
    /// were nothing to do. True when there were some.</summary>
    bool Aside()
    {
        if (!Directory.Exists(ExportFolder)) return false;
        try { if (Directory.Exists(ExportOld)) Directory.Delete(ExportOld, true); Directory.Move(ExportFolder, ExportOld); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new RefusalException("OUTPUT", TextTable.StopFolderInUse(ExportFolder), ex.Message); }
    }
    static void Gone(string folder) { try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } }     // the next start sees to it

    /// <summary>The files for the unpacked folder are whole: they get their folder's real name, in the place of an earlier run's. Windows refuses that while something, a virus scanner
    /// say, has one open; then the earlier ones are there again.</summary>
    public void ShowExport()
    {
        bool had = Aside();
        for (int tries = 1; ; tries++)
            try { Directory.Move(ExportPart, ExportFolder); break; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && tries < 5) { Thread.Sleep(500); }
            catch { if (had) Directory.Move(ExportOld, ExportFolder); throw; }
        Forgo(); Gone(ExportOld);
    }

    /// <summary>What an interrupted run left half-written goes: files for the unpacked folder, a copy whose write never began, and a new forge, which is as large as the game's. True when
    /// there was something. (The journal of a write is <see cref="Append.Recover"/>'s.)</summary>
    public bool Clean()
    {
        if (!Directory.Exists(Folder)) return false;
        bool part = Directory.Exists(ExportPart); Gone(ExportPart);
        // killed between the two names: the earlier files count again
        if (Directory.Exists(ExportOld)) { if (!Directory.Exists(ExportFolder) && File.Exists(PendingPath)) try { Directory.Move(ExportOld, ExportFolder); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } else Gone(ExportOld); }
        return Drop([.. Directory.EnumerateFiles(Folder, "*.new"), .. Directory.EnumerateFiles(Folder, "*.undo").Where(f => !File.Exists(f + ".json")), Probe]) || part;
    }

    /// <summary>The files deleted, and the folder when nothing is in it; one that something has open stays for the next start.</summary>
    bool Drop(string[] files)
    {
        bool any = false;
        try
        {
            foreach (var f in files.Where(File.Exists)) { File.Delete(f); any = true; }
            if (Directory.Exists(Folder) && !Directory.EnumerateFileSystemEntries(Folder).Any()) Directory.Delete(Folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return any;
    }

    public static string Sha256(string path)
    {
        using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 1 << 20);
        return Convert.ToHexStringLower(SHA256.HashData(s));
    }
}

using GrbBelts.Formats;

namespace GrbBelts;

/// <summary>What a run is about to do to the game folder: the files it changes, with their sizes now and after it, and the most free space the game's disk needs for it.
/// <paramref name="Twice"/>: the file that is there twice for a while; null for none.</summary>
internal sealed record Writing(IReadOnlyList<(string Name, long Size, long After)> Files, long Need, string? Twice = null);

/// <summary>The belts in a game folder: checked, added (or put right), taken out. Only a forge that changes is written, one after the other: DataPC_patch_01 whole, in the game's own order
/// (<see cref="Anew"/>); DataPC_Resources_patch_01, which holds the mods' models and textures and can be many times as large, at its end (<see cref="Append"/>).</summary>
/// <param name="backup">told what a run will write, before it does; gives the folder for a backup of those files, or null for none</param>
internal sealed class Patcher(string game, Action<string> say, Func<IReadOnlyList<string>> running, Func<Writing, string?> backup)
{
    /// <summary>"An older version" in the comments: some players' game files and notes still hold what one wrote.</summary>
    public const string Version = "1.0.1";
    public const string P01 = "DataPC_patch_01.forge", R01 = "DataPC_Resources_patch_01.forge", DataPc = "DataPC.forge", Resources = "DataPC_Resources.forge";
    public readonly Store Store = new(game);
    public string Game => game;

    public static bool IsGame(string folder) => File.Exists(Path.Combine(folder, DataPc)) && File.Exists(Path.Combine(folder, P01));

    /// <summary>Held while this program works on the game folder: a second start would throw away what the first is writing.</summary>
    public static IDisposable Only(string game)
    {
        string name = @"Global\grb-belts-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Path.TrimEndingDirectorySeparator(Path.GetFullPath(game)).ToUpperInvariant())));
        Mutex? m = null;
        try { m = new Mutex(false, name); if (m.WaitOne(0)) return m; }
        catch (AbandonedMutexException) { return m!; }      // the one before was closed in the middle: this one has it now
        catch (UnauthorizedAccessException) { }             // held by one started as administrator
        m?.Dispose();
        throw new RefusalException("TWICE", TextTable.StopTwice);
    }

    ForgeFile Open(string name, FileShare share) => ForgeFile.Open(Path.Combine(game, name), share);

    void NotRunning()
    {
        if (running() is { Count: > 0 } r) throw new RefusalException("RUNNING", TextTable.StopRunningNow, string.Join(", ", r));
    }

    /// <summary>What a run works on: the two forges it may replace, their parts, and the parts without the belts.</summary>
    sealed class Work : IDisposable
    {
        public ForgeFile P = null!, R = null!, Data = null!; public OodleDecompressor Oodle = null!;
        public Parts Now = null!; public Looks Looks = null!; public Belts.Taken Taken = null!;
        /// <summary>DataPC.forge's own copy of a datafile, by which another mod's record is told from the game's; null when it has none, or none that can be read.</summary>
        public Datafile? Games(ulong id) { try { return Data.Find(id) is { } e ? Datafile.Read(Data, e, Oodle) : null; } catch (RefusalException) { return null; } }
        public void Dispose() { P?.Dispose(); R?.Dispose(); Data?.Dispose(); Oodle?.Dispose(); }
    }

    /// <param name="full">all that adding needs, not only what taking out does</param>
    /// <param name="unpacked">the player's unpacked folder: a forge it has a folder of is read from there, and <paramref name="notes"/> says what is odd in it</param>
    Work Read(FileShare share, bool full, string? unpacked = null, List<string>? notes = null)
    {
        var w = new Work();
        try
        {
            w.Oodle = OodleDecompressor.Load(game);
            ForgeFile One(string name) => unpacked is not null && Unpacked.Forge(unpacked, name, w.Oodle, notes!) is { } f ? f : Open(name, share);
            w.P = One(P01); w.R = One(R01); w.Data = Open(DataPc, FileShare.Read);
            w.Now = Parts.Read(w.P, w.R, w.Oodle, w.Data);
            if (full) { using var res = Open(Resources, FileShare.Read); w.Looks = Looks.Read(w.Data, res, w.Oodle); }
            else w.Looks = Looks.ReadCarrier(w.Data, w.Oodle);
            var saved = Store.Read(); w.Taken = Belts.Subtract(w.Now, w.Looks, saved?.Carrier, saved?.Names);
            return w;
        }
        catch { w.Dispose(); throw; }
    }

    /// <summary>What a check found. <paramref name="Slots"/>: each slot, with what is wrong with the belt in it, or null when nothing was put into it.
    /// <paramref name="Earlier"/>: the slots the last run left; null when this program has never put the belts in, or has taken them out again.
    /// <paramref name="OneHolster"/>: a slot's belt is the only one to say where the pistol sits. <paramref name="Older"/>: another version of this program has put them in.
    /// <paramref name="Lost"/>: the slots that had a belt mod and have none in the game now. <paramref name="ListMoved"/>: a file's list isn't where other programs look for it.
    /// <paramref name="BootLast"/>: the start-up file stands behind files that need it, so the game can crash (<see cref="Anew"/>). <paramref name="StandIn"/>: <see cref="Parts.StandIn"/>.
    /// <paramref name="Gone"/>: what other mods had in the shared files at the last look and is gone. <paramref name="Back"/>: all of it can come back.</summary>
    public sealed record Found(State State, List<string> Differences, List<string> Notes, SortedDictionary<int, List<string>?> Slots, int[]? Earlier, bool OneHolster, bool Older, int[] Lost, bool ListMoved, bool BootLast, ulong StandIn, List<ModRecord> Gone, bool Back);

    /// <summary>What was read and what follows from it, for details.txt.</summary>
    public readonly List<string> Facts = [];

    /// <summary>The names the player gave slots, as the last look at the game or the last <see cref="Add"/> has them.</summary>
    public Dictionary<int, string> Names { get; private set; } = [];
    /// <summary>This program's note of them counts: a repack from files without them mustn't take them back. Without a note the game's own files say them.</summary>
    Dictionary<int, string> Called(Work w) => Names = Store.Read()?.Names ?? new(w.Taken.Names);

    public Found Check()
    {
        using var w = Read(FileShare.Read, true);
        var slots = Slots(w, []);
        var wanted = Belts.Add(w.Taken.Clean, w.Looks, slots, w.Taken.Strings, Called(w));
        var (s, d) = Belts.Compare(w.Now, w.Taken, wanted);
        var saved = Store.Read(); var earlier = saved?.Slots;
        // a belt mod's files for a slot, installed where this program has not been yet
        if (s == State.Partial && earlier is null && w.Now.OnlySlotContent) (s, d) = (State.Gone, []);
        if (s != State.Gone) foreach (var f in new[] { w.P, w.R }.Where(f => !f.InPlace)) { s = State.Partial; d.Add(TextTable.DetailsListPlace(f.FileName)); }
        if (!w.P.BootFirst) { if (s != State.Gone) s = State.Partial; d.Add(TextTable.DetailsBootLast(P01)); }
        // (a mod tool has rebuilt the forge: there is no way back to the one from before the belts any more, and what was kept for it only takes room)
        if ((Store.Remade is not null || Store.KeptSize > 0) && Anew.Note(Store, w.P) is null) Store.Remember((Remade?)null);
        // whole by this version's measure: what goes missing from now on isn't the older version's doing
        bool older = saved is not null && saved.Version != Version; int[] mods = [.. slots.Where(x => x.Value.Table is not null).Select(x => x.Key)];
        if (saved is not null && s == State.Intact && (older || !mods.SequenceEqual(saved.Mods ?? []))) Store.Save(saved with { Version = Version, Mods = mods });
        int[] lost = s == State.Intact ? [] : [.. (saved?.Mods ?? []).Except(mods).Order()];
        // (only for who has had the belts: before that nothing of this program's could be the cause. After they were taken out, only for what was put back with that and isn't in the unpacked folder yet)
        List<ModRecord> gone = []; if (saved is not null || Store.Owes.Back.Length > 0) { (_mods, gone) = Look(w, w.Taken.Clean, Store.OtherMods()); if (saved is not null && gone.Count == 0) Store.Remember(_mods); }
        foreach (var f in new[] { w.P, w.R }) Facts.Add(Told(f)); Facts.AddRange(Told(w, s, slots));
        using var res = Open(Resources, FileShare.Read);
        return new(s, d, wanted.Notes,new(slots.Where(x => w.Taken.Slots.ContainsKey(x.Key)).ToDictionary(x => x.Key, x => Missing(w, res, Recipe.Slots[x.Key - 1], x.Value.Table is null ? null : wanted.Team!.Find(Recipe.Slots[x.Key - 1].Table), wanted.StandIn != 0, wanted.Notes))), earlier, wanted.OneHolster, older && !w.Now.NoLookKeys, lost, !(w.P.InPlace && w.R.InPlace), !w.P.BootFirst, wanted.StandIn, gone, CanComeBack(w, w.Taken.Clean, gone));
    }

    /// <summary><see cref="Others.Look"/> with what each record needs.</summary>
    static (List<ModRecord> Now, List<ModRecord> Gone) Look(Work w, Parts clean, IReadOnlyCollection<ModRecord> was)
    {
        // (the belts' own copy of the colours' carrier isn't a mod's)
        var (now, gone) = Others.Look(was, clean.Datafiles, w.Games, id => id == Recipe.Cloth ? clean.Cloth is not null : w.P.Find(id) is not null, id => (w.P.Find(id) ?? w.R.Find(id))?.Name);
        return (Others.WithNeeds(now, w.P.Entries.Concat(w.R.Entries).Select(e => e.Id)), gone);
    }

    /// <summary><see cref="Others.CanComeBack(Parts, IReadOnlyCollection{ModRecord}, Func{ulong, bool}, Func{Parts, List{ModRecord}})"/>, by the four forges and the shared files.</summary>
    bool CanComeBack(Work w, Parts clean, List<ModRecord> gone)
    {
        if (gone.Count == 0) return true;
        using var res = Open(Resources, FileShare.Read); ForgeFile[] forges = [w.R, w.P, w.Data, res]; var recs = clean.Datafiles.SelectMany(d => d.Recs).Select(r => r.Id).ToHashSet();
        return Others.CanComeBack(clean, gone, id => recs.Contains(id) || forges.Any(f => f.Find(id) is not null), g => Look(w, g, gone).Gone);
    }

    List<ModRecord> _mods = [];
    /// <summary>The player has taken out what is gone, or knows that it can't come back: from now on what is there now counts.</summary>
    public void Accept()
    {
        var there = _mods.Select(r => r.Rec.Id).ToHashSet(); var owed = Store.Owes.Of(there);
        // (with the belts out, only what is still owed is noted)
        Store.Remember(Store.Read() is not null ? _mods : [.. Store.OtherMods().Where(r => there.Contains(r.Rec.Id))]); Store.Owe(owed);
    }

    /// <summary>One of the two forges as it was found: who has written it last can be told by the form of its list and by this program's note of its own part.</summary>
    string Told(ForgeFile f) => TextTable.DetailsForge(f.FileName, f.Length, $"{f.Written.ToLocalTime():yyyy-MM-dd HH:mm:ss}", f.Entries.Count, f.Room > f.Entries.Count ? TextTable.DetailsByTool : TextTable.DetailsByGame,
        (f.InPlace ? TextTable.DetailsInPlace : TextTable.DetailsAtEnd) + (f.BootFirst ? "" : TextTable.DetailsBootAtEnd), Anew.Note(Store, f) is not null ? TextTable.DetailsOwnWhole : Append.Below(Store, f) is { } l ? TextTable.DetailsOwnPart(f.Length - l.Cut) : Store.Layers().Any(l => l.Name == f.FileName) ? TextTable.DetailsWrittenSince : TextTable.DetailsNoPart);

    /// <summary>What of the belts was found, kind by kind, what stands in each slot, and what of the player's mods decides how the belts are made.</summary>
    IEnumerable<string> Told(Work w, State state, SortedDictionary<int, Content> slots)
    {
        var g = w.Now; static int Own(Datafile? d) => d?.Recs.Count(r => Recipe.Own(r.Id)) ?? 0;
        yield return TextTable.DetailsFound($"{state}", w.Taken.Found, Own(g.Dbc), Own(g.Team), w.Taken.Strings.Count, g.Unlocks.Count, g.Copies.Count);
        var told = slots.Select(s => (s.Key, Line: TextTable.DetailsSlot(w.Taken.Slots.ContainsKey(s.Key), Names.GetValueOrDefault(s.Key), w.Taken.Names.GetValueOrDefault(s.Key), s.Value.Table is null ? null : string.Join(" ", IdsIn(s.Value).Distinct().Select(i => $"0x{i:X}")),
            s.Value.Item is { } i && !Items.Made(i, g.Dbc.Need(Recipe.NoneItem, "the empty Ghillies item"), Recipe.Slots[s.Key - 1]), s.Value.Tile is not null, g.OtherTiles.Contains(Recipe.Slots[s.Key - 1].Tile))));
        // (most of up to 99 say the same)
        foreach (var same in told.GroupBy(t => t.Line)) yield return TextTable.DetailsSlots(App.Listed(same.Select(t => t.Key)), same.Key);
        if (g.Team?.Find(Recipe.SkeletonParts) is { } list)
        {
            var parts = TemplateRecord.Cases(list.Bytes).Where(c => c.Keys.Count == 0).SelectMany(c => c.Elements).Select(e => e.Id).ToList();
            yield return TextTable.DetailsHolster(parts.Contains(Recipe.ThighHolster), string.Join(" ", parts.Where(g.HolsterParts.Contains).Select(i => $"0x{i:X}")));
        }
        yield return TextTable.DetailsCarrierIs(g.Cloth is null ? TextTable.DetailsCarrierNone : w.Taken.Clean.Cloth is null ? TextTable.DetailsCarrierOwn : TextTable.DetailsCarrierMod);
    }

    /// <summary>The slots to have: those there with what stands in them, those the last run left (a mod may have taken them out since), and the ones asked for.</summary>
    SortedDictionary<int, Content> Slots(Work w, IEnumerable<int> more)
    {
        var all = new SortedDictionary<int, Content>(w.Taken.Slots);
        foreach (int n in more.Concat(Store.Read()?.Slots ?? []).Where(n => n is >= 1 and <= Recipe.MostSlots)) all.TryAdd(n, new Content());
        return all;
    }

    /// <summary>What is wrong with the belt a mod has put into a slot, in sentences for the player; null for a slot as this program made it.</summary>
    /// <param name="table">as the slot has it, or gets it with the next run</param>
    /// <param name="holster">every character has a holster, so a belt without one is a fault; where a mod has taken it out, it isn't</param>
    static List<string>? Missing(Work w, ForgeFile resources, Belt b, DatafileRecord? table, bool holster, List<string> notes)
    {
        if (table is null) return null;
        var l = new List<string>(); var x = table.Bytes;
        ForgeFile[] forges = [w.R, w.P, w.Data, resources];
        List<List<(uint Class, ulong Id)>> rows;
        try { rows = TemplateRecord.Cases(x).Select(q => TemplateRecord.ElementSpans(x, q).Zip(q.Elements).Select(e => (Bin.U32(x, e.First.Off + 4), e.Second.Id)).ToList()).ToList(); }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IndexOutOfRangeException) { return [TextTable.FoundUnread]; }
        if (rows.Count == 0) return [TextTable.FoundUnread];
        var gone = rows.SelectMany(r => r).Distinct().Where(n => n.Class is Recipe.VisualClass or Recipe.SkeletonClass && n.Id != 0 && forges.All(f => f.Find(n.Id) is null)).ToList();
        if (gone.Count > 0) { l.Add(TextTable.FoundFilesMissing); notes.AddRange(gone.Select(n => Note.Quiet(n.Class == Recipe.VisualClass ? TextTable.DetailsNoModel($"{b.Number:D2}", $"0x{n.Id:X}") : TextTable.DetailsNoSkeleton($"{b.Number:D2}", $"0x{n.Id:X}")))); }
        // each body's row; one that names a table beside the body's may have the holster in there
        if (holster && rows.Any(r => r.Count(e => e.Class == TemplateRecord.BuildTableType) < 2 && !r.Any(e => e.Class == Recipe.SkeletonClass && (e.Id == Recipe.ThighHolster || Skeleton.HoldsPistol(e.Id, forges, w.Oodle) == true))))
            l.Add(TextTable.FoundNoHolster);
        return l;
    }

    /// <summary>A belt download read with the player's game beside it; <paramref name="use"/> asks and writes while the files are open.</summary>
    public T Download<T>(string folder, Func<Converter, T> use)
    {
        using var od = OodleDecompressor.Load(game);
        using var data = Open(DataPc, FileShare.Read); using var res = Open(Resources, FileShare.Read); using var p = Open(P01, FileShare.Read); using var r = Open(R01, FileShare.Read);
        return use(new Converter(folder, Looks.Read(data, res, od), [data, res, p, r], od));
    }

    /// <summary>What the last <see cref="Add"/> has to tell.</summary>
    public List<string> Notes { get; private set; } = [];

    /// <summary>The slots the last <see cref="Add"/> has left in the game.</summary>
    public int[] Have { get; private set; } = [];
    /// <summary>Those of <see cref="Have"/> that the player is told are empty.</summary>
    public int[] Empty { get; private set; } = [];
    /// <summary>The slots without a belt mod: the new ones, or all when none is new. Not one whose belt mod is gone: a repack or another install brings that back, and is told of elsewhere.</summary>
    /// <param name="before">the slots that were in the game already</param>
    /// <param name="mods">those that had a belt mod when the program last found all in place</param>
    internal static int[] Without(SortedDictionary<int, Content> slots, IEnumerable<int> before, IEnumerable<int> mods)
    {
        int[] empty = [.. slots.Where(s => s.Value.Table is null).Select(s => s.Key).Except(mods)], fresh = [.. empty.Except(before)]; return fresh.Length > 0 ? fresh : empty;
    }

    /// <summary>The name TEAMMATE_Template.data has in an unpacked folder: in the player's (then it is known), or, with none, the one a first unpack would give it. <c>Further</c>: <see cref="Unpacked.TeamFurther"/>.</summary>
    public (string Name, bool Known, bool? Further) TeamFile(string? root)
    {
        if (root is not null) { using var od = OodleDecompressor.Load(game); if (Unpacked.TeamFile(root, od) is { } name) return (name, true, Unpacked.TeamFurther(root, name, od)); }
        using var f = Open(P01, FileShare.Read); return ($"{f.Entries.FindIndex(e => e.Id == Recipe.Team)}_-_TEAMMATE_Template.data", false, null);
    }

    /// <summary>What the last look into the player's unpacked folder has to say of mods' files in a TEAMMATE_Template folder with the wrong number.</summary>
    public List<string> Astray { get; private set; } = [];
    /// <summary>The last look at what goes into that folder found a change of another mod that can't (<see cref="LeftOut"/>, in <see cref="Astray"/> too).</summary>
    public bool Stuck { get; internal set; }
    /// <summary>(It is said beside whatever else was looked for: a file in use there must not stop that.)</summary>
    void Strays(Work w)
    {
        try { Astray = w.Now.Team is { } t ? Unpacked.Further.Astray(w.P, t, w.Oodle) : []; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Facts.Add(TextTable.DetailsReason(TextTable.DetailsPathUnpacked, ex.Message)); }
    }

    /// <summary>The belts added with the slots there are and <paramref name="more"/>, or put right where a part of them is missing or different. What a belt mod has
    /// put into a slot stays. False when they were all there and nothing was written.</summary>
    /// <param name="slot">the slot that gets the name <paramref name="name"/>, or its usual one again when that is null; 0 for none</param>
    /// <param name="back">records of other mods to put back</param>
    public bool Add(IReadOnlyCollection<int>? more, int slot = 0, string? name = null, IReadOnlyCollection<ModRecord>? back = null) => Whole(() =>
    {
        NotRunning();
        using var w = Read(FileShare.None, true);
        var slots = Slots(w, more ?? []);
        if (more is null && slots.Count == 0) slots = Slots(w, Enumerable.Range(1, Recipe.UsualSlots));
        Called(w); if (slot > 0) if (name is null) Names.Remove(slot); else Names[slot] = name;
        var clean = back is { Count: > 0 } ? Others.Back(w.Taken.Clean, back) : w.Taken.Clean;
        var wanted = Belts.Add(clean, w.Looks, slots, w.Taken.Strings, Names); wanted.InOrderOf(w.Now);
        Have = [.. slots.Keys]; Empty = Without(slots, w.Taken.Slots.Keys, Store.Read()?.Mods ?? []);
        if (Belts.Compare(w.Now, w.Taken, wanted).State == State.Intact && w.P.InPlace && w.P.BootFirst && w.R.InPlace) return false;
        string? carrier = clean.Cloth is null ? Datafile.Hash(w.Looks.Cloth.Recs) : null;
        Proof(wanted, w.Looks, clean, TextTable.StopProof);
        Notes = wanted.Notes;
        // what is gone and hasn't been put back stays noted: nobody has said that it may go
        var (mods, gone) = Look(w, clean, Store.OtherMods());
        if (back is { Count: > 0 }) Owe(back);
        // the models first: until the other file names them, nothing looks for them
        Write(w, wanted, [R01, P01], anew: back is { Count: > 0 });
        Store.Remember([.. mods, .. gone.Where(r => mods.All(m => (m.File, m.Rec.Id) != (r.File, r.Rec.Id)))]);
        var saved = Store.Read(); Store.Save(new Saved(Version, carrier, Have, saved?.Folder, Names, saved?.Mods), true);
        return true;
    });

    /// <summary>Notes what other mods get back in the game: the unpacked folder needs it too, or the next repack takes it out again. Before anything is written: the second of the two files may fail, or the window
    /// be closed, and with the change in the game nothing would tell of it any more. (Where nothing gets written, the next start finds it gone and asks again.)</summary>
    void Owe(IEnumerable<ModRecord> back) => Store.Owes = Store.Owes.And(back.Select(r => r.Rec.Id));

    static void Proof(Parts wanted, Looks looks, Parts clean, string otherwise)
    {
        if (Belts.Difference(Belts.Subtract(wanted, looks).Clean, clean) is { } d) throw new RefusalException("PROOF", otherwise, d, TextTable.StopNothing);
    }

    /// <summary>The files that bring the belts into the player's unpacked folder <paramref name="root"/>, with these slots and what stands in them there; with none
    /// (null), those that take the belts out of it. They are written into this program's own folder: the player copies them.</summary>
    /// <param name="back">the IDs of other mods' records that have been put back into the game (<see cref="Owed.Back"/>): where that folder lacks them too, they go in there as well, also when the belts go out</param>
    /// <param name="both">what only the file of a datafile has goes into what is unpacked further too (<see cref="Export.Only"/>)</param>
    /// <param name="keep">the belts are out already, and this only brings what other mods got back: where a belt mod's own content for a slot is all there is, it stays</param>
    public Export Files(string root, int[]? slots, ulong[][]? back = null, bool both = false, bool keep = false)
    {
        // (an earlier run's stay until these are whole: if this fails, they are still the player's only way)
        // the game's own files are done by then: what stops this is about the folder
        try { return ForFolder(root, slots, back ?? [], both, keep && slots is null); }
        catch (RefusalException ex) when (ex.Code is not ("OODLE" or "FORGE" or "SOURCE" or "BUSY" or "SPACE" or "OUTPUT" or "UNPACKED")) { throw new RefusalException("UNPACKED", TextTable.StopFolder(ex.Problem), ex.Why, ex.After); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new RefusalException("OUTPUT", TextTable.StopFolderWrite, ex.Message, inner: ex); }
        finally { Store.Clean(); }
    }

    /// <summary>Of what came back into the game, what goes into the unpacked folder: all that is missing there; or, when that can't be, all but what can't, with what came back together with it.</summary>
    /// <param name="lacks">what of these isn't there; <paramref name="can"/>: whether these can go in</param>
    internal static List<ModRecord> Missing(IReadOnlyList<List<ModRecord>> back, Func<List<ModRecord>, List<ModRecord>> lacks, Func<List<ModRecord>, bool> can)
    {
        if (back.Count == 0) return []; var all = lacks([.. back.SelectMany(b => b)]); if (all.Count == 0 || can(all)) return all;
        // (one by one onto those that can: one may need another)
        var put = new List<ModRecord>(); var left = back.Count == 1 ? [] : back.Select(lacks).Where(l => l.Count > 0).ToList();
        while (left.Find(l => can([.. put, .. l])) is { } next) { put.AddRange(next); left.Remove(next); }
        return put;
    }

    /// <summary>The note on what came back into the game and can't go into the unpacked folder, because files of its mod are missing there; null for none.</summary>
    internal static string? LeftOut(IReadOnlyCollection<ModRecord> l)
    {
        const int most = 5; var names = l.Select(r => r.Called).Distinct().ToList(); if (names.Count == 0) return null;
        return TextTable.NoteBackLeft(names.Count <= most + 1 ? string.Join(", ", names) : TextTable.NamesMore(string.Join(", ", names.Take(most)), names.Count - most, TextTable.FileDetails), names.Count == 1);
    }

    /// <summary>The slots whose belt mods go with the belts.</summary>
    /// <param name="slots">what stands in the slots; <paramref name="then"/>: the parts without the belts; <paramref name="ours"/>: whether a slot's table is this program's own, for an empty slot</param>
    internal static IEnumerable<int> Goes(SortedDictionary<int, Content> slots, Parts then, Func<int, DatafileRecord, bool> ours) => slots.Where(s => s.Value.Table is { } t && then.Team?.Find(t.Id) is null && !ours(s.Key, t)).Select(s => s.Key);

    /// <summary>Whether a slot's table is this program's own, for an empty slot. Taking out reads no looks, so the game's own belts are read for this question alone, once and only when there is a table to ask
    /// about. Whatever goes wrong with that must not stop the take-out: then nobody can tell, and every table counts as a belt mod's.</summary>
    /// <param name="unsure">called when they can't be read</param>
    internal static Func<int, DatafileRecord, bool> Own(Func<Func<int, DatafileRecord, bool>> read, Action unsure)
    {
        Func<int, DatafileRecord, bool>? own = null;
        return (slot, table) => { try { return (own ??= read())(slot, table); } catch (Exception) { unsure(); own = (_, _) => false; return false; } };
    }

    Export ForFolder(string root, int[]? slots, ulong[][] back, bool both, bool keep)
    {
        var notes = new List<string>(); string? carrier = Store.Read()?.Carrier; var mods = back.Length == 0 ? [] : Store.OtherMods(); List<List<ModRecord>> noted = [.. back.Select(b => mods.Where(r => b.Contains(r.Rec.Id)).ToList()).Where(l => l.Count > 0)];
        using (var w = Read(FileShare.Read, slots is not null, root, notes))
        {
            List<ModRecord> stuck = [];     // what came back into the game and can't go in here
            Parts Target(Parts now, Belts.Taken taken, List<ModRecord> more)
            {
                var clean = keep && now.OnlySlotContent ? now : taken.Clean; List<ModRecord> put = [.. more, .. Missing(noted, l => Look(w, clean, l).Gone, l => CanComeBack(w, clean, l))]; if (put.Count > 0) clean = Others.Back(clean, [.. put.DistinctBy(r => (r.File, r.Rec.Id))]);
                if (now == w.Now && noted.Count > 0) stuck = Look(w, clean, [.. noted.SelectMany(l => l)]).Gone;
                if (slots is null) return clean;
                var all = new SortedDictionary<int, Content>(taken.Slots); foreach (int n in slots) all.TryAdd(n, new Content());
                var t = Belts.Add(clean, w.Looks, all, taken.Strings, Names); t.InOrderOf(now);
                Proof(t, w.Looks, clean, TextTable.StopProofFolder);
                return t;
            }
            bool unsure = false; var ours = Own(() => { using var res = Open(Resources, FileShare.Read); var l = Looks.Read(w.Data, res, w.Oodle); return (slot, table) => l.Empty(Recipe.Slots.First(b => b.Number == slot), table, [Recipe.ThighHolster, 0]); }, () => unsure = true);
            Strays(w); var target = Target(w.Now, w.Taken, []); List<ModRecord> only = [], other = []; HashSet<int> takes = slots is null ? [.. Goes(w.Taken.Slots, target, ours)] : [];
            Stuck = stuck.Count > 0; if (LeftOut(stuck) is { } says) { Astray.Add(says); Facts.AddRange(stuck.GroupBy(r => r.FileName).Select(g => TextTable.DetailsMods(g.Key, string.Join(", ", g.Select(r => r.Called).Distinct())))); }
            // a datafile unpacked further may hold other records than the file it came from: mods' files copied in, and not repacked yet
            var more = w.Now.Datafiles.SelectMany(d => w.P.Find(d.Id)?.File is { } f ? Unpacked.Further.All(f, d, notes) : []).ToList();
            Parts Instead(Parts g, Unpacked.Further q) => Belts.Same(q.Data, g.Datafiles.First(d => d.Id == q.Data.Id)) ? g : g.With(q.Data);
            var now = more.Where(q => q.Counts).Aggregate(w.Now, Instead); var made = new Dictionary<Parts, Parts> { [w.Now] = target }; var further = new List<(Unpacked.Further, Datafile)>();
            foreach (var q in more)
            {
                var at = q.Counts ? now : Instead(now, q);
                if (!made.TryGetValue(at, out var then))
                    try
                    {
                        var taken = Belts.Subtract(at, w.Looks, carrier, Store.Read()?.Names);
                        // (the ones that count are all in here; a mod tool makes the file of them, and what only the file had is gone then. This is looked at once, with whichever folder comes first:
                        // an old one can hold the same as the file it came from, and is then the state that counts)
                        if (at == now && slots is not null) foreach (var c in more.Where(c => c.Counts)) { var (a, b) = Apart(w, taken.Clean, c.Data.Id); only.AddRange(a); other.AddRange(b); }
                        made[at] = then = Target(at, taken, at == now && both ? only : []);
                        if (slots is null && at == now) takes.UnionWith(Goes(taken.Slots, then, ours));
                    }
                    catch (RefusalException ex) when (!q.Counts) { notes.AddRange(Unpacked.Further.Useless(q.Folder, w.P.Find(q.Data.Id)!.File!, ex)); continue; }
                if (then.Datafiles.FirstOrDefault(d => d.Id == q.Data.Id) is { } data) further.Add((q, data));
            }
            var changed = target.Datafiles.Where(d => w.Now.Datafiles.FirstOrDefault(x => x.Id == d.Id) is not { } was || !Belts.Same(was, d)).ToList();
            int unlike = 0; if (slots is not null) foreach (var (f, name) in new[] { (w.P, P01), (w.R, R01) }) if (Unlike(f, name, changed, w.Oodle) is > 0 and var n) { unlike += n; notes.Add(Note.Quiet(TextTable.DetailsUnlike(n, name))); }
            if (slots is not null) Pairs([w.P, w.R], Needs(w.Now.Datafiles.Concat(target.Datafiles), w.Taken.Slots.Values), notes);
            Space(game, changed.Sum(d => d.Recs.Sum(r => (long)r.Bytes.Length)) + target.Copies.Values.Sum(c => (long)c.Payload.Length) + (64L << 20), TextTable.StopSpaceGame, "the files for the unpacked folder");
            // under another name until all are whole: files cut short can't be taken for the belts'
            HalfDone.Folder(Store.ExportPart);
            var x = Unpacked.Write(Store.ExportPart, w.P, w.R, w.Now, target, further, notes);
            if (x.Files.Count > 0 && unlike > 0) notes.Add(TextTable.NoteUnlike);
            Facts.Add(Told(root, w.P, w.R, more, TextTable.DetailsFolderFound(w.Taken.Found, x.Fresh.Length, x.Files.Count - x.Fresh.Length, x.Delete.Count)));
            // (with nothing to do, earlier files that something has open are nobody's trouble)
            if (x.Files.Count > 0) Store.ShowExport(); else try { Store.DropExport(); } catch (RefusalException) when (x.Delete.Count == 0) { }
            return x with { Folder = Store.ExportFolder, Only = both ? [] : only, Other = other, Takes = [.. takes.Order()], Unsure = unsure };
        }
    }

    /// <summary>One look into the unpacked folder, as one fact of several lines: details.txt leaves out a fact it has already, and in the look after copying a folder with as many files as
    /// before would seem to be gone.</summary>
    internal static string Told(string root, ForgeFile p, ForgeFile r, IEnumerable<Unpacked.Further> more, string found) => string.Join("\r\n",
        [.. new[] { (p, P01), (r, R01) }.Select(q => q.Item1.Entries is [{ File: not null }, ..] l ? TextTable.DetailsUnpacked(q.Item2, l.Count, l.Sum(e => e.Beaten.Count)) : TextTable.DetailsNotUnpacked(q.Item2)),
            .. more.Select(q => TextTable.DetailsFurther(Path.GetRelativePath(root, q.Folder), q.Files.Count, q.Counts)), found]);

    static (List<ModRecord> Only, List<ModRecord> Other) Apart(Work w, Parts further, ulong id) { try { return Apart(w.Taken.Clean, further, id, w.Games); } catch (InvalidDataException) { return ([], []); } }
    internal static (List<ModRecord> Only, List<ModRecord> Other) Apart(Parts clean, Parts further, ulong id, Func<ulong, Datafile?> games)
    {
        // (the colours' carrier isn't in them when it is the belts' own)
        Datafile? Of(Parts g) => g.Datafiles.FirstOrDefault(d => d.Id == id);
        return Of(clean) is { } a && Of(further) is { } b ? Others.Apart(a, b, games(id)) : ([], []);
    }

    /// <summary>TEAMMATE_Template alone, which every belt mod is put into further unpacked and repacked from there: other mods' records that only the unpacked folder's file has, and those that
    /// are others there. Nothing where it isn't unpacked further, or can't be told.</summary>
    public (List<ModRecord> Only, List<ModRecord> Other) TeamApart(string root)
    {
        try
        {
            using var w = Read(FileShare.Read, false, root, []); Strays(w);
            if (w.P.Find(Recipe.Team)?.File is not { } f || Unpacked.Further.All(f, w.Now.Team!, []).Find(q => q.Counts) is not { } q) return ([], []);
            return Apart(w, Belts.Subtract(w.Now.With(q.Data), w.Looks).Clean, Recipe.Team);
        }
        catch (Exception ex) when (ex is RefusalException or IOException or UnauthorizedAccessException) { Facts.Add(TextTable.DetailsReason(TextTable.DetailsPathUnpacked, RefusalException.Cause(ex))); return ([], []); }
    }

    /// <summary>Whether the player's unpacked folder <paramref name="root"/> has the belts, or anything of them, as the files a repack takes or in a datafile unpacked further. Null when it
    /// can't be told; the reason is among <see cref="Facts"/>. Writes nothing.</summary>
    /// <param name="inGame">the game has them</param>
    public bool? InFolder(string root, bool inGame)
    {
        try
        {
            var notes = new List<string>(); using var w = Read(FileShare.Read, false, root, notes); Strays(w);
            // (a forge that isn't unpacked was read from the game: its belts would count for the folder's)
            if (inGame && new[] { w.P, w.R }.FirstOrDefault(f => f.Entries.All(e => e.File is null)) is { } game_) { Facts.Add(TextTable.DetailsNotUnpacked(game_.FileName)); return null; }
            // (a belt mod's own files for a slot aren't the belts, as in Check)
            if (w.Taken.Found > 0 && !w.Now.OnlySlotContent) return true;
            foreach (var q in w.Now.Datafiles.SelectMany(d => w.P.Find(d.Id)?.File is { } f ? Unpacked.Further.All(f, d, notes) : []))
                try { var at = w.Now.With(q.Data); if (Belts.Subtract(at, w.Looks).Found > 0 && !at.OnlySlotContent) return true; } catch (RefusalException) when (!q.Counts) { }
            return false;
        }
        // (it is only a look: whatever a mod has put there must not keep the player from the menu)
        catch (Exception ex) { Facts.Add(TextTable.DetailsReason(TextTable.DetailsPathUnpacked, RefusalException.Cause(ex))); return null; }
    }

    /// <summary>Files that share a number: only a pair the belts need is the player's business; of the others one calm sentence. The names of both kinds are for details.txt.</summary>
    /// <param name="needs">the datafiles the belts are in, and what the belt mods in the slots name</param>
    internal static void Pairs(IEnumerable<ForgeFile> of, IEnumerable<ulong> needs, List<string> notes)
    {
        int others = 0, needed = 0;
        foreach (var f in of)
            foreach (var (id, a, b) in f.Pairs)
                if (needs.Contains(id) || Recipe.Own(id) || Recipe.Tiles.Contains(id)) { needed++; notes.Add(Note.Quiet(TextTable.DetailsPairNeeded(Path.Combine(f.FileName, a), b))); }
                else { others++; notes.Add(Note.Quiet(TextTable.DetailsPair(Path.Combine(f.FileName, a), b))); }
        if (needed > 0) notes.Add(needed == 1 ? TextTable.NotePairNeeded(TextTable.FileDetails) : TextTable.NotePairsNeeded(needed, TextTable.FileDetails));
        if (others > 0) notes.Add(others == 1 ? TextTable.NotePairsOne(TextTable.FileDetails) : TextTable.NotePairs(others, TextTable.FileDetails));
    }

    /// <summary>The datafiles the belts are in, and what the tables of the belt mods in the slots name: their models and holsters.</summary>
    internal static IEnumerable<ulong> Needs(IEnumerable<Datafile> files, IEnumerable<Content> slots) => files.Select(d => d.Id).Concat(slots.SelectMany(IdsIn));

    static IEnumerable<ulong> IdsIn(Content c)
    {
        try { return c.Table is { } t ? [.. TemplateRecord.Cases(t.Bytes).SelectMany(q => q.Elements).Select(e => e.Id)] : []; }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IndexOutOfRangeException) { return []; }
    }

    /// <summary>How many files of the unpacked <paramref name="f"/> the game's own forge doesn't have, or has in another size, and the other way round; of the datafiles
    /// this program changes, those that don't hold the same records. Left out: this program's own, and the manifests. 0 for a forge that isn't unpacked.</summary>
    int Unlike(ForgeFile f, string name, List<Datafile> changed, OodleDecompressor od)
    {
        if (f.Entries.Count == 0 || f.Entries[0].File is null) return 0;
        using var g = Open(name, FileShare.Read);
        bool Counts(ForgeEntry e) => !Recipe.Own(e.Id) && !Recipe.Tiles.Contains(e.Id) && e.Id is not (Recipe.Cloth or ForgeFile.MetaId or ForgeFile.PrefetchId) && changed.All(d => d.Id != e.Id);
        static IEnumerable<ulong> Ids(Datafile d) => d.Recs.Select(r => r.Id).Where(i => !Recipe.Own(i));
        return g.Entries.Count(e => Counts(e) && f.Find(e.Id)?.Size != e.Size) + f.Entries.Count(e => Counts(e) && g.Find(e.Id) is null)
            + changed.Count(d => d.Id != Recipe.Cloth && f.Find(d.Id) is not null && !(g.Find(d.Id) is { } e && Ids(d).ToHashSet().SetEquals(Ids(Datafile.Read(g, e, od)))));
    }

    /// <summary>The belts taken out: only what this program added goes, everything else stays as it is. False when there was nothing to take out.</summary>
    /// <param name="form">nothing is taken out: only the form that an older version left the files in is put right</param>
    /// <param name="back">records of other mods to put back: also where the game has no belts</param>
    public bool Remove(bool form = false, IReadOnlyCollection<ModRecord>? back = null) => Whole(() =>
    {
        bool more = back is { Count: > 0 };
        NotRunning();
        say(TextTable.AddReading);
        using var w = Read(FileShare.None, false);
        // (a take-out by an older version could leave the list of files, or the start-up file, at the end)
        if ((form || w.Taken.Found == 0) && !more && w.P.InPlace && w.P.BootFirst && w.R.InPlace) return false;
        // what names the models first, then the models
        var clean = form ? w.Now : w.Taken.Clean; if (more) { clean = Others.Back(clean, back!); Owe(back!); }
        Write(w, clean, [P01, R01], true, more);
        if (!form) Store.Forget();
        return true;
    });

    /// <summary>Whether <see cref="Remove"/> can read what it needs: less than <see cref="Check"/>, but the same two forges and the same texts. Writes nothing.</summary>
    public bool CanRemove() { try { using var w = Read(FileShare.None, false); return true; } catch (Exception ex) when (ex is RefusalException or IOException or UnauthorizedAccessException) { return false; } }

    /// <summary>True when the last <see cref="Remove"/> gave the files back exactly as they were before the belts.</summary>
    public bool Restored { get; private set; }

    /// <summary>A write that an earlier run began and didn't finish, undone; true when there was one.</summary>
    public bool Recover() => Append.Recover(Store, game);

    /// <summary>A run that ends leaves no half-written file behind.</summary>
    T Whole<T>(Func<T> run) { try { return run(); } finally { Store.Clean(); } }

    // ================= writing =================

    /// <summary>The entries of a forge with the parts in place of its own: an unchanged datafile stays byte for byte, a changed one is written anew in stored
    /// chunks. Every entry keeps its place, and new ones go after them all, the two manifests included: mod tools name their unpacked files by the place, and the
    /// lower number wins where two files have one ID. The game looks entries up by their ID, and mod tools put the manifests elsewhere too.</summary>
    internal static List<ForgeEntry> Entries(ForgeFile f, IEnumerable<(ulong Id, Datafile? Was, Datafile? Is)> files, PrefetchTable was, PrefetchTable now, IEnumerable<ForgeEntry> added, Func<ulong, bool> gone)
    {
        var changed = new Dictionary<ulong, byte[]>();
        foreach (var (id, a, b) in files) if (a is not null && b is not null && !Belts.Same(a, b)) changed[id] = b.Payload();
        if (!PrefetchTable.Same(was, now)) changed[ForgeFile.PrefetchId] = now.ToPayload();
        var fresh = added.ToList(); var l = new List<ForgeEntry>();
        foreach (var e in f.Entries)
            if (fresh.Find(x => x.Id == e.Id) is { } x) { l.Add((x.Type, x.Name) == (e.Type, e.Name) && x.Payload.AsSpan().SequenceEqual(f.Payload(e)) ? e : x); fresh.Remove(x); }
            else if (!gone(e.Id)) l.Add(changed.TryGetValue(e.Id, out var p) ? e.With(p) : e);
        return [.. l, .. fresh];
    }

    /// <summary>The forges that <paramref name="target"/>'s parts change, each written and looked at again, in this <paramref name="order"/>.</summary>
    /// <param name="out_">the belts go: a forge nobody else has written since becomes what it was before them, to the byte</param>
    /// <param name="anew">the file from before isn't one to go back to: it lacks what other mods get back now</param>
    void Write(Work w, Parts target, string[] order, bool out_ = false, bool anew = false)
    {
        var now = w.Now;
        var files = now.Templates.Select(t => (t.Key, (Datafile?)t.Value, (Datafile?)target.Templates[t.Key])).Append((Recipe.Dbc, now.Dbc, target.Dbc)).Append((Recipe.Boot, now.Boot, target.Boot)).Append((Recipe.English, now.English, target.English))
            .Concat(now.Languages.Select(t => (t.Key, (Datafile?)t.Value, (Datafile?)target.Languages[t.Key]))).Append((Recipe.Cloth, now.Cloth, target.Cloth)).ToList();
        uint time = w.P.Newest, rtime = w.R.Newest;
        var carrier = now.Cloth is null && target.Cloth is { } c ? [ForgeEntry.New(Recipe.Cloth, w.Looks.ClothType, c.Name, time, c.Payload())] : Array.Empty<ForgeEntry>();
        var p = Entries(w.P, files, now.P01, target.P01, [.. carrier, .. target.Unlocks.Values.Select(x => ForgeEntry.New(x.Id, x.Type, x.Name, time, x.Payload))], id => id == Recipe.Cloth && target.Cloth is null || now.Unlocks.ContainsKey(id));
        var r = Entries(w.R, [], now.R01, target.R01, target.Copies.Values.Select(x => ForgeEntry.New(x.Id, x.Type, x.Name, rtime, x.Payload)), now.Copies.ContainsKey);
        // a forge none of whose parts change isn't written; each written one is decoded too: every datafile and table holds what it was meant to
        static bool Table(ForgeFile f, PrefetchTable t) => PrefetchTable.Same(PrefetchTable.FromPayload(f.Payload(f.Find(ForgeFile.PrefetchId)!)), t);
        var all = new List<(ForgeFile From, List<ForgeEntry> Entries, Func<ForgeFile, bool> Right)>();
        static bool Differ(Dictionary<ulong, Copy> a, Dictionary<ulong, Copy> b) => a.Count != b.Count || b.Values.Any(c => a.GetValueOrDefault(c.Id) is not { } o || (o.Type, o.Name) != (c.Type, c.Name) || !o.Payload.AsSpan().SequenceEqual(c.Payload));
        if (!w.P.InPlace || !w.P.BootFirst || !PrefetchTable.Same(now.P01, target.P01) || Differ(now.Unlocks, target.Unlocks) || files.Any(f => f.Item2 is { } a && f.Item3 is { } b ? !Belts.Same(a, b) : f.Item2 is not null || f.Item3 is not null))
            all.Add((w.P, p, f => f.BootFirst && files.All(x => x.Item3 is null ? f.Find(x.Item1) is null : f.Find(x.Item1) is { } e && Belts.Same(Datafile.Read(f, e, w.Oodle), x.Item3)) && Table(f, target.P01)));
        if (!w.R.InPlace || !PrefetchTable.Same(now.R01, target.R01) || Differ(now.Copies, target.Copies))
            all.Add((w.R, r, f => Table(f, target.R01)));
        all = [.. all.OrderBy(f => Array.IndexOf(order, f.From.FileName))];
        foreach (var f in all) f.From.CheckCount(f.Entries.Count);
        Store.NoLink([.. all.Select(f => f.From.FileName)]); foreach (var f in all) Append.NoHardLink(f.From);

        var parts = all.Select(f => f.From == w.P && !(out_ && !anew && CutsBack(w.P)) ? WriteWhole(f.From, f.Entries, f.Right, w.Taken.Found == 0, out_, anew) : WriteEnd(f.From, f.Entries, f.Right, w.Taken.Found == 0, out_)).ToList();
        var plan = new Writing([.. parts.Select(f => (f.From.FileName, f.From.Length, f.After))], Needed(parts.Select(f => (f.Grows, f.Most))), parts.Find(f => f.Whole)?.From.FileName);
        Store.Create();
        Space(game, plan.Need, TextTable.StopSpaceGame, plan.Twice is null ? "the new data goes to the end of the files" : $"{plan.Twice} is written a second time before the old one goes");
        if (backup(plan) is { } folder) Keep(folder, [.. all.Select(f => f.From)], plan.Need);
        InTurn(parts.Select(f => (f.From.FileName, (Action)(() => { NotRunning(); f.Do(); }))), order[0] == R01 ? "1" : "2", Store.Open);
        Restored = parts.Count > 0 && parts.All(f => f.Back);
    }

    /// <summary>The forge from before the belts is one to go back to: nothing of them is in it, and it is in order itself. (A take-out by an older version, from a file that a mod tool had
    /// rebuilt, left one without belts that can crash the game.)</summary>
    static bool Good(ForgeFile f, Layer? layer, bool none) => (layer?.Clean ?? none) && (layer is null ? f : f.Under(layer)) is { BootFirst: true, InPlace: true };
    /// <summary>Taking out only has to cut off what an older version put at the end.</summary>
    internal bool CutsBack(ForgeFile f) => Append.Below(Store, f) is { } l && Good(f, l, false);

    /// <summary>How one forge gets changed.</summary>
    /// <param name="Grows">what it takes for good; <paramref name="Most"/>: what it takes at most meanwhile</param>
    /// <param name="Back">it becomes the file from before the belts, to the byte</param>
    internal sealed record Step(ForgeFile From, long After, long Grows, long Most, bool Back, bool Whole, Action Do);

    /// <summary>A forge changed at its end (<see cref="Append"/>): behind everything, or in front of this program's own part when nothing else has written the file since.</summary>
    internal Step WriteEnd(ForgeFile from, List<ForgeEntry> entries, Func<ForgeFile, bool> right, bool none, bool out_)
    {
        var layer = Append.Below(Store, from); long cut = layer?.Cut ?? from.Length; byte[] below = layer is null ? from.Header : Append.Before(layer, from); bool back = out_ && layer is not null && Good(from, layer, false), clean = layer?.Clean ?? none;
        var tail = back ? (Header: below, End: cut, Write: (Action<Stream>)(_ => { })) : from.Tail(entries, cut, below);
        return new(from, tail.End, tail.End - from.Length, from.Length - cut + Math.Max(0, tail.End - from.Length), back, false, () =>
        {
            say(TextTable.WriteChanging(from.FileName)); string path = Path.Combine(game, from.FileName);
            from.Dispose();       // held until now; what happens to the file in this moment is seen by its time and length
            Append.Write(Store, path, from, cut, below, tail.Header, tail.End, tail.Write, () => back ? Opens(path) : Right(path, entries, cut, right));
            Layer? now = null;
            if (!back) try { using var made = ForgeFile.Open(path, FileShare.Read); now = new Layer(from.FileName, cut, Convert.ToHexString(below), made.Length, Convert.ToHexString(made.Header), made.Print(cut), clean, made.Written); }
                catch (Exception ex) when (ex is RefusalException or IOException) { }      // written and right; without the note the next write goes behind this one
            Store.Remember(from.FileName, now);
        });
    }

    /// <summary>A forge written whole in the game's own order, beside the old one (<see cref="Anew"/>); what stood in it before the belts and doesn't any more is kept, so that taking
    /// them out gives that very file again.</summary>
    /// <param name="none">nothing of the belts is in it</param>
    internal Step WriteWhole(ForgeFile from, List<ForgeEntry> entries, Func<ForgeFile, bool> right, bool none, bool out_, bool anew = false)
    {
        string name = from.FileName, made = Store.NewPath(name), kept = Store.NewPath(Path.GetFileName(Store.KeptBytes));
        var note = Anew.Note(Store, from); var layer = Append.Below(Store, from); bool known = !anew && (note is null ? Good(from, layer, none) : Anew.Holds(Store, note)), back = out_ && note is not null && known;
        var before = known && (back || !out_) ? Anew.Before(from, note, layer) : []; if (!back) before = Anew.Kept(before, entries);
        long after = back ? before.Sum(s => s.Size) : ForgeFile.SizeOf(entries), keep = back ? 0 : before.Where(s => s.Id == 0).Sum(s => s.Size), told = 0, all = Math.Max(1, entries.Sum(e => e.Length));
        void Told(long done) { if (all > 4L << 30 && done * 4 / all is > 0 and < 4 and var q && q > told) say(TextTable.WriteSoFar(25 * (told = q))); }
        return new(from, after, after - from.Length + keep - Store.KeptSize, after + keep, back, true, () =>
        {
            say(TextTable.WriteWhole(name, App.Size(after)));
            try
            {
                string? sum = back ? Anew.Put(Store, made, before) : Anew.Put(made, s => from.Write(s, entries, Told));
                if (sum is null || !(back ? Opens(made) : Right(made, entries, 0, right))) throw new RefusalException("READBACK", TextTable.StopReadback(name));
                string? rest = keep == 0 ? "" : Anew.Put(Store, kept, [.. before.Where(s => s.Id == 0)]); if (rest is null) throw new RefusalException("READBACK", TextTable.StopReadback(name));
                if (keep == 0 && before.Count > 0 && !back) File.WriteAllBytes(kept, []);
                NotRunning(); from.Dispose();       // held until now, so nothing has changed it since it was read
                Store.Swap(from); Remade? now = null;
                if (before.Count > 0 && !back) try { using var f = Open(name, FileShare.Read); now = Anew.Noted(f, before, rest); }
                    catch (Exception ex) when (ex is RefusalException or IOException or UnauthorizedAccessException) { }        // written and right; without the note the belts still come out, only not to the byte
                if (!Store.Remember(now)) Facts.Add(TextTable.DetailsNoWayBack(name)); Store.Remember(name, null);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new RefusalException("WRITE", TextTable.StopWrite(name), ex.Message); }
        });
    }

    /// <summary>Each file finished before the next one is begun. What stops one leaves it as it was, and those before it new; <paramref name="again"/> is what to choose then at
    /// the next start.</summary>
    /// <param name="open">whether a file's write is still begun: undoing it didn't work either, and the next start does it</param>
    internal static void InTurn(IEnumerable<(string Name, Action Write)> files, string again, Func<string, bool> open)
    {
        string? done = null;
        foreach (var (name, write) in files)
            try { write(); done = name; }
            catch (Exception ex) when (ex is RefusalException or IOException or UnauthorizedAccessException)
            {
                throw new RefusalException((ex as RefusalException)?.Code ?? "DISK", ex is RefusalException ? ex.Message : TextTable.StopWriteDisk, (ex as RefusalException)?.Why ?? ex.Message,
                    // (that one says already what to do: the next start looks at both files)
                    ex is RefusalException { Code: "MEANWHILE" } ? null : open(name) ? TextTable.StopHalf(name) : done is null ? TextTable.StopNothing : TextTable.StopOneDone(again));
            }
    }

    /// <summary>The most free space it takes to change these files one after the other, and a little over.</summary>
    /// <param name="files">what each takes for good, and at most while it is changed</param>
    internal static long Needed(IEnumerable<(long Grows, long Most)> files)
    {
        long most = 0, more = 0;
        foreach (var (grows, at) in files) { most = Math.Max(most, more + at); more += grows; }
        return most + (64L << 20);
    }

    /// <summary>Two folders whose disks are as large and have as much free are on one disk, whatever their paths say. What is free changes from one question to the next, so nearly as much
    /// will do; two disks taken for one only need more room than they had to.</summary>
    internal static bool OneDisk((long Free, long Total) a, (long Free, long Total) b) => a.Total == b.Total && Math.Abs(a.Free - b.Free) < 1L << 30;

    /// <summary>What is free on a folder's disk. The tests put another one in its place.</summary>
    internal static Func<string, long> Free = folder => Disk(folder).Free;

    [System.Runtime.InteropServices.DllImport("kernel32", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)] static extern int GetDiskFreeSpaceExW(string folder, out long free, out long total, out long all);
    /// <summary>The disk a folder is really on, also where a link in its path leads to another one; of a folder that isn't there yet the one above it counts.</summary>
    internal static (long Free, long Total) Disk(string folder)
    {
        string? d = Path.GetFullPath(folder); while (d is not null && !Directory.Exists(d)) d = Path.GetDirectoryName(d);
        return d is not null && GetDiskFreeSpaceExW(Path.TrimEndingDirectorySeparator(d) + "\\", out long free, out long total, out _) != 0 ? (free, total) : throw new IOException("the disk doesn't say how much is free");
    }

    /// <summary>Refuses when the disk of <paramref name="folder"/> has less free; one that can't be asked is tried.</summary>
    /// <param name="otherwise">what to say then, of what is free, what is needed and what is missing</param>
    static void Space(string folder, long need, Func<string, string, string, string> otherwise, string why)
    {
        long free;
        try { free = Free(folder); } catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException) { return; }
        if (free < need) throw new RefusalException("SPACE", otherwise(App.Size(free), App.Size(need, true), App.Size(need - free, true)), $"{why}: {need} bytes needed, {free} free", TextTable.StopNothing);
    }

    /// <summary>Why this folder can't take a backup of these files; null when it can, as far as that is seen without writing there.</summary>
    public string? NoBackupIn(string folder, IEnumerable<string> names)
    {
        if (!Path.IsPathFullyQualified(folder)) return TextTable.BackupReasonPath;
        try
        {
            folder = Path.GetFullPath(folder);
            return Store.InGame(folder) ? TextTable.BackupReasonGame : Store.MayUse(folder) ? null
                : names.FirstOrDefault(n => Path.Exists(Path.Combine(folder, n))) is { } there ? TextTable.BackupReasonThere(there) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return ex.Message.TrimEnd('.'); }
    }

    /// <summary>The backup the player asked for: these files copied into their folder and compared. Nothing there is overwritten. One made before, by a run that then stopped,
    /// is used again when it is still these very files.</summary>
    internal void Keep(string folder, List<ForgeFile> files, long need)
    {
        RefusalException No(string why) => new("BACKUP", TextTable.StopBackup(why), after: TextTable.StopNothing);
        if (NoBackupIn(folder, files.Select(f => f.FileName)) is { } not) throw No(not);
        if (Store.MayUse(folder))
        {
            say(TextTable.BackupComparing);
            var old = Store.Backup!;
            if (files.Find(f => old.Files.All(k => k.Name != f.FileName)) is { } lacks) throw No(TextTable.BackupReasonLacks(old.Folder, lacks.FileName));
            if (!files.All(f => old.Files.FirstOrDefault(k => k.Name == f.FileName) is { } k && f.CopyTo(Stream.Null) is var sum && sum == k.Sha256 && Store.Sha256(old.PathOf(k)) == sum))
                throw No(TextTable.BackupReasonOlder(old.Folder));
            say(TextTable.BackupCurrent); say(""); return;
        }
        var made = new List<string>(); string? mine = null; var sums = new List<KeptFile>(); var before = Store.Backup is { Whole: true } b ? b : null;
        try
        {
            folder = Path.GetFullPath(folder);
            // on the game's own disk it takes its room beside the new files
            bool here;
            try { here = OneDisk(Disk(folder), Disk(game)); } catch (IOException) { here = string.Equals(Path.GetPathRoot(folder), Path.GetPathRoot(Path.GetFullPath(game)), StringComparison.OrdinalIgnoreCase); }
            Space(folder, files.Sum(f => f.Length) + (here ? need : 0), TextTable.StopSpaceBackup, here ? "the backup and the new data" : "the backup");
            if (!Directory.Exists(folder)) { Directory.CreateDirectory(folder); mine = folder; }
            // noted before the first byte: a run cut short leaves files that the next start can tell of
            Store.NoteBackup(new Kept(folder, false, mine is not null, [.. files.Select(f => new KeptFile(f.FileName, f.Length, ""))]));
            // under another name until all are whole: a copy cut short can't be taken for a backup
            foreach (var f in files)
            {
                say(TextTable.BackupCopying(f.FileName, App.Size(f.Length))); string to = Path.Combine(folder, f.FileName + Store.Part), sum;
                using (var s = HalfDone.Create(to)) { made.Add(to); sum = f.CopyTo(s); s.Flush(true); }
                if (Store.Sha256(to) != sum) throw No(TextTable.BackupReasonWrong);
                sums.Add(new KeptFile(f.FileName, f.Length, sum));
            }
            for (int i = 0; i < files.Count; i++) { string to = Path.Combine(folder, files[i].FileName); File.Move(made[i], to); made[i] = to; }
            Store.NoteBackup(new Kept(folder, true, mine is not null, [.. sums]));
        }
        catch (Exception ex)
        {
            try { made.ForEach(File.Delete); if (mine is not null) Directory.Delete(mine); Store.NoteBackup(before); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            if (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) throw No(ex.Message.TrimEnd('.'));
            throw;
        }
        say(""); say(TextTable.BackupDone);
        if (before is not null && before.There.Count > 0) say(TextTable.BackupOlder(before.Folder, App.Size(before.Size)));
        say("");
    }

    static bool Opens(string path) { try { using var f = ForgeFile.Open(path, FileShare.Read); return true; } catch (RefusalException) { return false; } }

    /// <summary>The changed file read again: its list is the one meant, what stood below the cut stands where it stood, what was added reads back as it was made, and the parts
    /// decode to what they were meant to hold.</summary>
    static bool Right(string path, List<ForgeEntry> want, long cut, Func<ForgeFile, bool> right)
    {
        try
        {
            using var made = ForgeFile.Open(path, FileShare.Read);
            return made.Entries.Count == want.Count && made.Entries.Zip(want).All(q => q.First.Id == q.Second.Id && q.First.Size == q.Second.Length && Row(q.First).AsSpan().SequenceEqual(Row(q.Second))
                && (q.Second.Payload is { } b ? made.Payload(q.First).AsSpan().SequenceEqual(b) : q.Second.Size == 0 || q.Second.Offset + q.Second.Size > cut ||q.First.Offset == q.Second.Offset)) && right(made);
        }
        catch (Exception ex) when (ex is RefusalException or InvalidDataException or IOException) { return false; }
        // a name row but for its links to its neighbours, which follow from the order
        static byte[] Row(ForgeEntry e) => [.. e.Row[..0x1C], .. e.Row[0x24..]];
    }
}

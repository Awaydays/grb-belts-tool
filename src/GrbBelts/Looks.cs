using GrbBelts.Formats;
using static GrbBelts.Formats.Bin;

namespace GrbBelts;

/// <summary>An entry this program adds to DataPC_Resources_patch_01.</summary>
internal sealed record Copy(ulong Id, uint Type, string Name, byte[] Payload, byte[] Prefetch);

/// <summary>One body's row of a belt's table: the look at slot 1, and the elements beside it as raw bytes, each with its slot in front.</summary>
internal sealed record Row(ulong Look, List<byte[]> More);

/// <summary>The game's own belts and vest colours, read from the player's DataPC.forge and DataPC_Resources.forge, and the copies made of them.</summary>
internal sealed class Looks
{
    internal const uint MeshType = 0x415D9568, MaterialType = 0x85C817C3;
    const uint LodSelectorType = 0x51DC6B80, TargetMarker = 0x92B95F74;

    /// <summary>The colours' carrier: DataPC.forge's datafile with VAR_cloth, its type and its prefetch list.</summary>
    public Datafile Cloth = null!;
    public uint ClothType;
    public byte[] ClothPrefetch = [];
    DatafileRecord _figureTag = null!, _figureTable = null!;
    readonly Dictionary<string, DatafileRecord> _tables = [];
    readonly Dictionary<string, List<Copy>> _copies = [];
    readonly Dictionary<ulong, DatafileRecord> _solids = [];

    /// <summary>What the player should know about the sources.</summary>
    public readonly List<string> Notes = [];

    static readonly byte[] NoList = new byte[4];

    Looks() { }
    /// <summary>The Figure belt's table alone: all that <see cref="LookTable(Belt, IReadOnlyDictionary{uint, Row})"/> and the converter need.</summary>
    public Looks(DatafileRecord figureTable) => _figureTable = figureTable;

    static InvalidDataException Odd(DatafileRecord r, string what) => new($"'{r.Name}' (0x{r.Id:X}) {what}");

    static T Reading<T>(string forge, Func<T> read)
    {
        try { return read(); }
        catch (InvalidDataException ex) { throw new RefusalException("SOURCE", TextTable.StopGameBelts, $"{forge}: {ex.Message}", TextTable.StopNothing); }
    }

    public static ForgeEntry Need(ForgeFile f, ulong id, string what) => f.Find(id) ?? throw new RefusalException("SOURCE", TextTable.StopGameBelts, $"{f.FileName} doesn't have {what} (0x{id:X})", TextTable.StopNothing);

    static PrefetchTable Prefetch(ForgeFile f) => PrefetchTable.FromPayload(f.Payload(Need(f, ForgeFile.PrefetchId, "its preload table")));

    /// <summary>All that check and removal need: the carrier.</summary>
    public static Looks ReadCarrier(ForgeFile dataPc, OodleDecompressor od) => Reading(dataPc.FileName, () =>
    {
        var e = Need(dataPc, Recipe.Cloth, "the colours' table file");
        return new Looks { Cloth = Datafile.Read(dataPc, e, od), ClothType = e.Type,ClothPrefetch = Prefetch(dataPc).Rows.GetValueOrDefault(Recipe.Cloth) ?? NoList };
    });

    /// <summary>All that adding needs too: the belts' tables, visuals and meshes, the solid colours.</summary>
    public static Looks Read(ForgeFile dataPc, ForgeFile resources, OodleDecompressor od)
    {
        var l = ReadCarrier(dataPc, od);
        Reading(dataPc.FileName, () => l.ReadTables(dataPc, od));
        Reading($"{dataPc.FileName} or {resources.FileName}", () => { l.CopyLooks(dataPc, resources, od); return 0; });
        return l;
    }

    int ReadTables(ForgeFile dataPc, OodleDecompressor od)
    {
        var team = Datafile.Read(dataPc, Need(dataPc, Recipe.Team, "the belts' tables"), od);
        _figureTag = team.Need(Recipe.FigureTag, "the Figure belt's tag");
        _figureTable = team.Need(Recipe.FigureTable, "the Figure belt's table");
        if (TemplateRecord.Cases(_figureTag.Bytes) is not [{ Lone: Recipe.FigureKey, Keys.Count: 0 }]) throw Odd(_figureTag, "is not of the known form");
        foreach (var b in Recipe.Copies)
        {
            var t = team.Need(b.GameTable, $"the game's table for the {b.Text}");
            if (!Rows(t).SequenceEqual(Rows(_figureTable))) throw Odd(t, "holds more than a belt's look");
            _tables[b.Key] = t;
        }
        var solids = Datafile.Read(dataPc, Need(dataPc, Recipe.Solids, "the vests' solid colours"), od);
        var var7 = Var7;
        foreach (var id in TemplateRecord.Cases(var7.Bytes).SelectMany(c => c.Elements.Where(e => e.Slot == 3)).Select(e => e.Id).Distinct())
        {
            var s = solids.Need(id, "one of the vests' solid colours");
            if (!s.Name.StartsWith(Recipe.Var7Name + "_", StringComparison.Ordinal) || TemplateRecord.Cases(s.Bytes).Count != 0 || Targets(s.Bytes, Recipe.VestPosition) <= 0) throw Odd(s, "is not a solid colour of the known form");
            _solids[id] = s;
        }
        ReadUnlock(dataPc, od);
        return 0;
    }

    DatafileRecord Var7 => Cloth.Need(Recipe.Var7, "the vests' colour table") is var r && r.Name == Recipe.Var7Name && Targets(r.Bytes, Recipe.VestPosition) > 0 ? r : throw Odd(Cloth.Find(Recipe.Var7)!, "is not the vests' colour table of the known form");

    /// <summary>A belt table's rows (MALE, FEMALE) but for the visual each names at slot 1.</summary>
    static List<string> Rows(DatafileRecord t)
    {
        var cs = TemplateRecord.Cases(t.Bytes);
        if (!TemplateRecord.HandlesPlain(t.Bytes) || cs.Count != 2) throw Odd(t, "is not a belt's table of the known form");
        return cs.Select(c =>
        {
            if (c.Keys.Count != 1 || TemplateRecord.ElementSpans(t.Bytes, c).Where(s => s.Slot == 1).ToList() is not [{ Len: 25 } e] || U32(t.Bytes, e.Off + 4) != Recipe.VisualClass) throw Odd(t, "is not a belt's table of the known form");
            return $"{c.Keys[0]:X}|" + string.Join(",", c.Elements.Where(e => e.Slot != 1).Select(e => $"{e.Slot}:{e.Id:X}"));
        }).ToList();
    }

    static ulong Visual(TemplateRecord.CaseEntry c) => c.Elements.Single(e => e.Slot == 1).Id;

    // ================= the colour position =================

    /// <summary>How many colour targets <paramref name="x"/> has, each 16 bytes with a single 1 at <paramref name="at"/>; -1 when one is elsewhere.</summary>
    public static int Targets(byte[] x, int at)
    {
        var os = TemplateRecord.Occurrences32(x, TargetMarker);
        return os.All(o => o + 20 <= x.Length && Enumerable.Range(0, 16).All(k => x[o + 4 + k] == (k == at ? 1 : 0))) ? os.Count : -1;
    }

    /// <summary>The colour targets moved from the vests' position to the belts'.</summary>
    static byte[] Move(byte[] x) => Targets(x, Recipe.VestPosition) > 0 ? ToBelts(x)! : throw new InvalidDataException("a record's colour targets are not the vests'");

    /// <summary>The colour targets of a belt mod's material that are at this position, whatever others it has.</summary>
    static List<int> At(byte[] x, int at) => TemplateRecord.Occurrences32(x, TargetMarker).Where(o => o + 20 <= x.Length && Enumerable.Range(0, 16).All(k => x[o + 4 + k] == (k == at ? 1 : 0))).ToList();
    public static bool InBeltsColour(byte[] x) => At(x, Recipe.BeltPosition).Count > 0;

    /// <summary>A material of a belt mod with each target that is at the vests' position moved to the belts', any other left as it is; null when none is there.</summary>
    public static byte[]? ToBelts(byte[] x)
    {
        var os = At(x, Recipe.VestPosition);
        if (os.Count == 0) return null;
        var y = (byte[])x.Clone();
        foreach (int o in os) { y[o + 4 + Recipe.VestPosition] = 0; y[o + 4 + Recipe.BeltPosition] = 1; }
        return y;
    }

    /// <summary>A record of a belt mod under its new ID, every ID of the map in it replaced, and with <paramref name="colour"/> a material with <see cref="ToBelts"/>.</summary>
    public static DatafileRecord Copied(DatafileRecord r, IReadOnlyDictionary<ulong, ulong> ids, bool colour)
    {
        var y = (byte[])r.Bytes.Clone();
        for (int o = TemplateRecord.BodyOf(y); o + 8 <= y.Length; o++) if (ids.TryGetValue(U64(y, o), out ulong to)) { W64(y, o, to); o += 7; }
        if (colour && r.Type == MaterialType) y = ToBelts(y) ?? y;
        return new DatafileRecord { Id = ids[r.Id], Type = r.Type, Name = r.Name, Bytes = y };
    }

    // ================= the belts' own looks: copies of the visuals and their meshes =================

    void CopyLooks(ForgeFile dataPc, ForgeFile resources, OodleDecompressor od)
    {
        var pd = Prefetch(dataPc); var pr = Prefetch(resources);
        // a slot's tile until its belt brings one: the menu's own placeholder picture
        ulong picture = Recipe.Placeholder - 1;
        var tile = Datafile.Read(resources, Need(resources, picture, "the menu's placeholder picture"), od).Recs is [var p0] && p0.Id == picture ? p0 : throw new InvalidDataException("the menu's placeholder picture is not of the known form");
        // the game's picture is a vest's: a belt is drawn into it, unless it is of another form in this player's files
        var drawn = Drawing.In(tile.Bytes) ?? tile.Bytes;
        foreach (var b in Recipe.Pictured)
        {
            Copy Of(byte[] x) => new(b.Tile, tile.Type, b.TileName, DatafileCodec.Build([new DatafileRecord { Id = b.Tile, Type = tile.Type, Name = b.TileName, Bytes = TemplateRecord.ReplaceId(TemplateRecord.Rename(x, b.TileName), picture, b.Tile) }]), pr.Rows.GetValueOrDefault(b.Tile) ?? NoList);
            _tiles[b.Number] = Of(drawn); _plain[b.Number] = Of(tile.Bytes);
        }
        foreach (var b in Recipe.Copies)
        {
            var found = new List<(ulong Id, string Name, List<DatafileRecord> Recs, byte[] Prefetch)>();
            foreach (var v in TemplateRecord.Cases(_tables[b.Key].Bytes).Select(Visual).Distinct())
            {
                var ve = Need(dataPc, v, "a visual of the game's belt"); var vr = Datafile.Read(dataPc, ve, od).Recs;
                if (vr is not [{ Type: LodSelectorType } one] || one.Id != v) throw new InvalidDataException($"the visual '{ve.Name}' is not of the known form");
                found.Add((v, ve.Name, vr, pd.Rows.GetValueOrDefault(v) ?? NoList));
                foreach (var m in Named(one.Bytes).Where(m => m != v && found.All(f => f.Id != m)))
                {
                    if (resources.Find(m) is not { } me) continue;
                    var mr = Datafile.Read(resources, me, od).Recs;
                    if (mr.Count == 0 || mr[0].Id != m || mr[0].Type != MeshType) throw new InvalidDataException($"the mesh '{me.Name}' is not of the known form");
                    if (!mr.Any(r => r.Type == MaterialType && Targets(r.Bytes, Recipe.VestPosition) > 0)) throw new InvalidDataException($"the mesh '{mr[0].Name}' has no material that takes a vest's colour");
                    found.Add((m, mr[0].Name, mr, pr.Rows.GetValueOrDefault(m) ?? NoList));
                }
            }
            if (found.All(f => f.Recs[0].Type != MeshType)) throw new InvalidDataException($"the visuals of the {b.Text} name no mesh");
            var map = new Dictionary<ulong, ulong>();
            foreach (var r in found.SelectMany(f => f.Recs)) if (!map.ContainsKey(r.Id)) map[r.Id] = b.Chain(map.Count);
            if (map.Count > 64) throw new InvalidDataException($"the {b.Text} is made of {map.Count} records");
            if (Datafile.Hash(found.SelectMany(f => f.Recs)) != b.LooksHash) Notes.Add(TextTable.NoteBeltChanged(b.Text));
            string stem = found[0].Name;
            _copies[b.Key] = found.Select(f =>
            {
                string name = f.Name.IndexOf(stem, StringComparison.Ordinal) is >= 0 and var at ? f.Name[..at] + "TP_" + b.Key + f.Name[(at + stem.Length)..] : $"{f.Name}_{b.Key}";
                var recs = f.Recs.Select(r => ReId(r, map, r.Id == f.Id ? name : null)).ToList();
                return new Copy(map[f.Id], recs[0].Type, name, DatafileCodec.Build(recs), PrefetchTable.Mapped(f.Prefetch, map));
            }).ToList();
            _visuals[b.Key] = map;
        }
    }
    readonly Dictionary<string, Dictionary<ulong, ulong>> _visuals = [];
    readonly Dictionary<int, Copy> _tiles = [], _plain = [];
    /// <summary>The tile a slot has until its belt brings one.</summary>
    public Copy Tile(Belt slot) => _tiles[slot.Number];
    /// <summary>The tile is this program's, as it makes it now or an older version made it (the vest); else a belt mod has brought it.</summary>
    public bool Made(Belt slot, Copy tile) => _tiles.Count > 0 && (tile.Payload.AsSpan().SequenceEqual(_tiles[slot.Number].Payload) || tile.Payload.AsSpan().SequenceEqual(_plain[slot.Number].Payload));

    /// <summary>The u64 values above 2^32 in a record's body, in order, each once.</summary>
    static List<ulong> Named(byte[] r)
    {
        var l = new List<ulong>(); var seen = new HashSet<ulong>();
        for (int o = TemplateRecord.BodyOf(r); o + 8 <= r.Length; o++) if (U64(r, o) is > uint.MaxValue and var v && seen.Add(v)) l.Add(v);
        return l;
    }

    /// <summary>A record under its new ID, every ID of the map in it replaced, a vest-coloured material moved to the belts' colour position.</summary>
    static DatafileRecord ReId(DatafileRecord r, Dictionary<ulong, ulong> map, string? name)
    {
        var y = name is null ? (byte[])r.Bytes.Clone() : TemplateRecord.Rename(r.Bytes, name);
        for (int o = TemplateRecord.BodyOf(y); o + 8 <= y.Length; o++) if (map.TryGetValue(U64(y, o), out ulong to)) { W64(y, o, to); o += 7; }
        if (r.Type == MaterialType && Targets(y, Recipe.VestPosition) > 0) y = Move(y);
        return new DatafileRecord { Id = map[r.Id], Type = r.Type, Name = name ?? r.Name, Bytes = y };
    }

    public IEnumerable<Copy> Copies => Recipe.Copies.SelectMany(b => _copies[b.Key]);

    // ================= the belts' unlock records =================

    /// <summary>The game's unlock record they are copied from and its UI record, by their IDs and bytes; null when the player's DataPC.forge hasn't got them in the
    /// known form.</summary>
    public (ulong Id, ulong Ui, byte[] Record, byte[] UiRecord)? UnlockTemplate { get; private set; }

    void ReadUnlock(ForgeFile dataPc, OodleDecompressor od)
    {
        byte[]? One(ulong id) => dataPc.Find(id) is { } e && Datafile.Read(dataPc, e, od).Recs is [var r] && r.Id == id ? r.Bytes : null;
        try { if (One(Recipe.UnlockTemplate) is { } x && Formats.Unlock.Parse(x) is { Owned: true } u && One(u.Ui) is { } y && Formats.Unlock.IsUi(y)) UnlockTemplate = (u.Id, u.Ui, x, y); }
        catch (RefusalException) { }
    }

    /// <summary>A belt's two unlock records, each a file of its own: the first names the item, the second has its name and picture.</summary>
    public IEnumerable<Copy> Unlock(Belt b, uint text, ulong picture)
    {
        var t = UnlockTemplate!.Value;
        foreach (var (id, type, name, bytes) in new[] { (b.Unlock, Formats.Unlock.Type, b.UnlockName, Formats.Unlock.Copy(t.Record, b.UnlockName, b.Unlock, b.UnlockUi, b.Item)), (b.UnlockUi, Formats.Unlock.UiType, b.UnlockUiName, Formats.Unlock.CopyUi(t.UiRecord, b.UnlockUiName, b.UnlockUi, text, picture)) })
            yield return new Copy(id, type, name, DatafileCodec.Build([new DatafileRecord { Id = id, Type = type, Name = name, Bytes = bytes }]), NoList);
    }

    // ================= the belts' tables, tags and colours =================

    static DatafileRecord Table(ulong id, byte[] bytes) => new() { Id = id, Type = TemplateRecord.BuildTableType, Name = TemplateRecord.NameOf(bytes), Bytes = bytes };

    /// <summary>A belt's tag: the Figure belt's under the belt's own key.</summary>
    public DatafileRecord Tag(Belt b) =>
        Table(b.Tag, TemplateRecord.ReplaceKey(TemplateRecord.ReplaceId(TemplateRecord.Rename(_figureTag.Bytes, b.TagName), Recipe.FigureTag, b.Tag), Recipe.FigureKey, b.LookKey));

    /// <summary>A belt's look table. A copy's rows name the visuals copied from the game's belt. A slot's name the Basic belt until a belt mod replaces the table:
    /// its copy, which takes the colour picked by EDIT COLOR; and the holster part that every character has, which the slot's row of the skeleton parts leaves out.</summary>
    /// <param name="holster">what the slot names for the pistol: <see cref="Parts.StandIn"/>, 0 for none</param>
    public DatafileRecord LookTable(Belt b, ulong holster) => LookTable(b, holster, true);

    /// <summary>The slot's table is as this program makes it with one of these holsters, or an older version made it for a slot without EDIT COLOR, with the game's own Basic belt: no belt mod
    /// has replaced it. Always false for what <see cref="ReadCarrier"/> gives: taking out doesn't ask.</summary>
    public bool Empty(Belt b, DatafileRecord table, IEnumerable<ulong> holsters) => _tables.Count > 0 && holsters.Any(h => table.Bytes.AsSpan().SequenceEqual(LookTable(b, h, true).Bytes) || b.WasPlain && table.Bytes.AsSpan().SequenceEqual(LookTable(b, h, false).Bytes));

    DatafileRecord LookTable(Belt b, ulong holster, bool colours)
    {
        var from = b.Number == 0 ? b : Recipe.Copies[0]; var rows = TemplateRecord.Cases(_tables[from.Key].Bytes);
        return LookTable(b, rows.ToDictionary(r => r.Keys[0], r => new Row(b.Colours && colours ? _visuals[from.Key][Visual(r)] : Visual(r), b.Number == 0 || holster == 0 ? [] : [Holster(holster)])));
    }

    /// <summary>The element that names a skeleton part as the belt's holster.</summary>
    public byte[] Holster(ulong part)
    {
        var t = _figureTable.Bytes; var s = TemplateRecord.ElementSpans(t, TemplateRecord.Cases(t)[0]).First(e => U32(t, e.Off + 4) == Recipe.SkeletonClass);
        var y = t[s.Off..(s.Off + s.Len)]; W32(y, 0, Recipe.HolsterSlot); W64(y, y.Length - 8, part);
        return y;
    }

    /// <summary>The bodies' keys, male first, and the skeleton and the table that are each body's own.</summary>
    public IReadOnlyList<(uint Key, ulong Skeleton, ulong Body)> Bodies => _bodies ??= TemplateRecord.Cases(_figureTable.Bytes).Select(c => (c.Keys[0], c.Elements.First(e => e.Slot == 3).Id, c.Elements.First(e => e.Slot == 2).Id)).ToList();
    IReadOnlyList<(uint, ulong, ulong)>? _bodies;

    /// <summary>A look table of the game's form (the Figure belt's) with these looks and elements, a row per body and a column for every slot used.</summary>
    public DatafileRecord LookTable(Belt b, IReadOnlyDictionary<uint, Row> rows)
    {
        var t = TemplateRecord.ReplaceId(TemplateRecord.Rename(_figureTable.Bytes, b.TableName), Recipe.FigureTable, b.Table);
        for (int i = 0; i < TemplateRecord.Cases(t).Count; i++)
        {
            var c = TemplateRecord.Cases(t)[i]; var row = rows[c.Keys[0]];
            if (c.Elements.Count + row.More.Count > TemplateRecord.MostElements) throw new RefusalException("DOWNLOAD", TextTable.StopManyParts, after: TextTable.ConvertNothing);
            var e = TemplateRecord.ElementSpans(t, c).Single(s => s.Slot == 1);
            W64(t, e.Off + e.Len - 8, row.Look);
            foreach (var m in row.More) t = TemplateRecord.AddElement(t, TemplateRecord.Cases(t)[i], m);
        }
        return Table(b.Table, TemplateRecord.AddColumns(t, rows.Values.SelectMany(r => r.More).Select(m => (U32(m, 0), U32(m, 4)))));
    }

    /// <summary>The colours the player's files offer on the vests, each a pattern record of the game's with its case in the vests' table; what is not of the
    /// known form is left out and said.</summary>
    public List<(Colour Colour, DatafileRecord Pattern, uint VestKey)> Offered(Datafile dbc, List<string> notes)
    {
        var cases = TemplateRecord.Cases(Var7.Bytes).Where(c => c.Keys.Count == 0 && c.Elements.All(e => e.Slot is 1 or 2 or 3) && c.Elements.Count(e => e.Slot == 3) <= 1).Select(c => c.Lone).ToHashSet();
        var byId = new Dictionary<ulong, DatafileRecord>();
        foreach (var r in dbc.Recs) if (r.Type == Camo.PatternType) byId.TryAdd(r.Id, r);
        var res = new List<(Colour, DatafileRecord, uint)>();
        foreach (var c in Recipe.Colours)
        {
            if (byId.TryGetValue(c.Pattern, out var r) && r.Name == c.Name && Camo.ParsePattern(r.Bytes) is { } p && cases.Contains(p.Key) && p.Inner.StartsWith(Stem(c, p.Inner), StringComparison.Ordinal)) res.Add((c, r, p.Key));
            else notes.Add(Note.Quiet(TextTable.DetailsColour(c.Name)));
        }
        return res.Count > 0 ? res : throw new InvalidDataException("none of the vests' colours is in the item container");
    }

    static string Stem(Colour c, string inner) => inner.StartsWith(c.Name, StringComparison.Ordinal) ? c.Name : c.Name[..(c.Name.LastIndexOf('-') + 1)];

    public static DatafileRecord Pattern(Colour c, DatafileRecord vest)
    {
        string stem = Stem(c, Camo.ParsePattern(vest.Bytes)!.Inner);
        var y = Camo.ClonePattern(vest.Bytes, stem, stem == c.Name ? c.NewName : stem + "Belt-", c.NewPattern, c.Key);
        return new DatafileRecord { Id = c.NewPattern, Type = vest.Type, Name = TemplateRecord.NameOf(y), Bytes = y };
    }

    /// <summary>The belts' colour table (the vests' cut to the colours offered, each case under the belts' key) and its solid colours, all at the belts'
    /// colour position.</summary>
    public List<DatafileRecord> ColourTables(IReadOnlyList<(Colour Colour, DatafileRecord Pattern, uint VestKey)> offered)
    {
        var var7 = Var7; var keep = offered.ToDictionary(o => o.VestKey, o => o.Colour);
        var solids = TemplateRecord.Cases(var7.Bytes).Where(c => keep.ContainsKey(c.Lone)).SelectMany(c => c.Elements.Where(e => e.Slot == 3)).Select(e => e.Id).Distinct().ToList();
        var y = TemplateRecord.Strip(var7.Bytes, var7.Id, TemplateRecord.Cases(var7.Bytes).Select(c => c.Lone).Where(k => !keep.ContainsKey(k)).ToHashSet(), new HashSet<uint>(),
            (TemplateRecord.TrailerOf(var7.Bytes, var7.Id)?.Ids ?? []).Where(i => !solids.Contains(i)).ToHashSet());
        foreach (var (key, c) in keep)
        {
            if (TemplateRecord.Occurrences32(y, key).Count != 1) throw Odd(var7, $"holds the colour '{c.Name}' more than once");
            y = TemplateRecord.ReplaceKey(y, key, c.Key);
        }
        var res = new List<DatafileRecord>();
        for (int i = 0; i < solids.Count; i++)
        {
            var s = _solids[solids[i]]; ulong id = Recipe.Solid(i);
            y = TemplateRecord.ReplaceId(y, s.Id, id);
            res.Add(Table(id, Move(TemplateRecord.ReplaceId(TemplateRecord.Rename(s.Bytes, Recipe.ColourTableName + s.Name[Recipe.Var7Name.Length..]), s.Id, id))));
        }
        res.Insert(0, Table(Recipe.ColourTable, Move(TemplateRecord.ReplaceId(TemplateRecord.Rename(y, Recipe.ColourTableName), var7.Id, Recipe.ColourTable))));
        return res;
    }
}

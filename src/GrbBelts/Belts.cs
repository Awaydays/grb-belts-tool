using System.Collections.Concurrent;
using GrbBelts.Formats;
using static GrbBelts.Formats.Bin;

namespace GrbBelts;

/// <summary>The parts of the two patch forges the belts touch, decoded. A record is never changed in place, so a clone shares them.</summary>
internal sealed class Parts
{
    public Datafile Dbc = null!, Boot = null!, English = null!;
    /// <summary>The other languages' text packages, those of a form this program knows.</summary>
    public Dictionary<ulong, Datafile> Languages = [];
    /// <summary>Every datafile with a template record that has the Figure belt's key, a vest colour's or a belt's in a key list.</summary>
    public Dictionary<ulong, Datafile> Templates = [];
    /// <summary>patch_01's own copy of the colours' carrier (DataPC.forge's MIS_Becker_RifleY1E2), or null when it has none.</summary>
    public Datafile? Cloth;
    public PrefetchTable P01 = null!, R01 = null!;
    /// <summary>The entries of DataPC_Resources_patch_01 with an ID of this program's, and the slots' tiles.</summary>
    public Dictionary<ulong, Copy> Copies = [];
    /// <summary>The belts' unlock records: entries of DataPC_patch_01.</summary>
    public Dictionary<ulong, Copy> Unlocks = [];
    /// <summary>Pictures a slot's tile would take the place of that a mod uses, as a file under another name or for an item of its own: not this program's to change.</summary>
    public HashSet<ulong> OtherTiles = [];
    /// <summary>Skeleton parts named by the list every character gets that hold a pistol holster beside the game's usual one.</summary>
    public HashSet<ulong> HolsterParts = [];
    /// <summary>Of the skeleton parts named by the tables that stand in slots: whether each holds the pistol. One that isn't there, or can't be read, has no line.</summary>
    public Dictionary<ulong, bool> Named = [];
    /// <summary>The game's holster while every character gets it from that list: a slot's table names it in the list's place while its belt is worn, unless the belt has one of its own.
    /// 0 when a mod has taken it out: then nothing of this program's brings it back, and a holster that is an item of its own has no rival. One that a mod has put into the list stays there.</summary>
    public ulong StandIn => Team?.Find(Recipe.SkeletonParts) is not { } r || TemplateRecord.Cases(r.Bytes).Where(c => c.Keys.Count == 0).Any(c => c.Elements.Any(e => e.Id == Recipe.ThighHolster)) ? Recipe.ThighHolster : 0;
    /// <summary>No gear is known to bring a second pistol holster beside a slot's.</summary>
    public bool OneHolster;
    /// <summary>What the reader left alone, for the player.</summary>
    public List<string> Notes = [];

    public Parts Clone() => new()
    {
        HolsterParts = HolsterParts, Named = Named,
        Dbc = Dbc.Clone(), Boot = Boot.Clone(), English = English.Clone(), Cloth = Cloth?.Clone(), Templates = Templates.ToDictionary(t => t.Key, t => t.Value.Clone()), Languages = Languages.ToDictionary(t => t.Key, t => t.Value.Clone()),
        P01 = P01.Clone(), R01 = R01.Clone(), Copies = new(Copies), Unlocks = new(Unlocks), OtherTiles = [.. OtherTiles], Notes = [.. Notes],
    };

    /// <summary>Of this program's things there are at most those a belt mod brings for a slot: its table, its tile, its item. None of the belts' own is there.</summary>
    public bool OnlySlotContent
    {
        get
        {
            var brought = Recipe.Slots.SelectMany(b => new[] { b.Table, b.Item, b.Tile }).ToHashSet();
            return Unlocks.Count == 0 && !Datafiles.SelectMany(d => d.Recs).Any(r => Recipe.Own(r.Id) && !brought.Contains(r.Id)) && Copies.Keys.All(brought.Contains)
                && NoLookKeys;
        }
    }
    /// <summary>The look keys' list has none of the belts' entries. With belts there that is another mod's doing, which has replaced it: every version of this program makes them.</summary>
    public bool NoLookKeys => LookRegistry.Parse(Boot.Need(LookRegistry.RecordId, "the look keys' list").Bytes).Groups.All(g => g.Members.All(m => !Recipe.AllKeys.Contains(m.Key)));

    /// <summary>The records of every datafile in the order <paramref name="was"/> has them, this program's too; those it hasn't after them all, so that each record keeps
    /// its number. Not so in the container of items when new ones come in, or when an older version had put them at the end: there each of this program's has the place among those
    /// of its type that <see cref="Items.Register"/> gave it.</summary>
    public void InOrderOf(Parts was)
    {
        foreach (var (a, b) in Datafiles.Select(d => (was.Datafiles.FirstOrDefault(x => x.Id == d.Id), d)))
        {
            static HashSet<ulong> Mine(Datafile d) => [.. d.Recs.Select(r => r.Id).Where(Recipe.Own)];
            // (nor when other mods' records come back into it, or to another place in it: this program's would stand beside another type's then)
            static IEnumerable<ulong> Theirs(Datafile d) => d.Recs.Select(r => r.Id).Where(i => !Recipe.Own(i));
            if (a is null || b == Dbc && !(Items.AmongTheirs(a) && Theirs(a).SequenceEqual(Theirs(b)) && Mine(a).SetEquals(Mine(b)))) continue;
            var own = b.Recs.Where(r => Recipe.Own(r.Id)).ToDictionary(r => r.Id); var others = new Queue<DatafileRecord>(b.Recs.Where(r => !Recipe.Own(r.Id)));
            var l = new List<DatafileRecord>();
            // (a carrier made afresh after a game update can hold fewer records than there were)
            foreach (var r in a.Recs) if (Recipe.Own(r.Id) ? own.Remove(r.Id, out var x) : others.TryDequeue(out x)) l.Add(x);
            l.AddRange(others);
            l.AddRange(b.Recs.Where(r => own.ContainsKey(r.Id)));
            b.Recs = l;
        }
    }

    /// <summary>A copy with this datafile in the place of the one with its ID.</summary>
    public Parts With(Datafile d)
    {
        var g = Clone();
        if (d.Id == Dbc.Id) g.Dbc = d; else if (d.Id == Boot.Id) g.Boot = d; else if (d.Id == English.Id) g.English = d; else if (d.Id == Cloth?.Id) g.Cloth = d;
        else if (Languages.ContainsKey(d.Id)) g.Languages[d.Id] = d; else g.Templates[d.Id] = d;
        return g;
    }

    /// <summary>The datafile of the belts' own look records.</summary>
    public Datafile? Team => Templates.GetValueOrDefault(Recipe.Team);
    /// <summary>The text packages, English first.</summary>
    public IEnumerable<Datafile> Texts => Languages.Values.Prepend(English);
    public IEnumerable<Datafile> Datafiles => Templates.Values.Concat([Dbc, Boot]).Concat(Texts).Concat(Cloth is null ? [] : [Cloth]);

    internal static ForgeEntry Need(ForgeFile f, ulong id, string name) => f.Find(id) ?? throw new RefusalException("MISSING", Directory.Exists(f.Path) ? TextTable.StopMissingInFolder(f.FileName) : TextTable.StopMissingFile(f.FileName), $"'{name}' (0x{id:X})");

    /// <summary>The texts of another language than English; what can't be read of them is left alone, and that language goes without the slots' names.</summary>
    internal void TakeLanguage(string name, Func<Datafile> read, ConcurrentBag<string> notes)
    {
        try { var d = read(); Belts.Readable(d); Languages[d.Id] = d; }
        catch (Exception ex) when (ex is RefusalException or InvalidDataException) { notes.Add(Belts.NoNames(name)); notes.Add(Note.Quiet(TextTable.DetailsReason(name, RefusalException.Cause(ex)))); }
    }

    /// <param name="dataPc">DataPC.forge, where the game's own skeleton parts are</param>
    public static Parts Read(ForgeFile p01, ForgeFile r01, OodleDecompressor od, ForgeFile? dataPc = null)
    {
        Datafile One(ulong id, string name) => Datafile.Read(p01, Need(p01, id, name), od);
        PrefetchTable Rows(ForgeFile f)
        {
            try { return PrefetchTable.FromPayload(f.Payload(Need(f, ForgeFile.PrefetchId, "PrefetchingFileInfos"))); }
            catch (InvalidDataException ex) { throw new RefusalException("DATA", TextTable.StopUnreadForge(f.FileName), "the preload table: " + ex.Message, TextTable.StopNothing); }
        }
        var g = new Parts { Dbc = One(Recipe.Dbc, "DBContainerEntry"), Boot = One(Recipe.Boot, "Game Bootstrap Settings"), English = One(Recipe.English, "LocalizationPackage_English(US)"), P01 = Rows(p01), R01 = Rows(r01) };
        if (g.Dbc.Recs.Where(r => Recipe.InBand(r.Id) && !Recipe.Own(r.Id)).Select(r => r.Id).Concat(Recipe.OtherToolMarks.Where(m => p01.Find(m) is not null || g.Dbc.Find(m) is not null)).FirstOrDefault() is not 0 and var other)
            throw new RefusalException("OTHERTOOL", TextTable.StopOtherTool, $"0x{other:X}", TextTable.StopNothing);
        if (p01.Find(Recipe.Cloth) is { } ce) g.Cloth = Datafile.Read(p01, ce, od);
        var notes = new ConcurrentBag<string>();
        foreach (var id in Recipe.Languages)
            if (p01.Find(id) is { } e) g.TakeLanguage(e.Name, () => Datafile.Read(p01, e, od), notes);
        var vests = g.Dbc.Recs.Where(r => r.Type == Camo.PatternType && Recipe.Colours.Any(c => c.Pattern == r.Id)).Select(r => Camo.ParsePattern(r.Bytes)?.Key ?? 0).ToHashSet();
        var keys = vests.Append(Recipe.FigureKey).Concat(Recipe.AllKeys).ToHashSet();
        keys.Remove(0);
        var found = new ConcurrentBag<Datafile>(); var read = new HashSet<ulong>([ForgeFile.MetaId, ForgeFile.PrefetchId, Recipe.Dbc, Recipe.Boot, Recipe.English, Recipe.Cloth, .. Recipe.Languages]);
        g.Unlocks = p01.Entries.Where(e => Recipe.Own(e.Id)).ToDictionary(e => e.Id, e => new Copy(e.Id, e.Type, e.Name, p01.Payload(e), g.P01.Rows.GetValueOrDefault(e.Id) ?? []));
        ForgeFile.Each(p01.Entries.Where(e => !read.Contains(e.Id) && !g.Unlocks.ContainsKey(e.Id)), e =>
        {
            Datafile d;
            try { d = Datafile.Read(p01, e, od); }
            catch (RefusalException) when (Recipe.KeyRecords.All(k => k.Id != e.Id)) { notes.Add(Note.Quiet(TextTable.DetailsUnread(e.Name, $"0x{e.Id:X}"))); return; }
            if (d.Recs.Any(r => TemplateRecord.IsTemplateType(r.Type) && (Recipe.Own(r.Id) || TemplateRecord.KeyLists(r.Bytes).Any(l => l.Keys.Any(keys.Contains))))) found.Add(d);
        });
        g.Templates = found.OrderBy(d => d.Id).ToDictionary(d => d.Id);
        g.Notes = [.. notes.Order()];
        Need(p01, Recipe.Team, "TEAMMATE_Template");
        ForgeFile[] forges = dataPc is null ? [p01, r01] : [p01, r01, dataPc];
        if (g.Team?.Find(Recipe.SkeletonParts) is { } list)
            g.HolsterParts = TemplateRecord.Cases(list.Bytes).SelectMany(c => c.Elements).Select(e => e.Id).Distinct().Where(i => i != Recipe.ThighHolster && Skeleton.HoldsPistol(i, forges, od) == true).ToHashSet();
        // (a skeleton part may be named where a model stands: its file says what it is)
        if (g.Team is { } team)
        {
            var slots = Recipe.Slots.Select(b => b.Table).ToHashSet();
            foreach (var i in team.Recs.Where(r => slots.Contains(r.Id)).SelectMany(r => TemplateRecord.Cases(r.Bytes)).SelectMany(c => c.Elements).Select(e => e.Id).Distinct())
                if (forges.Any(f => f.Find(i) is { Type: Recipe.SkeletonClass }) && Skeleton.HoldsPistol(i, forges, od) is { } holds) g.Named[i] = holds;
        }
        var tiles = Recipe.Pictured.ToDictionary(b => b.Tile);
        foreach (var e in r01.Entries)
        {
            if (tiles.TryGetValue(e.Id, out var b) && e.Name != b.TileName) g.OtherTiles.Add(e.Id);
            else if (b is not null || Recipe.Own(e.Id)) g.Copies[e.Id] = new Copy(e.Id, e.Type, e.Name, r01.Payload(e), g.R01.Rows.GetValueOrDefault(e.Id) ?? []);
        }
        // or one that an item of a mod's shows (a name record ends with its picture's MapDesc): not where this program's picture stands already. (The category shows this program's
        // too, also while a mod's install has taken the file with the pictures back.)
        foreach (var b in g.Dbc.Recs.Where(r => !Recipe.Own(r.Id) && r.Id != Recipe.Category && r.Bytes.Length >= 8).Select(r => tiles.GetValueOrDefault(U64(r.Bytes, r.Bytes.Length - 8) - 1)).OfType<Belt>())
            if (!g.Copies.ContainsKey(b.Tile)) g.OtherTiles.Add(b.Tile);
        return g;
    }
}

internal enum State { Gone, Partial, Intact }

/// <summary>What stands in a slot: the records and the file a belt mod may have replaced, each as found or null.</summary>
internal sealed record Content(DatafileRecord? Table = null, DatafileRecord? Item = null, Copy? Tile = null);

/// <summary>The belts put into the decoded parts, taken out of them, and looked for in them. Nothing here writes a file.</summary>
internal static class Belts
{
    internal static T Reading<T>(Func<T> f)
    {
        Datafile.Last = null;
        try { return f(); }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IndexOutOfRangeException or InvalidOperationException or KeyNotFoundException or OverflowException)
        { throw new RefusalException("FORM", new[] { "look registry: ", "the look keys' list " }.Any(r => ex.Message.StartsWith(r, StringComparison.Ordinal)) ? TextTable.StopLookKeys : TextTable.StopUnreadPart, Datafile.LastRead is { } at ? $"{ex.Message}. {(Known(ex) ? "In" : "Looked up last, not always the part at fault")}: {at}" : ex.Message, TextTable.StopNothing); }
        // (whoever reads a text package or the preload table's list has said just before whose it is; for everything else only the last look-up is known, and that part may be in order)
        static bool Known(Exception ex) => new[] { "text package: ", "prefetch list: " }.Any(r => ex.Message.StartsWith(r, StringComparison.Ordinal));
    }

    // ================= out =================

    /// <param name="Strings">the texts' IDs: by a belt's name record that of its usual name, by its item that of the name the player gave the slot</param>
    /// <param name="Names">the slots' names of the player's</param>
    public sealed record Taken(Parts Clean, int Found, Dictionary<ulong, uint> Strings, SortedDictionary<int, Content> Slots, SortedDictionary<int, string> Names);

    /// <summary>The parts without anything of this program's: its records, slots, keys, cases, names, entries and rows, whatever else mods have changed since;
    /// and what stood in each belt slot, so that a belt mod's work can go in again. <paramref name="carrier"/>: the hash of what this program made patch_01's
    /// colours' carrier from; the carrier goes when that is all it is without the belts (a game update may have changed DataPC.forge's since), and stays when
    /// a mod has changed it.</summary>
    /// <param name="called">the names this program has noted for slots: where a mod's item container took a slot's records out, only that note says whose text its name is</param>
    public static Taken Subtract(Parts from, Looks looks, string? carrier = null, IReadOnlyDictionary<int, string>? called = null) => Reading(() =>
    {
        var g = from.Clone();
        int n = 0;
        var slots = new SortedDictionary<int, Content>();
        foreach (var b in Recipe.Slots)
        {
            var c = new Content(g.Team?.Find(b.Table), g.Dbc.Find(b.Item), g.Copies.GetValueOrDefault(b.Tile));
            if (c.Table is not null || c.Item is not null || c.Tile is not null || g.Dbc.Find(b.Ui) is not null)
                slots[b.Number] = c with { Table = c.Table is { } t && looks.Empty(b, t, [Recipe.ThighHolster, 0]) ? null : c.Table, Tile = c.Tile is { } p && looks.Made(b, p) ? null : c.Tile };
        }
        // the names: each belt's name record says which text is its own; that of a slot the player has named has the usual name in the second line, by which the first is known
        Readable(g.English);
        var strings = new Dictionary<ulong, uint>(); var names = new SortedDictionary<int, string>(); var pack = LocalizationPackage.Parse(TextRecord(g.English).Bytes);
        string? English(uint id) { TextRecord(g.English); return pack.TextOf(id); }     // (looked up again, for the message when a text can't be read)
        foreach (var b in Recipe.All)
            if (g.Dbc.Find(b.Ui) is { } ui && Items.NameId(ui) is not 0 and var s)
            {
                if (Items.SecondId(ui) is not 0 and var second) { strings[b.Ui] = second; strings[b.Item] = s; if (English(second) == b.Text && English(s) is { } called && !called.Any(char.IsControl)) names[b.Number] = called; }
                else strings[b.Ui] = s;
            }
        var cat = g.Dbc.Need(Recipe.Category, "the Ghillies category");
        uint ct = Items.NameId(cat);
        if ((Items.Picture(cat) == Recipe.Placeholder || Items.Picture(cat) == Recipe.Standard.Tile + 1) && ct is not (0 or Recipe.CategoryString) && English(ct) is null or Recipe.CategoryText)
        {
            strings[cat.Id] = ct; n++;
            g.Dbc.Set(cat, Items.Named(cat, cat.Id, Recipe.CategoryString, 0));
        }
        var noted = (called ?? new Dictionary<int, string>()).Where(c => c.Key is >= 1 and <= Recipe.MostSlots && g.Dbc.Find(Recipe.Slots[c.Key - 1].Ui) is null).ToList();
        foreach (var d in g.Texts)
        {
            var rec = TextRecord(d); var texts = LocalizationPackage.Parse(rec.Bytes); int cut = 0;
            // only beside the slot's usual name: alone the same words are a mod's
            var beside = texts.Ids.Where(s => s > Recipe.LastGameText).Select(texts.TextOf).ToHashSet(); var lone = noted.Where(c => beside.Contains(Recipe.Slots[c.Key - 1].Text)).Select(c => c.Value).ToHashSet();
            foreach (var b in Recipe.All) if (strings.TryGetValue(b.Item, out uint own) && texts.TextOf(strings[b.Ui]) == b.Text && texts.TextOf(own) is not null) { texts.Remove(own); cut++; }
            foreach (var (id, s) in strings.ToList()) if (Text(id) is { } usual && texts.TextOf(s) == usual) { texts.Remove(s); cut++; }
            // names whose records a mod's item container took out: the items' texts are only this program's; "Belts" is when it stands right before the first of them
            foreach (var s in texts.Ids.Where(s => s > Recipe.LastGameText).ToList())
                if (texts.TextOf(s) is { } t && Recipe.All.FirstOrDefault(b => b.Text == t) is { } b)
                {
                    texts.Remove(s); strings.TryAdd(b.Ui, s); cut++;
                    if (b == Recipe.Standard && texts.TextOf(s - 1) == Recipe.CategoryText) { texts.Remove(s - 1); strings.TryAdd(Recipe.Category, s - 1); }
                }
                else if (texts.TextOf(s) is { } own && lone.Contains(own)) { texts.Remove(s); cut++; }
            // a package that states too few blocks for another reason is put right too, so that it is the same with the belts taken out again
            if (texts.Encode() is var y && !y.AsSpan().SequenceEqual(rec.Bytes)) { d.Set(rec, y); n += cut; }
        }
        // the item container
        var gh = g.Dbc.Need(Recipe.Ghillies, "the Ghillies list");
        if (Items.Fill(gh, []) is { } less) { n++; g.Dbc.Set(gh, less); }
        n += Items.Unregister(g.Dbc);
        // the look templates
        foreach (var d in g.Templates.Values)
        {
            n += d.Recs.RemoveAll(r => Recipe.Own(r.Id));
            foreach (var r in d.Recs.Where(r => TemplateRecord.IsTemplateType(r.Type)).ToList()) n += Strip(d, r);
        }
        var br = g.Boot.Need(LookRegistry.RecordId, "the look keys' list");
        var reg = LookRegistry.Parse(br.Bytes);
        reg.Remove(Recipe.AllKeys, Recipe.LookGroups);
        if (reg.Serialize() is var ry && !ry.AsSpan().SequenceEqual(br.Bytes)) { n++; g.Boot.Set(br, ry); }
        // the colours' carrier: it goes when it is DataPC.forge's again
        if (g.Cloth is { } cl)
        {
            int m = 0;
            if (cl.Find(Recipe.VarCloth) is { } vc && MainCase(vc) is var main && main.Elements.Any(e => e.Slot == Recipe.Column && Recipe.Own(e.Id))) { m++; cl.Set(vc, TemplateRecord.RemoveElement(vc.Bytes, main, Recipe.Column)); }
            foreach (var r in cl.Recs.Where(r => TemplateRecord.IsTemplateType(r.Type)).ToList()) m += Strip(cl, r);
            n += m;
            if (Same(cl, looks.Cloth) || carrier is not null && Datafile.Hash(cl.Recs) == carrier) g.Cloth = null;
        }
        if (g.Cloth is null) g.P01.Rows.Remove(Recipe.Cloth);
        // the copied looks and the slots' tiles
        n += g.Copies.Count + g.Unlocks.Count; g.Copies.Clear(); g.Unlocks.Clear();
        if (g.P01.Rows.GetValueOrDefault(Recipe.Dbc) is { } list && Listed(list) is var items && items.RemoveAll(i => Recipe.Own(i.Target)) is > 0 and var listed) { n += listed; g.P01.Rows[Recipe.Dbc] = PrefetchTable.With(list, items); }
        var tiles = Recipe.Tiles.Where(t => !g.OtherTiles.Contains(t)).ToHashSet();
        foreach (var t in new[] { g.P01, g.R01 }) foreach (var id in t.Rows.Keys.Where(i => Recipe.Own(i) || t == g.R01 && tiles.Contains(i)).ToList()) { t.Rows.Remove(id); n++; }
        // an empty slot leaves the gear menu, also when a mod has put the empty list back by itself
        if (n > 0 && Items.Empty(g.Dbc.Need(Recipe.Ghillies, "the Ghillies list"))) foreach (var c in Recipe.Containers) if (g.Dbc.Find(c) is { } r && Items.ShowSlot(r, false) is { } y) g.Dbc.Set(r, y);
        return new Taken(g, n, strings, slots, names);
    });

    public static bool Same(Datafile a, Datafile b) => a.Recs.Count == b.Recs.Count && a.Recs.Zip(b.Recs).All(q => q.First.Id == q.Second.Id && q.First.Bytes.AsSpan().SequenceEqual(q.Second.Bytes));

    /// <summary>What the preload table's list of the item container names.</summary>
    internal static List<(ulong Target, byte[] Item)> Listed(byte[] list) { Datafile.Last = (new Datafile { Id = ForgeFile.PrefetchId, Name = "PrefetchingFileInfos", Where = Patcher.P01 }, null); return PrefetchTable.Items(list); }

    static string? Text(ulong id) => id == Recipe.Category ? Recipe.CategoryText : Recipe.All.FirstOrDefault(b => b.Ui == id)?.Text;

    static int Strip(Datafile d, DatafileRecord r)
    {
        Datafile.Last = (d, r);
        var y = TemplateRecord.Strip(r.Bytes, r.Id, Recipe.LoneKeys, Recipe.ListKeys, (TemplateRecord.TrailerOf(r.Bytes, r.Id)?.Ids ?? []).Where(Recipe.Own).ToHashSet());
        if (ReferenceEquals(y, r.Bytes)) return 0;
        d.Set(r, y);
        return 1;
    }

    /// <summary>The text package of a file. The game has one in each. A mod's file can have more packages behind it (in the one that was seen, smaller ones of the game's, from DataPC.forge): then it is the first,
    /// with the file's ID, by which the game asks for it. Not when one of the others is a package that the slots' names go into too: nobody can tell which of the two the game takes.</summary>
    public static DatafileRecord TextRecord(Datafile d)
    {
        var l = d.Recs.Where(r => r.Type == LocalizationPackage.RecordType).ToList();
        bool first = l.Count > 1 && l.Count == d.Recs.Count && l[0].Id == d.Id && l.DistinctBy(r => r.Id).Count() == l.Count && !l.Skip(1).Any(r => r.Id == Recipe.English || Recipe.Languages.Contains(r.Id));
        Datafile.Last = (d, first || l.Count == 1 ? l[0] : null);
        return first || l.Count == 1 ? l[0] : throw new InvalidDataException($"the text package '{d.Name}' (0x{d.Id:X}, {d.Stored} bytes) is not one record: it has {l.Count} of them, and {d.Recs.Count} records in all");
    }

    /// <summary>The IDs of the texts in the packages behind a file's own. Those stay as they are, but the game looks through every package, so no name may get an ID of theirs.</summary>
    internal static HashSet<uint> Beside(Datafile d)
    {
        var own = TextRecord(d);
        return [.. d.Recs.Where(r => r.Type == LocalizationPackage.RecordType && r != own).SelectMany(r => { Datafile.Last = (d, r); return LocalizationPackage.Parse(r.Bytes).Ids; })];
    }

    /// <summary>Refuses a file of texts now, before anything is written, when not all of its packages can be read.</summary>
    internal static void Readable(Datafile d) { LocalizationPackage.Parse(TextRecord(d).Bytes); Beside(d); }

    static TemplateRecord.CaseEntry MainCase(DatafileRecord cloth) => TemplateRecord.Cases(cloth.Bytes).MaxBy(c => c.Elements.Count) ?? throw new InvalidDataException($"'{cloth.Name}' has no case");

    // ================= in =================

    /// <summary>The belts added to parts that hold nothing of them, with the slots of <paramref name="slots"/>: what a belt mod brought for one goes in as it is,
    /// what is missing is made. <paramref name="strings"/>: the text IDs an earlier run used, taken again when free. <paramref name="called"/>: the names the player gave
    /// slots; those of slots that aren't there don't count.</summary>
    public static Parts Add(Parts clean, Looks looks, IReadOnlyDictionary<int, Content> slots, IReadOnlyDictionary<ulong, uint>? strings = null, IReadOnlyDictionary<int, string>? called = null) => Reading(() =>
    {
        var g = clean.Clone(); var belts = Recipe.With(slots.Keys).ToList();
        var offered = looks.Offered(g.Dbc, g.Notes); g.Notes.AddRange(looks.Notes);
        var cat = g.Dbc.Need(Recipe.Category, "the Ghillies category");
        bool named = Items.NameId(cat) == Recipe.CategoryString && Items.Picture(cat) == 0;   // false: a mod has given it another name or a picture already, and it stays as that mod made it
        var own = belts.Where(b => called?.ContainsKey(b.Number) == true).ToDictionary(b => b.Item, b => (Name: called![b.Number], Usual: b.Text));
        var names = Names(g, [.. named ? new[] { cat.Id } : [], .. belts.Select(b => b.Ui), .. own.Keys], strings, own);
        uint Shown(Belt b) => names[own.ContainsKey(b.Item) ? b.Item : b.Ui];
        // the items, their names, the colours' patterns
        var none = g.Dbc.Need(Recipe.NoneItem, "the empty Ghillies item"); var ui = g.Dbc.Need(Recipe.UiTemplate, "the name record copied for a belt");
        var adds = new List<DatafileRecord>();
        foreach (var b in belts)
        {
            Datafile.Last = (g.Dbc, none);
            adds.Add(slots.GetValueOrDefault(b.Number)?.Item is { } was && !Items.Made(was, none, b) ? was : Items.Item(none, b, offered.Select(o => o.Colour.NewPattern).ToList()));
            // a slot with a name of the player's says in the second line which one it is
            adds.Add(Items.Ui(ui, b, Shown(b), Picture(g, b), own.ContainsKey(b.Item) ? names[b.Ui] : 0));
        }
        adds.AddRange(offered.Select(o => Looks.Pattern(o.Colour, o.Pattern)));
        adds.AddRange(ColourGroups(g, offered.Select(o => o.Colour)));
        Items.Register(g.Dbc, adds);
        Unlocks(g, looks, belts, Shown);
        // the Ghillies slot in the gear menu, under the name Belts unless a mod has already renamed it
        var gh = g.Dbc.Need(Recipe.Ghillies, "the Ghillies list"); g.Dbc.Set(gh, Items.Fill(gh, belts)!);
        foreach (var c in Recipe.Containers) { var r = g.Dbc.Need(c, "the gear menu"); if (Items.ShowSlot(r, true) is { } y) g.Dbc.Set(r, y); }
        if (named) g.Dbc.Set(cat, Items.Named(cat, cat.Id, names[cat.Id], Picture(g, Recipe.Standard)));
        else g.Notes.Add(TextTable.NoteRenamed);
        Templates(g, looks, slots, offered.ToDictionary(o => o.VestKey, o => o.Colour));
        foreach (var c in looks.Copies.Concat(slots.Select(s => s.Value.Tile ?? looks.Tile(Recipe.Slots[s.Key - 1])).Append(looks.Tile(Recipe.Standard)).Where(c => !g.OtherTiles.Contains(c.Id))))
        {
            g.Copies.Add(c.Id, c);
            g.R01.Rows.Add(c.Id, c.Prefetch.Length > 0 ? c.Prefetch : looks.Tile(Recipe.Pictured.First(b => b.Tile == c.Id)).Prefetch);
        }
        foreach (var b in belts.Where(b => b.Number > 0 && g.OtherTiles.Contains(b.Tile))) g.Notes.Add(Note.Quiet(TextTable.DetailsPicture($"{b.Number:D2}")));
        return g;
    });

    /// <summary>What a belt's item shows: its own picture; where a mod uses that one for something else the picture the other belts share, and where that is taken too the game's
    /// empty place for a vest.</summary>
    static ulong Picture(Parts g, Belt b) => !g.OtherTiles.Contains(b.Tile) ? b.Tile + 1 : !g.OtherTiles.Contains(Recipe.Standard.Tile) ? Recipe.Standard.Tile + 1 : Recipe.Placeholder;

    /// <summary>For each colour a group of unlocks of its own, copied from the one that has the vest's colour: without it the colour is marked "new" after every start. The
    /// game's own groups stay as they are.</summary>
    static IEnumerable<DatafileRecord> ColourGroups(Parts g, IEnumerable<Colour> colours)
    {
        var by = new Dictionary<ulong, DatafileRecord>();
        foreach (var r in g.Dbc.Recs.Where(r => r.Type == Formats.Unlock.GroupType && !Recipe.Own(r.Id))) foreach (var m in Formats.Unlock.Members(r.Bytes) ?? []) by.TryAdd(m, r);
        bool all = true;
        foreach (var c in colours)
            if (by.TryGetValue(c.Pattern, out var r)) yield return new DatafileRecord { Id = c.Group, Type = r.Type, Name = c.GroupName, Bytes = Formats.Unlock.CopyGroup(r.Bytes, c.GroupName, c.Group, c.NewPattern) };
            else all = false;
        if (!all) g.Notes.Add(TextTable.NoteMarkedColours);
    }

    /// <param name="package">such as LocalizationPackage_French(France)</param>
    internal static string NoNames(string package) => TextTable.NoteNoNames(package[(package.IndexOf('_') + 1)..].Split('(')[0]);

    /// <summary>Each belt's unlock record, so that its "new" mark stays away once the player has looked at it. Without them everything else works, so a game whose files
    /// don't let them in gets the belts all the same.</summary>
    static void Unlocks(Parts g, Looks looks, List<Belt> belts, Func<Belt, uint> name)
    {
        try
        {
            if (looks.UnlockTemplate is not { } t) throw new InvalidDataException("no unlock record to copy");
            var made = belts.SelectMany(b => looks.Unlock(b, name(b), Picture(g, b))).ToList();
            g.P01.Rows[Recipe.Dbc] = Items.RegisterFiles(g.Dbc, g.P01.Rows.GetValueOrDefault(Recipe.Dbc) ?? throw new InvalidDataException("the preload table has no list of the item container"),
                made.Select(c => (c.Id, c.Type == Formats.Unlock.Type ? t.Id : t.Ui)));
            foreach (var c in made) { g.Unlocks.Add(c.Id, c); g.P01.Rows.Add(c.Id, c.Prefetch); }
        }
        catch (InvalidDataException ex) { g.Notes.Add(TextTable.NoteMarkedBelts); g.Notes.Add(Note.Quiet(TextTable.DetailsUnlock(ex.Message))); }
    }

    /// <summary>A text ID for each of the names, the same in every language, and the texts put into every package.</summary>
    /// <param name="own">the slots' names of the player's, by the slot's item, with the usual ones: a language that can't write such a name gets the usual one</param>
    internal static Dictionary<ulong, uint> Names(Parts g, IReadOnlyList<ulong> ids, IReadOnlyDictionary<ulong, uint>? strings, Dictionary<ulong, (string Name, string Usual)> own)
    {
        var packs = g.Texts.Select(d => (File: d, Rec: TextRecord(d))).Select(p => (p.File, p.Rec, Texts: LocalizationPackage.Parse(p.Rec.Bytes))).ToList();
        var used = packs.SelectMany(p => p.Texts.Ids).Concat(g.Texts.SelectMany(Beside)).ToHashSet(); uint next = Recipe.LastGameText + 1;
        var res = new Dictionary<ulong, uint>();
        foreach (var id in ids) if (strings?.GetValueOrDefault(id) is > Recipe.CategoryString and var old && used.Add(old)) res[id] = old;
        // the new ones in one run, so that the category's name stands right before the first belt's
        var fresh = ids.Where(i => !res.ContainsKey(i)).ToList();
        for (uint k = 0; k < fresh.Count;) if (used.Contains(next + k)) { next += k + 1; k = 0; } else k++;
        for (int k = 0; k < fresh.Count; k++) res[fresh[k]] = next + (uint)k;
        foreach (var (file, rec, texts) in packs)
            try
            {
                Datafile.Last = (file, rec);
                foreach (var (id, s) in res.OrderBy(r => r.Value))
                    if (!own.TryGetValue(id, out var o)) texts.Insert(s, Text(id)!);
                    else try { texts.Insert(s, o.Name); } catch (InvalidDataException) when (file != g.English) { texts.Insert(s, o.Usual); }
                file.Set(rec, texts.Encode());
            }
            catch (InvalidDataException ex) when (file != g.English) { g.Notes.Add(NoNames(file.Name)); g.Notes.Add(Note.Quiet(TextTable.DetailsReason(file.Name, ex.Message))); }
        return res;
    }

    /// <summary>The group of a case's lone key. (Without one the look table can be the changed part as well, so the message doesn't begin as those about the list do.)</summary>
    internal static LookRegistry.Group LoneGroup(LookRegistry reg, uint lone, string name) => reg.GroupOf(lone) is { } g && g.Members.Any(m => m.Key == lone && m.Parent != 0) ? g : throw new InvalidDataException($"the lone key 0x{lone:X8} of '{name}' isn't in just one group of the look keys' list, with a parent");

    static void Templates(Parts g, Looks looks, IReadOnlyDictionary<int, Content> slots, Dictionary<uint, Colour> vests)
    {
        var belts = Recipe.With(slots.Keys).Where(b => b != Recipe.Standard).ToList();
        // the look keys' list: the roots after the Figure belt's root, each belt's own group, the colours' root and group
        var br = g.Boot.Need(LookRegistry.RecordId, "the look keys' list");
        var reg = LookRegistry.Parse(br.Bytes);
        // the parent of these keys; a mod's own keys in the same group may have another
        static uint Parent(LookRegistry.Group? g, IEnumerable<uint> keys, string whose) =>
            g?.Members.Where(m => m.Parent != 0 && keys.Contains(m.Key)).Select(m => m.Parent).Distinct().ToList() is [var one] ? one : throw new InvalidDataException($"the look keys' list has no one group and parent of {whose}");
        uint after = Parent(reg.GroupOf(Recipe.FigureKey), [Recipe.FigureKey], "the Figure belt");
        foreach (var b in belts) { reg.InsertRoot(b.Root, after); after = b.Root; reg.AddGroup(b.Editor, 1, [new(b.LookKey, b.Root, 1)]); }
        var vg = reg.GroupOf(vests.Keys.First()) ?? throw new InvalidDataException("the look keys' list has no one group of the vests' colours");
        uint vestRoot = Parent(vg, vests.Keys, "the vests' colours");
        reg.InsertRoot(Recipe.ColourRoot, vestRoot);
        LookRegistry.Member Vest(uint key) => vg.Members.Where(m => m.Key == key).ToList() is [var one] ? one : throw new InvalidDataException($"the look keys' list doesn't hold the vests' colour 0x{key:X8} once beside the others");
        reg.AddGroup(Recipe.ColourEditor, vg.B, vests.OrderBy(v => Array.IndexOf(Recipe.Colours, v.Value)).Select(v => new LookRegistry.Member(v.Value.Key, Recipe.ColourRoot, Vest(v.Key).X)).ToList());

        // a case per belt in the two records with a case of the Figure belt's
        var team = g.Team ?? throw new InvalidDataException("'TEAMMATE_Template' holds no key of the Figure belt");
        foreach (var (id, name) in Recipe.CaseRecords)
        {
            var r = team.Need(id, $"'{name}'"); var y = r.Bytes;
            foreach (var b in belts)
            {
                var c = TemplateRecord.Cases(y).Where(c => c.Keys.Contains(Recipe.FigureKey) && c.Elements.Any(e => e.Id == Recipe.FigureTag)).ToList() is [var one] ? one : throw new InvalidDataException($"'{name}' has not one case of the Figure belt");
                var grp = LoneGroup(reg, c.Lone, name);
                grp.Members.Add(new(b.Lone(name), Parent(grp, [c.Lone], $"'{name}'"), 0));
                y = TemplateRecord.AppendCase(y, c, b.Lone(name), Recipe.FigureKey, b.LookKey, new Dictionary<ulong, ulong> { [Recipe.FigureTag] = b.Tag, [Recipe.FigureTable] = b.Table });
            }
            team.Set(r, y);
        }
        var by = reg.Serialize();
        LookRegistry.Parse(by);
        g.Boot.Set(br, by);
        Holsters(g, team, belts);

        // the belts' keys after the Figure belt's, each colour's after its vest's, in every key list that holds them
        var insert = vests.ToDictionary(v => v.Key, v => new[] { v.Value.Key });
        var insertAll = new Dictionary<uint, uint[]>(insert) { [Recipe.FigureKey] = belts.Select(b => b.LookKey).ToArray() };
        var done = new HashSet<ulong>(); var left = new List<string>();
        foreach (var d in g.Templates.Values)
            foreach (var r in d.Recs.Where(r => TemplateRecord.IsTemplateType(r.Type) && r.Id != Recipe.FigureTag).ToList())
            {
                bool isCase = TemplateRecord.Cases(r.Bytes).Any(c => c.Keys.Contains(Recipe.FigureKey) && c.Elements.Any(e => e.Id == Recipe.FigureTag));
                try
                {
                    if (TemplateRecord.InsertKeysAfter(r.Bytes, isCase ? insert : insertAll) is not { } y) continue;
                    d.Set(r, y); done.Add(r.Id);
                }
                catch (InvalidDataException) when (Recipe.KeyRecords.All(k => k.Id != r.Id)) { left.Add(r.Name); }
            }
        // only lists in records of the game's own form are extended
        if (left.Count > 0) { g.Notes.Add(TextTable.NoteVests); g.Notes.Add(Note.Quiet(TextTable.DetailsGear(string.Join(", ", left.Order())))); }
        if (Recipe.KeyRecords.FirstOrDefault(k => !done.Contains(k.Id)) is { Id: not 0 } miss) throw new InvalidDataException($"'{miss.Name}' has no key list with the game's belts or vest colours");

        // the new tables, then the trailers of every record that reaches them
        foreach (var b in belts) { team.Recs.Add(looks.Tag(b)); team.Recs.Add(slots.GetValueOrDefault(b.Number)?.Table is { } t ? Follow(g, looks, t) : looks.LookTable(b, g.StandIn)); }
        var colour = looks.ColourTables(vests.OrderBy(v => Array.IndexOf(Recipe.Colours, v.Value)).Select(v => (v.Value, (DatafileRecord)null!, v.Key)).ToList());
        team.Recs.AddRange(colour);
        var mine = belts.SelectMany(b => new[] { b.Tag, b.Table }).ToHashSet();
        // only this program's IDs: a mod's record may lack IDs of the game's the rule asks for, and stays so
        Trailers(g.Templates.Values, mine, mine);

        // the colours' carrier: column 14 of VAR_cloth, a copy of the element in the vests' column, names the belts' colours
        if (g.Cloth is null) { g.Cloth = looks.Cloth.Clone(); g.P01.Rows[Recipe.Cloth] = looks.ClothPrefetch; }
        var cl = g.Cloth; var cloth = cl.Need(Recipe.VarCloth, "the colours' table"); var main = MainCase(cloth);
        if (main.Elements.Any(e => e.Slot == Recipe.Column)) throw new RefusalException("COLUMN", TextTable.StopColumn, $"column {Recipe.Column} of '{cloth.Name}' in '{cl.Name}'", TextTable.StopNothing);
        if (main.Elements.All(e => e.Slot != Recipe.VestColumn || e.Id != Recipe.Var7)) throw new InvalidDataException($"'{cloth.Name}' in '{cl.Name}' doesn't name the vests' colours in column {Recipe.VestColumn}");
        var sp = TemplateRecord.ElementSpans(cloth.Bytes, main).Single(s => s.Slot == Recipe.VestColumn);
        var el = cloth.Bytes.AsSpan(sp.Off, sp.Len).ToArray(); W32(el, 0, Recipe.Column); W64(el, el.Length - 8, Recipe.ColourTable);
        cl.Set(cloth, TemplateRecord.AddElement(cloth.Bytes, main, el));
        bool any = false;
        foreach (var r in cl.Recs.Where(r => TemplateRecord.IsTemplateType(r.Type)).ToList()) if (TemplateRecord.InsertKeysAfter(r.Bytes, insert) is { } y) { cl.Set(r, y); any |= r.Id == Recipe.VarCloth; }
        if (!any) throw new InvalidDataException($"'{cloth.Name}' in '{cl.Name}' holds no key of the vests' colours");
        Trailers([cl], colour.Select(r => r.Id).ToHashSet(), new HashSet<ulong>(), colour[0]);
    }

    /// <summary>A belt mod's table for a slot, its holster by what every character has in this player's files (<see cref="Parts.StandIn"/>). The game's holster in it only stands in for the
    /// list's: where a mod has taken that out, it goes; where the list has it, a row without any holster gets it, or the pistol would have no place. A belt's own stays, and so does
    /// whatever can't be told.</summary>
    internal static DatafileRecord Follow(Parts g, Looks looks, DatafileRecord table)
    {
        ulong now = g.StandIn; var y = table.Bytes;
        try
        {
            for (int i = 0; i < TemplateRecord.Cases(y).Count; i++)
            {
                var c = TemplateRecord.Cases(y)[i]; var l = TemplateRecord.ElementSpans(y, c).Zip(c.Elements).Select(e => (e.First.Slot, e.First.Off, e.First.Len, Class: U32(y, e.First.Off + 4), e.Second.Id)).ToList();
                if (now == 0) { foreach (var e in l.Where(e => e.Class == Recipe.SkeletonClass && e.Id == Recipe.ThighHolster)) y = TemplateRecord.RemoveElement(y, TemplateRecord.Cases(y)[i], e.Slot); continue; }
                // the place for it is there and names nothing
                bool bare = l.Any(e => e.Slot == Recipe.HolsterSlot && e.Class == Recipe.SkeletonClass && e.Id == 0); if (!bare && l.Any(e => e.Slot == Recipe.HolsterSlot)) continue;
                // (a table beside the body's may name one)
                if (l.Count(e => e.Class == TemplateRecord.BuildTableType) >= 2 || !l.All(e => e.Class == Recipe.SkeletonClass && e.Id != 0 && looks.Bodies.All(b => b.Skeleton != e.Id) ? g.Named.TryGetValue(e.Id, out bool holds) && !holds : !g.Named.GetValueOrDefault(e.Id))) continue;
                if (bare) y = TemplateRecord.RemoveElement(y, c, Recipe.HolsterSlot);
                y = TemplateRecord.AddColumns(TemplateRecord.AddElement(y, TemplateRecord.Cases(y)[i], looks.Holster(now)), [(Recipe.HolsterSlot, Recipe.SkeletonClass)]);
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IndexOutOfRangeException or InvalidOperationException) { return table; }
        return ReferenceEquals(y, table.Bytes) ? table : new DatafileRecord { Id = table.Id, Type = table.Type, Name = table.Name, Bytes = y };
    }

    /// <summary>Every slot a row of its own in the list of the player's skeleton parts, without the game's pistol holster: a slot's table names the holster itself.
    /// With two holsters in the skeleton the game takes either one, depending on the rest of the outfit. The row counts only while that slot's belt is worn, so
    /// the game's own row, which everyone else goes by, stays as it is; and it stands from the start, so a belt put into a slot later needs no change here.</summary>
    internal static void Holsters(Parts g, Datafile team, IEnumerable<Belt> belts)
    {
        try
        {
            if (team.Find(Recipe.SkeletonParts) is { } r && TemplateRecord.Cases(r.Bytes).Where(c => c.Keys.Count == 0).ToList() is [var all] && TemplateRecord.Weight(r.Bytes, all) == 1)
            {
                // (one that a mod has put there is that mod's matter: it stays, as before the belts)
                var y = r.Bytes; bool games = all.Elements.Any(e => e.Id == Recipe.ThighHolster);
                if (games)
                {
                    foreach (var b in belts.Where(b => b.Number > 0)) y = TemplateRecord.AppendKeyed(y, TemplateRecord.Cases(y).Single(c => c.Keys.Count == 0), b.Lone(Recipe.CaseRecords[0].Name), b.LookKey, new HashSet<ulong> { Recipe.ThighHolster });
                    team.Set(r, y);
                }
                g.OneHolster = games && !all.Elements.Any(e => g.HolsterParts.Contains(e.Id));
                if (!g.OneHolster) g.Notes.Add(TextTable.NoteHolster);
                return;
            }
        }
        catch (InvalidDataException) { }
        g.OneHolster = false;
        g.Notes.Add(TextTable.NoteHolster);
    }

    static void Trailers(IEnumerable<Datafile> files, HashSet<ulong> newIds, HashSet<ulong> skip, DatafileRecord? beside = null)
    {
        if (beside is not null) skip = [.. skip, beside.Id];
        // a record that stands in several datafiles: each copy gets its own trailer, among the first copies of the others
        var copies = files.SelectMany(d => d.Recs.Where(r => TemplateRecord.IsTemplateType(r.Type)).Select(r => (D: d, R: r))).GroupBy(x => x.R.Id).Select(g => g.ToList()).ToList();
        for (int k = 0; copies.Any(c => c.Count > k); k++)
        {
            var all = copies.ToDictionary(c => c[0].R.Id, c => c[c.Count > k ? k : 0].R.Bytes);
            if (beside is not null) all[beside.Id] = beside.Bytes;
            TemplateRecord.UpdateTrailers(all, newIds, skip);
            foreach (var c in copies.Where(c => c.Count > k)) if (!ReferenceEquals(all[c[k].R.Id], c[k].R.Bytes)) c[k].D.Set(c[k].R, all[c[k].R.Id]);
        }
    }

    // ================= looked for =================

    /// <summary>What is there of the belts: nothing, all of it exactly as this program would add it now, or something else, with where it differs.</summary>
    public static (State State, List<string> Differences) Compare(Parts now, Taken taken, Parts wanted)
    {
        if (taken.Found == 0) return (State.Gone, []);
        var l = new List<string>();
        void Datafile(Datafile? a, Datafile? b, string what)
        {
            if (a is null || b is null) { if (!ReferenceEquals(a, b)) l.Add(TextTable.DetailsMissing(what)); return; }
            var x = a.Recs.GroupBy(r => r.Id).ToDictionary(r => r.Key, r => r.First()); int miss = 0, other = 0;
            foreach (var r in b.Recs.DistinctBy(r => r.Id))
                if (!x.TryGetValue(r.Id, out var q)) miss++;
                else if (!q.Bytes.AsSpan().SequenceEqual(r.Bytes) && !SameList(q, r)) other++;
            if (miss + other > 0 || a.Recs.Count != b.Recs.Count) l.Add(TextTable.DetailsDifferent(a.Name, miss, other));
        }
        Datafile(now.Dbc, wanted.Dbc, TextTable.DetailsItems); Datafile(now.Boot, wanted.Boot, TextTable.DetailsKeys); Datafile(now.English, wanted.English, TextTable.DetailsEnglish); Datafile(now.Cloth, wanted.Cloth, TextTable.DetailsCarrier);
        if (!Items.AmongTheirs(now.Dbc)) l.Add(TextTable.DetailsPlace(now.Dbc.Name));
        foreach (var (id, d) in wanted.Languages) Datafile(now.Languages.GetValueOrDefault(id), d, $"'{d.Name}'");
        foreach (var (id, d) in wanted.Templates) Datafile(now.Templates.GetValueOrDefault(id), d, $"'{d.Name}'");
        int looks = wanted.Copies.Values.Count(c => now.Copies.GetValueOrDefault(c.Id) is not { } o || !o.Payload.AsSpan().SequenceEqual(c.Payload));
        if (looks > 0 || now.Copies.Count != wanted.Copies.Count) l.Add(TextTable.DetailsModels(Patcher.R01, looks, wanted.Copies.Count));
        int unlocks = wanted.Unlocks.Values.Count(c => now.Unlocks.GetValueOrDefault(c.Id) is not { } o || !o.Payload.AsSpan().SequenceEqual(c.Payload));
        if (unlocks > 0 || now.Unlocks.Count != wanted.Unlocks.Count) l.Add(TextTable.DetailsUnlocks(Patcher.P01, unlocks, wanted.Unlocks.Count));
        foreach (var (a, b, f) in new[] { (now.P01, wanted.P01, Patcher.P01), (now.R01, wanted.R01, Patcher.R01) })
            if (!PrefetchTable.Same(a, b)) l.Add(TextTable.DetailsPreload(f));
        return (l.Count == 0 ? State.Intact : State.Partial, l);
    }

    /// <summary>Two lists that hold the same in another order: the container's list of records, the look keys' list, a template's key lists (a later mod may
    /// add to each).</summary>
    static bool SameList(DatafileRecord a, DatafileRecord b)
    {
        if (a.Bytes.Length != b.Bytes.Length) return false;
        if (TemplateRecord.IsTemplateType(a.Type) && a.Type == b.Type) return Sorted(a.Bytes).AsSpan().SequenceEqual(Sorted(b.Bytes));
        static byte[] Sorted(byte[] x)
        {
            var y = (byte[])x.Clone();
            foreach (var l in TemplateRecord.KeyLists(x)) { int at = l.Off + 28; foreach (var k in l.Keys.Order()) { W32(y, at, k); at += 16; } }
            return y;
        }
        if (a.Id == Recipe.Dbc) return Items.SameSlots(a, b);
        if (a.Id != LookRegistry.RecordId) return false;
        static IEnumerable<(ulong, byte, LookRegistry.Member)> Flat(DatafileRecord r) => LookRegistry.Parse(r.Bytes).Groups.SelectMany(g => g.Members.Select(m => (g.EditorId, g.B, m)));
        return Flat(a).ToHashSet().SetEquals(Flat(b));
    }

    /// <summary>Where the two don't hold the same bytes, record for record (adding and then taking out must come to none), or null when they do.</summary>
    public static string? Difference(Parts a, Parts b)
    {
        static string? In(Datafile? x, Datafile? y)
        {
            if (x is null || y is null) return x is null && y is null ? null : $"'{(x ?? y)!.Name}'";
            if (Same(x, y)) return null;
            var q = x.Recs.Zip(y.Recs).FirstOrDefault(q => q.First.Id != q.Second.Id || !q.First.Bytes.AsSpan().SequenceEqual(q.Second.Bytes));
            return $"'{x.Name}'" + (q.First is null ? "" : $", record '{q.First.Name}' (0x{q.First.Id:X})");
        }
        static string? All(Dictionary<ulong, Datafile> x, Dictionary<ulong, Datafile> y) => x.Keys.Union(y.Keys).Select(i => In(x.GetValueOrDefault(i), y.GetValueOrDefault(i))).FirstOrDefault(d => d is not null);
        return In(a.Dbc, b.Dbc) ?? In(a.Boot, b.Boot) ?? In(a.English, b.English) ?? All(a.Languages, b.Languages) ?? In(a.Cloth, b.Cloth) ?? All(a.Templates, b.Templates)
            ?? (PrefetchTable.Exact(a.P01, b.P01) ? null : "the preload table of DataPC_patch_01") ?? (PrefetchTable.Exact(a.R01, b.R01) ? null : "the preload table of DataPC_Resources_patch_01")
            ?? (Equal(a.Copies, b.Copies) ? null : "the belts' models") ?? (Equal(a.Unlocks, b.Unlocks) ? null : "the belts' unlock records");
        static bool Equal(Dictionary<ulong, Copy> x, Dictionary<ulong, Copy> y) => x.Count == y.Count && x.All(c => y.TryGetValue(c.Key, out var o) && o.Payload.AsSpan().SequenceEqual(c.Value.Payload));
    }
}

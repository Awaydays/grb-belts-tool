using System.Globalization;
using System.Text.RegularExpressions;

namespace GrbBelts;

/// <summary>The choices of a belt whose table names every part it can have at once: a program of its author's shows only those the player picks while the game runs. That program's plain
/// settings files (.ini) say what can be picked, one file for each choice; nothing else of it is read. From them: which parts go together, so that a slot gets one belt and not all of them.</summary>
/// <remarks>The lines read: <c>variant=NAME | LABEL~MODEL, ...</c>, one for each thing to pick, its models by their names or only by a label; <c>active=</c> and <c>default=</c>, what is
/// picked; <c>part=LABEL~MODEL | show_if=GROUP:NAME</c> (or <c>hide_if=</c>); <c>show_if=</c> alone, for the whole file; <c>hidden=1</c>, a file that offers nothing to pick; and
/// <c>bone=NAME | 0xBONE=PARENT,x,y,z,qx,qy,qz,qw</c>, where a bone goes with that pick.</remarks>
internal sealed class Choices
{
    sealed record Rule(bool Show, string Group, string Name);
    sealed record Pick(string Name, List<string> Labels)
    {
        public readonly HashSet<string> Models = [];
        public float[]? Place;
        /// <summary>The file has a place for the pistol, whether it can be used or not.</summary>
        public bool Placed;
        /// <summary>Not all of what it shows is known: not to be offered.</summary>
        public bool Torn;
    }
    sealed class Group { public string Name = "", Follows = ""; public string? Active, Default; public bool Hidden; public int Order = int.MaxValue; public List<Pick> Picks = []; public List<Rule> When = []; public Dictionary<string, List<Rule>> Parts = new(StringComparer.OrdinalIgnoreCase); public bool Moves; }

    // far more than such a menu needs: it has some 30 files of half a KB
    const int MostBytes = 64 * 1024, MostFiles = 500, MostPicks = 100, LongestName = 80;
    /// <summary>"Hips", by its name's hash.</summary>
    public const uint Hips = 0xDED10611;

    List<Group> _groups = [];
    /// <summary>The models of a file that offers nothing to pick: shown while one of these rules holds.</summary>
    readonly Dictionary<string, List<List<Rule>>> _follow = [];
    /// <summary>Models that fit two choices equally well: the files don't say whose they are.</summary>
    readonly Dictionary<string, List<(Group Group, Pick Pick)>> _unsure = [];
    Group? _holsters;
    /// <summary>The places for the pistol stand with another choice than the holster's: they aren't used, and that is said.</summary>
    readonly bool _placedElsewhere;
    /// <summary>How many of the models its files name, and how many it knows at all.</summary>
    int _named, _known;
    /// <summary>How many models its files name in full, this belt's or not.</summary>
    readonly int _names;
    /// <summary>All that stands in its files.</summary>
    string _text = "";

    /// <summary>The menu puts the pistol somewhere: without it, the version with all parts has it where the belt's own skeleton says.</summary>
    public bool MovesPistol { get; private set; }

    /// <summary>It offers holsters and says of none where the pistol goes.</summary>
    public bool NoPlaces => Holsters.Count > 0 && !_placedElsewhere && !_holsters!.Moves;

    /// <summary>The holsters of this belt to pick from, the author's own pick first; empty when the files offer none. (One whose parts a rule hides isn't there.)</summary>
    public List<string> Holsters => _holsters is not { } g ? [] : [.. g.Picks.Where(p => p.Models.Count > 0 && !p.Torn && With(p.Name, p.Models).Shown.Count > 0).OrderBy(p => p == Usual(g) ? 0 : 1).Select(p => p.Name)];

    // ================= the files =================

    static string Tidy(string s) => Regex.Replace(s.Replace('_', ' '), @"[\s\p{C}]+", " ").Trim() is var t && t.Length > LongestName ? t[..LongestName].TrimEnd() : t;
    /// <summary>"Folder\GROUP:NAME". A group is called after its file, so the first colon ends it; a name may have one of its own, and a slash.</summary>
    static Rule? RuleOf(bool show, string s) => s.IndexOf(':') is > 0 and var at && at < s.Length - 1 && s[..at].Split('\\', '/')[^1] is { Length: > 0 } group ? new(show, Tidy(group), Tidy(s[(at + 1)..])) : null;
    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    static Group Parse(string file, string text)
    {
        var g = new Group { Name = Tidy(Path.GetFileNameWithoutExtension(file)), Follows = Path.GetFileNameWithoutExtension(file) }; var places = new List<(string Pick, string To)>();
        foreach (var line in text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] is not ('#' or ';')))
        {
            int eq = line.IndexOf('='); if (eq <= 0) continue;
            string value = line[(eq + 1)..].Trim(); int bar = value.IndexOf('|'); string left = (bar < 0 ? value : value[..bar]).Trim(), right = bar < 0 ? "" : value[(bar + 1)..].Trim(), kind = line[..eq].Trim().ToLowerInvariant();
            switch (kind)
            {
                case "active": g.Active = Tidy(value); break;
                case "default": g.Default = Tidy(value); break;
                case "hidden": g.Hidden = value == "1"; break;
                case "order": if (int.TryParse(value, out int n)) g.Order = n; break;
                case "show_if" or "hide_if": if (RuleOf(kind == "show_if", value) is { } s) g.When.Add(s); break;
                case "variant" when g.Picks.Count < MostPicks && Tidy(left) is { Length: > 0 } name: if (!g.Picks.Any(p => Same(p.Name, name))) g.Picks.Add(new(name, [.. right.Split(',').Select(l => l.Trim()).Where(l => l != "").Take(MostPicks)])); break;
                case "part" when right.Split('=', 2) is [var how, var of] && how.Trim().ToLowerInvariant() is "show_if" or "hide_if" && RuleOf(how.Trim().ToLowerInvariant() == "show_if", of) is { } r: if (!g.Parts.TryGetValue(Model(left), out var rules)) g.Parts[Model(left)] = rules = []; rules.Add(r); break;
                case "bone" when right.Split('=', 2) is [var bone, var to] && Number(bone) == Skeleton.PistolBone: places.Add((Tidy(left), to)); break;
            }
        }
        // (they may stand in front of what they belong to)
        g.Moves = places.Count > 0;
        foreach (var (name, to) in places)
            if (g.Picks.Find(p => Same(p.Name, name)) is { } pick)
            {
                pick.Placed = true;
                if (to.Split(',') is { Length: 8 } l && Same(l[0].Trim(), "Hips") && l[1..].Select(v => float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : float.NaN).ToArray() is var place && place.All(float.IsFinite)) pick.Place = place;
            }
        return g;
    }
    static uint Number(string s) => uint.TryParse(s.Trim().Replace("0x", "", StringComparison.OrdinalIgnoreCase), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint v) ? v : 0;
    /// <summary>A model's name without its level of detail at the end: only so are names compared here, the menu may leave it out.</summary>
    static string Bare(string model) => Regex.Replace(model, @"_LOD\d+$", "", RegexOptions.IgnoreCase);
    static string Model(string label) => Bare(label[(label.IndexOf('~') + 1)..].Trim());

    /// <summary>The choices the settings files under <paramref name="folder"/> offer for these models, by their names; null when they say nothing about any, or when there are several menus
    /// that fit them alike.</summary>
    public static Choices? Read(string folder, IReadOnlyCollection<string> models) => Of(Load(folder), models);

    /// <summary>The settings files under a folder, by their paths, with what is in them; without those that can't be read or are far too large.</summary>
    static List<(string Path, string Text)> Load(string folder)
    {
        var l = new List<(string, string)>();
        foreach (var f in Directory.EnumerateFiles(folder, "*.ini", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
            try { if (new FileInfo(f).Length <= MostBytes) l.Add((f, File.ReadAllText(f).Replace("\0", ""))); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return l;
    }

    static Choices? Of(IEnumerable<(string Path, string Text)> files, IReadOnlyCollection<string> models)
    {
        // each menu for itself: its files and those in the folders below, unless one of the same name is there already: two belts of one download have the same choices. A copy of a menu
        // says nothing new
        var menus = new SortedDictionary<string, List<(string Text, Group Group)>>(StringComparer.OrdinalIgnoreCase); var home = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var all = files.Take(MostFiles).OrderBy(f => f.Path.Count(c => c is '\\' or '/')).ThenBy(f => f.Path, StringComparer.OrdinalIgnoreCase).ToList(); var beside = all.ToLookup(f => Path.GetDirectoryName(f.Path)!, f => Path.GetFileName(f.Path), StringComparer.OrdinalIgnoreCase);
        foreach (var (f, text) in all)
        {
            if (Parse(f, text) is var g && g.Picks.Count == 0 && !(g.Hidden && g.When.Count > 0)) continue;
            string dir = Path.GetDirectoryName(f)!, name = Path.GetFileName(f); if (!home.TryGetValue(dir, out var at))
                home[dir] = at = menus.Keys.OrderByDescending(d => d.Length).FirstOrDefault(d => dir.StartsWith(d + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && !beside[dir].Any(n => menus[d].Any(x => x.Text.StartsWith(n + "\n", StringComparison.OrdinalIgnoreCase)))) ?? dir;
            if (!menus.TryGetValue(at, out var l)) menus[at] = l = []; l.Add((name + "\n" + text, g));
        }
        var fit = menus.Values.Select(l => (Groups: l.Select(x => x.Group), All: string.Join("\0", l.Select(x => x.Text).Order(StringComparer.Ordinal)))).DistinctBy(l => l.All).Select(l => new Choices([.. l.Groups], [.. models.Select(Bare).Distinct()]) { _text = l.All }).Where(c => c._known > 0).ToList();
        var best = fit.Where(c => (c._named, c._known) == fit.Max(o => (o._named, o._known))).ToList(); if (best.Count == 0) return null;
        // (of several that fit alike nobody knows which is this belt's: no holster to pick, but a menu there is)
        if (best.Count > 1) { best[0]._holsters = null; best[0].MovesPistol = best.Any(c => c.MovesPistol); }
        return best[0];
    }

    /// <summary>The settings files in the player's game folder, for <see cref="InGame"/>; the second argument is a folder below which nothing is looked for: the download.</summary>
    public static Func<string, string, List<(string Path, string Text)>> AllInGame = (game, not) =>
    {
        // (not the mod tool's unpacked folder, which holds the two forges as folders, with tens of thousands of files)
        var each = new EnumerationOptions { IgnoreInaccessible = true };
        return [.. Directory.EnumerateDirectories(game, "*", each).Where(d => !Directory.EnumerateDirectories(d, "DataPC*", each).Any()).SelectMany(Load).Where(f => !Below(f.Path, not))];
    };
    static bool Below(string path, string folder) => path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <summary>The same from the menus in the player's game folder: a download may come without its menu's settings files, and they are there once the belt was installed. There are other
    /// belts' menus too, so only one counts that names this belt's models in full, and hardly any others.</summary>
    /// <returns>it and its folder; without one, whether there is any that may be this belt's</returns>
    public static (Choices? Found, string Folder, bool Unsure) InGame(IReadOnlyCollection<(string Path, string Text)> files, IReadOnlyCollection<string> models)
    {
        static bool Sure(Choices? c) => c is not null && c._named > 0 && c._named * 2 >= c._names; Choices? Under(string folder) => Of(files.Where(f => Below(f.Path, folder)), models);
        // each folder with such files for itself, the deepest first, without what is a menu of this belt's already: above a belt's own may lie a file of another belt's
        var folders = files.Select(f => Path.GetDirectoryName(f.Path)!).Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(d => d.Length).ToList(); var menus = new List<(string Folder, Choices Of)>(); bool any = false;
        foreach (var d in folders) { var c = Of(files.Where(f => Below(f.Path, d) && !menus.Any(m => Below(f.Path, m.Folder))), models); any |= c is not null; if (Sure(c)) menus.Add((d, c!)); }
        // another belt's menu may name some of this one's parts, those that both have. It is no rival of the one that names the most when it names clearly fewer of them, or when clearly more of what
        // it names is none of this belt's; but one that is more this belt's own than that stays, unless it names next to nothing. (What lies in the same folders may be a part of it, or a copy)
        static double Own(Choices c) => (double)c._named / Math.Max(c._named, c._names);
        if (menus.Count > 1) { var most = menus.OrderByDescending(m => m.Of._named).ThenByDescending(m => Own(m.Of)).First(); menus.RemoveAll(m => m != most && !Below(m.Folder, most.Folder) && !Below(most.Folder, m.Folder) && (m.Of._named * 3 < most.Of._named || Own(m.Of) < Own(most.Of) * 0.75 ||Own(m.Of) <= Own(most.Of) && m.Of._named < most.Of._named * 0.75)); }
        // a copy says nothing new. Of two that have a file of the same name and aren't the same, such as a changed copy, wherever it lies, nobody knows which one is in use
        menus = [.. menus.OrderBy(m => m.Folder.Length).DistinctBy(m => m.Of._text)]; var twice = menus.SelectMany(m => m.Of._text.Split('\0').Select(f => f[..f.IndexOf('\n')]).Distinct(StringComparer.OrdinalIgnoreCase)).GroupBy(n => n, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1);
        if (menus.Count == 0 || twice || menus.Skip(1).Any(m => !Below(m.Folder, menus[0].Folder))) return (null, "", any);
        // one menu in several folders: read as one; also with a file above that names no model in full, where no other menu lies beside it and it has a say in which parts go with a holster
        var (at, best) = menus[0]; if (menus.Count > 1) best = Under(at)!;
        string Shown(Choices c) => string.Join('|', c.Holsters.Select(h => h + ":" + string.Join(' ', c.With(h, models).Shown.Order(StringComparer.Ordinal))));
        foreach (var up in folders.Where(u => Below(at, u) && folders.All(d => !Below(d, u) || d == at || Below(d, at) || Below(at, d))).ToList()) if (Under(up) is { } more && Sure(more) && more.Holsters.Count >= best.Holsters.Count && Shown(more) != Shown(best)) (at, best) = (up, more);
        return (best, at, false);
    }

    Choices(List<Group> groups, List<string> models)
    {
        _names = groups.SelectMany(g => g.Picks.SelectMany(p => p.Labels).Where(l => l.Contains('~')).Select(Model).Append(Regex.Match(g.Follows, @"^Follow_(.+?)(_LOD\d+)?(_?~\d+)?$", RegexOptions.IgnoreCase).Groups[1].Value)).Where(n => n != "").Distinct(StringComparer.OrdinalIgnoreCase).Count();
        foreach (var g in groups) Assign(g, models);
        _named = _groups.SelectMany(g => g.Picks).SelectMany(p => p.Models).Concat(_follow.Keys).Distinct().Count();
        _groups = [.. _groups.OrderBy(g => g.Order)];
        // the belt itself: what half of the names go on from; else what is called so and has parts named after it; else what is called so and has the shortest name of all. (A loop for belts
        // is called so too.) Else it isn't known
        var cut = models.ToDictionary(m => m, m => m.Split('_', StringSplitOptions.RemoveEmptyEntries));
        int After(string m) => cut[m].Length == 0 ? 0 : cut.Values.Count(o => o.Length > cut[m].Length && cut[m].SequenceEqual(o.Take(cut[m].Length), StringComparer.OrdinalIgnoreCase));
        // what all their names begin with says nothing about one of them
        int front = 0; while (models.Count > 1 && cut.Values.All(s => s.Length > front + 1 && Same(s[front], cut[models[0]][front]))) front++;
        bool Says(string m, int from) => cut[m].Skip(from).Any(s => s.Contains("belt", StringComparison.OrdinalIgnoreCase));
        string[] called = [.. Words.Belt(models).Itself.Where(m => Says(m, front) && !cut[m].Skip(front).Any(s => s.Contains("holster", StringComparison.OrdinalIgnoreCase)))], belt = [.. models.Where(m => After(m) > 0 && After(m) * 2 >= models.Count - 1)];
        if (belt.Length == 0) belt = called.Any(b => After(b) > 0) || called.All(b => models.Except(called).All(o => cut[o].Length == 0 || cut[o].Length > cut[b].Length)) ? called : [];
        // nor does the belt's own name in front of a part's
        var on = models.ToDictionary(m => m, m => belt.Where(b => b != m && cut[b].Length < cut[m].Length && cut[b].SequenceEqual(cut[m].Take(cut[b].Length), StringComparer.OrdinalIgnoreCase)).Select(b => cut[b].Length).Append(front).Max());
        bool guessed = _groups.Count > 0 && ByWords(models, cut, front, on, belt);
        // (only one with models of this belt: it may be another belt's menu)
        bool Models(Group g) => g.Picks.Any(p => p.Models.Count > 0); bool Placed(Group g) => g.Picks.Any(p => p.Placed);
        _holsters = _groups.Find(g => OfHolster(g) && g.Picks.Count(p => p.Placed && p.Models.Count > 0) > 1) ?? _groups.Find(g => Same(g.Name, "holster") && Models(g)) ?? _groups.Find(g => OfHolster(g) && Placed(g) && Models(g)) ?? _groups.Find(g => OfHolster(g) && Models(g)) ?? _groups.Find(g => Placed(g) && g.Picks.Count(p => p.Models.Count > 0) > 1);      // (a strap that is on or off is no holster to pick)
        _placedElsewhere = groups.Any(g => g != _holsters && g.Moves); MovesPistol = groups.Any(g => g.Moves);
        // going by names is only safe with the belt known and in every version, itself or another kind of it from a file about the belt; and with two holsters of this belt's, since one label
        // of another belt's menu may fit. Else the player gets the version with all parts alone. (What else a version is without, the window names.)
        // (another kind has nothing in its name but the belt's own words and its label's: "Band_Old" for "Old")
        bool Kind(Pick p, string m) => Spaced(cut[m][on[m]..]).Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w => w == "belt" || p.Labels.Append(p.Name).Any(l => Said(l).Contains(w)));
        bool There(HashSet<string> shown) => belt.Any(b => shown.Contains(b) || _groups.Any(g => AboutBelt(g) && g.Picks.Any(p => p.Models.Contains(b)) && g.Picks.Any(p => p.Models.Any(m => Kind(p, m) && shown.Contains(m)))));
        if (guessed && (_holsters?.Picks.Count(p => p.Models.Count > 0 && !p.Torn) < 2 || !Holsters.All(h => There(With(h, models).Shown)))) _holsters = null;
        // a file for something else of the author's names none of these models
        _known = _groups.SelectMany(g => g.Picks).SelectMany(p => p.Models).Distinct().Count();
    }

    static bool OfHolster(Group g) => g.Name.Contains("holster", StringComparison.OrdinalIgnoreCase);
    /// <summary>A file about the belt itself, its versions or colours: only there it is picked. (In "Belt holster" it isn't.)</summary>
    static bool AboutBelt(Group g) => !OfHolster(g) && Said(g.Name).Contains("belt");

    /// <summary>What a file names by the models' own names: in its labels, or, for one that offers nothing to pick, in the file's name.</summary>
    void Assign(Group g, List<string> models)
    {
        foreach (var p in g.Picks) p.Models.UnionWith(p.Labels.Select(Model).SelectMany(l => models.Where(m => Same(m, l))));
        if (!g.Hidden) { _groups.Add(g); return; }
        // (of a file that offers nothing only what it has picked is ever shown, each model by its own rule too)
        void Follow(string m, bool shown) { if (!_follow.TryGetValue(m, out var l)) _follow[m] = l = []; if (shown) l.Add(g.Parts.TryGetValue(m, out var own) ? [.. g.When, .. own] : g.When); }
        foreach (var p in g.Picks) foreach (var m in p.Models) Follow(m, p == Usual(g));
        // ("Follow_NAME_LOD0_~1": the whole name, or a part this version doesn't have would be taken for the belt its name begins with)
        if (models.Where(m => Regex.IsMatch(g.Follows, $@"(^|_){Regex.Escape(m)}(_LOD\d+)?(_?~\d+)?$", RegexOptions.IgnoreCase)).MaxBy(m => m.Length) is { } named && !g.Picks.Any(p => p.Models.Contains(named))) Follow(named, g.Picks.Count == 0 || Usual(g).Labels.Count > 0);
    }

    // ================= labels that name no model =================

    /// <summary>A label's words, one of several without its s; of a label without end the first ones, or matching it would take for ever.</summary>
    static string[] Said(string s) => [.. Regex.Split(s.ToLowerInvariant(), "[^a-z0-9]+").Where(w => w != "").Take(50).Select(w => w.Length > 3 && w[^1] == 's' && w[^2] != 's' ? w[..^1] : w)];
    /// <summary>The side a name speaks of: at its end for a model, anywhere for a choice.</summary>
    static char Side(IEnumerable<string> words) => words.Select(w => w switch { "l" or "left" => 'l', "r" or "right" => 'r', "back" or "rear" => 'b', _ => ' ' }).LastOrDefault(c => c != ' ', ' ');

    /// <summary>A model's name to look for words in: small, a blank between its words ("NorthStar_Clip" is " north star clip ").</summary>
    static string Spaced(IEnumerable<string> segments) => " " + string.Join(' ', segments.SelectMany(s => Regex.Split(s, "(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])|(?<=[A-Za-z])(?=[0-9])|(?<=[0-9])(?=[A-Za-z])")).Where(s => s != "")).ToLowerInvariant() + " ";

    /// <summary>Which of a label's words stand in a name as whole words. Several of them may be one there ("AB CD" in ABCD), and one of them several ("XRig" in X Rig).</summary>
    static string[] In(string[] label, string name)
    {
        var l = new HashSet<int>(); var at = new HashSet<int>(); var tight = new System.Text.StringBuilder(); foreach (char c in name) if (c == ' ') at.Add(tight.Length); else tight.Append(c); string s = tight.ToString();
        for (int from = 0; from < label.Length; from++)
            for (int to = label.Length; to > from; to--)
            {
                string w = string.Concat(label[from..to]); bool Whole(int i) => at.Contains(i) && (at.Contains(i + w.Length) || i + w.Length < s.Length && s[i + w.Length] == 's' && at.Contains(i + w.Length + 1));
                for (int i = s.IndexOf(w, StringComparison.Ordinal); i >= 0; i = s.IndexOf(w, i + 1, StringComparison.Ordinal)) if (Whole(i)) { l.UnionWith(Enumerable.Range(from, to - from)); break; }
            }
        return [.. l.Order().Select(i => label[i])];
    }

    /// <summary>The models no file names given to the choices by the words of their names, the surest first. What fits two choices alike stays with both.</summary>
    /// <param name="belt">the belt itself, which only a file about it can have among its choices</param>
    /// <returns>whether any was</returns>
    /// <param name="split">the models' names in their segments, how many in <paramref name="front"/> are in all of them, and how many of each (<paramref name="on"/>) say nothing about it</param>
    bool ByWords(List<string> models, Dictionary<string, string[]> split, int front, Dictionary<string, int> on, string[] belt)
    {
        var named = _groups.SelectMany(g => g.Picks).SelectMany(p => p.Models).Concat(_follow.Keys).ToHashSet(); bool any = false; bool May(Group g, string m) => !belt.Contains(m) || AboutBelt(g);
        var free = models.Where(m => !named.Contains(m) && split[m].Length > front).ToDictionary(m => m, m => (Is: Spaced(split[m][on[m]..]), Full: Spaced(split[m][front..]), Side: Side([split[m][^1].ToLowerInvariant()])));
        // (a label of one or two letters, "On" or "L", says nothing about a name; one with a ~ has said which model it means; a plain one may stand beside it)
        var picks = _groups.SelectMany(g => g.Picks.SelectMany(p => p.Labels.Where(l => !l.Contains('~') && !models.Any(m => Same(m, Model(l)))).Select(l => (Group: g, Pick: p, Words: Said(l), Side: Side(Said(g.Name)))))).Where(p => p.Words.Sum(w => w.Length) > 2).ToList();
        var led = new HashSet<string[]>();      // the labels, by their words, that have led to a model
        void Give(string m, Pick p, string[] label) { p.Models.Add(m); free.Remove(m); led.Add(label); any = true; }
        // a name speaks of what a file chooses when it has a word of that file's name; one that most of the names have, the belt's own, says nothing
        var names = split.Values.Where(s => s.Length > front).Select(s => Spaced(s[front..])).ToList(); bool Tells(string w) => names.Count(n => In([w], n).Length > 0) * 2 <= names.Count;
        var says = _groups.ToDictionary(g => g, g => Said(g.Name).Where(w => (w != "belt" || AboutBelt(g)) && Tells(w)).ToArray());
        bool Speaks(Group g, string full) => In(says[g], full).Length > 0;
        // every word of the label is in the model's name; of several such labels the one that says the most
        foreach (var (m, f) in free.ToList())
        {
            var fit = picks.Where(p => May(p.Group, m) && (p.Side == ' ' || p.Side == f.Side) && In(p.Words, f.Is).Length == p.Words.Length).Select(p => (p.Group, p.Pick, p.Words, Fits: p.Words.Sum(w => w.Length))).ToList();
            var best = fit.Where(p => p.Fits == fit.Max(q => q.Fits)).ToList(); if (best.Count > 1 && best.Where(p => In(Said(p.Group.Name), f.Is).Length > 0).ToList() is { Count: > 0 } sure) best = sure;
            // (two labels of one choice, "Hook" and "Hooks", aren't two choices)
            foreach (var p in best) led.Add(p.Words); best = [.. best.DistinctBy(p => p.Pick)];
            if (best.Count == 1) Give(m, best[0].Pick, best[0].Words); else if (best.Count > 1) { _unsure[m] = [.. best.Select(p => (p.Group, p.Pick))]; free.Remove(m); any = true; }
        }
        // (one of a choice's plain labels is enough)
        List<(Group Group, Pick Pick, string[] Words, char Side)> Left() { var done = picks.Where(p => led.Contains(p.Words)).Select(p => p.Pick).ToHashSet(); return [.. picks.Where(p => !done.Contains(p.Pick))]; }
        // from here on a name has to speak of what is chosen there, too: the holster file takes no radio
        // some of its words, and in one name more of them than in any other ("belt" says nothing, nor does a word of most names)
        foreach (var p in Left())
        {
            var fit = free.Where(f => May(p.Group, f.Key) && Speaks(p.Group, f.Value.Full)).Select(f => (f.Key, Fits: In(p.Words, f.Value.Is).Where(w => w.Length > 2 && w != "belt" && Tells(w)).Sum(w => w.Length))).Where(f => f.Fits > 0).ToList();
            if (fit.Where(f => f.Fits == fit.Max(q => q.Fits)).ToList() is [var one]) Give(one.Key, p.Pick, p.Words);
        }
        // the one that another choice's name goes on from ("Band" beside "Band_Legacy"), or the only one left that speaks of what is chosen here
        // (of two choices that are left, "Hidden" and "Shown", nobody knows which)
        var left = Left(); var open = left.Select(l => l.Pick).ToHashSet(); var alone = _groups.Where(g => g.Picks.Count(q => q.Models.Count == 0 && q.Labels.Count > 0 || open.Contains(q)) == 1).ToHashSet();
        foreach (var p in left.Where(p => alone.Contains(p.Group)))
        {
            var others = p.Group.Picks.SelectMany(q => q.Models).Select(m => Spaced(split[m][front..])).ToList(); var words = Said(p.Group.Name);
            if (free.Where(f => May(p.Group, f.Key) && Speaks(p.Group, f.Value.Full) && others.Any(o => o.StartsWith(f.Value.Full) && o != f.Value.Full)).ToList() is [var begins]) Give(begins.Key, p.Pick, p.Words);
            else if (free.Where(f => May(p.Group, f.Key) && words.Length > 0 && In(words, f.Value.Is).Length == words.Length).ToList() is [var only]) Give(only.Key, p.Pick, p.Words);
        }
        // a part of it is named exactly, and more by a label that leads nowhere, be it too short to tell: a version of it would lack that, or every version have it
        // (one that says no more than another of its labels that did, "Hook" beside "Hook plate", isn't one more)
        var found = picks.Where(p => led.Contains(p.Words)).ToLookup(p => p.Pick, p => p.Words);
        foreach (var p in _groups.SelectMany(g => g.Picks).Where(p => p.Models.Count > 0 && p.Labels.Any(l => l.Contains('~')))) p.Torn = p.Labels.Any(l => !l.Contains('~') && !models.Any(m => Same(m, Model(l))) && !(Said(l) is { Length: > 0 } said && found[p].Any(f => said.All(f.Contains))));
        return any;
    }

    // ================= what is shown =================

    static Pick Usual(Group g) => g.Picks.Find(p => g.Active is not null && Same(p.Name, g.Active)) ?? g.Picks.Find(p => g.Default is not null && Same(p.Name, g.Default)) ?? g.Picks[0];

    /// <summary>The models that are shown with this holster and with everything else as the author has it picked, of <paramref name="models"/>. One that no choice speaks of always is.</summary>
    /// <param name="every">whatever else is picked: all that can be shown with this holster at some time</param>
    /// <returns>them, and of them those that may belong to another choice</returns>
    public (HashSet<string> Shown, List<string> Unsure) With(string holster, IEnumerable<string> models, bool every = false)
    {
        var pick = _groups.ToDictionary(g => g, g => g == _holsters && g.Picks.Find(p => Same(p.Name, holster)) is { } h ? h : Usual(g));
        bool Free(Group g) => every && g != _holsters;
        // (a rule on a group no file is there for can't hold, nor be broken)
        bool Holds(Rule r) => _groups.Find(g => Same(g.Name, r.Group)) is not { } g || Free(g) || Same(pick[g].Name, r.Name) == r.Show;
        var of = new Dictionary<string, List<(Group Group, Pick Pick)>>(); foreach (var g in _groups) foreach (var p in g.Picks) foreach (var m in p.Models) { if (!of.TryGetValue(m, out var l)) of[m] = l = []; l.Add((g, p)); }
        // (the holster the player takes is there, whatever the menu ties it to)
        bool Now((Group Group, Pick Pick) p, string m) => (Free(p.Group) || pick[p.Group] == p.Pick) && (p.Group == _holsters || p.Group.When.All(Holds)) && (!p.Group.Parts.TryGetValue(m, out var r) || r.All(Holds));
        bool Unsure(string m) => _unsure.TryGetValue(m, out var l) && l.Any(p => Now(p, m));
        bool Shown(string m) => of.TryGetValue(m, out var l) ? l.Any(p => Now(p, m)) : _follow.TryGetValue(m, out var when) ? when.Any(w => w.All(Holds)) : !_unsure.ContainsKey(m) || Unsure(m);
        var all = models.ToList(); return ([.. all.Where(m => Shown(Bare(m)))], [.. all.Where(m => Unsure(Bare(m)))]);
    }

    /// <summary>Where the pistol goes with this holster, on the hips; null when the files don't say. <paramref name="off"/>: another choice moves the pistol too, or, with null,
    /// they say it in a way that can't be used, so it may sit elsewhere than in the menu.</summary>
    public float[]? Place(string holster, out bool off)
    {
        var p = _holsters?.Picks.Find(p => Same(p.Name, holster));
        off = _placedElsewhere || p is { Placed: true, Place: null } || _holsters is { Moves: true } g && !g.Picks.Any(q => q.Placed); return p?.Place;
    }
}

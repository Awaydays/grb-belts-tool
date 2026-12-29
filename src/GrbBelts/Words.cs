using System.Text.RegularExpressions;

namespace GrbBelts;

/// <summary>What the parts of a belt download are called in the window. All there is are the names of the mod's files, such as TP_BattleBelts_Brand_WolfBelt_DumpPouch; the
/// window says "dump pouch", and details.txt keeps the names.</summary>
internal static class Words
{
    /// <summary>What the game's names begin with to say what kind of thing it is: it reads better behind the rest.</summary>
    static readonly string[] Kinds = ["Glasses", "Gloves", "Holster", "Helmet", "Headset", "Backpack", "Mask", "Pouches"];

    /// <summary>The words between the underscores, without the tags in front (TP, FTP, an author's) and the technical ones at the end.</summary>
    static string[] Segments(string name)
    {
        var l = name.Split(['_', ' '], StringSplitOptions.RemoveEmptyEntries).ToList();
        while (l.Count > 1 && Regex.IsMatch(l[^1], @"^(LOD\d*|SKL|Addon|Map)$", RegexOptions.IgnoreCase)) l.RemoveAt(l.Count - 1);
        while (l.Count > 1 && (l[0] == "Player" || l[0].Length <= 3 && l[0].All(char.IsAsciiLetterUpper))) l.RemoveAt(0);
        return [.. l];
    }

    static bool SaysBelt(string s) => s.Contains("Belt", StringComparison.OrdinalIgnoreCase);

    /// <summary>These parts of a name as words.</summary>
    static string Said(string[] rest)
    {
        if (rest.Length > 1 && Kinds.Contains(rest[0])) rest = [.. rest[1..], rest[0]];
        else if (rest.Length > 1 && rest[0].EndsWith("Belts", StringComparison.OrdinalIgnoreCase) && rest.Skip(1).Any(SaysBelt)) rest = rest[1..];
        return Regex.Replace(string.Join(' ', rest), @"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z]{3})", " ").Trim();
    }

    /// <summary>Of the names that speak of a belt: the shortest, how much of it all have in common, and where in it the belt's own name begins and ends.</summary>
    static (string[] First, int Common, int From, int To) Named(List<string[]> l)
    {
        var first = l.MinBy(x => x.Length)!; int common = 0; while (common < first.Length && l.All(x => string.Equals(x[common], first[common], StringComparison.OrdinalIgnoreCase))) common++;
        // ("BattleBelts" in front is the kind of thing, not this belt's name)
        int from = first.Length > 1 && first[0].EndsWith("Belts", StringComparison.OrdinalIgnoreCase) ? 1 : 0; int Last(int end) { while (end > from && !SaysBelt(first[end - 1])) end--; return end; }
        int to = Last(common); if (to <= from) to = Last(first.Length); return (first, common, from, to <= from ? first.Length : to);
    }

    /// <summary>The belt itself has nothing behind its name but a version's number, or what all the others have there too.</summary>
    static bool Bare(string[] s, int to, int common) => s.Skip(to).All(w => Regex.IsMatch(w, @"^v?\d+[a-z]?$", RegexOptions.IgnoreCase)) || s.Length == common;

    /// <summary>What a belt is called, from the names of the parts that can be seen on it: what those that speak of a belt begin with, up to the last word that does. And the
    /// parts that are the belt itself: those called so, or those that say "belt" again behind that. No name and no part when no part's name speaks of a belt.</summary>
    public static (string? Name, string[] Itself) Belt(IEnumerable<string> parts)
    {
        var l = parts.Distinct().Select(n => (Name: n, Is: Segments(n))).Where(x => x.Is.Any(SaysBelt)).ToList(); if (l.Count == 0) return (null, []);
        var (first, common, from, to) = Named([.. l.Select(x => x.Is)]);
        // where behind the name each part says "belt" again
        bool Base(string[] s) => Bare(s, to, l.Count > 1 ? common : -1);
        var again = l.Select(x => (x.Name, At: Base(x.Is) ? 0 : 1 + Array.FindIndex(x.Is, Math.Min(to, x.Is.Length), SaysBelt), Is: Base(x.Is) || x.Is.Skip(to).Any(SaysBelt))).Where(x => x.Is).ToList();
        return (Said(first[from..to]), [.. again.Where(x => x.At == again.Min(y => y.At)).Select(x => x.Name)]);
    }

    /// <summary>What the version <paramref name="v"/> is called: its folder's name, as the list of versions shows it, where they lie in folders of their own; with the belt's own name in
    /// front of one that doesn't speak of a belt ("With pouch"). Null where the folders don't tell them apart.</summary>
    /// <param name="belt">the belt's name by <see cref="Belt"/></param>
    public static string? Of(IReadOnlyList<Version> l, Version v, string? belt)
    {
        if (v.Folder == "" || l.Select(x => x.Folder).Distinct(StringComparer.OrdinalIgnoreCase).Count() < 2) return null;
        string own = string.Join(' ', v.Folder.Split('\\', '/')[Shared([.. l.Select(x => x.Folder)])..]); return SaysBelt(own) || belt is null ? own : $"{belt} {own}";
    }

    /// <summary>A belt's name as a slot of the game can have it: with the signs its texts can write, and no longer than a slot's name may be, cut between words where that is
    /// possible; null when nothing is left.</summary>
    /// <param name="taken">the other slots' names: a second one of the same name gets a number behind it</param>
    /// <param name="number">the slot's number, which stands in front of the name then; 0 for a name without</param>
    public static string? ForSlot(string name, int number, params string[] taken)
    {
        string all = Regex.Replace(string.Concat(name.Select(c => Recipe.Nameable($"{c}") || c == ' ' ? c : ' ')), " +", " ").Trim(); int longest = number > 0 ? Recipe.LongestNumbered : Recipe.LongestName;
        if (number > 0 && all.StartsWith($"{number:D2} ")) all = all[3..];
        string Cut(int most) { if (all.Length <= most) return all; int cut = all.LastIndexOf(' ', most); return all[..(cut > most / 2 ? cut : most)].TrimEnd(); }
        string Full(string s) => number > 0 ? $"{number:D2} {s}" : s;
        string s = Cut(longest); for (int i = 2; taken.Contains(Full(s)); i++) s = $"{Cut(longest - 3)} {i}";
        return Recipe.Nameable(s) ? Full(s) : null;
    }

    static bool Begins(string[] s, string[] with) => with.Length < s.Length && with.SequenceEqual(s.Take(with.Length), StringComparer.OrdinalIgnoreCase);

    /// <summary>Words for each of these names, no two the same. A part named after another one, the belt itself most of the time, is called by what its name has on top.</summary>
    public static Dictionary<string, string> Of(IEnumerable<string> names)
    {
        var all = names.Distinct().Select(n => (Name: n, Is: Segments(n))).ToList(); var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var res = new Dictionary<string, string>();
        // a belt without a part of just its name: its parts are called by what stands behind that all the same
        var belt = all.Where(x => x.Is.Any(SaysBelt)).Select(x => x.Is).ToList(); string[] front = [];
        if (belt.Count > 1 && Named(belt) is var n && n.Common >= n.To && !belt.Any(s => Bare(s, n.To, n.Common))) front = n.First[..n.To];
        foreach (var (name, s) in all)
        {
            var rest = s;
            if (front.Length > 0 && Begins(s, front)) rest = s[front.Length..];
            else if (all.Where(o => o.Is.Length > 1 && Begins(s, o.Is)).Select(o => o.Is).MinBy(o => o.Length) is { } on) rest = s[on.Length..];
            else if (s.Length > 1 && all.Any(o => Begins(o.Is, s))) { int k = s.Length - 1; while (k > 0 && string.Concat(s[k..]).Count(char.IsLetter) < 4) k--; rest = s[k..]; }
            string w = Said(rest).ToLowerInvariant(), u = w = w == "" || w == "_" ? TextTable.WordPart : w;
            for (int i = 2; !used.Add(u); i++) u = $"{w} ({i})";
            res[name] = u;
        }
        return res;
    }

    /// <summary>What shortens one of these parts' words for a sentence: without the words that all begin with, such as the maker's name.</summary>
    public static Func<string, string> Shorter(IReadOnlyList<string> of)
    {
        var l = of.Select(w => w.Split(' ')).ToList(); int n = 0; while (l.Count > 1 && l.All(w => w.Length > n + 1 && w[n] == l[0][n])) n++;
        return w => string.Join(' ', w.Split(' ')[n..]);
    }

    /// <summary>The parts of a belt that can be seen on it.</summary>
    static IEnumerable<string> Seen(Version v) => v.Models.Where(p => !p.Support).Select(p => p.Name);

    /// <summary>The versions of a download as rows of a list, each with its number and only what tells it from the others; under each folder's name those that are in it.</summary>
    /// <returns>the groups, each with the line above it, an empty one where no folder has to be named; and what all versions have</returns>
    public static (List<(string Head, List<string[]> Rows)> Groups, List<string> Common) Versions(IReadOnlyList<Version> l)
    {
        var words = Of(l.SelectMany(Seen)); var has = l.Select(v => Seen(v).ToHashSet()).ToList(); var own = l.Select(v => v.Holster is not null).ToList();
        var common = words.Keys.Where(n => has.All(h => h.Contains(n))).Select(n => words[n]).ToList();
        bool pistol = own.Distinct().Count() > 1; if (!pistol) common.Add(own[0] ? TextTable.VersionAllHolster : TextTable.VersionThigh);
        // a holster that goes with the one place of the pistol and never with the other says nothing more than that
        bool Told(string n) => pistol && Segments(n).Any(s => s.Contains("Holster", StringComparison.OrdinalIgnoreCase)) && (has.Select(h => h.Contains(n)).SequenceEqual(own) || has.Select(h => !h.Contains(n)).SequenceEqual(own));
        var more = words.Keys.Where(n => !has.All(h => h.Contains(n)) && !Told(n)).ToList();
        // a folder for each version: it is a column of the list
        string[] at = [.. l.Select(v => v.Folder)]; bool column = at.Distinct(StringComparer.OrdinalIgnoreCase).Count() == l.Count; int shared = column ? Shared(at) : 0;
        // what isn't seen (skeleton parts, which holster, textures): named only where nothing else tells two versions apart
        var unseen = l.Select(v => v.Models.Where(p => p.Support).Concat(v.Skeletons).Concat(v.Holsters).Select(p => p.Name).ToHashSet()).ToList(); var others = new Dictionary<string, string>();
        void Call(Func<Version, IEnumerable<Part>> which, string kind) { foreach (var (n, w) in Of(l.SelectMany(which).Select(p => p.Name))) { string s = w.Contains(kind) ? w : $"{w} {kind}", u = s; for (int i = 2; others.ContainsValue(u); i++) u = $"{s} ({i})"; others.TryAdd(n, u); } }
        Call(v => v.Holsters, TextTable.WordHolster); Call(v => v.Skeletons, TextTable.WordSkeleton); Call(v => v.Models.Where(p => p.Support), "");
        string Unlike(int i, int j)
        {
            string Only(int a, int b) => string.Join(", ", unseen[a].Except(unseen[b]).Select(n => others[n])); string more = Only(i, j), less = Only(j, i);
            return less == "" ? TextTable.VersionWith(j + 1, more) : more == "" ? TextTable.VersionWithout(j + 1, less) : TextTable.VersionWithAndWithout(j + 1, more, less);
        }
        // several belts with holsters to pick: whose they are, by the belts' names, and by a number where those are the same
        var menus = l.Where(v => v.Pick is not null).Select(v => v.From).Distinct().ToList(); var belts = menus.Select(m => Belt(l.Where(v => v.From == m).SelectMany(Seen)).Name ?? TextTable.WordBelt).ToList();
        string Menu(Version v) { int k = menus.IndexOf(v.From); return belts.Count(b => b == belts[k]) > 1 ? $"{belts[k]} ({belts.Take(k + 1).Count(b => b == belts[k])})" : belts[k]; }
        var groups = new List<(string Folder, List<string[]> Rows)>(); var before = new Dictionary<string, List<int>>(); int digits = $"{l.Count}".Length;
        for (int i = 0; i < l.Count; i++)
        {
            string parts = l[i].Pick is { } pick ? (menus.Count > 1 ? $"{Menu(l[i])}: " : "") + (pick == "" ? TextTable.VersionWhole : l[i].Every ? TextTable.VersionEvery(pick) : TextTable.VersionPick(pick)) :string.Join(", ", more.Where(has[i].Contains).Select(n => words[n]).Concat(l[i].Borrowed == "" ? [] : [TextTable.VersionBorrowed(l[i].Borrowed)]));
            string[] row = [!column ? "" : at[i] == "" ? TextTable.VersionTop : string.Join('\\', at[i].Split('\\', '/')[shared..]), pistol ? own[i] ? TextTable.VersionHolster : TextTable.VersionThigh : "", parts == "" && more.Count > 0 ? TextTable.VersionPlain : parts];
            string key = $"{(column ? "" : at[i].ToLowerInvariant())}|{string.Join('|', row)}"; if (!before.TryGetValue(key, out var alike)) before[key] = alike = [];
            if (alike.Count > 0) row = ["", "", alike.FindIndex(j => unseen[j].SetEquals(unseen[i])) is >= 0 and var k ? TextTable.VersionSame(alike[k] + 1, TextTable.FileDetails) : Unlike(i, alike[0])]; else if (row.All(c => c == "")) row[2] = TextTable.VersionPlain;
            alike.Add(i);
            string folder = column ? "" : at[i]; if (groups.Count == 0 || !string.Equals(groups[^1].Folder, folder, StringComparison.OrdinalIgnoreCase)) groups.Add((folder, []));
            groups[^1].Rows.Add([$"{i + 1}".PadLeft(digits), .. row]);
        }
        // those beside the folders of the others: without a line of their own they would stand under the last folder's name
        return ([.. groups.Select(g => (g.Folder != "" ? TextTable.VersionFolder(g.Folder) : groups.Count > 1 ? TextTable.VersionNoFolder : "", g.Rows))], common);
    }

    /// <summary>How many folders in front all of these paths have in common, their last one left to each.</summary>
    static int Shared(string[] paths)
    {
        var s = paths.Select(p => p.Split('\\', '/')).ToList(); int n = 0;
        while (s.All(p => p.Length > n + 1 && string.Equals(p[n], s[0][n], StringComparison.OrdinalIgnoreCase))) n++;
        return n;
    }
}

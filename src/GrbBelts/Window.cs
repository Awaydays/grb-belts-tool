namespace GrbBelts;

/// <summary>What a line is for the player; the window shows it in a colour, where it has colours.</summary>
internal enum Tone { Plain, Question, Warning, Stop }

/// <summary>What is printed and typed: every screen of the program goes through here, so that all have the same room between their parts, the same form of a question and
/// lists in columns.</summary>
internal sealed class Window(TextReader input, TextWriter output)
{
    /// <summary>The width lines are broken at, between words; null leaves every line whole, for a file or a script.</summary>
    public Func<int>? Width;
    /// <summary>Changes the colour of what is printed next; null where there are none.</summary>
    public Action<Tone>? Colour;
    /// <summary>Stands for a space at which no line is broken.</summary>
    public const char NoBreak = '\u00A0';
    int _empty = 1;     // empty lines at the end of what was printed

    /// <summary>A line. It may have names from mods in it, so whatever could break it, colour it or turn it round is a space. (The two signs that join letters or keep them apart
    /// stay: a path can have them.)</summary>
    /// <param name="under">how far in a line goes on when it is broken; as far as it begins, unless given</param>
    public void Say(string s, Tone tone = Tone.Plain, int? under = null)
    {
        if (s == "") { Gap(); return; }
        s = string.Concat(s.Select(c => char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format && c is not ('\u200C' or '\u200D') ? ' ' : c));
        if (tone != Tone.Plain) Colour?.Invoke(tone);
        foreach (var l in Lines(s, Width?.Invoke() ?? 0, under ?? s.Length - s.TrimStart().Length)) output.WriteLine(l.Replace(NoBreak, ' '));
        if (tone != Tone.Plain) Colour?.Invoke(Tone.Plain);
        _empty = 0;
    }

    /// <summary>A text of the program's own with line breaks in it, each line by itself. Not for names from mods or downloads: in <see cref="Say"/> these can't break a line.</summary>
    public void Text(string s, Tone tone = Tone.Plain) { foreach (var l in s.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)) Say(l, tone); }

    /// <summary>A path: never broken, so that it can be copied.</summary>
    public void Path(string s) { output.WriteLine(s); _empty = 0; }

    /// <summary>This many empty lines before what comes next, those already there counted.</summary>
    public void Gap(int lines = 1) { for (; _empty < lines; _empty++) output.WriteLine(); }

    /// <summary>A question by itself, and below it the place for the answer; null at the end of the input.</summary>
    /// <param name="above">the line in front of it, when it has two</param>
    public string? Ask(string question, string? above = null)
    {
        Gap(); if (above is not null) Say(above, Tone.Question); Say(question, Tone.Question); output.Write("  > "); var s = input.ReadLine()?.Trim();
        output.WriteLine(); _empty = 1;
        return s;
    }

    /// <summary>The last line, until Enter is pressed.</summary>
    public void Hold(string s) { Gap(2); Say(s, Tone.Question); input.ReadLine(); }

    /// <summary>What can be typed and what it does, with room between.</summary>
    public void Options(IEnumerable<(string Key, string Text)> l) { foreach (var (key, text) in l) { Gap(); Say($"  {key,-7}{text}", under: 9); } }

    /// <summary>A list in columns. Many rows stand close together, or they wouldn't fit into the window.</summary>
    /// <param name="apart">room between the rows: they are to choose from, or long</param>
    public void Rows(IReadOnlyList<string[]> rows, bool apart = false, Tone tone = Tone.Plain)
    {
        var wide = new int[rows.Count == 0 ? 0 : rows.Max(r => r.Length)]; foreach (var r in rows) for (int i = 0; i < r.Length; i++) wide[i] = Math.Max(wide[i], r[i].Length);
        Gap();
        foreach (var r in rows)
        {
            if (apart && rows.Count <= Many) Gap();
            int last = Array.FindLastIndex(r, c => c != ""); string line = "  " + string.Concat(r.Take(last).Select((c, i) => c.PadRight(wide[i]) + (wide[i] > 0 ? "   " : ""))); Say(line + r[Math.Max(last, 0)], tone, line.Length);
        }
    }
    const int Many = 12;

    /// <summary>A line broken between words at this width, each next one <paramref name="under"/> columns in. A word that is longer stays whole.</summary>
    public static List<string> Lines(string s, int width, int under)
    {
        if (width <= 0 || s.Length <= width) return [s];
        if (under > width / 2) under = 4;
        var l = new List<string>(); int at = 0; bool first = true;
        while (true)
        {
            int room = first ? width : width - under; string rest = s[at..]; string front = first ? "" : new string(' ', under);
            if (rest.Length <= room) { l.Add(front + rest); return l; }
            // the last space that fits, not one of those the line begins with; else the first one behind
            int from = first ? rest.Length - rest.TrimStart().Length : 0, cut = rest.LastIndexOf(' ', room); if (cut <= from) cut = rest.IndexOf(' ', Math.Max(room, from));
            if (cut < 0) { l.Add(front + rest); return l; }
            // a very short last word gets company
            if (rest.Length - cut <= 5 && cut > 0 && rest.LastIndexOf(' ', cut - 1) is var sooner && sooner > from) cut = sooner;
            l.Add(front + rest[..cut].TrimEnd()); at += cut; while (at < s.Length && s[at] == ' ') at++;
            if (at >= s.Length) return l;
            first = false;
        }
    }
}

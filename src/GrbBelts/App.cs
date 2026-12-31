using System.Text.RegularExpressions;
using GrbBelts.Formats;

namespace GrbBelts;

/// <summary>What the player sees: the state of the belts on every start, then what to do about it. For a script: grb-belts [game folder] [check | add
/// [number of slots] | convert [download folder] | files [unpacked folder] | remove]; the exit code of "check" is 0 when the belts are all there, 10 when there
/// are none, 11 when only a part is; else 0 done, 1 refused, 2 not understood, 3 failed.</summary>
/// <param name="running">the games that run now, as <see cref="Running.Games"/> gives them</param>
internal sealed class App(Window window, Func<IReadOnlyList<string>> running, Func<List<string>> stores)
{
    public App(TextReader input, TextWriter output, Func<IReadOnlyList<string>> running, Func<List<string>> stores) : this(new Window(input, output), running, stores) { }

    public bool Wait;
    static readonly string[] Commands = ["check", "add", "convert", "files", "remove"];

    void Say(string s, Tone tone = Tone.Plain) => window.Say(s, tone);
    /// <summary>A part of a screen: with an empty line in front.</summary>
    void Para(string s, Tone tone = Tone.Plain) { window.Gap(); window.Say(s, tone); }
    /// <summary>The beginning of something new: with two empty lines in front.</summary>
    void Head(string s, Tone tone = Tone.Plain) { window.Gap(2); window.Say(s, tone); }
    /// <summary>A part of a screen whose text has several lines (<see cref="Window.Text"/>); with <paramref name="gap"/> 2 the beginning of something new.</summary>
    void Text(string s, Tone tone = Tone.Plain, int gap = 1) { window.Gap(gap); window.Text(s, tone); }

    public int Run(string[] args)
    {
        int code = 3;
        try { code = Start(args); }
        catch (RefusalException ex) { Stopped(ex); code = 1; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Stopped(new RefusalException("DISK", TextTable.StopDisk, ex.Message)); code = 1; }
        catch (Exception ex) { Head(TextTable.StopCrash, Tone.Stop); Reason("CRASH", ex.ToString()); }
        if (_backup is not null) Para(TextTable.EndNoBackup);
        Details();
        if (Wait) window.Hold(TextTable.EndClose);
        return code;
    }

    internal void Stopped(RefusalException ex)
    {
        // (a forge at fault: that nothing was changed is said below the steps)
        bool forge = ForgeAtFault(ex.Problem) is not null; Text(TextTable.StopLine(forge ? ex.Problem : ex.Message), Tone.Stop, 2);
        if (forge) ForgeSteps(ex.Problem, ex.After); else if (ex.Problem == TextTable.StopLookKeys) { LookKeys(false); Para(TextTable.LookKeysAgain); window.Gap(); }
        Reason(ex.Code, ex.Why);
    }
    /// <summary>The steps that take a mod's list of look keys out, below the problem they are for.</summary>
    /// <param name="folder">the list is in the unpacked folder, and the belts' files for that weren't made</param>
    void LookKeys(bool folder)
    {
        Para(TextTable.LookKeysDo);
        Lines(Numbered([TextTable.LookKeysOpen, TextTable.LookKeysFind, TextTable.LookKeysElse, TextTable.LookKeysDelete, TextTable.LookKeysData, .. folder ? new[] { TextTable.LookKeysNoForge } : [TextTable.LookKeysForge, TextTable.LookKeysStart]])); window.Gap();
    }
    /// <summary>The forge that has to be repacked by this problem, and whether it only states too many files; null for any other problem.</summary>
    static (string File, bool Counted)? ForgeAtFault(string problem)
    {
        foreach (var f in new[] { Patcher.P01, Patcher.R01, Patcher.DataPc, Patcher.Resources }) if (problem == TextTable.StopCounted(f)) return (f, true); else if (problem == TextTable.StopOddForge(f)) return (f, false);
        return null;
    }
    /// <summary>The steps for it, below the problem.</summary>
    void ForgeSteps(string problem, string? after)
    {
        if (ForgeAtFault(problem) is not { } at) return;
        if (!at.Counted) Para(TextTable.OddRepacked); Lines(Numbered(TextTable.ForgeSteps(at.File, at.Counted)));
        if (!at.Counted) { Text(TextTable.OddNot); Lines(Numbered(TextTable.OddSteps)); }
        Para(after is null ? TextTable.ForgeElse : $"{TextTable.ForgeElse} {after}"); window.Gap();
    }

    // ================= what the window leaves out =================

    internal Store? _store; internal Patcher? _patcher; readonly List<string> _details = []; bool _point;     // _point: something in the window sends the player to details.txt
    string _run = TextTable.DetailsRunNone; bool _done;      // what the player chose; and whether it changed something, so that there is a report even where the program's folder is gone
    /// <summary>Paths that aren't the game folder's, with the word for each: the report may go to anyone.</summary>
    readonly Dictionary<string, string> _hidden = new(StringComparer.OrdinalIgnoreCase);
    internal string? Hide(string? path, string word) { if (path is { Length: > 3 } && _patcher is not null && !Inside(_patcher.Game, path)) foreach (var p in new[] { path, Path.GetFullPath(path) }) _hidden[Path.TrimEndingDirectorySeparator(p)] = word; return path; }
    static bool Inside(string of, string p) => Path.GetRelativePath(of, p) is var rel && !rel.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(rel);
    /// <summary>A line without those paths, and without a user's name in any other.</summary>
    internal string Shareable(string line)
    {
        line = line.Replace(Window.NoBreak, ' ');
        foreach (var (path, word) in _hidden.OrderByDescending(h => h.Key.Length)) line = line.Replace(path, word, StringComparison.OrdinalIgnoreCase);
        return Regex.Replace(line, @"[A-Z]:[\\/]Users[\\/][^\\/:*?""<>|]+", TextTable.DetailsPathUser, RegexOptions.IgnoreCase);
    }

    void Reason(string code, string? why) { Say(TextTable.StopCode(code)); if (why is not null) { _details.Add($"{code}: {why}"); _point = true; _told = false; } }

    void Notes(IEnumerable<string> notes)
    {
        foreach (var n in notes.Distinct())
            if (Note.IsQuiet(n)) _details.Add(Note.Text(n)); else { Para(TextTable.NoteLine(n), Tone.Warning); _point |= n.Contains(TextTable.FileDetails); }
    }

    /// <summary>For a "check" they are printed: it writes nothing.</summary>
    void Details()
    {
        if (_store is null || !_point && !_done && !Directory.Exists(_store.Folder)) { if (_point) foreach (var d in _details) Say(d); return; }
        if (_onlyCheck) { window.Gap(); foreach (var d in _details) Say("  - " + d); return; }
        Written(_store);
    }
    /// <summary>The file as it is by now; and where it is, if something in the window sends the player there: once, and again below a stop. Its lines are printed when it can't
    /// be written.</summary>
    void Written(Store s)
    {
        var l = _details.Distinct().ToList();
        bool ok = s.Details(new[] { TextTable.DetailsTitle(Patcher.Version, $"{DateTime.Now:yyyy-MM-dd HH:mm}"), TextTable.StartGameFolder(_patcher!.Game), TextTable.DetailsRun(_run) }.Concat(_patcher.Facts.Distinct()).Concat(l).Select(Shareable));
        if (!_point || ok && _told) return;
        _told = ok; if (ok) Para(TextTable.EndDetails(TextTable.FileDetails, Store.FolderName)); else { window.Gap(); foreach (var d in l.Skip(_printed)) Say("  - " + d); _printed = l.Count; }
    }
    bool _onlyCheck, _told; int _printed;

    /// <summary>What stands above a question may send the player to details.txt, and the player may close the window instead of an answer: so that is written before each.</summary>
    string? Ask(string question, string? above = null) { Point(); return window.Ask(question, above); }
    /// <summary>The same in front of a list with a question below it, or the line that says where that file is would stand between the two.</summary>
    void Point() { if (_point && !_onlyCheck && _store is not null) Written(_store); }
    static bool Is(string? answer, string word) => string.Equals(answer, word, StringComparison.OrdinalIgnoreCase);
    /// <summary>Only the whole word counts, but a "y" isn't a no.</summary>
    bool Yes(string question)
    {
        while (true) { var s = Ask(question); if (!Is(s, "y")) return Is(s, "yes"); Say(TextTable.YesWhole, Tone.Warning); }
    }

    /// <summary>One of these numbers, or null for Enter and the end of the input. Anything else is asked again: a "yes" or a slip must not count as a no.</summary>
    string? Choice(IReadOnlyList<(string Key, string Text)> offered, string again)
    {
        window.Options(offered);
        while (true)
        {
            var s = Ask(TextTable.ChoiceAsk);
            if (string.IsNullOrEmpty(s)) return null;
            if (offered.Any(o => o.Key == s && o.Key != Enter)) return s;
            Say(again, Tone.Warning);
        }
    }
    const string Enter = "Enter";

    static bool Number(string? s, out int n) => int.TryParse(s, System.Globalization.NumberStyles.None, null, out n) && n is >= 1 and <= Recipe.MostSlots;

    /// <summary>Slots as a player reads them: "01 to 20 and 26".</summary>
    /// <param name="form">"0" for other numbers: "2 to 12"</param>
    internal static string Listed(IEnumerable<int> slots, string form = "D2")
    {
        var s = slots.Order().ToList(); var l = new List<string>(); bool pair = false; string N(int i) => s[i].ToString(form);
        for (int i = 0, j; i < s.Count; i = j + 1) { j = i; while (j + 1 < s.Count && s[j + 1] == s[j] + 1) j++; pair |= j == i + 1; l.Add(j == i ? N(i) : j == i + 1 ? TextTable.WordAnd(N(i), N(j)) : TextTable.WordTo(N(i), N(j))); }
        return l.Count < 2 ? l.FirstOrDefault() ?? TextTable.WordNone : pair ? string.Join(", ", l) : TextTable.WordAnd(string.Join(", ", l[..^1]), l[^1]);
    }

    int Start(string[] args)
    {
        Say(TextTable.StartTitle(Patcher.Version));
        int at = args.Length > 0 && Commands.Contains(args[0], StringComparer.OrdinalIgnoreCase) ? 0 : args.Length > 1 ? 1 : -1;
        string? command = at < 0 ? null : args[at].ToLowerInvariant(), more = at >= 0 && args.Length > at + 1 ? args[at + 1] : null;
        if (command is not null && !Commands.Contains(command) || at >= 0 && args.Length > at + 2 || more is not null && command is not ("add" or "convert" or "files") || command == "add" && more is not null && !Number(more, out _)) { Say(TextTable.StartUsage); return 2; }
        string game = at != 0 && args.Length > 0 ? Given(args[0]) ?? throw new RefusalException("FOLDER", TextTable.StopNotGame(args[0])) : Find();
        Say(TextTable.StartGameFolder(game));
        // a game that runs from another folder doesn't use these files
        IReadOnlyList<string> here() => [.. running().Where(g => Running.In(g, game))];
        var p = _patcher = new Patcher(game, s => Say(s), here, Planned); p.Store.NoLink(); _store = p.Store; _onlyCheck = command == "check"; if (command is not null) _run = more is null || command != "add" ? command : $"{command} {more}";
        if (here() is { Count: > 0 }) throw new RefusalException("RUNNING", TextTable.StopRunning);
        using var only = Patcher.Only(game);
        if (p.Recover()) Para(TextTable.StartUndone, Tone.Warning); p.Store.Clean();
        if (p.Store.Root is { } given && IsUnpacked(given)) _root = Hide(given, TextTable.DetailsPathUnpacked);
        if (command != "check") HalfABackup(p);
        if (command is null or "add" or "remove") AskBackup(p);
        if (command == "add") return Add(p, more is null ? null : int.Parse(more));
        if (command == "files")
        {
            if (p.Check() is not { State: State.Intact } now) { Para(TextTable.FolderNotYet, Tone.Warning); return 1; }
            return LostMods(p, ForFolder(p, [.. now.Slots.Keys], more, true, what: For.Files)) ? 0 : 1;
        }
        if (command == "remove") return Remove(p);
        if (command == "convert") return Convert(p, more);

        Para(TextTable.FoundLooking);
        Patcher.Found f;
        try { f = p.Check(); }
        catch (RefusalException ex) when (command is null)
        {
            // taking out needs less than the look for them: it doesn't read the game's own belts. It is offered only where it gets past what stopped the look; tried before anything is said,
            // because it takes a moment (and not in the filter above: the look's files are still open there)
            bool can = p.CanRemove(); Stopped(ex); if (!can) return 1; window.Gap(2);
            return Yes(TextTable.FoundTryRemove) ? Remove(p) : 1;
        }
        bool older = f.State == State.Partial && f.Older;
        // files made for an unpacked folder that has gone are waited for no longer. Nor are those that take the belts out, once a repack has brought the belts back into the game:
        // whether the folder has them is looked up below, and what the player wants is asked in the menu
        string? cameBack = null; if (command is null && p.Store.Waiting is { } gone && (!IsUnpacked(gone.Folder) || gone.Out && !Fits(gone, f.State))) { if (IsUnpacked(gone.Folder) && f.State == State.Intact) cameBack = gone.Folder; Abandoned(p, gone); }
        // the unpacked folder itself is asked, unless files made for it are still on their way: whoever takes the belts out of one place only gets them back, or loses them, by the next repack
        var folder = command is null && f.State != State.Partial && (p.Store.Waiting is not { } w || !Fits(w, f.State)) ? Looked(p, f.State == State.Intact) : null; bool there = f.State == State.Gone && folder is { Found: true };
        var (what, choose) = Verdict(f.State, f.Earlier is not null, f.ListMoved || f.BootLast, older, p.Store.Waiting is { Out: true }, folder is not null, folder?.Found);
        Text(command is null && choose is not null ? $"{what}{(choose.Contains('\n') ? '\n' : ' ')}{choose}" : what, f.State == State.Intact || f.State == State.Gone && f.Earlier is null ? Tone.Plain : Tone.Warning, 2);
        if (f.BootLast && f.State != State.Gone) Say(TextTable.FoundBootLast, Tone.Warning);
        _details.AddRange(f.Differences);
        if (f.State != State.Gone)
        {
            string slots = Listed(f.Slots.Keys); var filled = f.Slots.Where(s => s.Value is not null).Select(s => s.Key).ToList();
            var names = p.Names.Where(n => f.Slots.ContainsKey(n.Key)).OrderBy(n => n.Key).Select(n => Recipe.Numbered(n.Key, n.Value)).ToList();
            window.Rows([[TextTable.FoundSlots, f.Slots.Count > 2 ? TextTable.FoundSlotsMany(slots, f.Slots.Count) : slots], [TextTable.FoundMods, filled.Count > 0 ? Listed(filled) : TextTable.FoundNoMods], .. names.Count > 0 ? [[TextTable.FoundNames, string.Join(", ", names)]] : Array.Empty<string[]>()]);
            string[][] wrong = [.. f.Slots.SelectMany(s => (s.Value ?? []).Select(w => new[] { TextTable.FoundSlotWrong($"{s.Key:D2}"), w }))];
            if (wrong.Length > 0) window.Rows(wrong, true, Tone.Warning);
            // (told when they were added; nobody has to read them at every start)
            if (command == "check") Notes(f.Notes); else _details.AddRange(f.Notes.Select(Note.Text));
        }
        if (command == "check")
        {
            if (f.Gone.Count > 0) TellGone(f);
            return f.State switch { State.Intact => 0, State.Gone => 10, _ => 11 };
        }
        // (not while a repack is all that's needed: it brings back what the unpacked folder has of other mods too, and the next start looks again)
        if (!(there && f.Earlier is not null) && f.Gone.Count > 0 && ModsGone(p, f)) return 0;
        bool waits = p.Store.Waiting is { Out: true }; bool? still = Waiting(p, f, there && f.Earlier is null ? folder!.Value.Root : null, cameBack is not null);
        string? remove = f.State != State.Gone ? TextTable.MenuRemove : f.ListMoved || f.BootLast ? TextTable.MenuRight : null, clean = remove is not null ? null : OutOfFolder(folder is not null || waits, still ?? (p.Store.Owes.Back.Length > 0 && f.Earlier is null && folder?.Found != true ? null : folder?.Found), p.Store.Unclean, f.Earlier is not null);
        if (f.State == State.Intact && folder is { Found: false, Root: var without } && p.Store.Waiting is null) Para(TextTable.WaitingNone(without), Tone.Warning); else if (cameBack is not null) CameBack(p, cameBack, [.. f.Slots.Keys]);
        if (f.State == State.Gone && folder is { Found: null, Root: var unread }) Unread(unread);
        Astray(p); Point();
        bool full = f.State == State.Intact && f.Slots.Count == Recipe.MostSlots;
        // each number means the same in every state, because players tell each other "choose 3"; so without anything to take out there is no 2, and 3 stays 3
        var offered = new List<(string, string)>
        {
            ("1", f.State switch
            {
                State.Gone => f.Earlier is { } had ? TextTable.MenuAddAgain(Listed(had)) : TextTable.MenuAdd,
                State.Partial => older ? TextTable.MenuUpdate : TextTable.MenuRepair,
                _ => full ? TextTable.MenuFull(Recipe.MostSlots) : TextTable.MenuMore,
            }),
            ("3", TextTable.MenuConvert),
        };
        if ((remove ?? clean) is { } two) offered.Insert(1, ("2", two));
        if (f.State == State.Intact) offered.AddRange([("4", TextTable.MenuFiles), ("5", TextTable.MenuRename)]);
        offered.Add((Enter, TextTable.MenuClose));
        Head(TextTable.MenuAsk, Tone.Question);
        var choice = Choice(offered, TextTable.MenuAgain); if (choice is not null) _run = offered.Find(o => o.Item1 == choice) is var o ? $"{o.Item1}, {o.Item2}" : choice;
        switch (choice)
        {
            case "1" when f.State == State.Partial || f.State == State.Gone && f.Earlier is not null: return Add(p, null, f.Lost);
            case "1" when full: Para(TextTable.AddFull(Recipe.MostSlots)); return 0;
            case "1": return Count(f) is { } n ? Add(p, n, f.Lost) : 1;
            case "2" when remove is not null: return Remove(p, f.State == State.Gone);
            // the player doesn't want them back, so the slots there were are forgotten too: the next start would call the belts gone and offer them again
            case "2":
                // ("back" was typed before the menu: that isn't about the belts, so the game gets it all the same)
                if (_back.Count > 0) { p.Remove(true, _back); p.Store.Forget(); _done = true; Head(TextTable.ModsBack(_back.Count)); }
                if (!ForFolder(p, null, null, true) && !(f.Earlier is not null && _noFolder)) return 1; p.Store.Forget(); return 0;
            case "3": return Convert(p, null);
            case "4": return LostMods(p, ForFolder(p, [.. f.Slots.Keys], null, true, what: For.Files)) ? 0 : 1;
            case "5": return Rename(p, [.. f.Slots.Keys]);
            default: return 0;
        }
    }

    // ================= other mods' records in the shared files =================

    /// <summary>What other mods have lost and the player wants back, in the game and in the unpacked folder.</summary>
    List<ModRecord> _back = [];
    /// <summary>The player has just said that it isn't wanted back, or it can't come back, and the files that wait for the unpacked folder would bring it there.</summary>
    internal bool _declined;

    static string FilesOf(IEnumerable<ModRecord> l) => And(l.Select(r => r.FileName).Distinct());
    /// <summary>The first few names; all of them go into details.txt.</summary>
    string NamesOf(IReadOnlyCollection<ModRecord> l)
    {
        var names = l.Select(r => r.Called).Distinct().ToList(); _details.AddRange(l.GroupBy(r => r.FileName).Select(g => TextTable.DetailsMods(g.Key, string.Join(", ", g.Select(r => r.Called).Distinct()))));
        const int most = 5; if (names.Count <= most + 1) return string.Join(", ", names);
        _point = true; return TextTable.NamesMore(string.Join(", ", names.Take(most)), names.Count - most, TextTable.FileDetails);
    }

    /// <param name="once">what is added where this is said only once: a "check" says it each time</param>
    void TellGone(Patcher.Found f, string once = "") { string files = FilesOf(f.Gone), names = NamesOf(f.Gone); Para(f.Back ? TextTable.ModsGone(f.Gone.Count, files, names) : TextTable.ModsAway(f.Gone.Count, files, names) + once, Tone.Warning); }

    /// <summary>Tells what other mods had and is gone, and asks whether that is right. True when it has been put back, and the run is over.</summary>
    internal bool ModsGone(Patcher p, Patcher.Found f)
    {
        void Accept() { _declined = p.Store.Waiting?.Back is { Length: > 0 }; p.Accept(); }
        TellGone(f, " " + TextTable.ModsAwayOnce); if (!f.Back) { Accept(); return false; }
        while (true)
        {
            if (Ask(TextTable.ModsGoneAsk) is not { } a) return false;      // (the end of the input: asked again at the next start)
            if (a == "") { Accept(); Say(TextTable.ModsGoneFine); return false; }
            if (Is(a, "back")) break;
            Say(TextTable.ModsGoneType, Tone.Warning);
        }
        _back = f.Gone;
        // (the player has taken the belts out before: nothing else is to be added or repaired first. What a belt mod has put in for a slot since stays, in the game and in the folder)
        if (f is { State: State.Gone, Earlier: null }) { p.Remove(true, _back); _done = true; Head(TextTable.ModsBack(_back.Count)); ForFolder(p, null, null, false, keep: true); return true; }
        if (f.State != State.Intact) { Say(TextTable.ModsBackLater); return false; }
        Para(TextTable.AddReading); p.Add([], back: _back); _done = true; Notes(p.Notes);
        Head(TextTable.ModsBack(_back.Count)); Follow(p, [], For.Back);
        return true;
    }

    /// <summary>A datafile that the unpacked folder has twice, with different mods in it.</summary>
    /// <param name="ask">whether what only the file has shall go into both; else that is only told</param>
    /// <param name="how">where that can be had, when it is only told</param>
    /// <returns>the player wants that</returns>
    internal bool Twice(List<ModRecord> only, List<ModRecord> other, bool ask, string how = TextTable.TwiceFirst)
    {
        if (other.Count > 0) Notes([TextTable.TwiceOther(Files(other), NamesOf(other))]);
        if (only.Count == 0) return false;
        Notes([TextTable.TwiceOnly(Files(only), only.Count, NamesOf(only))]); if (!ask) Say(how, Tone.Warning);
        return ask && Yes(TextTable.TwiceAsk);
        static string Files(List<ModRecord> l) => And(l.Select(r => r.FileName + ".data").Distinct());
    }

    /// <summary>What was found, in a sentence, and what to choose. As long as the unpacked folder has the belts and the game doesn't, or nobody knows, no player is told to add them.</summary>
    /// <param name="earlier">an earlier run left belts in the game; <paramref name="form"/>: an older version left the files in a form that can make the game crash</param>
    /// <param name="out_">files that take the belts out of the unpacked folder are on their way</param>
    /// <param name="asked">the unpacked folder was looked into, and <paramref name="there"/>: it has the belts; null when that can't be told</param>
    internal static (string What, string? Choose) Verdict(State state, bool earlier, bool form, bool older, bool out_, bool asked, bool? there) => state switch
    {
        State.Intact => (TextTable.FoundWhole, null),
        State.Gone when form => (TextTable.FoundListMoved, TextTable.FoundListMovedChoose),
        State.Gone when out_ => (TextTable.FoundTakenOut, null),
        State.Gone when !earlier => there == true ? (TextTable.FoundOnlyFolder, null) : (TextTable.FoundNever, asked && there is null ? null : TextTable.FoundNeverChoose),
        State.Gone => (TextTable.FoundGone, there == true ? TextTable.FoundGoneRepack : asked && there is null ? null : TextTable.FoundGoneChoose),
        _ => older ? (TextTable.FoundOlder, TextTable.FoundOlderChoose) : (TextTable.FoundPart, TextTable.FoundPartChoose),
    };

    /// <summary>What option 2 is while the game has no belts, null for none: a new player with nothing to take out would only wonder which of two to choose.</summary>
    /// <param name="known">the player's unpacked folder is known, and <paramref name="there"/>: it has the belts; null when that can't be told</param>
    /// <param name="unclean">they were taken out of the game, and of a folder that isn't known they weren't</param>
    /// <param name="earlier">an earlier run left belts in the game, and they are gone</param>
    internal static string? OutOfFolder(bool known, bool? there, bool unclean, bool earlier) =>
        known && there == true ? TextTable.MenuRemoveFolder : known ? there is null ? TextTable.MenuRemoveFolderMaybe : earlier ? TextTable.MenuForget : null : earlier ? TextTable.MenuForget : unclean ? TextTable.MenuRemoveFolderMaybe : null;

    /// <summary>Files made for the unpacked folder are still of use: those that take the belts out as long as the game doesn't have them, those that bring them in as long as it has.</summary>
    internal static bool Fits(Pending w, State state) => w.Out == (state == State.Gone);

    /// <summary>The files an earlier run made for the unpacked folder: once they are there, or once the belts are out of it, the program's copies go; else the player is told, before a
    /// repack does it the hard way.</summary>
    /// <param name="left">the unpacked folder, when it has belts that the game doesn't have: what takes them out is made then, whatever became of an earlier run's</param>
    /// <param name="cameBack">the belts are in the game again by a repack: <see cref="CameBack"/> looks into the folder</param>
    /// <returns>whether that folder still has belts that have to go; null when that can't be told, or isn't what the files are for</returns>
    internal bool? Waiting(Patcher p, Patcher.Found f, string? left, bool cameBack)
    {
        if (p.Store.Waiting is not { } w || !w.Out && left is not null)
        {
            string known = Usual(p);
            if (left is not null) { try { p.Store.DropExport(); } catch (RefusalException) { } w = new Pending(left, true, 0, []); }
            // what came back into the game is to get into the folder too, and no files are there for it: the window was closed too early, or no path was right
            else if (!cameBack && StillToBring(p, f.State, f.Earlier is not null, known) is { } more) w = more;
            else return null;
        }
        // (those that take the belts out of a folder that is to have them: they couldn't be deleted just now, and the next start tries again)
        if (!IsUnpacked(w.Folder) || w.Out && !Fits(w, f.State)) return null;
        Hide(w.Folder, TextTable.DetailsPathUnpacked); string how = Path.Combine(p.Store.ExportFolder, TextTable.FileCopy);
        try
        {
            // files that bring the belts in are for belts that are whole in the game: else choice 1 makes new ones
            if (!w.Out && f.State != State.Intact) { Dropped(p, false); return null; }
            var todo = Todo(p, w, [.. f.Slots.Keys]);
            if (todo is null) { string gone = Dropped(p); if (!p.Stuck) Para($"{(w.Out ? TextTable.WaitingClean : TextTable.WaitingArrived)} {gone}"); return w.Out ? false : null; }
            // (with what other mods got back in the files, that may be all the folder lacks)
            bool back = p.Store.Owes.Back.Length > 0; Para(left is not null ? TextTable.WaitingBack(w.Folder) : w.Out ? back ? TextTable.WaitingLeftBack(w.Folder) : TextTable.WaitingLeft(w.Folder) : TextTable.WaitingMissing(todo.Files.Count, w.Folder, back), Tone.Warning);
            Say(TextTable.WaitingHow(how)); if (_takes is not null) Text(_takes, Tone.Warning); return w.Out && !back ? true : null;
        }
        catch (Exception ex) when (ex is RefusalException or IOException or UnauthorizedAccessException)
        {
            _details.Add(TextTable.DetailsReason(TextTable.FolderExport, RefusalException.Cause(ex)));
            // (files with a change that the player doesn't want back are none to send anyone to: the next start makes others)
            if (_declined)
            {
                Dropped(p, false); if (w.Out) p.Store.Unclean = true;
                else if (p.Store.Waiting is null) { Directory.CreateDirectory(p.Store.ExportFolder); p.Store.Wait(w with { Files = 0, Was = null }); }
            }
            // (nor is anyone to files that aren't there yet: only their note is, or a change that is still to go in)
            if (!_declined && Directory.Exists(p.Store.ExportFolder) && Directory.EnumerateFileSystemEntries(p.Store.ExportFolder).Any()) Para(TextTable.WaitingUnknown(w.Folder), Tone.Warning);
            else if (w.Out) Unread(w.Folder); else Para(TextTable.WaitingUnsure(w.Folder), Tone.Warning);
            return null;
        }
    }

    /// <summary>A repack has brought the belts back into the game while files that take them out of the unpacked folder were waiting. The player may have done a part of that since: then the
    /// folder lacks files, and the next repack would put only some of the belts into the game. So it is compared as after adding.</summary>
    internal void CameBack(Patcher p, string folder, int[] slots)
    {
        try
        {
            // (the old files couldn't be deleted just now, so there is no room for new ones: the next start tries again)
            if (p.Store.Waiting is null)
            {
                // noted first: when it can't be compared, or the window is closed over it, the next start does it
                var w = Bringing(p, folder); Directory.CreateDirectory(p.Store.ExportFolder); p.Store.Wait(w);
                if (Todo(p, w, slots, true) is not { } todo) { Dropped(p); return; }
                Para(TextTable.WaitingMissing(todo.Files.Count, folder, p.Store.Owes.Back.Length > 0), Tone.Warning); Say(TextTable.WaitingHow(Path.Combine(p.Store.ExportFolder, TextTable.FileCopy))); return;
            }
        }
        catch (Exception ex) when (ex is RefusalException or IOException or UnauthorizedAccessException) { _details.Add(TextTable.DetailsReason(TextTable.FolderExport, RefusalException.Cause(ex))); }
        Para(TextTable.WaitingUnsure(folder), Tone.Warning);
    }

    /// <summary>What came back into the game and isn't in this folder yet, as a note of files to be made: with the belts, or without them once the player has taken them out. Null for nothing.</summary>
    /// <param name="earlier">the game had belts that are gone, and the player hasn't said yet whether they are to come back</param>
    internal static Pending? StillToBring(Patcher p, State state, bool earlier, string folder) =>
        p.Store.Owes.Back.Length > 0 && IsUnpacked(folder) && (state == State.Intact || state == State.Gone && !earlier) ? Bringing(p, folder) with { Out = state == State.Gone, Keep = state == State.Gone } : null;

    /// <summary>A note of files that bring the belts into this folder, with what else has to get there.</summary>
    static Pending Bringing(Patcher p, string folder) { var o = p.Store.Owes; return new Pending(folder, false, 0, o.Lost, Back: [.. o.Back.SelectMany(b => b)], Belt: p.Store.BeltToCome); }

    /// <summary>The player's unpacked folder, and whether it has the belts, null when that can't be told; nothing where no folder is known.</summary>
    /// <param name="inGame">the game has them</param>
    (string Root, bool? Found)? Looked(Patcher p, bool inGame)
    {
        string root = Usual(p); if (!IsUnpacked(root)) return null;
        Say(TextTable.FolderReading); Hide(root, TextTable.DetailsPathUnpacked);
        return (root, p.InFolder(root, inGame));
    }

    void Unread(string folder) { Para(TextTable.WaitingUnread(folder, TextTable.FileDetails), Tone.Warning); _point = true; _told = false; }

    /// <summary>What is still to be done in the unpacked folder, null for nothing. Where the files made for it aren't there byte for byte, or some of them have been moved, the folder
    /// itself is looked into, and they are made anew: other mods may have gone into it since, and an older file would take them out again.</summary>
    /// <param name="twice">also what only a datafile has and not what is unpacked further from it: choice 4 asks about that, and here nobody has chosen it</param>
    Export? Todo(Patcher p, Pending w, int[] slots, bool twice = false)
    {
        var (_, missing, left) = p.Store.Arrived(w); _details.Add(TextTable.DetailsArrived(missing.Count, left.Count));
        // (looked into also when all have arrived: a mod's file with a lower number may win over one of them)
        Para(TextTable.FolderReading); var x = p.Files(w.Folder, w.Out ? null : slots, p.Store.Owes.Back, w.Both, w.Keep); if (twice) Twice(x.Only, x.Other, false, TextTable.TwiceMenu); if (x.Files.Count + x.Delete.Count == 0) return null;
        Notes(x.Notes); _folder = x.Notes; Steps(p, x, w); return x;
    }

    /// <summary>The files made for the unpacked folder go; and what the player is to know about that.</summary>
    /// <param name="done">nothing is missing in that folder any more: else what had to come with them stays noted</param>
    internal static string Dropped(Patcher p, bool done = true)
    {
        // (what can't go in there stays noted as long as the game has belts: the next start tells of it again, until the mod is installed or the player no longer wants the change. Without belts it is told once)
        if (p.Stuck && p.Store.Read() is not null) done = false;
        try { if (done) p.Store.Settle(); else p.Store.DropExport(); return TextTable.CopiesGone; } catch (RefusalException) { return TextTable.CopiesInUse; }
    }

    /// <summary>Files that are waited for no longer. Where they were to take the belts out of a folder that has gone, moved or renamed, that one may still have them.</summary>
    internal void Abandoned(Patcher p, Pending w) { Dropped(p, false); if (w.Out && !IsUnpacked(w.Folder)) p.Store.Unclean = true; }

    /// <summary>A name the player types for a slot: null for Enter, an empty one for the end of the input or three that can't be one.</summary>
    /// <param name="number">the slot's number, which goes in front of what is typed; 0 when the player doesn't want that</param>
    /// <param name="words">words that stand for a whole name, without that number; a slot's usual name may be typed itself</param>
    string? NameFor(string question, int number, params (string Word, string Name)[] words)
    {
        int most = number > 0 ? Recipe.LongestNumbered : Recipe.LongestName;
        for (int i = 0; i < 3; i++)
        {
            if (Ask(question) is not { } s) return "";
            if (s == "") return null;
            foreach (var (word, name) in words) if (Is(s, word) || s == name && Recipe.All.Any(b => b.Text == s)) return name;
            // (the answer to another kind of question: hardly anybody wants that as a name)
            bool slip = Is(s, "yes") || Is(s, "y") || Is(s, "no") || Is(s, "n") || Is(s, "usual") || Is(s, "keep");
            if (number > 0 && s.StartsWith($"{number:D2} ", StringComparison.Ordinal)) s = s[3..].TrimStart();
            if (!slip && s.Length <= most && Recipe.Nameable(s)) return number > 0 ? $"{number:D2} {s}" : s;
            Say(slip ? TextTable.RenameWord : s == Recipe.CategoryText || Recipe.All.Any(b => b.Text == s) ? TextTable.RenameTaken : TextTable.RenameWrong(most), Tone.Warning);
        }
        return "";
    }

    /// <summary>Whether the slot's number shall stand in front of its name: here Enter is the yes. Null for the end of the input.</summary>
    bool? Numbered(int slot)
    {
        while (true)
        {
            if (Ask(TextTable.NumberAsk($"{slot:D2}")) is not { } s) return null;
            if (s == "" || Is(s, "yes") || Is(s, "y")) return true;
            if (Is(s, "no") || Is(s, "n")) return false;
            Say(TextTable.NumberAgain, Tone.Warning);
        }
    }

    /// <summary>Option 5's two questions, for the number and for the name: the slot's new name, its usual one for "usual"; null for Enter where that stops, empty when no answer was one.</summary>
    /// <param name="now">the player's name for it so far, null for none</param>
    internal string? Renamed(int slot, string? now)
    {
        if (Numbered(slot) is not { } number) return "";
        string usual = Recipe.Slots[slot - 1].Text; int most = number ? Recipe.LongestNumbered : Recipe.LongestName;
        // a name without the number is offered with it, where there is room for that
        if (number && now is not null && now.Length <= most && Recipe.Numbered(slot, now) is var with && with != now) return NameFor(TextTable.RenameAskAdd(usual, now, with, most), slot, ("usual", usual), ("keep", now)) ?? with;
        return NameFor(number ? now is null ? TextTable.RenameAskNumber(usual, most) : TextTable.RenameAskBackNumber(usual, now, most) : now is null ? TextTable.RenameAsk(usual, usual, most) : TextTable.RenameAskBack(usual, now, most), number ? slot : 0, ("usual", usual));
    }

    /// <summary>The same two questions in option 3: the slot's name from now on, which may be the one it has; empty when no answer was one.</summary>
    /// <param name="belt">what the belt is called</param>
    /// <param name="sure">the game's files change whatever the name will be: the slot is added with it, or the belts are updated or repaired</param>
    /// <param name="taken">the other slots' names</param>
    internal string Named(int slot, string? own, string belt, bool sure, params string[] taken)
    {
        if (Numbered(slot) is not { } number) return "";
        string usual = Recipe.Slots[slot - 1].Text, now = own ?? usual; int most = number ? Recipe.LongestNumbered : Recipe.LongestName;
        // Enter takes the belt's name; where it has none that fits, the slot's own with the number in front
        var offered = Words.ForSlot(belt, number ? slot : 0, taken) ?? (number && own is not null && own.Length <= most ? Recipe.Numbered(slot, own) : null);
        string ask = offered is null || offered == now ? number ? TextTable.NameAskOwnNumber(now, most, sure) : TextTable.NameAskOwn(now, most, sure) : number ? TextTable.NameAskNumber(offered, now, most, sure) : TextTable.NameAsk(offered, now, most, sure);
        return NameFor(ask, number ? slot : 0, ("keep", now), ("usual", usual)) ?? offered ?? now;
    }

    int Rename(Patcher p, int[] slots)
    {
        Head(TextTable.RenameWhat); int n = 0;
        for (int i = 0; i < 3 && n == 0; i++)
        {
            if (Ask(TextTable.RenameWhich(Listed(slots))) is not { Length: > 0 } s) break;
            if (Number(s, out int k) && slots.Contains(k)) n = k; else Say(TextTable.AddTypeNumber(Listed(slots)), Tone.Warning);
        }
        if (n == 0) { Para(TextTable.StopNothing); return 1; }
        string usual = Recipe.Slots[n - 1].Text; var now = p.Names.GetValueOrDefault(n);
        var typed = Renamed(n, now);
        if (typed is null or "" || typed == (now ?? usual)) { Para(TextTable.StopNothing); return typed == "" ? 1 : 0; }
        string? name = typed == usual ? null : typed; Para(TextTable.AddReading); p.Add([], n, name); _done = true; Notes(p.Notes);
        Head(name is null ? TextTable.RenameBack(usual) : TextTable.RenameDone(usual, name));
        Follow(p, [], For.Name);
        return 0;
    }

    /// <summary>Up to which number the player wants slots; null when no answer was one.</summary>
    int? Count(Patcher.Found f)
    {
        Head(TextTable.AddSlot);
        bool none = f.State == State.Gone; int first = none ? 1 : Enumerable.Range(1, Recipe.MostSlots).First(n => !f.Slots.ContainsKey(n));
        Say(none ? TextTable.AddLater : TextTable.AddHave(Listed(f.Slots.Keys)) + (f.Slots.Keys.Last() > first ? " " + TextTable.AddGaps : ""));
        for (int i = 0; i < 3; i++)
        {
            string span = first == Recipe.MostSlots ? $"{first}" : TextTable.WordTo(first, Recipe.MostSlots);
            var s = Ask(none ? TextTable.AddHowMany(span, Recipe.UsualSlots) : TextTable.AddUpTo(span));
            if (s is null || s == "" && !none) break;
            if (s == "") return Recipe.UsualSlots;
            if (Number(s, out int n) && n >= first) return n;
            Say(TextTable.AddTypeNumber(span), Tone.Warning);
        }
        Para(TextTable.StopNothing);
        return null;
    }

    /// <param name="lost">the slots whose belt mods aren't in the game any more</param>
    int Add(Patcher p, int? slots, int[]? lost = null)
    {
        Para(TextTable.AddReading); lost ??= [];
        if (!p.Add(slots is { } n ? Enumerable.Range(1, n).ToArray() : null, back: _back)) { Para(TextTable.AddAlready); return 0; }
        var have = p.Have; _done = true; Notes(p.Notes);
        if (_back.Count > 0) Head(TextTable.ModsBack(_back.Count));
        Added(have);
        // (after the part on the unpacked folder: nobody is to start the program again before that. Where it failed, that comes first, with another choice)
        if (Follow(p, lost)) Expect(p.Empty);
        Head(TextTable.AddDoneLater);
        return 0;
    }

    /// <summary>What is in the game now.</summary>
    internal void Added(int[] have)
    {
        Text(TextTable.AddDone, gap: 2);
        window.Rows([[TextTable.GameStandard, TextTable.AddDoneStandard], [string.Join(", ", Recipe.Copies.Select(b => b.Text)), TextTable.AddDoneCopies], .. have.Length > 0 ? [[TextTable.AddDoneSlots(Listed(have)), TextTable.AddDonePlaces]] : Array.Empty<string[]>()]);
    }
    /// <summary>What a new player can expect of it.</summary>
    /// <param name="empty"><see cref="Patcher.Empty"/></param>
    internal void Expect(int[] empty) { window.Gap(2); EmptySlots(empty); if (empty.Length > 0) Text(TextTable.AddDonePut); Text(TextTable.AddDoneOthers); }
    /// <param name="but">the slot that choice 3 is making a belt ready for</param>
    internal void EmptySlots(int[] empty, int but = 0) { empty = [.. empty.Where(n => n != but)]; if (empty.Length > 0) Para(TextTable.AddDoneEmpty(Listed(empty), empty.Length == 1)); }

    /// <summary>What comes after every change to the belts in the game: the same for the player's unpacked folder.</summary>
    /// <param name="lost">the slots whose belt mods aren't in the game</param>
    /// <param name="what">what else has changed in the game</param>
    /// <returns>false when the files for that folder couldn't be made</returns>
    internal bool Follow(Patcher p, int[] lost, For what = For.Slots)
    {
        _details.Add(TextTable.DetailsWritten(Listed(p.Have)));
        // a repack brings them back, but only once the belts' files are in the folder: before that it would take all belts out again
        bool made = LostMods(p, ForFolder(p, p.Have, null, false, lost, what));
        Stays(p); return made;
    }
    /// <summary>What the steps for the unpacked folder are to keep in the game besides the belts: nothing, a slot's new name, or what other mods got back. Files: the player has asked for them (option 4).
    /// TakenOut: this run has taken the belts out of the game.</summary>
    internal enum For { Slots, Name, Back, Files, TakenOut }
    /// <summary>How the belt mods that are gone come back, below the part on the unpacked folder.</summary>
    /// <param name="made">what <see cref="ForFolder"/> has said</param>
    internal bool LostMods(Patcher p, bool made)
    {
        if (_lost.Length > 0) Text(p.Store.Waiting is not null ? TextTable.AddDoneLostCopy(Listed(_lost)) : _noFolder ? TextTable.AddDoneLostInstall(Listed(_lost)) : !made ? TextTable.AddDoneLostFolder(Listed(_lost)) : TextTable.AddDoneLostRepack(Listed(_lost)), Tone.Warning);
        return made;
    }
    int[] _lost = [];       // those the last look into the unpacked folder was about

    // ================= the player's unpacked folder =================

    /// <summary>What the last look into that folder has to say of mods' files in a folder with the wrong number: once in a run, whichever part of it has looked.</summary>
    void Astray(Patcher p) { Notes(p.Astray.Except(_strays).Except(_folder)); _strays = [.. _strays.Union(p.Astray)]; }
    /// <summary>What was said so, and the other notes on that folder that were just said: they can have one of these too.</summary>
    List<string> _strays = [], _folder = [];

    static bool IsUnpacked(string folder) => Directory.Exists(Path.Combine(folder, Patcher.P01)) || Directory.Exists(Path.Combine(folder, Patcher.R01));

    string? _root;      // the one the player has given, now or in an earlier run
    /// <summary>That one, or where the mod tool makes it. It needn't be there.</summary>
    string Usual(Patcher p) => _root ?? Path.Combine(p.Game, Unpacked.Name);

    /// <summary>The folder with the mod tool's unpacked folders of the two forges: the usual one beside them, or the one the player gives; null for none, empty when no path was right.</summary>
    /// <param name="asked">the player has chosen this by itself: then the usual one isn't taken without a word</param>
    string? UnpackedFolder(Patcher p, string? given, bool asked)
    {
        string usual = Usual(p); bool there = IsUnpacked(usual);
        if (given is null && there && !asked) return usual;
        for (int i = 0; i < 3; i++)
        {
            var s = given ?? Ask(there ? TextTable.FolderRight(usual) : TextTable.FolderWhere); given = null;
            if (string.IsNullOrWhiteSpace(s)) return there && (s is not null || i == 0) ? usual : null;
            s = Path.TrimEndingDirectorySeparator(s.Trim().Trim('"'));
            if (Path.IsPathFullyQualified(s))
            {
                if (!IsUnpacked(s) && Path.GetFileName(s) is Patcher.P01 or Patcher.R01 && Path.GetDirectoryName(s) is { } up) s = up;
                if (IsUnpacked(s)) return _root = Hide(s, TextTable.DetailsPathUnpacked);
            }
            Say(TextTable.FolderWrong(s), Tone.Warning);
        }
        return "";
    }

    /// <summary>The files that bring the belts into the player's unpacked folder (no slots, null: that take them out of it), and what to do with them. The game's own
    /// files are done by then, so what goes wrong here is said and no more. False when nothing could be written.</summary>
    /// <param name="lost">slots whose belt mods a repack brings back</param>
    /// <param name="what"><see cref="Follow"/></param>
    /// <param name="keep"><see cref="Patcher.Files"/></param>
    internal bool ForFolder(Patcher p, int[]? slots, string? given, bool asked, int[]? lost = null, For what = For.Slots, bool keep = false)
    {
        _for = what;
        // what an earlier run wrote is for the belts as they were then, and may take them out while this brings them in. (When this takes them out, the earlier files stay until the new ones are there.)
        // (noted before anything is asked: the window may be closed over the question, or the folder isn't found, and the menu has to offer this again)
        // (and what an earlier run's files had besides the belts, or this run has put into the game, goes into the new ones; it stays noted until it is seen in the folder)
        var owed = p.Store.Owes; int[] mods = p.Store.Read()?.Mods ?? []; _lost = slots is null ? [] : [.. (lost ?? []).Union(owed.Lost.Except(mods).Where(slots.Contains)).Where(n => n != _belt).Order()];
        owed = owed.And(_back.Select(r => r.Rec.Id)) with { Lost = _lost };
        _written = false; p.Store.Unclean = slots is null; if (slots is not null) try { p.Store.DropExport(); } catch (RefusalException) { p.Store.Forgo(); }
        // (after that: as long as the earlier files' note is there, it counts too, with slots that have their belt again)
        p.Store.Owes = owed;
        if (_noFolder) return true;     // said already
        Head(TextTable.FolderTitle);
        // what such a folder is, once in a run; and who needs it, only for whoever is asked for it. (Choice 4 in the menu says that already.) What the steps are for stands below them
        if (!_whatSaid) Para(asked || IsUnpacked(Usual(p)) ? TextTable.FolderIs : TextTable.FolderWhat); _whatSaid = true;
        if (UnpackedFolder(p, given, asked) is not { } root)
        {
            _noFolder = true; Para($"{TextTable.FolderNone} {(slots is null ? TextTable.FolderNoneOut : TextTable.FolderNoneLater)}"); return !asked;
        }
        if (root == "")
        {
            Para(slots is null ? TextTable.FolderGivenUpOut : TextTable.FolderGivenUp, Tone.Warning);
            return false;
        }
        Para(TextTable.FolderReading); Hide(root, TextTable.DetailsPathUnpacked);
        try
        {
            var x = p.Files(root, slots, owed.Back, keep: keep); bool both = false;
            if (Twice(x.Only, x.Other, true)) { both = true; Para(TextTable.FolderReading); x = p.Files(root, slots, owed.Back, true, keep); }
            // remembered once it has been read as a whole
            if (root == _root && p.Store.Root != root) p.Store.Root = root;
            Notes(x.Notes.Except(_strays)); _folder = x.Notes; Astray(p);
            if (x.Files.Count + x.Delete.Count == 0) { p.Store.Unclean = false; Dropped(p); if (!p.Stuck) Para(slots is null ? TextTable.FolderNoBelts(root) : TextTable.FolderAlready(root)); return true; }
            var w = new Pending(root, slots is null, x.Files.Count, _lost, Back: [.. owed.Back.SelectMany(b => b)], Both: both, Belt: slots is not null && (_belt > 0 || p.Store.BeltToCome), Keep: keep); var steps = Steps(p, x, w); p.Store.Unclean = false; window.Gap(2); ShowSteps(steps, x, w, _for, p.Astray.Count > 0);
            // (before the question: the window may be closed over it, and the next start would offer the belts again)
            if (slots is null) p.Store.Forget();
            Arrived(p, root, slots, x.Files.Count);
            return true;
        }
        catch (Exception ex) when (ex is RefusalException or IOException or UnauthorizedAccessException)
        {
            FolderFailed(ex, root, slots is null);
            return false;
        }
    }

    /// <param name="takenOut">the belts are out of the game, and couldn't be taken out of this folder</param>
    internal void FolderFailed(Exception ex, string root, bool takenOut)
    {
        var r = ex as RefusalException; Text(r is null ? TextTable.FolderFailedFile : TextTable.FolderFailed(r.Problem), Tone.Stop, 2);
        // (where there are steps, the first one is to open that folder)
        bool steps = r?.Problem == TextTable.StopFolder(TextTable.StopLookKeys); if (steps) { Para(TextTable.FolderFailedAt(root)); LookKeys(true); } else if (r is not null) ForgeSteps(r.Problem, null);
        Reason(r?.Code ?? "DISK", r is null ? ex.Message : r.Why); if (!steps) Para(TextTable.FolderFailedAt(root)); Text(takenOut ? TextTable.FolderFailedOut : TextTable.FolderFailedIn, Tone.Warning);
        // (at the very end: it can only come back after the choice named above)
        if (steps) Para(TextTable.LookKeysAgainFolder);
    }

    /// <summary>The warnings, because the steps replace files; what the player has to do; then how things are, and what the steps are for. In simple words: some players have the window translated.</summary>
    /// <param name="w">what they are for</param>
    /// <param name="repack"><see cref="Stay"/></param>
    internal void ShowSteps(List<string> steps, Export x, Pending w, For what = For.Slots, bool repack = false)
    {
        string size = Size(x.Size); Say(x.Files.Count == 0 ? TextTable.FolderReadyList : x.Files.Count == 1 ? TextTable.FolderReadyOne(size) : TextTable.FolderReady(x.Files.Count, size));
        if (Takes(x) is { } takes) Text(takes, Tone.Warning); Para(TextTable.FolderLate, Tone.Warning); Lines(steps, steps is [TextTable.CopyNames, ..] ? 0 : 1);
        if (x.Delete.Count > 0) Text(TextTable.CopyDeleteHow(TextTable.FileCopy));
        foreach (var s in Stay(w, what, repack)) Para(s);
    }
    /// <summary>The belt mods that these files take out of the folder, named before anything is copied or deleted; null for none.</summary>
    static string? Takes(Export x) => x.Takes.Length == 0 ? null : x.Unsure ? TextTable.FolderTakesMaybe(Listed(x.Takes), x.Takes.Length == 1) : TextTable.FolderTakes(Listed(x.Takes), x.Takes.Length == 1);
    /// <summary>How things are in the game, and what the steps are for. The first is left out when a repack has to bring belt mods back: nothing is said against that then. Where the player may need a repack for
    /// something else, it only says that the belts need none: with option 4, which the readme sends to before a repack, too.</summary>
    /// <param name="repack">something else in the folder needs a repack (<see cref="Patcher.Astray"/>)</param>
    static string[] Stay(Pending w, For what, bool repack)
    {
        // (whoever took the belts out was told first to put them off in every saved outfit. Where something else took them out, nobody was, and what the game does with every such outfit isn't known)
        var (now, stay) = w.Out ? (what == For.TakenOut ? TextTable.FolderPlayOut : TextTable.FolderGoneOut, w.Back is { Length: > 0 } && !repack ? TextTable.FolderStayOutBack : TextTable.FolderStayOut) : w.Belt || repack || what == For.Files ? (TextTable.FolderPlayBelt, what == For.Name ? TextTable.FolderStayBeltName : TextTable.FolderStayBelt)
            : what switch { For.Name => (TextTable.FolderPlayName, TextTable.FolderStayName), For.Back => (TextTable.FolderPlayBack, TextTable.FolderStayBack), _ => (TextTable.FolderPlay, TextTable.FolderStay) };
        return w.Lost.Length > 0 || w.Out && repack ? [stay] : [now, stay];
    }
    const string Under = "     ";      // in front of what stands below the first line of a step
    /// <summary>Steps, a line each. A path below its step is never broken, so that it can be copied.</summary>
    void Lines(List<string> steps, int gap = 1)
    {
        window.Gap(gap);
        foreach (var s in steps)
            if (s == "") window.Gap(); else if (s.StartsWith(Under, StringComparison.Ordinal) && s.Contains('\\')) window.Path(s);
            else window.Say(s, under: s.Length - s.TrimStart().Length is var at && s[at..].StartsWith("- ", StringComparison.Ordinal) ? at + 2 : s.StartsWith(Under, StringComparison.Ordinal) || s.StartsWith("  ", StringComparison.Ordinal) ? Under.Length : 0);
    }
    /// <summary>These steps with a number in front of each; further lines of one stand below its first.</summary>
    static List<string> Numbered(IEnumerable<string> steps) => [.. steps.SelectMany((s, i) => s.Split('\n').Select((l, k) => k == 0 ? $"  {i + 1}. {l}" : Under + l))];

    /// <summary>The text of HOW TO COPY.txt.</summary>
    /// <param name="steps"><see cref="Steps(IReadOnlyList{string}, string, string, string?)"/></param>
    /// <param name="delete">the files on the list of those to delete</param>
    /// <param name="w">what they are for</param>
    /// <param name="repack"><see cref="Stay"/></param>
    /// <param name="takes"><see cref="Takes"/></param>
    internal static string HowToCopy(IReadOnlyList<string> steps, IReadOnlyList<string> delete, Pending w, For what = For.Slots, bool repack = false, string? takes = null)
    {
        int names = steps is [TextTable.CopyNames, ..] ? 2 : 0, open = steps.Count(s => Regex.IsMatch(s, @"^  \d+\. ")) - 1;      // (the list is opened in the step before the last one)
        return Whole([w.Out ? TextTable.CopyTitleOut : TextTable.CopyTitle, "", TextTable.CopyWhen, "", w.Out ? TextTable.CopyChangedOut : TextTable.CopyChanged, "", TextTable.CopyBackup, "", .. takes is null ? Array.Empty<string>() : [takes, ""], .. steps.Take(names),
            .. delete.Any(d => d.EndsWith($"_-_{Recipe.ClothName}.data", StringComparison.Ordinal)) ? [TextTable.CopyDeleteOwn(Recipe.ClothName, open), ""] : Array.Empty<string>(), .. steps.Skip(names), "",
            .. delete.Count > 0 ? [TextTable.CopyDeleteWindows(open + 1), "", "  1. " + TextTable.CopyDeleteOpen, "  2. " + TextTable.CopyDeleteShell, "  3. " + TextTable.CopyDeletePaste, "", TextTable.CopyDeleteLine, "", "  4. " + TextTable.CopyDeleteEnd, ""] : Array.Empty<string>(),
            TextTable.CopyCheck, "", .. Stay(w, what, repack).SelectMany(s => new[] { s, "" }), w.Lost.Length > 0 ? TextTable.CopyRepackLost(Listed(w.Lost)) : TextTable.CopyRepack, "", .. w.Out ? Array.Empty<string>() : [TextTable.CopyStaying, ""], TextTable.CopyNotFresh, "", TextTable.CopySearch, ""]);
    }
    /// <summary>A text file for Windows of these lines, some of which have line breaks of their own.</summary>
    static string Whole(IEnumerable<string> lines) => string.Join("\n", lines).ReplaceLineEndings("\r\n");

    /// <summary>What to do with these files: written beside them, with the list of those to delete, and noted, so that the next start can look whether it is done.</summary>
    /// <param name="w">what they are for; how many there are, and what they take the place of, is noted here</param>
    internal List<string> Steps(Patcher p, Export x, Pending w)
    {
        var folders = Directory.Exists(x.Folder) ? Directory.EnumerateDirectories(x.Folder).Select(d => Path.GetFileName(d)).ToList() : []; string list = p.Store.DeletePath; bool delete = x.Delete.Count > 0;
        _steps = Steps(x.Files.Count > 0 ? folders : [], x.Folder, w.Folder, delete ? list : null);
        Directory.CreateDirectory(x.Folder);
        if (_for == For.Slots && w is { Out: false, Back.Length: > 0 }) _for = For.Back;
        File.WriteAllText(Path.Combine(x.Folder, TextTable.FileCopy), HowToCopy(_steps, x.Delete, w, _for, p.Astray.Count > 0, _takes = Takes(x)));
        if (delete) File.WriteAllLines(list, x.Delete.Select(d => Path.Combine(w.Folder, d)));
        p.Store.Wait(w with { Files = x.Files.Count, Was = Store.Stamps(w.Folder, x.Files) }); _written = true;
        return _steps;
    }
    /// <summary>The files were made anew, and the steps can be others than before: another folder to copy, or a list that wasn't there.</summary>
    internal void Again(string? why) { if (why is not null) Say(why, Tone.Warning); if (_takes is not null) Text(_takes, Tone.Warning); Lines(_steps); }

    /// <summary>The player says that the files are copied, and those of the list deleted: looked at in the folder this program reads. The files made for it go when all is done;
    /// else they stay, and the next start looks again.</summary>
    void Arrived(Patcher p, string root, int[]? slots, int files)
    {
        while (Ask(TextTable.FolderCheckAsk, TextTable.FolderCheck) is { } a)
        {
            if (Is(a, "later") || p.Store.Waiting is not { } w) { window.Text(TextTable.FolderLater); return; }
            try
            {
                var (made, missing, left) = p.Store.Arrived(w); _details.Add(TextTable.DetailsArrived(missing.Count, left.Count));
                // a mod has gone into the folder since they were made: copied over it, they would take it out again. Or all are there, and the folder itself says whether that is all it needs.
                // (Moved instead of copied, there is nothing else to go by.)
                bool changed = Store.Changed(w, missing).Count > 0, anew = false;
                if (changed || missing.Count + left.Count == 0)
                    // (nothing to do though one isn't the same: the mod tool has made it anew since, from what was copied)
                    if (Todo(p, w, slots ?? []) is not { } x) (missing, left) = ([], []);
                    else
                    {
                        (missing, left) = (x.Files, x.Delete); anew = true; if (missing.Count > 0) files = missing.Count;
                        if (missing.Count > 0 && (changed || made >= w.Files && !w.Out))
                        {
                            Again(changed ? TextTable.FolderChanged(files) : TextTable.FolderAgain(files));
                            continue;
                        }
                    }
                if (missing.Count > 0) Say(TextTable.FolderMissing(missing.Count, files, root, missing[0]), Tone.Warning);
                if (left.Count > 0) Say(TextTable.FolderLeft(left.Count, left[0]), Tone.Warning);
                if (missing.Count + left.Count > 0) { if (anew) Again(null); continue; }
            }
            // the copying may still go on, or a virus scanner is at it
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException || ex is RefusalException { InnerException: IOException i } && (i.HResult & 0xFFFF) is 32 or 33) { _details.Add(TextTable.DetailsReason(TextTable.FolderExport, ex.Message)); Say(TextTable.FolderBusy, Tone.Warning); continue; }
            Say($"{(slots is null ? TextTable.FolderClean(root) : TextTable.FolderArrived(files, root))} {Dropped(p)}"); _written = false; return;
        }
    }

    /// <summary>What to do with the files for the unpacked folder, line by line, for the window and for the file; a path has a line of its own.</summary>
    /// <param name="folders">those to copy, none when there are only files to delete</param>
    /// <param name="list">the list of files to delete, null for none</param>
    internal static List<string> Steps(IReadOnlyList<string> folders, string from, string into, string? list)
    {
        var l = new List<string>(); int n = 0; bool copy = folders.Count > 0;
        void Step(string what, string? path = null) { l.Add($"  {++n}. {what}"); if (path is not null) l.Add(Under + path); }
        if (copy)
        {
            l.AddRange([TextTable.CopyNames, ""]);
            Step(TextTable.CopyOpen, from); Step(folders.Count == 1 ? TextTable.CopyFolder(folders[0]) : TextTable.CopyFolders(And(folders)));
            Step(TextTable.CopyOpenInto, into); Step(folders.Count == 1 ? TextTable.CopyPaste : TextTable.CopyPasteAll);
        }
        if (list is not null) { Step(TextTable.CopyOpenList, list); if (copy) Step(TextTable.CopyDelete); else Step(TextTable.CopyDeleteThere, into); }
        return l;
    }

    /// <summary>What a sentence about the colour is about: these of the parts that stay, by their names as long as there are few.</summary>
    /// <param name="all">how many stay; <paramref name="less"/>: others were left out</param>
    internal static string About(IReadOnlyList<string> parts, int all, bool less) => parts.Count == all && !less ? TextTable.ColourOfBelt : parts.Count <= 3 ? And(parts.Select(TextTable.ColourOfPart))
        : parts.Count == all ? TextTable.ColourOfRest : parts.Count * 2 > all ? TextTable.ColourOfMost : TextTable.ColourOfSome;

    /// <summary>Names in a row as a player reads them.</summary>
    static string And(IEnumerable<string> l) => l.DefaultIfEmpty("").Aggregate(TextTable.WordAnd);

    // this run has written files for the unpacked folder that are still to be copied; the player has said that there is no such folder; it was said what one is
    bool _written, _noFolder, _whatSaid; List<string> _steps = []; string? _takes; For _for;      // (the last ones made, the belt mods they take out, and what for)
    internal int _belt;     // the slot that this run has made a belt ready for, 0 for none: that belt's own files go in after these

    /// <summary>What takes room from now on, where, and how much.</summary>
    internal void Stays(Patcher p)
    {
        var l = new List<string[]>();
        if (p.Store.Backup is { Whole: true } k) l.Add([Size(k.Size), TextTable.StaysBackup(k.Folder)]);
        if (p.Store.KeptSize is > 0 and var kept) l.Add([Size(kept), TextTable.StaysBefore(Patcher.P01)]);
        if (_written && Directory.Exists(p.Store.ExportFolder))
            l.Add([Size(Directory.EnumerateFiles(p.Store.ExportFolder, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length)),
                !File.Exists(Path.Combine(p.Store.ExportFolder, TextTable.FileDelete)) ? TextTable.StaysFiles : Directory.EnumerateDirectories(p.Store.ExportFolder).Any() ? TextTable.StaysFilesList : TextTable.StaysList]);
        if (l.Count == 0) return;
        Head(TextTable.StaysTitle); window.Rows(l, true);
    }

    /// <summary>As Windows shows it.</summary>
    /// <param name="atLeast">rounded up: so much is needed</param>
    internal static string Size(long bytes, bool atLeast = false)
    {
        if (atLeast) bytes += bytes < 1L << 30 ? (1L << 20) - 1 : (1L << 30) / 20;      // (what follows rounds a MB down, and a tenth of a GB to the nearest)
        return bytes < 1L << 30 ? $"{bytes >> 20} MB" : (bytes / (double)(1L << 30)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " GB";
    }

    // ================= the way back =================

    bool _asked; string? _backup;

    /// <summary>A backup that an earlier run couldn't finish: it is of no use, and nothing else would tell of the room it takes.</summary>
    void HalfABackup(Patcher p)
    {
        if (p.Store.Backup is not { Whole: false } k) return;
        Head(TextTable.BackupHalf(Size(k.Size), k.Folder), Tone.Warning); window.Rows([.. k.There.Select(f => new[] { Path.GetFileName(f) })]);
        if (Ask(TextTable.BackupHalfAsk) is not { } a) return;
        if (!string.Equals(a, "yes", StringComparison.OrdinalIgnoreCase)) { p.Store.NoteBackup(null); Say(TextTable.BackupHalfKept); return; }
        Say(p.Store.DropBackup(k) ? TextTable.BackupHalfDeleted : TextTable.BackupHalfLocked);
    }

    /// <summary>The first question of all: a way back, by a backup of this program or by the player's own unpacked folders.</summary>
    void AskBackup(Patcher p)
    {
        _asked = true;
        var two = new[] { Patcher.P01, Patcher.R01 }.Select(n => new FileInfo(Path.Combine(p.Game, n))).Where(f => f.Exists).ToList();
        Head(TextTable.BackupAsk, Tone.Question);
        var choice = Choice([("1", TextTable.BackupYes(Size(two.Sum(f => f.Length)))), ("2", TextTable.BackupMyself), (Enter, TextTable.BackupNo)], TextTable.BackupAgain);
        if (choice == "2") Ask(TextTable.BackupCopyFolders(And(two.Select(f => f.Name)), Path.Combine(p.Game, Unpacked.Name)));
        if (choice != "1") return;
        // (one of a single file may lack the other that this run changes)
        string? old = p.Store.Backup is { } k && k.Files.Length == two.Count && p.Store.MayUse(k.Folder) ? k.Folder : null;
        while (true)
        {
            var to = Ask(old is null ? TextTable.BackupPath : TextTable.BackupHave(old))?.Trim('"')
                ?? throw new RefusalException("BACKUP", TextTable.StopNoBackupFolder, after: TextTable.StopNothing);
            if (to == "" && old is null) return;
            if (to == "") to = old!;
            if (p.NoBackupIn(to, [Patcher.P01, Patcher.R01]) is not { } no) { _backup = Hide(to, TextTable.DetailsPathBackup); Say(TextTable.BackupOk); return; }
            Say(TextTable.BackupRefused(no), Tone.Warning);
        }
    }

    /// <summary>What is about to be written; the folder for a backup of it, or null for none.</summary>
    string? Planned(Writing w)
    {
        Head(w.Files.Count == 1 ? TextTable.WritePlanOne : TextTable.WritePlan(w.Files.Count));
        window.Rows([.. w.Files.Select(f => new[] { f.Name, TextTable.WritePlanNow(Size(f.Size)), TextTable.WritePlanAfter(Size(f.After)) })]);
        Para(TextTable.WriteSpace(Size(w.Need, true)) + (w.Twice is null ? "" : " " + TextTable.WriteTwice(w.Twice)));
        if (!_asked) AskBackup(_patcher!);
        window.Gap(); var to = _backup; _backup = null;
        return to;
    }

    /// <param name="out_">the belts are out already, and only the form that an older version left the files in is to be put right</param>
    int Remove(Patcher p, bool out_ = false)
    {
        if (!out_) { Head(TextTable.RemoveWhat); Para(TextTable.RemoveFirst, Tone.Warning); Para(TextTable.RemoveNoStart); }
        if (!Yes(out_ ? TextTable.RightAsk : TextTable.RemoveAsk)) { Say(TextTable.StopNothing); return 1; }
        // (the folder may still have them: a list that got lost is made again this way too)
        if (!p.Remove(out_, _back)) { Para(TextTable.RemoveNothing); if (ForFolder(p, null, null, true)) p.Store.Forget(); return 0; }
        // (nothing was taken out: what the unpacked folder has is said at the next start)
        if (out_) { _done = true; _details.Add(TextTable.DetailsRight); Head(TextTable.RightDone); if (_back.Count > 0) Say(TextTable.ModsBack(_back.Count)); return 0; }
        _done = true; _details.Add(TextTable.DetailsTakenOut(p.Restored)); Head(TextTable.RemoveDone + " " + (_back.Count > 0 ? TextTable.ModsBackToo(_back.Count) : p.Restored ? TextTable.RemoveSame : TextTable.RemoveOthers));
        bool clean = ForFolder(p, null, null, false, what: For.TakenOut);
        Stays(p); if (clean && Needless(p.Store)) Para(TextTable.RemoveReport(TextTable.FileDetails));
        return 0;
    }

    /// <summary>With the belts out, the program's folder has nothing the player still needs: no files for the unpacked folder, no note that it has to be cleaned, no backup to tell of.</summary>
    internal static bool Needless(Store s) => !s.Unclean && s.Waiting is null && s.Backup is null;

    // ================= a belt download for a slot =================

    /// <summary>What the player chose for a download, worked out while its files were open.</summary>
    /// <param name="Add">what has to go into the game first, null for nothing</param>
    /// <param name="Called">the slot's new name in the game, which may be its usual one again; null when it keeps the one it has</param>
    /// <param name="Of">the version of the download that it is</param>
    sealed record Plan(Belt Slot, DatafileRecord Table, List<ModFile> Files, string Name, string Folder, string Colour, int[]? Add, string? Called, Version Of);

    /// <summary>What has happened to the slot in the game's files: it is new there, or has another name, or both.</summary>
    /// <param name="added">the slot has just come in, or the belts were updated or repaired for it</param>
    /// <param name="called">its new name, which may be the usual one again; null when the name stays</param>
    internal static string InGame(string slot, bool added, string? called) =>
        added ? called is null ? TextTable.NeedDone(slot) : called == slot ? TextTable.NeedDoneBack(slot) : TextTable.NeedDoneNamed(slot, called) : called is null || called == slot ? TextTable.NameBack(slot) : TextTable.NameDone(slot, called);

    /// <summary>The question for the slot, with what Enter does.</summary>
    /// <param name="free">the next free slot, 0 when all are taken</param>
    /// <param name="there">the game has that slot already</param>
    internal static string SlotQuestion(int free, bool there) =>
        $"{TextTable.SlotAsk(Recipe.MostSlots)} {(free == 0 ? TextTable.SlotEnterStop : there ? TextTable.SlotEnterFree($"{free:D2}") : TextTable.SlotEnterNew($"{free:D2}"))}";

    /// <summary>What the player has to do about the belt's own menu in the game (<see cref="Choices"/>), for this version of it; empty for nothing.</summary>
    internal static string[] MenuSteps(Version v) => v.Pick is not { Length: > 0 } holster ? [] : v.Every ? [TextTable.EveryHolster(holster), TextTable.EverySteps] : [TextTable.PickSteps];

    int Convert(Patcher p, string? folder)
    {
        Head(TextTable.ConvertWhat);
        Para(TextTable.ConvertUnpack);
        folder = (folder ?? Ask(TextTable.ConvertPath))?.Trim().Trim('"');
        if (string.IsNullOrEmpty(folder)) { Say(TextTable.ConvertNothing); return 1; }
        if (File.Exists(folder)) throw new RefusalException("DOWNLOAD", TextTable.StopIsFile(folder));
        if (!Directory.Exists(folder)) throw new RefusalException("DOWNLOAD", TextTable.StopNoFolder(folder));
        folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)); Hide(folder, TextTable.DetailsPathDownload);
        Para(TextTable.ConvertLooking);
        var found = p.Check(); var look = found.State == State.Gone ? Looked(p, false) : null;
        if (look is { Found: true }) { Text(TextTable.NeedRepack, Tone.Warning); Say(TextTable.ConvertNothing); return 1; }
        if (look is { Found: null, Root: var unread }) Unread(unread); Astray(p);
        var given = p.Store.Converted(); foreach (var g in given) Hide(g.Folder, TextTable.DetailsPathDownload);
        Say(TextTable.ConvertReading);
        var plan = p.Download(folder, c => Choose(c, folder, p, found, given));
        if (plan is null) { Para(TextTable.ConvertNothing); return 1; }
        // everything is asked by now; the game's files first, then the belt's, and only then what the player has to copy: that may take a while, and the window may be closed over it
        bool changes = plan.Add is not null || plan.Called is not null; string usual = Path.Combine(p.Game, Unpacked.Name);
        if (changes)
        {
            // the belt's files are laid out as the player's folder is, so it has to be known by then
            if (_root is null && !IsUnpacked(usual))
            {
                Head(TextTable.FolderTitle); Para(TextTable.FolderWhat); _whatSaid = true;
                if (UnpackedFolder(p, null, false) is null) { _noFolder = true; Para($"{TextTable.FolderNone} {TextTable.FolderNoneLater}"); }
            }
            Para(TextTable.AddReading); p.Add(plan.Add ?? [], plan.Called is null ? 0 : plan.Slot.Number, plan.Called == plan.Slot.Text ? null : plan.Called, _back); _done = true; Notes(p.Notes);
            window.Gap(2); if (_back.Count > 0) Say(TextTable.ModsBack(_back.Count)); Say(InGame(plan.Slot.Text, plan.Add is not null, plan.Called));
            // (in a game without any, slots 01 to 12 were added with it)
            if (plan.Add is not null) EmptySlots(p.Empty, plan.Slot.Number);
        }
        void After() { if (changes) Follow(p, found.Lost, plan.Called is null ? For.Slots : For.Name); }
        List<string> files;
        // (whatever goes wrong with the belt's files: the slot is in the game by now, and has to go into that folder too)
        try { files = Make(p, plan, folder, given, _root ?? (IsUnpacked(usual) ? usual : null)); }
        catch { After(); throw; }
        _belt = plan.Slot.Number; _done = true; _details.Add(TextTable.DetailsMade(files.Count)); if (changes && !_noFolder) Say(TextTable.ConvertMade); After();
        Head(TextTable.ConvertDone(plan.Name, plan.Slot.Text, files.Count, plan.Folder));
        Para(plan.Colour); if (MenuSteps(plan.Of) is { Length: > 0 } menu) { window.Gap(); foreach (var s in menu) Say(s, Tone.Warning); }
        // (the steps have TEAMMATE_Template repacked from what is unpacked further; with files for that folder it has been asked already)
        if (!changes && (_root ?? usual) is var root && IsUnpacked(root)) { var (only, other) = p.TeamApart(root); Twice(only, other, false); }
        Astray(p); Para(TextTable.ConvertNext, Tone.Warning);
        return 0;
    }

    /// <summary>The slot given out, then the belt's files for it written into the folder the player picked; when that fails, the slot is as it was before.</summary>
    /// <param name="root">the player's unpacked folder, null when it isn't known</param>
    static List<string> Make(Patcher p, Plan plan, string folder, Given[] given, string? root)
    {
        var (team, known, further) = p.TeamFile(root); var step = FurtherStep(known ? root : null, team, further);
        string about = HowToInstall(plan.Name, plan.Slot, p.Names.GetValueOrDefault(plan.Slot.Number), plan.Colour, step, root, known ? null : team, plan.Of);
        // given out first: that needs the game folder, and a refusal there should come before anything is written
        p.Store.Give(new Given(plan.Slot.Number, plan.Name, plan.Folder));
        try { return Converter.Write(folder, plan.Folder, plan.Slot, plan.Table, plan.Files, about, team); }
        catch { p.Store.TakeBack(plan.Slot.Number, given); throw; }
    }

    /// <summary>The text beside a converted belt.</summary>
    /// <param name="rename">the name its TEAMMATE_Template folder has, when the player's own isn't known</param>
    /// <param name="step">null when TEAMMATE_Template is unpacked already</param>
    /// <param name="called">the name the player gave the slot, null for none</param>
    /// <param name="of">the version of the download that it is</param>
    internal static string HowToInstall(string name, Belt slot, string? called, string kept, string? step, string? root, string? rename, Version? of = null)
    {
        string[] menu = of is null ? [] : MenuSteps(of);
        string[] steps = [root is null ? TextTable.InstallNever : TextTable.InstallSlotThere(slot.Text),
            .. step is null ? Array.Empty<string>() : [step],
            .. rename is null ? Array.Empty<string>() : [TextTable.InstallRename(rename)],
            root is null ? TextTable.InstallCopyYours : TextTable.InstallCopy(root),
            TextTable.InstallRepack,
            TextTable.InstallPick(called ?? slot.Text)];
        return Whole([TextTable.InstallTitle(name, slot.Text.ToUpperInvariant()), "", .. steps.SelectMany((s, i) => new[] { $"{i + 1}. {s}", "" }), kept, "",
            TextTable.InstallStaying, "", .. menu.Length > 0 ? [.. menu, ""] : menu,
            menu.Length == 0 ? TextTable.InstallTwice : of!.Every ? TextTable.InstallTwiceEvery : TextTable.InstallTwicePick, "", .. root is null ? Array.Empty<string>() : [TextTable.CopyNotFresh, ""]]);
    }

    /// <summary>The step of HOW TO INSTALL that has TEAMMATE_Template unpacked further. Mod tools don't unpack into a folder that is there, and make the datafile of
    /// whatever is in it. Null when it is unpacked already.</summary>
    /// <param name="root">the player's unpacked folder, null when it isn't known or holds no such file</param>
    /// <param name="further"><see cref="Unpacked.TeamFurther"/></param>
    internal static string? FurtherStep(string? root, string team, bool? further)
    {
        if (root is null) return $"{TextTable.InstallUnpack} {TextTable.InstallUnpackFirst}";
        string dir = Path.Combine(root, Patcher.P01, Unpacked.Name, team);
        return further switch
        {
            true => null,
            false => $"{TextTable.InstallUnpackAgain(dir, team)} {TextTable.InstallUnpackFirst}",
            null => $"{TextTable.InstallUnpackFile(team, dir)} {TextTable.InstallUnpackFirst}",
        };
    }

    /// <summary>What to say of a download without a version that can be used. Why each was left out stands in details.txt already.</summary>
    internal static RefusalException NoVersion(Converter c) =>
        new("DOWNLOAD", c.OnlyMissing switch { 0 => TextTable.StopNoVersion, 1 => TextTable.StopMissingBeltFile(TextTable.FileDetails), _ => TextTable.StopMissingBeltFiles(TextTable.FileDetails) }, $"no version of the belt can be used, reasons above: {c.Skipped.Count}", TextTable.ConvertNothing);

    Plan? Choose(Converter c, string folder, Patcher p, Patcher.Found found, Given[] given)
    {
        if (c.Made.Count > 0) Notes([TextTable.VersionMade(string.Join(", ", c.Made))]);
        if (c.Unassigned.Count > 0) Notes([TextTable.VersionUnassigned(string.Join(", ", c.Unassigned.Distinct()))]);
        Notes(c.Skipped.Select(s => Note.Quiet(TextTable.DetailsLeftOut(s))));
        if (c.Versions.Count == 0) throw NoVersion(c);
        var v = c.Versions[0]; string shown = Path.GetFileName(folder);
        Notes(c.Menu);
        _details.AddRange(c.Versions.Select((q, i) => TextTable.DetailsVersion(i + 1, q.From, string.Join(", ", q.Models.Concat(q.Skeletons).Concat(q.Holsters).Select(p => p.Name)))));
        if (c.Versions.Count > 1)
        {
            Point(); Head(TextTable.VersionList(c.Versions.Count));
            if (c.Versions.Any(q => q.Pick is not null)) Para(TextTable.VersionMenu);
            var (groups, common) = Words.Versions(c.Versions);
            foreach (var (head, rows) in groups) { if (head != "") Para(head); window.Rows(rows, true); }
            if (common.Count > 0) Para(TextTable.VersionCommon(string.Join(", ", common)));
            if (c.Skipped.Count > 0) Notes([TextTable.VersionMissing(TextTable.FileDetails)]);
            _point |= groups.Any(g => g.Rows.Any(r => r[^1].Contains(TextTable.FileDetails)));
            if (!int.TryParse(Ask(TextTable.VersionAsk), out int k) || k < 1 || k > c.Versions.Count) return null;
            v = c.Versions[k - 1]; shown = TextTable.VersionOf(shown, k);
        }
        c.Use(v); Notes(v.Notes);
        if (c.Needs(v.Models.Concat(v.Skeletons).Concat(v.Holsters)).Where(f => f.Installed is not null).Select(f => f.Name).ToList() is { Count: > 0 } there) Notes([TextTable.NoteInstalled(there.Count, TextTable.FileDetails), Note.Quiet(TextTable.DetailsInstalled(string.Join(", ", there)))]);
        // what can be seen on the belt, and the pistol's place; the skeleton parts that pouches hang from always come along, also when one of them is the pistol's too
        var parts = v.Models.Where(p => !p.Support).Concat(v.Holster is { } h && !v.HolsterHolds ? [h] : []).ToList(); var without = new HashSet<Part>(); var words = Words.Of(v.Models.Where(p => !p.Support).Select(p => p.Name));
        // the belt's own name, where its files say one: the download's folder is often called "mods"
        // (and the version's own where the list of versions shows one: two of them often have files of the same names)
        var (called, itself) = Words.Belt(words.Keys); shown = Words.Of(c.Versions, v, called) ?? called ?? shown; string slotName = shown; if (v.Pick is { Length: > 0 } pick) shown = v.Every ? TextTable.VersionPickedEvery(shown, pick) : TextTable.VersionPicked(shown, pick);
        Point(); Head(TextTable.PartList);
        window.Rows([.. parts.Select((p, i) => p == v.Holster ? new[] { $"{i + 1}".PadLeft($"{parts.Count}".Length), TextTable.PartPistol, TextTable.PartHolster } : [$"{i + 1}".PadLeft($"{parts.Count}".Length), words[p.Name], p.File is null ? TextTable.PartGame : ""])], true);
        _details.Add(TextTable.DetailsParts(string.Join(", ", parts.Select(p => p == v.Holster ? And(v.Holsters.Select(q => q.Name)) : p.Name))));
        if (Ask(TextTable.PartAsk) is { Length: > 0 } leave)
            foreach (var s in Regex.Split(leave, @"[\s,;]+").Where(s => s.Length > 0))
                if (int.TryParse(s, out int k) && k >= 1 && k <= parts.Count) without.Add(parts[k - 1]); else { Say(TextTable.PartWrong(s), Tone.Warning); return null; }
        // what is left to be seen; parts of the game's own alone aren't this belt mod any more
        var seen = parts.Where(p => p != v.Holster && !without.Contains(p)).ToList();
        if (without.Count > 0 && seen.All(p => p.File is null)) throw new RefusalException("DOWNLOAD", TextTable.StopNoParts, after: TextTable.ConvertNothing);
        var belt = parts.Where(p => itself.Contains(p.Name)).ToList();
        if (belt.Count > 0 && belt.All(without.Contains))
        {
            Say(TextTable.PartBelt, Tone.Warning);
            if (!Yes(TextTable.PartBeltAsk)) return null;
        }
        var holster = v.Holster is { } x && !without.Contains(x);
        if (!holster && found.StandIn == 0) Say(TextTable.HolsterNone, Tone.Warning); else Say(!holster ? TextTable.HolsterThigh : v.HolsterHolds ? $"{TextTable.HolsterOwn} {TextTable.HolsterHolds}" : TextTable.HolsterOwn); if (holster && !(v.WholeHolster && found.OneHolster)) Say(TextTable.HolsterMay, Tone.Warning);

        // every slot has EDIT COLOR: whether it does something is the belt's own matter
        var files = c.Needs(v.Models.Concat(v.Skeletons).Where(p => !without.Contains(p)).Concat(holster ? v.Holsters : []));
        var (own, vest) = c.Colour(seen); bool recolour = false; var full = found.Slots.Where(s => s.Value is not null).Select(s => s.Key).Concat(given.Select(g => g.Slot)).ToHashSet();
        Notes(c.Others(files));
        // said only of the parts it is true for, by their materials; and once something is left out, what stays isn't "this belt" any more
        var mine = seen.Where(p => p.File is not null).ToList(); var whose = mine.Where(p => c.Colour([p]) is var (o, v1) && (own ? o : !vest || v1)).ToList(); if (whose.Count == 0) whose = mine;
        var shorter = Words.Shorter([.. parts.Where(p => p != v.Holster && p.File is not null).Select(p => words[p.Name])]);
        string on = About([.. whose.Select(p => shorter(words[p.Name]))], mine.Count, without.Count > 0);
        if (own) Para(TextTable.ColourOwn(on));
        else if (!vest) Para(TextTable.ColourFixed(on));
        else
        {
            Para(TextTable.ColourVest(on), Tone.Question);
            own = recolour = Yes(TextTable.ColourAsk);
        }
        if (own && !holster) Say(TextTable.HolsterCamo);
        // the first free slot there is, else the first one that can be added
        if (full.Count > 0) Para(TextTable.SlotTaken(Listed(full)));
        var free = Enumerable.Range(1, Recipe.MostSlots).Where(n => !full.Contains(n)).ToList(); int slot = free.FirstOrDefault(found.Slots.ContainsKey, free.FirstOrDefault());
        for (int tries = 0; ; tries++)
        {
            var a = Ask(SlotQuestion(slot, found.Slots.ContainsKey(slot)));
            if (a is null || a == "" && slot == 0) return null;
            if (a == "") break;
            if (Number(a, out int typed)) { slot = typed; break; }
            Say(TextTable.AddTypeNumber(TextTable.WordTo(1, Recipe.MostSlots)), Tone.Warning);
            if (tries == 2) return null;
        }
        if (full.Contains(slot) && !Yes(TextTable.SlotReplace($"{slot:D2}"))) return null;
        // asked with the slot, done once everything is answered
        int[]? add = found.State == State.Intact && found.Slots.ContainsKey(slot) ? null : [slot, .. found.State == State.Gone && found.Earlier is null ? Enumerable.Range(1, Recipe.UsualSlots) : []];
        if (add is not null)
        {
            var (what, ask) = found.State == State.Gone ? (TextTable.NeedBelts, TextTable.NeedAddAll) : found.State != State.Partial ? (TextTable.NeedSlot($"{slot:D2}"), TextTable.NeedAddOne)
                : found.Older ? (TextTable.NeedOlder, TextTable.NeedUpdate) : (TextTable.NeedPart, TextTable.NeedRepair);
            Say(what, Tone.Warning); if (!Yes(ask)) return null;
        }
        var named = p.Names.GetValueOrDefault(slot); string? newName = Named(slot, named, slotName, add is not null, [.. p.Names.Where(n => n.Key != slot).Select(n => n.Value)]); if (newName == "") return null;
        if (newName == (named ?? Recipe.Slots[slot - 1].Text)) newName = null;
        _details.Add(TextTable.DetailsChosen(shown, Recipe.Slots[slot - 1].Text, string.Join(", ", without.Select(p => p.Name)), own && !recolour, vest));
        // before anything is written: what this version may not share with another one gets numbers of the slot's own, or the player hears that it can't
        Say(TextTable.ConvertComparing);
        string game = p.Game; var b = Recipe.Slots[slot - 1]; string usual = Path.Combine(game, Unpacked.Name);
        (files, var ids, bool unplaced) = c.OwnOrUnplaced(files, b, recolour, [.. given.Where(g => g.Slot != slot).Select(g => g.Folder)], _root ?? (IsUnpacked(usual) ? usual : null)); if (unplaced) Notes([TextTable.NoteNoPlace]); if (c.NumberKept) _details.Add(TextTable.DetailsNumberKept);
        var table = c.Table(b, v, without, ids, found.StandIn);

        string into = Path.Combine(Path.GetDirectoryName(folder) ?? folder, $"{string.Join('-', shown.Split(Path.GetInvalidFileNameChars()))} - {b.Text}");
        // made for this slot before: the old folder stays as it is
        string first = into; for (int i = 2; Path.Exists(into); i++) into = $"{first} ({i})";
        bool offer = !Inside(game, into) && !Inside(folder, into);
        if (Ask($"{TextTable.OutputAsk} {(offer ? TextTable.OutputEnter(into) : TextTable.OutputPaste)}")?.Trim('"') is not { } t || t.Length == 0 && !offer) return null;
        if (t.Length > 0) into = Path.IsPathFullyQualified(t) ? Path.GetFullPath(t) : throw new RefusalException("OUTPUT", TextTable.StopNotWholePath(t), after: TextTable.ConvertNothing);
        foreach (var (no, wrong) in new[] { (folder, TextTable.StopInDownload), (game, TextTable.StopInGame) })
            if (Inside(no, into)) throw new RefusalException("OUTPUT", wrong, after: TextTable.ConvertNothing);
        if (Directory.Exists(into) ? Directory.EnumerateFileSystemEntries(into).Any() : File.Exists(into)) throw new RefusalException("OUTPUT", TextTable.StopNotEmpty(into), after: TextTable.ConvertNothing);
        // tried now: making a slot first can take minutes
        Hide(into, TextTable.DetailsPathDownload);
        try
        {
            var made = new List<string>(); for (var d = into; d is not null && !Directory.Exists(d); d = Path.GetDirectoryName(d)) made.Add(d);
            Directory.CreateDirectory(into); foreach (var d in made) Directory.Delete(d);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { throw new RefusalException("OUTPUT", TextTable.StopNoNewFolder(into), ex.Message, TextTable.ConvertNothing); }
        return new(b, table, files, shown, into, own ? TextTable.ColourOwn(on) : vest ? TextTable.ColourKeptVest(on) : TextTable.ColourKeptFixed, add, newName, v);
    }

    // ================= the game folder =================

    static string? Given(string s)
    {
        s = s.Trim().Trim('"');
        if (s.Length == 0) return null;
        try { s = Path.GetFullPath(s); } catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
        if (File.Exists(s)) s = Path.GetDirectoryName(s)!;
        return Patcher.IsGame(s) ? s : null;
    }

    string Find()
    {
        var found = stores().Append(AppContext.BaseDirectory).Select(Given).OfType<string>().Select(f => f.TrimEnd('\\', '/')).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (found.Count == 1) return found[0];
        Para(found.Count == 0 ? TextTable.FindNone : TextTable.FindSeveral);
        window.Gap(); foreach (var f in found) window.Path("  " + f);
        for (int i = 0; i < 3; i++)
        {
            if (Ask(TextTable.FindAsk) is not { } line) break;
            if (Given(line) is { } g) return g;
            Say(TextTable.FindWrong, Tone.Warning);
        }
        throw new RefusalException("FOLDER", TextTable.StopNoGame, after: TextTable.StopNothing);
    }
}

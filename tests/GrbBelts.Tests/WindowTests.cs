using GrbBelts;
using Xunit;

namespace GrbBelts.Tests;

/// <summary>What the window looks like: the room between its parts, lines broken between words, lists in columns, and the words for a download's parts.</summary>
public sealed class WindowTests
{
    static string Printed(Action<Window> say, int width = 0, string typed = "")
    { var o = new StringWriter { NewLine = "\n" }; var w = new Window(new StringReader(typed), o); if (width > 0) w.Width = () => width; say(w); return o.ToString(); }

    [Theory]
    [InlineData("one two three four", 9, 0, "one two|three|four")]
    [InlineData("  1. one two three", 11, 5, "  1. one|     two|     three")]
    [InlineData("a word-that-is-too-long b", 8, 0, "a|word-that-is-too-long|b")]
    [InlineData("exactly ten", 11, 0, "exactly ten")]
    [InlineData("under half the width only", 10, 8, "under half|    the|    width|    only")]
    [InlineData("  indented and nothing fits", 4, 2, "  indented|  and|  nothing|  fits")]
    [InlineData("two  spaces  stay in a line", 13, 0, "two  spaces|stay in|a line")]
    [InlineData("start again and choose 3.", 24, 0, "start again and|choose 3.")]
    [InlineData("It is in D\\My\u00A0Games\\Breakpoint. Look there.", 24, 0, "It is in|D\\My\u00A0Games\\Breakpoint.|Look there.")]
    public void Lines_are_broken_between_words(string s, int width, int under, string want) => Assert.Equal(want.Split('|'), Window.Lines(s, width, under));

    [Fact]
    public void Every_line_fits_and_no_word_is_lost()
    {
        string s = "  1      " + string.Join(' ', Enumerable.Range(0, 60).Select(i => new string((char)('a' + i % 26), 1 + i * 7 % 11)));
        for (int width = 30; width < 130; width++) { var l = Window.Lines(s, width, 9); Assert.All(l, x => Assert.InRange(x.Length, 1, width)); Assert.All(l.Skip(1), x => Assert.StartsWith("         ", x)); Assert.Equal(s.Split(' ', StringSplitOptions.RemoveEmptyEntries), l.SelectMany(x => x.Split(' ', StringSplitOptions.RemoveEmptyEntries))); }
        Assert.Equal([s], Window.Lines(s, 0, 9));
    }

    [Fact]
    public void A_path_in_a_sentence_stays_whole_and_has_its_usual_spaces() =>
        Assert.Equal("There's no folder\n'D\\My own\\belt mod'. Check\nthe path and try again.\n", Printed(w => w.Say(TextTable.StopNoFolder(@"D\My own\belt mod")), 26));

    [Fact]
    public void The_readme_has_the_game_closed_and_not_the_tool_that_repacks() =>
        // (it may be open: this program only needs the two forges free while it changes them, and says so when they aren't)
        Assert.DoesNotMatch($"[Cc]lose [^.]*{TextTable.Tool}", File.ReadAllText(Temp.Readme()));

    [Fact]
    public void Where_a_file_is_in_use_the_tool_that_repacks_has_to_finish_first()
    {
        // closed in the middle of a repack, it could leave a half-written forge
        string busy = TextTable.StopBusy("a.forge"), wait = $"If {TextTable.Tool} is unpacking or repacking, let it finish"; Assert.All(new[] { busy, TextTable.StopBusyChanged("a.forge"), TextTable.StopDisk, TextTable.StopFolderWrite }, s => Assert.Contains(wait, s));
        Assert.All(new[] { TextTable.StopBusyChanged("a.forge"), TextTable.StopDisk, TextTable.StopFolderWrite }, s => Assert.DoesNotMatch($"[Cc]lose [^.]*{TextTable.Tool}", s)); Assert.EndsWith($"If you get this message again, close {TextTable.Tool} too, but not while it's unpacking or repacking.", busy);
    }

    [Fact]
    public void A_name_from_a_mod_cant_break_a_line_or_colour_the_window() =>
        Assert.Equal("The mod 'a  b [2J c d' is gone from x\u200Cy\u200D.\n", Printed(w => w.Say("The mod 'a\r\nb\u001b[2J\u202Ec\bd' is gone from x\u200Cy\u200D.")));

    [Fact]
    public void There_is_room_around_a_question_and_between_the_answers()
    {
        string s = Printed(w => { w.Say("Some text."); w.Options([("1", "Yes, all of them"), ("Enter", "No")]); Assert.Equal("1", w.Ask("Your choice:")); w.Gap(); w.Say("Then."); w.Gap(2); w.Gap(); w.Say("End."); Assert.Null(w.Ask("More?")); }, typed: "1\n");
        Assert.Equal("Some text.\n\n  1      Yes, all of them\n\n  Enter  No\n\nYour choice:" + "\n  > \nThen.\n\n\nEnd.\n\nMore?\n  > \n", s);
    }

    [Fact]
    public void A_list_stands_in_columns_and_goes_on_under_its_last_one()
    {
        Assert.Equal("  a.forge          158 MB now   161 MB after\n  longer.forge     1.1 GB now   1.1 GB after\n", Printed(w => w.Rows([["a.forge", "158 MB now", "161 MB after"], ["longer.forge  ", "1.1 GB now", "1.1 GB after"]])));
        Assert.Equal("  Slot 05:   Some files are\n             missing.\n\n  Slot 11:   Fine.\n", Printed(w => w.Rows([["Slot 05:", "Some files are missing."], ["Slot 11:", "Fine."]], true), 28));
        // an empty column takes no room, and nothing hangs behind the last word
        Assert.Equal("  1   belt\n\n  2   pistol   without it\n", Printed(w => w.Rows([["1", "", "belt", ""], ["2", "", "pistol", "without it"]], true)));
        Assert.Equal(13, Printed(w => w.Rows([.. Enumerable.Range(1, 13).Select(i => new[] { $"{i}" })], true)).Count(c => c == '\n'));
    }

    [Fact]
    public void Only_warnings_questions_and_stops_have_a_colour_and_it_ends_with_them()
    {
        var o = new StringWriter { NewLine = "\n" }; var w = new Window(new StringReader("x\n"), o) { Colour = t => o.Write($"<{t}>") };
        w.Say("Plain."); w.Say("Careful.", Tone.Warning); w.Ask("What?");
        Assert.Equal("Plain.\n<Warning>Careful.\n<Plain>\n<Question>What?\n<Plain>  > \n", o.ToString());
    }

    const string B = "TP_BattleBelts_SomeBrand_WolfBelt", Gloves = B + "_FastRopeGloves", Glow = B + "_Glowstick", Dump = B + "_DumpPouch", Lanyard = B + "_Lanyard", Hold = B + "_Holster";

    [Fact]
    public void Parts_are_called_by_words_and_not_by_the_names_of_their_files()
    {
        var w = Words.Of([B, Gloves, Dump, Hold, "TP_Glasses_Aviator_LOD0", "TP_Holster_Some_Platform", "TP_NA_Some_SidePouches", "part07", "HelmetXPBelt_Map"]);
        Assert.Equal(["wolf belt", "fast rope gloves", "dump pouch", "holster", "aviator glasses", "some platform holster", "some side pouches", "part07", "helmet xp belt"], w.Values);
        // two that would be called the same are told apart; a name that is only a tag stays; a base of one word isn't cut off
        Assert.Equal(["some belt", "some belt (2)", "tp", "belt", "belt black"], Words.Of(["TP_Some_Belt", "FTP_Some_Belt", "TP", "Belt", "Belt_Black"]).Values);
        Assert.Equal(["belt v6", "open pouch"], Words.Of(["TP_Some_Wolf_belt_V6", "TP_Some_Wolf_belt_V6_OpenPouch"]).Values);
        // no part has only the belt's name: they are called by what stands behind it all the same
        Assert.Equal(["belt band", "belt band legacy", "belt loop holster", "dump pouch", "radio"], Words.Of([B + "_Belt_Band", B + "_Belt_Band_Legacy", B + "_Holster_BeltLoop", Dump, "TP_Radio"]).Values);
    }

    [Fact]
    public void A_belt_has_its_own_name_and_the_part_that_is_the_belt_is_known()
    {
        // named after its parts: the longest beginning they share, up to the word that says belt
        static string Said(params string[] parts) { var (name, itself) = Words.Belt(parts); return $"{name}: {string.Join(" and ", itself)}"; }
        Assert.Equal($"Some Brand Wolf Belt: {B}", Said(Dump, B, Gloves, "TP_Holster_Some_Platform")); Assert.Equal($"Some Brand Wolf Belt: {B}", Said(B));
        foreach (var with in new[] { "TP_Some_Wolf_belt_V6_OpenPouch", "TP_Radio" }) Assert.Equal("Some Wolf belt: TP_Some_Wolf_belt_V6", Said("TP_Some_Wolf_belt_V6", with));
        Assert.Equal("Belt: Belt_Black", Said("Belt_Black", "Belt_Black_Pouch")); Assert.Equal("Wolf Belt: ", Said("TP_WolfBelt_Pouch", "TP_Radio"));
        // the belt says so again behind the name, in one part or two; a holster's loop for the belt isn't it
        Assert.Equal("Night Belt: TP_NightBelt_BeltOnly", Said("TP_NightBelt_Pouches", "TP_NightBelt_BeltOnly", "TP_NightBelt_Radio"));
        Assert.Equal("Night Belt: TP_NightBelt_Belt_Band and TP_NightBelt_Belt_Band_Old", Said("TP_NightBelt_Holster_BeltLoop", "TP_NightBelt_Belt_Band", "TP_NightBelt_Belt_Band_Old", "TP_NightBelt_Pouch"));
        // no part is called one: the download's folder names it, and nobody is asked about the belt itself
        Assert.Equal(": ", Said("TP_Radio", "TP_Holster_Some_Platform")); Assert.Equal(": ", Said());
    }

    [Fact]
    public void A_version_is_called_by_its_own_folder_where_the_list_shows_one()
    {
        static string?[] Called(string? belt, params string[] folders) { var l = folders.Select(f => V(f, true, B)).ToList(); return [.. l.Select(v => Words.Of(l, v, belt))]; }
        // two belts whose files have the same names; folders that don't speak of a belt; what all have in front is left out
        Assert.Equal(["Wolf Belt", "Wolf x Fox Belt"], Called("Wolf Belt", "Wolf Belt", "Wolf x Fox Belt")); Assert.Equal(["Wolf Belt With pouch", "Wolf Belt Plain"], Called("Wolf Belt", @"Mod\With pouch", @"Mod\Plain")); Assert.Equal(["black", "green"], Called(null, "black", "green"));
        Assert.Equal(["Wolf Belt A X", "Wolf Belt B X"], Called("Wolf Belt", @"A\X", @"B\X"));
        // one folder for all, or none: the folders don't tell them apart
        Assert.Equal([null, null], Called("Wolf Belt", "Wolf x Fox Belt", "Wolf x Fox Belt")); Assert.Equal([null], Called("Wolf Belt", "Other Belt")); Assert.Equal([null, "Wolf Belt Black"], Called("Wolf Belt", "", "Black"));
    }

    [Fact]
    public void A_sentence_about_the_colour_names_what_it_is_true_for()
    {
        Assert.Equal("this belt", App.About(["belt", "pouch"], 2, false)); Assert.Equal("the fanny pack", App.About(["fanny pack"], 1, true)); Assert.Equal("the pouch", App.About(["pouch"], 2, false)); Assert.Equal("the a, the b and the c".Replace("the a, the b", "the a and the b"), App.About(["a", "b", "c"], 5, true));
        string[] many = [.. Enumerable.Range(0, 40).Select(i => $"p{i}")]; Assert.Equal("most of the parts", App.About(many, 46, false)); Assert.Equal("some of the parts", App.About(many, 90, false)); Assert.Equal("all the parts you keep", App.About(many, 40, true)); Assert.Equal("this belt", App.About(many, 40, false));
    }

    [Fact]
    public void A_sentence_about_parts_leaves_out_what_all_their_names_begin_with()
    {
        static string[] Short(params string[] w) { var shorter = Words.Shorter(w); return [.. w.Select(shorter)]; }
        Assert.Equal(["belt", "fanny pack"], Short("fox belt", "fox fanny pack")); Assert.Equal(["wolf belt", "dump pouch"], Short("wolf belt", "dump pouch")); Assert.Equal(["fox belt"], Short("fox belt")); Assert.Equal(["fox", "fox belt"], Short("fox", "fox belt"));
    }

    [Fact]
    public void A_slots_name_fits_and_can_be_written_in_the_game()
    {
        Assert.Equal("Wolf Belt", Words.ForSlot("Wolf Belt", 0)); Assert.Equal("Wolf Belt (v2)", Words.ForSlot(" Wolf  Belt™ (v2) ", 0)); Assert.Null(Words.ForSlot("狼", 0)); Assert.Null(Words.ForSlot("Belt Basic", 0));
        string cut = Words.ForSlot("Some Brand Very Long Wolf Belt With Everything On It", 0)!; Assert.Equal("Some Brand Very Long Wolf Belt", cut); Assert.Equal(Recipe.LongestName, Words.ForSlot(new string('x', 50), 0)!.Length);
        // two versions of one belt: the second name is told from the first
        Assert.Equal("Wolf Belt 2", Words.ForSlot("Wolf Belt", 0, "Wolf Belt")); Assert.Equal("Wolf Belt 3", Words.ForSlot("Wolf Belt", 0, "Wolf Belt", "Wolf Belt 2")); Assert.InRange(Words.ForSlot(cut + " Too", 0, cut)!.Length, 5, Recipe.LongestName);
        Assert.True(Recipe.Nameable("Wolf: 2/3, 100%")); foreach (var no in new[] { "", " x", "x ", new string('x', 33), "a\tb", "Größe", "a<b", "Belts", "Belt slot 07", "Belt (standard)" }) Assert.False(Recipe.Nameable(no), no);
    }

    [Fact]
    public void A_line_players_paste_has_no_sign_that_a_chat_changes_and_deletes_what_the_list_names()
    {
        // the line in the program has no sign that a chat eats; the readme has no $_
        Assert.DoesNotContain(TextTable.CopyDeleteLine, "_*~`".Contains); Assert.DoesNotContain("$_", File.ReadAllText(Temp.Readme()));
        // run as a player would, by the PowerShell that every Windows has
        using var t = new Temp(); string[] gone = [t["1_-_a b [1].data"], t["2_-_Größe's.data"]]; string stays = t["3.data"]; foreach (var f in gone.Append(stays)) File.WriteAllText(f, "x"); File.WriteAllLines(t[TextTable.FileDelete], gone);
        var start = new System.Diagnostics.ProcessStartInfo("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command", TextTable.CopyDeleteLine]) { WorkingDirectory = t.Dir, CreateNoWindow = true, UseShellExecute = false };
        using var run = System.Diagnostics.Process.Start(start)!; run.WaitForExit(); Assert.Equal(0, run.ExitCode); Assert.All(gone, f => Assert.False(File.Exists(f), f)); Assert.True(File.Exists(stays));
    }

    static Version V(string folder, bool own, params string[] models) => new("from", folder, [.. models.Select((n, i) => new Part((ulong)i + 1, n, null))], [new Part(90, "Player_SomePouch_Addon", null)], own ? [new Part(99, "SomeHolster_SKL", null)] : [], own, []);
    static string Rows(IEnumerable<string[]> rows) => string.Join("\n", rows.Select(r => string.Join("|", r)));

    [Fact]
    public void Versions_are_told_apart_by_what_differs_and_nothing_else()
    {
        const string A = "TP_Holster_Some_Platform", C = "TP_Holster_Other"; const string In = @"Some Belt\Main Files";
        var (groups, common) = Words.Versions([V(In, true, B, Gloves, Glow, Lanyard, Hold), V(In, false, B, Gloves, Dump, Glow, Lanyard, A, C), V(In, false, B, Dump, Glow, Lanyard, A, C), V(In, true, B, Gloves, Dump, Glow, Lanyard, Hold),
            V(In, true, B, Gloves, Dump, Lanyard, Hold), V(In, false, B, Gloves, Glow, Lanyard, A, C), V(In, true, B, Dump, Glow, Lanyard, Hold), V(In, false, B, Lanyard, A, C)]);
        var one = Assert.Single(groups); Assert.Equal(TextTable.VersionFolder(In), one.Head); Assert.Equal(["wolf belt", "lanyard"], common);
        Assert.Equal("""
            1||own holster|fast rope gloves, glowstick
            2||pistol at the thigh|fast rope gloves, glowstick, dump pouch
            3||pistol at the thigh|glowstick, dump pouch
            4||own holster|fast rope gloves, glowstick, dump pouch
            5||own holster|fast rope gloves, dump pouch
            6||pistol at the thigh|fast rope gloves, glowstick
            7||own holster|glowstick, dump pouch
            8||pistol at the thigh|nothing else
            """.Replace("\r", ""), Rows(one.Rows));
        Assert.DoesNotContain(groups.SelectMany(g => g.Rows).SelectMany(r => r).Concat(common), s => s.Contains('_') || s.Contains("TP"));
    }

    [Fact]
    public void A_folder_is_named_once_and_only_where_it_tells_versions_apart_or_holds_them()
    {
        // each version in a folder of its own: the folder is what tells them apart, without what all have in front
        var (g, common) = Words.Versions([V(@"Mod\black", true, B), V(@"Mod\green", true, B)]);
        Assert.Equal("1|black||\n2|green||", Rows(Assert.Single(g).Rows)); Assert.Equal("", g[0].Head); Assert.Equal(["some brand wolf belt", TextTable.VersionAllHolster], common);
        // several in one of the folders: under its name
        (g, common) = Words.Versions([V("black", true, B, Dump), V("black", true, B), V("green", true, B), V("green", true, B)]);
        Assert.Equal(["In the folder black:", "In the folder green:"], g.Select(x => x.Head)); Assert.Equal("1|||dump pouch\n2|||nothing else", Rows(g[0].Rows)); Assert.Equal("3|||nothing else\n4|||the same parts as 3, from other files (see details.txt)", Rows(g[1].Rows));
        // some beside that folder: not under its name
        Assert.Equal(["In the folder Black:", "Not in a folder:"], Words.Versions([V("Black", true, B, Dump), V("Black", true, B), V("", true, B, Dump), V("", true, B)]).Groups.Select(x => x.Head));
        // nothing at all to tell them apart by
        Assert.Equal("1|||nothing else\n2|||the same parts as 1, from other files (see details.txt)", Rows(Words.Versions([V("", false, B), V("", false, B)]).Groups.Single().Rows));
        // ten and more: the numbers end in one column
        Assert.Equal([" 1", " 2", "10"], Words.Versions([.. Enumerable.Range(0, 10).Select(i => V("", false, B, $"Pouch{(char)('A' + i)}"))]).Groups.Single().Rows.Select(r => r[0]).Where(n => n is " 1" or " 2" or "10"));
    }

    static Version With(string folder, string holster, string[] models, params string[] skeletons) => new("from", folder, [.. models.Select((n, i) => new Part((ulong)i + 1, n, null))], [.. skeletons.Select((n, i) => new Part((ulong)i + 90, n, null))], [new Part(99, holster, null)], true, []);

    [Fact]
    public void A_part_that_goes_with_the_pistols_place_is_named_unless_it_is_the_holster()
    {
        var (g, common) = Words.Versions([V("", true, B, Gloves, Dump, Hold), V("", false, B, "TP_Radio")]);
        Assert.Equal("1||own holster|fast rope gloves, dump pouch\n2||pistol at the thigh|radio", Rows(g[0].Rows)); Assert.Equal(["wolf belt"], common);
        (g, _) = Words.Versions([V("", true, B, Lanyard), V("", false, B), V("", true, B, Lanyard, Gloves)]);
        Assert.Equal("1||own holster|lanyard\n2||pistol at the thigh|nothing else\n3||own holster|fast rope gloves, lanyard".Split('\n').Order(), Rows(g[0].Rows).Replace("lanyard, fast rope gloves", "fast rope gloves, lanyard").Split('\n').Order());
    }

    [Fact]
    public void Versions_that_differ_only_in_what_isnt_seen_are_told_apart()
    {
        // another holster, another skeleton part, one part less; and truly the same parts
        var g = Words.Versions([With("", "Holster_Left", [B]), With("", "Holster_Right", [B]), With("", "Holster_Left", [B], "Player_BigPouch_Addon"), With("", "Holster_Right", [B])]).Groups;
        Assert.Equal(["nothing else", "like 1, but with right holster and without left holster", "like 1, but with big pouch skeleton", TextTable.VersionSame(2, TextTable.FileDetails)], g[0].Rows.Select(r => r[^1]));
        g = Words.Versions([With("", "Holster_Left", [B], "Player_BigPouch_Addon"), With("", "Holster_Left", [B])]).Groups; Assert.Equal(["nothing else", "like 1, but without big pouch skeleton"], g[0].Rows.Select(r => r[^1]));
        // one instead of the other is told from both; a holster named like the belt is called a holster
        g = Words.Versions([With("", "Hip_SKL", [B], "Player_BigPouch_Addon"), With("", "Hip_SKL", [B], "Player_SmallPouch_Addon"), With("", "Hip_SKL", [B], "Player_BigPouch_Addon", "Player_SmallPouch_Addon"), With("", B + "_SKL", [B], "Player_BigPouch_Addon")]).Groups;
        Assert.Equal(["nothing else", "like 1, but with small pouch skeleton and without big pouch skeleton", "like 1, but with small pouch skeleton", "like 1, but with some brand wolf belt holster and without hip holster"], g[0].Rows.Select(r => r[^1]));
        // one beside the folders of the others, and a part without a word in its name
        Assert.Equal("1|not in a folder||\n2|black||", Rows(Words.Versions([V("", true, B), V("black", true, B)]).Groups.Single().Rows)); Assert.Equal(["part", "part (2)", "belt"], Words.Of(["_", "", "TP_Belt"]).Values);
    }

    [Fact]
    public void No_two_versions_read_the_same_unless_they_have_the_same_parts_in_the_same_folder()
    {
        var r = new Random(7); T[] Some<T>(params T[] of) => [.. of.Where(_ => r.Next(2) == 0)];
        for (int n = 0; n < 4000; n++)
        {
            var l = Enumerable.Range(0, r.Next(2, 6)).Select(_ => (Folder: r.Next(2) == 0 ? "" : "Black", Seen: Some(Gloves, Dump, Hold), Bones: Some("Player_BigPouch_Addon", "Player_SmallPouch_Addon"), Holster: Some("Holster_Left", B + "_SKL"))).ToList();
            var (groups, common) = Words.Versions([.. l.Select(v => new Version("from", v.Folder, [.. v.Seen.Prepend(B).Select(m => new Part(1, m, null))], [.. v.Bones.Select(b => new Part(2, b, null))], [.. v.Holster.Select(h => new Part(3, h, null))], true, []))]);
            string Is(int i) => $"{l[i].Folder}|{string.Join(',', l[i].Seen)}|{string.Join(',', l[i].Bones)}|{string.Join(',', l[i].Holster)}";
            var rows = groups.SelectMany(g => g.Rows.Select(w => (Says: $"{g.Head}|{string.Join('|', w.Skip(1))}", At: int.Parse(w[0]) - 1))).ToList(); Assert.Equal(Enumerable.Range(0, l.Count), rows.Select(w => w.At));
            foreach (var w in rows)
            {
                var same = Enumerable.Range(1, l.Count).Where(k => w.Says.EndsWith(TextTable.VersionSame(k, TextTable.FileDetails))).ToList(); if (same.Count > 0) Assert.Equal(Is(same[0] - 1), Is(w.At));
                else Assert.DoesNotContain(rows, o => o.At != w.At && o.Says == w.Says && Is(o.At) != Is(w.At));
            }
        }
    }

    [Fact]
    public void The_steps_for_the_unpacked_folder_name_each_path_once_on_a_line_of_its_own()
    {
        const string From = @"Game\grb-belts\for it", Into = @"Game\Extracted", List = From + @"\DELETE THESE FILES.txt";
        Assert.Equal(["  Copy the folder a.forge", "", $"     from   {From}", $"     into   {Into}", "", "  " + TextTable.CopyReplace], App.Steps(["a.forge"], From, Into, null));
        var both = App.Steps(["a.forge", "b.forge"], From, Into, List); Assert.Equal("  1. Copy the folders a.forge and b.forge", both[0]); Assert.Equal("  2. " + TextTable.CopyDeleteToo(TextTable.FileDelete), both[^1]); Assert.Single(both, s => s.EndsWith(Into));
        Assert.Equal(["  " + TextTable.CopyDelete, "", $"     folder   {Into}", $"     list     {List}"], App.Steps([], From, Into, List));
    }

    [Fact]
    public void Only_the_game_that_runs_from_the_folder_is_in_the_way()
    {
        using var t = new Temp(); string real = Directory.CreateDirectory(t["real"]).FullName, copy = Directory.CreateDirectory(t["copy"]).FullName, exe = Path.Combine(real, "GRB.exe"); File.WriteAllText(exe, "x");
        Assert.True(Running.In(exe, real)); Assert.True(Running.In(exe, real.ToUpperInvariant() + "\\")); Assert.True(Running.In("GRB.exe", copy));     // (Windows didn't tell its folder)
        Assert.False(Running.In(exe, copy)); File.WriteAllText(Path.Combine(copy, "GRB.exe"), "x"); Assert.False(Running.In(exe, copy));
        // the same folder under another name
        string other = t["other"]; Temp.Link("/J", other, real);
        Assert.True(Running.In(exe, other)); Assert.True(Running.In(Path.Combine(other, "GRB.exe"), real)); Directory.Delete(other);
        // through the program: a game from elsewhere doesn't stop it, the one from this folder does
        foreach (var n in new[] { Patcher.P01, Patcher.R01, Patcher.DataPc }) File.WriteAllText(Path.Combine(copy, n), "x");
        string Said(string running) { var o = new StringWriter(); new App(new StringReader("\n"), o, () => [running], () => []).Run([copy, "add"]); return o.ToString(); }
        Assert.Contains("(code OODLE)", Said(exe)); Assert.Contains("(code RUNNING)", Said(Path.Combine(copy, "GRB.exe")));
    }

    [Fact]
    public void Where_the_programs_folder_is_a_link_nothing_is_written_or_deleted_through_it()
    {
        using var t = new Temp(); string game = Directory.CreateDirectory(t["game"]).FullName, far = Directory.CreateDirectory(t["far"]).FullName; foreach (var n in new[] { "GRB.exe", Patcher.P01, Patcher.R01, Patcher.DataPc }) File.WriteAllText(Path.Combine(game, n), "x");
        string[] there = ["a.new", "b.undo", "details.txt", "write.test"]; foreach (var n in there) File.WriteAllText(Path.Combine(far, n), "mine"); Temp.Link("/J", new Store(game).Folder, far);
        foreach (var run in new[] { "check", "add" }) { var o = new StringWriter(); new App(new StringReader("\n"), o, () => [], () => []).Run([game, run]); Assert.Contains("(code LINK)", o.ToString()); Assert.Contains(TextTable.StopLinkFolder(Store.FolderName), o.ToString()); }
        Assert.Equal(there, Directory.EnumerateFiles(far).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal)); Assert.All(there, n => Assert.Equal("mine", File.ReadAllText(Path.Combine(far, n))));
    }
}

using GrbBelts;
using GrbBelts.Formats;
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
    public void Whoever_has_added_slots_reads_that_they_are_empty_and_that_no_belt_moves_into_them()
    {
        static string Said(int[] have, int[] empty) { var o = new StringWriter { NewLine = "\n" }; var a = new App(new StringReader(""), o, () => [], () => []); a.Added(have); a.Expect(empty); return o.ToString(); }
        int[] all = [.. Enumerable.Range(1, 12)]; string s = Said(all, all);
        // where the belts are: one line each, because players have looked for them in LOADOUT
        Assert.StartsWith("DONE. The belt slots are in your game.\nTo see them, open CUSTOMIZE in the game, then GEAR SKINS. Belts is the last category, in the second row.\nBelts isn't in LOADOUT.\n\n  Belt (standard) ", s.TrimStart('\n'));
        Assert.Contains("\n\n\nBelt slot 01 to 12 are empty. They only show the game's Basic belt until you put a belt mod in them with choice 3.\n\nDo you want to put a belt mod in a slot? Start this program again and choose 3 in the menu.\nYou need the download of the belt mod. Do this for each belt mod.\n\nDo you already have belts on other items, for example on an eye colour? They stay there.\nDo you want one of them in a slot? Then you need the download of that belt mod too.\n", s);
        Assert.DoesNotContain(TextTable.AddDonePut.Split('\n')[0], Said(all, [])); Assert.Contains(TextTable.AddDoneOthers, Said(all, []));
        Assert.Contains("Belt Basic, Belt Raid   the game's belts with EDIT COLOR. They're ready to use.\n", s);
        // a slot with a belt mod isn't empty
        Assert.Contains("Belt slot 02 to 12 are empty.", Said(all, all[1..])); Assert.Contains("\n\nBelt slot 07 is empty. It only shows the game's Basic belt until you put a belt mod in it with choice 3.\n", Said(all, [7])); Assert.DoesNotContain("empty", Said(all, [])); Assert.DoesNotContain("empty", Said([], []));
        var slots = new SortedDictionary<int, Content> { [1] = new(new DatafileRecord { Id = 1, Type = 2, Bytes = [] }), [2] = new(), [5] = new(Item: new DatafileRecord { Id = 1, Type = 2, Bytes = [] }), [6] = new() };
        Assert.Equal([2, 5, 6], Patcher.Without(slots, [], [])); Assert.Equal([2, 5, 6], Patcher.Without(slots, [1, 2, 5, 6], []));
        // one whose belt mod is gone gets it back by a repack or another install, which is said below, and not with choice 3. With more slots only the new ones are meant: whether an older one
        // had a belt mod once isn't known any more after a repair
        Assert.Equal([5, 6], Patcher.Without(slots, [1, 2, 5, 6], [1, 2])); Assert.Equal([5, 6], Patcher.Without(slots, [], [2])); Assert.Equal([6], Patcher.Without(slots, [1, 2, 5], []));
        // choice 3 adds slots 01 to 12 in a game without any, and says it of the others
        string Three(int[] empty, int but) { var o = new StringWriter { NewLine = "\n" }; new App(new StringReader(""), o, () => [], () => []).EmptySlots(empty, but); return o.ToString(); }
        Assert.StartsWith("Belt slot 02 to 12 are empty. They only show", Three(all, 1).TrimStart('\n')); Assert.Equal("", Three([7], 7));
        Assert.StartsWith($"GRB BELTS {Patcher.Version}", File.ReadAllText(Temp.Readme()));
        // the quick start says the same
        string quick = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(Temp.Readme()).Split("WHAT YOU GET")[0], @"\s+", " ");
        foreach (var part in new[] { "New belt slots are empty. To put a belt mod in a slot, choose 3 in the menu. Until then, the slot only shows the game's Basic belt.", "Do you already have belts on other items, for example on an eye colour? They stay there.", "Belt Basic and Belt Raid are ready to use.",
            "Open CUSTOMIZE, then GEAR SKINS. Belts is the last category, in the second row.", "Belts isn't in LOADOUT." }) Assert.Contains(part, quick);
        Assert.Equal("Open CUSTOMIZE in the game, then GEAR SKINS. Belts is the last category, in the second row. Pick 05 Wolf Belt.", TextTable.InstallPick("05 Wolf Belt"));
    }

    [Fact]
    public void A_text_with_lines_of_its_own_keeps_them_and_a_name_in_it_cant_add_one() =>
        Assert.Equal("one\ntwo\nthree four\n", Printed(w => { w.Text("one\n two\n"); w.Say("three\nfour"); }));

    [Fact]
    public void A_path_in_a_sentence_stays_whole_and_has_its_usual_spaces() =>
        Assert.Equal("There's no folder\n'D\\My own\\belt mod'. Check\nthe path and try again.\n", Printed(w => w.Say(TextTable.StopNoFolder(@"D\My own\belt mod")), 26));

    [Fact]
    public void The_readme_has_the_game_closed_and_not_the_tool_that_repacks() =>
        // (it may be open: this program only needs the two forges free while it changes them, and says so when they aren't. Only the help on the code BUSY has more to say)
        Assert.DoesNotMatch($"[Cc]lose [^.]*{TextTable.Tool}", File.ReadAllText(Temp.Readme()).Split("IF IT STOPS OR YOU NEED HELP")[0]);

    [Fact]
    public void Where_a_file_is_in_use_the_tool_that_repacks_has_to_finish_first()
    {
        // closed in the middle of a repack, it could leave a half-written forge
        string busy = TextTable.StopBusy("a.forge"), wait = $"\nIs {TextTable.Tool} unpacking or repacking? Then wait until it has finished.\n"; Assert.All(new[] { busy, TextTable.StopBusyChanged("a.forge"), TextTable.StopMeanwhile("a.forge"), TextTable.StopDisk, TextTable.StopFolderWrite }, s => Assert.Contains(wait, s));
        Assert.DoesNotMatch($"[Cc]lose [^.]*{TextTable.Tool}", TextTable.StopBusyChanged("a.forge"));
        // it can keep a file open while it does nothing
        Assert.All(new[] { busy, TextTable.StopDisk, TextTable.StopFolderWrite, TextTable.StopCantOpen("1_-_A.data") }, s => { Assert.EndsWith($"\nDo you get this message again? Then close {TextTable.Tool}, but first wait until it has finished unpacking or repacking.", s.TrimEnd('\n')); Assert.Contains(wait, s); });
        // that nothing was changed is a line of its own below them
        var o = new StringWriter { NewLine = "\n" }; new App(new StringReader(""), o, () => [], () => []).Stopped(new RefusalException("BUSY", busy, after: TextTable.StopNothing)); Assert.EndsWith($"unpacking or repacking.\n{TextTable.StopNothing}\n(code BUSY)\n", o.ToString());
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
    public void The_steps_for_the_unpacked_folder_are_one_a_line_and_name_each_path_once_on_a_line_of_its_own()
    {
        const string From = @"Game\grb-belts\for it", Into = @"Game\Extracted", List = From + @"\DELETE THESE FILES.txt";
        string[] copy = ["  1. Open this folder in Windows File Explorer:", "     " + From, "  2. Copy these two folders: a.forge and b.forge.", "  3. Open your unpacked folder:", "     " + Into, "  4. Paste the two folders there. If Windows asks, choose Replace."];
        string[] names = ["Don't rename the folders or the files.", ""];
        Assert.Equal([.. names, .. copy], App.Steps(["a.forge", "b.forge"], From, Into, null));
        var one = App.Steps(["a.forge"], From, Into, null); Assert.Equal("  2. Copy this folder: a.forge.", one[4]); Assert.Equal("  4. Paste the folder there. If Windows asks, choose Replace.", one[7]);
        Assert.Equal([.. names, .. copy, "  5. Open this list of files:", "     " + List, "  6. Delete the files on this list from your unpacked folder."], App.Steps(["a.forge", "b.forge"], From, Into, List));
        Assert.Equal(["  1. Open this list of files:", "     " + List, "  2. Delete the files on this list. They're in your unpacked folder:", "     " + Into], App.Steps([], From, Into, List));
    }

    [Fact]
    public void The_unpacked_folders_part_says_the_warnings_first_then_the_steps_and_then_what_they_are_for()
    {
        const string From = @"Game\grb-belts\for it", Into = @"Game\Extracted", List = From + @"\DELETE THESE FILES.txt";
        string Shown(string[] folders, bool list, int files, bool lost = false, bool belt = false, bool out_ = false, App.For what = App.For.Slots, bool repack = false)
        { var o = new StringWriter(); new App(new StringReader(""), o, () => [], () => []).ShowSteps(App.Steps(folders, From, Into, list ? List : null), new Export(From, [.. Enumerable.Repeat("a", files)], list ? ["b"] : [], [], 57 << 20, []), new Pending(Into, out_, files, lost ? [3] : [], Belt: belt), what, repack); return o.ToString().Trim().ReplaceLineEndings("\n"); }
        string all = Shown(["a.forge", "b.forge"], false, 123);
        Assert.Equal(string.Join("\n", "123 files (57 MB) are ready for your unpacked folder.", "",
            "Do these steps now, before you install or change another mod. If you install or change another mod first, you can lose the changes of that mod.", string.Join("\n", App.Steps(["a.forge", "b.forge"], From, Into, null)), "",
            "The belt slots are already in your game, so you can play now. You don't have to repack.", "", "These steps make sure that when you install another mod and repack later, the belt slots stay in your game."), all);
        // a repack is what brings belt mods back: then nothing is said against it
        string lost = Shown(["a.forge"], false, 1, lost: true); Assert.EndsWith("\n\n" + TextTable.FolderStay, lost); Assert.DoesNotContain("You don't have to repack", lost); Assert.DoesNotContain("play", lost); Assert.StartsWith("One file (57 MB) is ready", lost);
        // a belt that is on its way still needs one, so "you can play now" isn't said; its slot may have a new name
        string mid = Shown(["a.forge"], false, 1, belt: true); Assert.EndsWith($"\n\n{TextTable.FolderPlayBelt}\n\n{TextTable.FolderStayBelt}", mid); Assert.DoesNotContain("play", mid);
        Assert.EndsWith("The belt slots are already in your game, so you don't have to repack for this.\n\nThese steps make sure that the belt slots and your slot's new name stay in your game at the next repack.", Shown(["a.forge"], false, 1, belt: true, what: App.For.Name));
        // a new name alone, what other mods got back, and the slots taken out
        Assert.EndsWith($"\n\n{TextTable.FolderPlayName}\n\n{TextTable.FolderStayName}", Shown(["a.forge"], false, 1, what: App.For.Name)); Assert.EndsWith($"\n\n{TextTable.FolderPlayBack}\n\n{TextTable.FolderStayBack}", Shown(["a.forge"], false, 1, what: App.For.Back));
        Assert.EndsWith("\n\nThe belt slots are already out of your game, so you can play now. You don't have to repack.\n\nThese steps make sure that when you install another mod and repack later, the belt slots don't come back.", Shown(["a.forge"], true, 5, out_: true, what: App.For.TakenOut));
        // something else took them out: nobody has warned the player of a saved outfit that still has one
        string gone = Shown(["a.forge"], true, 5, out_: true); Assert.EndsWith($"\n\n{TextTable.FolderGoneOut}\n\n{TextTable.FolderStayOut}", gone); Assert.DoesNotContain("play", gone);
        // the player may need a repack for something else: the readme sends to option 4 before one, and a mod's files may lie in a wrong folder
        foreach (string s in new[] { Shown(["a.forge"], false, 1, what: App.For.Files), Shown(["a.forge"], false, 1, repack: true) }) Assert.EndsWith($"\n\n{TextTable.FolderPlayBelt}\n\n{TextTable.FolderStayBelt}", s); Assert.DoesNotContain("have to repack", Shown(["a.forge"], true, 5, out_: true, what: App.For.TakenOut, repack: true));
        // files to delete, with some to copy or alone: then there is nothing not to rename
        Assert.Contains(TextTable.CopyDeleteHow(TextTable.FileCopy), Shown(["a.forge"], true, 5)); string only = Shown([], true, 0); Assert.StartsWith($"{TextTable.FolderReadyList}\n\n{TextTable.FolderLate}\n\n  1. Open this list of files:", only); Assert.DoesNotContain("rename", only);
    }

    [Fact]
    public void Belt_mods_that_the_steps_take_out_are_named_in_front_of_them_in_the_window_and_in_the_file()
    {
        static DatafileRecord T(int slot, string name) => new() { Id = Recipe.Slots.First(b => b.Number == slot).Table, Type = 2, Name = name, Bytes = [] };
        // only a belt mod's table that goes: not this program's own, and not one that stays
        Parts then = new() { Templates = new() { [Recipe.Team] = new() { Id = Recipe.Team, Recs = [T(7, "stays")] } } }; Assert.Equal([5, 9], Patcher.Goes(new() { [3] = new(T(3, "own")), [4] = new(), [5] = new(T(5, "mod")), [7] = new(T(7, "stays")), [9] = new(T(9, "mod")) }, then, (_, t) => t.Name == "own"));
        Assert.Equal("These steps also take the belt mod in slot 05 out of your unpacked folder.\nDo you still want this belt mod? Then make sure you have its download before you do the steps.\nAfter the steps, start GRB Belts again, choose 1 to add the belt slots, and install the belt mod again.", TextTable.FolderTakes("05", true));
        using var t = new Temp(); foreach (var n in new[] { Patcher.P01, Patcher.R01, Patcher.DataPc }) File.WriteAllText(t[n], "x"); var p = new Patcher(t.Dir, _ => { }, () => [], _ => null); var o = new StringWriter { NewLine = "\n" }; var app = new App(new StringReader(""), o, () => [], () => []);
        string named = "These steps also take the belt mods in slots 05 and 09 out of your unpacked folder.\nDo you still want these belt mods? Then make sure you have their downloads before you do the steps."; var w = new Pending(t["Extracted"], true, 1, []); string File_() => File.ReadAllText(Path.Combine(p.Store.ExportFolder, TextTable.FileCopy)).ReplaceLineEndings("\n");
        void Before(string text, string next) { int at = text.IndexOf(named, StringComparison.Ordinal); Assert.True(at >= 0 && at < text.IndexOf(next, StringComparison.Ordinal), text); Assert.Equal(at, text.LastIndexOf(named, StringComparison.Ordinal)); }
        // files to delete alone, and with some to copy
        foreach (bool copy in new[] { false, true })
        {
            if (copy) { Directory.CreateDirectory(Path.Combine(p.Store.ExportFolder, "a.forge")); File.WriteAllText(Path.Combine(p.Store.ExportFolder, "a.forge", "1"), "x"); } var x = new Export(p.Store.ExportFolder, copy ? [@"a.forge\1"] : [], ["b"], [], 9, [], 5, 9); o.GetStringBuilder().Clear();
            app.ShowSteps(app.Steps(p, x, w), x, w); Before(o.ToString(), "  1. "); Before(File_(), "\n  1. "); o.GetStringBuilder().Clear(); app.Again(null); Before(o.ToString(), "  1. ");
            // none: nothing is said, also when files before had one
            var none = x with { Takes = [] }; o.GetStringBuilder().Clear(); app.ShowSteps(app.Steps(p, none, w), none, w); app.Again(null); Assert.DoesNotContain("belt mod", o.ToString()); Assert.DoesNotContain("These steps also", File_());
        }
        // the game's own belts can't be read: that is tried once, stops nothing, and no slot is called one with a belt mod
        int tried = 0; bool unsure = false; var own = Patcher.Own(() => { tried++; throw new IOException(); }, () => unsure = true); Assert.False(own(1, T(1, "a"))); Assert.False(own(2, T(2, "b"))); Assert.True(unsure); Assert.Equal(1, tried);
        tried = 0; unsure = false; own = Patcher.Own(() => { tried++; return (slot, _) => slot == 1; }, () => unsure = true); Assert.True(own(1, T(1, "a"))); Assert.False(own(2, T(2, "b"))); Assert.False(unsure); Assert.Equal(1, tried);
        var maybe = new Export(p.Store.ExportFolder, [], ["b"], [], 9, [], 1, 2, 3) { Unsure = true }; app.Steps(p, maybe, w); Assert.Contains("\nThese steps also take out everything that's in these slots in your unpacked folder: 01 to 03.\nHave you put belt mods into these slots, and do you still want them? Then make sure you have their downloads before you do the steps.\n\n", File_()); Assert.DoesNotContain("choose 1 to add", File_());
        app.Steps(p, maybe with { Takes = [5] }, w); Assert.Contains("\nThese steps also take out everything that's in slot 05 in your unpacked folder.\nHave you put a belt mod into this slot, and do you still want it? Then make sure you have its download before you do the steps.\n\n", File_());
    }

    [Fact]
    public void Files_made_anew_come_with_their_own_steps_and_a_belt_that_waits_for_them_isnt_forgotten()
    {
        using var t = new Temp(); foreach (var n in new[] { Patcher.P01, Patcher.R01, Patcher.DataPc }) File.WriteAllText(t[n], "x"); var p = new Patcher(t.Dir, _ => { }, () => [], _ => null); var o = new StringWriter(); var app = new App(new StringReader(""), o, () => [], () => []);
        Export Made(params string[] files) { foreach (var f in files) { string at = Path.Combine(p.Store.ExportFolder, f); Directory.CreateDirectory(Path.GetDirectoryName(at)!); File.WriteAllText(at, "x"); } return new Export(p.Store.ExportFolder, [.. files], [], [], 9, []); }
        var w = new Pending(t["Extracted"], false, 0, [], Belt: true); app.Steps(p, Made(@"a.forge\1"), w); app.Again("Once more:"); string first = o.ToString(); Assert.Contains("Copy this folder: a.forge.", first);
        // at a later start they are made from what was noted
        Assert.True(p.Store.Waiting is { Belt: true, Files: 1 }); var again = Made(@"a.forge\1", @"b.forge\2"); app.Steps(p, again, p.Store.Waiting!); app.Again(null); string second = o.ToString()[first.Length..]; Assert.Contains("Copy these two folders: a.forge and b.forge.", second);
        Assert.True(p.Store.Waiting is { Belt: true, Files: 2 }); string how = File.ReadAllText(Path.Combine(p.Store.ExportFolder, TextTable.FileCopy)); Assert.Contains(TextTable.FolderPlayBelt, how); Assert.DoesNotContain("can play", how);
        // with a change of another mod in them, the steps say so, also at a later start
        var other = new App(new StringReader(""), o, () => [], () => []); other.Steps(p, again, new Pending(t["Extracted"], false, 0, [], Back: [11])); Assert.Contains(TextTable.FolderPlayBack, File.ReadAllText(Path.Combine(p.Store.ExportFolder, TextTable.FileCopy)));
        // their folder is gone, moved or renamed: files that took the belts out of it leave a note, others don't
        app.Abandoned(p, w); Assert.Null(p.Store.Waiting); Assert.False(p.Store.Unclean); Assert.True(App.Needless(p.Store)); app.Abandoned(p, w with { Out = true }); Assert.True(p.Store.Unclean); Assert.False(App.Needless(p.Store));
        p.Store.Unclean = false; Directory.CreateDirectory(t[@"Extracted\" + Patcher.P01]); app.Abandoned(p, w with { Out = true }); Assert.False(p.Store.Unclean);
    }

    [Fact]
    public void HOW_TO_COPY_has_the_way_back_first_then_the_steps_and_the_command_in_steps_too()
    {
        string[] copy = ["Don't rename the folders or the files.", "", "  1. Copy"]; string File(int[] lost, bool out_, bool belt = false, App.For what = App.For.Slots, string[]? steps = null, params string[] delete) => App.HowToCopy(steps ?? copy, delete, new Pending("x", out_, 1, lost, Belt: belt), what);
        // (every line break is Windows' own, those inside a text too)
        static string Lines(string s) { Assert.DoesNotContain('\n', s.Replace("\r\n", "")); return s.Replace("\r\n", "\n"); }
        int At(string text, string s) { int i = text.IndexOf(s, StringComparison.Ordinal); Assert.True(i >= 0, s); return i; }
        void Order(string text, params string[] parts) { int[] at = [.. parts.Select(s => At(text, s))]; Assert.Equal(at.Order(), at); }
        string plain = Lines(File([], false));
        Order(plain, TextTable.CopyTitle, TextTable.CopyWhen, TextTable.CopyChanged, TextTable.CopyBackup, TextTable.CopyNames, "\n\n  1. Copy\n\n", TextTable.CopyCheck, $"\n\n{TextTable.FolderPlay}\n\n{TextTable.FolderStay}\n\n{TextTable.CopyRepack}\n\n", TextTable.CopyStaying, TextTable.CopyNotFresh, TextTable.CopySearch); Assert.DoesNotContain("powershell", plain);
        string belt = Lines(File([], false, true)); Order(belt, TextTable.FolderPlayBelt, TextTable.FolderStayBelt, TextTable.CopyRepack); Assert.DoesNotContain("can play", belt); Order(Lines(File([], false, what: App.For.Name)), TextTable.FolderPlayName, TextTable.FolderStayName);
        string lost = Lines(File([3], false)); Order(lost, TextTable.FolderStay, TextTable.CopyRepackLost("03")); Assert.DoesNotContain("You don't have to repack", lost); Assert.DoesNotContain(TextTable.CopyRepack, lost);
        // the slots taken out: the step numbers are those of the steps above, which are others when there is only a list
        string[] list = ["  5. Open this list of files:", "     y", "  6. Delete"], alone = ["  1. Open this list of files:", "     y", "  2. Delete"]; string own = $@"DataPC_patch_01.forge\9_-_{Recipe.ClothName}.data";
        string gone = Lines(File([], true, steps: [.. copy, "  2. a", "  3. b", "  4. c", .. list], delete: own)), few = Lines(File([], true, steps: alone, delete: own));
        Order(gone, TextTable.CopyTitleOut, TextTable.CopyChangedOut, TextTable.CopyNames, "One of the files on the list in step 5 has", "  1. Copy", "Do these steps instead of step 6:", TextTable.CopyCheck, TextTable.FolderGoneOut, TextTable.FolderStayOut, TextTable.CopyRepack); Assert.DoesNotContain(TextTable.CopyStaying, gone);
        Assert.Contains($"\n\n{TextTable.FolderStayOutBack}\n\n", Lines(App.HowToCopy(copy, [], new Pending("x", true, 1, [], Back: [11])))); Assert.Contains($"\n\n{TextTable.FolderStayOut}\n\n", Lines(App.HowToCopy(copy, [], new Pending("x", true, 1, [], Back: [11]), repack: true)));
        Order(few, "One of the files on the list in step 1 has", "  1. Open this list", "Do these steps instead of step 2:"); Assert.DoesNotContain(TextTable.CopyNames, few);
        Assert.Contains(string.Join("\n", "  1. " + TextTable.CopyDeleteOpen, "  2. " + TextTable.CopyDeleteShell, "  3. " + TextTable.CopyDeletePaste, "", TextTable.CopyDeleteLine, "", "  4. " + TextTable.CopyDeleteEnd), gone);
    }

    [Fact]
    public void The_texts_for_the_unpacked_folder_are_short_and_simple()
    {
        // for players who have them translated: no long sentence, and "replace" is the word on Windows' own button
        string all = string.Join(" ", App.Steps(["a.forge", "b.forge"], "x", "y", "z").Concat([TextTable.FolderWhat, TextTable.FolderPlay, TextTable.FolderStay, TextTable.FolderPlayBelt, TextTable.FolderStayBelt, TextTable.FolderStayBeltName, TextTable.FolderPlayName, TextTable.FolderStayName, TextTable.FolderPlayBack, TextTable.FolderStayBack, TextTable.FolderPlayOut, TextTable.FolderStayOut, TextTable.FolderLate, TextTable.FolderTakes("05", true), TextTable.FolderTakes("05 and 07", false), TextTable.FolderTakesMaybe("05", true), TextTable.FolderTakesMaybe("01 to 03", false), TextTable.FolderWhere, TextTable.FolderCheck, TextTable.FolderCheckAsk, TextTable.CopyWhen, TextTable.CopyChanged, TextTable.CopyChangedOut, TextTable.CopyBackup, TextTable.CopyNames, TextTable.CopyDeleteThere,
            TextTable.CopyDeleteWindows(6), TextTable.CopyDeleteOpen, TextTable.CopyDeleteShell, TextTable.CopyDeletePaste, TextTable.CopyDeleteEnd, TextTable.CopySearch, TextTable.CopyRepack, TextTable.CopyCheck, TextTable.CopyStaying]));
        Assert.All(System.Text.RegularExpressions.Regex.Split(all, @"(?<=[.?:])\s+"), s => Assert.True(s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 25, s)); Assert.DoesNotContain("replace the", all); Assert.Contains("choose Replace", all);
    }

    [Theory, InlineData(true, true, false, false, TextTable.MenuRemoveFolder), InlineData(true, true, true, true, TextTable.MenuRemoveFolder), InlineData(true, null, false, false, TextTable.MenuRemoveFolderMaybe), InlineData(true, false, false, false, null),
        InlineData(false, null, false, false, null), InlineData(false, null, true, false, TextTable.MenuRemoveFolderMaybe), InlineData(true, false, true, false, null), InlineData(true, false, false, true, TextTable.MenuForget), InlineData(false, null, false, true, TextTable.MenuForget), InlineData(false, null, true, true, TextTable.MenuForget)]
    public void Without_slots_in_the_game_the_menu_only_offers_to_take_them_out_of_a_folder_that_has_or_may_have_them(bool known, bool? there, bool unclean, bool earlier, string? says) => Assert.Equal(says, App.OutOfFolder(known, there, unclean, earlier));

    [Fact]
    public void That_the_unpacked_folder_may_still_have_the_slots_is_noted_until_it_is_clean()
    {
        using var t = new Temp(); var s = new Store(t.Dir); Assert.False(s.Unclean); s.Unclean = false; Assert.False(Directory.Exists(s.Folder));
        s.Unclean = true; Assert.True(new Store(t.Dir).Unclean); s.Forget(); s.Clean(); Assert.True(s.Unclean); s.Unclean = false; Assert.False(s.Unclean); Assert.False(Directory.Exists(s.Folder));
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

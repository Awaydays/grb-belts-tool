using GrbBelts;
using Xunit;

namespace GrbBelts.Tests;

/// <summary>The slot's number in front of its name, and what the unpacked folder needs once a repack has brought the belts back.</summary>
public class BackInTheGameTests
{
    /// <summary>What comes of these answers, and what was said; "/" between two answers, and the end of the input behind the last.</summary>
    static (string? Name, string Said) Typed(string typed, Func<App, string?> ask) { var o = new StringWriter(); var name = ask(new App(new StringReader(typed == "" ? "" : typed.Replace("/", "\n") + "\n"), o, () => [], () => [])); return (name, o.ToString()); }
    const string Usual = "Belt slot 04", Long30 = "A Name With Thirty Characters.", Long29 = "A Name With Twenty-Nine Signs";

    [Theory]
    // Enter for the number, then for the belt's name; the same with "yes"
    [InlineData("/", null, "Wolf Belt", "04 Wolf Belt")]
    [InlineData("yes/", null, "Wolf Belt", "04 Wolf Belt")]
    [InlineData("no/", null, "Wolf Belt", "Wolf Belt")]
    [InlineData("N/", null, "Wolf Belt", "Wolf Belt")]
    // a name of the player's own, with and without the number typed, and another slot's number, which is a part of the name
    [InlineData("/My Belt", null, "Wolf Belt", "04 My Belt")]
    [InlineData("/04 My Belt", null, "Wolf Belt", "04 My Belt")]
    [InlineData("/05 My Belt", null, "Wolf Belt", "04 05 My Belt")]
    [InlineData("/12 Gauge Belt", null, "Wolf Belt", "04 12 Gauge Belt")]
    [InlineData("no/04 My Belt", null, "Wolf Belt", "04 My Belt")]
    // the slot stays as it is, and its usual name never gets a number
    [InlineData("/keep", null, "Wolf Belt", Usual)]
    [InlineData("/keep", "Night Belt", "Wolf Belt", "Night Belt")]
    [InlineData("no/keep", "Night Belt", "Wolf Belt", "Night Belt")]
    [InlineData("/" + Usual, null, "Wolf Belt", Usual)]
    [InlineData("/" + Usual, "Night Belt", "Wolf Belt", Usual)]
    [InlineData("no/usual", "Night Belt", "Wolf Belt", Usual)]
    // its own name typed again, after a yes to the number
    [InlineData("/Night Belt", "Night Belt", "Wolf Belt", "04 Night Belt")]
    [InlineData("/04 Night Belt", "04 Night Belt", "Wolf Belt", "04 Night Belt")]
    // the belt has no name that fits: Enter keeps the slot's, or gives that one the number
    [InlineData("/", null, "狼", Usual)]
    [InlineData("/", "Night Belt", "狼", "04 Night Belt")]
    [InlineData("/", "04 Night Belt", "狼", "04 Night Belt")]
    [InlineData("/", Long30, "狼", Long30)]
    [InlineData("no/", "Night Belt", "狼", "Night Belt")]
    // the mod's own name begins with this number
    [InlineData("/", null, "04 Wolf Belt", "04 Wolf Belt")]
    // 29 characters behind the number, 32 without it
    [InlineData("/" + Long29, null, "Wolf Belt", "04 " + Long29)]
    [InlineData("/04 " + Long29, null, "Wolf Belt", "04 " + Long29)]
    [InlineData("/" + Long30 + "/Short", null, "Wolf Belt", "04 Short")]
    [InlineData("no/" + Long30 + "12", null, "Wolf Belt", Long30 + "12")]
    // stopped: the end of the input is no Enter, neither at the number nor at the name
    [InlineData("", null, "Wolf Belt", "")]
    [InlineData("no", null, "Wolf Belt", "")]
    [InlineData("/Belts/Belt Basic/no", null, "Wolf Belt", "")]
    public void Option_3_offers_the_slots_number_in_front_of_its_name(string typed, string? own, string belt, string name) => Assert.Equal(name, Typed(typed, a => a.Named(4, own, belt, false)).Name);

    [Theory]
    // no name yet: Enter stops
    [InlineData("/", null, null)]
    [InlineData("/Wolf Belt", null, "04 Wolf Belt")]
    [InlineData("no/Wolf Belt", null, "Wolf Belt")]
    [InlineData("no/", null, null)]
    // a name without the number: Enter gives it the number, "keep" leaves it
    [InlineData("/", "Wolf Belt", "04 Wolf Belt")]
    [InlineData("/keep", "Wolf Belt", "Wolf Belt")]
    [InlineData("/usual", "Wolf Belt", Usual)]
    [InlineData("/" + Usual, "Wolf Belt", Usual)]
    [InlineData("/Night Belt", "Wolf Belt", "04 Night Belt")]
    [InlineData("/Wolf Belt", "Wolf Belt", "04 Wolf Belt")]
    [InlineData("no/", "Wolf Belt", null)]
    [InlineData("no/usual", "04 Wolf Belt", Usual)]
    [InlineData("no/Wolf Belt", "04 Wolf Belt", "Wolf Belt")]
    // one with the number, or too long for it: Enter stops
    [InlineData("/", "04 Wolf Belt", null)]
    [InlineData("/Night Belt", "04 Wolf Belt", "04 Night Belt")]
    [InlineData("/usual", "04 Wolf Belt", Usual)]
    [InlineData("/", Long30, null)]
    [InlineData("/", Long29, "04 " + Long29)]
    [InlineData("", "Wolf Belt", "")]
    [InlineData("/x~/x~/x~", "Wolf Belt", "")]
    public void Option_5_offers_it_too(string typed, string? now, string? name) => Assert.Equal(name, Typed(typed, a => a.Renamed(4, now)).Name);

    [Theory]
    [InlineData("/", "Wolf Belt", "Whatever you answer, I change your game files")]
    [InlineData("no/", "Wolf Belt", "Whatever you answer, I change your game files")]
    [InlineData("/", "狼", "Either way, I change your game files")]
    [InlineData("no/", "狼", "Either way, I change your game files")]
    public void Where_the_game_files_change_anyway_no_answer_to_the_name_is_said_to_leave_them(string typed, string belt, string says)
    {
        // the slot is added with it: "keep" and Enter only keep the name
        string sure = Typed(typed, a => a.Named(4, null, belt, true)).Said, other = Typed(typed, a => a.Named(4, null, belt, false)).Said;
        // (a full stop behind "keep" would end up in a name)
        Assert.All(new[] { TextTable.NameAsk("a", "b", 32, true), TextTable.NameAsk("a", "b", 32, false), TextTable.NameAskNumber("a", "b", 29, true), TextTable.NameAskNumber("a", "b", 29, false) }, s => Assert.EndsWith(", type: keep", s));
        Assert.Contains(says, sure); Assert.DoesNotContain("Another name changes", sure); Assert.DoesNotContain("Whatever you answer", other);
        Assert.Equal(Usual, Typed(typed + "keep", a => a.Named(4, null, belt, true)).Name);
    }

    [Fact]
    public void A_new_slot_with_a_name_is_told_in_one_line()
    {
        Assert.Equal("Belt slot 04 is in your game now, and it's called '04 Wolf Belt'.", App.InGame(Usual, true, "04 Wolf Belt")); Assert.Equal(TextTable.NeedDone(Usual), App.InGame(Usual, true, null)); Assert.Equal("Belt slot 04 is in your game now, and it has its usual name again.", App.InGame(Usual, true, Usual));
        // a slot that was there
        Assert.Equal(TextTable.NameDone(Usual, "Wolf Belt"), App.InGame(Usual, false, "Wolf Belt")); Assert.Equal(TextTable.NameBack(Usual), App.InGame(Usual, false, Usual));
    }

    [Fact]
    public void The_copy_of_a_file_of_the_games_on_the_list_is_explained_and_only_then()
    {
        string own = @"DataPC_patch_01.forge\2409_-_MIS_Becker_RifleY1E2.data", slot = @"DataPC_patch_01.forge\2410_-_DBUnlockable_StandardBelt.data", says = TextTable.CopyDeleteOwn("MIS_Becker_RifleY1E2", 1).ReplaceLineEndings("\r\n");
        var w = new Pending("x", true, 1, []); string with = App.HowToCopy(["  1. Open", "  2. Delete"], [own, slot], w); int at = with.IndexOf(says); Assert.True(at > 0 && at < with.IndexOf("  1. Open"));       // in front of the step that deletes it
        Assert.All(new[] { App.HowToCopy(["  1. Copy"], [slot], w), App.HowToCopy(["  1. Copy"], [], w with { Out = false }), App.HowToCopy(["  1. Copy"], [@"DataPC_patch_01.forge\12_-_Not MIS_Becker_RifleY1E2.data"], w) }, s => Assert.DoesNotContain("has a name from the game", s));
    }

    [Fact]
    public void Each_question_says_what_enter_does_and_how_long_the_name_may_be()
    {
        string Said(string typed, Func<App, string?> ask) => Typed(typed, ask).Said; string Three(string? own, string belt, string typed = "/") => Said(typed, a => a.Named(4, own, belt, false)); string Five(string? now, string typed = "/") => Said(typed, a => a.Renamed(4, now));
        Assert.Contains(TextTable.NumberAsk("04"), Three(null, "Wolf Belt")); Assert.Contains(TextTable.NumberAsk("04"), Five(null));
        Assert.Contains(TextTable.NameAskNumber("04 Wolf Belt", Usual, 29, false), Three(null, "Wolf Belt")); Assert.Contains(TextTable.NameAskOwnNumber(Usual, 29, false), Three(null, "狼")); Assert.Contains(TextTable.NameAskNumber("04 Night Belt", "Night Belt", 29, false), Three("Night Belt", "狼"));
        // the name it would offer is the slot's already
        Assert.Contains(TextTable.NameAskOwnNumber("04 Wolf Belt", 29, false), Three("04 Wolf Belt", "Wolf Belt")); Assert.Contains(TextTable.NameAskOwnNumber(Long30, 29, false), Three(Long30, "狼"));
        Assert.Contains(TextTable.NameAsk("Wolf Belt", Usual, 32, false), Three(null, "Wolf Belt", "no/")); Assert.Contains(TextTable.NameAskOwn("Wolf Belt", 32, false), Three("Wolf Belt", "Wolf Belt", "no/"));
        Assert.Contains(TextTable.RenameAskNumber(Usual, 29), Five(null)); Assert.Contains(TextTable.RenameAskAdd(Usual, "Wolf Belt", "04 Wolf Belt", 29), Five("Wolf Belt")); Assert.Contains(TextTable.RenameAskBackNumber(Usual, "04 Wolf Belt", 29), Five("04 Wolf Belt")); Assert.Contains(TextTable.RenameAskBackNumber(Usual, Long30, 29), Five(Long30));
        Assert.Contains(TextTable.RenameAsk(Usual, Usual, 32), Five(null, "no/")); Assert.Contains(TextTable.RenameAskBack(Usual, "Wolf Belt", 32), Five("Wolf Belt", "no/"));
        // the end of the input at the first question: no second one
        Assert.DoesNotContain("What should the slot be called", Three(null, "Wolf Belt", "")); Assert.DoesNotContain("name for", Five(null, ""));
        // a name typed at the first question isn't taken for an answer, and one that is too long is told the right length
        string slip = Five(null, "Wolf Belt/keep/no/Wolf Belt"); Assert.Equal(2, slip.Split(TextTable.NumberAgain).Length - 1); Assert.Equal(3, slip.Split(TextTable.NumberAsk("04")).Length - 1);
        Assert.Contains(TextTable.RenameWrong(29), Five(null, "/" + Long30 + "/")); Assert.Contains(TextTable.RenameTaken, Five(null, "/Belt slot 05/")); Assert.Contains(TextTable.RenameWord, Five(null, "/yes/"));
    }

    [Fact]
    public void Two_versions_of_a_belt_are_told_by_their_slots_numbers()
    {
        Assert.Equal("05 Wolf Belt", Words.ForSlot("Wolf Belt", 5, "04 Wolf Belt")); Assert.Equal("05 Wolf Belt 2", Words.ForSlot("Wolf Belt", 5, "05 Wolf Belt"));
        // (30 characters: one too many behind the number, so the last word goes)
        Assert.Equal("04 Some Brand Very Long Wolf", Words.ForSlot("Some Brand Very Long Wolf Belt", 4));Assert.Equal(Recipe.LongestName, Words.ForSlot(new string('x', 50), 99)!.Length); Assert.InRange(Words.ForSlot(new string('x', 50), 4, "04 " + new string('x', 29))!.Length, 5, Recipe.LongestName);
        foreach (int n in new[] { 1, 9, 10, 99 }) { string s = Recipe.Numbered(n, "Belt"); Assert.Equal(7, s.Length); Assert.True(Recipe.Nameable(s)); Assert.Equal(s, Recipe.Numbered(n, s)); }
    }

    [Theory]
    // files that take the belts out of the folder are of no use once a repack has brought the belts back, whole or in part
    [InlineData(true, State.Intact, false)]
    [InlineData(true, State.Partial, false)]
    [InlineData(true, State.Gone, true)]
    [InlineData(false, State.Intact, true)]
    [InlineData(false, State.Partial, true)]
    [InlineData(false, State.Gone, false)]
    internal void Files_for_the_folder_are_of_use_as_long_as_the_game_is_as_it_was_then(bool takesOut, State state, bool fits) => Assert.Equal(fits, App.Fits(new Pending("f", takesOut, 3, []), state));

    /// <summary>Answers a question, and first looks what the player could look at by then.</summary>
    sealed class Looks(Action look) : StringReader("") { public override string? ReadLine() { look(); return ""; } }

    [Fact]
    public void What_a_question_sends_the_player_to_is_there_before_the_answer()
    {
        using var t = new Temp(); foreach (var n in new[] { Patcher.P01, Patcher.R01, Patcher.DataPc }) File.WriteAllText(t[n], "x"); var store = new Store(t.Dir); string? there = null; var o = new StringWriter();
        var app = new App(new Looks(() => there = File.Exists(store.DetailsPath) ? File.ReadAllText(store.DetailsPath) : ""), o, () => [], () => []) { _store = store, _patcher = new Patcher(t.Dir, _ => { }, () => [], _ => null) };
        List<ModRecord> Some(int n) => [.. Enumerable.Range(1, n).Select(i => new ModRecord(1, "Team", Make.Thing((ulong)i, 0x1234, $"Change{i}"), false))];
        // few names: all of them stand in the window, and nobody is sent anywhere
        app.Twice(Some(3), [], true); Assert.Equal("", there); Assert.Contains("Change3", o.ToString());
        app.Twice(Some(8), [], true); Assert.Contains("and 3 more, all listed in details.txt", o.ToString()); Assert.Contains("Change8", there); string said = o.ToString(); Assert.True(said.IndexOf("More about this is in details.txt", StringComparison.Ordinal) is > 0 and var at && at < said.LastIndexOf(TextTable.TwiceAsk, StringComparison.Ordinal));
        app.Twice(Some(8), [], true); Assert.Equal(2, o.ToString().Split("More about this is in details.txt").Length);
    }

    [Fact]
    public void A_folder_that_couldnt_be_compared_is_compared_again_at_the_next_start()
    {
        using var t = new Temp(); foreach (var n in new[] { Patcher.P01, Patcher.R01, Patcher.DataPc }) File.WriteAllText(t[n], "x"); var p = new Patcher(t.Dir, _ => { }, () => [], _ => null); string folder = t["Extracted"]; Directory.CreateDirectory(Path.Combine(folder, Patcher.P01));
        Assert.Contains(TextTable.WaitingUnsure("Extracted").Split("Extracted")[0], Typed("", a => { a.CameBack(p, folder, [1]); return null; }).Said); Assert.True(p.Store.Waiting is { Out: false } w && w.Folder == folder);
    }

    [Fact]
    public void One_file_is_spoken_of_as_one()
    {
        Assert.DoesNotContain("files", TextTable.FolderMissing(1, 1, "f", "a")); Assert.DoesNotContain("them", TextTable.FolderMissing(1, 1, "f", "a"));
        Assert.Contains("1 of the 5 files isn't in", TextTable.FolderMissing(1, 5, "f", "a")); Assert.Contains("This is the file: a.", TextTable.FolderMissing(1, 5, "f", "a")); Assert.Contains("2 of the 5 files aren't in", TextTable.FolderMissing(2, 5, "f", "a"));
        Assert.StartsWith("The file isn't in", TextTable.FolderMissing(1, 1, "f", "a")); Assert.Equal("The file is in f.", TextTable.FolderArrived(1, "f")); Assert.Equal("All 2 files are in f.", TextTable.FolderArrived(2, "f"));
        Assert.Contains("is still there: a.", TextTable.FolderLeft(1, "a")); Assert.Contains("are still there, such as a.", TextTable.FolderLeft(2, "a")); Assert.Contains("(Its name is in d.)", TextTable.NoteInstalled(1, "d")); Assert.Contains("(The names are in d.)", TextTable.NoteInstalled(2, "d"));
    }

    [Fact]
    public void Whoever_is_told_to_choose_2_later_finds_it_in_the_menu()
    {
        using var t = new Temp(); foreach (var n in new[] { Patcher.P01, Patcher.R01, Patcher.DataPc }) File.WriteAllText(t[n], "x"); var p = new Patcher(t.Dir, _ => { }, () => [], _ => null); string Offered() => App.OutOfFolder(false, null, p.Store.Unclean, false) ?? "";
        string Out(string typed, bool asked) { p.Store.Unclean = false; return Typed(typed, a => { a.ForFolder(p, null, null, asked); return null; }).Said; }
        // taken out of the game: no folder, three wrong paths, one that can't be read; also when the player chose it in the menu
        Directory.CreateDirectory(t[@"there\" + Patcher.P01]);
        foreach (bool asked in new[] { false, true })
            foreach (var (typed, says) in new[] { ("/", TextTable.FolderNoneOut), ("a/b/c", TextTable.FolderGivenUpOut), (t["there"], TextTable.FolderFailedOut) }) { Assert.Contains(says, Out(typed, asked).ReplaceLineEndings("\n")); Assert.Contains("choose 2", says); Assert.Equal(TextTable.MenuRemoveFolderMaybe, Offered()); }
        // the window closed over the question: noted before it is asked
        p.Store.Unclean = false; bool noted = false; new App(new Looks(() => noted = p.Store.Unclean), new StringWriter(), () => [], () => []).ForFolder(p, null, null, false); Assert.True(noted);
        // slots that go in make the note idle
        Typed("/", a => { a.ForFolder(p, [1], null, false); return null; }); Assert.Equal("", Offered());
    }

    [Fact]
    public void Lost_belt_mods_are_told_of_although_the_unpacked_folder_couldnt_be_found()
    {
        using var t = new Temp(); foreach (var n in new[] { Patcher.P01, Patcher.R01, Patcher.DataPc }) File.WriteAllText(t[n], "x"); var p = new Patcher(t.Dir, _ => { }, () => [], _ => null);
        Assert.Contains(TextTable.AddDoneLostFolder("20"), Typed("a/b/c", a => { a.Follow(p, [20]); return null; }).Said); Assert.DoesNotContain("belt mods of these slots", Typed("a/b/c", a => { a.Follow(p, []); return null; }).Said);
        // whoever has no such folder has no problem with it, also with option 4
        string none = Typed("/", a => { a.LostMods(p, a.ForFolder(p, [20], null, true, [20])); return null; }).Said; Assert.Contains(TextTable.AddDoneLostInstall("20"), none); Assert.DoesNotContain("First fix the problem", none);
        // the slot that gets another belt now is no longer missing its old one, though that is still noted
        p.Store.Save(new Saved("x", null, [7, 20])); p.Store.Owes = new Owed([], [7, 20]); string other = Typed("a/b/c", a => { a._belt = 20; a.LostMods(p, a.ForFolder(p, [7, 20], null, false, [20])); return null; }).Said; Assert.Contains("gone from your game: 07.", other); Assert.Equal([7], p.Store.Owes.Lost);
    }

    [Fact]
    public void How_to_install_has_the_folders_new_name_as_a_step_before_the_copying()
    {
        string x = App.HowToInstall("Belt", Recipe.Slots[25], null, "The colour.", "Step two.", null, "46_-_T.data"); int At(string s) { int i = x.IndexOf(s, StringComparison.Ordinal); Assert.True(i >= 0, s); return i; }
        int[] order = [At("1. " + TextTable.InstallNever), At("2. Step two."), At("3. " + TextTable.InstallRename("46_-_T.data")), At("4. " + TextTable.InstallCopyYours), At("5. " + TextTable.InstallRepack), At("6. "), At("The colour."), At(TextTable.InstallStaying), At(TextTable.InstallTwice)]; Assert.Equal(order.Order(), order);
        // the warning about unpacking again stands once: in step 1, or below the steps where the folder is known
        static int Times(string s) => s.Split("lose the original files").Length - 1; Assert.Equal(1, Times(x)); string known = App.HowToInstall("Belt", Recipe.Slots[25], null, "The colour.", null, "my folder", null); Assert.Equal(1, Times(known)); Assert.DoesNotContain("the same name as yours", known); Assert.EndsWith(TextTable.CopyNotFresh.ReplaceLineEndings("\r\n") + "\r\n", known);
        Assert.DoesNotContain("author", x);
    }
}

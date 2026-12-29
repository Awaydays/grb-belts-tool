using GrbBelts;
using GrbBelts.Formats;
using Xunit;

namespace GrbBelts.Tests;

/// <summary>TEAMMATE_Template is found by its ID, and a mod's files in a folder of its name with another number are told of. All files are made here.</summary>
public sealed class TeammateFolderTests : IDisposable
{
    readonly Temp _t = new();
    public void Dispose() => _t.Dispose();
    const uint Kind = 0x1234; const string P = Patcher.P01, Team = "_-_TEAMMATE_Template.data", Told = "TEAMMATE_Template.data"; const ulong Id = Recipe.Team;

    void Put(string file, byte[] bytes) => _t.Put(file, bytes);
    void Data(string file, params DatafileRecord[] recs) => Put($@"{P}\{file}", DatafileCodec.Build(recs));
    /// <summary>A file in a folder that TEAMMATE_Template is unpacked to, under this number.</summary>
    void In(int number, string file, DatafileRecord r) => _t.Put($@"{P}\Extracted\{number}{Team}\{file}.Thing", Unpacked.ToFile(r));
    static DatafileRecord T(ulong id, string name, params ulong[] names) => Make.Thing(id, Kind, name, names);
    string Dir(int number) => _t[$@"{P}\Extracted\{number}{Team}"];

    static Datafile Whole => new() { Id = Id, Name = "TEAMMATE_Template", Recs = [T(Id, "TEAMMATE_Template"), T(11, "A"), T(12, "B"), T(13, "C"), T(14, "D")] };
    static readonly string Old = TextTable.NoteOldFolder(Told, "details.txt"), NotWhole = TextTable.NoteNotWhole(Told, "details.txt");
    /// <summary>The right folder, number 46, whole; and its file.</summary>
    void Right() { Data("46" + Team, [.. Whole.Recs]); int i = 0; foreach (var r in Whole.Recs) In(46, $"{i++}_-_{r.Name}", r); }
    List<string> Notes() { using var p = Unpacked.Forge(_t.Dir, P, null!, [])!; return Unpacked.Further.Astray(p, Whole, null!); }
    string[] All() => [.. Notes().Where(n => !Note.IsQuiet(n))];
    string Said() => Assert.Single(All());

    [Fact]
    public void Teammate_template_is_found_by_its_id_and_not_by_its_name()
    {
        Assert.Null(Unpacked.TeamFile(_t.Dir, null!));
        // made by a repack of a folder that only a mod's file is in: the name and a lower number, but the ID of that file's record
        Data("23" + Team, T(11, "A", 5)); Assert.Null(Unpacked.TeamFile(_t.Dir, null!));
        Data("46" + Team, T(Id, "x")); Data("50" + Team, T(Id, "x")); Assert.Equal("46" + Team, Unpacked.TeamFile(_t.Dir, null!));
        // one that can't be read isn't it; and of several with the ID the lowest number counts, whatever its name is, as in a repack
        Put($@"{P}\2{Team}", new byte[100]); Assert.Equal("46" + Team, Unpacked.TeamFile(_t.Dir, null!)); Data("1_-_By a mod.data", T(Id, "x")); Assert.Equal("1_-_By a mod.data", Unpacked.TeamFile(_t.Dir, null!));
    }

    [Fact]
    public void A_teammate_template_made_of_a_few_files_isnt_the_one()
    {
        // a repack of this program's own files for an older unpack: the ID is right, the number lower, and nearly everything is missing
        Data("46" + Team, [.. Whole.Recs]); Data("50" + Team, Whole.Recs[0]); Data("23" + Team, Whole.Recs[0], Whole.Recs[1]); Assert.Equal("46" + Team, Unpacked.TeamFile(_t.Dir, null!));
        // it would win in a repack, so every look into the folder tells of it, whatever else is there; one behind the real file is beaten anyway
        In(7, "1_-_A", T(11, "A", 5)); Assert.Equal(TextTable.NoteWrongFile("23" + Team), Said()); File.Delete(_t[$@"{P}\23{Team}"]); Assert.StartsWith("A mod's files", Said());
    }

    [Fact]
    public void A_complete_folder_is_known_for_that_whatever_its_file_is_called()
    {
        // a mod's whole TEAMMATE_Template under a name of its own: the record in its folder has the usual one
        Data("1_-_By a mod.data", [.. Whole.Recs]); int i = 0; foreach (var r in Whole.Recs) Put($@"{P}\Extracted\1_-_By a mod.data\{i++}_-_{r.Name}.Thing", Unpacked.ToFile(r)); Assert.Empty(Notes());
    }

    [Fact]
    public void A_folder_with_the_right_number_but_only_a_few_files_isnt_complete()
    {
        // this program's files for an older unpack, copied in after a new one: a .data with a lower number, which counts now, and a few files for its folder, the datafile's own record among them
        // (there are two files of that name now, so the note says which one)
        Data("46" + Team, [.. Whole.Recs]); Data("23" + Team, [.. Whole.Recs]); In(23, "0_-_TEAMMATE_Template", T(Id, "TEAMMATE_Template", 7)); In(23, "1_-_A", T(11, "A", 5)); string NotWhole = TextTable.NoteNotWhole("23" + Team, "details.txt");
        using (var p = Unpacked.Forge(_t.Dir, P, null!, [])!) { var notes = new List<string>(); Assert.Equal("23" + Team, Path.GetFileName(p.Find(Id)!.File)); Assert.Empty(Unpacked.Further.All(p.Find(Id)!.File!, Whole, notes)); Assert.Equal(NotWhole, Assert.Single(notes, n => !Note.IsQuiet(n))); }
        // option 3 has it moved away and unpacked anew, and no mod is sent into it
        Assert.False(Unpacked.TeamFurther(_t.Dir, "23" + Team, null!)); Assert.Equal(NotWhole, Said()); In(7, "1_-_B", T(12, "B", 5)); Assert.Equal([NotWhole, TextTable.NoteWrongFolderFirst(Dir(7), null, Told, null)], All());
        In(23, "2_-_B", T(12, "B")); Assert.True(Unpacked.TeamFurther(_t.Dir, "23" + Team, null!));
    }

    [Fact]
    public void A_mods_folder_isnt_called_an_old_one_for_a_file_that_isnt_a_record()
    {
        Right(); In(23, "1_-_A", T(11, "A", 5)); Put($@"{P}\Extracted\23{Team}\x.bin", [1, 2, 3]); using var p = Unpacked.Forge(_t.Dir, P, null!, [])!; var notes = new List<string>(); Assert.True(Assert.Single(Unpacked.Further.All(p.Find(Id)!.File!, Whole, notes)).Counts); Assert.Empty(notes);
    }

    [Fact]
    public void A_file_in_use_keeps_nobody_from_finding_teammate_template()
    {
        Data("1_-_Other.data", T(11, "A")); Data("46" + Team, T(Id, "x"));
        using (File.Open(_t[$@"{P}\1_-_Other.data"], FileMode.Open, FileAccess.ReadWrite, FileShare.None)) Assert.Equal("46" + Team, Unpacked.TeamFile(_t.Dir, null!));
        // but one that may be it is asked for again, not passed over
        using (File.Open(_t[$@"{P}\46{Team}"], FileMode.Open, FileAccess.ReadWrite, FileShare.None)) Assert.Throws<IOException>(() => Unpacked.TeamFile(_t.Dir, null!));
    }

    [Fact]
    public void A_mods_files_in_a_folder_with_the_wrong_number_are_told_of()
    {
        Right(); Assert.Empty(Notes());
        In(23, "1_-_A", T(11, "A", 5)); Assert.Equal(TextTable.NoteWrongFolder(Dir(23), Dir(46), Told, null), Said()); Assert.Equal(TextTable.DetailsWrongFolder(Dir(23), "46" + Team), Note.Text(Assert.Single(Notes(), Note.IsQuiet)));
        // a readme beside it, or something else that isn't a record, doesn't hide it; alone it is no mod
        Put($@"{P}\Extracted\23{Team}\readme.txt", new byte[300]); Put($@"{P}\Extracted\23{Team}\x.bin", [1, 2, 3]); Assert.StartsWith("A mod's files", Said());
        // done as told, or the folder left empty: nothing more to say
        File.Move(Path.Combine(Dir(23), "1_-_A.Thing"), Path.Combine(Dir(46), "1_-_A.Thing"), true); Assert.Empty(Notes()); Directory.Delete(Dir(23), true); Directory.CreateDirectory(Dir(23)); Assert.Empty(Notes());
    }

    [Fact]
    public void Without_the_right_folder_teammate_template_is_to_be_unpacked_first()
    {
        Data("46" + Team, [.. Whole.Recs]); In(23, "1_-_A", T(11, "A", 5)); Assert.Equal(TextTable.NoteWrongFolderFirst(Dir(23), Told, Told, null), Said());
        // two files of that name by now: the one to unpack is named with its number
        Data("23" + Team, T(11, "A", 5)); Assert.Equal(TextTable.NoteWrongFolderFirst(Dir(23), "46" + Team, Told, "23" + Team), Said());
    }

    [Fact]
    public void Nothing_is_sent_into_a_right_folder_that_isnt_complete()
    {
        // a repack from it would break the game: it has to go and be unpacked anew first, whether a few files are in it or none
        Data("46" + Team, [.. Whole.Recs]); In(23, "1_-_A", T(11, "A", 5)); string first = TextTable.NoteWrongFolderFirst(Dir(23), null, Told, null);
        Directory.CreateDirectory(Dir(46)); Assert.Equal([NotWhole, first], All());
        // nor is the mod's folder called an old one because the other has hardly more in it
        In(46, "1_-_Slot", T(77, "Slot")); Assert.Equal([NotWhole, first], All()); Assert.Contains(Notes(), n => Note.IsQuiet(n) && n.Contains(TextTable.DetailsNotWhole(Dir(46))));
    }

    [Fact]
    public void The_belts_files_come_before_the_moving_and_the_repack()
    {
        foreach (var s in new[] { TextTable.NoteWrongFolder("w", "r", Told, null), TextTable.NoteWrongFolderFirst("w", "46" + Team, Told, "23" + Team), TextTable.NoteWrongFolderFirst("w", null, Told, null) })
        {
            // (a repack would take a readme for a record of the game's)
            Assert.Contains("Leave a readme or pictures where they are.", s);
            int copy = s.IndexOf("copy files"), move = s.IndexOf("move the mod's files"), hold = s.IndexOf("don't repack"), repack = s.IndexOf("Then repack TEAMMATE_Template.data, then DataPC_patch_01.forge."); Assert.True(0 < copy && copy < move && move < hold && hold < repack, s);
        }
    }

    [Fact]
    public void A_file_that_a_repack_has_made_of_the_wrong_folder_is_to_go_too()
    {
        Right(); In(23, "1_-_A", T(11, "A", 5)); Data("23" + Team, T(11, "A", 5)); Assert.Equal(TextTable.NoteWrongFolder(Dir(23), Dir(46), Told, "23" + Team), Said()); Assert.Contains($"delete the file 23{Team}", Said());
        // beaten by another file with that ID, it is still there; and it stays wrong once the folder is gone, or has nothing new in it
        Data("1_-_Other.data", T(11, "Other")); Assert.Contains($"delete the file 23{Team}", Said()); Directory.Delete(Dir(23), true); Assert.Equal(TextTable.NoteWrongFile("23" + Team), Said());
        In(23, "1_-_B", T(12, "B")); Assert.Equal([Old, TextTable.NoteWrongFile("23" + Team)], All()); Directory.Delete(Dir(23), true); In(23, "1_-_A", T(11, "A", 5));
        // a file that has the ID is none of these: here a mod's whole TEAMMATE_Template counts, and the folder has the number of the game's own
        File.Delete(_t[$@"{P}\23{Team}"]); Data("23" + Team, [.. Whole.Recs]); File.Move(_t[$@"{P}\46{Team}"], _t[$@"{P}\5{Team}"]); Directory.Move(Dir(46), Dir(5)); Assert.Equal(TextTable.NoteWrongFolder(Dir(23), Dir(5), Told, null), Said());
    }

    [Fact]
    public void The_rest_of_an_older_unpack_isnt_to_be_moved_into_the_right_folder()
    {
        // what the right folder has too
        Right(); In(23, "1_-_B", T(12, "B")); Assert.Equal(Old, Said());
        // most of the datafile, its own record gone
        In(23, "2_-_A", T(11, "A", 7)); In(23, "3_-_C", T(13, "C", 7)); Assert.Equal(Old, Said()); File.Delete(Path.Combine(Dir(23), "3_-_C.Thing")); Assert.StartsWith("A mod's files", Said());
        // this program's own files for an older unpack; a belt mod's for a slot are only its table
        Directory.Delete(Dir(23), true); In(23, "1_-_Slot", T(Recipe.Slots[4].Table, "TP_BeltSlot05", 8)); Assert.StartsWith("A mod's files", Said()); In(23, "9_-_Tag", T(Recipe.Slots[4].Tag, "Tag")); Assert.Equal(Old, Said());
    }

    [Fact]
    public void A_few_files_with_the_datafiles_own_record_among_them_are_no_older_unpack()
    {
        // this program's files for one, copied in after a new unpack: a repack would make a TEAMMATE_Template of nothing else, which wins with its lower number
        Right(); In(23, "0_-_TEAMMATE_Template", T(Id, "TEAMMATE_Template", 7)); In(23, "1_-_A", T(11, "A", 5)); Assert.Equal(Old, Said());
        using var p = Unpacked.Forge(_t.Dir, P, null!, [])!; var notes = new List<string>(); Assert.True(Assert.Single(Unpacked.Further.All(p.Find(Id)!.File!, Whole, notes)).Counts); Assert.Empty(notes);
    }

    [Fact]
    public void An_older_unpack_with_the_datafiles_own_record_keeps_its_own_notes()
    {
        Right(); In(23, "0_-_TEAMMATE_Template", T(Id, "TEAMMATE_Template")); In(23, "1_-_A", T(11, "A", 5)); In(23, "2_-_B", T(12, "B")); Assert.Empty(Notes());
        // it isn't read for that, as it has thousands of files: one that is in use doesn't matter
        using (File.Open(Path.Combine(Dir(23), "1_-_A.Thing"), FileMode.Open, FileAccess.ReadWrite, FileShare.None)) Assert.Empty(Notes());
        // nor is a datafile of another name meant
        Directory.Delete(Dir(23), true); Put($@"{P}\Extracted\24_-_Other.data\1_-_x.Thing", Unpacked.ToFile(T(11, "A", 5))); Assert.Empty(Notes());
    }
}

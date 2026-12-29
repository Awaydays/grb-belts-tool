using GrbBelts;
using GrbBelts.Formats;
using Xunit;

namespace GrbBelts.Tests;

/// <summary>Belts beside a holster that is an item of its own: what a slot names for the pistol, and the settings files of a belt that brings all its parts at once.</summary>
public sealed class HolsterTests : IDisposable
{
    const ulong Mods = 0x777, Own = 0x778, Pouch = 0x779, Inner = 0x77A; const uint Pistol = Skeleton.PistolBone;
    readonly Temp _t = new();
    public void Dispose() => _t.Dispose();

    /// <summary>The player's files with this holster in the list of every character's skeleton parts; 0 for none.</summary>
    static Parts With(ulong holster) => new()
    {
        HolsterParts = holster == Mods ? [Mods] : [], Named = new() { [Own] = true, [Pouch] = false },
        Templates = new() { [Recipe.Team] = new Datafile { Id = Recipe.Team, Recs = [Make.Table(Recipe.SkeletonParts, "parts", [(1, Make.Skeleton)], new Make.R(0xAA, 1, [], [(1, Make.Skeleton, 100), .. holster == 0 ? Array.Empty<(uint, uint, ulong)>() : [(3u, Make.Skeleton, holster)]]))] } },
    };
    static readonly Looks Game = new(Make.Figure());
    static DatafileRecord Slot(params (uint Slot, uint Class, ulong Id)[] more) => Make.Table(Recipe.Slots[4].Table, "TP_BeltSlot05", [(1, Make.Visual), (2, Make.Sub), (3, Make.Skeleton), .. more.Select(m => (m.Slot, m.Class))],
        new Make.R(11, 1, [Make.Male], [(2, Make.Sub, Make.MaleBody), (1, Make.Visual, 0x500), (3, Make.Skeleton, Make.MaleSkeleton), .. more]), new Make.R(12, 0, [Make.Female], [(2, Make.Sub, Make.FemaleBody), (1, Make.Visual, 0x500), (3, Make.Skeleton, Make.FemaleSkeleton), .. more]));
    static string Said(DatafileRecord t) => string.Join(" | ", TemplateRecord.Cases(t.Bytes).Select(c => string.Join(" ", c.Elements.Where(e => e.Slot > 3).OrderBy(e => e.Slot).Select(e => $"{e.Slot}:{e.Id:X}"))));

    [Fact]
    public void What_stands_in_for_the_holster_is_what_every_character_has()
    {
        Assert.Equal(Recipe.ThighHolster, With(Recipe.ThighHolster).StandIn); Assert.Equal(0ul, With(0).StandIn); Assert.Equal(0ul, With(Mods).StandIn);     // one that a mod has put there stays in the list
        Assert.Equal(Recipe.ThighHolster, new Parts().StandIn);     // the list isn't there: as the game has it
    }

    [Fact]
    public void A_belt_without_a_holster_names_the_one_there_is_and_none_where_there_is_none()
    {
        var thigh = Slot((6, Make.Skeleton, Recipe.ThighHolster), (7, Make.Skeleton, Pouch)); var none = Belts.Follow(With(0), Game, thigh);
        Assert.Equal("7:779 | 7:779", Said(none)); Assert.True(TemplateRecord.HandlesPlain(none.Bytes)); Assert.Equal((thigh.Id, thigh.Name), (none.Id, none.Name));
        Assert.Same(none, Belts.Follow(With(0), Game, none)); Assert.Same(thigh, Belts.Follow(With(Recipe.ThighHolster), Game, thigh));
        // it comes back
        var back = Belts.Follow(With(Recipe.ThighHolster), Game, none); Assert.Equal(Said(thigh), Said(back)); Assert.Contains(TemplateRecord.Columns(back.Bytes), c => c is { Slot: 6, Type: Make.Skeleton }); Assert.Same(back, Belts.Follow(With(Recipe.ThighHolster), Game, back));
        // a mod's in the place of the game's: the same as none
        Assert.Equal("7:779 | 7:779", Said(Belts.Follow(With(Mods), Game, thigh)));
        // the game's at another place than its own, and that place there but empty
        Assert.Equal(" | ", Said(Belts.Follow(With(0), Game, Slot((8, Make.Skeleton, Recipe.ThighHolster))))); Assert.Equal("6:1C13D42FE7B 7:779 | 6:1C13D42FE7B 7:779", Said(Belts.Follow(With(Recipe.ThighHolster), Game, Slot((6, Make.Skeleton, 0), (7, Make.Skeleton, Pouch)))));
        // twice at one place: no table of a known form, left alone
        var twice = Slot((6, Make.Skeleton, Recipe.ThighHolster), (6, Make.Skeleton, Recipe.ThighHolster)); Assert.Same(twice, Belts.Follow(With(0), Game, twice));
        // one whose table never had the column
        var bare = Belts.Follow(With(Recipe.ThighHolster), Game, Slot()); Assert.Equal("6:1C13D42FE7B | 6:1C13D42FE7B", Said(bare)); Assert.Contains(TemplateRecord.Columns(bare.Bytes), c => c is { Slot: 6, Type: Make.Skeleton });
    }

    [Fact]
    public void A_belts_own_holster_stays_and_so_does_what_cant_be_told()
    {
        foreach (var t in new[] { Slot((6, Make.Skeleton, Own)), Slot((8, Make.Skeleton, Own)), Slot((8, Make.Visual, Own)), Slot((8, Make.Skeleton, 0x999)), Slot((8, Make.Sub, Inner)) })
            foreach (var h in new[] { Recipe.ThighHolster, 0ul, Mods }) Assert.Same(t, Belts.Follow(With(h), Game, t));
        // beside the game's at its place, a part of a holster of its own: that one stays alone where the game's is gone
        Assert.Equal("8:778 | 8:778", Said(Belts.Follow(With(0), Game, Slot((6, Make.Skeleton, Recipe.ThighHolster), (8, Make.Skeleton, Own)))));
    }

    [Fact]
    public void The_pistols_bone_goes_to_another_place_on_the_hips_and_in_the_model()
    {
        const uint root = 0x11223344, leg = 0x55667788; var x = Make.Rig(5, "Rig", (root, -1), (Choices.Hips, 0), (Pistol, 1), (leg, 1)).Bytes; float[] to = [0.1f, 0.2f, 0.3f, 0, 0, 0, 1]; var y = Skeleton.Moved(x, Choices.Hips, to)!;
        Assert.Equal(to, Make.Place(y, Pistol)); Assert.Equal(x.Length, y.Length);
        // the hips stand at (0, 0, 1) and are turned a quarter about z: x goes to y, y to -x
        Assert.Equal([-0.2f, 0.1f, 1.3f, 0, 0, 0.7071f, 0.7071f], Make.Place(y, Pistol, 0).Select(f => MathF.Round(f, 4)));
        foreach (uint other in new[] { root, Choices.Hips, leg }) foreach (int part in new[] { 0, 32 }) Assert.Equal(Make.Place(x, other, part), Make.Place(y, other, part));
        // not on the hips, farther than any holster, no rotation, no such bone, a form that isn't known
        Assert.Null(Skeleton.Moved(x, leg, to)); Assert.Null(Skeleton.Moved(x, Choices.Hips, [3, 0, 0, 0, 0, 0, 1])); Assert.Null(Skeleton.Moved(x, Choices.Hips, [0, 0, 0, 0, 0, 0, 0])); Assert.Null(Skeleton.Moved(x, Choices.Hips, [float.NaN, 0, 0, 0, 0, 0, 1]));
        Assert.Null(Skeleton.Moved(Make.Rig(5, "Rig", (root, -1), (Choices.Hips, 0)).Bytes, Choices.Hips, to)); Assert.Null(Skeleton.Moved(Make.Bones(5, "Bones", Choices.Hips, Pistol).Bytes, Choices.Hips, to)); Assert.Null(Skeleton.Moved(x[..^60], Choices.Hips, to));
    }

    void File_(string name, params string[] lines) { Directory.CreateDirectory(_t["menu"]); File.WriteAllLines(Path.Combine(_t["menu"], name + ".ini"), lines); }
    static readonly string[] Models = ["TP_Wolf", "TP_Wolf_Strap", "TP_Wolf_Strap_Old", "TP_Wolf_Holster_Hook", "TP_Wolf_Holster_NorthStar_X2", "TP_Wolf_Pistol_A", "TP_Wolf_Pistol_B", "TP_Wolf_Mag_Steel", "TP_Wolf_Mag_Steel_Clear", "TP_Wolf_Glove_AB_L", "TP_Wolf_Glove_AB_R", "TP_Wolf_Pocket_L", "TP_Wolf_Pocket_R", "TP_Wolf_Cord_Ring_Shut", "TP_Wolf_Cord_Ring_Wide", "TP_Wolf_Cord_Rope", "TP_Wolf_Badge"];
    static string Shown(Choices c, string holster) => string.Join(" ", c.With(holster, Models).Shown.Where(m => m != "TP_Wolf").Select(m => m[8..]).Order(StringComparer.Ordinal));     // (the belt itself always is)

    [Fact]
    public void Labels_that_name_no_model_are_matched_by_their_words()
    {
        File_("Holster", "# a note", "order=2", "active=North Star X2", "variant=North Star X2 | North Star X2", "variant=Falcon Belt hook | Falcon Belt hook"); File_("Strap_kind", "order=1", "active=New (soft)", "variant=New (soft) | New (soft)", "variant=Old (hard) | Old (hard)");
        File_("Magazine", "active=Steel", "variant=Steel | Steel", "variant=Steel clear | Steel clear"); File_("Left_side", "active=AB gloves", "variant=None |", "variant=AB gloves | AB gloves"); File_("Right_side", "active=None", "variant=None |", "variant=AB gloves | AB gloves");
        File_("Front", "active=Pocket", "variant=Pocket | Pocket"); File_("Under", "active=None", "variant=None |", "variant=Pocket | Pocket"); File_("Cord", "active=Rope", "variant=None | None", "variant=Rope | Rope");
        File_("Follow_TP_Wolf_Pistol_A_~1", "hidden=1", "active=On", @"show_if=Belts\Wolf\Holster:North Star X2", "variant=On | On"); File_("Follow_TP_Wolf_Pistol_B_~1", "hidden=1", "active=On", @"show_if=Belts\Wolf\Holster:Falcon Belt hook", "variant=On | On"); File_("Follow_TP_Wolf_Cord_Ring_Wide_~1", "hidden=1", "show_if=Cord:Rope", "variant=On | On");
        var c = Choices.Read(_t["menu"], Models)!; Assert.Equal(["North Star X2", "Falcon Belt hook"], c.Holsters); Assert.Null(c.Place("North Star X2", out bool said)); Assert.False(said);
        Assert.Equal("Badge Cord_Ring_Wide Cord_Rope Glove_AB_L Holster_NorthStar_X2 Mag_Steel Pistol_A Pocket_L Pocket_R Strap", Shown(c, "North Star X2"));
        Assert.Equal("Badge Cord_Ring_Wide Cord_Rope Glove_AB_L Holster_Hook Mag_Steel Pistol_B Pocket_L Pocket_R Strap", Shown(c, "Falcon Belt hook"));
        Assert.Equal(["TP_Wolf_Pocket_L", "TP_Wolf_Pocket_R"], c.With("North Star X2", Models).Unsure);       // on the front or under it: the files don't say
    }

    [Fact]
    public void Models_named_in_the_files_are_taken_by_their_names_and_rules()
    {
        File_("My holster", "active=B", "variant=A | A~TP_Wolf_Holster_Hook", "variant=B | B~TP_Wolf_Holster_NorthStar_X2, B~TP_Wolf_Pistol_A, B~TP_Wolf_Pistol_B", "part=B~TP_Wolf_Pistol_A | show_if=Strap:Old", "part=B~TP_Wolf_Pistol_B | hide_if=Strap:Old", "bone=A | 0xA33F821D=Hips,0.1,0.2,0.3,0,0,0,1", "bone=B | 0x11111111=Hips,1,1,1,0,0,0,1", "bone=B | 0xA33F821D=Hips,x,2,3,0,0,0,1");
        File_("Strap", "default=New", "variant=New | New~TP_Wolf_Strap", "variant=Old | Old~TP_Wolf_Strap_Old");
        var c = Choices.Read(_t["menu"], Models)!; Assert.Equal(["B", "A"], c.Holsters); Assert.Equal([0.1f, 0.2f, 0.3f, 0, 0, 0, 1], c.Place("A", out _)!); Assert.Null(c.Place("B", out bool said)); Assert.True(said);     // a place that can't be read is said, not swallowed
        Assert.Contains("Holster_NorthStar_X2", Shown(c, "B")); Assert.Contains("Pistol_B", Shown(c, "B")); Assert.DoesNotContain("Pistol_A", Shown(c, "B")); Assert.DoesNotContain("Strap_Old", Shown(c, "B")); Assert.DoesNotContain("Pistol", Shown(c, "A")); Assert.Empty(c.With("A", Models).Unsure);
    }

    static string Of(Choices? c, string holster, params string[] models) => c is null || c.Holsters.Count == 0 ? "no choices" : string.Join(" ", c.With(holster, models).Shown.Select(m => m[3..]).Order(StringComparer.Ordinal));

    [Theory]
    // a label that is only the word belt, and one that leads nowhere
    [InlineData("Belt|Drop leg", "", "TP_WolfBelt TP_WolfBelt_Holster_DropLeg TP_WolfBelt_Holster_Belt TP_WolfBelt_Pouch", "Drop leg", "WolfBelt WolfBelt_Holster_DropLeg WolfBelt_Pouch")]
    [InlineData("Leather belt loop|Drop leg|Hook", "", "TP_WolfBelt TP_WolfBelt_Holster_DropLeg TP_WolfBelt_Hook TP_WolfBelt_Pouch", "Drop leg", "WolfBelt WolfBelt_Holster_DropLeg WolfBelt_Pouch")]
    // letters and short words that are in many names
    [InlineData("Clip|Hook", "active=M|variant=S \\| S|variant=M \\| M|variant=L \\| L", "TP_WolfBelt TP_WolfBelt_Strap TP_WolfBelt_Tool TP_WolfBelt_Pouch_Large TP_WolfBelt_Clip TP_WolfBelt_Hook", "Clip", "WolfBelt WolfBelt_Clip WolfBelt_Pouch_Large WolfBelt_Strap WolfBelt_Tool")]
    [InlineData("Clip|Hook", "active=Off|variant=Off \\||variant=On \\| On", "TP_WolfBelt TP_WolfBelt_CarbonBuckle TP_WolfBelt_Radio TP_WolfBelt_Clip TP_WolfBelt_Hook", "Clip", "WolfBelt WolfBelt_CarbonBuckle WolfBelt_Clip WolfBelt_Radio")]
    [InlineData("Clip|Hook", "active=M|variant=M \\| M|variant=L \\| L", "TP_WolfBelt TP_WolfBelt_Pocket_L TP_WolfBelt_Clip TP_WolfBelt_Hook", "Clip", "WolfBelt WolfBelt_Clip WolfBelt_Pocket_L")]
    [InlineData("Clip|Hook", "", "TP_WolfBelt TP_WolfBelt_EclipsePatch TP_WolfBelt_Clip TP_WolfBelt_Hook", "Hook", "WolfBelt WolfBelt_EclipsePatch WolfBelt_Hook")]
    // no name says belt, and a label for a part that isn't there; a holster whose name says belt; one word in common with something else; a model that is named, and isn't there
    [InlineData("Clip|Hook|Drop leg", "", "TP_WarRig TP_WarRig_Clip TP_WarRig_Hook TP_WarRig_Radio", "Clip", "WarRig WarRig_Clip WarRig_Radio")]
    [InlineData("Belt loop|Drop leg", "", "TP_Wolf_Strap TP_Wolf_Holster_BeltLoop TP_Wolf_Holster_DropLeg TP_Wolf_Radio", "Drop leg", "no choices")]
    [InlineData("Safe black|Hook", "", "TP_WolfBelt TP_WolfBelt_Holster_STU TP_WolfBelt_Holster_Hook TP_WolfBelt_Radio_Black", "Hook", "WolfBelt WolfBelt_Holster_Hook WolfBelt_Radio_Black")]
    [InlineData("Clip|Hook", "active=None|variant=None \\||variant=Radio \\| Radio~TP_FoxBelt_Radio", "TP_WolfBelt TP_WolfBelt_Clip TP_WolfBelt_Hook TP_WolfBelt_Radio", "Clip", "WolfBelt WolfBelt_Clip WolfBelt_Radio")]
    // one part with a short name of its own, with the word belt and without; all names of one length; a file named after the belt; a choice between On and None whose labels say nothing
    [InlineData("Belt|Drop leg", "", "TP_BattleBelts_Brand_WolfBelt TP_BattleBelts_Brand_WolfBelt_Holster_DropLeg TP_BattleBelts_Brand_WolfBelt_Holster_Belt TP_BattleBelts_Brand_WolfBelt_Pouch TP_Radio", "Drop leg", "BattleBelts_Brand_WolfBelt BattleBelts_Brand_WolfBelt_Holster_DropLeg BattleBelts_Brand_WolfBelt_Pouch Radio")]
    [InlineData("Clip|Hook|Drop leg", "", "TP_WarRig TP_WarRig_Clip TP_WarRig_Hook TP_Radio", "Clip", "Radio WarRig WarRig_Clip")]
    [InlineData("Belt loop|Drop leg", "", "TP_Wolf_Main TP_Wolf_BeltLoop TP_Wolf_DropLeg TP_Wolf_Radio", "Drop leg", "no choices")]
    // which is the belt can't be told: no version that may lack it
    [InlineData("Belt|Drop leg", "", "TP_WolfBelt TP_DropLeg TP_Radio TP_Pouch", "Drop leg", "no choices")]
    [InlineData("Rig|Hook", "", "TP_WarRig TP_WarRig_Hook TP_Radio TP_Pouch TP_Flag", "Hook", "no choices")]
    [InlineData("Clip|Hook", "active=On|variant=None \\| None|variant=On \\| On", "TP_WolfBelt TP_WolfBelt_Clip TP_WolfBelt_Hook TP_WolfBelt_More", "Clip", "WolfBelt WolfBelt_Clip WolfBelt_More")]
    [InlineData("Clip|Hook", "active=Shown|variant=Hidden \\| Hidden|variant=Shown \\| Shown", "TP_WolfBelt TP_WolfBelt_Clip TP_WolfBelt_Hook TP_WolfBelt_More", "Clip", "WolfBelt WolfBelt_Clip WolfBelt_More")]
    [InlineData("Rig|Hook", "", "TP_WarRig TP_WarRig_Clip TP_WarRig_Hook TP_Radio", "Hook", "no choices")]
    public void A_part_is_only_left_out_when_the_words_are_its_own(string holsters, string more, string models, string holster, string shown)
    {
        File_("Holster", [.. holsters.Split('|').Select(h => $"variant={h} | {h}")]); if (more != "") File_("More", more.Replace("\\|", "\x01").Split('|').Select(l => l.Replace('\x01', '|')).ToArray());
        Assert.Equal(shown, Of(Choices.Read(_t["menu"], models.Split(' ')), holster, models.Split(' ')));
    }

    [Fact]
    public void A_hidden_file_for_a_part_that_isnt_there_takes_no_other()
    {
        string[] m = ["TP_WolfBelt", "TP_WolfBelt_Clip", "TP_WolfBelt_Hook", "TP_WolfBelt_Ring"]; File_("Holster", "variant=Clip | Clip", "variant=Hook | Hook"); foreach (var f in new[] { "Flag_~1", "Ring_LOD0_~12" }) File_("Follow_TP_WolfBelt_" + f, "hidden=1", "show_if=Holster:Clip", "variant=On | On");
        Assert.Equal("WolfBelt WolfBelt_Hook", Of(Choices.Read(_t["menu"], m), "Hook", m)); Assert.Equal("WolfBelt WolfBelt_Clip WolfBelt_Ring", Of(Choices.Read(_t["menu"], m), "Clip", m));
    }

    /// <summary>The usual form of a pistol that follows the holster: a file that offers nothing, with a rule for each of its parts.</summary>
    [Theory, InlineData("", ""), InlineData("_LOD0", ""), InlineData("", "_LOD0"), InlineData("_LOD0", "_LOD0")]
    public void Each_part_of_a_file_goes_by_its_own_rule(string inTable, string inMenu)
    {
        string[] m = [.. new[] { "", "_DropLeg", "_Hook", "_Pistol_DropLeg", "_Pistol_Hook", "_Ring", "_Ring_Old" }.Select(n => "TP_WolfBelt" + n + inTable)]; string L(string n) => $"{n}~TP_WolfBelt_{n}{inMenu}"; string Shown(string h) => string.Join(" ", Of(Choices.Read(_t["menu"], m), h, m).Replace("_LOD0", "").Replace("WolfBelt_", "").Split(' ').Order(StringComparer.Ordinal));
        File_("Holster", "variant=DropLeg | " + L("DropLeg"), "variant=Hook | " + L("Hook"));
        foreach (bool hidden in new[] { true, false })
        {
            File_("Pistol", hidden ? "hidden=1" : "order=9", "active=Both", $"variant=Both | {L("Pistol_DropLeg")}, {L("Pistol_Hook")}", $"part={L("Pistol_DropLeg")} | show_if=Belts\\Wolf\\Holster:DropLeg", $"part={L("Pistol_Hook")} | hide_if=Belts\\Wolf\\Holster:DropLeg");
            // what a hidden file hasn't picked is never shown; and one named by its file's name
            File_("Ring", hidden ? "hidden=1" : "order=9", "active=New", "variant=New | " + L("Ring"), "variant=Old | " + L("Ring_Old"));
            Assert.Equal("Hook Pistol_Hook Ring WolfBelt", Shown("Hook")); Assert.Equal("DropLeg Pistol_DropLeg Ring WolfBelt", Shown("DropLeg"));
        }
        File.Delete(Path.Combine(_t["menu"], "Ring.ini")); File_($"Follow_TP_WolfBelt_Ring_Old{inMenu}_~1", "hidden=1", "show_if=Holster:Hook", "variant=On | On"); Assert.Equal("Hook Pistol_Hook Ring Ring_Old WolfBelt", Shown("Hook")); Assert.Equal("DropLeg Pistol_DropLeg Ring WolfBelt", Shown("DropLeg"));
    }

    [Fact]
    public void A_plain_label_beside_the_authors_exact_ones_counts_too()
    {
        string[] m = ["TP_WolfBelt", "TP_WolfBelt_Hook", "TP_WolfBelt_DropLeg", "TP_WolfBelt_Hook_Pistol", "TP_WolfBelt_DropLeg_Pistol", "TP_WolfBelt_Light", "TP_WolfBelt_Light_Cable", "TP_WolfBelt_Ring"];
        File_("Holster", "active=Hook", "variant=Hook | Hook~TP_WolfBelt_Hook_Pistol, Hook", "variant=Drop leg | Drop leg~TP_WolfBelt_DropLeg_Pistol, Drop leg"); File_("Light", "active=None", "variant=None |", "variant=Light | Light~TP_WolfBelt_Light_Cable, Light");
        // a file that offers nothing and has nothing picked shows nothing
        File_("Follow_TP_WolfBelt_Ring_~1", "hidden=1", "active=None", "show_if=Holster:Hook", "variant=None |", "variant=On | On");
        var c = Choices.Read(_t["menu"], m); Assert.Equal("WolfBelt WolfBelt_Hook WolfBelt_Hook_Pistol", Of(c, "Hook", m)); Assert.Equal("WolfBelt WolfBelt_DropLeg WolfBelt_DropLeg_Pistol", Of(c, "Drop leg", m));
        // two rules for one part: both have to hold
        File_("Light", "active=On", "variant=On | On~TP_WolfBelt_Light", "part=On~TP_WolfBelt_Light | hide_if=Holster:Hook", "part=On~TP_WolfBelt_Light | hide_if=Holster:Other"); c = Choices.Read(_t["menu"], m); Assert.DoesNotContain("TP_WolfBelt_Light", c!.With("Hook", m).Shown); Assert.Contains("TP_WolfBelt_Light", c.With("Drop leg", m).Shown);
    }

    [Fact]
    public void Names_with_a_colon_short_labels_and_labels_said_twice()
    {
        string[] m = ["TP_WolfBelt", "TP_WolfBelt_Hook", "TP_WolfBelt_Clip", "TP_WolfBelt_X2", "TP_WolfBelt_Star_Pistol", "TP_WolfBelt_X2_Pistol", "TP_WolfBelt_Clip_Pistol", "TP_WolfBelt_Strap"];
        // a colon in a holster's name: the rule still means that holster
        File_("Holster", "variant=Star: XYZ | S~TP_WolfBelt_Clip", "variant=Hook | H~TP_WolfBelt_Hook"); File_("Follow_TP_WolfBelt_Star_Pistol_~1", "hidden=1", @"show_if=Belts\Wolf\Holster:Star: XYZ", "variant=On | On");
        var c = Choices.Read(_t["menu"], m)!; Assert.Contains("TP_WolfBelt_Star_Pistol", c.With("Star: XYZ", m).Shown); Assert.DoesNotContain("TP_WolfBelt_Star_Pistol", c.With("Hook", m).Shown);
        // a slash in it, too
        Directory.Delete(_t["menu"], true); File_("Holster", "variant=AB/XYZ | S~TP_WolfBelt_Clip", "variant=Hook | H~TP_WolfBelt_Hook"); File_("Follow_TP_WolfBelt_Star_Pistol_~1", "hidden=1", @"show_if=Belts\Wolf\Holster:AB/XYZ", "variant=On | On");
        c = Choices.Read(_t["menu"], m)!; Assert.Contains("TP_WolfBelt_Star_Pistol", c.With("AB/XYZ", m).Shown); Assert.DoesNotContain("TP_WolfBelt_Star_Pistol", c.With("Hook", m).Shown);
        // a label that says no more than another one of the same choice
        Directory.Delete(_t["menu"], true); File_("Holster", "variant=Hook | P~TP_WolfBelt_Star_Pistol, Hook plate, Hook", "variant=Clip | P~TP_WolfBelt_Clip_Pistol, Clip"); Assert.Equal(["Hook", "Clip"], Choices.Read(_t["menu"], [.. m.Where(x => x != "TP_WolfBelt_Hook"), "TP_WolfBelt_Hook_Plate"])!.Holsters);
        // beside an exact label one that is too short to tell, or a second one that leads nowhere: not all of that holster is known
        Directory.Delete(_t["menu"], true); File_("Holster", "variant=X2 | P~TP_WolfBelt_X2_Pistol, X2", "variant=Hook | Hook", "variant=Clip | P~TP_WolfBelt_Clip_Pistol, Clip", "variant=Strap | P~TP_WolfBelt_Star_Pistol, Strap, Weird"); Assert.Equal(["Hook", "Clip"], Choices.Read(_t["menu"], m)!.Holsters);
        // one choice's labels that say the same are one choice
        Directory.Delete(_t["menu"], true); File_("Holster", "variant=Hook | Hook, Hooks", "variant=Clip | Clip"); c = Choices.Read(_t["menu"], m)!; Assert.Equal(["Hook", "Clip"], c.Holsters); Assert.Empty(c.With("Hook", m).Unsure);
        // a strap that is on or off, with a place for the pistol, isn't the choice of a holster
        Directory.Delete(_t["menu"], true); File_("Strap", "variant=On | S~TP_WolfBelt_Strap", "variant=None |", "bone=On | 0xA33F821D=Hips,0.1,0,0,0,0,0,1"); c = Choices.Read(_t["menu"], m)!; Assert.Empty(c.Holsters); Assert.True(c.MovesPistol);
    }

    [Fact]
    public void Thousands_of_plain_labels_beside_exact_ones_are_read_in_no_time()
    {
        string many = string.Join(", ", Enumerable.Range(0, 98).Select(i => $"w{i:X2}")); File_("Holster", [.. Enumerable.Range(0, 60).Select(i => $"variant=V{i} | P~TP_P{i}, {many}")]); string[] big = ["TP_WolfBelt", .. Enumerable.Range(0, 60).Select(i => $"TP_P{i}")];
        var w = System.Diagnostics.Stopwatch.StartNew(); Assert.Empty(Choices.Read(_t["menu"], big)!.Holsters); Assert.True(w.Elapsed.TotalSeconds < 6, $"{w.Elapsed}");
    }

    [Fact]
    public void Two_menus_in_one_download_are_kept_apart()
    {
        void Menu(string dir, string belt, params string[] lines) { Directory.CreateDirectory(_t[dir]); File.WriteAllLines(Path.Combine(_t[dir], "Holster.ini"), [$"variant=Clip | Clip~TP_{belt}Belt_Clip", $"variant=Hook | Hook~TP_{belt}Belt_Hook", .. lines]); }
        string[] M(string b) => [$"TP_{b}Belt", $"TP_{b}Belt_Clip", $"TP_{b}Belt_Hook"]; Menu(@"m\Fox", "Fox", "bone=Clip | 0xA33F821D=Hips,0.1,0,0,0,0,0,1"); Menu(@"m\Wolf", "Wolf", "bone=Clip | 0xA33F821D=hips,0.2,0,0,0,0,0,1");
        foreach (var (b, at) in new[] { ("Fox", 0.1f), ("Wolf", 0.2f) }) { var c = Choices.Read(_t["m"], M(b))!; Assert.Equal($"{b}Belt {b}Belt_Clip", Of(c, "Clip", M(b))); Assert.Equal($"{b}Belt {b}Belt_Hook", Of(c, "Hook", M(b))); Assert.Equal(at, c.Place("Clip", out _)![0]); }
        // a copy of a menu changes nothing; two different ones that fit alike: nobody knows
        Menu(@"m\Copy of Fox", "Fox", "bone=Clip | 0xA33F821D=Hips,0.1,0,0,0,0,0,1"); Assert.Equal("FoxBelt FoxBelt_Clip", Of(Choices.Read(_t["m"], M("Fox")), "Clip", M("Fox"))); Menu(@"m\Fox v2", "Fox"); var two = Choices.Read(_t["m"], M("Fox"))!; Assert.Empty(two.Holsters); Assert.True(two.MovesPistol);
        // a file above two menus doesn't make them one; a belt without a menu doesn't get the other's
        Directory.Delete(_t["m"], true); Menu(@"m\Fox", "Fox", "bone=Clip | 0xA33F821D=Hips,0.1,0,0,0,0,0,1"); Assert.Null(Choices.Read(_t["m"], M("Wolf"))); Assert.Null(Choices.Read(_t["m"], ["TP_WolfBelt", "TP_WolfBelt_Holster_Clip", "TP_WolfBelt_Holster_Hook", "TP_WolfBelt_Radio", "TP_WolfBelt_Strap", "TP_WolfBelt_Ring"])); Menu(@"m\Wolf", "Wolf", "bone=Clip | 0xA33F821D=Hips,0.2,0,0,0,0,0,1"); File.WriteAllLines(_t[@"m\General.ini"], ["variant=On | On"]);
        foreach (var (b, at) in new[] { ("Fox", 0.1f), ("Wolf", 0.2f) }) { var c = Choices.Read(_t["m"], M(b))!; Assert.Equal($"{b}Belt {b}Belt_Hook", Of(c, "Hook", M(b))); Assert.Equal(at, c.Place("Clip", out _)![0]); }
        // a rule means the holster of its own menu
        File.WriteAllLines(_t[@"m\Wolf\Follow_TP_WolfBelt_Ring.ini"], ["hidden=1", "show_if=Holster:Hook"]); Assert.Equal("WolfBelt WolfBelt_Hook WolfBelt_Ring", Of(Choices.Read(_t["m"], [.. M("Wolf"), "TP_WolfBelt_Ring"]), "Hook", [.. M("Wolf"), "TP_WolfBelt_Ring"]));
        // a folder below belongs to the nearest menu above it
        Directory.CreateDirectory(_t[@"m\Wolf\Extra"]); File.WriteAllLines(_t[@"m\Wolf\Extra\Flag.ini"], ["active=None", "variant=None |", "variant=Flag | Flag~TP_WolfBelt_Flag"]); Assert.Equal("WolfBelt WolfBelt_Hook", Of(Choices.Read(_t["m"], [.. M("Wolf"), "TP_WolfBelt_Flag"]), "Hook", [.. M("Wolf"), "TP_WolfBelt_Flag"]));
        // a menu's folders below it are part of it
        Directory.Delete(_t["m"], true); Menu(@"m\Wolf", "Wolf"); Directory.CreateDirectory(_t[@"m\Wolf\Extra"]); File.WriteAllLines(_t[@"m\Wolf\Extra\Flag.ini"], ["active=None", "variant=None |", "variant=Flag | Flag~TP_WolfBelt_Flag"]); Assert.Equal("WolfBelt WolfBelt_Hook", Of(Choices.Read(_t["m"], [.. M("Wolf"), "TP_WolfBelt_Flag"]), "Hook", [.. M("Wolf"), "TP_WolfBelt_Flag"]));
    }

    [Fact]
    public void Odd_names_and_files_are_lived_with()
    {
        string[] m = ["__", "TP_WolfBelt", "TP_WolfBelt_Clip", "TP_WolfBelt_Hook"]; Directory.CreateDirectory(_t["menu"]); Assert.Null(Choices.Read(_t["menu"], m));
        // the holster's own file tied to another choice; a name with signs no window can show, and a long one
        File_("Holster", "show_if=Kind:Hard", "variant=Clip | Clip", "variant=Ho\u001bok | Hook", $"variant={new string('x', 300)} | Nothing"); File_("Kind", "active=Soft", "variant=Soft |", "variant=Hard |");
        var c = Choices.Read(_t["menu"], m)!; Assert.Equal(["Clip", "Ho ok"], c.Holsters); Assert.Equal(["TP_WolfBelt", "TP_WolfBelt_Clip", "__"], c.With("Clip", m).Shown.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_files_may_be_written_in_other_ways()
    {
        string[] m = ["TP_WolfBelt", "TP_WolfBelt_Clip", "TP_WolfBelt_Hook", "TP_WolfBelt_Hook_Pistol", "TP_WolfBelt_Ring", "TP_WolfBelt_Tall"];
        // another file with a place for the pistol stands in front; the place before its holster; small letters; two labels for one holster; a hidden file with nothing but its rule
        File_("Height", "order=1", "active=Low", "variant=Low |", "variant=High | Tall", "bone=High | 0xA33F821D=Hips,0.5,0,0,0,0,0,1"); File_("Holster", "order=2", "bone=Mount one | 0xA33F821D=Hips,0.1,0,0,0,0,0,1", "variant=Mount one | Mount one~tp_wolfbelt_clip", "variant=Mount two | Hook, Hook pistol"); File_("Follow_TP_WolfBelt_Ring", "hidden=1", "show_if=Holster:Mount two");
        var c = Choices.Read(_t["menu"], m)!; Assert.Equal(["Mount one", "Mount two"], c.Holsters); Assert.Equal(0.1f, c.Place("Mount one", out _)![0]); Assert.Equal("WolfBelt WolfBelt_Clip", Of(c, "Mount one", m)); Assert.Equal("WolfBelt WolfBelt_Hook WolfBelt_Hook_Pistol WolfBelt_Ring", Of(c, "Mount two", m));
    }

    [Fact]
    public void The_belts_own_words_in_a_files_name_let_it_guess_nothing()
    {
        File_("Belt holster", "variant=Safe black | Safe black", "variant=Hook | Hook"); string[] m = ["TP_WolfBelt", "TP_WolfBelt_Holster_STU", "TP_WolfBelt_Holster_Hook", "TP_WolfBelt_Radio_Black"];
        Assert.Equal("no choices", Of(Choices.Read(_t["menu"], m), "Hook", m));
        File.Delete(Path.Combine(_t["menu"], "Belt holster.ini")); File_("Holster", "variant=Safe black | Safe black", "variant=Hook | Hook"); Assert.Equal("WolfBelt WolfBelt_Holster_Hook WolfBelt_Radio_Black", Of(Choices.Read(_t["menu"], m), "Hook", m));
    }

    [Fact]
    public void A_belt_in_two_kinds_whose_maker_says_belt_in_every_name()
    {
        string[] m = [.. new[] { "Belt_Band", "Belt_Band_Old", "Holster_BeltLoop", "Holster_Star", "Cord_Shut", "Cord_Rope", "Radio", "Pocket" }.Select(n => "TP_BattleBelts_Brand_WolfBelt_" + n)]; string Shown(string h) => string.Join(" ", Choices.Read(_t["menu"], m)!.With(h, m).Shown.Select(n => n[30..]).Order(StringComparer.Ordinal));
        File_("Holster", "active=Star", "variant=Star | Star", "variant=Falcon belt loop | Falcon belt loop"); File_("Belt_Version", "active=New (soft)", "variant=New (soft) | New (soft)", "variant=Old (hard) | Old (hard)"); File_("Cord", "active=Rope", "variant=None | None", "variant=Rope | Rope");
        Assert.Equal("Belt_Band Cord_Rope Holster_Star Pocket Radio", Shown("Star")); Assert.Equal("Belt_Band Cord_Rope Holster_BeltLoop Pocket Radio", Shown("Falcon belt loop"));
        // the other kind, as the author has it
        File_("Belt_Version", "active=Old (hard)", "variant=New (soft) | New (soft)", "variant=Old (hard) | Old (hard)"); Assert.Equal("Belt_Band_Old Cord_Rope Holster_Star Pocket Radio", Shown("Star"));
    }

    [Fact]
    public void Another_belts_menu_isnt_taken_for_one_plain_label()
    {
        File_("Holster", "variant=Clip | Clip~TP_FoxBelt_Clip", "variant=Hook | Hook~TP_FoxBelt_Hook", "bone=Clip | 0xA33F821D=Hips,0.1,0,0,0,0,0,1"); File_("Radio", "active=None", "variant=None |", "variant=Radio | Radio");
        Assert.Empty(Choices.Read(_t["menu"], ["TP_WolfBelt", "TP_WolfBelt_Clip", "TP_WolfBelt_Radio"])!.Holsters);
        // nor one with plain labels only: none of its holsters is this belt's
        Directory.Delete(_t["menu"], true); File_("Holster", "variant=Clip | Clip", "variant=Hook | Hook", "bone=Clip | 0xA33F821D=Hips,0.1,0,0,0,0,0,1"); File_("Radio", "variant=Radio | Radio"); Assert.Empty(Choices.Read(_t["menu"], ["TP_WolfBelt", "TP_WolfBelt_Radio", "TP_WolfBelt_Pouch"])!.Holsters);
    }

    [Fact]
    public void The_pistols_place_is_the_holsters_or_that_is_said()
    {
        string[] m = ["TP_WolfBelt", "TP_WolfBelt_Clip", "TP_WolfBelt_Hook", "TP_WolfBelt_Tall", "TP_WolfBelt_Dye_Black"]; const string at = "0xA33F821D=Hips,0.1,0,0,0,0,0,1";
        // two files called holster: the one with the places
        File_("Holster colour", "order=1", "variant=Dye black | Dye black", "variant=Tan | Tan"); File_("Holster", "order=2", "variant=Clip | Clip", "variant=Hook | Hook", "bone=Clip | " + at); var c = Choices.Read(_t["menu"], m)!; Assert.Equal(["Clip", "Hook"], c.Holsters); Assert.NotNull(c.Place("Clip", out _));
        // the places belong to another choice: not used, and said
        Directory.Delete(_t["menu"], true); File_("Height", "active=High", "variant=High | Tall", "variant=Low |", "bone=High | " + at); File_("Holster", "variant=Clip | Clip", "variant=Hook | Hook"); c = Choices.Read(_t["menu"], m)!; Assert.Equal(["Clip", "Hook"], c.Holsters); Assert.Null(c.Place("Clip", out bool said)); Assert.True(said);
        // one of the holsters has a place, and another choice has one too, be it one that offers nothing to pick: said with either
        File_("Holster", "variant=Clip | Clip", "variant=Hook | Hook", "bone=Clip | " + at); c = Choices.Read(_t["menu"], m)!; Assert.NotNull(c.Place("Clip", out said)); Assert.True(said); Assert.Null(c.Place("Hook", out said)); Assert.True(said);
        File_("Height", "hidden=1", "show_if=Holster:Clip", "variant=On | On", "bone=On | " + at); c = Choices.Read(_t["menu"], m)!; Assert.NotNull(c.Place("Clip", out said)); Assert.True(said); File.Delete(Path.Combine(_t["menu"], "Height.ini")); c = Choices.Read(_t["menu"], m)!; Assert.NotNull(c.Place("Clip", out said)); Assert.False(said);
        // another file with holster in its name and a place, beside the holsters' own without
        File_("Holster", "variant=Clip | Clip", "variant=Hook | Hook"); File_("Holster light", "variant=On | Tall~TP_WolfBelt_Tall", "bone=On | " + at); c = Choices.Read(_t["menu"], m)!; Assert.Equal(["Clip", "Hook"], c.Holsters); Assert.Null(c.Place("Clip", out said)); Assert.True(said);
        // long names that only differ at their ends
        string a = "Drop leg mount with a long strap for light", x = a + " B"; Directory.Delete(_t["menu"], true); File_("Holster", $"variant={a} A | A~TP_WolfBelt_Clip", $"variant={x} | B~TP_WolfBelt_Hook", $"bone={a} A | {at}", $"bone={x} | {at.Replace("0.1", "0.2")}"); c = Choices.Read(_t["menu"], m)!; Assert.Equal([$"{a} A", x], c.Holsters); Assert.Equal(0.2f, c.Place(x, out _)![0]);
        // a holster that a rule of the author's hides isn't offered
        Directory.Delete(_t["menu"], true); File_("Strap", "active=Soft", "variant=Soft |", "variant=Hard |"); File_("Holster", "variant=Clip | Clip~TP_WolfBelt_Clip", "variant=Hook | Hook~TP_WolfBelt_Hook", "part=Hook~TP_WolfBelt_Hook | show_if=Strap:Hard"); Assert.Equal(["Clip"], Choices.Read(_t["menu"], m)!.Holsters);
        // names that end in their level of detail
        Directory.Delete(_t["menu"], true); File_("Holster", "variant=Clip | Clip", "variant=Hook | Hook"); m = [.. m.Select(n => n + "_LOD0")]; Assert.Equal("WolfBelt_Clip_LOD0 WolfBelt_Dye_Black_LOD0 WolfBelt_LOD0 WolfBelt_Tall_LOD0", Of(Choices.Read(_t["menu"], m), "Clip", m));
    }

    /// <summary>Menus and names of all kinds, by what a version may have.</summary>
    [Theory]
    // something for belts whose name stands first in the table; the belt is never one of the holsters (the keeper goes with the word "belt", and the window names it)
    [InlineData("Drop leg|Belt", "", "TP_Belt_Keeper TP_Wolf_Belt TP_Wolf_Belt_Holster_DropLeg TP_Wolf_Belt_Holster_Belt TP_Strap TP_Radio TP_Pouch_L", "Drop leg", "Pouch_L Radio Strap Wolf_Belt Wolf_Belt_Holster_DropLeg")]
    // parts the menu has off stay off, also when their names say belt; and so do the other holsters
    [InlineData("Belt loop|Drop leg|Hook", "", "TP_WolfBelt TP_Wolf_BeltLoop TP_Wolf_DropLeg TP_Wolf_Hook TP_Wolf_Pouch", "Hook", "WolfBelt Wolf_Hook Wolf_Pouch")]
    [InlineData("Clip|Hook", "Extras:active=None|variant=None \\||variant=Belt keeper \\| Belt keeper", "TP_WolfBelt TP_Wolf_BeltKeeper TP_Wolf_Clip TP_Wolf_Hook TP_Wolf_Pouch", "Hook", "WolfBelt Wolf_Hook Wolf_Pouch")]
    [InlineData("Drop leg|Hook", "Belt_Version:active=Soft|variant=Soft \\| Soft|variant=Hard \\| Hard", "TP_SoftBelt TP_HardBelt TP_Holster_Hook TP_Holster_DropLeg TP_Radio_Small", "Hook", "Holster_Hook Radio_Small SoftBelt")]
    // a holster this belt hasn't got, and another belt's menu of which one label fits
    [InlineData("Hook|Drop leg", "", "TP_WolfBelt TP_WolfBelt_Holster_Hook TP_WolfBelt_Radio", "Drop leg", "no choices")]
    [InlineData("Drop leg|Hook|Clip", "", "TP_WolfBelt TP_WolfBelt_Holster_DropLeg TP_WolfBelt_Radio", "Drop leg", "no choices")]
    public void A_version_has_the_belt_its_holster_and_nothing_that_is_off(string holsters, string more, string models, string holster, string shown)
    {
        File_("Holster", [.. holsters.Split('|').SelectMany(h => new[] { $"variant={h} | {h}", $"bone={h} | 0xA33F821D=Hips,0.1,0,0,0,0,0,1" })]);
        if (more != "") File_(more.Split(':')[0], more[(more.IndexOf(':') + 1)..].Replace("\\|", "\x01").Split('|').Select(l => l.Replace('\x01', '|')).ToArray());
        Assert.Equal(shown, Of(Choices.Read(_t["menu"], models.Split(' ')), holster, models.Split(' ')));
    }

    [Fact]
    public void Which_file_is_the_holsters_and_what_its_name_says()
    {
        const string at = "0xA33F821D=Hips,0.1,0,0,0,0,0,1"; string[] m = ["TP_WolfBelt", "TP_WolfBelt_Clip", "TP_WolfBelt_Hook", "TP_WolfBelt_Dye_Black", "TP_WolfBelt_Dye_Tan"];
        // none is called just "Holster": the one with the places; none says holster at all: the one with places and models of this belt
        File_("Holster colour", "order=1", "variant=Black | Black", "variant=Tan | Tan"); File_("Belt holster", "order=2", "variant=Clip | Clip", "variant=Hook | Hook", "bone=Clip | " + at); Assert.Equal(["Clip", "Hook"], Choices.Read(_t["menu"], m)!.Holsters);
        Directory.Delete(_t["menu"], true); File_("Height", "order=1", "variant=High |", "variant=Low |", "bone=High | " + at); File_("Mount", "order=2", "variant=Clip | Clip", "variant=Hook | Hook", "bone=Clip | " + at); Assert.Equal(["Clip", "Hook"], Choices.Read(_t["menu"], m)!.Holsters);
        // a file called just "Holster" that picks its colour, beside the one that has the holsters with their places
        Directory.Delete(_t["menu"], true); File_("Holster", "variant=Black | Black~TP_WolfBelt_Dye_Black", "variant=Tan | Tan~TP_WolfBelt_Dye_Tan"); File_("Holster type", "variant=Clip | Clip~TP_WolfBelt_Clip", "variant=Hook | Hook~TP_WolfBelt_Hook", "bone=Clip | " + at, "bone=Hook | " + at); Assert.Equal(["Clip", "Hook"], Choices.Read(_t["menu"], m)!.Holsters);
        // one of two holsters is hidden by a rule: the other can be picked all the same. The place of one that isn't there: said
        Directory.Delete(_t["menu"], true); File_("Strap", "active=Soft", "variant=Soft |", "variant=Hard |"); File_("Holster", "variant=Clip | Clip", "variant=Hook | Hook", "part=Hook~TP_WolfBelt_Hook | show_if=Strap:Hard", "bone=Clip mount | " + at); var c = Choices.Read(_t["menu"], m)!; Assert.Equal(["Clip"], c.Holsters); Assert.Null(c.Place("Clip", out bool off)); Assert.True(off);
        // the menu's names without the level of detail
        Directory.Delete(_t["menu"], true); File_("Holster", "variant=Clip | Clip~TP_WolfBelt_Clip", "variant=Hook | Hook~TP_WolfBelt_Hook"); Assert.Equal(["Clip", "Hook"], Choices.Read(_t["menu"], [.. m.Select(n => n + "_LOD0")])!.Holsters);
        // the belt's own name in a file's name doesn't make every part a holster
        Directory.Delete(_t["menu"], true); File_("Wolf holster", "variant=Safe black | Safe black", "variant=Hook | Hook", "variant=Clip | Clip"); m = ["TP_WolfBelt", "TP_WolfBelt_Holster_STU", "TP_WolfBelt_Holster_Hook", "TP_WolfBelt_Holster_Clip", "TP_WolfBelt_Radio_Black"];
        Assert.Equal("WolfBelt WolfBelt_Holster_Hook WolfBelt_Holster_STU WolfBelt_Radio_Black", Of(Choices.Read(_t["menu"], m), "Hook", m));
        // a radio isn't another kind of the belt, whatever the file about the belt leads to
        Directory.Delete(_t["menu"], true); File_("Holster", "variant=Hook | Hook", "variant=Clip | Clip"); File_("Belt version", "active=Black", "variant=Plain | Wolf", "variant=Black | Black"); Assert.Equal("no choices", Of(Choices.Read(_t["menu"], m), "Hook", m));
        // nor is one the belt itself where something else's name says belt as early and most parts don't have the belt's: it can be switched off
        File.Delete(Path.Combine(_t["menu"], "Belt version.ini")); m = ["TP_Belt_Keeper", "TP_WolfBelt", "TP_WolfBelt_Hook", "TP_WolfBelt_Clip", "TP_WolfBelt_Radio", "TP_Strap", "TP_Rope", "TP_Flag", "TP_Mag", "TP_Knife"]; File_("Radio", "active=None", "variant=None |", "variant=Radio | Radio"); Assert.DoesNotContain("TP_WolfBelt_Radio", Choices.Read(_t["menu"], m)!.With("Hook", m).Shown);
    }

    [Fact]
    public void What_the_author_names_is_believed_and_the_file_called_holster_comes_first()
    {
        string[] m = ["TP_WolfBelt", "TP_WolfBelt_Old", "TP_WolfBelt_Clip", "TP_WolfBelt_Hook", "TP_WolfBelt_Cover_Black", "TP_WolfBelt_Cover_Tan"];
        File_("Holster", "variant=Clip | Clip~TP_WolfBelt_Clip", "variant=Hook | Hook~TP_WolfBelt_Hook"); File_("Kind", "active=Old", "variant=New | New~TP_WolfBelt", "variant=Old | Old~TP_WolfBelt_Old");
        Assert.Equal("WolfBelt_Clip WolfBelt_Cover_Black WolfBelt_Cover_Tan WolfBelt_Old", Of(Choices.Read(_t["menu"], m), "Clip", m));
        Directory.Delete(_t["menu"], true); File_("Holster cover", "variant=Black | Black", "variant=Tan | Tan"); File_("Holster", "variant=Hook | Hook", "variant=Clip | Clip"); Assert.Equal(["Hook", "Clip"], Choices.Read(_t["menu"], m)!.Holsters);
    }

    /// <summary>Thousands of belts and menus with made-up names, usual and odd ones: whatever the words lead to, a version has the belt, the holster it is called after and everything the
    /// menu doesn't speak of.</summary>
    [Fact]
    public void No_made_up_belt_loses_itself_its_holster_or_what_no_choice_speaks_of()
    {
        // GRB_SEED=<number>: others than the usual ones
        var r = new Random(int.TryParse(Environment.GetEnvironmentVariable("GRB_SEED"), out int seed) ? seed : 20261225); T One<T>(params T[] l) => l[r.Next(l.Length)]; List<string> Some(int from, int to, params string[] l) => [.. l.OrderBy(_ => r.Next()).Take(r.Next(from, to + 1))]; int versions = 0, without = 0;
        int belts = seed == 0 ? 4_000 : 10_000; for (int n = 0; n < belts; n++)
        {
            string maker = One("TP_", "TP_BattleBelts_Brand_", "", "TP_Brand_"), belt = maker + One("WolfBelt", "WarRig", "Wolf_Belt", "Belt", "Belt_Band", "WolfBelt_Main"), front = One(belt + "_", belt + "_", maker == "" ? "Wolf_" : maker, maker + "Wolf_");
            var holsters = Some(2, 4, "Hook", "Clip", "DropLeg", "BeltLoop", "NorthStar_X2", "Belt", "Black", "Tan", "RangerGreen").Select(h => (Name: h, Model: front + (h == "Belt" ? "Holster_" : One("Holster_", "Holster_", "")) + h)).ToList();     // (nobody calls a holster only "Belt")
            var others = Some(1, 6, "Radio", "Radio_Black", "Pouch_Tan", "Pouch_L", "Pouch_R", "Strap", "Strap_Old", "CarbonBuckle", "Rope", "Belt_Keeper", "Mag_Steel", "Mag_Steel_Clear").Select(p => One(front, front, maker) + p).ToList();
            var free = Some(1, 3, "Badge", "Emblem", "Whistle").Select(p => front + p).ToList(); string[] m = [.. holsters.Select(h => h.Model).Concat(others).Concat(free).Append(belt).Distinct().OrderBy(_ => r.Next())]; bool named = r.Next(4) == 0; if (holsters.Any(h => h.Model == belt) || belt == "Belt") continue;     // one name for two things: no such download
            // (some name a pistol of each holster's exactly, and the holster beside it only by its label)
            // (a loop for belts with a part named after it would be the belt itself)
            bool pistols = !named && r.Next(3) == 0 && !holsters.Any(h => h.Name == "BeltLoop" && !h.Model.Contains("Holster_"));if (pistols) m = [.. m, .. holsters.Select(h => h.Model + "_Pistol")];
            string Label(string s) =>string.Join(' ', System.Text.RegularExpressions.Regex.Split(s.Replace('_', ' '), "(?<=[a-z])(?=[A-Z])")); if (Directory.Exists(_t["menu"])) foreach (var f in Directory.GetFiles(_t["menu"])) File.Delete(f);
            File_(One("Holster", "Holster", "Belt holster", "Rig holster"), [.. holsters.Select(h => $"variant={Label(h.Name)} | {(pistols ? $"P~{h.Model}_Pistol, " : "")}{(named ? h.Name + "~" + h.Model : One(Label(h.Name), Label(h.Name), Label(h.Name) + " " + One("belt", "wolf", "v2")))}"), .. holsters.Select((h, i) => $"bone={Label(h.Name)} | 0xA33F821D=Hips,{i + 1},0,0,0,0,0,1")]);
            foreach (var g in Some(0, 3, "Radio", "Pouch", "Left side", "Colour", "Strap kind", "Belt version", "Magazine")) File_(g, [$"active={One("None", "On", "Black", "New", "Old", "Tan")}", .. Some(2, 4, "None |", "None | None", "On | On", "Black | Black", "New | New (soft)", "Old | Old (hard)", "Tan | Tan", "Pouch | Pouch", "Radio | Radio", "L | L", "Steel | Steel", "Belt | Belt").Where(v => g != "Belt version" || v[..2] is not ("Po" or "Ra" or "Be")).Select(v => "variant=" + v)]);     // (no radio is a version of a belt, and none of two is called only "Belt")
            var c = Choices.Read(_t["menu"], m); if (c is null || c.Holsters.Count == 0) { without++; continue; }
            foreach (var h in c.Holsters)
            {
                versions++; var (shown, unsure) = c.With(h, m); string what = $"{n}: '{h}' of {string.Join(' ', m)}; shown {string.Join(' ', shown)}; files {string.Join(" / ", Directory.GetFiles(_t["menu"]).Select(f => Path.GetFileName(f) + ": " + string.Join(", ", File.ReadAllLines(f))))}";
                Assert.True(shown.Contains(belt), "no belt, " + what); Assert.True(free.All(shown.Contains), "something nobody speaks of is gone, " + what); var its = holsters.Single(x => Label(x.Name) == h); Assert.True(shown.Contains(its.Model), "its holster is gone, " + what); Assert.True(c.Place(h, out bool off)![0] == holsters.IndexOf(its) + 1 && !off, "another holster's place, " + what);
                // (one whose label leads nowhere, or to two choices, is in every version: the parts list has it)
                Assert.True(holsters.All(x => x == its || !shown.Contains(x.Model) || !c.Holsters.Contains(Label(x.Name)) || unsure.Contains(x.Model)), "two holsters, " + what);
                // with every accessory: all of that and more, but no other holster either
                var (every, either) = c.With(h, m, true); Assert.True(shown.IsSubsetOf(every), "a part is lost with every accessory, " + what); Assert.True(holsters.All(x => x == its || !every.Contains(x.Model) || !c.Holsters.Contains(Label(x.Name)) || either.Contains(x.Model)), "two holsters with every accessory, " + what);
            }
            // what is in none of them goes with a holster that isn't offered
            var anywhere = c.Holsters.SelectMany(h => c.With(h, m, true).Shown).ToHashSet(); Assert.True(c.Holsters.Count < holsters.Count || m.All(anywhere.Contains), $"a part in no version with every accessory, {n}: {string.Join(' ', m.Except(anywhere))}");
        }
        Assert.True(versions > 4_000 && without > 200 && without * 2 < belts,$"{versions} versions, {without} belts without any");      // both kinds were tried, and it doesn't just refuse
    }

    [Fact]
    public void A_label_of_a_thousand_words_takes_no_time()
    {
        File_("Holster", "variant=Clip | Clip", "variant=Star | Star", "variant=Hook | " + string.Join(' ', Enumerable.Range(0, 1000).Select(i => $"w{i}"))); string[] m = ["TP_WolfBelt", "TP_WolfBelt_Clip", "TP_WolfBelt_Star", "TP_WolfBelt_Hook"]; var w = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal("WolfBelt WolfBelt_Clip WolfBelt_Hook", Of(Choices.Read(_t["menu"], m), "Clip", m)); Assert.True(w.Elapsed.TotalSeconds < 2, $"{w.Elapsed}");
    }

    [Fact]
    public void Two_belts_with_the_same_holsters_to_pick_are_told_apart_by_their_names()
    {
        Version V(string from, string belt, string pick, bool every = false) => new(from, "", [new Part(1, $"TP_{belt}Belt", null), new Part(2, $"TP_{belt}Belt_{(pick == "" ? "Clip" : pick)}", null)], [], [new Part(3, "Rig", null)], true, []) { Pick = pick, Every = every };
        string Rows(params Version[] l) => string.Join(" | ", Words.Versions(l).Groups.SelectMany(g => g.Rows).Select(r => r[^1])); string clip = TextTable.VersionPick("Clip");
        Assert.Equal($"{clip} | {TextTable.VersionPick("Hook")} | {TextTable.VersionEvery("Clip")} | {TextTable.VersionWhole}", Rows(V("a", "Fox", "Clip"), V("a", "Fox", "Hook"), V("a", "Fox", "Clip", true), V("a", "Fox", "")));
        Assert.Equal($"Fox Belt: {clip} | Wolf Belt: {clip}", Rows(V("a", "Fox", "Clip"), V("b", "Wolf", "Clip"))); Assert.Equal($"Fox Belt (1): {clip} | Fox Belt (2): {clip}", Rows(V("a", "Fox", "Clip"), V("b", "Fox", "Clip")));
        // each line says whether it needs the author's menu
        Assert.Contains("without the extra menu", clip); Assert.All(new[] { TextTable.VersionEvery("Clip"), TextTable.VersionWhole }, t => Assert.Contains("needs the extra menu", t));
    }

    [Fact]
    public void Every_accessory_stays_that_could_be_shown_with_the_holster()
    {
        string[] m = ["TP_WolfBelt", "TP_WolfBelt_Hook", "TP_WolfBelt_Clip", "TP_WolfBelt_Mag_A", "TP_WolfBelt_Mag_B", "TP_WolfBelt_Cap", "TP_WolfBelt_Cord", "TP_WolfBelt_Light", "TP_WolfBelt_Sling", "TP_WolfBelt_Pocket_L", "TP_WolfBelt_Pocket_R", "TP_WolfBelt_Pin", "TP_WolfBelt_Badge"]; string L(string n) => $"{n}~TP_WolfBelt_{n}";
        File_("Holster", "active=Hook", "variant=Hook | " + L("Hook"), "variant=Clip | " + L("Clip")); File_("Magazine", "active=A", "variant=None |", "variant=A | " + L("Mag_A"), "variant=B | " + L("Mag_B"));
        // follows another accessory; follows a holster; a file that is only there with one holster; one part of a choice tied to a holster
        File_("Follow_TP_WolfBelt_Cap_~1", "hidden=1", "show_if=Magazine:B", "variant=On | On"); File_("Follow_TP_WolfBelt_Cord_~1", "hidden=1", "show_if=Holster:Clip", "variant=On | On"); File_("Light", "active=None", "show_if=Holster:Clip", "variant=None |", "variant=On | " + L("Light"));
        File_("Sling", "active=None", "variant=None |", "variant=On | " + L("Sling"), $"part={L("Sling")} | hide_if=Holster:Clip"); File_("Front", "active=None", "variant=None |", "variant=Pocket | Pocket"); File_("Under", "active=None", "variant=None |", "variant=Pocket | Pocket");
        // what a hidden file hasn't picked is never shown
        File_("Pins", "hidden=1", "active=None", "variant=None |", "variant=On | " + L("Pin"));
        var c = Choices.Read(_t["menu"], m)!; string Every(string h) => string.Join(" ", c.With(h, m, true).Shown.Select(x => x[3..].Replace("WolfBelt_", "")).Order(StringComparer.Ordinal));
        Assert.Equal("WolfBelt WolfBelt_Badge WolfBelt_Hook WolfBelt_Mag_A", Of(c, "Hook", m));
        Assert.Equal("Badge Cap Hook Mag_A Mag_B Pocket_L Pocket_R Sling WolfBelt", Every("Hook")); Assert.Equal("Badge Cap Clip Cord Light Mag_A Mag_B Pocket_L Pocket_R WolfBelt", Every("Clip"));
    }

    [Fact]
    public void Settings_for_something_else_say_nothing()
    {
        Directory.CreateDirectory(_t["menu"]); Assert.Null(Choices.Read(_t["menu"], Models)); File_("Goggles", "active=Up", "variant=Up | Up", "variant=Down | Down~TP_Goggles_Down"); File_("desktop", "[x]", "IconFile=1"); File_("huge", "variant=Hook | TP_Wolf_Holster_Hook", new string('x', 70_000));
        Assert.Null(Choices.Read(_t["menu"], Models));
        // a menu, but no holster to pick: nothing to make versions of
        File_("Magazine", "active=Steel", "variant=Steel | Steel", "variant=Steel clear | Steel clear"); Assert.Empty(Choices.Read(_t["menu"], Models)!.Holsters);
    }
}

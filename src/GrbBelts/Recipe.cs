using GrbBelts.Formats;

namespace GrbBelts;

/// <summary>One item of the belts' menu: the standard belt, a copy of one of the game's belts, or a slot whose content a belt mod replaces.</summary>
internal sealed class Belt(string key, string text, ulong gameTable = 0, string looks = "", int number = 0)
{
    /// <summary>A copy's: the SHA-256 of the game's own visuals and meshes of the belt (<see cref="Looks"/>'s records); another one says a mod changed them.</summary>
    public readonly string LooksHash = looks;
    public readonly string Key = key, Text = text;
    /// <summary>A copy's: the game's look table of the belt (TEAMMATE_Template of DataPC.forge).</summary>
    public readonly ulong GameTable = gameTable;
    /// <summary>A slot's number, from 1; 0 for the others.</summary>
    public readonly int Number = number;
    /// <summary>It offers EDIT COLOR: all but the standard belt.</summary>
    public bool Colours => GameTable != 0 || Number != 0;
    /// <summary>A slot that didn't offer it in an older version.</summary>
    public bool WasPlain => Number is >= 26 and <= 50;
    /// <summary>Its picture's file in DataPC_Resources_patch_01, and the name it has there: each slot has one of its own, the other belts and the category share the last one.
    /// An item names a picture by the file's MapDesc, whose ID is the next one.</summary>
    public ulong Tile => Recipe.Tiles[Number == 0 ? Recipe.MostSlots : Number - 1];
    public string TileName => Number == 0 ? "UI_Belts_Map" : $"UI_{Key}_Map";
    static readonly string[] Fields = ["item", "uiConfig", "tag", "table", "picture", "mapDesc", "editor"];
    ulong Id(string field) { int k = Array.IndexOf(Fields, field); return (k < 2 ? Recipe.Band56 : Recipe.Band41) + 16UL * Recipe.BlockOf(Key) + (ulong)(k + 1); }
    public ulong Item => Id("item");
    public ulong Ui => Id("uiConfig");
    public ulong Tag => Id("tag");
    public ulong Table => Id("table");
    public ulong Editor => Id("editor");
    public string TableName => Number == 0 ? $"TP_UtilityBelts_{Key}" : $"TP_{Key}";
    public string TagName => $"tag_{Key}";
    public uint LookKey => Crc32.Of($"tag_{Key}-{Key}");
    public uint Root => Crc32.Of($"tag_{Key}-{Key}_root0");
    public uint Lone(string caseRecord) => Crc32.Of($"tag_{Key}-{Key}@{caseRecord}#0");
    /// <summary>The records that say the item is the player's: files of their own in DataPC_patch_01, by which the menu keeps that it has been looked at.</summary>
    public ulong Unlock => Recipe.Band41 + 16UL * Recipe.BlockOf($"{Key}#belt unlock") + 1;
    public ulong UnlockUi => Unlock + 1;
    public string UnlockName => $"DBUnlockable_{Key}";
    public string UnlockUiName => $"DBUnlockableUIConfig_{Key}";
    /// <summary>The ID of the copied look's <paramref name="i"/>-th record.</summary>
    public ulong Chain(int i) => Recipe.Band41 + 16UL * Recipe.BlockOf($"{Key}#chain{i / 16}") + (ulong)(i % 16);
}

/// <summary>One of the vests' colours: the game's pattern record, and the belts' copy of it.</summary>
internal sealed class Colour(int place, ulong pattern, string name)
{
    public readonly ulong Pattern = pattern;
    public readonly string Name = name;
    public ulong NewPattern => Recipe.Band56 + 16UL * Recipe.BlockOf(place / 16 == 0 ? "belt colours#patterns" : $"belt colours#patterns{place / 16}") + (ulong)(place % 16);
    /// <summary>"01Black solid-Vest" becomes "01Black solid-Belt"; "Bodark-VESTS" becomes "Bodark-Belt-VESTS".</summary>
    public string NewName => Name[..Name.LastIndexOf('-')] + (Name.EndsWith("-Vest", StringComparison.Ordinal) ? "-Belt" : "-Belt" + Name[Name.LastIndexOf('-')..]);
    public uint Key => Crc32.Of($"tag_belt colours-{NewName}#0");
    /// <summary>The group of unlocks that makes the colour the player's, so that it isn't marked "new".</summary>
    public ulong Group => Recipe.Band41 + 16UL * Recipe.BlockOf($"belt colours#unlock groups{place / 16}") + (ulong)(place % 16);
    public string GroupName => $"DBUnlockableGroup_GearPaint_{NewName}";
}

/// <summary>What the belts are made of: the game's records they are copied from (IDs and keys only: no game data is in this program, every byte is copied
/// from the player's own files), and the IDs and keys of the new records, which follow from fixed names, so they are the same on every machine: a later run
/// finds them again, and a belt made for a slot fits everyone's.</summary>
internal static class Recipe
{
    public const ulong Band56 = 0x00B1500000000000, Band41 = 0x000001B150000000, BandSpan = 1UL << 28;
    public static uint BlockOf(string key) => 1 + Crc32.Of(key) % 0xFFFFFF;

    // the datafiles of DataPC_patch_01.forge
    public const ulong Dbc = 0x104634F921, Boot = 0x800, English = 0xA67D037EDA, Team = 0x165C84D83A1, Cloth = 0x1C4A09860E0;
    /// <summary>The other languages' text packages; a text missing there shows as an empty name.</summary>
    public static readonly ulong[] Languages =
        [0xA67D037EE1, 0xA67D037EE4, 0xA67D037EE7, 0xA67D037EEA, 0xA67D037EED, 0xA67D037EF0, 0xA67D037EF3, 0xA67D037EF6, 0xA67D037EF9, 0xA67D037EFC, 0xA67D046D18, 0xA67D046D1B, 0xA67D046D1E, 0xA67D046D21, 0xA67D046D24, 0x18A9A00FC89];
    /// <summary>MIS_Y2E4_Katya_Maksimov of DataPC.forge: it holds the vests' solid-colour tables.</summary>
    public const ulong Solids = 0x1DE8F05D119;

    // records of the container of items (Dbc)
    public const ulong Ghillies = 0x7ADD908A6F, Category = 0x1AC10F29BE0, NoneItem = 0x7C33CDD480, UiTemplate = 0x1AC10F254DB, Placeholder = 0x1A868E49F86;
    public static readonly ulong[] Containers = [0x1B17208D82D, 0x190650028F7];
    public const ulong FirstGearList = 0x5DB7DD972A;
    public const uint NoneKey = 0x7ADAFBC8, NoneCategory = 30, BeltCategory = 8, CategoryString = 0x3F33C;

    // the look templates
    public const uint FigureKey = 0xD8884D78;
    public const ulong FigureTable = 0x1BE2EF18DEC, FigureTag = 0x1B9F1DCECFF;
    /// <summary>The game's records with a case of the Figure belt: each gets a case per belt.</summary>
    public static readonly (ulong Id, string Name)[] CaseRecords = [(0x1B9F1D27BE5, "UtilityBelts"), (0x1C730A06453, "UtilityBelts_forNotpossible")];
    /// <summary>The game's records whose key lists the player's own look goes through: without the belts' keys in them no belt shows.</summary>
    public static readonly (ulong Id, string Name)[] KeyRecords =
        [(0x165C8473629, "PLAYER_Custo"), (0x165C84D83A1, "TEAMMATE_Template"), (0x165C84735BF, "PLAYER_Template"), (0x165C84CB398, "PLAYER_Avatar"), (0x19E2CC15BB6, "PLAYER_VariationsCFG")];
    /// <summary>What the file <see cref="Cloth"/> is called.</summary>
    public const string ClothName = "MIS_Becker_RifleY1E2";
    public const ulong VarCloth = 0x19D30A1B7D7, Var7 = 0x19D30A1EA42;

    // the colours
    public const uint Column = 14, VestColumn = 7;
    public const int VestPosition = 6, BeltPosition = 13;
    public const string Var7Name = "VAR_7-tacvests", ColourTableName = "VAR_14-belts";
    public const string CategoryText = TextTable.GameCategory;
    /// <summary>The highest text ID of the game's own packages: a mod's package may hold fewer, and those IDs are still the game's.</summary>
    public const uint LastGameText = 0x59EE3;
    public static ulong ColourTable => Band41 + 16UL * BlockOf("belt colours#tables");
    public static ulong ColourEditor => ColourTable + 15;
    public static uint ColourRoot => Crc32.Of("tag_belt colours_root0");
    public static ulong Solid(int i) => i < 14 ? ColourTable + 1 + (ulong)i : Band41 + 16UL * BlockOf($"belt colours#tables{1 + (i - 14) / 16}") + (ulong)((i - 14) % 16);

    /// <summary>The first item of the slot. An empty slot takes the first item, so this one changes nothing: it picks the game's own case of the Basic belt
    /// (its key and tag), whatever a mod has made of that belt: replaced, hidden or left alone. It brings no look and no colours of its own.</summary>
    public static readonly Belt Standard = new("StandardBelt", TextTable.GameStandard);
    public const uint BasicKey = 0xB364D48D;
    public const ulong BasicTag = 0x1B9F1DCECFA;
    /// <summary>The game's belts that are copied so that they can have a colour of their own; in the menu they come after <see cref="Standard"/>.</summary>
    public static readonly Belt[] Copies =
    [
        new("BasicBelt", TextTable.GameBasic, 0x1B9F1D27BDC, "ade53779ca6e79923cc9c0ed7218dd14125005f00d7081b3799883e89a4b4310"),
        new("RaidBelt", TextTable.GameRaid, 0x1BE2EF09620, "94a62a0ee1d58973803707293cc873e321e172a1df59ad86d73101e13a0cad77"),
    ];

    // the slots
    /// <summary>99: every slot has a picture of its own, and the menu, which sorts by name, keeps their order with two digits.</summary>
    public const int MostSlots = 99, UsualSlots = 12;
    /// <summary>The most characters a slot's own name may have: only 12 of the menu's 831 names in the game have more.</summary>
    public const int LongestName = 32;
    /// <summary>The same for what stands behind the slot's number, where the player wants that in front.</summary>
    public const int LongestNumbered = LongestName - 3;
    /// <summary>A name with the slot's number in front, by which the menu, which sorts by name, keeps the slots in order; one that begins with it already stays as it is.</summary>
    public static string Numbered(int slot, string name) => name.StartsWith($"{slot:D2} ", StringComparison.Ordinal) ? name : $"{slot:D2} {name}";
    /// <summary>The name can be written into the game's texts, whichever language needs it: letters, digits, and the signs that every package has. (A few languages have no
    /// "j": there the slot keeps its number's name.)</summary>
    public static bool Nameable(string s) => s.Length is > 0 and <= LongestName && s == s.Trim() && s.All(c => char.IsAsciiLetterOrDigit(c) || " !%&'()+,-./:_".Contains(c)) && s != CategoryText && All.All(b => b.Text != s);
    public static readonly Belt[] Slots = Enumerable.Range(1, MostSlots).Select(n => new Belt($"BeltSlot{n:D2}", TextTable.GameSlot($"{n:D2}"), number: n)).ToArray();
    /// <summary>The slots' tiles: pictures of the game's menus that no record of the game names, each with its MapDesc at the next ID in DataPC_extra. A new picture
    /// would need a MapDesc in a forge this program otherwise leaves alone, and of the unused ones that are left many may still be in use where no record says so.</summary>
    public static readonly ulong[] Tiles =
    [
        0x1913F949CFB, 0x1913F949DB3, 0x1913F949DBD, 0x1913F949DFA, 0x193A6264903, 0x193A62B0719, 0x198A863973B, 0x198A8639752, 0x198A8639782, 0x198A863986C,
        0x198A863988E, 0x198A866851C, 0x198A86862B4, 0x198A8686319, 0x19C3AC96572, 0x19C3AC96592, 0x19C3AC965B1, 0x1B02DAAF179, 0x1B311D28129, 0x1B311D28168,
        0x1B311D28BA8, 0x1B311D2961A, 0x1B311D5B011, 0x1B311D5B10D, 0x1B311D60C42, 0x1B311D60CA6, 0x1B311D616B1, 0x1B311D646FF, 0x1B311D64802, 0x1B311D6BFC1,
        0x1B311D6C820, 0x1B311D6C994, 0x1B311D6DCC5, 0x1B311D6DF24, 0x1B311D6E61B, 0x1B5F63B4178, 0x1B5F63B4198, 0x1B6669CFC34, 0x1B7EB1491AF, 0x1B7EB14925A,
        0x1B7EB149262, 0x1B7EB1492AA, 0x1B7EB1492B2, 0x1B7EB1492BA, 0x1B7EB1492C2, 0x1B7EB14937D, 0x1B7EB1493A5, 0x1B7EB15DD12, 0x1B7EB16E6D2, 0x1B7EB16E6F6,
        // 51 to 99
        0x1B7EB16E72F, 0x1B7EB16EBF1, 0x1B7EB1781C5, 0x1C0B8C2A02E, 0x1C2562B1D48, 0x1C2562B1D4F, 0x1C2562B223C, 0x1C2562B28D8, 0x1C2562B28DF, 0x1C2562B28E6,
        0x1C2562B296F, 0x1C2562B2B35, 0x1C2562C9344, 0x1C2562C934B, 0x1C2562C9353, 0x1C2562C935A, 0x1C2562C9361, 0x1C2562C9368, 0x1C2562C9481, 0x1C2562C94C0,
        0x1C2562C94C7, 0x1C69EC20842, 0x1C78CF984DD, 0x1E20F5194AB, 0x1B311DEE2FB, 0x183A009F9DD, 0x183A009F9E5, 0x183A009F9ED, 0x183A009F9F5, 0x183A009F9FD,
        0x183A009FA05, 0x183A009FA0D, 0x183A009FA15, 0x183A009FA1D, 0x183A009FA25, 0x183A009FA2D, 0x183A009FA35, 0x183A009FA3D, 0x183A009FA45, 0x183A009FA4D,
        0x183A009FA55, 0x183A009FA5D, 0x183A009FA65, 0x183A009FA6D, 0x183A009FA75, 0x183A009FA7D, 0x183A009FA85, 0x183A009FA8D, 0x183A009FA95,
        // the one the belts without a number share: an old empty place for gloves, which the menu has another picture for by now
        0x15AD305A9FA,
    ];
    /// <summary>The belts with a picture of their own: the slots, and one for the others.</summary>
    public static IEnumerable<Belt> Pictured => Slots.Append(Standard);

    /// <summary>The list of skeleton parts every player gets (in TEAMMATE_Template), and the part in it that holds the pistol's holster at the thigh.</summary>
    public const ulong SkeletonParts = 0x1B9F1DF3480, ThighHolster = 0x1C13D42FE7B;
    /// <summary>The look table of the straps and the holster at the thigh, which the pants bring.</summary>
    public const ulong ThighRig = 0x165C84CF7A5;
    /// <summary>The slot of a belt's table that names the holster's skeleton part, and the data types of a table's elements.</summary>
    public const uint HolsterSlot = 6, VisualClass = 0xEC6AC357, SkeletonClass = 0x24AECB7C;

    /// <summary>The belts picked by a key of their own: all but the standard belt.</summary>
    public static readonly Belt[] Keyed = [.. Copies, .. Slots];
    /// <summary>Every item this program knows, in the menu's order.</summary>
    public static readonly Belt[] All = [Standard, .. Keyed];
    public static IEnumerable<Belt> With(IEnumerable<int> slots) => [Standard, .. Copies, .. slots.Order().Select(n => Slots[n - 1])];
    /// <summary>The colours in the menu's order: Black first, then the vests' order.</summary>
    public static readonly Colour[] Colours = ReadColours();

    /// <summary>An owned unlock record of the game's, copied for the belts' items: a backpack's, in DataPC.forge, the same in the game's files of 2023 and of 2026.</summary>
    public const ulong UnlockTemplate = 0x189B4BF7D26;

    static readonly HashSet<ulong> Mine = [.. All.SelectMany(x => new[] { x.Item, x.Ui, x.Tag, x.Table, x.Editor, x.Unlock, x.UnlockUi }), .. Copies.SelectMany(x => Enumerable.Range(0, 64).Select(x.Chain)), ColourTable, ColourEditor, .. Enumerable.Range(0, 30).Select(Solid), .. Colours.Select(c => c.NewPattern), .. Colours.Select(c => c.Group)];
    /// <summary>The ID is one this program gives its records.</summary>
    public static bool Own(ulong id) => Mine.Contains(id);
    /// <summary>The ID is in the range this program takes its items' IDs from. One there that isn't its own is of a tool that uses the same range.</summary>
    public static bool InBand(ulong id) => id >= Band56 && id < Band56 + BandSpan;
    /// <summary>IDs of that range this program never uses: a record there means that such a tool has copies of the same belts in the game.</summary>
    public static IEnumerable<ulong> OtherToolMarks => Copies.SelectMany(b => new[] { 1UL, 2UL }.Select(k => Band41 + 16UL * BlockOf($"{b.Key}#unlock") + k));

    public static readonly HashSet<uint> LoneKeys = Keyed.SelectMany(b => CaseRecords.Select(c => b.Lone(c.Name))).ToHashSet();
    public static readonly HashSet<uint> ListKeys = Keyed.Select(b => b.LookKey).Concat(Colours.Select(c => c.Key)).ToHashSet();
    public static readonly HashSet<uint> AllKeys = [.. ListKeys, .. LoneKeys, .. Keyed.Select(b => b.Root), ColourRoot];
    /// <summary>The groups of the look keys' list that are this program's own.</summary>
    public static readonly HashSet<ulong> LookGroups = [.. Keyed.Select(b => b.Editor), ColourEditor];

    static Colour[] ReadColours()
    {
        // the vests' cases an item of the game offers, in the order of the vests' own table; the same in the game's files of 2023 and of 2026
        const string list = """
            1AC10F37F31 None-Vest
            1AC10F37F32 00Red solid-Vest
            1AC10F37F33 01Black solid-Vest
            1AC10F37F34 02Kryptek Typhon-Vest
            1AC10F37F35 03Multical Black-Vest
            1AC10F37F36 04UCP-Vest
            1AC10F37F37 05Grey solid-Vest
            1AC10F37F38 06USAF Digital Tiger-Vest
            1AC10F37F39 07Kryptek Raid-Vest
            1AC10F37F3A 08A-Tacs LE-Vest
            1AC10F37F3B 09Coyote Brown solid-Vest
            1AC10F37F3C 10DCU Tricolor-Vest
            1AC10F37F3D 11Kryptek Highlander-Vest
            1AC10F37F3E 12Multicam-Vest
            1AC10F37F3F 13Khaki Tan solid-Vest
            1AC10F37F40 14Chocolate Chips-Vest
            1AC10F37F41 15A-Tacs AU-Vest
            1AC10F37F42 17AOR1-Vest
            1AC10F37F43 18Kryptek Nomad-Vest
            1AC10F37F44 19Multicam Arid-Vest
            1AC10F37F45 20Cadpat AR-Vest
            1AC10F37F46 21A-Tacs FG-Vest
            1AC10F37F47 22Forest Green solid-Vest
            1AC10F37F48 24Olive Drab solid-Vest
            1AC10F37F49 25Woodland-Vest
            1AC10F37F4A 26AOR2-Vest
            1AC10F37F4B 27Kryptek Mandrake-Vest
            1AC10F37F4C 28Multicam Tropic-Vest
            1AC10F37F4D 29CadPat TW-Vest
            1AC10F37F4E 30Navy Blue-Vest
            1AC10F37F4F 31NWU1-Vest
            1AC10F37F50 32Kryptek Neptune-Vest
            1AC10F37F51 33White solid-Vest
            1AC10F37F52 34Blue solid-Vest
            1AC10F37F53 35Kryptek Yeti-Vest
            1AC10F37F54 36Multicam Alpine-Vest
            1AC10F37F55 37A-Tacs AT-X-Vest
            1AC10F37F7C A-TACS_AU-X-Vest
            1AC10F37F7D A-TACS_FG-X-Vest
            1AC10F37F7E A-TACS_Ghost-Vest
            1AC10F37F7F A-TACS_IX-Vest
            1AC10F37F80 A-TACS_LE-X-Vest
            1AC10F37F56 BELGIAN-FLECKTAN-Vest
            1AC10F37F57 BLACKLIST-Vest
            1AC10F37F58 BRISTISH_MTP-Vest
            1AC10F37F59 BRITISH_DPM-Vest
            1AC10F37F8E BROWN-Vest
            1AC10F37F5A CANADIAN_GREEN-Vest
            1AC10F37F5B DARK_FOREST_NETTING-Vest
            1AC10F37F5C DEAD_LEAVES-Vest
            1AC10F37F5D DPM_S95-Vest
            1AC10F64BAD EXTP_DESERT-VESTS
            1AC10F37F5E EXTP_WOODLAND-Vest
            1AC10F37F90 EXTPURBAN-Vest
            1AC10F37F5F FABRIC-Vest
            1AC10F37F60 FLECKTARN_STANDARD-Vest
            1AC10F37F61 GERMAN_3-Vest
            1AC10F37F62 HCP_TIGER-Vest
            1AC10F37F8C KHAKINETTING-Vest
            1AC10F37F63 KT_BANSHEE-Vest
            1AC10F37F64 LEAVES-Vest
            1AC10F37F65 M05_WOODLAND-Vest
            1AC10F37F66 M84-Vest
            1AC10F37F67 M90_SWEDEN-Vest
            1AC10F37F68 MILITIA-Vest
            1AC10F37F83 OliveBrown-Vest
            1AC10F37F82 OliveGray-Vest
            1AC10F37F81 OliveGreen-Vest
            1AC10F37F69 PENCOTT_LN-Vest
            1AC10F37F6A PENCOTT_MP-Vest
            1AC10F37F6B PENCOTT_SD-Vest
            1AC10F37F6C PENCOTT_SS-Vest
            1AC10F37F6D RED_LEAVES-Vest
            1AC10F37F6E RUSSIAN_PARTIZAN-Vest
            1AC10F37F8B SENTINELARID-Vest
            1AC10F37F89 SENTINELFOREST-Vest
            1AC10F37F84 SENTINELMOUNTAIN-Vest
            1AC10F37F8A SENTINELURBAN-Vest
            1AC10F37F8D SNOWDIGITAL-Vest
            1AC10F37F8F TAN-Vest
            1AC10F37F75 TIGERSTRIPE-Vest
            1AC10F37F76 TORN_EDGE-Vest
            1AC10F37F77 TYPE03_Plateau-Vest
            1AC10F37F78 UCP_D-Vest
            1AC10F37F79 URBAN_ERDL-Vest
            1AC10F37F7A US_ABU2-Vest
            1AC10F37F87 WOLVESARID-Vest
            1AC10F37F86 WOLVESFOREST-Vest
            1AC10F37F88 WOLVESMOUNTAIN-Vest
            1AC10F37F85 WOLVESURBAN-Vest
            1AC10F37F7B wz_AT_1_PLAMIAK-Vest
            1BBCE7FBBBD GreyPython-VESTS
            1D1CCD0575E Bodark-VESTS
            1E2A8908F02 Flora-Vest
            """;
        var rows = list.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(l => (Id: Convert.ToUInt64(l[..l.IndexOf(' ')], 16), Name: l[(l.IndexOf(' ') + 1)..])).ToList();
        int black = rows.FindIndex(r => r.Name == "01Black solid-Vest");
        rows.Insert(0, rows[black]); rows.RemoveAt(black + 1);
        return rows.Select((r, i) => new Colour(i, r.Id, r.Name)).ToArray();
    }
}
